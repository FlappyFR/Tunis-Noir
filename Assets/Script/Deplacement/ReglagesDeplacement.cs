using System;
using UnityEngine;

/// <summary>Façon de se déplacer. « Immobile » veut dire : aucune commande de déplacement.</summary>
public enum Allure { Immobile, Marche, Trot, Sprint, Accroupi, AccroupiRapide }

/// <summary>
/// Toutes les valeurs de déplacement (voir Docs/DEPLACEMENT.md), communes au joueur et aux PNJ.
/// Fichier utilisé par défaut : Assets/Resources/Reglages/ReglagesDeplacement.asset.
/// </summary>
[CreateAssetMenu(menuName = "Tunis Noir/Réglages du déplacement", fileName = "ReglagesDeplacement", order = 22)]
public class ReglagesDeplacement : ScriptableObject
{
    [Serializable]
    public struct LigneAllure
    {
        [Tooltip("Vitesse, en m/s.")] public float vitesse;
        [Tooltip("Rotation maximale, en degrés par seconde.")] public float rotation;
        [Tooltip("Distance à laquelle on entend les pas, en mètres.")] public float bruit;
        public LigneAllure(float v, float r, float b) { vitesse = v; rotation = r; bruit = b; }
    }

    [Header("Allures")]
    public LigneAllure marche = new LigneAllure(1.4f, 540f, 5f);
    public LigneAllure trot = new LigneAllure(4f, 400f, 12f);
    public LigneAllure sprint = new LigneAllure(6.5f, 220f, 20f);
    public LigneAllure accroupi = new LigneAllure(1.2f, 400f, 2f);
    public LigneAllure accroupiRapide = new LigneAllure(2.4f, 300f, 6f);

    [Header("Accélérer, s'arrêter, tourner")]
    [Tooltip("En m/s².")] public float acceleration = 10f;
    [Tooltip("En m/s².")] public float freinage = 14f;
    [Tooltip("L'effort monte pendant ce temps au départ, puis se relâche pendant le même temps avant la vitesse voulue, en secondes. 0 = d'un coup.")]
    [Range(0f, 0.5f)] public float douceurDepart = 0.2f;
    [Tooltip("La même chose quand il ralentit.")] [Range(0f, 0.5f)] public float douceurArret = 0.18f;
    [Tooltip("De la course à la marche : il ralentit moins fort, et fait un pas de plus sur son élan. En m/s².")] public float freinageVersLaMarche = 8f;
    [Tooltip("Fondu entre deux allures (arrêt, marche, trot, sprint, accroupi), en secondes.")] [Range(0.1f, 0.6f)] public float fonduDesAllures = 0.28f;
    [Tooltip("Temps pour revenir du sprint au trot quand le souffle est à 0, en secondes.")]
    public float retourAuTrotEssouffle = 0.5f;
    [Tooltip("En sprint, une direction plus éloignée que cet angle fait freiner, pivoter et repartir.")]
    [Range(90f, 180f)] public float angleDemiTour = 135f;
    [Tooltip("Inclinaison maximale du corps dans un virage, en degrés.")] public float inclinaisonMaximum = 12f;

    [Header("Hauteur du corps, en mètres")]
    public float hauteurDebout = 1.8f;
    public float hauteurAccroupi = 1.1f;
    public float hauteurAccroupiRapide = 1.2f;
    [Tooltip("Vitesse de changement de hauteur, en m/s.")] public float vitesseAccroupissement = 3.5f;

    [Header("Pentes et escaliers")]
    [Tooltip("Au-delà, le personnage glisse et ne peut pas monter.")] public float penteMaximum = 45f;
    [Tooltip("Hauteur maximale d'une marche, en mètres.")] public float marcheMaximum = 0.35f;
    [Tooltip("Vitesse maximale dans un escalier, en m/s, quelle que soit l'allure.")] public float vitesseEscalier = 3f;
    [Tooltip("Dans un escalier, au pas : une marche par pas, à une cadence humaine.")] public float escalierAuPas = 0.8f;
    [Tooltip("Dans un escalier, au trot : deux marches par pas.")] public float escalierAuTrot = 2f;
    [Tooltip("Dans un escalier, en sprint : deux marches par pas, très vite.")] public float escalierEnSprint = 2.7f;

    /// <summary>Vitesse maximale dans un escalier pour cette allure.</summary>
    public float VitesseEscalier(Allure a) => Mathf.Min(vitesseEscalier, a == Allure.Sprint ? escalierEnSprint : a == Allure.Trot ? escalierAuTrot : escalierAuPas);

    [Header("Souffle (de 0 à 100), par seconde")]
    public float souffleSprint = -8f;
    public float souffleAccroupiRapide = -4f;
    public float souffleTrot = 3f;
    public float souffleRepos = 12f;
    public float souffleNageLente = 2f;
    public float souffleNageRapide = -5f;
    public float souffleSuspendu = -4f;
    [Header("Souffle, par geste")]
    public float souffleSaut = -6f;
    public float souffleSeHisser = -12f;
    [Tooltip("Coût total du saut agressif, saut compris.")] public float souffleSautAgressif = -18f;
    public float souffleRattrapage = -8f;
    [Header("Souffle, seuils")]
    [Tooltip("Tombé à 0, le sprint redevient possible à partir de cette valeur.")] public float souffleReprise = 30f;
    public float souffleBas = 40f;
    public float souffleTresBas = 15f;

    [Header("Sauter et tomber")]
    [Tooltip("Gravité du jeu, en m/s².")] public float gravite = 14f;
    public float hauteurSaut = 0.6f;
    [Tooltip("Flexion des jambes avant de décoller, en secondes.")] public float flexionAvantSaut = 0.08f;
    [Tooltip("Un saut demandé un peu trop tard ou trop tôt est accepté, en secondes.")] public float toleranceSaut = 0.12f;
    [Tooltip("Correction de la trajectoire en l'air, en m/s².")] public float controleEnLair = 3f;
    public float vitesseChuteMaximum = 50f;
    [Tooltip("Chute à partir de laquelle on est blessé, en mètres.")] public float chuteSansDegat = 3f;
    [Tooltip("Chute à partir de laquelle il roule pour amortir le choc, s'il a la place devant lui, en mètres.")] public float chuteRoulade = 2.5f;
    [Tooltip("Après une roulade, sans ordre du joueur, il fait encore deux pas : il ralentit de plus en plus doucement, en ce temps, en secondes.")] public float elanApresRoulade = 1.7f;
    [Tooltip("Dégâts = ce nombre × (hauteur - 3)².")] public float degatsParMetreCarre = 12f;
    [Tooltip("Au-delà, le corps s'effondre.")] public float chuteEffondrement = 5f;

    public LigneAllure Ligne(Allure allure) => allure switch
    {
        Allure.Trot => trot,
        Allure.Sprint => sprint,
        Allure.Accroupi => accroupi,
        Allure.AccroupiRapide => accroupiRapide,
        _ => marche,
    };

    /// <summary>Vitesse gardée en montée (1 = tout). La descente ne ralentit pas.</summary>
    public static float FacteurMontee(float pente) => Mathf.Clamp01(1f - Mathf.Max(0f, pente) / 90f);

    /// <summary>Le corps se penche vers l'intérieur du virage, en degrés. rotation : en degrés par seconde.</summary>
    public float Inclinaison(float vitesse, float rotation) =>
        Mathf.Sign(rotation) * Mathf.Min(inclinaisonMaximum, 0.25f * Mathf.Atan(vitesse * Mathf.Abs(rotation) * Mathf.Deg2Rad / 9.81f) * Mathf.Rad2Deg);

    public float DegatsDeChute(float hauteur)
    {
        float trop = hauteur - chuteSansDegat;
        return trop <= 0f ? 0f : degatsParMetreCarre * trop * trop;
    }

    private static ReglagesDeplacement parDefaut;

    /// <summary>Réglages communs (dossier Resources). Des valeurs par défaut sont utilisées si le fichier a disparu.</summary>
    public static ReglagesDeplacement ParDefaut
    {
        get
        {
            if (parDefaut == null) parDefaut = Resources.Load<ReglagesDeplacement>("Reglages/ReglagesDeplacement");
            if (parDefaut == null) parDefaut = CreateInstance<ReglagesDeplacement>();
            return parDefaut;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Oublier() => parDefaut = null;
}
