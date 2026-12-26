using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Vitre cassable du décor : fenêtre, vitrine, abribus, cabine... À poser sur l'objet de la vitre, avec un collider.
/// Casse sous les balles, les voitures et les objets lancés, avec le même verre que les voitures.
///  - Force du choc : rien, fissures, ou casse.
///  - Angle : un coup de biais compte moins, et les morceaux partent dans le sens du coup.
///  - Point touché : plus fragile près du bord ; les fentes partent de ce point.
/// Le modèle doit avoir Read/Write coché à l'import.
/// </summary>
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer), typeof(Collider))]
public class BreakableGlass : MonoBehaviour, IShotReceiver
{
    [Tooltip("Window : fenêtre ordinaire, grands morceaux. Tempered : abribus, porte vitrée, petits grains. Laminated : vitrine blindée, se fissure sans tomber.")]
    [SerializeField] private GlassKind kind = GlassKind.Window;
    [Tooltip("Choc (m/s) à partir duquel la vitre se fissure, pour un objet lourd.")]
    [SerializeField] private float crackSpeed = 1.5f;
    [Tooltip("Choc (m/s) à partir duquel elle casse.")]
    [SerializeField] private float breakSpeed = 3.5f;
    [Tooltip("Masse (kg) à partir de laquelle un objet compte à pleine force. Plus léger, il doit aller plus vite.")]
    [SerializeField] private float heavyMass = 20f;

    // Choc équivalent d'une balle (m/s) : fend la vitre au milieu, la casse près du bord ou si elle est déjà fendue
    private const float BulletForce = 3f;

    private GlassPane pane;
    private MeshFilter filter;
    private Mesh original;
    private Collider[] colliders;
    private ImpactWear wear;
    private int seed;
    private readonly List<Mesh> owned = new List<Mesh>();

    public VehicleGlassState State => pane != null ? pane.State : VehicleGlassState.Intact;

    private void Awake()
    {
        filter = GetComponent<MeshFilter>();
        original = filter.sharedMesh;
        colliders = GetComponents<Collider>();
        if (original == null || !original.isReadable)
        {
            Debug.LogWarning($"{name} : BreakableGlass a besoin d'un mesh lisible (Read/Write dans l'import du modèle).", this);
            enabled = false;
            return;
        }
        // La graine dépend de la place de la vitre : deux vitres voisines ne cassent pas pareil
        Vector3 p = transform.position;
        seed = Mathf.Abs(Mathf.RoundToInt(p.x * 73f) ^ Mathf.RoundToInt(p.y * 151f) ^ Mathf.RoundToInt(p.z * 283f)) % 10000 + 1;
        pane = new GlassPane(transform, new Renderer[] { GetComponent<MeshRenderer>() }, kind, seed);
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (pane == null || collision.contactCount == 0) return;
        var contact = collision.GetContact(0);
        Vector3 relative = collision.relativeVelocity;
        float mass = collision.rigidbody != null ? collision.rigidbody.mass : heavyMass;
        // Seule la vitesse perpendiculaire à la vitre compte ; un objet léger a moins d'énergie
        float force = Mathf.Abs(Vector3.Dot(relative, contact.normal)) * Mathf.Min(1f, Mathf.Sqrt(mass / heavyMass));
        Vector3 toward = relative.sqrMagnitude > 0.01f ? relative.normalized : contact.normal;
        if (!Hit(contact.point, toward, force) || collision.rigidbody == null) return;
        // Une vitre qui casse n'arrête pas une voiture : on lui rend presque toute sa vitesse
        if (!collision.rigidbody.isKinematic)
            collision.rigidbody.linearVelocity = relative * Mathf.Clamp(1f - 3f / Mathf.Max(collision.rigidbody.mass, 1f), 0.3f, 0.99f);
    }

    public bool OnShot(Vector3 point, Vector3 direction)
    {
        // Verre feuilleté : la balle laisse une étoile, le film retient tout
        if (kind == GlassKind.Laminated) pane?.Crack(point, direction, 0.3f);
        // Verre trempé : une seule balle le fait éclater en entier
        else Hit(point, direction, kind == GlassKind.Tempered ? Mathf.Max(breakSpeed, BulletForce) : BulletForce);
        return true;
    }

    /// <summary>Choc sur la vitre. direction : sens du coup ; force en m/s. Renvoie vrai si elle a cassé.</summary>
    public bool Hit(Vector3 point, Vector3 direction, float force)
    {
        if (pane == null || State == VehicleGlassState.Broken) return false;
        float load = wear.Add(force * pane.EdgeWeakness(point));
        if (load >= breakSpeed) { Break(point, direction, load); return true; }
        if (load >= crackSpeed) pane.Crack(point, direction, Mathf.Clamp(load * 0.2f, 0.25f, 1.5f));
        return false;
    }

    private void Break(Vector3 point, Vector3 direction, float force)
    {
        Vector3 push = direction * Mathf.Clamp(force * 0.3f, 0.5f, 6f);
        pane.Break(point, Vector3.zero, push, force);
        foreach (var c in colliders) c.enabled = false;
        if (kind != GlassKind.Window) return;

        // Trou autour du choc, d'autant plus grand que le coup est fort ; au-delà, les morceaux tiennent dans le cadre
        float hole = 0.12f * force;
        var stay = new List<CombineInstance>();
        var shards = GlassShards.Create(gameObject.scene, seed);
        var material = pane.main.sharedMaterials[0];
        foreach (var piece in WindowFracture.Build(original.bounds, transform.lossyScale, transform.InverseTransformPoint(point), seed))
        {
            if (piece.touchesFrame && piece.distance > hole)
            {
                stay.Add(new CombineInstance { mesh = piece.mesh, transform = Matrix4x4.Translate(piece.center) });
                continue;
            }
            shards.Own(piece.mesh);
            float near = 1f / (1f + piece.distance * piece.distance * 4f);
            shards.Add(piece.mesh, material, transform.localToWorldMatrix * Matrix4x4.Translate(piece.center), Vector3.zero, Vector3.zero, push * near);
        }
        shards.Launch();
        if (stay.Count == 0) return;
        var remaining = new Mesh { name = "Vitre cassée" };
        remaining.CombineMeshes(stay.ToArray());
        foreach (var c in stay) Destroy(c.mesh);
        owned.Add(remaining);
        filter.sharedMesh = remaining;
        pane.main.sharedMaterials = new[] { material };
        pane.main.enabled = true;
    }

    /// <summary>Remet une vitre neuve.</summary>
    [ContextMenu("Réparer la vitre")]
    public void Repair()
    {
        if (pane == null) return;
        filter.sharedMesh = original;
        pane.Restore();
        wear = default;
        foreach (var c in colliders) c.enabled = true;
        FreeMeshes();
    }

    private void OnDestroy() => FreeMeshes();

    private void FreeMeshes()
    {
        foreach (var m in owned) if (m != null) Destroy(m);
        owned.Clear();
    }
}
