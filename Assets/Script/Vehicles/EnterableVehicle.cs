using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Portière conducteur d'une voiture : là où le joueur doit se tenir pour monter (touche E),
/// et là où il ressort.
///
/// Ajoutée automatiquement à toute voiture qui a un CarController : rien à faire pour une nouvelle voiture.
/// L'ajouter soi-même sert seulement à régler la portière (côté, position, distance).
/// Dans la vue Scene, la portière est dessinée en vert quand la voiture est sélectionnée.
/// </summary>
[RequireComponent(typeof(CarController))]
public class EnterableVehicle : MonoBehaviour
{
    public enum Side { Left, Right }

    [Tooltip("Côté du volant. Gauche pour une voiture européenne.")]
    [SerializeField] private Side driverSide = Side.Left;
    [Tooltip("Position de la portière d'avant en arrière, en proportion de la longueur de la voiture " +
             "(0 = milieu, 0.5 = tout à l'avant, négatif = vers l'arrière).")]
    [Range(-0.5f, 0.5f)]
    [SerializeField] private float doorForwardPosition = 0.1f;
    [Tooltip("Optionnel : un objet vide placé sur la portière. Remplace le calcul automatique ci-dessus.")]
    [SerializeField] private Transform doorOverride = null;
    [Tooltip("Distance à la portière à partir de laquelle on peut monter, en mètres.")]
    [SerializeField] private float interactionRadius = 1.2f;
    [Tooltip("Vitesse au-delà de laquelle on ne peut pas monter, en km/h.")]
    [SerializeField] private float maxEnterSpeedKmh = 8f;

    private static readonly List<EnterableVehicle> all = new List<EnterableVehicle>();
    /// <summary>Toutes les voitures actives dans la scène.</summary>
    public static IReadOnlyList<EnterableVehicle> All => all;

    public CarController Car { get; private set; }
    public float InteractionRadius => interactionRadius;
    /// <summary>Collider de la carrosserie (pour savoir si la voiture percute quelqu'un).</summary>
    public Collider BodyCollider => box;
    public bool CanBeEntered => Car != null && Car.enabled && !Car.HasDriver && !Car.EngineBroken && Car.SpeedKmh <= maxEnterSpeedKmh;

    private BoxCollider box;

    /// <summary>
    /// Point de la carrosserie le plus proche de "point" (dans la boîte : le point lui-même).
    /// Marche aussi quand la boîte est désactivée (voiture avec une forme de collision par pièce),
    /// alors que Collider.ClosestPoint rendrait toujours "point".
    /// </summary>
    public Vector3 ClosestBodyPoint(Vector3 point)
    {
        if (box == null) return transform.position;
        Vector3 local = transform.InverseTransformPoint(point) - box.center, half = box.size * 0.5f;
        local.x = Mathf.Clamp(local.x, -half.x, half.x);
        local.y = Mathf.Clamp(local.y, -half.y, half.y);
        local.z = Mathf.Clamp(local.z, -half.z, half.z);
        return transform.TransformPoint(local + box.center);
    }

    private void Awake()
    {
        Car = GetComponent<CarController>();
        box = GetComponent<BoxCollider>();
        // Ce qui fait vivre n'importe quel véhicule sans toucher à sa conduite
        if (!TryGetComponent<EffetsMeteoConduite>(out _) && TryGetComponent<CarController>(out _)) gameObject.AddComponent<EffetsMeteoConduite>();
        if (!TryGetComponent<LectureConduite>(out _)) gameObject.AddComponent<LectureConduite>();
        if (!TryGetComponent<VecteursVehicule>(out _)) gameObject.AddComponent<VecteursVehicule>();
        if (!TryGetComponent<AffichageFluide>(out _)) gameObject.AddComponent<AffichageFluide>();
        if (!TryGetComponent<RoueFloue>(out _) && TryGetComponent<CarController>(out _)) gameObject.AddComponent<RoueFloue>();
        if (!TryGetComponent<SonMoteur>(out _) && TryGetComponent<CarController>(out _)) gameObject.AddComponent<SonMoteur>();
        if (!TryGetComponent<SonPneus>(out _) && TryGetComponent<CarController>(out _)) gameObject.AddComponent<SonPneus>();
        if (!TryGetComponent<FeuxVehicule>(out _) && TryGetComponent<CarController>(out _)) gameObject.AddComponent<FeuxVehicule>();
        if (!TryGetComponent<SonPassage>(out _) && TryGetComponent<CarController>(out _)) gameObject.AddComponent<SonPassage>();
        if (!TryGetComponent<SillageVehicule>(out _) && TryGetComponent<CarController>(out _)) gameObject.AddComponent<SillageVehicule>();
        if (!TryGetComponent<PareBriseSale>(out _) && TryGetComponent<CarController>(out _)) gameObject.AddComponent<PareBriseSale>();
        if (!TryGetComponent<PareBriseMouille>(out _) && TryGetComponent<PareBriseSale>(out _)) gameObject.AddComponent<PareBriseMouille>();
        if (!TryGetComponent<Buee>(out _) && TryGetComponent<PareBriseSale>(out _)) gameObject.AddComponent<Buee>();
        if (!TryGetComponent<EauDesRoues>(out _) && TryGetComponent<CarController>(out _)) gameObject.AddComponent<EauDesRoues>();
        if (!TryGetComponent<DefautVehicule>(out _) && TryGetComponent<CarController>(out _)) gameObject.AddComponent<DefautVehicule>();
    }

    private void OnEnable() => all.Add(this);
    private void OnDisable() => all.Remove(this);

    /// <summary>Position de la portière conducteur, au niveau du bas de la carrosserie.</summary>
    public Vector3 DoorPosition => GetSidePoint(driverSide, 0f);

    /// <summary>Point de sortie : à côté de la portière, à "clearance" mètres de la carrosserie.</summary>
    public Vector3 GetExitPoint(bool driverSideExit, float clearance)
    {
        Side side = driverSideExit ? driverSide : (driverSide == Side.Left ? Side.Right : Side.Left);
        return GetSidePoint(side, clearance);
    }

    private Vector3 GetSidePoint(Side side, float outward)
    {
        float sign = side == Side.Left ? -1f : 1f;

        if (doorOverride != null && side == driverSide)
            return doorOverride.position + transform.right * (sign * outward);

        if (box == null) box = GetComponent<BoxCollider>();
        if (box == null)
            return transform.position + transform.right * (sign * (1f + outward));

        Vector3 c = box.center, s = box.size;
        Vector3 local = new Vector3(c.x + sign * s.x * 0.5f, c.y - s.y * 0.5f, c.z + s.z * doorForwardPosition);
        return transform.TransformPoint(local) + transform.right * (sign * outward);
    }

    /// <summary>Distance horizontale entre un point et la portière conducteur.</summary>
    public float DistanceToDoor(Vector3 position)
    {
        Vector3 d = position - DoorPosition;
        if (Mathf.Abs(d.y) > 2f) return float.PositiveInfinity; // pas au même niveau
        d.y = 0f;
        return d.magnitude;
    }

    private void OnDrawGizmosSelected()
    {
        if (box == null) box = GetComponent<BoxCollider>();
        Gizmos.color = Color.green;
        Vector3 door = DoorPosition;
        Gizmos.DrawWireSphere(door, 0.15f);
        Gizmos.DrawLine(door, door + Vector3.up * 1.2f);
        Gizmos.color = new Color(0f, 1f, 0f, 0.35f);
        Gizmos.DrawWireSphere(door, interactionRadius);
    }
}
