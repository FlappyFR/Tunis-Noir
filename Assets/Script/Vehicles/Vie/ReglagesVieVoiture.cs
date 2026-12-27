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

    [Header("Feux")]
    [Tooltip("Une ampoule s'allume en x secondes et s'éteint en y.")] public Vector2 tempsDAmpoule = new Vector2(0.08f, 0.2f);
    [Tooltip("Clignotants : battements par minute.")] public float battements = 85f;
    [Tooltip("Un PNJ met son clignotant tant de mètres avant le carrefour.")] public float clignoteAvant = 30f;
    [Tooltip("Au plus fort du faisceau : croisement, route.")] public Vector2 puissanceDesPhares = new Vector2(1800f, 3200f);
    [Tooltip("En mètres : croisement, route.")] public Vector2 porteeDesPhares = new Vector2(80f, 160f);
    [Tooltip("Angle total du faisceau, en degrés.")] public float ouvertureDesPhares = 76f;
    [Tooltip("Forme du faisceau : croisement (coupé net sous l'horizon), route.")] public Texture2D[] faisceaux = new Texture2D[2];
    [Tooltip("Vers le sol, en degrés : croisement, route.")] public Vector2 plongee = new Vector2(2.5f, 0.6f);
    [Tooltip("Le faisceau plonge de tant de degrés quand on freine à 1 g, et se relève un peu quand on accélère.")] public float piqueAuFreinage = 1.1f;
    [Tooltip("Rayon des halos la nuit, en mètres : phare, stop et clignotant, feu rouge.")] public Vector3 halos = new Vector3(0.55f, 0.28f, 0.17f);
    [Tooltip("Un halo ne descend pas sous ce rayon, en pixels (écran de 1080 lignes).")] public float haloMinimum = 4.2f;
    [Tooltip("Les halos s'effacent de x à y mètres.")] public Vector2 porteeDesHalos = new Vector2(260f, 420f);
    [Tooltip("Lueur du tableau de bord sur les mains et le menton.")] public float lueurDuTableau = 0.035f;
    [Tooltip("Au démarrage, les lampes baissent de cette part…")] [Range(0f, 0.5f)] public float baisseAuDemarrage = 0.15f;
    [Tooltip("… pendant tant de secondes.")] public float dureeDeLaBaisse = 0.6f;
    [Tooltip("Voitures de la circulation avec une ampoule grillée : une sur quarante.")] [Range(0f, 1f)] public float partAmpouleGrillee = 1f / 40f;
    [Tooltip("Choc, en m/s, qui peut abîmer un phare.")] public float chocDuPhare = 4f;
    [Tooltip("Choc, en m/s, qui met les feux de détresse.")] public float chocDeDetresse = 8f;
    [Tooltip("Une bosse : accélération verticale, en m/s².")] public float bosse = 3.5f;

    [Header("Soleil")]
    [Tooltip("Il éblouit sous cette hauteur, en degrés…")] public float soleilBas = 20f;
    [Tooltip("… et à moins de tant de degrés de la direction de la voiture.")] public float soleilDeFace = 25f;
    [Tooltip("Un immeuble plus loin ne cache plus le soleil, en mètres.")] public float porteeDuSoleil = 250f;
    [Range(0f, 1.5f)] public float forceDuVoile = 0.45f;
    [Tooltip("Réglage « éblouissement réduit » du joueur.")] [Range(0f, 1f)] public float voileReduit = 0.4f;
    public Color couleurDuVoile = new Color(1f, 0.9f, 0.74f);
    [Tooltip("Il baisse le pare-soleil après tant de secondes…")] public float avantLePareSoleil = 2f;
    [Tooltip("… et le relève tant de secondes après être sorti du soleil.")] public float apresLeSoleil = 5f;
    [Tooltip("Les yeux s'habituent en x secondes à la sortie d'un tunnel, y à l'entrée.")] public Vector2 habituer = new Vector2(1f, 1.5f);
    [Tooltip("Luminosité ajoutée ou retirée au maximum.")] public float expositionMaximale = 1.2f;

    [Header("Air chaud")]
    [Tooltip("L'air tremble à partir de tant de degrés…")] public float airChaudDes = 33f;
    [Tooltip("… entre ces deux heures.")] public Vector2 heuresChaudes = new Vector2(11f, 17f);
    [Tooltip("Pixels au maximum (écran de 1080 lignes) : route, capot, échappement.")] public Vector3 pixelsDeLAir = new Vector3(2f, 1f, 1f);
    [Tooltip("Sur la route, de x à y mètres.")] public Vector2 airSurLaRoute = new Vector2(40f, 150f);
    [Tooltip("Capot chaud après tant de secondes de conduite.")] public float capotChaudApres = 300f;

    [Header("Petits défauts")]
    [Tooltip("1 = les limites du document, jamais plus. Baisser au moindre doute ; 0 = aucun défaut.")] [Range(0f, 1f)] public float forceDefauts = 1f;
    public SonVarie defautPortiere = new SonVarie(), defautSiege = new SonVarie(), defautGants = new SonVarie();
    [Tooltip("Boucle.")] public AudioClip defautPlastique;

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
