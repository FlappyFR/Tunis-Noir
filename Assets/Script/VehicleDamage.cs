using System;
using UnityEngine;

/// <summary>
/// Santé d'une voiture, et point d'entrée de tous ses dégâts :
///  - les chocs (murs, arbres, autres voitures...) enlèvent de la vie selon la violence du choc ;
///  - les balles aussi (PlayerWeapons touche le composant Health) : le pistolet fait peu de dégâts, il faut beaucoup de balles ;
///  - la zone du moteur a ses propres dégâts (VehicleEngineSmoke) : elle seule fait sortir de la fumée ;
///  - les roues aussi (VehicleWheelDamage) : direction tordue, pneu crevé ;
///  - à 0, la voiture est cassée, on ne peut plus la conduire. Elle brûle seulement si le moteur a été touché ;
///  - Repair remet tout à neuf : vie, tôle, peinture, pièces, vitres, roues et moteur.
///
/// Ajouté automatiquement à toute voiture qui a un CarController (comme EnterableVehicle) : rien à faire.
/// L'ajouter soi-même sert seulement à changer les réglages.
/// </summary>
[RequireComponent(typeof(CarController))]
public class VehicleDamage : MonoBehaviour, IShotReceiver
{
    [Tooltip("Points de vie de la voiture. Le pistolet fait 35 dégâts par balle : 1000 = environ 30 balles.")]
    [SerializeField] private float maxHealth = 1000f;
    [Tooltip("En dessous de cette vitesse de choc (m/s), aucun dégât. 3 m/s ≈ 11 km/h.")]
    [SerializeField] private float impactThreshold = 3f;
    [Tooltip("Dégâts par m/s de choc au-dessus du seuil. Arbre à 50 km/h ≈ 500 dégâts avec 45.")]
    [SerializeField] private float damagePerImpactSpeed = 45f;
    [Tooltip("La voiture détruite prend feu si son moteur a au moins cette part de dégâts (0 à 1).")]
    [Range(0f, 1f)]
    [SerializeField] private float burnAboveEngineDamage = 0.3f;
    [Tooltip("Affiche une barre de vie au-dessus de la voiture quand elle est abîmée.")]
    [SerializeField] private bool showHealthBar = true;

    public Health Health { get; private set; }
    public VehicleEngineSmoke Engine { get; private set; }
    public VehicleWheelDamage Wheels { get; private set; }
    public bool IsBroken => Health != null && Health.IsDead;
    /// <summary>Appelé une fois, quand la voiture est cassée.</summary>
    public event Action Broken;
    /// <summary>Appelé après une réparation complète.</summary>
    public event Action Repaired;

    private CarController car;
    private Rigidbody rb;
    private VehicleDeformation deformation;
    private bool crushReported; // VehicleDeformation donne des contacts plus précis que les nôtres

    private void Awake()
    {
        car = GetComponent<CarController>();
        rb = GetComponent<Rigidbody>();
        if (!TryGetComponent(out Health health)) health = gameObject.AddComponent<Health>();
        Health = health;
        Health.SetMax(maxHealth);
        Health.Died += OnBroken;

        Engine = GetOrAdd<VehicleEngineSmoke>();
        Wheels = GetOrAdd<VehicleWheelDamage>();
        GetOrAdd<VehicleContactFx>();
        if (TryGetComponent(out deformation) && deformation.AdvancedCrush)
        {
            crushReported = true;
            deformation.Crushed += OnCrushed;
        }

        if (showHealthBar)
        {
            var bar = GetOrAdd<HealthBar>();
            bar.OnlyWhenDamaged = true;
            bar.HeightOverride = BodyTopHeight();
        }
    }

    private T GetOrAdd<T>() where T : Component => TryGetComponent(out T c) ? c : gameObject.AddComponent<T>();

    private void OnDestroy()
    {
        if (Health != null) Health.Died -= OnBroken;
        if (deformation != null) deformation.Crushed -= OnCrushed;
    }

    // ------------------------------------------------------------------
    // Chocs
    // ------------------------------------------------------------------

    // Chocs : la variation de vitesse subie par la voiture donne la violence du choc
    private void OnCollisionEnter(Collision collision)
    {
        if (rb == null) return;
        var other = collision.collider;
        if (other.transform.IsChildOf(transform)) return;
        if (other.GetComponentInParent<PedestrianAI>() != null) return;          // écraser un passant n'abîme pas la voiture
        if (other.GetComponentInParent<ThirdPersonController>() != null) return;

        // Une voiture faite de plusieurs formes de collision reçoit un message par forme : on additionne
        // (le sens de "impulse" dépend de l'ordre des deux objets : on le remet du côté de la voiture)
        if (collision.contactCount == 0) return;
        Vector3 impulse = collision.impulse;
        var contact = collision.GetContact(0);
        pendingImpulse += Vector3.Dot(impulse, contact.normal) < 0f ? -impulse : impulse;
        if (impulse.sqrMagnitude <= strongestImpulse) return;
        strongestImpulse = impulse.sqrMagnitude;
        contactPoint = transform.InverseTransformPoint(contact.point);
        contactDirection = transform.InverseTransformDirection(contact.normal);
    }

    private Vector3 pendingImpulse, lastVelocity, contactPoint, contactDirection;
    private float strongestImpulse;

    // Juste avant le pas de physique suivant : tous les messages du choc sont arrivés
    private void FixedUpdate()
    {
        // L'impulsion annoncée peut dépasser le vrai choc : jamais plus que la variation de vitesse de la voiture
        float speedChange = (rb.linearVelocity - lastVelocity).magnitude;
        lastVelocity = rb.linearVelocity;
        if (pendingImpulse == Vector3.zero) return;
        float impactSpeed = Mathf.Min(pendingImpulse.magnitude / rb.mass, speedChange);
        pendingImpulse = Vector3.zero;
        strongestImpulse = 0f;
        if (impactSpeed <= impactThreshold) return;

        // Voiture sans froissement avancé : le contact le plus fort suffit. Par en dessous (atterrissage) : rien.
        if (!crushReported && contactDirection.y < 0.7f)
        {
            Engine.AddImpact(contactPoint + contactDirection * Penetration(impactSpeed), impactSpeed);
            float load = Wheels.LoadAt(contactPoint + contactDirection * Penetration(impactSpeed), impactSpeed, out int wheel);
            Wheels.AddImpact(wheel, contactPoint, contactDirection, load);
        }
        if (!IsBroken) Health.TakeDamage((impactSpeed - impactThreshold) * damagePerImpactSpeed);
    }

    // De combien l'obstacle entre dans la voiture (m), quand personne ne l'a mesuré
    private static float Penetration(float speed) => Mathf.Clamp(speed * 0.02f, 0f, 0.5f);

    // Un choc touche plusieurs endroits à la fois : le moteur et les roues reçoivent le plus fort, pas la somme
    private void OnCrushed(CrushImpact[] impacts, int count)
    {
        int engineHit = 0, wheelHit = 0, wheel = -1;
        float engineLoad = 0f, wheelLoad = 0f;
        for (int i = 0; i < count; i++)
        {
            // Là où s'arrête la tôle enfoncée : c'est elle qui pousse le moteur et les roues
            Vector3 reached = impacts[i].point + impacts[i].inward * impacts[i].depth;
            float load = Engine.LoadAt(reached, impacts[i].speed);
            if (load > engineLoad) { engineLoad = load; engineHit = i; }
            load = Wheels.LoadAt(reached, impacts[i].speed, out int nearest);
            if (load > wheelLoad) { wheelLoad = load; wheelHit = i; wheel = nearest; }
        }
        Engine.AddImpact(impacts[engineHit].point + impacts[engineHit].inward * impacts[engineHit].depth, impacts[engineHit].speed);
        Wheels.AddImpact(wheel, impacts[wheelHit].point, impacts[wheelHit].direction, wheelLoad);
        BurnIfEngineHit(); // voiture détruite d'un seul coup : le moteur ne reçoit son dégât qu'ici, juste après
    }

    /// <summary>Balle : seule une balle dans le compartiment moteur abîme le moteur.</summary>
    public void OnShot(Vector3 point, Vector3 direction) => Engine.AddShot(point);

    // ------------------------------------------------------------------
    // Destruction et réparation
    // ------------------------------------------------------------------

    private void OnBroken()
    {
        car.EngineBroken = true;
        BurnIfEngineHit();
        Broken?.Invoke();
    }

    // Pas de feu sans moteur touché : une voiture détruite par l'arrière est juste une épave
    private void BurnIfEngineHit()
    {
        if (!IsBroken || Engine.IsBurning || Engine.Damage < burnAboveEngineDamage) return;
        Engine.Ignite();
        Blacken();
    }

    /// <summary>Remet la voiture à neuf.</summary>
    [ContextMenu("Réparer la voiture (Play)")]
    public void Repair()
    {
        if (!Application.isPlaying) return;
        Health.Revive();
        car.EngineBroken = false;
        Engine.Repair();
        Wheels.Repair();
        Unblacken();
        if (TryGetComponent<VehicleDamageManager>(out var manager)) manager.Repair(); // pièces et vitres, remises en place
        if (deformation != null) deformation.Repair();                                // puis la tôle et la peinture
        Repaired?.Invoke();
    }

    // Carrosserie brûlée : toutes les couleurs assombries
    private void Blacken()
    {
        blackened = true;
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

    private bool blackened;

    private void Unblacken()
    {
        if (!blackened) return;
        blackened = false;
        foreach (var r in GetComponentsInChildren<Renderer>(true))
        {
            if (r is ParticleSystemRenderer) continue;
            for (int i = 0; i < r.sharedMaterials.Length; i++) r.SetPropertyBlock(null, i);
        }
    }

    private static Color Darken(Color c) => new Color(c.r * 0.18f, c.g * 0.17f, c.b * 0.16f, c.a);

    private float BodyTopHeight()
    {
        var box = GetComponent<BoxCollider>();
        if (box == null) return 1.6f;
        return (box.center.y + box.size.y * 0.5f) * transform.lossyScale.y;
    }
}
