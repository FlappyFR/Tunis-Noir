using System.Collections.Generic;
using UnityEngine;

/// <summary>Les matières, les distances et la liste des carrés de la ville (docs/BATIMENTS.md, partie 17).</summary>
[CreateAssetMenu(menuName = "Tunis Noir/Ville/Réglages de la ville", fileName = "ReglagesVille")]
public class ReglagesVille : ScriptableObject
{
    [Header("Ce qui existe")]
    [Tooltip("Vide tant que toute la ville est en blocs gris.")] public CataloguePieces catalogue; public LoinVille loin; [Tooltip("Ce qu'est chaque bâtiment, et où sont les lieux.")] public LieuxVille lieux; public Vector2Int[] carres = new Vector2Int[0];

    [Header("Distances (m)")]
    [Tooltip("Les pièces complètes jusqu'ici, puis la version simple.")] [Min(10f)] public float detail = 40f;
    [Tooltip("Largeur du fondu entre deux versions.")] [Min(0.5f)] public float fondu = 4f;
    [Tooltip("Les petits objets : numéros, sonnettes, lampes.")] [Min(5f)] public float petits = 27f;
    [Tooltip("Ce qui se voit de loin sur un toit ou une façade : paraboles, citernes, climatiseurs.")] [Min(20f)] public float objets = 85f;
    [Tooltip("La version simple jusqu'ici, puis le volume.")] [Min(50f)] public float simple = 150f;
    [Tooltip("Le volume jusqu'ici, puis la silhouette du carré.")] [Min(100f)] public float volume = 400f;
    [Tooltip("Un carré se charge à cette distance, comptée vers l'endroit où l'on va.")] [Min(100f)] public float charger = 430f;
    [Min(100f)] public float decharger = 520f;
    [Tooltip("On prévoit où sera le joueur dans ce nombre de secondes.")] [Min(0f)] public float avance = 3f;

    [Header("Travail par image")]
    [Tooltip("Pièces posées au plus par image.")] [Min(10)] public int piecesParImage = 160;
    [Tooltip("Collisions de bâtiments préparées au plus par image.")] [Min(1)] public int collisionsParImage = 2;

    [Header("Blocs gris")]
    public Material bloc; public Material blocVolume, blocLoin;

    [Header("Matières partagées, pour les bâtiments détaillés")]
    public Material facade; public Material facadePres, facadePetits, facadeObjets, facadeSimple, facadeVolume, facadeLoin, facadeBloc, vitre, vitrePres, vitreSimple, sol, solPres, solLoin;

    /// <summary>Les distances de fondu sont écrites une seule fois, dans les matières.</summary>
    public void Appliquer()
    {
        void D(Material m, float x, float y, float z, float w) { if (m == null) return; m.SetVector("_Distances", new Vector4(x, y, z, w)); m.SetFloat("_Fondu", x + y + z + w > 0f ? 1f : 0f); if (x + y + z + w > 0f) m.EnableKeyword("_FONDU"); else m.DisableKeyword("_FONDU"); }
        D(facade, 0, 0, 0, 0); D(vitre, 0, 0, 0, 0); D(sol, 0, 0, 0, 0); D(facadePres, 0, 0, detail, detail + fondu); D(vitrePres, 0, 0, detail, detail + fondu); D(facadePetits, 0, 0, petits, petits + 3f); D(facadeObjets, 0, 0, objets, objets + 5f);
        D(facadeSimple, detail, detail + fondu, simple, simple + fondu * 2f); D(vitreSimple, detail, detail + fondu, simple, simple + fondu * 2f); D(facadeVolume, simple, simple + fondu * 2f, volume, volume + 20f); D(facadeLoin, volume, volume + 20f, 0, 0); D(facadeBloc, 0, 0, volume, volume + 20f); D(bloc, 0, 0, 0, 0); D(blocVolume, 0, 0, volume, volume + 20f); D(blocLoin, volume, volume + 20f, 0, 0); D(solPres, 0, 0, volume, volume + 20f); D(solLoin, volume, volume + 20f, 0, 0);
    }
}
