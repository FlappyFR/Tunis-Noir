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

    [Header("En lampe")]
    [Tooltip("Place du téléphone depuis le haut de la poitrine, tourné vers la lumière : droite, haut, avant, en mètres.")] public Vector3 placeLampe = new Vector3(-0.1f, 0.02f, 0.36f);
    public Vector3 coudeLampe = new Vector3(-0.6f, -1f, -0.1f);
    [Tooltip("La main suit la caméra jusqu'à cet angle, sur le côté puis en hauteur. Au-delà, le buste tourne.")] public Vector2 angleLampe = new Vector2(60f, 40f);
    [Tooltip("Retard de la main sur la caméra, en secondes.")] public float retardLampe = 0.1f;
    [Tooltip("Temps pour passer de l'écran à la lampe, ou l'inverse, en secondes.")] public float changerDeTenue = 0.24f;
    [Tooltip("Centre du téléphone depuis le poignet droit, dans le sens du canon : droite, haut, avant.")] public Vector3 placeArme = new Vector3(-0.092f, 0.005f, 0.015f);
    [Tooltip("Il le penche vers la gauche contre l'arme, en degrés.")] public float pencheArme = 14f;
    [Tooltip("Ouverture du cône : bord, puis centre, en degrés.")] public Vector2 cone = new Vector2(60f, 14f);
    public float porteeLampe = 12f;
    public float forceLampe = 32f;
    public Color couleurLampe = new Color(0.9f, 0.95f, 1f);
    [Tooltip("Bloom d'une arme de poing tenue d'une seule main.")] public float bloomAvecLampe = 1.15f;

    [Header("Écrire à deux mains")]
    [Tooltip("Paume droite, depuis le centre du téléphone, en mètres.")] public Vector3 mainDroite = new Vector3(0.045f, -0.045f, 0.022f);
    [Tooltip("Sens où regarde la paume droite.")] public Vector3 paumeDroite = new Vector3(0.75f, 0.1f, 0.65f);
    [Tooltip("Sens des doigts droits.")] public Vector3 doigtsDroite = new Vector3(-0.55f, 0.75f, 0.35f);

    [Header("Messages")]
    [Tooltip("Messages non demandés, au maximum, par jour de jeu.")] public int messagesParJour = 4;
    [Tooltip("Messages de la vie des contacts, en moyenne, par jour de jeu.")] public float vieParJour = 2f;
    [Tooltip("Heures de jeu entre deux messages non demandés.")] public float heuresEntreDeuxMessages = 2f;
    [Tooltip("Avec 2 barres, une photo met ce temps à partir, en secondes. Le double avec 1 barre.")] public float photoLente = 5f;

    [Header("Appels")]
    [Tooltip("Centre du téléphone depuis l'os de la tête, à l'oreille : droite, haut, avant, en mètres.")] public Vector3 placeOreille = new Vector3(-0.087f, 0.02f, 0.052f);
    [Tooltip("Haut du téléphone, puis son dos, dans le repère de la tête.")] public Vector3 hautOreille = new Vector3(-0.12f, 0.86f, -0.5f);
    public Vector3 dosOreille = new Vector3(-0.96f, -0.1f, 0.18f);
    public Vector3 coudeOreille = new Vector3(-0.55f, -1f, 0.25f);
    [Tooltip("Composer : le téléphone monte à l'oreille, en secondes.")] public float composer = 0.5f;
    [Tooltip("Temps pour décrocher, en secondes.")] public float dureeDeSonnerie = 15f;
    [Tooltip("À la fin, il regarde l'écran, en secondes.")] public float finDAppel = 0.4f;
    [Tooltip("Sans dialogue, le contact raccroche après ce temps, en secondes.")] public float ligneSansDialogue = 8f;
    [Tooltip("Distance où l'on entend la conversation, en mètres. Puis accroupi, à voix basse.")] public float voix = 5f;
    public float voixBasse = 2f;
    [Tooltip("Sous cette relation, il refuse l'appel.")] public float refuseSous = 15f;
    public float relationSiRefus = -2f, relationSiManque = -1f, relationSiReveille = -3f;
    [Tooltip("Les secours soignent le blessé après ce temps, en minutes de jeu.")] public float arriveeDesSecours = 15f;

    [Header("Photos")]
    [Tooltip("Place du téléphone depuis l'os de la tête, quand il cadre : droite, haut, avant, en mètres.")] public Vector3 placePhoto = new Vector3(-0.03f, 0.02f, 0.42f);
    [Tooltip("La même, bras tendu, pour un selfie.")] public Vector3 placeSelfie = new Vector3(-0.2f, 0.1f, 0.55f);
    [Tooltip("Une personne ou un véhicule compte sur la photo à partir de cette part visible.")] [Range(0f, 1f)] public float partVisible = 0.3f;
    [Tooltip("Et jusqu'à cette distance sans zoom, en mètres.")] public float distancePhoto = 40f;
    public float forceDuFlash = 55f;

    [Header("Notifications et réseau")]
    [Tooltip("Durée du bandeau, en secondes.")] public float dureeDuBandeau = 4f;
    [Tooltip("Après un combat, aucun bandeau pendant ce temps, en secondes.")] public float calmeAvantBandeau = 10f;
    [Tooltip("En mode sonnerie, on l'entend jusqu'à cette distance, en mètres.")] public float sonnerieEntendueA = 8f;
    public Vector3 centreDeLaVille;
    [Tooltip("4 barres jusqu'à cette distance du centre, puis 2, 1, et plus rien, en mètres.")] public float rayonDeLaVille = 900f;
    public float finDuReseau = 3000f;

    [System.Serializable] public class SonnerieFournie { public string nom = ""; public AudioClip son; }

    [Header("Sons (remplis par le menu)")]
    public SonnerieFournie[] sonneries;
    public AudioClip vibreurPoche, vibreurMain, sonne, occupe, fini, photo, envoye, recu, verrou, deverrou, alarme, paiement;
    [Tooltip("Le mini-jeu : le joueur, celui de derrière, un autre au loin, celui de devant.")] public AudioClip klaxon, klaxonDerriere, klaxonAuLoin, klaxonDevant;
    [Tooltip("Distributeur : une touche, la carte, les billets qui sortent, les billets pris.")] public SonVarie dabTouche = new SonVarie(), dabCarte = new SonVarie(), dabBillets = new SonVarie(), dabPrise = new SonVarie();
    [Tooltip("Le passant qui sert de marchand de Chut.")] public GameObject passant;
    [Tooltip("Les billets que le joueur tient au distributeur.")] public GameObject liasse;
    [Tooltip("Horoscope : les pas de l'homme en claquettes.")] public SonVarie claquettes = new SonVarie();

    [Header("En marchant")]
    [Tooltip("Vitesse maximale, téléphone en main, en m/s.")] public float vitesse = 1.2f;
    [Tooltip("Il lève les yeux de temps en temps, en secondes (au hasard entre les deux).")] public Vector2 leveLesYeux = new Vector2(3f, 5f);
    public float dureeDuCoupDOeil = 0.8f;

    [Header("En voiture")]
    [Tooltip("Au-dessus, le conducteur ne peut plus que téléphoner, en km/h.")] public float arretEnVoiture = 10f;
    [Tooltip("Hauteur de la version agrandie quand la voiture roule, en part de la hauteur choisie.")] public float agrandiEnRoulant = 0.72f;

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
