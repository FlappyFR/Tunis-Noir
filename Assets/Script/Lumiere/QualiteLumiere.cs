using UnityEngine;
using UnityEngine.Rendering.Universal;

public enum NiveauLumiere { Basse, Moyenne, Haute }

/// <summary>Un niveau de qualité de la lumière : toutes les valeurs des tableaux de docs/LUMIERE.md. Trois fiches dans Resources/Reglages/Lumiere.</summary>
[CreateAssetMenu(menuName = "Tunis Noir/Qualité de la lumière", fileName = "Moyenne", order = 40)]
public class QualiteLumiere : ScriptableObject
{
    public NiveauLumiere niveau = NiveauLumiere.Moyenne;

    [Header("Ombres du soleil (partie 3)")]
    [Tooltip("En mètres.")] public float distance = 100f;
    [Range(1, 4)] public int cascades = 4;
    public int tailleDeLOmbre = 2048;
    public SoftShadowQuality bords = SoftShadowQuality.Medium;
    [Tooltip("Elle s'efface sur ces derniers mètres.")] public float effacement = 15f;

    [Header("Rebonds (partie 4, à partir d'Unity 6.7)")]
    public bool rebonds = true;
    public string qualiteDesRebonds = "Medium";
    [Tooltip("Zone couverte, en mètres.")] public float zoneDesRebonds = 80f;

    [Header("Reflets (partie 5)")]
    public bool sondeDeLaVoiture = true;
    public bool refletsDansLImage = true;

    [Header("Lampes (partie 6)")]
    public int vraies = 32;
    public int avecOmbres = 4;

    [Header("Air (partie 7)")]
    public int cones = 12;

    [Header("Image (parties 12 et 13)")]
    [Range(0.5f, 1f)] public float taille = 0.67f;
    [Tooltip("Image HDR en 64 bits : pas de bandes dans le ciel de nuit.")] public bool hdr64 = true;

    [Header("Budget, en millisecondes à 1920 × 1080 (partie 11)")]
    public float budgetOmbres = 1.5f, budgetLampes = 1f, budgetRebonds = 1.5f, budgetReflets = 0.8f, budgetContact = 0.4f, budgetAir = 0.5f;
    public float Budget => budgetOmbres + budgetLampes + budgetRebonds + budgetReflets + budgetContact + budgetAir;

    private static readonly QualiteLumiere[] fiches = new QualiteLumiere[3];
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() => System.Array.Clear(fiches, 0, 3);

    public static QualiteLumiere De(NiveauLumiere n)
    {
        ref var f = ref fiches[(int)n];
        if (f == null) f = Resources.Load<QualiteLumiere>("Reglages/Lumiere/" + n);
        if (f == null) { f = CreateInstance<QualiteLumiere>(); f.hideFlags = HideFlags.HideAndDontSave; f.Regler(n); }
        return f;
    }

    /// <summary>Les valeurs de départ du document.</summary>
    public void Regler(NiveauLumiere n)
    {
        int i = (int)n;
        niveau = n;
        distance = new[] { 60f, 100f, 150f }[i]; cascades = i == 0 ? 2 : 4; tailleDeLOmbre = i == 2 ? 4096 : 2048;
        bords = new[] { SoftShadowQuality.Low, SoftShadowQuality.Medium, SoftShadowQuality.High }[i];
        rebonds = sondeDeLaVoiture = refletsDansLImage = hdr64 = i > 0;
        qualiteDesRebonds = i == 2 ? "High" : "Medium"; zoneDesRebonds = i == 2 ? 120f : 80f;
        vraies = 16 << i; avecOmbres = 2 + 2 * i;
        taille = new[] { 0.60f, 0.67f, 0.77f }[i];
        (budgetOmbres, budgetLampes, budgetRebonds, budgetReflets, budgetContact, budgetAir) = i switch { 0 => (1.2f, 0.6f, 0f, 0f, 0.4f, 0.3f), 1 => (1.5f, 1f, 1.5f, 0.8f, 0.4f, 0.5f), _ => (2f, 1.3f, 2f, 1.2f, 0.6f, 0.7f) };
    }
}
