using UnityEngine;

/// <summary>Un niveau de qualité du ciel (docs/CIEL.md, parties 4 et 9). Trois fiches dans Resources/Reglages/Ciel. Suit la qualité de la lumière, sauf si le joueur en choisit une autre.</summary>
[CreateAssetMenu(menuName = "Tunis Noir/Qualité du ciel", fileName = "Moyenne", order = 41)]
public class QualiteCiel : ScriptableObject
{
    public NiveauLumiere niveau = NiveauLumiere.Moyenne;
    [Tooltip("Côté de l'image ronde du ciel, en points.")] public int taille = 1024;
    [Tooltip("Le ciel complet est refait en tant de secondes.")] public float duree = 2f;
    [Tooltip("Pas de calcul par rayon.")] public int pas = 40;
    [Tooltip("Rayons de soleil entre les nuages, le soir.")] public bool rayons;
    [Tooltip("Limite à ne pas dépasser, en millisecondes à 1920 × 1080.")] public float budget = 0.6f;

    /// <summary>Pendant que Réveil fait défiler les heures : petite image, refaite quatre fois par seconde.</summary>
    public const int TailleDuDefilement = 512; public const float DureeDuDefilement = 0.25f;

    private static readonly QualiteCiel[] fiches = new QualiteCiel[3];
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() => System.Array.Clear(fiches, 0, 3);
    public static QualiteCiel De(NiveauLumiere n)
    {
        ref var f = ref fiches[(int)n];
        if (f == null) f = Resources.Load<QualiteCiel>("Reglages/Ciel/" + n);
        if (f == null) { f = CreateInstance<QualiteCiel>(); f.hideFlags = HideFlags.HideAndDontSave; f.Regler(n); }
        return f;
    }
    /// <summary>0 dans les options : comme la lumière. Sinon, 1 à 3.</summary>
    public static QualiteCiel Actuelle { get { int q = OptionsDuJoueur.Actuelles.qualiteCiel; return De(q > 0 ? (NiveauLumiere)Mathf.Clamp(q - 1, 0, 2) : LumiereDuJeu.Niveau); } }

    public void Regler(NiveauLumiere n)
    {
        int i = (int)n; niveau = n;
        (taille, duree, pas, rayons, budget) = i switch { 0 => (512, 4f, 24, false, 0.3f), 1 => (1024, 2f, 40, false, 0.6f), _ => (2048, 2f, 64, true, 1.2f) };
    }
}
