using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Un mesh de voiture qui peut se cabosser (utilisé par VehicleDeformation, pas un composant).
///
/// Tant que la voiture n'a rien pris, elle garde le mesh partagé du modèle (aucun coût).
/// Au premier choc qui la touche, elle reçoit sa propre copie, qu'on déforme ensuite :
///  - les sommets proches du point de choc sont enfoncés, avec une bosse douce (fort au centre, nul au bord) ;
///  - l'enfoncement total d'un endroit est plafonné, pour que la tôle ne traverse jamais l'intérieur ;
///  - les sommets placés au même endroit bougent ensemble : pas de fente aux coutures ;
///  - l'éclairage (normales) est recalculé seulement autour de la bosse, en gardant les arêtes vives du modèle.
/// </summary>
public sealed class DeformableMesh
{
    // Une normale n'est lissée qu'avec les faces orientées à moins de 60° de la sienne d'origine (cos 60° = 0,5)
    private const float CreaseCos = 0.5f;

    private static readonly HashSet<Mesh> warnedUnreadable = new HashSet<Mesh>();

    private readonly MeshFilter filter;
    private readonly Renderer renderer;
    private readonly Mesh original;
    private readonly MeshDeformTopology topology;

    private Mesh copy;
    private Vector3[] current, normals;
    private Vector3[] faceNormals;
    private int[] faceStamp;
    private int stamp;

    // Réutilisés d'un choc à l'autre (pas d'allocation)
    private readonly List<int> touchedWelds = new List<int>();
    private readonly HashSet<int> dirtyTriangles = new HashSet<int>();
    private readonly HashSet<int> dirtyVertices = new HashSet<int>();

    private DeformableMesh(MeshFilter filter, Renderer renderer, MeshDeformTopology topology)
    {
        this.filter = filter;
        this.renderer = renderer;
        original = filter.sharedMesh;
        this.topology = topology;
    }

    /// <summary>
    /// Prépare la déformation de ce MeshFilter (sans copier le mesh). Null s'il n'a pas de mesh,
    /// pas de MeshRenderer, ou si le mesh n'est pas lisible par le code (un avertissement est alors affiché, une fois).
    /// </summary>
    public static DeformableMesh TryCreate(MeshFilter filter)
    {
        if (filter == null || filter.sharedMesh == null) return null;
        if (!filter.TryGetComponent<MeshRenderer>(out var meshRenderer)) return null;

        var mesh = filter.sharedMesh;
        var topology = MeshDeformTopology.Get(mesh);
        if (topology == null)
        {
            if (warnedUnreadable.Add(mesh))
                Debug.LogWarning($"Déformation : le mesh « {mesh.name} » n'est pas lisible. Sélectionne le modèle dans Assets, " +
                                 "coche Read/Write dans l'onglet Model puis Apply.", filter);
            return null;
        }
        if (topology.triangles.Length == 0) return null;
        return new DeformableMesh(filter, meshRenderer, topology);
    }

    /// <summary>Boîte englobante du mesh dans le monde (telle qu'affichée).</summary>
    public Bounds WorldBounds => renderer.bounds;

    /// <summary>Vrai si ce mesh a déjà reçu sa propre copie (il a été déformé au moins une fois).</summary>
    public bool IsDeformed => copy != null;

    /// <summary>
    /// Enfonce la tôle autour de worldPoint, dans la direction worldDirection.
    /// radius : rayon de la bosse (m) ; depth : enfoncement au centre (m) ; maxDisplacement : enfoncement total maximal (m).
    /// Renvoie vrai si au moins un sommet a bougé.
    /// </summary>
    public bool Dent(Vector3 worldPoint, Vector3 worldDirection, float radius, float depth, float maxDisplacement)
    {
        if (filter == null || radius <= 0f || depth <= 0f || worldDirection.sqrMagnitude < 1e-8f) return false;

        Vector3 dir = worldDirection.normalized;
        Matrix4x4 toWorld = filter.transform.localToWorldMatrix;
        Matrix4x4 toLocal = filter.transform.worldToLocalMatrix;
        Vector3[] originalVertices = topology.originalVertices;
        int[][] verticesOfWeld = topology.verticesOfWeld;
        float radiusSqr = radius * radius;

        touchedWelds.Clear();
        for (int g = 0; g < verticesOfWeld.Length; g++)
        {
            int[] group = verticesOfWeld[g];
            int r = group[0];

            // La distance se mesure depuis la forme d'origine : une bosse ne « glisse » pas au fil des chocs
            Vector3 worldOriginal = toWorld.MultiplyPoint3x4(originalVertices[r]);
            float distanceSqr = (worldOriginal - worldPoint).sqrMagnitude;
            if (distanceSqr >= radiusSqr) continue;

            float t = Mathf.Sqrt(distanceSqr) / radius;
            float push = depth * (1f - t * t * (3f - 2f * t));
            if (push < 1e-5f) continue;

            EnsureBuffers();
            Vector3 worldCurrent = toWorld.MultiplyPoint3x4(current[r]);
            Vector3 offset = worldCurrent - worldOriginal + dir * push;
            if (offset.sqrMagnitude > maxDisplacement * maxDisplacement)
                offset = offset.normalized * maxDisplacement;

            Vector3 local = toLocal.MultiplyPoint3x4(worldOriginal + offset);
            for (int i = 0; i < group.Length; i++) current[group[i]] = local;
            touchedWelds.Add(g);
        }

        if (touchedWelds.Count == 0) return false;

        if (copy == null)
        {
            copy = Object.Instantiate(original);
            copy.name = original.name + " (déformé)";
            copy.MarkDynamic();
            filter.sharedMesh = copy;
        }

        RecalculateNormalsAroundTouched();
        copy.SetVertices(current);
        copy.SetNormals(normals);
        copy.RecalculateBounds();
        return true;
    }

    /// <summary>Rend le mesh partagé d'origine au MeshFilter et détruit la copie.</summary>
    public void Dispose()
    {
        if (copy == null) return;
        if (filter != null && filter.sharedMesh == copy) filter.sharedMesh = original;
        Object.Destroy(copy);
        copy = null;
    }

    private void EnsureBuffers()
    {
        if (current != null) return;
        current = (Vector3[])topology.originalVertices.Clone();
        normals = (Vector3[])topology.originalNormals.Clone();
        int triangleCount = topology.triangles.Length / 3;
        faceNormals = new Vector3[triangleCount];
        faceStamp = new int[triangleCount];
    }

    // Normales recalculées seulement pour les sommets des triangles qui touchent la zone enfoncée
    private void RecalculateNormalsAroundTouched()
    {
        int[] triangles = topology.triangles;
        int[][] trianglesOfWeld = topology.trianglesOfWeld;
        int[] weldOf = topology.weldOf;
        Vector3[] originalNormals = topology.originalNormals;
        Vector3[] originalFaceNormals = topology.originalFaceNormals;

        dirtyTriangles.Clear();
        dirtyVertices.Clear();
        foreach (int g in touchedWelds)
            foreach (int t in trianglesOfWeld[g])
                dirtyTriangles.Add(t);
        foreach (int t in dirtyTriangles)
        {
            dirtyVertices.Add(triangles[t * 3]);
            dirtyVertices.Add(triangles[t * 3 + 1]);
            dirtyVertices.Add(triangles[t * 3 + 2]);
        }

        stamp++; // les normales de faces calculées pendant ce passage sont valables jusqu'au prochain
        foreach (int v in dirtyVertices)
        {
            Vector3 reference = originalNormals[v];
            Vector3 sum = Vector3.zero;
            foreach (int t in trianglesOfWeld[weldOf[v]])
            {
                if (Vector3.Dot(originalFaceNormals[t], reference) <= CreaseCos) continue; // arête vive : on ne lisse pas
                sum += FaceNormal(t, triangles);
            }
            if (sum.sqrMagnitude > 1e-12f) normals[v] = sum.normalized;
        }
    }

    // Normale de la face dans sa forme actuelle, non normalisée (les grands triangles comptent plus)
    private Vector3 FaceNormal(int t, int[] triangles)
    {
        if (faceStamp[t] == stamp) return faceNormals[t];
        Vector3 a = current[triangles[t * 3]], b = current[triangles[t * 3 + 1]], c = current[triangles[t * 3 + 2]];
        faceNormals[t] = Vector3.Cross(b - a, c - a);
        faceStamp[t] = stamp;
        return faceNormals[t];
    }
}
