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
    private readonly List<int> dirtyTriangles = new List<int>();
    private readonly List<int> dirtyVertices = new List<int>();
    private int[] triangleMark, vertexMark; // = stamp quand l'élément est déjà dans la liste

    private DeformableMesh(MeshFilter filter, Renderer renderer, MeshDeformTopology topology)
    {
        this.filter = filter;
        this.renderer = renderer;
        original = filter.sharedMesh;
        this.topology = topology;
        int lod = filter.name.LastIndexOf("_LOD", System.StringComparison.Ordinal);
        IsDistantLod = lod >= 0 && !filter.name.EndsWith("_LOD0", System.StringComparison.Ordinal);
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

    /// <summary>Vrai pour une version simplifiée affichée de loin (objet nommé « ..._LOD1 », « ..._LOD2 »...).</summary>
    public bool IsDistantLod { get; }

    /// <summary>Vrai si le mesh est affiché en ce moment par une caméra.</summary>
    public bool IsVisible => renderer != null && renderer.isVisible;

    /// <summary>Vrai si ce mesh a déjà reçu sa propre copie (il a été déformé au moins une fois).</summary>
    public bool IsDeformed => copy != null;

    /// <summary>
    /// Cherche la tôle sur la droite qui part de origin vers l'intérieur (inward, normalisé), jusqu'à maxDistance :
    /// le point de ce mesh (forme actuelle, bosses comprises) le plus proche de cette droite, à au plus maxOffset d'elle.
    /// Si ce point fait mieux que bestScore, met à jour bestScore et écrit dans bestOriginalPoint sa position
    /// d'origine dans le monde (pour que les chocs répétés s'additionnent au même endroit). Renvoie vrai dans ce cas.
    /// </summary>
    public bool FindSurfacePoint(Vector3 origin, Vector3 inward, float maxDistance, float maxOffset,
                                 ref float bestScore, ref Vector3 bestOriginalPoint, ref Vector3 bestCurrentPoint)
    {
        if (filter == null) return false;
        const float behind = 0.05f; // la tôle peut dépasser très légèrement du point de contact
        Matrix4x4 toWorld = filter.transform.localToWorldMatrix;
        Matrix4x4 toLocal = filter.transform.worldToLocalMatrix;
        Vector3[] vertices = current ?? topology.originalVertices;
        Vector3[] originalVertices = topology.originalVertices;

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
        int[] first = topology.firstVertexOfWeld;
        for (int g = 0; g < first.Length; g++)
        {
            int r = first[g];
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
            bestCurrentPoint = toWorld.MultiplyPoint3x4(vertices[r]);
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

    private static readonly Vector4[] planes = new Vector4[16];

    /// <summary>
    /// Froisse la tôle contre un ou plusieurs obstacles (voir CrushImpact). Tout est exprimé dans le repère de la voiture.
    /// Quand plusieurs contacts d'un même choc touchent un sommet, seul le plus fort compte (ils ne s'additionnent pas).
    /// Renvoie vrai si au moins un sommet a bougé ; le mesh est mis à jour par Commit.
    /// </summary>
    public bool AddCrush(Transform car, CrushImpact[] impacts, int count, in CrushSettings settings)
    {
        if (filter == null) return false;
        Matrix4x4 toCar = car.worldToLocalMatrix * filter.transform.localToWorldMatrix;
        Matrix4x4 toMesh = toCar.inverse;
        Vector3[] originalVertices = topology.originalVertices;
        int[][] verticesOfWeld = topology.verticesOfWeld;

        // Distance à chaque obstacle, écrite directement dans le repère du mesh : along = normale · sommet + décalage.
        // Presque tous les sommets sont écartés par ce seul calcul.
        Bounds bounds = original.bounds;
        float nearest = float.PositiveInfinity;
        for (int i = 0; i < count; i++)
        {
            Vector3 n = impacts[i].inward;
            var normal = new Vector3(
                toCar.m00 * n.x + toCar.m10 * n.y + toCar.m20 * n.z,
                toCar.m01 * n.x + toCar.m11 * n.y + toCar.m21 * n.z,
                toCar.m02 * n.x + toCar.m12 * n.y + toCar.m22 * n.z);
            Vector3 origin = toCar.GetColumn(3);
            float distance = Vector3.Dot(origin - impacts[i].point, n) - impacts[i].length;
            planes[i] = new Vector4(normal.x, normal.y, normal.z, distance);
            float extent = Mathf.Abs(normal.x) * bounds.extents.x + Mathf.Abs(normal.y) * bounds.extents.y
                         + Mathf.Abs(normal.z) * bounds.extents.z;
            nearest = Mathf.Min(nearest, Vector3.Dot(normal, bounds.center) + distance - extent - settings.MaxLimit);
        }
        if (nearest >= 0f) return false; // mesh entièrement hors de portée

        int[] first = topology.firstVertexOfWeld;
        Vector3[] shape = current ?? originalVertices;
        bool moved = false;
        for (int g = 0; g < first.Length; g++)
        {
            int r = first[g];
            Vector3 v = shape[r];
            bool inReach = false;
            for (int i = 0; i < count; i++)
            {
                ref Vector4 plane = ref planes[i];
                if (plane.x * v.x + plane.y * v.y + plane.z * v.z + plane.w < 0f) { inReach = true; break; }
            }
            if (!inReach) continue;

            Vector3 now = toCar.MultiplyPoint3x4(v);
            float push = 0f;
            Vector3 direction = Vector3.zero;
            for (int i = 0; i < count; i++)
            {
                float p = impacts[i].PushAt(now);
                if (p > push) { push = p; direction = impacts[i].direction; }
            }
            if (push < 1e-4f) continue;

            Vector3 rest = toCar.MultiplyPoint3x4(originalVertices[r]);
            int[] group = verticesOfWeld[g];

            // Tôle déjà enfoncée : elle résiste davantage, jusqu'à sa limite
            float limit = settings.LimitAt(rest.z);
            Vector3 offset = now - rest;
            push *= 1f - settings.hardening * Mathf.Clamp01(offset.magnitude / limit);

            offset += direction * push;
            offset += settings.WrinkleAt(rest) * Mathf.Min(push, 0.2f);
            offset = Vector3.ClampMagnitude(offset, limit);

            EnsureBuffers();
            Vector3 local = toMesh.MultiplyPoint3x4(rest + offset);
            for (int i = 0; i < group.Length; i++) current[group[i]] = local;
            touchedWelds.Add(g);
            moved = true;
        }
        return moved;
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
        triangleMark = new int[triangleCount];
        vertexMark = new int[current.Length];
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
        stamp++; // les marques et les normales de faces de ce passage sont valables jusqu'au prochain
        foreach (int g in touchedWelds)
            foreach (int t in trianglesOfWeld[g])
                if (triangleMark[t] != stamp) { triangleMark[t] = stamp; dirtyTriangles.Add(t); }
        // Tous les sommets placés au même endroit reçoivent leur normale ensemble (sinon une couture de texture
        // garderait d'un côté l'ancienne normale : ligne d'éclairage visible)
        int[][] verticesOfWeld = topology.verticesOfWeld;
        foreach (int t in dirtyTriangles)
            for (int k = 0; k < 3; k++)
                foreach (int s in verticesOfWeld[weldOf[triangles[t * 3 + k]]])
                    if (vertexMark[s] != stamp) { vertexMark[s] = stamp; dirtyVertices.Add(s); }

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
