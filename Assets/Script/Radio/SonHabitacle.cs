using UnityEngine;

/// <summary>
/// Le son d'une voiture vu de dehors : tout fermé, on n'entend que les basses ; vitre ouverte, plus clair ; portière ouverte, presque tout.
/// Dedans, le son est clair et en stéréo, même si la caméra est dehors. Relie aussi la radio à la voiture : contact, démarreur, chocs.
/// </summary>
[DefaultExecutionOrder(14)] // après Portiere et EquipementVoiture
[RequireComponent(typeof(Habitacle), typeof(EmetteurRadio))]
[DisallowMultipleComponent]
public class SonHabitacle : MonoBehaviour
{
    public const float Fermee = 700f, Grande = 8000f;
    [Tooltip("Passage de dedans à dehors, en secondes.")] [SerializeField] private float transition = 0.4f;

    private static PlayerVehicleInteraction joueur;
    private static float chercheJoueur;

    private Habitacle h;
    private EmetteurRadio radio;
    private EquipementVoiture equipement;
    private VehicleDetachableParts pieces;
    private VehicleGlassDamage vitres;
    private CorpsConducteur corps;
    private bool verreCasse, aLui;
    private float dernierChoc = -10f, plusFort;

    /// <summary>0 = tout fermé, 0,5 = vitre ouverte, 1 = portière ouverte. La plus grande ouverture de la voiture.</summary>
    public float Ouverture { get; private set; }
    /// <summary>Le joueur est assis dans cette voiture.</summary>
    public bool JoueurDedans { get; private set; }

    /// <summary>frequenceMax = 700 × (8000 / 700) ^ ouverture</summary>
    public static float Frequence(float ouverture) => Fermee * Mathf.Pow(Grande / Fermee, Mathf.Clamp01(ouverture));

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { joueur = null; chercheJoueur = 0f; }

    private void Awake()
    {
        h = GetComponent<Habitacle>();
        radio = GetComponent<EmetteurRadio>();
        TryGetComponent(out equipement);
        TryGetComponent(out pieces);
        TryGetComponent(out vitres);
        // La voiture du joueur garde son dernier réglage ; les autres ont leurs goûts
        aLui = !name.Contains("(Clone)");
        var dernier = aLui ? HorlogeRadio.Dernier(name) : null;
        var f = h.Fiche;
        if (dernier != null) radio.Regler(CatalogueRadio.ParDefaut.Trouver(dernier.station), dernier.cran, dernier.allumee);
        else if (f != null) radio.Regler(f.stationDeDepart, f.cranDeDepart, Random.value < f.radioAllumee);
    }

    private void OnEnable()
    {
        radio.Change += Retenir;
        if (equipement != null) equipement.Demarre += SurDemarreur;
        if (vitres != null) vitres.GlassChanged += SurVitre;
    }

    private void OnDisable()
    {
        radio.Change -= Retenir;
        if (equipement != null) equipement.Demarre -= SurDemarreur;
        if (vitres != null) vitres.GlassChanged -= SurVitre;
    }

    private void Retenir() { if (aLui && JoueurDedans) HorlogeRadio.Retenir(name, radio.Station, radio.Cran, radio.Allumee); }
    private void SurDemarreur() => radio.Couper(0.3f);
    private void SurVitre(string nom, VehicleGlassState etat) { if (etat == VehicleGlassState.Broken && !nom.Contains("Light")) verreCasse = true; }

    // Plusieurs contacts en moins de 0,3 s sont un seul choc : le plus fort
    private void OnCollisionEnter(Collision c)
    {
        float force = c.impulse.magnitude / Mathf.Max(1f, h.Conduite.Corps.mass);
        if (Time.time - dernierChoc > 0.3f) { dernierChoc = Time.time; plusFort = 0f; }
        if (force <= plusFort) return;
        // Pas deux tirages au sort pour le même choc
        if (plusFort <= 12f) radio.Choc(force);
        plusFort = force;
    }

    private float Ouvert(int cote)
    {
        var p = Portiere.De(h, cote);
        if (p == null) return 0f;
        if (!p.Existe) return 1f; // arrachée
        float porte = p.Maximum > 1f ? Mathf.Clamp01(p.Angle / p.Maximum) : 0f;
        return Mathf.Max(porte, equipement != null ? equipement.VitreOuverte(cote) * 0.5f : 0f);
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        if (joueur == null && Time.time >= chercheJoueur) { chercheJoueur = Time.time + 1f; joueur = FindAnyObjectByType<PlayerVehicleInteraction>(); corps = null; }
        if (joueur != null && (corps == null || corps.gameObject != joueur.gameObject)) joueur.TryGetComponent(out corps);
        JoueurDedans = corps != null && corps.isActiveAndEnabled && corps.Voiture == h;

        Ouverture = h.Fiche == null ? 0f : Mathf.Max(verreCasse ? 0.5f : 0f, Mathf.Max(Ouvert(-1), Ouvert(1)));
        radio.DuJoueur = JoueurDedans;
        radio.Dedans = Mathf.MoveTowards(radio.Dedans, JoueurDedans ? 1f : 0f, dt / transition);
        // Du dehors au dedans, l'oreille entend monter les aigus régulièrement : en octaves, pas en hertz
        radio.FrequenceMax = Mathf.Exp(Mathf.Lerp(Mathf.Log(Frequence(Ouverture)), Mathf.Log(22000f), radio.Dedans));
        radio.Alimentee = equipement == null || equipement.Contact;
    }
}
