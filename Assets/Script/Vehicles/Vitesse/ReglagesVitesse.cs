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
