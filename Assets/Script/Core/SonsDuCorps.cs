using UnityEngine;

/// <summary>
/// Tous les sons du personnage à pied : eau, souffle, cœur, portes, pas. Un seul fichier de réglages, dans Assets/Resources/Reglages.
/// Les fichiers viennent de BigSoundBank (CC0), voir docs/SONS.md. Un emplacement vide est muet.
/// </summary>
[CreateAssetMenu(menuName = "Tunis Noir/Sons du corps")]
public class SonsDuCorps : ScriptableObject
{
    [Header("Eau")]
    public SonVarie grosseEclaboussure = new SonVarie();
    public SonVarie petiteEclaboussure = new SonVarie(), brassee = new SonVarie(), pasDansLEau = new SonVarie(), bulles = new SonVarie(), goutte = new SonVarie();
    [Tooltip("Tourne en boucle tant que la tête est sous l'eau.")] public AudioClip sousLEau;
    [Header("Corps")]
    public SonVarie coeur = new SonVarie();
    public SonVarie toux = new SonVarie(), inspiration = new SonVarie();
    [Tooltip("Respiration forte, en boucle, quand le souffle est bas.")] public AudioClip essouffle;
    [Header("Portes")]
    public SonVarie poignee = new SonVarie();
    public SonVarie porteFerme = new SonVarie(), porteVerrouillee = new SonVarie(), porteChoc = new SonVarie(), porteGrince = new SonVarie();
    [Header("Pas")]
    public SonVarie pasMarche = new SonVarie();
    public SonVarie pasCourse = new SonVarie();

    [Header("Blessés")]
    [Tooltip("La balle entre dans le corps.")] public SonVarie impactCorps = new SonVarie();
    [Tooltip("La balle touche l'arme qu'il tient.")] public SonVarie impactArme = new SonVarie();
    [Tooltip("Claquement métallique, un peu creux : le casque l'a arrêtée.")] public SonVarie impactCasque = new SonVarie();
    [Tooltip("Bruit sourd : le gilet l'a retenue.")] public SonVarie impactGilet = new SonVarie();
    [Tooltip("Le corps touche le sol.")] public SonVarie corpsTombe = new SonVarie();
    [Tooltip("Souffle coupé, très court.")] public SonVarie criBref = new SonVarie();
    [Tooltip("Surprise plus que douleur.")] public SonVarie criAh = new SonVarie();
    public SonVarie criFort = new SonVarie(), gemissement = new SonVarie();
    [Tooltip("Vraies paroles, en tunisien. Vide : un grognement bref à la place.")] public SonVarie juron = new SonVarie();
    [Tooltip("Respiration entre les dents. Vide : une inspiration très basse à la place.")] public SonVarie souffleSerre = new SonVarie();

    [System.NonSerialized] private bool charges;
    /// <summary>Met en mémoire les sons des blessés : aucun arrêt de l'image au premier cri.</summary>
    public void Charger()
    {
        if (charges) return;
        charges = true;
        foreach (var s in new[] { impactCorps, impactArme, impactCasque, impactGilet, corpsTombe, criBref, criAh, criFort, gemissement, juron, souffleSerre, inspiration })
            foreach (var f in s.fichiers) if (f != null && f.loadState == AudioDataLoadState.Unloaded) f.LoadAudioData();
    }

    private static SonsDuCorps parDefaut;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() => parDefaut = null;

    /// <summary>Le fichier de réglages, ou une fiche vide (muette) s'il n'existe pas.</summary>
    public static SonsDuCorps ParDefaut
    {
        get
        {
            if (parDefaut == null) parDefaut = Resources.Load<SonsDuCorps>("Reglages/SonsDuCorps");
            if (parDefaut == null) { parDefaut = CreateInstance<SonsDuCorps>(); parDefaut.hideFlags = HideFlags.HideAndDontSave; }
            return parDefaut;
        }
    }
}
