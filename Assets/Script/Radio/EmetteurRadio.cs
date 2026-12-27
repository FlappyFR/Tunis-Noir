using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Une radio posée sur n'importe quel objet : voiture, café, boutique, poste sur une table. Allumée ou non, sa station, son volume.
/// Elle prend sa station en cours de route (voir HorlogeRadio). Au plus trois radios jouent en même temps, les plus proches, en plus de celle du joueur.
/// Ne connaît ni les mains ni les voitures : celles-ci l'appellent.
/// </summary>
[DefaultExecutionOrder(15)] // après SonHabitacle
[DisallowMultipleComponent]
public class EmetteurRadio : MonoBehaviour
{
    public const int CranMaximum = 10, AutresMaximum = 3;
    private const float Gresille = 0.25f, Monte = 0.2f, Tolerance = 0.06f;
    private static readonly float SousLaParole = Mathf.Pow(10f, -10f / 20f);

    [Tooltip("Vide : une station au hasard, toujours la même pour cet objet.")] [SerializeField] private StationRadio station;
    [Range(0, CranMaximum)] [SerializeField] private int cran = 6;
    [SerializeField] private bool allumeeAuDepart;
    [Tooltip("À plein volume jusqu'à cette distance, en mètres.")] [SerializeField] private float pres = 3f;
    [Tooltip("On ne l'entend plus au-delà.")] [SerializeField] private float portee = 35f;
    [Tooltip("Place du haut-parleur sur l'objet.")] [SerializeField] private Vector3 place;
    [Tooltip("Petit poste : ni graves ni aigus.")] [SerializeField] private bool petitHautParleur;

    // Deux sons peuvent se croiser, plus la voix de l'animateur
    private class Canal
    {
        public AudioSource son;
        public AudioLowPassFilter etouffe;
        public MorceauRadio morceau;
        public float recale, attente = 1f, retard; // quand on l'a recalé, quand revérifier, temps que met le disque à répondre
    }

    private static readonly List<EmetteurRadio> toutes = new List<EmetteurRadio>();
    private static readonly List<EmetteurRadio> proches = new List<EmetteurRadio>();
    private static AudioListener oreille;
    private static float chercheOreille, parole = 1f;
    private static int image = -1;

    private readonly Canal[] canaux = new Canal[3];
    private AudioSource gresillement;
    private float presence, finCoupure, coupure = 1f, tempsStation = 10f, distance;
    private bool enPause;

    public bool Allumee { get; private set; }
    /// <summary>Le courant arrive (contact mis, prise branchée). Coupé, la radio garde ses réglages.</summary>
    public bool Alimentee { get; set; } = true;
    /// <summary>Un choc l'a coupée : il faut un coup dessus pour la rallumer.</summary>
    public bool EnPanne { get; private set; }
    /// <summary>Position du bouton de volume, de 0 à 10.</summary>
    public int Cran => cran;
    /// <summary>Combien de fois la station a changé, vers l'avant moins vers l'arrière.</summary>
    public int Rang { get; private set; }
    public StationRadio Station { get { if (station == null) station = AuHasard(); return station; } }
    /// <summary>Allumée, alimentée et en état.</summary>
    public bool Marche => Allumee && Alimentee && !EnPanne;
    /// <summary>Un son sort vraiment de ce poste.</summary>
    public bool Joue => presence > 0f;

    /// <summary>C'est celle de la voiture du joueur : toujours entendue, hors des trois autres.</summary>
    public bool DuJoueur { get; set; }
    /// <summary>1 = l'auditeur est dans la voiture (stéréo, sans distance), 0 = dehors.</summary>
    public float Dedans { get; set; }
    /// <summary>Son étouffé : rien au-dessus de cette fréquence, en Hz.</summary>
    public float FrequenceMax { get; set; } = 22000f;

    /// <summary>Volume du bouton : une courbe douce.</summary>
    public float Volume => VolumePour(cran);
    public static float VolumePour(int cran) => cran * cran / (float)(CranMaximum * CranMaximum);
    /// <summary>Ce que la station diffuse en ce moment, entendu ou non.</summary>
    public HorlogeRadio.Lecture EnCours => HorlogeRadio.Lire(Station);
    /// <summary>Haut-parleur du morceau en cours, ou null (tests).</summary>
    public AudioSource HautParleur { get { var m = EnCours.morceau; foreach (var c in canaux) if (c != null && c.morceau == m && c.son.isPlaying) return c.son; return null; } }
    /// <summary>Elle vient de changer de station : elle grésille encore.</summary>
    public bool EntreDeuxStations => tempsStation < Gresille;
    /// <summary>Le son est coupé un instant (démarreur, choc).</summary>
    public bool Coupee => Time.time < finCoupure;
    /// <summary>Radios qui jouent vraiment (tests).</summary>
    public static int NombreQuiJouent { get { int n = 0; foreach (var e in toutes) if (e.Joue) n++; return n; } }

    /// <summary>Un dialogue ou un appel : toutes les radios baissent de 10 dB. À remettre à zéro à la fin.</summary>
    public static int Paroles { get; set; }

    public event Action Change;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { toutes.Clear(); proches.Clear(); oreille = null; chercheOreille = 0f; parole = 1f; image = -1; Paroles = 0; }

    // ------------------------------------------------------------------
    // Commandes
    // ------------------------------------------------------------------

    /// <summary>Réglages de départ, sans bruit de bouton ni grésillement.</summary>
    public void Regler(StationRadio quelle, int volume, bool allumee)
    {
        if (quelle != null) station = quelle;
        cran = Mathf.Clamp(volume, 0, CranMaximum);
        Allumee = allumee;
    }

    public void Basculer() { if (!Allumee) tempsStation = Gresille; Allumee = !Allumee; Change?.Invoke(); }
    public void ReglerLeVolume(int crans) { cran = Mathf.Clamp(cran + crans, 0, CranMaximum); Change?.Invoke(); }

    /// <summary>1 = suivante, -1 = précédente.</summary>
    public void ChangerDeStation(int sens)
    {
        if (!Marche) return;
        sens = Math.Sign(sens);
        Rang += sens;
        var l = CatalogueRadio.ParDefaut.Stations;
        int i = Mathf.Max(0, l.IndexOf(Station));
        station = l[(i + sens + l.Count) % l.Count];
        tempsStation = 0f;
        if (Joue && gresillement != null) { gresillement.time = 0f; gresillement.Play(); }
        Change?.Invoke();
    }

    /// <summary>Le son se coupe un instant.</summary>
    public void Couper(float duree) => finCoupure = Mathf.Max(finCoupure, Time.time + duree);

    /// <summary>Un choc, en m/s : au-dessus de 4 le son saute, au-dessus de 12 la radio peut se couper.</summary>
    public void Choc(float force)
    {
        if (force > 4f) Couper(0.2f);
        if (force > 12f && UnityEngine.Random.value < 0.5f) TomberEnPanne();
    }

    public void TomberEnPanne() { if (EnPanne || !Allumee) return; EnPanne = true; Change?.Invoke(); }
    /// <summary>Un coup sur le tableau de bord, et elle repart.</summary>
    public void Reparer() { if (!EnPanne) return; EnPanne = false; Couper(0.15f); Change?.Invoke(); }

    private StationRadio AuHasard()
    {
        var l = CatalogueRadio.ParDefaut.Stations;
        Vector3 p = transform.position;
        return l[(int)((uint)(name.GetHashCode() ^ Mathf.RoundToInt(p.x * 7f) ^ Mathf.RoundToInt(p.z * 13f)) % l.Count)];
    }

    // ------------------------------------------------------------------
    // Chaque image
    // ------------------------------------------------------------------

    private void Awake() { if (allumeeAuDepart) Allumee = true; }
    private void OnEnable() => toutes.Add(this);
    private void OnDisable() { toutes.Remove(this); proches.Remove(this); presence = 0f; Taire(); }

    private void Update()
    {
        // En pause, la musique s'arrête exactement là où elle est
        bool pause = Time.timeScale <= 0f;
        if (pause != enPause)
        {
            enPause = pause;
            foreach (var c in canaux) if (c != null && c.morceau != null) { if (pause) c.son.Pause(); else c.son.UnPause(); }
            if (gresillement != null) { if (pause) gresillement.Pause(); else gresillement.UnPause(); }
        }
        float dt = pause ? 0f : Time.deltaTime / Time.timeScale;
        if (dt <= 0f) return;
        Choisir(dt);
        tempsStation += dt;
        bool veut = Marche && (DuJoueur || proches.Contains(this));
        // Coupée au bouton : net. Trop loin, ou une autre plus proche : elle s'efface
        presence = Mathf.MoveTowards(presence, veut ? 1f : 0f, dt / (Marche ? 0.25f : 0.05f));
        if (presence <= 0f) { Taire(); return; }
        coupure = Mathf.MoveTowards(coupure, Coupee ? 0f : 1f, dt / 0.03f);

        if (canaux[0] == null) Preparer();
        var l = EnCours;
        float commun = 0.5f * Volume * presence * coupure * parole * Mathf.Clamp01((tempsStation - Gresille) / Monte);
        // Celui qui passait en premier garde son haut-parleur, le suivant prend l'autre
        int a = canaux[0].morceau == l.morceau ? 0 : canaux[1].morceau == l.morceau ? 1 : l.avant != null && canaux[0].morceau == l.avant ? 1 : 0;
        Jouer(canaux[a], l.morceau, l.temps, l.volume * commun);
        Jouer(canaux[1 - a], l.avant, l.tempsAvant, l.volumeAvant * commun);
        Jouer(canaux[2], l.voix, l.tempsVoix, commun);
        Regler(gresillement);
        gresillement.volume = 0.5f * Mathf.Max(Volume, 0.04f) * presence * coupure * parole;
        if (gresillement.isPlaying && !EntreDeuxStations) gresillement.Stop();
    }

    private void Jouer(Canal c, MorceauRadio m, double temps, float volume)
    {
        if (m == null || !m.Jouable || temps >= m.fichier.length - 0.02f)
        {
            if (c.morceau != null) { c.son.Stop(); c.son.clip = null; c.morceau = null; }
            return;
        }
        float t = Mathf.Max(0f, (float)temps), reel = Time.realtimeSinceStartup;
        if (c.morceau != m)
        {
            c.son.Stop();
            c.son.clip = m.fichier;
            c.morceau = m;
            c.attente = 1f;
            Lancer(c, t);
        }
        // Le disque a pris du retard, ou le jeu a ramé : on se recale, de moins en moins souvent. Deux postes voisins doivent jouer ensemble
        else if (reel - c.recale > c.attente && (!c.son.isPlaying || Mathf.Abs(c.son.time - t) > Tolerance))
        {
            float ecart = c.son.time - t;
            c.retard = c.son.isPlaying && Mathf.Abs(ecart) < 0.6f ? Mathf.Clamp(c.retard - ecart, 0f, 0.6f) : 0f;
            c.attente = Mathf.Min(8f, c.attente * 1.6f);
            Lancer(c, t);
        }
        c.son.volume = m.Gain * volume;
        Regler(c.son);
        float f = petitHautParleur ? Mathf.Min(FrequenceMax, 5200f) : FrequenceMax;
        c.etouffe.enabled = f < 21000f;
        c.etouffe.cutoffFrequency = Mathf.Clamp(f, 10f, 22000f);
    }

    private static void Lancer(Canal c, float t)
    {
        c.son.time = Mathf.Min(t + c.retard, c.son.clip.length - 0.01f);
        if (!c.son.isPlaying) c.son.Play();
        c.recale = Time.realtimeSinceStartup;
    }

    private void Regler(AudioSource s) { s.spatialBlend = 1f - Dedans; s.reverbZoneMix = 1f - Dedans; }

    private void Taire()
    {
        foreach (var c in canaux) if (c != null && c.morceau != null) { c.son.Stop(); c.son.clip = null; c.morceau = null; }
        if (gresillement != null) gresillement.Stop();
    }

    private void Preparer()
    {
        for (int i = 0; i < canaux.Length; i++)
        {
            var s = SonsDuJeu.Boucle(transform, place, null, pres, portee, i == 2 ? "Radio (voix)" : "Radio " + (i + 1), RangSon.Radio);
            s.loop = false;
            canaux[i] = new Canal { son = s, etouffe = s.gameObject.AddComponent<AudioLowPassFilter>(), recale = -10f };
            if (petitHautParleur) s.gameObject.AddComponent<AudioHighPassFilter>().cutoffFrequency = 260f;
        }
        gresillement = SonsDuJeu.Boucle(transform, place, BouclesDeTest.Gresillement, pres, portee, "Radio (grésillement)", RangSon.Radio);
        if (EntreDeuxStations) gresillement.Play();
    }

    // Les trois plus proches, en plus de celle du joueur. Les autres ne jouent rien : elles savent où elles en sont
    private static void Choisir(float dt)
    {
        if (image == Time.frameCount) return;
        image = Time.frameCount;
        parole = Mathf.MoveTowards(parole, Paroles > 0 ? SousLaParole : 1f, (1f - SousLaParole) * dt / (Paroles > 0 ? 0.3f : 1f));
        if ((oreille == null || !oreille.isActiveAndEnabled) && Time.unscaledTime >= chercheOreille)
        {
            chercheOreille = Time.unscaledTime + 0.5f;
            oreille = FindAnyObjectByType<AudioListener>();
        }
        if (oreille == null) { proches.Clear(); return; }
        Vector3 ici = oreille.transform.position;
        // Une radio déjà entendue garde un petit avantage : deux radios à égale distance n'alternent pas
        foreach (var e in toutes) e.distance = Vector3.Distance(ici, e.transform.TransformPoint(e.place)) - (proches.Contains(e) ? 2f : 0f);
        toutes.Sort((x, y) => x.distance.CompareTo(y.distance));
        int sortantes = 0, rang = 0;
        foreach (var e in toutes)
        {
            if (e.DuJoueur) { proches.Remove(e); continue; }
            bool voulue = rang < AutresMaximum && e.Marche && e.cran > 0 && e.distance < e.portee;
            if (voulue) rang++;
            else { proches.Remove(e); if (e.Joue) sortantes++; }
        }
        rang = 0;
        foreach (var e in toutes)
        {
            if (rang >= AutresMaximum) break;
            if (e.DuJoueur || !e.Marche || e.cran == 0 || e.distance >= e.portee) continue;
            rang++;
            // Celle qui s'en va finit de s'effacer avant que la nouvelle commence : jamais plus de trois
            if (!proches.Contains(e) && proches.Count + sortantes < AutresMaximum) proches.Add(e);
        }
    }
}
