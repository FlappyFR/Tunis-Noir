using UnityEngine;

/// <summary>
/// Étincelles, poussière et rayures quand la carrosserie heurte ou frotte quelque chose.
///  - Choc : nuage de poussière et de débris fins, d'autant plus gros que le choc est violent.
///  - Frottement (mur, glissière, voiture, route) : étincelles qui suivent la vitesse, et peinture rayée à l'endroit du contact.
/// Ajouté automatiquement à toutes les voitures par VehicleDamage.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class VehicleContactFx : MonoBehaviour
{
    [Tooltip("Vitesse de frottement (m/s) à partir de laquelle le métal fait des étincelles.")]
    [SerializeField] private float sparkSpeed = 4f;
    [Tooltip("Violence du choc (m/s) à partir de laquelle il soulève de la poussière.")]
    [SerializeField] private float dustSpeed = 2.5f;

    private const float ScrapeInterval = 0.1f; // les rayures n'ont pas besoin d'être dessinées 50 fois par seconde
    private static readonly ContactPoint[] contacts = new ContactPoint[8];

    private Rigidbody rb;
    private VehicleDeformation deformation;
    private float sparkDebt, dustDebt, nextScrape, nextBurst;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        deformation = GetComponent<VehicleDeformation>();
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (!IsHard(collision, out ContactPoint contact)) return;
        Vector3 relative = collision.relativeVelocity;
        float hit = Mathf.Abs(Vector3.Dot(relative, contact.normal)), slide = Vector3.ProjectOnPlane(relative, contact.normal).magnitude;
        // Un message par forme de collision : un même choc ne donne qu'un nuage
        if (hit < dustSpeed || Time.time < nextBurst) return;
        nextBurst = Time.time + 0.12f;
        float amount = Mathf.Clamp01((hit - dustSpeed) / 20f);
        VehicleFx.Dust(contact.point, contact.normal, rb.linearVelocity, amount, Mathf.RoundToInt(Mathf.Lerp(3f, 26f, amount)));
        // Choc de face : peu d'étincelles, le métal s'écrase. De biais : beaucoup.
        if (!(collision.collider is TerrainCollider) && hit + slide > sparkSpeed * 1.5f)
            VehicleFx.Sparks(contact.point, contact.normal, -relative * 0.3f, hit + slide, Mathf.RoundToInt(Mathf.Min(hit * 1.2f + slide * 3f, 70f)));
    }

    private void OnCollisionStay(Collision collision)
    {
        if (rb.linearVelocity.sqrMagnitude < 1f || !IsHard(collision, out ContactPoint contact)) return;
        // Vitesse réelle au point de contact : une voiture qui pivote frotte aussi
        Vector3 velocity = rb.GetPointVelocity(contact.point);
        if (collision.rigidbody != null) velocity -= collision.rigidbody.GetPointVelocity(contact.point);
        Vector3 along = Vector3.ProjectOnPlane(velocity, contact.normal);
        float slide = along.magnitude;
        if (slide < 1.5f) return;

        if (deformation != null && Time.time >= nextScrape)
        {
            nextScrape = Time.time + ScrapeInterval;
            int count = collision.GetContacts(contacts);
            for (int i = 0; i < Mathf.Min(count, 2); i++)
                deformation.Scrape(contacts[i].point, contacts[i].normal, along / slide, Mathf.Clamp01(slide / 12f) * 0.3f);
        }

        float dt = Time.fixedDeltaTime;
        if (slide > sparkSpeed && !(collision.collider is TerrainCollider))
            VehicleFx.Sparks(contact.point, contact.normal * 0.5f + along / slide * 0.4f, velocity, slide, Take(ref sparkDebt, Mathf.Min((slide - sparkSpeed) * 14f, 220f) * dt));
        VehicleFx.Dust(contact.point, contact.normal, velocity, 0.05f, Take(ref dustDebt, Mathf.Min(slide * 0.8f, 14f) * dt));
    }

    // Le débit est donné par seconde : on garde le reste d'un pas à l'autre
    private static int Take(ref float debt, float amount)
    {
        debt += amount;
        int count = (int)debt;
        debt -= count;
        return count;
    }

    // Pas d'étincelles contre un passant, le joueur ou une pièce de la voiture
    private bool IsHard(Collision collision, out ContactPoint contact)
    {
        contact = default;
        var other = collision.collider;
        if (collision.contactCount == 0 || other.transform.IsChildOf(transform)) return false;
        if (collision.rigidbody != null || other is CharacterController || other is CapsuleCollider)
        {
            if (other.GetComponentInParent<PedestrianAI>() != null || other.GetComponentInParent<ThirdPersonController>() != null) return false;
        }
        contact = collision.GetContact(0);
        return true;
    }
}
