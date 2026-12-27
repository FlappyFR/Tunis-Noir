using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Le moteur, tel qu'on l'entend : de vraies boucles à plusieurs régimes, accordées et fondues entre elles, en charge ou pied levé, à l'avant, l'échappement à l'arrière.
/// Lit la conduite, ne la change jamais. Son complet pour le joueur et les plus proches, deux boucles pour les suivantes, rien au loin.
/// </summary>
[DefaultExecutionOrder(16)] // après LectureConduite, EquipementVoiture et SonHabitacle
[RequireComponent(typeof(LectureConduite))]
[DisallowMultipleComponent]
public class SonMoteur : MonoBehaviour
{
    public static bool Actif { get; set; } = true;

    private enum Detail { Rien, Simple, Complet }

    private static readonly List<SonMoteur> tous = new List<SonMoteur>();
    private static float prochainTri;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Remettre() { Actif = true; tous.Clear(); prochainTri = 0f; }

    [SerializeField] private FicheSonMoteur fiche;

    private LectureConduite c;
    private SonHabitacle habitacle;
    private EquipementVoiture equipement;
    private readonly Vilebrequin arbre = new Vilebrequin();
    private FicheSonMoteur.Boucle[] devant;        // en charge, puis pied levé
    private VoixMoteur voixAvant, voixArriere;
    private AudioSource siffle, ventilateur;
    private Detail detail;
    private float presence, enCharge, regime, depuisAllumage = 99f, depuisArret = 99f, leve, ralenti = 850f, rang;
    private float marche, finVentilateur = -1f, prochainTic, distance, doppler = 1f;
    private int tic = -1;
    private bool allume, premiere = true;
    private Vector3 avant, arriere;

    /// <summary>Régime entendu, en tours par minute.</summary>
    public float Regime => regime;
    /// <summary>0 = pied levé, 1 = en charge.</summary>
    public float Charge => enCharge;
    public float Doppler => doppler;
    /// <summary>Tics de refroidissement déjà faits (-1 = aucun en cours).</summary>
    public int Tics => tic;
    public bool VentilateurTourne => Time.time < finVentilateur;
    /// <summary>Secondes de conduite depuis le dernier démarrage (les essais l'avancent).</summary>
    public float TempsDeMarche { get => marche; set => marche = value; }
    /// <summary>Le moteur et l'échappement, dans le repère de la voiture.</summary>
    public Vector3 Avant => avant;
    /// <summary>Volume de la boucle au ralenti : les petits défauts se mesurent par rapport à lui.</summary>
    public float VolumeAuRalenti => fiche == null ? 0f : fiche.volume * 0.62f * 0.9f * Mathf.Pow(10f, fiche.niveauRelache.Evaluate(ralenti) / 20f);
    public AudioClip Ventilateur => fiche != null ? fiche.ventilateur : null;
    public Vector3 Arriere => arriere;
    /// <summary>Régime et accélérateur imposés, pour les essais seulement.</summary>
    public (float regime, float gaz)? Impose { get; set; }
    public bool Complet => detail == Detail.Complet;
    public bool Entendu => presence > 0f;
    /// <summary>L'ancien son de moteur, à une seule boucle, n'a plus lieu d'être.</summary>
    public bool Remplace => Actif && isActiveAndEnabled && fiche != null;

    /// <summary>Boucles qui jouent : nom, volume, hauteur.</summary>
    public IEnumerable<(string nom, float volume, float hauteur)> Boucles()
    {
        if (voixAvant != null && voixAvant.Son.isPlaying) for (int i = 0; i < devant.Length; i++) if (voixAvant.Volume(i) > 0f) yield return (devant[i].nom, voixAvant.Volume(i), regime * doppler / devant[i].tours);
        if (voixArriere != null && voixArriere.Son.isPlaying) for (int i = 0; i < fiche.echappement.Length; i++) if (voixArriere.Volume(i) > 0f) yield return (fiche.echappement[i].nom, voixArriere.Volume(i), regime * doppler / fiche.echappement[i].tours);
        if (siffle != null && siffle.isPlaying) yield return ("sifflement", siffle.volume, siffle.pitch);
        if (ventilateur != null && ventilateur.isPlaying) yield return ("ventilateur", ventilateur.volume, 1f);
    }
    public int NombreDeBoucles { get { int n = 0; foreach (var _ in Boucles()) n++; return n; } }

    private void Awake()
    {
        c = GetComponent<LectureConduite>();
        if (fiche == null) fiche = FicheSonMoteur.ParDefaut;
        if (fiche == null) { enabled = false; return; }
        devant = System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Concat(fiche.charge, fiche.relache));
        Vector3 centre = new Vector3(0f, 0.6f, 0f), taille = new Vector3(1.7f, 1.4f, 4.4f);
        if (TryGetComponent<BoxCollider>(out var b)) (centre, taille) = (b.center, b.size);
        avant = new Vector3(centre.x, 0.6f, centre.z + taille.z * 0.33f);
        arriere = new Vector3(centre.x - taille.x * 0.25f, 0.3f, centre.z - taille.z * 0.48f);
    }

    private void Start()
    {
        TryGetComponent(out habitacle);
        TryGetComponent(out equipement);
        if (TryGetComponent<Habitacle>(out var h) && h.Fiche != null) ralenti = h.Fiche.ralenti;
        regime = ralenti;
    }

    private void OnEnable() { tous.Add(this); if (c != null) c.RapportChange += SurRapport; }
    private void OnDisable() { tous.Remove(this); c.RapportChange -= SurRapport; Taire(); }

    private void SurRapport(int ancien, int nouveau)
    {
        if (!c.MoteurAllume || detail == Detail.Rien) return;
        if (nouveau > 0 && ancien > 0) leve = 0.28f;
        if (Actif && detail == Detail.Complet && fiche != null) SonsDuJeu.Jouer(fiche.levier, transform.TransformPoint(0f, 0.6f, 0.2f), 1f, 12f, 1f, transform, 1f, RangSon.Moteur);
    }

    // Qui a droit à quoi : le joueur, puis les plus proches
    private static void Trier()
    {
        if (Time.unscaledTime < prochainTri) return;
        prochainTri = Time.unscaledTime + 0.2f;
        var oeil = OeilDuJoueur.Camera;
        var r = ReglagesVieVoiture.ParDefaut;
        foreach (var m in tous) m.distance = oeil == null ? float.PositiveInfinity : m.DuJoueur ? -1f : Vector3.Distance(oeil.transform.position, m.transform.position) - (m.detail == Detail.Complet ? 2f : 0f);
        tous.Sort((x, y) => x.distance.CompareTo(y.distance));
        int n = 0;
        foreach (var m in tous)
        {
            bool compte = m.allume || m.depuisArret < 2f;
            if (!compte) { m.detail = m.distance < r.porteeDuMoteur ? Detail.Simple : Detail.Rien; continue; }
            m.rang = n;
            m.detail = m.distance > r.porteeDuMoteur ? Detail.Rien : m.DuJoueur || n < r.voituresCompletes ? Detail.Complet : n < r.voituresCompletes + r.voituresSimples ? Detail.Simple : Detail.Rien;
            if (!m.DuJoueur) n++;
        }
    }

    private bool DuJoueur => habitacle != null ? habitacle.JoueurDedans : c.Voiture.HasDriver && !c.Voiture.AIControlled;

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f || fiche == null) return;
        Trier();
        bool veut = c.MoteurAllume || Impose != null;
        if (veut != allume)
        {
            allume = veut;
            if (allume) { depuisAllumage = premiere && c.Voiture.AIControlled ? 99f : 0f; marche = 0f; tic = -1; finVentilateur = -1f; }
            else { depuisArret = 0f; Refroidir(); }
        }
        premiere = false;
        depuisAllumage += dt; depuisArret += dt; leve -= dt;
        if (allume) marche += dt;
        Refroidissement();

        if (!Actif) { Taire(); return; }
        // Couper le contact : deux ou trois tours irréguliers, puis plus rien
        const float mourir = 0.75f;
        bool meurt = !allume && depuisArret < mourir;
        presence = Mathf.MoveTowards(presence, detail != Detail.Rien && (allume || meurt) ? 1f : 0f, dt / (meurt || allume ? 0.2f : 0.04f));
        if (presence <= 0f) { Taire(false); return; }

        float gaz = Impose?.gaz ?? c.Accelerateur, voulu = Impose?.regime ?? Mathf.Max(ralenti * 0.9f, c.Regime);
        float souffle = 1f;
        if (Impose == null)
        {
            // Il accroche, monte un peu, puis se pose au ralenti en une seconde
            if (depuisAllumage < 1f) voulu = Mathf.Max(voulu, ralenti) + 700f * Mathf.Sin(Mathf.Clamp01(depuisAllumage / 0.9f) * Mathf.PI) * (1f - depuisAllumage);
            // Au ralenti, un vieux moteur n'est jamais tout à fait régulier
            else if (voulu < ralenti * 1.3f) voulu *= 1f + 0.018f * (Mathf.PerlinNoise(Time.time * 1.7f, GetHashCode() % 97) - 0.5f);
        }
        if (meurt)
        {
            float t = depuisArret / mourir;
            voulu = Mathf.Lerp(regime > ralenti ? ralenti : ralenti, 230f, t);
            souffle = (1f - t) * (0.55f + 0.45f * Mathf.Cos(depuisArret * Mathf.PI * 2f * 4f)); // trois hoquets
            gaz = 0f;
        }
        regime = voulu;
        // Le pied se lève pendant qu'on change de rapport
        float pied = leve > 0f ? 0f : Mathf.Clamp01(gaz * 1.25f);
        enCharge = Mathf.MoveTowards(enCharge, pied, dt / ReglagesVieVoiture.ParDefaut.passageDeCharge);
        MesurerDoppler(dt);
        arbre.tours = regime * doppler;

        float haut = Mathf.InverseLerp(ralenti, 6000f, regime);
        // Il force : à bas régime et pleins gaz, le son est plus plein avant que la voiture n'avance
        float force = enCharge * (1f - haut);
        float general = fiche.volume * presence * souffle * Mathf.Lerp(0.62f, 1f, Mathf.Max(haut, enCharge * 0.75f))
                      * Mathf.Pow(10f, Mathf.Lerp(fiche.niveauRelache.Evaluate(regime), fiche.niveauEnCharge.Evaluate(regime), enCharge) / 20f);
        // Au ralenti, « en charge » et « relâché » sont le même son : pas de creux
        float partRelache = Mathf.Lerp(0.9f, fiche.partRelache, Mathf.InverseLerp(ralenti * 1.1f, ralenti * 2.2f, regime));
        // cos et sin : la puissance reste la même pendant le passage
        float a = enCharge * Mathf.PI * 0.5f;
        if (voixAvant == null) voixAvant = VoixMoteur.Creer(transform, avant, "Moteur avant", 2.4f, ReglagesVieVoiture.ParDefaut.porteeDuMoteur, arbre, devant);
        int n = fiche.charge.Length;
        if (detail == Detail.Complet)
        {
            if (voixArriere == null) voixArriere = VoixMoteur.Creer(transform, arriere, "Échappement", 2.4f, ReglagesVieVoiture.ParDefaut.porteeDuMoteur, arbre, fiche.echappement);
            Regler(voixAvant, fiche.charge, 0, general * Mathf.Sin(a));
            Regler(voixAvant, fiche.relache, n, general * partRelache * Mathf.Cos(a));
            Regler(voixArriere, fiche.echappement, 0, general * fiche.partEchappement * Mathf.Lerp(0.55f, 1f, enCharge) * (1f + 0.35f * force));
        }
        else
        {
            bool plein = enCharge > 0.5f;
            Regler(voixAvant, fiche.charge, 0, plein ? general : 0f);
            Regler(voixAvant, fiche.relache, n, plein ? 0f : general * partRelache);
            if (voixArriere != null) Regler(voixArriere, fiche.echappement, 0, 0f);
        }
        int priorite = Mathf.Min(255, 60 + (DuJoueur ? 0 : 4 + (int)rang * 4));
        voixAvant.Son.priority = priorite;
        voixAvant.Suivre();
        if (voixArriere != null) { voixArriere.Son.priority = priorite + 2; voixArriere.Suivre(); }
        // Les pignons droits de la marche arrière
        float recule = detail == Detail.Complet && c.Rapport < 0 ? Mathf.InverseLerp(0.4f, 4f, Mathf.Abs(c.Vitesse)) : 0f;
        Continu(ref siffle, fiche.siffle, fiche.volumeDuSifflement * recule * presence, Mathf.Clamp(regime / Mathf.Max(1f, fiche.toursDuSifflement), 0.2f, 1.6f) * doppler, avant, 1.5f, 30f, RangSon.Moteur, dt / 0.15f, "Sifflement");
    }

    // Les deux boucles qui entourent le régime. cos et sin : à mi-chemin, chacune à 71 %
    private void Regler(VoixMoteur voix, FicheSonMoteur.Boucle[] l, int premier, float volume)
    {
        if (l.Length == 0) return;
        int i = 0;
        while (i < l.Length - 2 && regime > l[i + 1].tours) i++;
        int j = Mathf.Min(i + 1, l.Length - 1);
        float t = j == i ? 0f : Mathf.Clamp01((regime - l[i].tours) / (l[j].tours - l[i].tours));
        for (int k = 0; k < l.Length; k++)
        {
            float v = volume * (k == i ? Mathf.Cos(t * Mathf.PI * 0.5f) : k == j ? Mathf.Sin(t * Mathf.PI * 0.5f) : 0f);
            voix.Volume(premier + k, v < 0.0008f ? 0f : v);
        }
    }

    private void Continu(ref AudioSource s, AudioClip fichier, float volume, float hauteur, Vector3 place, float pres, float loin, RangSon rangSon, float pas, string nom)
    {
        if (fichier == null || (s == null && volume <= 0f)) return;
        if (s == null) { s = SonsDuJeu.Boucle(transform, place, fichier, pres, loin, nom, rangSon); s.volume = 0f; }
        s.volume = Mathf.MoveTowards(s.volume, volume, pas);
        s.pitch = hauteur;
        if (s.volume > 0f && !s.isPlaying) s.Play();
        else if (s.volume <= 0f && s.isPlaying) s.Stop();
    }

    // Une voiture qu'on croise : plus aiguë en arrivant, plus grave en partant. Calculé ici, à partir des vraies vitesses, donc sans à-coups
    private void MesurerDoppler(float dt)
    {
        float but = 1f;
        var oeil = OeilDuJoueur.Camera;
        if (!DuJoueur && oeil != null)
        {
            Vector3 vers = oeil.transform.position - transform.position;
            float d = vers.magnitude, son = ReglagesVieVoiture.ParDefaut.vitesseDuSon;
            Vector3 ecoute = oeil.TryGetComponent<CarCamera>(out var k) && k.isActiveAndEnabled && k.Car != null ? k.Car.GetComponent<Rigidbody>().linearVelocity : Vector3.zero;
            if (d > 0.5f) but = (son - Vector3.Dot(ecoute, vers / d)) / Mathf.Max(100f, son - Vector3.Dot(c.Corps.linearVelocity, vers / d));
        }
        doppler = Mathf.Lerp(doppler, Mathf.Clamp(but, 0.75f, 1.35f), 1f - Mathf.Exp(-dt / 0.05f));
    }

    private void Taire(bool toutDeSuite = true)
    {
        presence = 0f;
        if (voixAvant != null) voixAvant.Arreter();
        if (voixArriere != null) voixArriere.Arreter();
        if (siffle != null) siffle.Stop();
        if (toutDeSuite && ventilateur != null) ventilateur.Stop();
    }

    // ------------------------------------------------------------------
    // Moteur coupé : le métal se contracte
    // ------------------------------------------------------------------

    private void Refroidir()
    {
        var r = ReglagesVieVoiture.ParDefaut;
        if (marche < r.chaudApres) return;
        tic = 0;
        prochainTic = Time.time + r.attenteDesTics.x;
        if (Climat.Maintenant.temperature >= r.chaleurDuVentilateur) finVentilateur = Time.time + r.dureeDuVentilateur;
    }

    private void Refroidissement()
    {
        var r = ReglagesVieVoiture.ParDefaut;
        Vector3 place = avant;
        if (Actif) Continu(ref ventilateur, fiche.ventilateur, VentilateurTourne && distance < 30f ? fiche.volumeDuVentilateur : 0f, 1f, place, 1.5f, 20f, RangSon.Defauts, Time.deltaTime / 1.2f, "Ventilateur");
        if (tic < 0 || Time.time < prochainTic) return;
        if (Actif) SonsDuJeu.Jouer(fiche.tic, transform.TransformPoint(place), 0.5f, r.porteeDesTics, 1f, transform, 1f, RangSon.Defauts);
        tic++;
        prochainTic = Time.time + r.attenteDesTics.x * Mathf.Pow(r.attenteDesTics.y, tic);
        if (tic >= r.tics) tic = -1;
    }
}
