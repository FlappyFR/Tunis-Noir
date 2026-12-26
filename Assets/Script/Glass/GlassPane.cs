using System.Collections.Generic;
using UnityEngine;

/// <summary>Sorte de verre : elle décide comment la vitre casse.</summary>
public enum GlassKind
{
    /// <summary>Verre trempé (vitres latérales, lunette arrière, abribus) : mini-fissures partout, puis tombe en petits grains.</summary>
    Tempered,
    /// <summary>Verre feuilleté (pare-brise) : un film retient les morceaux, il se couvre d'étoiles et blanchit mais tient.</summary>
    Laminated,
    /// <summary>Verre ordinaire (fenêtre, vitrine) : se fend puis casse en grands morceaux pointus ; ceux du bord restent dans le cadre.</summary>
    Window,
    /// <summary>Plastique ou verre de phare : quelques éclats.</summary>
    Lens
}

public enum VehicleGlassState { Intact, Cracked, Broken }

/// <summary>
/// Une vitre qui se fissure et se casse, quelle que soit la chose qui la porte : utilisée par VehicleGlassDamage (voitures)
/// et BreakableGlass (décor). Pas un composant.
/// La force du choc décide de l'état ; le point touché et l'angle décident du motif et de la direction des morceaux.
/// </summary>
public sealed class GlassPane
{
    private const int MaxStars = 3;
    private const float NetTile = 0.24f;             // taille réelle (m) du motif de mini-fissures
    private const float GrainsPerSquareMetre = 800f;
    private static readonly int BaseMapST = Shader.PropertyToID("_BaseMap_ST");
    private static MaterialPropertyBlock block;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => block = null;

    public readonly Transform transform;
    public readonly GlassKind kind;
    public readonly Renderer main;
    public readonly Mesh mesh;
    public VehicleGlassState State { get; private set; }

    private readonly Renderer[] renderers;
    private readonly Material[][] originalMaterials;
    private readonly int seed;
    private readonly float width, height;
    private int stars;
    private bool net;

    public GlassPane(Transform transform, Renderer[] renderers, GlassKind kind, int seed)
    {
        this.transform = transform;
        this.renderers = renderers;
        this.kind = kind;
        this.seed = seed;
        main = renderers[0];
        mesh = main.GetComponent<MeshFilter>().sharedMesh;
        originalMaterials = System.Array.ConvertAll(renderers, r => r.sharedMaterials);
        // Largeur et hauteur (une vitre inclinée : la hauteur combine les deux petits côtés de sa boîte)
        Vector3 s = Vector3.Scale(mesh.bounds.size, main.transform.lossyScale);
        width = Mathf.Max(s.x, Mathf.Max(s.y, s.z));
        height = Mathf.Sqrt(Mathf.Max(s.sqrMagnitude - width * width, 0.01f));
    }

    /// <summary>Près du bord, le verre est plus fragile qu'au milieu : renvoie 1 au centre, jusqu'à 1,4 au bord.</summary>
    public float EdgeWeakness(Vector3 worldPoint)
    {
        Vector2 uv = NearestUV(worldPoint);
        float edge = Mathf.Min(Mathf.Min(uv.x, 1f - uv.x) * width, Mathf.Min(uv.y, 1f - uv.y) * height);
        return Mathf.Lerp(1.4f, 1f, Mathf.Clamp01(edge / 0.12f));
    }

    /// <summary>Fissure la vitre. direction : sens du choc ; size : taille de l'étoile en mètres (0,2 pour une balle, plus de 1 pour un accident).</summary>
    public void Crack(Vector3 worldPoint, Vector3 direction, float size)
    {
        if (State == VehicleGlassState.Broken || transform == null || kind == GlassKind.Lens) return;
        bool first = State == VehicleGlassState.Intact;
        State = VehicleGlassState.Cracked;
        if (kind != GlassKind.Tempered && stars < MaxStars) AddLayer("GlassStar", StarPlacement(worldPoint, direction, size));

        // Le verre trempé se fissure toujours en entier ; le pare-brise seulement après un gros choc ou plusieurs
        if (!net && (kind == GlassKind.Tempered || kind == GlassKind.Laminated && (size > 0.75f || stars >= 1 && size > 0.4f || stars >= 3)))
        {
            net = true;
            AddLayer("GlassNet", new Vector4(width / NetTile, height / NetTile, seed * 0.37f, seed * 0.61f));
        }
        if (kind != GlassKind.Tempered)
        {
            stars++;
            Spill(worldPoint, direction, first ? 25 : 12, 0.25f * size); // une fine pluie de verre au point du choc
        }
    }

    private void Spill(Vector3 point, Vector3 direction, int count, float radius)
    {
        var body = transform.GetComponentInParent<Rigidbody>();
        Vector3 velocity = body != null ? body.GetPointVelocity(point) : Vector3.zero;
        GlassGrains.Spawn(new GlassGrains.Burst
        {
            mesh = mesh, toWorld = main.transform.localToWorldMatrix, count = count, minSize = 0.003f, maxSize = 0.008f,
            velocity = velocity, velocityBefore = velocity, push = -direction * 0.8f, impact = point, spread = 1f,
            radius = Mathf.Max(radius, 0.05f), seed = seed * 31 + stars
        });
    }

    /// <summary>Fait éclater la vitre. force : violence du choc en m/s ; before : vitesse avant le choc ; push : poussée donnée aux morceaux.</summary>
    public void Break(Vector3 point, Vector3 before, Vector3 push, float force)
    {
        if (State == VehicleGlassState.Broken || transform == null) return;
        State = VehicleGlassState.Broken;
        foreach (var r in renderers) r.enabled = false;
        if (kind == GlassKind.Lens) return;

        var body = transform.GetComponentInParent<Rigidbody>();
        float area = width * height;
        bool window = kind == GlassKind.Window;
        GlassGrains.Spawn(new GlassGrains.Burst
        {
            mesh = mesh, toWorld = main.transform.localToWorldMatrix,
            count = Mathf.Clamp(Mathf.RoundToInt(area * GrainsPerSquareMetre * (window ? 0.25f : 1f)), 40, 700),
            minSize = window ? 0.004f : 0.007f, maxSize = window ? 0.018f : 0.03f,
            velocity = body != null ? body.GetPointVelocity(main.bounds.center) : Vector3.zero, velocityBefore = before,
            push = push, impact = point, spread = Mathf.Clamp(1.2f + force * 0.12f, 1.2f, 3.5f), seed = seed
        });
    }

    /// <summary>Vitre neuve.</summary>
    public void Restore()
    {
        State = VehicleGlassState.Intact;
        stars = 0;
        net = false;
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] == null) continue;
            for (int m = originalMaterials[i].Length; m < renderers[i].sharedMaterials.Length; m++) renderers[i].SetPropertyBlock(null, m);
            renderers[i].sharedMaterials = originalMaterials[i];
            renderers[i].enabled = true;
        }
    }

    /// <summary>Le rayon traverse-t-il la vitre ? distance : le long du rayon, en mètres.</summary>
    public bool Raycast(Vector3 origin, Vector3 direction, float maxDistance, out float distance)
    {
        distance = float.PositiveInfinity;
        if (transform == null) return false;
        Transform t = main.transform;
        Vector3 o = t.InverseTransformPoint(origin), d = t.InverseTransformVector(direction); // même paramètre que dans le monde
        Vector3[] v = mesh.vertices;
        int[] tris = mesh.triangles;
        for (int i = 0; i < tris.Length; i += 3)
        {
            Vector3 a = v[tris[i]], e1 = v[tris[i + 1]] - a, e2 = v[tris[i + 2]] - a;
            Vector3 p = Vector3.Cross(d, e2);
            float det = Vector3.Dot(e1, p);
            if (Mathf.Abs(det) < 1e-12f) continue;
            Vector3 s = o - a;
            float u = Vector3.Dot(s, p) / det;
            if (u < 0f || u > 1f) continue;
            Vector3 q = Vector3.Cross(s, e1);
            float w = Vector3.Dot(d, q) / det;
            if (w < 0f || u + w > 1f) continue;
            float hit = Vector3.Dot(e2, q) / det;
            if (hit >= 0f && hit <= maxDistance && hit < distance) distance = hit;
        }
        return distance < float.PositiveInfinity;
    }

    // Un matériau de plus sur le même mesh : Unity le redessine par-dessus la vitre
    private void AddLayer(string materialName, Vector4 placement)
    {
        var material = VehicleFx.LoadMaterial(materialName);
        if (material == null) return;
        block ??= new MaterialPropertyBlock();
        foreach (var r in renderers)
        {
            var materials = new List<Material>(r.sharedMaterials) { material };
            r.sharedMaterials = materials.ToArray();
            block.Clear();
            block.SetVector(BaseMapST, placement);
            r.SetPropertyBlock(block, materials.Count - 1);
        }
    }

    private Vector2 NearestUV(Vector3 worldPoint)
    {
        Vector3 local = main.transform.InverseTransformPoint(worldPoint);
        Vector3[] vertices = mesh.vertices;
        Vector2[] uvs = mesh.uv;
        Vector2 result = new Vector2(0.5f, 0.5f);
        if (uvs.Length != vertices.Length) return result;
        float best = float.PositiveInfinity;
        int[] tris = mesh.triangles;
        for (int i = 0; i < tris.Length; i += 3)
        {
            int a = tris[i], b = tris[i + 1], c = tris[i + 2];
            Vector3 w = ClosestOnTriangle(local, vertices[a], vertices[b], vertices[c]);
            float d = (vertices[a] * w.x + vertices[b] * w.y + vertices[c] * w.z - local).sqrMagnitude;
            if (d < best) { best = d; result = uvs[a] * w.x + uvs[b] * w.y + uvs[c] * w.z; }
        }
        return result;
    }

    // Point du triangle le plus proche de p, en coordonnées barycentriques (part de chaque sommet)
    private static Vector3 ClosestOnTriangle(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
    {
        Vector3 ab = b - a, ac = c - a, ap = p - a;
        float d00 = Vector3.Dot(ab, ab), d01 = Vector3.Dot(ab, ac), d11 = Vector3.Dot(ac, ac);
        float d20 = Vector3.Dot(ap, ab), d21 = Vector3.Dot(ap, ac), det = d00 * d11 - d01 * d01;
        if (det > 1e-14f)
        {
            float v = (d11 * d20 - d01 * d21) / det, w = (d00 * d21 - d01 * d20) / det;
            if (v >= 0f && w >= 0f && v + w <= 1f) return new Vector3(1f - v - w, v, w);
        }
        // En dehors : le plus proche est sur un des trois côtés
        float tab = Along(p, a, b), tac = Along(p, a, c), tbc = Along(p, b, c);
        float dab = (Vector3.Lerp(a, b, tab) - p).sqrMagnitude, dac = (Vector3.Lerp(a, c, tac) - p).sqrMagnitude, dbc = (Vector3.Lerp(b, c, tbc) - p).sqrMagnitude;
        if (dab <= dac && dab <= dbc) return new Vector3(1f - tab, tab, 0f);
        return dac <= dbc ? new Vector3(1f - tac, 0f, tac) : new Vector3(0f, 1f - tbc, tbc);
    }

    private static float Along(Vector3 p, Vector3 a, Vector3 b)
    {
        float length = (b - a).sqrMagnitude;
        return length > 1e-14f ? Mathf.Clamp01(Vector3.Dot(p - a, b - a) / length) : 0f;
    }

    // Échelle et décalage de la texture pour que l'étoile soit au point de la vitre le plus proche du choc
    private Vector4 StarPlacement(Vector3 worldPoint, Vector3 direction, float size)
    {
        Vector2 center = NearestUV(worldPoint);
        // Pas pile sur le joint de la vitre : l'étoile serait coupée en deux
        center = new Vector2(Mathf.Clamp(center.x, 0.12f, 0.88f), Mathf.Clamp(center.y, 0.15f, 0.85f));

        // Choc de biais : l'étoile s'étire dans le sens du coup
        Vector3 d = main.transform.InverseTransformDirection(direction);
        Vector3 b = mesh.bounds.size;
        float along = b.x >= b.y && b.x >= b.z ? d.x : b.y >= b.z ? d.y : d.z;
        float stretch = 1f + 0.7f * Mathf.Abs(along);
        size = Mathf.Max(size, 0.1f);
        // Motif retourné une fois sur deux : deux étoiles voisines ne sont pas identiques
        float flipX = ((seed + stars) & 1) == 0 ? 1f : -1f, flipY = ((seed + stars) & 2) == 0 ? 1f : -1f;
        var scale = new Vector2(flipX * width / (size * stretch), flipY * height / size);
        return new Vector4(scale.x, scale.y, 0.5f - center.x * scale.x, 0.5f - center.y * scale.y);
    }
}
