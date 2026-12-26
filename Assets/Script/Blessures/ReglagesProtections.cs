using UnityEngine;

/// <summary>Casque porté. Une casquette ou une cagoule ne protège de rien : elles ne sont pas ici.</summary>
public enum TypeDeCasque { Aucun, Moto, Chantier, PareBalles, PareBallesVisiere }

/// <summary>Gilet pare-balles porté.</summary>
public enum TypeDeGilet { Aucun, Leger, Lourd }

/// <summary>
/// Ce que valent les casques et les gilets, et à quoi ils ressemblent (docs/ZONES_DU_CORPS.md, partie 1).
/// Fichier utilisé : Assets/Resources/Reglages/ReglagesProtections.asset. Modèles faits par le menu Tunis Noir > Personnage > Fabriquer les casques et les gilets.
/// </summary>
[CreateAssetMenu(menuName = "Tunis Noir/Réglages des casques et des gilets", fileName = "ReglagesProtections", order = 26)]
public class ReglagesProtections : ScriptableObject
{
    [Header("Casque pare-balles : nombre de balles arrêtées")]
    [Tooltip("Arme de poing, mitraillette, pompe.")] public int faible = 2;
    [Tooltip("Assaut, Draco, ARP.")] public int assaut = 1;
    [Tooltip("Tactique, précision, lourde.")] public int forte = 0;
    [Tooltip("Lames et chocs divisés par ce nombre.")] public float diviseurPareBalles = 3f, diviseurAutres = 2f;

    [System.Serializable]
    public class Gilet
    {
        [Tooltip("Dégâts retenus, en pourcentage : arme de poing et mitraillette, assaut, tactique et précision, puis lames et chocs.")] public Vector4 retient;
        [Tooltip("Points de dégâts qu'il encaisse avant de casser.")] public float solidite;
    }

    [Header("Gilets")]
    public Gilet leger = new Gilet { retient = new Vector4(40f, 0f, 0f, 0f), solidite = 90f };
    public Gilet lourd = new Gilet { retient = new Vector4(60f, 40f, 0f, 30f), solidite = 180f };

    [Header("Modèles (fabriqués par le menu)")]
    public Mesh casquePareBalles;
    public Mesh visiere, casqueMoto, casqueChantier, giletLeger, giletLourd;
    public Material[] matieresPareBalles, matieresMoto, matieresChantier, matieresVisiere;
    public Material[] matieresLeger, matieresLourd;
    [Tooltip("Couleurs possibles, choisies d'après le nombre personnel.")] public Color[] couleursChantier = { new Color(0.93f, 0.68f, 0.05f), new Color(0.86f, 0.86f, 0.83f), new Color(0.85f, 0.33f, 0.05f) };
    public Color[] couleursMoto = { new Color(0.03f, 0.03f, 0.035f), new Color(0.45f, 0.03f, 0.03f), new Color(0.05f, 0.09f, 0.25f), new Color(0.75f, 0.75f, 0.73f) };

    public Gilet De(TypeDeGilet g) => g == TypeDeGilet.Lourd ? lourd : leger;

    private static ReglagesProtections parDefaut;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() => parDefaut = null;
    [Header("Bandage")] public Material matiereBandage;

    public static ReglagesProtections ParDefaut
    {
        get
        {
            if (parDefaut == null) parDefaut = Resources.Load<ReglagesProtections>("Reglages/ReglagesProtections");
            if (parDefaut == null) { parDefaut = CreateInstance<ReglagesProtections>(); parDefaut.hideFlags = HideFlags.HideAndDontSave; }
            return parDefaut;
        }
    }
}
