using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Données de voisinage d'un mesh, utilisées par la déformation des véhicules (DeformableMesh) :
///  - forme et normales d'origine ;
///  - groupes de soudure : les sommets placés exactement au même endroit (coutures de texture, arêtes vives)
///    bougent ensemble, sinon la tôle se fendrait ;
///  - triangles qui touchent chaque groupe, pour recalculer l'éclairage autour d'une bosse.
///
/// Calculé une seule fois par mesh d'origine, puis partagé entre toutes les voitures qui l'utilisent.
/// </summary>
public sealed class MeshDeformTopology
{
    private static readonly Dictionary<Mesh, MeshDeformTopology> cache = new Dictionary<Mesh, MeshDeformTopology>();

    public readonly Vector3[] originalVertices;
    public readonly Vector3[] originalNormals;
    /// <summary>Indices des sommets, 3 par triangle (tous les sous-meshes en triangles, à la suite).</summary>
    public readonly int[] triangles;
    /// <summary>Groupe de soudure de chaque sommet.</summary>
    public readonly int[] weldOf;
    /// <summary>Sommets de chaque groupe de soudure.</summary>
    public readonly int[][] verticesOfWeld;
    /// <summary>Premier sommet de chaque groupe : verticesOfWeld[g][0], rangés à la suite (parcours bien plus rapide).</summary>
    public readonly int[] firstVertexOfWeld;
    /// <summary>Triangles (index du triangle, pas du sommet) qui touchent chaque groupe de soudure.</summary>
    public readonly int[][] trianglesOfWeld;
    /// <summary>Normale unitaire de chaque triangle dans la forme d'origine.</summary>
    public readonly Vector3[] originalFaceNormals;

    public int WeldCount => verticesOfWeld.Length;

    /// <summary>Topologie du mesh (calculée au premier appel). Null si le mesh n'est pas lisible par le code.</summary>
    public static MeshDeformTopology Get(Mesh source)
    {
        if (source == null || !source.isReadable) return null;
        // Modèle réimporté avec une autre géométrie (éditeur resté ouvert) : on recalcule
        if (!cache.TryGetValue(source, out var topology) || topology.originalVertices.Length != source.vertexCount)
        {
            topology = new MeshDeformTopology(source);
            cache[source] = topology;
        }
        return topology;
    }

    // Le projet ne recharge pas les scripts en entrant en Play : on vide le cache à chaque lancement
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetCache() => cache.Clear();

    private MeshDeformTopology(Mesh source)
    {
        originalVertices = source.vertices;
        int vertexCount = originalVertices.Length;

        // Normales d'origine (calculées si le modèle n'en a pas)
        var normals = source.normals;
        if (normals == null || normals.Length != vertexCount)
        {
            var temp = Object.Instantiate(source);
            temp.RecalculateNormals();
            normals = temp.normals;
            Object.Destroy(temp);
        }
        originalNormals = normals;

        // Triangles de tous les sous-meshes (les autres topologies, lignes ou points, sont ignorées)
        var allTriangles = new List<int>();
        var buffer = new List<int>();
        for (int sub = 0; sub < source.subMeshCount; sub++)
        {
            if (source.GetTopology(sub) != TrianglesTopology) continue;
            source.GetTriangles(buffer, sub);
            allTriangles.AddRange(buffer);
        }
        triangles = allTriangles.ToArray();
        int triangleCount = triangles.Length / 3;

        // Groupes de soudure : même position arrondie au dixième de millimètre
        weldOf = new int[vertexCount];
        var weldIndex = new Dictionary<Vector3Int, int>(vertexCount);
        var members = new List<List<int>>();
        for (int v = 0; v < vertexCount; v++)
        {
            Vector3 p = originalVertices[v];
            var key = new Vector3Int(Mathf.RoundToInt(p.x * 10000f), Mathf.RoundToInt(p.y * 10000f), Mathf.RoundToInt(p.z * 10000f));
            if (!weldIndex.TryGetValue(key, out int w))
            {
                w = members.Count;
                weldIndex.Add(key, w);
                members.Add(new List<int>(2));
            }
            weldOf[v] = w;
            members[w].Add(v);
        }
        verticesOfWeld = new int[members.Count][];
        for (int w = 0; w < members.Count; w++) verticesOfWeld[w] = members[w].ToArray();
        firstVertexOfWeld = new int[members.Count];
        for (int w = 0; w < members.Count; w++) firstVertexOfWeld[w] = verticesOfWeld[w][0];

        // Triangles par groupe, et normales des faces d'origine
        var trianglesPerWeld = new List<int>[members.Count];
        for (int w = 0; w < members.Count; w++) trianglesPerWeld[w] = new List<int>(6);
        originalFaceNormals = new Vector3[triangleCount];
        for (int t = 0; t < triangleCount; t++)
        {
            int a = triangles[t * 3], b = triangles[t * 3 + 1], c = triangles[t * 3 + 2];
            originalFaceNormals[t] = Vector3.Cross(originalVertices[b] - originalVertices[a],
                                                   originalVertices[c] - originalVertices[a]).normalized;
            AddUnique(trianglesPerWeld[weldOf[a]], t);
            AddUnique(trianglesPerWeld[weldOf[b]], t);
            AddUnique(trianglesPerWeld[weldOf[c]], t);
        }
        trianglesOfWeld = new int[members.Count][];
        for (int w = 0; w < members.Count; w++) trianglesOfWeld[w] = trianglesPerWeld[w].ToArray();
    }

    // Un triangle dégénéré peut toucher deux fois le même groupe : on ne le compte qu'une fois
    private static void AddUnique(List<int> list, int value)
    {
        if (list.Count == 0 || list[list.Count - 1] != value) list.Add(value);
    }

    private const MeshTopology TrianglesTopology = MeshTopology.Triangles;
}
