using System;
using UnityEngine;

public enum TyreState { Inflated, Flat, Rim }

/// <summary>
/// Dégâts des roues et de la direction.
///  - Au-delà d'un seuil, la roue la plus proche du choc reste tordue : elle tire d'un côté (12° au plus), accroche moins,
///    penche un peu (seulement à l'image) et le volant braque moins.
///  - Un choc violent crève le pneu : la voiture s'affaisse sur cette roue et glisse. En roulant longtemps dessus,
///    le pneu se déchire et la jante frotte par terre en faisant des étincelles.
/// La voiture reste toujours conduisible. Ajouté automatiquement à toutes les voitures par VehicleDamage.
/// </summary>
[RequireComponent(typeof(CarController))]
public class VehicleWheelDamage : MonoBehaviour
{
    [Header("Direction")]
    [Tooltip("Choc reçu par la roue (m/s) à partir duquel elle se tord. 6 m/s ≈ 22 km/h, en plein dessus.")]
    [SerializeField] private float impactThreshold = 6f;
    [Tooltip("Choc reçu (m/s) qui tord la roue au maximum en une fois.")]
    [SerializeField] private float maxDamageSpeed = 16f;
    [Tooltip("Décalage de braquage maximal d'une roue avant, en degrés. Biellette de direction pliée : 10 à 15° en vrai ; à 12°, on peut encore contre-braquer.")]
    [Range(0f, 15f)] [SerializeField] private float maxSteerOffset = 12f;
    [Tooltip("Pareil pour une roue arrière. Plus faible : elle ne se dirige pas, et trop de travers elle ferait partir la voiture en tête-à-queue.")]
    [Range(0f, 8f)] [SerializeField] private float maxRearOffset = 5f;
    [Tooltip("Adhérence perdue par une roue tordue au maximum (0,2 = 20 %).")]
    [Range(0f, 0.5f)] [SerializeField] private float gripLoss = 0.2f;
    [Tooltip("Braquage perdu quand une roue avant est tordue au maximum.")]
    [Range(0f, 0.6f)] [SerializeField] private float steeringLoss = 0.3f;
    [Tooltip("Inclinaison visible maximale de la roue, en degrés. Sans effet sur la physique.")]
    [SerializeField] private float maxVisualTilt = 7f;

    [Header("Pneus")]
    [Tooltip("Choc reçu par la roue (m/s) à partir duquel le pneu crève.")]
    [SerializeField] private float punctureSpeed = 11f;
    [Tooltip("Adhérence d'un pneu crevé, puis de la jante nue (1 = normale).")]
    [Range(0.2f, 1f)] [SerializeField] private float flatGrip = 0.65f, rimGrip = 0.45f;
    [Tooltip("Distance (m) à parcourir sur un pneu crevé avant qu'il se déchire, à 50 km/h. Plus vite, il tient moins longtemps.")]
    [SerializeField] private float flatDistance = 500f;

    // Distance (m) entre le choc et le pneu à laquelle la roue ne reçoit plus que la moitié du choc
    private const float HalfShareDistance = 0.75f;
    private const float FlatDrag = 110f, RimDrag = 170f;    // résistance en roulant (N·m)
    private const float FlatRadius = 0.86f, RimRadius = 0.71f; // part du rayon gonflé
    private const float DeflateTime = 1.2f;                 // secondes : la voiture s'affaisse, elle ne tombe pas

    private sealed class WheelState
    {
        public float damage, offset, tiltSign, radius, targetRadius, distance;
        public TyreState tyre;
        public MeshFilter[] tyreFilters;    // les versions du pneu selon la distance
        public Mesh[] tyreMeshes;
        public Material[][] tyreMaterials;
        public Transform flat, shreds;      // dans le modèle de débris, null si la voiture n'en a pas
    }

    private CarController car;
    private Rigidbody rb;
    private WheelState[] wheels;
    private VehicleDeformation deformation;

    /// <summary>Appelé quand un pneu change d'état (numéro de la roue, nouvel état).</summary>
    public event Action<int, TyreState> TyreChanged;

    /// <summary>Décalage de braquage permanent de cette roue, en degrés.</summary>
    public float SteerOffset(int wheel) => wheels[wheel].offset;
    public TyreState Tyre(int wheel) => wheels[wheel].tyre;
    public float Damage(int wheel) => wheels[wheel].damage;

    private void Awake()
    {
        car = GetComponent<CarController>();
        rb = GetComponent<Rigidbody>();
        deformation = GetComponent<VehicleDeformation>();
        wheels = new WheelState[car.WheelCount];
        for (int i = 0; i < wheels.Length; i++)
        {
            var c = car.GetWheelCollider(i);
            float radius = c != null ? c.radius : 0.3f;
            wheels[i] = new WheelState { radius = radius, targetRadius = radius };
        }
    }

    /// <summary>Modèle qui contient « XX_TyreFlat » et « XX_TyreShreds » pour chaque « XX_Tyre » de la voiture. Facultatif.</summary>
    public void UseDebris(GameObject debris)
    {
        if (debris == null) return;
        for (int i = 0; i < wheels.Length; i++)
        {
            Transform hub = car.GetWheelMesh(i);
            if (hub == null) continue;
            foreach (Transform t in hub.GetComponentsInChildren<Transform>(true))
            {
                if (!t.name.EndsWith("_Tyre", StringComparison.Ordinal)) continue;
                var w = wheels[i];
                w.tyreFilters = t.GetComponentsInChildren<MeshFilter>(true);
                w.tyreMeshes = Array.ConvertAll(w.tyreFilters, f => f.sharedMesh);
                w.tyreMaterials = Array.ConvertAll(w.tyreFilters, f => f.GetComponent<Renderer>().sharedMaterials);
                w.flat = VehicleDamageManager.FindDeep(debris.transform, t.name + "Flat");
                w.shreds = VehicleDamageManager.FindDeep(debris.transform, t.name + "Shreds");
                break;
            }
        }
    }

    // ------------------------------------------------------------------
    // Chocs
    // ------------------------------------------------------------------

    /// <summary>Force du choc reçue par la roue la plus proche, pour un contact de cette vitesse (m/s) à cet endroit (repère de la voiture).</summary>
    public float LoadAt(Vector3 localPoint, float speed, out int wheel)
    {
        wheel = -1;
        float nearest = float.PositiveInfinity;
        for (int i = 0; i < wheels.Length; i++)
        {
            var c = car.GetWheelCollider(i);
            if (c == null) continue;
            float gap = Mathf.Max(0f, Vector3.Distance(localPoint, transform.InverseTransformPoint(c.transform.position)) - c.radius);
            if (gap < nearest) { nearest = gap; wheel = i; }
        }
        float d = nearest / HalfShareDistance;
        return speed / (1f + d * d);
    }

    /// <summary>La roue reçoit ce choc. localDirection : sens dans lequel elle est poussée.</summary>
    public void AddImpact(int wheel, Vector3 localPoint, Vector3 localDirection, float load)
    {
        if (wheel < 0 || load <= 0f) return;
        // Voiture déjà très abîmée : le train ne tient plus aussi bien
        if (deformation != null && deformation.Level == VehicleDamageLevel.Heavy) load *= 1.15f;
        if (load <= impactThreshold) return;

        var w = wheels[wheel];
        float added = Mathf.Clamp01((load - impactThreshold) / Mathf.Max(maxDamageSpeed - impactThreshold, 0.1f));
        w.damage = Mathf.Clamp01(w.damage + Mathf.Max(added, 0.1f));

        // Le choc fait tourner la roue autour de son pivot : c'est ce sens qui reste
        Vector3 center = transform.InverseTransformPoint(car.GetWheelCollider(wheel).transform.position);
        float side = Mathf.Sign(center.x);
        float turn = Vector3.Cross(localPoint - center, localDirection).y;
        float sign = Mathf.Abs(turn) > 0.05f ? Mathf.Sign(turn) : side;
        float limit = car.IsSteerWheel(wheel) ? maxSteerOffset : maxRearOffset;
        w.offset = Mathf.Clamp(w.offset + sign * Mathf.Max(added, 0.1f) * limit, -limit, limit);
        // Le haut de la roue rentre vers la voiture
        w.tiltSign = side;

        Apply(wheel);
        if (load >= punctureSpeed) Puncture(wheel);
    }

    /// <summary>Crève ce pneu.</summary>
    public void Puncture(int wheel)
    {
        var w = wheels[wheel];
        if (w.tyre != TyreState.Inflated) return;
        w.tyre = TyreState.Flat;
        w.targetRadius = w.radius * FlatRadius;
        w.distance = 0f;
        if (w.tyreFilters != null && w.flat != null && w.flat.TryGetComponent<MeshFilter>(out var flat))
            foreach (var f in w.tyreFilters)
            {
                f.sharedMesh = flat.sharedMesh;
                f.GetComponent<Renderer>().sharedMaterials = w.flat.GetComponent<Renderer>().sharedMaterials;
            }
        Apply(wheel);
        TyreChanged?.Invoke(wheel, w.tyre);
    }

    // Le pneu crevé, écrasé à chaque tour, finit par se déchirer : il ne reste que la jante
    private void Shred(int wheel)
    {
        var w = wheels[wheel];
        w.tyre = TyreState.Rim;
        w.targetRadius = w.radius * RimRadius;
        if (w.tyreFilters != null && w.tyreFilters.Length > 0)
        {
            if (w.shreds != null && w.flat != null)
            {
                Transform tyre = w.tyreFilters[0].transform;
                Matrix4x4 place = tyre.localToWorldMatrix * w.flat.worldToLocalMatrix;
                Vector3 velocity = rb.GetPointVelocity(tyre.position);
                var pieces = GlassShards.Create(gameObject.scene, wheel + 1, "Lambeaux de pneu");
                foreach (Transform piece in w.shreds)
                    pieces.Add(piece, place * piece.localToWorldMatrix, null, velocity * 0.5f, velocity, -transform.forward * 2f + Vector3.up * 1.5f);
                pieces.Launch();
            }
            foreach (var f in w.tyreFilters) f.GetComponent<Renderer>().enabled = false;
        }
        Apply(wheel);
        TyreChanged?.Invoke(wheel, w.tyre);
    }

    private void Apply(int wheel)
    {
        var w = wheels[wheel];
        float tyreGrip = w.tyre == TyreState.Inflated ? 1f : w.tyre == TyreState.Flat ? flatGrip : rimGrip;
        float drag = w.tyre == TyreState.Inflated ? 0f : w.tyre == TyreState.Flat ? FlatDrag : RimDrag;
        car.SetWheelDamage(wheel, w.offset, w.damage * maxVisualTilt * w.tiltSign, tyreGrip * (1f - gripLoss * w.damage), drag);

        float worst = 0f;
        for (int i = 0; i < wheels.Length; i++)
            if (car.IsSteerWheel(i)) worst = Mathf.Max(worst, wheels[i].damage);
        car.SteeringRange = 1f - steeringLoss * worst;
    }

    /// <summary>Quatre roues neuves, bien droites.</summary>
    public void Repair()
    {
        for (int i = 0; i < wheels.Length; i++)
        {
            var w = wheels[i];
            bool changed = w.tyre != TyreState.Inflated;
            w.damage = w.offset = w.distance = 0f;
            w.tyre = TyreState.Inflated;
            w.targetRadius = w.radius;
            var c = car.GetWheelCollider(i);
            if (c != null) c.radius = w.radius;
            for (int k = 0; w.tyreFilters != null && k < w.tyreFilters.Length; k++)
            {
                var r = w.tyreFilters[k].GetComponent<Renderer>();
                w.tyreFilters[k].sharedMesh = w.tyreMeshes[k];
                r.sharedMaterials = w.tyreMaterials[k];
                r.enabled = true;
            }
            Apply(i);
            if (changed) TyreChanged?.Invoke(i, w.tyre);
        }
    }

    // ------------------------------------------------------------------
    // En roulant
    // ------------------------------------------------------------------

    private float sparkDebt;

    private void FixedUpdate()
    {
        for (int i = 0; i < wheels.Length; i++)
        {
            var w = wheels[i];
            if (w.tyre == TyreState.Inflated) continue;
            var c = car.GetWheelCollider(i);
            if (c == null) continue;
            // Le pneu se dégonfle peu à peu : la voiture s'affaisse sans à-coup
            if (c.radius > w.targetRadius)
                c.radius = Mathf.MoveTowards(c.radius, w.targetRadius, w.radius * (1f - RimRadius) / DeflateTime * Time.fixedDeltaTime);

            float speed = Mathf.Abs(car.ForwardSpeed);
            if (speed < 1f || !c.GetGroundHit(out WheelHit hit)) continue;
            if (w.tyre == TyreState.Flat)
            {
                w.distance += speed * Time.fixedDeltaTime * Mathf.Max(0.3f, speed / 13.9f);
                if (w.distance > flatDistance) Shred(i);
            }
            else if (speed > 3f && !(hit.collider is TerrainCollider))
            {
                sparkDebt += Mathf.Min(speed * 6f, 150f) * Time.fixedDeltaTime;
                int count = (int)sparkDebt;
                sparkDebt -= count;
                VehicleFx.Sparks(hit.point, Vector3.up * 0.7f - rb.linearVelocity.normalized, rb.linearVelocity, speed, count);
            }
        }
    }

    [ContextMenu("Crever le pneu avant gauche (Play)")] private void TestPuncture() { if (Application.isPlaying) Puncture(0); }
}
