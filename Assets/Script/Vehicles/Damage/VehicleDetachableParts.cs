using System;
using System.Collections.Generic;
using UnityEngine;

public enum VehiclePartState { Attached, Hanging, Detached }

/// <summary>
/// Pièces de la voiture qui se décrochent : d'abord une fixation lâche et la pièce pend (capot entrouvert, pare-chocs
/// qui traîne), puis elle s'arrache et devient un objet physique avec les bosses qu'elle a reçues.
/// Les réglages viennent de VehicleDamageData ; les chocs sont transmis par VehicleDamageManager.
/// </summary>
[RequireComponent(typeof(Rigidbody), typeof(VehicleDeformation))]
public class VehicleDetachableParts : MonoBehaviour
{
    [Tooltip("Une pièce arrachée garde cette part de la vitesse d'avant le choc : elle part en avant quand la voiture s'arrête net.")]
    [Range(0f, 1f)] [SerializeField] private float keptSpeed = 0.35f;
    [Tooltip("Vitesse (km/h) à partir de laquelle le vent arrache un capot grand ouvert.")]
    [SerializeField] private float windTearSpeedKmh = 100f;

    // Solidité de la fixation restante, en newtons par kg de pièce
    private const float HingeStrengthPerKg = 600f;
    // Ouverture (degrés) à partir de laquelle le vent peut arracher la pièce
    private const float WindTearAngle = 35f;

    private sealed class Part
    {
        public DetachablePartSettings settings;
        public Transform transform;
        public Bounds bounds;           // repère de la voiture, voiture intacte
        public Collider[] colliders;
        public VehiclePartState state;
        public VehiclePartState planned; // état décidé par le dernier choc, appliqué dans les images qui suivent
        public ImpactWear wear;
        public DetachedPart body;       // null tant qu'elle fait partie de la voiture
        public HingeJoint joint;
        public FragilePartTrigger trigger;
        public bool HasOwnBody => body != null;
        public Transform parent;        // sa place sur la voiture, pour la réparation
        public Vector3 localPosition;
        public Quaternion localRotation;
    }

    private Rigidbody rb;
    private VehicleDeformation deformation;
    private VehicleGlassDamage glass;
    private LODGroup lodGroup;
    private Queue<Action> work;
    private readonly List<Part> parts = new List<Part>();
    private readonly List<DetachedPart> bodies = new List<DetachedPart>(); // tout ce qui s'est décroché de cette voiture

    /// <summary>Appelé quand une pièce change d'état (nom de la pièce, nouvel état).</summary>
    public event Action<string, VehiclePartState> PartChanged;

    /// <summary>Prépare les pièces. Appelé une fois par VehicleDamageManager, voiture intacte.</summary>
    public void Init(VehicleDamageData data, Queue<Action> workQueue)
    {
        work = workQueue;
        rb = GetComponent<Rigidbody>();
        deformation = GetComponent<VehicleDeformation>();
        glass = GetComponent<VehicleGlassDamage>();
        lodGroup = GetComponent<LODGroup>();
        if (lodGroup != null) originalLods = lodGroup.GetLODs();
        foreach (var settings in data.parts)
        {
            Transform t = VehicleDamageManager.FindDeep(transform, settings.partName);
            if (t == null)
            {
                Debug.LogWarning($"{name} : pièce détachable « {settings.partName} » introuvable.", this);
                continue;
            }
            var part = new Part
            {
                settings = settings, transform = t, colliders = t.GetComponentsInChildren<Collider>(true),
                bounds = VehicleDamageManager.BoundsInCar(transform, t),
                parent = t.parent, localPosition = t.localPosition, localRotation = t.localRotation
            };
            if (settings.fragile) MakeFragile(part);
            parts.Add(part);
        }
    }

    private LOD[] originalLods;

    /// <summary>Remet toutes les pièces à leur place, neuves. Leur tôle est redressée ensuite par VehicleDeformation.Repair.</summary>
    public void Repair()
    {
        foreach (var part in parts)
        {
            if (part.transform == null) continue;
            if (part.HasOwnBody)
            {
                // Tout de suite, et pas en fin d'image : le Rigidbody ne doit plus exister quand la pièce revient dans la voiture
                var go = part.transform.gameObject;
                bodies.Remove(part.body);
                if (go.TryGetComponent<HingeJoint>(out var joint)) DestroyImmediate(joint);
                DestroyImmediate(part.body); // rend aussi les meshes d'origine
                if (go.TryGetComponent<LODGroup>(out var lods)) DestroyImmediate(lods);
                DestroyImmediate(go.GetComponent<Rigidbody>());
                go.SetActive(true);
            }
            part.body = null;
            part.joint = null;
        }
        // Quand toutes sont libres : un rétroviseur retrouve sa portière, puis la portière sa voiture
        foreach (var part in parts)
        {
            if (part.transform == null || part.parent == null) continue;
            part.transform.SetParent(part.parent, true);
            part.transform.SetLocalPositionAndRotation(part.localPosition, part.localRotation);
            bool changed = part.state != VehiclePartState.Attached;
            part.state = part.planned = VehiclePartState.Attached;
            part.wear = default;
            if (part.settings.fragile && part.trigger == null) MakeFragile(part);
            if (changed) PartChanged?.Invoke(part.settings.partName, part.state);
        }
        if (lodGroup != null && originalLods != null) lodGroup.SetLODs(originalLods);
    }

    public VehiclePartState GetState(string partName)
    {
        var part = parts.Find(p => p.settings.partName == partName);
        return part != null ? part.state : VehiclePartState.Attached;
    }

    // ------------------------------------------------------------------
    // Chocs
    // ------------------------------------------------------------------

    /// <summary>Répartit un choc entre les pièces, selon leur distance aux contacts.</summary>
    public void ApplyImpacts(CrushImpact[] impacts, int count)
    {
        foreach (var part in parts)
        {
            if (part.planned == VehiclePartState.Detached) continue;
            float load = 0f, side = 0f;
            for (int i = 0; i < count; i++)
            {
                if (impacts[i].depth <= 0f) continue;
                float share = impacts[i].PushAt(part.bounds.ClosestPoint(impacts[i].point)) / impacts[i].depth;
                if (share * impacts[i].speed <= load) continue;
                load = share * impacts[i].speed;
                side = impacts[i].point.x - part.bounds.center.x;
            }
            if (load <= 0f) continue;

            load = part.wear.Add(load);
            if (load >= part.settings.detachSpeed)
            {
                part.planned = VehiclePartState.Detached;
                work.Enqueue(() => Detach(part));
            }
            else if (part.settings.CanHang && load >= part.settings.loosenSpeed && part.planned == VehiclePartState.Attached)
            {
                part.planned = VehiclePartState.Hanging;
                work.Enqueue(() => Loosen(part, side));
            }
        }
    }

    /// <summary>Arrache une pièce tout de suite, quel que soit son état.</summary>
    public void Detach(string partName)
    {
        var part = parts.Find(p => p.settings.partName == partName);
        if (part != null) Detach(part);
    }

    // ------------------------------------------------------------------
    // Pièce fragile encore accrochée (rétroviseur) : détecte l'obstacle sans arrêter la voiture
    // ------------------------------------------------------------------

    private void MakeFragile(Part part)
    {
        foreach (var c in part.colliders) c.isTrigger = true;
        if (part.colliders.Length == 0) return;
        part.trigger = part.colliders[0].gameObject.AddComponent<FragilePartTrigger>();
        part.trigger.Touched += other => OnFragileTouched(part, other);
    }

    private void OnFragileTouched(Part part, Collider other)
    {
        if (part.state == VehiclePartState.Detached || other.isTrigger || other.transform.IsChildOf(transform)) return;
        if (other.GetComponentInParent<DetachedPart>() != null) return;
        if (other.GetComponentInParent<PedestrianAI>() != null) return;
        if (other.GetComponentInParent<ThirdPersonController>() != null) return;

        Vector3 position = part.transform.position;
        Vector3 speed = rb.GetPointVelocity(position);
        if (other.attachedRigidbody != null) speed -= other.attachedRigidbody.GetPointVelocity(position);
        if (speed.magnitude >= part.settings.detachSpeed) Detach(part);
    }

    private static void MakeSolid(Part part)
    {
        if (part.trigger == null) return;
        foreach (var c in part.colliders) if (c != null) c.isTrigger = false;
        Destroy(part.trigger);
        part.trigger = null;
    }

    // ------------------------------------------------------------------
    // Décrochage
    // ------------------------------------------------------------------

    private void Loosen(Part part, float impactSide)
    {
        if (part.state != VehiclePartState.Attached || part.transform == null) return;
        deformation.FinishCrush(part.transform);
        foreach (var child in parts)
            if (child != part && child.state == VehiclePartState.Attached && child.transform.IsChildOf(part.transform)) MakeSolid(child);
        CreateBody(part);
        part.state = VehiclePartState.Hanging;

        var s = part.settings;
        Vector3 anchor = part.transform.position; // les pivots du modèle sont sur les charnières
        float min = s.minAngle, max = s.maxAngle;
        if (s.hangFromFarEnd)
        {
            // Le côté touché lâche ; la pièce pend par l'autre. Angles donnés pour une fixation à droite.
            float far = impactSide > 0f ? -1f : 1f;
            Vector3 local = part.bounds.center + new Vector3(far * part.bounds.extents.x * 0.85f, 0f, 0f);
            anchor = transform.TransformPoint(local);
            if (far < 0f) (min, max) = (-max, -min);
        }

        var joint = part.body.gameObject.AddComponent<HingeJoint>();
        joint.connectedBody = rb;
        joint.anchor = part.transform.InverseTransformPoint(anchor);
        joint.axis = part.transform.InverseTransformDirection(transform.TransformDirection(s.hingeAxis)).normalized;
        joint.limits = new JointLimits { min = min, max = max };
        joint.useLimits = true;
        joint.useSpring = true;
        joint.spring = new JointSpring { spring = 0f, damper = s.mass * 0.15f }; // charnière tordue : elle freine un peu
        joint.breakForce = s.mass * HingeStrengthPerKg;
        joint.enablePreprocessing = false; // plus stable entre deux masses très différentes
        part.joint = joint;
        PartChanged?.Invoke(s.partName, part.state);
    }

    private static readonly List<IDisposable> released = new List<IDisposable>();

    private void Detach(Part part)
    {
        if (part.state == VehiclePartState.Detached || part.transform == null) return;
        part.planned = VehiclePartState.Detached;
        deformation.FinishCrush(part.transform);
        MakeSolid(part);
        foreach (var child in parts)
            if (child != part && child.state != VehiclePartState.Detached && !child.HasOwnBody && child.transform.IsChildOf(part.transform))
            {
                MakeSolid(child); // un rétroviseur part avec sa portière
                child.state = child.planned = VehiclePartState.Detached;
            }

        bool wasHanging = part.HasOwnBody;
        if (!wasHanging) CreateBody(part);
        if (part.joint != null) Destroy(part.joint);
        part.joint = null;
        part.state = VehiclePartState.Detached;

        if (!wasHanging)
        {
            Vector3 center = part.body.Body.worldCenterOfMass;
            Vector3 now = rb.GetPointVelocity(center);
            Vector3 away = center - rb.worldCenterOfMass;
            part.body.Body.linearVelocity = Vector3.Lerp(now, deformation.VelocityBeforeImpact, keptSpeed)
                                          + away.normalized * 0.8f + transform.up * 0.5f;
        }

        SplitLods(part.transform);
        released.Clear();
        deformation.ReleasePart(part.transform, released);
        part.body.SetFree(released);
        PartChanged?.Invoke(part.settings.partName, part.state);
    }

    // Donne à la pièce son propre Rigidbody, sans changer sa place
    private void CreateBody(Part part)
    {
        MakeSolid(part);
        part.transform.SetParent(null, true);
        var go = part.transform.gameObject;
        var body = go.AddComponent<Rigidbody>();
        body.mass = part.settings.mass;
        body.interpolation = rb.interpolation;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        body.maxDepenetrationVelocity = 2f;
        body.solverIterations = 12;
        body.angularDamping = 0.3f;
        body.linearVelocity = rb.GetPointVelocity(body.worldCenterOfMass);
        body.angularVelocity = rb.angularVelocity;

        part.body = go.AddComponent<DetachedPart>();
        part.body.Init(body, go.GetComponentsInChildren<Collider>(true));
        part.body.Owner = this;
        part.body.Sparks = !part.settings.plastic;
        // Elle ne doit pas être éjectée par ce qu'elle touchait : la voiture et ses autres pièces décrochées
        part.body.IgnoreUntilSeparated(GetComponentsInChildren<Collider>(true));
        foreach (var other in bodies) if (other != null) part.body.IgnoreUntilSeparated(other.Colliders);
        part.body.Hit += (_, speed) => OnPartHit(part, speed);
        part.body.JointBroken += _ => { part.joint = null; if (part.state == VehiclePartState.Hanging) Detach(part); };
        bodies.Add(part.body);
    }

    // La pièce heurte le sol ou un obstacle
    private void OnPartHit(Part part, float speed)
    {
        if (this == null) return; // la voiture n'existe plus
        if (glass != null) glass.ApplyHit(part.transform, speed);
        if (part.state == VehiclePartState.Hanging && speed >= part.settings.detachSpeed) Detach(part);
    }

    // La pièce ne doit plus disparaître ou se simplifier selon la distance de la voiture, mais selon la sienne
    private void SplitLods(Transform part)
    {
        if (lodGroup == null) return;
        LOD[] carLods = lodGroup.GetLODs();
        var partLods = new List<LOD>();
        var keep = new List<Renderer>();
        var move = new List<Renderer>();
        for (int i = 0; i < carLods.Length; i++)
        {
            keep.Clear();
            move.Clear();
            foreach (var r in carLods[i].renderers)
            {
                if (r == null) continue;
                (r.transform.IsChildOf(part) ? move : keep).Add(r);
            }
            carLods[i].renderers = keep.ToArray();
            partLods.Add(new LOD(carLods[i].screenRelativeTransitionHeight, move.ToArray()));
        }
        // Une pièce sans version lointaine garde la dernière qu'elle a
        while (partLods.Count > 1 && partLods[partLods.Count - 1].renderers.Length == 0) partLods.RemoveAt(partLods.Count - 1);
        lodGroup.SetLODs(carLods);
        if (partLods[0].renderers.Length == 0) return;

        var group = part.gameObject.AddComponent<LODGroup>();
        group.SetLODs(partLods.ToArray());
        group.RecalculateBounds();
        // Mêmes distances que sur la voiture : les seuils sont proportionnels à la taille
        float ratio = Mathf.Clamp(group.size / Mathf.Max(lodGroup.size, 0.01f), 0.001f, 1f);
        for (int i = 0; i < partLods.Count; i++)
        {
            var lod = partLods[i];
            lod.screenRelativeTransitionHeight *= ratio;
            partLods[i] = lod;
        }
        group.SetLODs(partLods.ToArray());
    }

    // ------------------------------------------------------------------
    // Vent sur les pièces ouvertes
    // ------------------------------------------------------------------

    private void FixedUpdate()
    {
        foreach (var part in parts)
        {
            if (part.state != VehiclePartState.Hanging || part.settings.windArea <= 0f || part.joint == null) continue;
            float speed = Vector3.Dot(rb.linearVelocity, transform.forward);
            if (speed < 3f) continue;
            float angle = Quaternion.Angle(part.transform.rotation, transform.rotation);
            if (angle > WindTearAngle && speed * 3.6f > windTearSpeedKmh) { Detach(part); continue; }
            // Pression de l'air (½ ρ v²) sur la surface exposée
            float force = 0.6f * speed * speed * part.settings.windArea * Mathf.Sin(angle * Mathf.Deg2Rad);
            part.body.Body.AddForce(transform.up * force);
        }
    }

    // Une voiture retirée du jeu emporte ce qui pend encore ; les pièces tombées restent (leur nombre est limité)
    private void OnDestroy()
    {
        foreach (var part in parts)
            if (part.body != null && (part.state == VehiclePartState.Hanging || !part.body.gameObject.activeSelf)) Destroy(part.body.gameObject);
    }
}
