using UnityEngine;

/// <summary>
/// Tous les tableaux de docs/REACTIONS_AUX_BALLES.md. Fichier utilisé : Assets/Resources/Reglages/ReglagesReactions.asset.
/// </summary>
[CreateAssetMenu(menuName = "Tunis Noir/Réglages des réactions aux balles", fileName = "ReglagesReactions", order = 26)]
public class ReglagesReactions : ScriptableObject
{
    [Header("Secousse et délai")]
    public TableDesReactions table = new TableDesReactions();

    [Header("Adrénaline")]
    public Montee adrenaline = new Montee();

    [System.Serializable]
    public class Montee
    {
        [Tooltip("Il entend un coup de feu.")] public float coupDeFeu = 20f;
        [Tooltip("Temps avant qu'un nouveau coup de feu compte, en secondes.")] public float entreDeuxCoups = 2f;
        [Tooltip("Il entre dans le combat.")] public float combat = 30f;
        [Tooltip("Il est touché, après le calcul de sa réaction.")] public float touche = 25f;
        [Tooltip("Quelqu'un de sa bande tombe à côté de lui.")] public float ami = 15f;
        [Tooltip("« À côté de lui », en mètres.")] public float distanceAmi = 10f;
        [Tooltip("Sans danger pendant ce temps, elle redescend (s).")] public float calme = 10f;
        [Tooltip("Baisse par seconde.")] public float baisse = 5f;
        [Tooltip("Baisse de la douleur par seconde.")] public float baisseDeLaDouleur = 1f;
    }

    private static ReglagesReactions parDefaut;

    /// <summary>Réglages communs (dossier Resources). Des valeurs par défaut sont utilisées si le fichier a disparu.</summary>
    public static ReglagesReactions ParDefaut
    {
        get
        {
            if (parDefaut == null) parDefaut = Resources.Load<ReglagesReactions>("Reglages/ReglagesReactions");
            if (parDefaut == null) parDefaut = CreateInstance<ReglagesReactions>();
            return parDefaut;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Oublier() => parDefaut = null;
}
