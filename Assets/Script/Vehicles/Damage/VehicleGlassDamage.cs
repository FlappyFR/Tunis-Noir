using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Vitres de la voiture. Les vitres latérales et arrière sont en verre trempé : un choc moyen les couvre de mini-fissures,
/// le suivant (ou un choc plus fort) les fait éclater en centaines de petits grains qui restent par terre.
/// Le pare-brise est feuilleté : il s'étoile et blanchit à chaque coup, et ne cède qu'à un choc extrême.
/// Les réglages viennent de VehicleDamageData ; les chocs sont transmis par VehicleDamageManager.
/// </summary>
public class VehicleGlassDamage : MonoBehaviour, IShotReceiver
{
    // Distance (m) à laquelle une vitre ne reçoit plus que la moitié du choc
    private const float HalfShareDistance = 0.6f;
    // Une pièce tombée qui heurte le sol au-dessus de cette part du seuil casse sa vitre
    private const float DroppedPartFactor = 0.5f;
    // Une vitre trempée déjà fissurée ne tient plus à rien : cette part du seuil suffit
    private const float CrackedFactor = 0.45f;

    private sealed class Pane
    {
        public GlassSettings settings;
        public GlassPane glass;
        public Bounds bounds;       // repère de la voiture, voiture intacte
        public Matrix4x4 carToPane; // place de la vitre sur la voiture intacte
        public ImpactWear wear;
        public bool breaking;       // cassera dans les images qui suivent
        public int seed;
    }

    private VehicleDamageData data;
    private Rigidbody rb;
    private VehicleDeformation deformation;
    private readonly List<Pane> panes = new List<Pane>();
    private Queue<Action> work;

    /// <summary>Appelé quand une vitre change d'état (nom de la vitre, nouvel état).</summary>
    public event Action<string, VehicleGlassState> GlassChanged;

    /// <summary>Prépare les vitres. Appelé une fois par VehicleDamageManager, voiture intacte.</summary>
    public void Init(VehicleDamageData damageData, Queue<Action> workQueue)
    {
        work = workQueue;
        data = damageData;
        rb = GetComponent<Rigidbody>();
        deformation = GetComponent<VehicleDeformation>();
        foreach (var settings in data.glass)
        {
            Transform t = VehicleDamageManager.FindDeep(transform, settings.glassName);
            var renderers = t != null ? t.GetComponentsInChildren<Renderer>(true) : null;
            if (renderers == null || renderers.Length == 0)
            {
                Debug.LogWarning($"{name} : vitre « {settings.glassName} » introuvable.", this);
                continue;
            }
            int seed = panes.Count + 1;
            panes.Add(new Pane
            {
                settings = settings, glass = new GlassPane(t, renderers, settings.kind, seed), seed = seed,
                bounds = VehicleDamageManager.BoundsInCar(transform, t),
                carToPane = t.worldToLocalMatrix * transform.localToWorldMatrix
            });
        }
    }

    /// <summary>Vitres cassées, puis fissurées. Les verres de phare ne comptent pas.</summary>
    public void Compter(out int casses, out int fissures)
    {
        casses = fissures = 0;
        foreach (var p in panes)
        {
            if (p.settings.kind == GlassKind.Lens) continue;
            if (p.glass.State == VehicleGlassState.Broken) casses++;
            else if (p.glass.State != VehicleGlassState.Intact) fissures++;
        }
    }

    public VehicleGlassState GetState(string glassName)
    {
        var pane = panes.Find(p => p.settings.glassName == glassName);
        return pane != null ? pane.glass.State : VehicleGlassState.Intact;
    }

    /// <summary>Répartit un choc entre les vitres : surtout les plus proches, et un peu toutes (la caisse se tord).</summary>
    public void ApplyImpacts(CrushImpact[] impacts, int count)
    {
        foreach (var pane in panes)
        {
            // Déjà partie avec sa portière : elle ne reçoit plus les chocs de la voiture
            if (pane.breaking || !IsOnCar(pane)) continue;
            float load = 0f;
            int strongest = 0;
            for (int i = 0; i < count; i++)
            {
                float d = Mathf.Sqrt(pane.bounds.SqrDistance(impacts[i].point)) / HalfShareDistance;
                float received = impacts[i].speed * Mathf.Max(data.bodyFlex, 1f / (1f + d * d));
                if (received > load) { load = received; strongest = i; }
            }
            Vector3 point = transform.TransformPoint(impacts[strongest].point);
            Vector3 direction = transform.TransformDirection(impacts[strongest].direction);
            Receive(pane, load, point, direction, direction * (impacts[strongest].speed * 0.12f));
        }
    }

    private void Receive(Pane pane, float load, Vector3 point, Vector3 direction, Vector3 push)
    {
        float limit = pane.settings.breakSpeed;
        if (pane.settings.kind == GlassKind.Tempered && pane.glass.State == VehicleGlassState.Cracked) limit *= CrackedFactor;
        bool breaks = load >= limit;
        load = pane.wear.Add(load);
        if (breaks || load >= pane.settings.breakSpeed)
        {
            pane.breaking = true;
            work.Enqueue(() => Break(pane, point, push, load));
        }
        else if (pane.settings.crackSpeed > 0f && load >= pane.settings.crackSpeed)
        {
            pane.glass.Crack(pane.bounds.size == Vector3.zero ? point : ClosestOnPane(pane, point), direction, Mathf.Lerp(0.6f, 1.6f, load / pane.settings.breakSpeed));
            GlassChanged?.Invoke(pane.settings.glassName, pane.glass.State);
        }
    }

    private Vector3 ClosestOnPane(Pane pane, Vector3 point) => transform.TransformPoint(pane.bounds.ClosestPoint(transform.InverseTransformPoint(point)));

    private bool IsOnCar(Pane pane) => pane.glass.State != VehicleGlassState.Broken && pane.glass.transform != null && pane.glass.transform.IsChildOf(transform);

    /// <summary>Balle : traverse le pare-brise en laissant une petite étoile, fait éclater une vitre trempée.</summary>
    public bool OnShot(Vector3 point, Vector3 direction)
    {
        Pane target = null;
        float closest = 0.7f; // la forme de collision passe un peu devant la vitre
        foreach (var pane in panes)
            if (!pane.breaking && IsOnCar(pane) && pane.glass.Raycast(point - direction * 0.1f, direction, closest, out float d)) { closest = d; target = pane; }
        if (target == null) return false;
        point += direction * (closest - 0.1f);
        if (target.settings.kind == GlassKind.Laminated)
        {
            target.glass.Crack(point, direction, 0.3f);
            GlassChanged?.Invoke(target.settings.glassName, target.glass.State);
        }
        else Break(target, point, direction * 1.5f, 8f);
        return true;
    }

    /// <summary>Quelqu'un la casse de l'intérieur (coude, pied).</summary>
    public void BriserLaVitre(string glassName, Vector3 point, Vector3 push)
    {
        foreach (var pane in panes)
            if (pane.settings.glassName == glassName && !pane.breaking && IsOnCar(pane)) { Break(pane, ClosestOnPane(pane, point), push, 9f); return; }
    }

    /// <summary>Quelqu'un passe à travers : le pare-brise éclate, quel que soit le choc.</summary>
    public void BriserLePareBrise(Vector3 point, Vector3 push)
    {
        foreach (var pane in panes)
            if (pane.settings.kind == GlassKind.Laminated && !pane.breaking && IsOnCar(pane)) { Break(pane, ClosestOnPane(pane, point), push, 20f); return; }
    }

    /// <summary>Une pièce décrochée (portière) heurte quelque chose : la vitre qu'elle porte casse.</summary>
    public void ApplyHit(Transform part, float speed)
    {
        foreach (var pane in panes)
            if (pane.glass.State != VehicleGlassState.Broken && pane.glass.transform != null && pane.glass.transform.IsChildOf(part)
                && speed >= pane.settings.breakSpeed * DroppedPartFactor)
                Break(pane, pane.glass.main.bounds.center, Vector3.zero, speed);
    }

    /// <summary>
    /// Incendie : une vitre prise dans le feu éclate sous la chaleur. origin et reach : départ et avancée du feu (repère de la voiture, m).
    /// Une seule vitre par appel, pour qu'elles cèdent l'une après l'autre.
    /// </summary>
    public void ApplyHeat(Vector3 origin, float reach)
    {
        foreach (var pane in panes)
        {
            if (pane.breaking || !IsOnCar(pane) || Vector3.Distance(origin, pane.bounds.center) + 0.5f > reach) continue;
            Break(pane, pane.glass.main.bounds.center, Vector3.zero, 1f);
            return;
        }
    }

    /// <summary>Toutes les vitres neuves.</summary>
    public void Repair()
    {
        foreach (var pane in panes)
        {
            pane.wear = default;
            pane.breaking = false;
            if (pane.glass.State == VehicleGlassState.Intact || pane.glass.transform == null) continue;
            pane.glass.Restore();
            GlassChanged?.Invoke(pane.settings.glassName, VehicleGlassState.Intact);
        }
    }

    private void Break(Pane pane, Vector3 point, Vector3 push, float force)
    {
        if (pane.glass.State == VehicleGlassState.Broken || pane.glass.transform == null) return;
        pane.breaking = true;
        var main = pane.glass.main;
        var body = pane.glass.transform.GetComponentInParent<Rigidbody>();
        Vector3 velocity = body != null ? body.GetPointVelocity(main.bounds.center) : Vector3.zero;
        // Avant le choc, la voiture allait plus vite : une partie du verre continue sur sa lancée
        Vector3 before = body == rb && deformation != null && deformation.RecentImpact ? deformation.VelocityBeforeImpact : velocity;

        pane.glass.Break(point, before, push, force);
        if (pane.settings.kind != GlassKind.Tempered) SpawnShards(pane, velocity, before, push);
        GlassChanged?.Invoke(pane.settings.glassName, pane.glass.State);
    }

    // Grands éclats modélisés : plaques du pare-brise, morceaux de phares
    private void SpawnShards(Pane pane, Vector3 velocity, Vector3 before, Vector3 push)
    {
        if (data.debrisModel == null) return;
        bool own = !string.IsNullOrEmpty(pane.settings.shardGroup);
        Transform group = VehicleDamageManager.FindDeep(data.debrisModel.transform, own ? pane.settings.shardGroup : data.genericShardGroup);
        if (group == null) return;
        var shards = GlassShards.Create(gameObject.scene, pane.seed);
        Transform t = pane.glass.transform;
        if (own)
        {
            // Les éclats sont rangés à leur place sur la voiture : ils recomposent exactement la vitre
            Matrix4x4 place = t.localToWorldMatrix * pane.carToPane * data.debrisModel.transform.worldToLocalMatrix;
            foreach (Transform shard in group) shards.Add(shard, place * shard.localToWorldMatrix, null, velocity, before, push);
        }
        else
        {
            var main = pane.glass.main;
            shards.AddGeneric(group, main.transform, main.localBounds, main.sharedMaterial, velocity, before, push);
        }
        shards.Launch();
    }
}
