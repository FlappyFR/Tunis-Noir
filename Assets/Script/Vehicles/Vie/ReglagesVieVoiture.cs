using UnityEngine;

/// <summary>
/// Toutes les valeurs de docs/VIE_DE_LA_VOITURE.md : sons, pneus, feux, soleil, chaleur, défauts.
/// Fichier utilisé par défaut : Assets/Resources/Reglages/ReglagesVieVoiture.asset.
/// </summary>
[CreateAssetMenu(menuName = "Tunis Noir/Réglages de la vie de la voiture", fileName = "ReglagesVieVoiture", order = 34)]
public class ReglagesVieVoiture : ScriptableObject
{
    [Header("Moteur")]
    [Tooltip("De « relâché » à « en charge », en secondes.")] public float passageDeCharge = 0.1f;
    [Tooltip("Voitures au son complet, en plus de celle du joueur.")] public int voituresCompletes = 3;
    [Tooltip("Voitures suivantes, à deux boucles.")] public int voituresSimples = 6;
    [Tooltip("Rien au-delà, en mètres.")] public float porteeDuMoteur = 60f;
    [Tooltip("Depuis l'habitacle, vitres fermées : rien au-dessus, en Hz.")] public float etouffe = 2500f;
    [Tooltip("Vitesse du son, en m/s, pour les voitures qu'on croise.")] public float vitesseDuSon = 343f;

    [Header("Quand il refroidit")]
    [Tooltip("Après tant de secondes de conduite.")] public float chaudApres = 180f;
    public int tics = 25;
    [Tooltip("Attente avant le tic n = x × y puissance n, en secondes.")] public Vector2 attenteDesTics = new Vector2(0.8f, 1.12f);
    [Tooltip("On ne les entend plus au-delà, en mètres.")] public float porteeDesTics = 3f;
    [Tooltip("Le ventilateur tourne encore tant de secondes…")] public float dureeDuVentilateur = 20f;
    [Tooltip("… s'il fait au moins tant de degrés.")] public float chaleurDuVentilateur = 33f;

    [Header("Rues qui résonnent")]
    [Tooltip("Longueur des rayons, en mètres.")] public float rayonDeResonance = 12f;
    [Tooltip("Façades des deux côtés, ruelle, tunnel.")] public Vector3 resonances = new Vector3(0.12f, 0.22f, 0.35f);
    [Tooltip("Une ruelle fait moins de x mètres entre les murs, une rue ordinaire plus de y.")] public Vector2 largeurs = new Vector2(5.5f, 9f);
    [Tooltip("Elle change en tant de secondes.")] public float passageDeResonance = 0.3f;

    [Header("Pneus")]
    [Tooltip("Boucles de 3 secondes : l'avertissement, le chant, le crissement.")] public AudioClip pneuMurmure;
    public AudioClip pneuChante, pneuCrisse;
    [Range(0f, 1f)] public float volumeDesPneus = 0.6f;
    [Tooltip("Premier murmure à x de glissement, plein volume à y. 1 = la limite.")] public Vector2 glissementDuSon = new Vector2(0.6f, 1.2f);
    [Tooltip("Rien sous x km/h, tout à partir de y.")] public Vector2 vitesseDesPneus = new Vector2(5f, 25f);
    [Tooltip("Hauteur du son : tant de moins pour une roue deux fois plus chargée.")] [Range(0f, 0.2f)] public float hauteurSelonCharge = 0.08f;
    public float porteeDesPneus = 60f;
    [Tooltip("Un point de la trace tous les tant de mètres.")] public float pasDesTraces = 0.25f;
    [Tooltip("Une trace reste x secondes, puis s'efface en y.")] public Vector2 dureeDesTraces = new Vector2(300f, 60f);
    [Tooltip("La gomme se pose sur le grain de cette image de route.")] public Texture2D grainDesTraces;
    [Tooltip("Fumée au-dessus de ce glissement…")] public float glissementDeLaFumee = 1.3f;
    [Tooltip("… tenu pendant tant de secondes.")] public float attenteDeLaFumee = 0.3f;
    public float bouffeesParRoue = 10f, dureeDeLaFumee = 1.5f;

    private static ReglagesVieVoiture parDefaut;
    public static ReglagesVieVoiture ParDefaut
    {
        get
        {
            if (parDefaut == null) parDefaut = Resources.Load<ReglagesVieVoiture>("Reglages/ReglagesVieVoiture");
            if (parDefaut == null) parDefaut = CreateInstance<ReglagesVieVoiture>();
            return parDefaut;
        }
    }
}
