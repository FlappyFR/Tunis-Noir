using System.Collections.Generic;
using UnityEngine;

/// <summary>Âge d'un modèle : aucun défaut, un seul, ou deux.</summary>
public enum AgeVehicule { Neuve, Ordinaire, TresVieille }

/// <summary>
/// La petite manie d'une voiture, toujours la même d'après son numéro personnel (docs/VIE_DE_LA_VOITURE.md, partie 3). Elle ne doit jamais se remarquer :
/// les limites sont écrites ici et rien ne les dépasse. N'agit ni sur la conduite, ni sur les dégâts, ni sur le prix. Ajouté tout seul à chaque voiture.
/// </summary>
[DefaultExecutionOrder(13)] // après Habitacle et Portiere
[DisallowMultipleComponent]
public class DefautVehicule : MonoBehaviour
{
    public enum Genre { Portiere, TableauDeBord, Siege, BoiteAGants, Aiguille, Phare, Clignotant, Ventilateur }

    // Les limites : part du moteur au ralenti, degrés, part de lumière, part de rythme, secondes entre deux bruits, tours par minute
    public const float VolumeMaximum = 0.08f, AngleMaximum = 0.5f, LumiereMaximum = 0.06f, RythmeMaximum = 0.04f, AttenteMinimum = 30f, AttenteMaximum = 90f, Bande = 200f;

    public static bool Actif { get; set; } = true;
    /// <summary>Panneau de test seulement : tout est 10 fois plus fort, donc hors limites.</summary>
    public static bool Loupe { get; set; }
    /// <summary>Panneau de test seulement : ce défaut-là, quelle que soit la voiture.</summary>
    public static Genre? Impose { get; set; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Remettre() { Actif = true; Loupe = false; Impose = null; }

    private static float Force => !Actif ? 0f : Mathf.Clamp01(ReglagesVieVoiture.ParDefaut.forceDefauts) * (Loupe ? 10f : 1f);

    private readonly List<Genre> liste = new List<Genre>(2);
    private int numero;
    private Habitacle habitacle;
    private SonHabitacle cabine;
    private LectureConduite conduite;
    private SonMoteur moteur;
    private Portiere[] portes = new Portiere[0];
    private readonly float[] pointe = new float[4], angles = new float[4], charges = new float[8];
    private float prochain, fremit, milieu;
    private AudioSource plastique, rauque;

    /// <summary>Bruits joués (tests), et volume du dernier.</summary>
    public int Bruits { get; private set; }
    public float DernierVolume { get; private set; }
    public Genre DernierBruit { get; private set; }
    /// <summary>Le régime où le plastique frémit, à 100 tours près.</summary>
    public float RegimeDuPlastique { get { Choisir(); return milieu; } }
    /// <summary>Prochain bruit possible, en secondes de jeu.</summary>
    public float Prochain { get => prochain; set => prochain = value; }

    public IReadOnlyList<Genre> Liste { get { Choisir(); return liste; } }
    public bool A(Genre g) { if (Impose is { } i) return i == g; Choisir(); return liste.Contains(g); }

    /// <summary>Part de lumière du phare gauche.</summary>
    public float PhareGauche => A(Genre.Phare) ? 1f - LumiereMaximum * Force : 1f;
    /// <summary>Rythme des clignotants : 1 = normal.</summary>
    public float RythmeDesClignotants => A(Genre.Clignotant) ? 1f + RythmeMaximum * Force : 1f;
    /// <summary>Décalage de l'aiguille de l'essence, en degrés : elle ne s'écarte jamais de plus de la moitié de la limite.</summary>
    public float TrembleDeLAiguille => conduite != null && conduite.MoteurAllume && conduite.Regime < 1300f && A(Genre.Aiguille)
        ? (Mathf.Clamp01(Mathf.PerlinNoise(Time.time * 13f, 8f)) - 0.5f) * AngleMaximum * Force : 0f;

    private void Awake()
    {
        TryGetComponent(out habitacle);
        TryGetComponent(out conduite);
        TryGetComponent(out moteur);
        for (int i = 0; i < charges.Length; i++) charges[i] = -1f;
    }

    private void Start() => TryGetComponent(out cabine); // ajouté après nous

    private void Choisir()
    {
        int n = IdentiteVehicule.De(this).Numero;
        if (n == numero) return;
        numero = n;
        liste.Clear();
        var age = habitacle != null && habitacle.Fiche != null ? habitacle.Fiche.age : AgeVehicule.Ordinaire;
        uint h = Melanger((uint)n);
        milieu = 1500f + (h >> 8) % 1500u;
        int nombre = System.Enum.GetValues(typeof(Genre)).Length;
        if (age == AgeVehicule.Neuve) return;
        liste.Add((Genre)(h % nombre));
        if (age == AgeVehicule.TresVieille) liste.Add((Genre)((h % nombre + 1u + (h >> 16) % (nombre - 1)) % nombre));
    }
    private static uint Melanger(uint x) { x ^= x >> 16; x *= 0x7feb352d; x ^= x >> 15; x *= 0x846ca68b; return x ^ x >> 16; }

    // ------------------------------------------------------------------
    // Les bruits : très faibles, et jamais deux en moins de 30 secondes
    // ------------------------------------------------------------------

    private float Volume => moteur == null ? 0f : Mathf.Min(1f, VolumeMaximum * moteur.VolumeAuRalenti * Force);

    private bool Peut(Genre g) => Time.time >= prochain && Force > 0f && A(g);
    private void Note(Genre g) { prochain = Time.time + Random.Range(AttenteMinimum, AttenteMaximum); Bruits++; DernierVolume = Volume; DernierBruit = g; }
    private void Bruit(Genre g, SonVarie son, Vector3 place)
    {
        if (!Peut(g)) return;
        SonsDuJeu.Jouer(son, transform.TransformPoint(place), 2.4f, 12f, Volume, transform, 1f, RangSon.Defauts);
        Note(g);
    }

    /// <summary>Quelqu'un vient de s'asseoir (voir EntreeSortie).</summary>
    public void SAssoit(int cote) => Bruit(Genre.Siege, ReglagesVieVoiture.ParDefaut.defautSiege, new Vector3(0.37f * cote, 0.45f, -0.1f));

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f || conduite == null) return;
        var r = ReglagesVieVoiture.ParDefaut;
        if (A(Genre.Portiere)) Portieres(r, dt);
        bool dedans = cabine != null && cabine.JoueurDedans;

        // Un plastique qui frémit dans une bande de 200 tours, une seconde au plus
        bool bande = dedans && conduite.MoteurAllume && Mathf.Abs(conduite.Regime - RegimeDuPlastique) < Bande * 0.5f;
        if (bande && fremit <= 0f && Peut(Genre.TableauDeBord)) { fremit = 1f; Note(Genre.TableauDeBord); }
        fremit = bande && A(Genre.TableauDeBord) ? Mathf.Max(0f, fremit - dt) : 0f;
        Continu(ref plastique, r.defautPlastique, fremit > 0f ? Volume : 0f, 1f, new Vector3(0.1f, 0.85f, 0.6f), dt / 0.12f, "Plastique");

        // La boîte à gants, sur une grosse bosse
        if (dedans && A(Genre.BoiteAGants)) Bosses(r, dt);

        // Le ventilateur : le même souffle, un peu plus grave, par-dessous
        Continu(ref rauque, moteur != null ? moteur.Ventilateur : null, moteur != null && moteur.VentilateurTourne && A(Genre.Ventilateur) ? Volume : 0f, 0.93f, moteur != null ? moteur.Avant : Vector3.zero, dt / 1.2f, "Ventilateur rauque");
    }

    // Une charnière qui grince quand l'ouverture se termine
    private void Portieres(ReglagesVieVoiture r, float dt)
    {
        if (portes.Length == 0 || Time.frameCount % 30 == 0) portes = GetComponents<Portiere>();
        for (int i = 0; i < Mathf.Min(portes.Length, pointe.Length); i++)
        {
            // Mesurée ici : tenue par une main, la portière n'a pas d'élan à elle
            float v = (portes[i].Angle - angles[i]) / dt;
            angles[i] = portes[i].Angle;
            if (portes[i].Fermee) { pointe[i] = 0f; continue; }
            if (v <= 0f) continue;
            pointe[i] = Mathf.Max(pointe[i], v);
            if (portes[i].Angle < 15f || v > pointe[i] * 0.4f && portes[i].Angle < portes[i].Maximum - 3f) continue;
            Bruit(Genre.Portiere, r.defautPortiere, new Vector3(0.8f * portes[i].Cote, 0.7f, 0.9f));
            pointe[i] = float.PositiveInfinity; // une fois par ouverture
        }
    }

    private void Bosses(ReglagesVieVoiture r, float dt)
    {
        for (int i = 0; i < Mathf.Min(conduite.NombreDeRoues, charges.Length); i++)
        {
            float c = conduite.Roue(i).charge;
            if (charges[i] < 0f) charges[i] = c;
            float saut = c - charges[i];
            charges[i] += saut * (1f - Mathf.Exp(-dt / 0.25f));
            if (saut > ReglagesVitesse.ParDefaut.bosse.y && conduite.VitesseKmh > 5f) Bruit(Genre.BoiteAGants, r.defautGants, new Vector3(0.4f, 0.65f, 0.55f));
        }
    }

    private void Continu(ref AudioSource s, AudioClip fichier, float volume, float hauteur, Vector3 place, float pas, string nom)
    {
        if (fichier == null || (s == null && volume <= 0f)) return;
        if (s == null) { s = SonsDuJeu.Boucle(transform, place, fichier, 2.4f, 12f, nom, RangSon.Defauts); s.volume = 0f; }
        s.volume = Mathf.MoveTowards(s.volume, volume, pas * Mathf.Max(volume, 0.01f));
        s.pitch = hauteur;
        if (s.volume > 0f && !s.isPlaying) s.Play();
        else if (s.volume <= 0f && s.isPlaying) s.Stop();
    }

    private void OnDisable() { if (plastique != null) plastique.Stop(); if (rauque != null) rauque.Stop(); }
}
