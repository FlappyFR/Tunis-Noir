using UnityEngine;

/// <summary>
/// Tous les tableaux de docs/ZONES_DU_CORPS.md. Fichier utilisé : Assets/Resources/Reglages/ReglagesZones.asset.
/// </summary>
[CreateAssetMenu(menuName = "Tunis Noir/Réglages des zones du corps", fileName = "ReglagesZones", order = 25)]
public class ReglagesZones : ScriptableObject
{
    [Header("Dégâts et saignement de chaque zone, seuils")]
    public TableDesZones table = new TableDesZones();

    [Header("Bras blessés")]
    public Bras bras = new Bras();

    [System.Serializable]
    public class Bras
    {
        [Tooltip("Arme à deux mains, l'autre bras blessé.")] public float bloomAutreBras = 1.5f, rechargeAutreBras = 1.5f;
        [Tooltip("Il tire de la mauvaise main.")] public float bloomMauvaiseMain = 1.6f, rechargeMauvaiseMain = 1.8f;
        [Tooltip("Balle trop faible au bras ou à l'épaule : l'arme se baisse pendant ce temps (s).")] public float armeBaissee = 1.5f;
        [Tooltip("L'arme elle-même est touchée : fiabilité perdue.")] public float usureParBalle = 20f;
        [Tooltip("Distance où tombe l'arme lâchée, en mètres.")] public Vector2 distance = new Vector2(0.5f, 2f);
    }

    [Header("Taille des parties du corps et des organes")]
    public Formes formes = new Formes();

    /// <summary>Tailles en mètres, pour un adulte. Les longueurs viennent du squelette, seules les épaisseurs sont ici.</summary>
    [System.Serializable]
    public class Formes
    {
        [Tooltip("Rayon, puis hauteur et avancée du centre par rapport à l'os de la tête.")] public Vector3 crane = new Vector3(0.098f, 0.105f, 0.005f);
        [Tooltip("Rayon, puis hauteur et avancée du centre par rapport à l'os de la tête. Il dépasse un peu du crâne, devant.")] public Vector3 visage = new Vector3(0.066f, 0.062f, 0.052f);
        public float cou = 0.058f, poitrine = 0.115f, ventre = 0.112f, bassin = 0.12f, epaule = 0.066f, bras = 0.052f, main = 0.042f, cuisse = 0.082f, mollet = 0.056f, pied = 0.045f;
        [Tooltip("À agrandir un peu si personne ne vise les bras.")] public float avantBras = 0.045f;
        [Tooltip("Rayon du genou.")] public float genou = 0.07f;
        [Tooltip("Rayon du cœur. À baisser à 4 cm si tout le monde vise le cœur.")] public float rayonCoeur = 0.05f;
        [Tooltip("Largeur, hauteur et épaisseur du foie.")] public Vector3 tailleFoie = new Vector3(0.16f, 0.09f, 0.12f);
        [Tooltip("Place des organes : vers sa droite (m), part de la hauteur entre le bassin et le cou, vers l'avant (m).")]
        public Vector3 coeur = new Vector3(-0.025f, 0.72f, 0.035f), foie = new Vector3(0.06f, 0.5f, 0.035f);
        [Tooltip("Chemin de la balle après la peau.")] public float profondeur = 0.3f;
    }

    private static ReglagesZones parDefaut;

    /// <summary>Réglages communs (dossier Resources). Des valeurs par défaut sont utilisées si le fichier a disparu.</summary>
    public static ReglagesZones ParDefaut
    {
        get
        {
            if (parDefaut == null) parDefaut = Resources.Load<ReglagesZones>("Reglages/ReglagesZones");
            if (parDefaut == null) parDefaut = CreateInstance<ReglagesZones>();
            return parDefaut;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Oublier() => parDefaut = null;
}
