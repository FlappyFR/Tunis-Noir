using UnityEngine;

/// <summary>Suite des réglages : tous les tableaux de docs/LA_RUE_REAGIT.md.</summary>
public partial class ReglagesRue
{
    [Header("Familiarité (LA_RUE_REAGIT, partie 5)")]
    [Tooltip("Il te voit passer, une fois par jour.")] public float gainVu = 1f;
    [Tooltip("Tu réponds à son salut, une fois par jour.")] public float gainSalut = 2f;
    [Tooltip("Tu lui parles ou tu lui achètes quelque chose, une fois par jour.")] public float gainParole = 3f;
    public float gainService = 10f, gainMomentFort = 8f;
    [Tooltip("Perdu après tant de saluts ignorés de suite.")] public float perteIgnore = 5f;
    public int ignoresAvantPerte = 3, ignoresAvantSilence = 6;
    [Tooltip("Jours sans te voir avant qu'il commence à t'oublier, et ce qu'il oublie par jour.")] public int joursDOubli = 5;
    public float oubliParJour = 1f;
    [Tooltip("Tête connue, quelqu'un du quartier, un proche.")] public Vector3 niveaux = new Vector3(15f, 40f, 70f);

    [Header("À quelle distance")]
    [Tooltip("distance = x + y × familiarité, en mètres.")] public Vector2 distance = new Vector2(4f, 0.2f);
    [Tooltip("De plus en voiture, quand il a vu cette voiture assez de fois.")] public float voitureConnue = 10f;
    public int foisPourLaVoiture = 5;
    [Tooltip("Il te voit passer jusqu'ici, même sans te reconnaître (m).")] public float voitPasser = 10f;
    [Tooltip("Tenue très différente : retard, en secondes.")] public float retardTenue = 1f;

    [Header("Saluer")]
    [Tooltip("Respect et peur à partir desquels le salut change.")] public float respectHaut = 20f;
    public float respectBas = -20f, peurHaute = 50f;
    [Tooltip("Temps laissé au joueur pour répondre, en secondes.")] public float reponse = 4f;
    [Tooltip("Entre deux saluts de la même personne, en secondes.")] public float memePersonne = 600f;
    [Tooltip("Entre deux saluts dans la même rue, en secondes, et longueur d'une rue (m).")] public float memeRue = 8f;
    public float longueurDeRue = 60f;
    [Tooltip("La même phrase ne revient pas avant, en secondes.")] public float memePhrase = 600f;
    [Tooltip("Un proche te retient ce temps-là, en secondes.")] public float retient = 120f;
    [Tooltip("Prénom ou surnom du joueur. Vide : chacun a son petit nom pour lui.")] public string nomDuJoueur = "";

    [Header("Témoins")]
    [Tooltip("Certitude nécessaire pour identifier le joueur : un inconnu, puis quelqu'un qui le connaît.")] public float certitudeInconnu = 70f;
    public float certitudeConnu = 55f;
    [Tooltip("À partir de cette familiarité.")] public float familiariteDuTemoin = 40f;

    /// <summary>0 quand x vaut a ou moins, 1 quand il vaut b ou plus, avec un passage doux entre les deux.</summary>
    public static float Passage(float a, float b, float x) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, x));
}
