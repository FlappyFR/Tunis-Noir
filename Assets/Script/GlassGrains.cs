using UnityEngine;

/// <summary>
/// Petits grains de verre trempé : des centaines par vitre, qui giclent, rebondissent et RESTENT par terre.
/// Un seul système de particules pour tout le jeu. Quand la limite est atteinte, les plus vieux grains laissent leur place.
/// </summary>
public static class GlassGrains
{
    private const int MaxGrains = 4000;
    private static ParticleSystem system;

    // Le projet ne recharge pas les scripts en entrant en Play
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => system = null;

    public static int Count => system != null ? system.particleCount : 0;

    /// <summary>Un éclatement : d'où partent les grains, et comment.</summary>
    public struct Burst
    {
        public Mesh mesh;               // les grains partent de toute la surface de la vitre
        public Matrix4x4 toWorld;
        public int count;
        public float minSize, maxSize;
        public Vector3 velocity;        // vitesse de la vitre maintenant
        public Vector3 velocityBefore;  // et juste avant le choc : une partie du verre continue sur sa lancée
        public Vector3 push;            // poussée du choc
        public Vector3 impact;          // point du choc : les grains s'en écartent
        public float spread;            // force de l'éclatement (m/s)
        public float radius;            // seulement autour du choc ; 0 = toute la vitre
        public int seed;                // deux chocs identiques donnent les mêmes grains
    }

    public static void Spawn(in Burst b)
    {
        if (b.count <= 0 || b.mesh == null || !b.mesh.isReadable) return;
        if (system == null) system = Create();
        rest.Wake();
        var random = new System.Random(b.seed);
        float Range(float min, float max) => min + (max - min) * (float)random.NextDouble();

        Vector3[] vertices = b.mesh.vertices;
        int[] triangles = b.mesh.triangles;
        if (triangles.Length == 0) return;
        for (int i = 0; i < vertices.Length; i++) vertices[i] = b.toWorld.MultiplyPoint3x4(vertices[i]);

        // Surface cumulée : un grand triangle donne plus de grains qu'un petit
        var areas = new float[triangles.Length / 3];
        float total = 0f;
        for (int t = 0; t < areas.Length; t++)
        {
            Vector3 a = vertices[triangles[t * 3]];
            total += Vector3.Cross(vertices[triangles[t * 3 + 1]] - a, vertices[triangles[t * 3 + 2]] - a).magnitude;
            areas[t] = total;
        }

        var p = new ParticleSystem.EmitParams();
        for (int i = 0; i < b.count; i++)
        {
            Vector3 point = b.impact;
            for (int attempt = 0; attempt < 12; attempt++)
            {
                int t = System.Array.BinarySearch(areas, Range(0f, total));
                t = Mathf.Min(t < 0 ? ~t : t, areas.Length - 1) * 3;
                float u = Range(0f, 1f), v = Range(0f, 1f);
                if (u + v > 1f) { u = 1f - u; v = 1f - v; }
                Vector3 a = vertices[triangles[t]];
                point = a + (vertices[triangles[t + 1]] - a) * u + (vertices[triangles[t + 2]] - a) * v;
                if (b.radius <= 0f || (point - b.impact).sqrMagnitude < b.radius * b.radius) break;
            }

            Vector3 away = point - b.impact;
            float near = 1f / (1f + away.sqrMagnitude * 6f); // plus fort près du choc
            var jitter = new Vector3(Range(-1f, 1f), Range(-1f, 1f), Range(-1f, 1f));
            p.position = point;
            p.velocity = Vector3.Lerp(b.velocity, b.velocityBefore, Range(0.05f, 0.5f)) + b.push * Range(0.2f, 1.1f)
                       + (away.normalized * near + jitter * 0.6f) * (b.spread * Range(0.3f, 1f));
            // Surtout des petits grains, et quelques paquets encore collés
            float size = Mathf.Lerp(b.minSize, b.maxSize, Mathf.Pow((float)random.NextDouble(), 3f));
            p.startSize3D = new Vector3(size, size * Range(0.45f, 0.8f), size * Range(0.7f, 1f));
            p.rotation3D = new Vector3(Range(0f, 360f), Range(0f, 360f), Range(0f, 360f));
            system.Emit(p, 1);
        }
    }

    // Une fois tous les grains posés, on fige la simulation : ils restent visibles et ne coûtent plus rien au processeur
    private sealed class Rest : MonoBehaviour
    {
        private const float SettleTime = 5f;
        private float pauseAt;

        public void Wake()
        {
            pauseAt = Time.time + SettleTime;
            enabled = true;
            if (!system.isPlaying) system.Play();
        }

        private void Update()
        {
            if (Time.time < pauseAt) return;
            system.Pause();
            enabled = false;
        }
    }

    private static Rest rest;

    private static ParticleSystem Create()
    {
        var go = new GameObject("Grains de verre");
        rest = go.AddComponent<Rest>();
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = MaxGrains;
        main.startLifetime = 10f;
        main.startSize3D = true;
        main.startRotation3D = true;
        main.gravityModifier = 1f;
        main.ringBufferMode = ParticleSystemRingBufferMode.PauseUntilReplaced; // ils restent par terre
        var emission = ps.emission;
        emission.enabled = false;
        var shape = ps.shape;
        shape.enabled = false;
        var collision = ps.collision;
        collision.enabled = true;
        collision.type = ParticleSystemCollisionType.World;
        collision.mode = ParticleSystemCollisionMode.Collision3D;
        // Exacte : en qualité moyenne, Unity garde un sol approché et les grains passaient au travers.
        // Décor fixe seulement : ni voitures ni passants.
        collision.quality = ParticleSystemCollisionQuality.High;
        collision.enableDynamicColliders = false;
        collision.bounce = new ParticleSystem.MinMaxCurve(0.15f, 0.4f);
        collision.dampen = 0.45f;
        collision.lifetimeLoss = 0f;
        collision.radiusScale = 0.6f;

        var r = go.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Mesh;
        r.mesh = GrainMesh();
        r.alignment = ParticleSystemRenderSpace.World;
        r.sharedMaterial = VehicleFx.LoadMaterial("GlassGrain");
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        ps.Play();
        return ps;
    }

    // Un petit dé irrégulier, à arêtes vives : la forme des morceaux de verre trempé
    private static Mesh GrainMesh()
    {
        var random = new System.Random(7);
        var corner = new Vector3[8];
        for (int i = 0; i < 8; i++)
        {
            float R() => (float)random.NextDouble() * 0.26f;
            corner[i] = new Vector3((i & 1) == 0 ? -0.5f + R() : 0.5f - R(), (i & 2) == 0 ? -0.5f + R() : 0.5f - R(), (i & 4) == 0 ? -0.5f + R() : 0.5f - R());
        }
        int[] faces = { 0, 2, 3, 1, 4, 5, 7, 6, 0, 1, 5, 4, 2, 6, 7, 3, 0, 4, 6, 2, 1, 3, 7, 5 };
        var vertices = new Vector3[24];
        var triangles = new int[36];
        for (int f = 0; f < 6; f++)
        {
            for (int k = 0; k < 4; k++) vertices[f * 4 + k] = corner[faces[f * 4 + k]];
            int o = f * 4, t = f * 6;
            triangles[t] = o; triangles[t + 1] = o + 1; triangles[t + 2] = o + 2;
            triangles[t + 3] = o; triangles[t + 4] = o + 2; triangles[t + 5] = o + 3;
        }
        var mesh = new Mesh { name = "Grain de verre", vertices = vertices, triangles = triangles, hideFlags = HideFlags.DontSave };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }
}
