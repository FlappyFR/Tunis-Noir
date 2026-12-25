using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Grands éclats (pare-brise, fenêtre, phare) et lambeaux de pneu : ils tombent, rebondissent une ou deux fois, restent au sol puis disparaissent.
///
/// Mouvement calculé ici, sans Rigidbody ni collider : des dizaines d'éclats physiques feraient sursauter les roues,
/// gêneraient les tirs et la vue des passants, et coûteraient bien plus cher.
/// </summary>
public class GlassShards : MonoBehaviour
{
    private const int MaxShards = 400;          // dans tout le jeu ; au-delà, la vitre cassée depuis le plus longtemps disparaît
    private const int GenericCount = 8;
    private const float GenericScale = 0.35f;
    private const float Lifetime = 25f, ShrinkTime = 1.5f;
    private const float Bounce = 0.25f, Slide = 0.55f;
    private const float MaxFallTime = 8f;

    private struct Shard
    {
        public Transform transform;
        public Vector3 velocity, spinAxis, normal, scale;
        public float spinSpeed;
        public int bounces;
        public bool resting;
    }

    private static readonly List<GlassShards> all = new List<GlassShards>();
    private static readonly Dictionary<Mesh, Vector3> normals = new Dictionary<Mesh, Vector3>();
    private static readonly RaycastHit[] hits = new RaycastHit[8];

    // Le projet ne recharge pas les scripts en entrant en Play
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        all.Clear();
        normals.Clear();
    }

    private readonly List<Shard> shards = new List<Shard>();
    private System.Random random;   // graine fixe : deux chocs identiques donnent les mêmes éclats
    private float age;
    private int moving;

    public static GlassShards Create(Scene scene, int seed, string objectName = "Éclats de verre")
    {
        var go = new GameObject(objectName);
        SceneManager.MoveGameObjectToScene(go, scene);
        var result = go.AddComponent<GlassShards>();
        result.random = new System.Random(seed);
        return result;
    }

    /// <summary>Ajoute un éclat, copié du modèle de débris, à cette place dans le monde.</summary>
    public void Add(Transform source, Matrix4x4 place, Material material, Vector3 velocity, Vector3 velocityBefore, Vector3 push)
    {
        if (!source.TryGetComponent<MeshFilter>(out var sourceFilter) || !source.TryGetComponent<MeshRenderer>(out var sourceRenderer)) return;
        Add(sourceFilter.sharedMesh, material != null ? material : sourceRenderer.sharedMaterial, place, velocity, velocityBefore, push);
    }

    /// <summary>Ce mesh a été créé pour cet éclat : il sera détruit avec lui.</summary>
    public void Own(Mesh mesh) => owned.Add(mesh);
    private readonly List<Mesh> owned = new List<Mesh>();

    /// <summary>Ajoute un éclat fait de ce mesh.</summary>
    public void Add(Mesh mesh, Material material, Matrix4x4 place, Vector3 velocity, Vector3 velocityBefore, Vector3 push)
    {
        var go = new GameObject(mesh.name);
        go.transform.SetParent(transform, false);
        go.transform.SetPositionAndRotation(place.GetColumn(3), place.rotation);
        go.transform.localScale = place.lossyScale;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = material;
        r.shadowCastingMode = ShadowCastingMode.Off;

        shards.Add(new Shard
        {
            transform = go.transform,
            scale = go.transform.localScale,
            normal = MainNormal(mesh),
            velocity = Vector3.Lerp(velocity, velocityBefore, Range(0.05f, 0.5f)) + push * Range(0.3f, 1f) + RandomDirection() * Range(0.2f, 1.4f),
            spinAxis = RandomDirection(),
            spinSpeed = Range(90f, 700f)
        });
    }

    /// <summary>Quelques petits éclats dans la boîte d'un verre qui n'a pas les siens (phare, feu).</summary>
    public void AddGeneric(Transform group, Transform pane, Bounds localBounds, Material material, Vector3 velocity, Vector3 velocityBefore, Vector3 push)
    {
        int count = Mathf.Min(GenericCount, group.childCount);
        for (int i = 0; i < count; i++)
        {
            Vector3 local = localBounds.center + Vector3.Scale(localBounds.extents, new Vector3(Range(-0.8f, 0.8f), Range(-0.8f, 0.8f), Range(-0.8f, 0.8f)));
            Quaternion rotation = pane.rotation * Quaternion.AngleAxis(Range(0f, 360f), RandomDirection());
            Add(group.GetChild(i), Matrix4x4.TRS(pane.TransformPoint(local), rotation, Vector3.one * GenericScale), material, velocity, velocityBefore, push);
        }
    }

    /// <summary>Tous les éclats sont ajoutés : la limite globale est appliquée.</summary>
    public void Launch()
    {
        moving = shards.Count;
        all.Add(this);
        int total = 0;
        foreach (var s in all) total += s.shards.Count;
        while (total > MaxShards && all.Count > 1)
        {
            var oldest = all[0];
            total -= oldest.shards.Count;
            all.RemoveAt(0);
            Destroy(oldest.gameObject);
        }
    }

    private void OnDestroy()
    {
        all.Remove(this);
        foreach (var mesh in owned)
        {
            normals.Remove(mesh);
            Destroy(mesh);
        }
    }

    private void Update()
    {
        age += Time.deltaTime;
        if (age > Lifetime + ShrinkTime) { Destroy(gameObject); return; }
        if (age > Lifetime)
        {
            float size = 1f - (age - Lifetime) / ShrinkTime;
            foreach (var s in shards) s.transform.localScale = s.scale * size;
            return;
        }
        if (moving == 0) return;

        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        for (int i = 0; i < shards.Count; i++)
        {
            var s = shards[i];
            if (s.resting) continue;
            Step(ref s, dt);
            if (age > MaxFallTime) s.resting = true;
            if (s.resting) moving--;
            shards[i] = s;
        }
    }

    private static void Step(ref Shard s, float dt)
    {
        s.velocity += Physics.gravity * dt;
        Vector3 position = s.transform.position, move = s.velocity * dt;
        float distance = move.magnitude;
        if (distance > 1e-5f && FindGround(position, move / distance, distance + 0.01f, out RaycastHit hit))
        {
            bool floor = hit.normal.y > 0.5f;
            if (floor && (s.bounces >= 2 || s.velocity.sqrMagnitude < 1f))
            {
                // Posé à plat
                Vector3 up = s.transform.rotation * s.normal;
                if (Vector3.Dot(up, hit.normal) < 0f) up = -up;
                s.transform.SetPositionAndRotation(hit.point + hit.normal * 0.004f, Quaternion.FromToRotation(up, hit.normal) * s.transform.rotation);
                s.resting = true;
                return;
            }
            Vector3 along = Vector3.ProjectOnPlane(s.velocity, hit.normal);
            s.velocity = along * Slide - (s.velocity - along) * Bounce;
            s.spinSpeed *= 0.5f;
            if (floor) s.bounces++;
            s.transform.position = hit.point + hit.normal * 0.01f;
            return;
        }
        s.transform.SetPositionAndRotation(position + move, Quaternion.AngleAxis(s.spinSpeed * dt, s.spinAxis) * s.transform.rotation);
    }

    // Décor seulement : les éclats partent de l'intérieur de la voiture et ne doivent pas s'y poser
    private static bool FindGround(Vector3 origin, Vector3 direction, float distance, out RaycastHit best)
    {
        best = default;
        int count = Physics.RaycastNonAlloc(origin, direction, hits, distance, ~0, QueryTriggerInteraction.Ignore);
        float closest = float.PositiveInfinity;
        for (int i = 0; i < count; i++)
            if (hits[i].rigidbody == null && hits[i].distance < closest) { closest = hits[i].distance; best = hits[i]; }
        return closest < float.PositiveInfinity;
    }

    // Normale de la grande face de l'éclat : sert à le poser à plat
    private static Vector3 MainNormal(Mesh mesh)
    {
        if (normals.TryGetValue(mesh, out var normal)) return normal;
        normal = Vector3.up;
        if (mesh.isReadable)
        {
            Vector3[] v = mesh.vertices;
            int[] t = mesh.triangles;
            float largest = 0f;
            for (int i = 0; i < t.Length; i += 3)
            {
                Vector3 cross = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]);
                if (cross.sqrMagnitude > largest) { largest = cross.sqrMagnitude; normal = cross.normalized; }
            }
        }
        normals[mesh] = normal;
        return normal;
    }

    private float Range(float min, float max) => min + (max - min) * (float)random.NextDouble();

    private Vector3 RandomDirection()
    {
        float y = Range(-1f, 1f), angle = Range(0f, 2f * Mathf.PI), r = Mathf.Sqrt(1f - y * y);
        return new Vector3(r * Mathf.Cos(angle), y, r * Mathf.Sin(angle));
    }
}
