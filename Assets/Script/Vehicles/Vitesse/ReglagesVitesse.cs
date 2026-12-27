using UnityEngine;

/// <summary>
/// Toutes les valeurs du flou et de la sensation de vitesse (docs/FLOU_DE_VITESSE.md).
/// Fichier utilisé par défaut : Assets/Resources/Reglages/ReglagesVitesse.asset.
/// </summary>
[CreateAssetMenu(menuName = "Tunis Noir/Réglages de la vitesse", fileName = "ReglagesVitesse", order = 32)]
public class ReglagesVitesse : ScriptableObject
{
    [Header("Flou")]
    [Tooltip("Temps de pose de la caméra, en fractions de seconde : 125 = discret, 80 = normal, 50 = cinéma.")] public float pose = 80f;
    [Tooltip("Aucun flou sous x km/h, tout le flou à partir de y.")] public Vector2 vitesseDuFlou = new Vector2(15f, 50f);
    [Tooltip("Longueur maximale, en part de la largeur de l'écran.")] [Range(0.01f, 0.2f)] public float longueurMaximale = 0.05f;
    [Tooltip("La caméra tourne : le flou baisse à partir de x degrés par seconde, jusqu'à y.")] public Vector2 rotation = new Vector2(60f, 150f);
    [Tooltip("Ce qui reste du flou quand la caméra tourne vite (si le joueur garde ce flou).")] [Range(0f, 1f)] public float resteEnTournant = 0.3f;
    [Tooltip("Images sans flou après un changement de vue.")] public int imagesCoupees = 2;
    [Tooltip("Après un choc : flou divisé par x pendant y secondes.")] public Vector2 choc = new Vector2(3f, 0.3f);
    [Tooltip("Durée d'image moyenne, sur tant d'images.")] [Range(1, 30)] public int moyenne = 10;

    [Header("Roues")]
    [Tooltip("La jante commence à se fondre à x km/h, fini à y.")] public Vector2 vitesseDesRoues = new Vector2(20f, 45f);
    [Tooltip("Angle de flou maximal, en degrés.")] public float angleDesRoues = 60f;
    [Tooltip("La jante floue ne tourne jamais de plus que cela entre deux images, pour ne pas sembler tourner à l'envers.")] public float pasDesRoues = 25f;

    [Header("Caméra")]
    [Tooltip("Mètres de recul par m/s² d'accélération.")] public float reculParAcceleration = 0.05f;
    [Tooltip("Au plus près (freinage) et au plus loin (accélération), en mètres.")] public Vector2 limitesDuRecul = new Vector2(-0.35f, 0.30f);
    [Tooltip("Le ressort est stable après tant de secondes.")] public float tempsDuRessort = 0.4f;
    [Tooltip("Recul à 130 km/h, en mètres.")] public float reculParVitesse = 0.6f;
    [Tooltip("Degrés ajoutés au champ de vision à 130 km/h.")] public float champ = 10f;
    [Tooltip("Caméra plus basse à 130 km/h, en mètres.")] public float baisse = 0.10f;
    [Tooltip("Regard vers la sortie du virage, en degrés.")] public float regardDansLeVirage = 6f;
    [Tooltip("Reprend tant de secondes après que le joueur a tourné la caméra.")] public float repriseDuRegard = 1.5f;
    [Tooltip("Penchement en virage, en degrés.")] public float penchement = 1.5f;

    [Header("Vent et passages")]
    [Tooltip("Boucle du vent, entendu depuis l'habitacle.")] public AudioClip vent;
    [Tooltip("Volume à 130 km/h, vitre ouverte.")] [Range(0f, 1f)] public float volumeDuVent = 0.22f;
    [Tooltip("Vitre ouverte et radio allumée : ce qui reste du vent, pour que la radio passe toujours au-dessus.")] [Range(0f, 1f)] public float ventSousLaRadio = 0.5f;
    [Tooltip("Vitre ouverte ou brisée : tant de fois plus fort.")] public float ventVitreOuverte = 1.8f;
    [Tooltip("Rien au-dessus, en Hz : vitres fermées, vitre ouverte.")] public Vector2 clarteDuVent = new Vector2(700f, 5000f);
    [Tooltip("Boucle du souffle le long d'un mur.")] public AudioClip souffleDuMur;
    [Range(0f, 1f)] public float volumeDuSouffle = 0.45f;
    [Tooltip("Poteau, arbre, panneau : très court et sec.")] public AudioClip[] passagesDePoteau = new AudioClip[0];
    [Tooltip("Voiture garée ou croisée, entrée d'un tunnel : plus grave.")] public AudioClip[] passagesDeVoiture = new AudioClip[0];
    [Range(0f, 1f)] public float volumeDesPassages = 0.8f;
    [Tooltip("On n'entend que ce qui passe à moins de tant de mètres.")] public float porteeDesPassages = 4f;
    [Tooltip("Rien en dessous, en km/h, par rapport à l'objet.")] public float vitesseDesPassages = 30f;

    [Header("Sillage")]
    [Tooltip("Autour de la voiture, en mètres.")] public float zoneDuSillage = 2.5f;
    [Tooltip("Un peu plus longue derrière, en mètres.")] public float traineeDuSillage = 2f;
    [Tooltip("Papiers et linge bougent à partir de cette force : (vitesse / 80)² × taille.")] public float forceDuSillage = 0.3f;
    [Tooltip("Rien au-delà, en mètres de la caméra.")] public float porteeDuSillage = 40f;
    [Tooltip("Objets légers et étoffes en mouvement, au maximum.")] public int objetsEnMouvement = 12;
    [Tooltip("Les pigeons s'envolent quand une voiture arrive à tant de mètres.")] public float distanceDesPigeons = 15f;
    [Tooltip("Un passant réagit à moins de tant de mètres…")] public float distanceDesPassants = 1.5f;
    [Tooltip("… et au-dessus de tant de km/h.")] public float vitesseDesPassants = 40f;
    [Tooltip("La même personne ne réagit pas deux fois en moins de tant de secondes.")] public float reposDesPassants = 20f;
    [Tooltip("Poussière derrière les roues à partir de tant de km/h.")] public float vitesseDeLaPoussiere = 30f;
    [Tooltip("Elle retombe en tant de secondes.")] public float dureeDeLaPoussiere = 2f;
    [Tooltip("Une bouffée tous les tant de mètres.")] public float pasDeLaPoussiere = 0.7f;
    [Range(0f, 1f)] public float forceDeLaPoussiere = 0.6f;

    [Header("Lumières de la nuit")]
    [Tooltip("Traînée la plus longue, en pixels (écran de 1080 lignes).")] public float trainee = 90f;
    [Tooltip("Feux rouges et orange : une traînée plus courte que les phares.")] [Range(0f, 1f)] public float traineeRouge = 0.55f;
    [Tooltip("Aucune traînée sous x km/h, entière à partir de y.")] public Vector2 vitesseDesTrainees = new Vector2(30f, 50f);
    [Tooltip("Halo d'un lampadaire, en mètres.")] public float haloDesLampes = 0.38f;
    [Tooltip("Rien au-delà, en mètres.")] public float porteeDesLampes = 160f;
    [Tooltip("Un lampadaire balaie la voiture à moins de tant de mètres, vu de dessus.")] public float porteeDuBalayage = 9f;
    [Tooltip("1 = la même lumière que la vraie lampe.")] public float forceDuBalayage = 1f;

    [Header("Vibration")]
    [Tooltip("Degrés à 90 et à 130 km/h. 0,08° = un pixel : ne pas dépasser.")] public Vector2 vibrationDeLaCamera = new Vector2(0.03f, 0.08f);
    [Tooltip("Force dans la manette à 90 et à 130 km/h.")] public Vector2 vibrationDeLaManette = new Vector2(0.03f, 0.08f);
    public float vibrationsParSeconde = 8f;
    [Tooltip("Une bosse, dans la manette, pendant 0,06 s.")] [Range(0f, 0.3f)] public float bosseDansLaManette = 0.15f;
    [Tooltip("Saut de la charge d'une roue (1 = à l'arrêt) : à partir de x, entière à y.")] public Vector2 bosse = new Vector2(0.4f, 1.2f);

    /// <summary>Passage doux : 0 quand x vaut a ou moins, 1 quand il vaut b ou plus.</summary>
    public static float Passage(float a, float b, float x) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, x));

    private static ReglagesVitesse parDefaut;
    public static ReglagesVitesse ParDefaut
    {
        get
        {
            if (parDefaut == null) parDefaut = Resources.Load<ReglagesVitesse>("Reglages/ReglagesVitesse");
            if (parDefaut == null) parDefaut = CreateInstance<ReglagesVitesse>();
            return parDefaut;
        }
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Oublier() => parDefaut = null;
}
