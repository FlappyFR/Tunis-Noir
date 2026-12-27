using UnityEngine;

/// <summary>
/// Réglages du téléphone (docs/TELEPHONE.md). Fichier utilisé : Assets/Resources/Reglages/ReglagesTelephone.asset.
/// Modèle fait par le menu Tunis Noir > Téléphone > Fabriquer le téléphone.
/// </summary>
[CreateAssetMenu(menuName = "Tunis Noir/Réglages du téléphone", fileName = "ReglagesTelephone", order = 27)]
public class ReglagesTelephone : ScriptableObject
{
    [Header("Sortir et ranger, en secondes")]
    [Tooltip("La main va à la poche.")] public float versLaPoche = 0.25f;
    [Tooltip("Il lève le téléphone. L'écran s'allume à la fin.")] public float lever = 0.25f;
    [Tooltip("Entre l'écran allumé et le premier appui possible.")] public float pouce = 0.1f;
    [Tooltip("Le ranger, en tout.")] public float ranger = 0.35f;
    [Tooltip("Le ranger en urgence : viser, courir, recevoir un coup.")] public float rangerVite = 0.18f;

    [Header("Devant lui")]
    [Tooltip("Place du téléphone depuis l'os de la tête : droite, haut, avant, en mètres.")] public Vector3 place = new Vector3(-0.02f, -0.13f, 0.37f);
    [Tooltip("Place des yeux depuis l'os de la tête.")] public Vector3 yeux = new Vector3(0f, 0.075f, 0.09f);
    [Tooltip("Il suit la tête avec ce retard, en secondes : le téléphone tremble moins que le corps.")] public float retard = 0.12f;
    [Tooltip("Direction du coude, dans le repère du personnage.")] public Vector3 coude = new Vector3(-0.35f, -1f, -0.15f);

    [Header("Dans la main gauche (côté paume, côté pouce, côté doigts)")]
    [Tooltip("Centre du téléphone depuis le poignet, en mètres.")] public Vector3 dansLaMain = new Vector3(0.032f, 0.026f, 0.104f);
    [Tooltip("Angle entre les doigts et le haut du téléphone, en degrés.")] public float angle = 52f;
    [Tooltip("Le téléphone penche vers les doigts, en degrés.")] public float penche = 10f;
    [Tooltip("Épaisseur de chair autour des os des doigts, en mètres.")] public float chair = 0.0075f;

    [Header("En marchant")]
    [Tooltip("Vitesse maximale, téléphone en main, en m/s.")] public float vitesse = 1.2f;
    [Tooltip("Il lève les yeux de temps en temps, en secondes (au hasard entre les deux).")] public Vector2 leveLesYeux = new Vector2(3f, 5f);
    public float dureeDuCoupDOeil = 0.8f;

    [Header("Commandes, en secondes")]
    [Tooltip("Au-delà, un bouton est « maintenu ».")] public float maintenu = 0.4f;
    [Tooltip("Clic droit tenu plus longtemps : il vise.")] public float viser = 0.15f;

    [Header("Écran")]
    [Tooltip("Léger, normal, moyen, épais.")] public Font[] polices;
    public Font icones;
    [Tooltip("Matière de la version agrandie : ignore la transparence de l'image.")] public Material imageOpaque;
    [Tooltip("Fonds d'écran fournis.")] public Texture2D[] fonds;
    [Tooltip("Vitesse du pouce à la souris.")] public float vitesseDeLaSouris = 1.35f;
    [Tooltip("Heures de jeu sans y toucher avant que l'écran se verrouille.")] public float verrouApres = 3f;

    /// <summary>0 léger, 1 normal, 2 moyen, 3 épais.</summary>
    public Font Police(int graisse) => polices != null && polices.Length > graisse && polices[graisse] != null ? polices[graisse] : InterfaceJeu.Police;

    [Header("Modèle (fabriqué par le menu)")]
    public GameObject modele;
    [Tooltip("Force de la lueur de l'écran sur son visage.")] public float lueur = 0.02f;
    [Tooltip("Luminosité de l'écran sur l'objet.")] public float luminosite = 1.25f;

    private static ReglagesTelephone parDefaut;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() => parDefaut = null;
    public static ReglagesTelephone ParDefaut
    {
        get
        {
            if (parDefaut == null) parDefaut = Resources.Load<ReglagesTelephone>("Reglages/ReglagesTelephone");
            if (parDefaut == null) { parDefaut = CreateInstance<ReglagesTelephone>(); parDefaut.hideFlags = HideFlags.HideAndDontSave; }
            return parDefaut;
        }
    }
}
