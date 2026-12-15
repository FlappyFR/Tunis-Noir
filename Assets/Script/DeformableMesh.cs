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

    // Le projet ne recharge pas les scripts en entrant en Play : l'avertissement doit pouvoir réapparaître
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetWarnings() => warnedUnreadable.Clear();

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
    /// Cherche la tôle sur la droite qui part de origin vers l'intérieur (inward, normalisé), jusqu'à maxDistance :
    /// le point de ce mesh (forme actuelle, bosses comprises) le plus proche de cette droite, à au plus maxOffset d'elle.
    /// Si ce point fait mieux que bestScore, met à jour bestScore et écrit dans bestOriginalPoint sa position
    /// d'origine dans le monde (pour que les chocs répétés s'additionnent au même endroit). Renvoie vrai dans ce cas.
    /// </summary>
    public bool FindSurfacePoint(Vector3 origin, Vector3 inward, float maxDistance, float maxOffset,
                                 ref float bestScore, ref Vector3 bestOriginalPoint)
    {
        if (filter == null) return false;
        const float behind = 0.05f; // la tôle peut dépasser très légèrement du point de contact
        Matrix4x4 toWorld = filter.transform.localToWorldMatrix;
        Matrix4x4 toLocal = filter.transform.worldToLocalMatrix;
        Vector3[] vertices = current ?? topology.originalVertices;
        Vector3[] originalVertices = topology.originalVertices;
        int[][] verticesOfWeld = topology.verticesOfWeld;

        // Boîte (dans le repère du mesh) qui contient le segment de recherche élargi de maxOffset
        Vector3 worldA = origin - inward * behind, worldB = origin + inward * maxDistance;
        Vector3 a = toLocal.MultiplyPoint3x4(worldA), b = toLocal.MultiplyPoint3x4(worldB);
        Vector3 localCenter = (a + b) * 0.5f;
        float reach = (maxDistance + behind) * 0.5f + maxOffset;
        Vector3 localExtent = new Vector3(
            (Mathf.Abs(toLocal.m00) + Mathf.Abs(toLocal.m01) + Mathf.Abs(toLocal.m02)) * reach,
            (Mathf.Abs(toLocal.m10) + Mathf.Abs(toLocal.m11) + Mathf.Abs(toLocal.m12)) * reach,
            (Mathf.Abs(toLocal.m20) + Mathf.Abs(toLocal.m21) + Mathf.Abs(toLocal.m22)) * reach);

        bool improved = false;
        for (int g = 0; g < verticesOfWeld.Length; g++)
        {
            int r = verticesOfWeld[g][0];
            Vector3 lo = vertices[r] - localCenter;
            if (Mathf.Abs(lo.x) > localExtent.x || Mathf.Abs(lo.y) > localExtent.y || Mathf.Abs(lo.z) > localExtent.z) continue;

            Vector3 rel = toWorld.MultiplyPoint3x4(vertices[r]) - origin;
            float along = Vector3.Dot(rel, inward);
            if (along < -behind || along > maxDistance) continue;
            float offset = (rel - inward * along).magnitude;
            if (offset > maxOffset) continue;

            // Le plus près de la droite, et à égalité le premier rencontré en entrant dans la voiture
            float score = offset + 0.25f * Mathf.Max(along, 0f);
            if (score >= bestScore) continue;
            bestScore = score;
            bestOriginalPoint = toWorld.MultiplyPoint3x4(originalVertices[r]);
            improved = true;
        }
        return improved;
    }

    /// <summary>
    /// Enfonce la tôle autour de worldPoint, dans la direction worldDirection, et met le mesh à jour.
    /// radius : rayon de la bosse (m) ; depth : enfoncement au centre (m) ; maxDisplacement : enfoncement total maximal (m).
    /// Renvoie vrai si au moins un sommet a bougé.
    /// </summary>
    public bool Dent(Vector3 worldPoint, Vector3 worldDirection, float radius, float depth, float maxDisplacement)
    {
        AddDent(worldPoint, worldDirection, radius, depth, maxDisplacement);
        return Commit();
    }

    /// <summary>
    /// Comme Dent, sans mettre le mesh à jour : pour plusieurs points d'un même choc,
    /// appeler AddDent pour chacun puis Commit une seule fois (un seul envoi du mesh à la carte graphique).
    /// </summary>
    public void AddDent(Vector3 worldPoint, Vector3 worldDirection, float radius, float depth, float maxDisplacement)
    {
        if (filter == null || radius <= 0f || depth <= 0f || worldDirection.sqrMagnitude < 1e-8f) return;

        Vector3 dir = worldDirection.normalized;
        Matrix4x4 toWorld = filter.transform.localToWorldMatrix;
        Matrix4x4 toLocal = filter.transform.worldToLocalMatrix;
        Vector3[] originalVertices = topology.originalVertices;
        int[][] verticesOfWeld = topology.verticesOfWeld;
        float radiusSqr = radius * radius;

        // Boîte de la sphère d'influence dans le repère du mesh : rejette vite les sommets lointains
        Vector3 localCenter = toLocal.MultiplyPoint3x4(worldPoint);
        Vector3 localExtent = new Vector3(
            (Mathf.Abs(toLocal.m00) + Mathf.Abs(toLocal.m01) + Mathf.Abs(toLocal.m02)) * radius,
            (Mathf.Abs(toLocal.m10) + Mathf.Abs(toLocal.m11) + Mathf.Abs(toLocal.m12)) * radius,
            (Mathf.Abs(toLocal.m20) + Mathf.Abs(toLocal.m21) + Mathf.Abs(toLocal.m22)) * radius);

        for (int g = 0; g < verticesOfWeld.Length; g++)
        {
            int[] group = verticesOfWeld[g];
            int r = group[0];

            Vector3 lo = originalVertices[r] - localCenter;
            if (Mathf.Abs(lo.x) > localExtent.x || Mathf.Abs(lo.y) > localExtent.y || Mathf.Abs(lo.z) > localExtent.z) continue;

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
    }

    /// <summary>Applique au mesh les bosses ajoutées par AddDent. Renvoie vrai si au moins un sommet a bougé.</summary>
    public bool Commit()
    {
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
        touchedWelds.Clear();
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
        // Tous les sommets placés au même endroit reçoivent leur normale ensemble (sinon une couture de texture
        // garderait d'un côté l'ancienne normale : ligne d'éclairage visible)
        int[][] verticesOfWeld = topology.verticesOfWeld;
        foreach (int t in dirtyTriangles)
            for (int k = 0; k < 3; k++)
                foreach (int s in verticesOfWeld[weldOf[triangles[t * 3 + k]]])
                    dirtyVertices.Add(s);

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
