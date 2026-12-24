using System;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Points de vie d'une voiture :
///  - les chocs (murs, arbres, autres voitures...) enlèvent de la vie selon la violence du choc ;
///  - les balles aussi (PlayerWeapons touche le composant Health) : le pistolet fait peu de dégâts, il faut beaucoup de balles ;
///  - en dessous de "Smoke Below", le moteur fume ;
///  - à 0, la voiture est cassée : moteur mort, carrosserie noircie, fumée noire et flammes. On ne peut plus la conduire.
///
/// Ajouté automatiquement à toute voiture qui a un CarController (comme EnterableVehicle) : rien à faire.
/// L'ajouter soi-même sert seulement à changer les réglages.
/// </summary>
[RequireComponent(typeof(CarController))]
public class VehicleDamage : MonoBehaviour
{
    [Tooltip("Points de vie de la voiture. Le pistolet fait 35 dégâts par balle : 1000 = environ 30 balles.")]
    [SerializeField] private float maxHealth = 1000f;
    [Tooltip("En dessous de cette vitesse de choc (m/s), aucun dégât. 3 m/s ≈ 11 km/h.")]
    [SerializeField] private float impactThreshold = 3f;
    [Tooltip("Dégâts par m/s de choc au-dessus du seuil. Arbre à 50 km/h ≈ 500 dégâts avec 45.")]
    [SerializeField] private float damagePerImpactSpeed = 45f;
    [Tooltip("Le moteur se met à fumer sous cette proportion de vie.")]
    [Range(0f, 1f)]
    [SerializeField] private float smokeBelow = 0.35f;
    [Tooltip("Affiche une barre de vie au-dessus de la voiture quand elle est abîmée.")]
    [SerializeField] private bool showHealthBar = true;

    public Health Health { get; private set; }
    public bool IsBroken => Health != null && Health.IsDead;
    /// <summary>Appelé une fois, quand la voiture est cassée.</summary>
    public event Action Broken;

    private CarController car;
    private Rigidbody rb;
    private ParticleSystem smoke, fire;
    private static Material particleMaterial;

    private void Awake()
    {
        car = GetComponent<CarController>();
        rb = GetComponent<Rigidbody>();
        if (!TryGetComponent(out Health health)) health = gameObject.AddComponent<Health>();
        Health = health;
        Health.SetMax(maxHealth);
        Health.Damaged += OnDamaged;
        Health.Died += OnBroken;

        if (showHealthBar)
        {
            if (!TryGetComponent(out HealthBar bar)) bar = gameObject.AddComponent<HealthBar>();
            bar.OnlyWhenDamaged = true;
            bar.HeightOverride = BodyTopHeight();
        }
    }

    private void OnDestroy()
    {
        if (Health == null) return;
        Health.Damaged -= OnDamaged;
        Health.Died -= OnBroken;
    }

    // Chocs : la variation de vitesse subie par la voiture donne la violence du choc
    private void OnCollisionEnter(Collision collision)
    {
        if (IsBroken || rb == null) return;
        var other = collision.collider;
        if (other.transform.IsChildOf(transform)) return;
        if (other.GetComponentInParent<PedestrianAI>() != null) return;          // écraser un passant n'abîme pas la voiture
        if (other.GetComponentInParent<ThirdPersonController>() != null) return;

        // Une voiture faite de plusieurs formes de collision reçoit un message par forme : on additionne
        // (le sens de "impulse" dépend de l'ordre des deux objets : on le remet du côté de la voiture)
        if (collision.contactCount == 0) return;
        Vector3 impulse = collision.impulse;
        pendingImpulse += Vector3.Dot(impulse, collision.GetContact(0).normal) < 0f ? -impulse : impulse;
    }

    private Vector3 pendingImpulse, lastVelocity;

    // Juste avant le pas de physique suivant : tous les messages du choc sont arrivés
    private void FixedUpdate()
    {
        // L'impulsion annoncée peut dépasser le vrai choc : jamais plus que la variation de vitesse de la voiture
        float speedChange = (rb.linearVelocity - lastVelocity).magnitude;
        lastVelocity = rb.linearVelocity;
        if (pendingImpulse == Vector3.zero) return;
        float impactSpeed = Mathf.Min(pendingImpulse.magnitude / rb.mass, speedChange);
        pendingImpulse = Vector3.zero;
        if (IsBroken || impactSpeed <= impactThreshold) return;
        Health.TakeDamage((impactSpeed - impactThreshold) * damagePerImpactSpeed);
    }

    private void OnDamaged(float amount)
    {
        if (!IsBroken && Health.Normalized < smokeBelow && smoke == null)
            smoke = CreateParticles("Fumée moteur", new Color(0.55f, 0.55f, 0.55f, 0.5f), 2.5f, 1.2f, new Vector2(0.4f, 0.9f), 10f, -0.05f);
    }

    private void OnBroken()
    {
        car.EngineBroken = true;

        // Fumée noire épaisse et flammes sur le moteur
        if (smoke != null) Destroy(smoke.gameObject);
        smoke = CreateParticles("Fumée noire", new Color(0.08f, 0.08f, 0.08f, 0.7f), 4f, 2f, new Vector2(0.8f, 1.6f), 18f, -0.08f);
        fire = CreateParticles("Flammes", new Color(1f, 0.45f, 0.05f, 0.9f), 0.6f, 1.5f, new Vector2(0.3f, 0.7f), 30f, -0.2f);

        Blacken();
        Broken?.Invoke();
    }

    // Carrosserie brûlée : toutes les couleurs assombries
    private void Blacken()
    {
        var block = new MaterialPropertyBlock();
        foreach (var r in GetComponentsInChildren<Renderer>())
        {
            if (r is ParticleSystemRenderer) continue;
            var materials = r.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                var m = materials[i];
                if (m == null) continue;
                r.GetPropertyBlock(block, i);
                if (m.HasProperty("_BaseColor")) block.SetColor("_BaseColor", Darken(m.GetColor("_BaseColor")));
                if (m.HasProperty("_Color")) block.SetColor("_Color", Darken(m.GetColor("_Color")));
                r.SetPropertyBlock(block, i);
            }
        }
    }

    private static Color Darken(Color c) => new Color(c.r * 0.18f, c.g * 0.17f, c.b * 0.16f, c.a);

    // ------------------------------------------------------------------
    // Effets
    // ------------------------------------------------------------------

    private ParticleSystem CreateParticles(string objectName, Color color, float lifetime, float speed, Vector2 size, float rate, float gravity)
    {
        var go = new GameObject(objectName);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = EngineLocalPosition();
        go.transform.rotation = Quaternion.LookRotation(Vector3.up);

        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.loop = true;
        main.startLifetime = lifetime;
        main.startSpeed = speed;
        main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
        main.startColor = color;
        main.gravityModifier = gravity;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 300;

        var emission = ps.emission;
        emission.rateOverTime = rate;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 12f;
        shape.radius = 0.25f;

        var colorOverLifetime = ps.colorOverLifetime;
        colorOverLifetime.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
        colorOverLifetime.color = gradient;

        var sizeOverLifetime = ps.sizeOverLifetime;
        sizeOverLifetime.enabled = true;
        sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2.2f));

        var renderer = go.GetComponent<ParticleSystemRenderer>();
        var material = GetParticleMaterial();
        if (material != null) renderer.sharedMaterial = material;

        ps.Play();
        return ps;
    }

    private static Material GetParticleMaterial()
    {
        if (particleMaterial != null) return particleMaterial;
        var pipeline = GraphicsSettings.currentRenderPipeline;
        if (pipeline != null && pipeline.defaultParticleMaterial != null)
            return particleMaterial = pipeline.defaultParticleMaterial;
        var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
        if (shader != null) particleMaterial = new Material(shader);
        return particleMaterial;
    }

    // Le moteur : à l'avant de la carrosserie, sous le capot
    private Vector3 EngineLocalPosition()
    {
        var box = GetComponent<BoxCollider>();
        if (box == null) return new Vector3(0f, 1f, 1.5f);
        return box.center + new Vector3(0f, box.size.y * 0.35f, box.size.z * 0.33f);
    }

    private float BodyTopHeight()
    {
        var box = GetComponent<BoxCollider>();
        if (box == null) return 1.6f;
        return (box.center.y + box.size.y * 0.5f) * transform.lossyScale.y;
    }
}
