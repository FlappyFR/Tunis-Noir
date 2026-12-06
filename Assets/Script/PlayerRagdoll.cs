using UnityEngine;

/// <summary>
/// Le joueur à pied peut être renversé par les voitures, comme les passants :
///  - une voiture qui le percute au-delà de "Knockdown Car Speed" le fait tomber en ragdoll
///    (le pare-chocs fauche les jambes, le corps bascule vers le capot puis est projeté) ;
///  - en dessous, il est simplement bousculé ;
///  - il perd de la vie selon la vitesse du choc, les chocs du corps contre le sol / les murs, et les roues qui lui roulent dessus ;
///  - une fois le corps immobile, il se relève et on reprend la main ;
///  - à 0 PV : K.O., puis il se relève avec toute sa vie après "Respawn Delay" secondes.
/// La vie revient doucement quand il n'est plus blessé depuis un moment.
///
/// Ajouté automatiquement au personnage par ThirdPersonController : rien à faire.
/// Le modèle doit être Humanoid (comme pour les passants).
/// </summary>
[RequireComponent(typeof(ThirdPersonController))]
public class PlayerRagdoll : MonoBehaviour
{
    [Header("Chute")]
    [Tooltip("Vitesse d'une voiture (km/h) à partir de laquelle elle renverse le joueur.")]
    [SerializeField] private float knockdownCarSpeedKmh = 10f;
    [Tooltip("Temps minimal au sol, en secondes.")]
    [SerializeField] private float minGroundTime = 1.5f;
    [Tooltip("Temps maximal au sol, en secondes (même si le corps bouge encore).")]
    [SerializeField] private float maxGroundTime = 8f;
    [Tooltip("État de l'Animator pour se relever sur le dos (optionnel).")]
    [SerializeField] private string getUpFromBackState = "GetUpBack";
    [Tooltip("État de l'Animator pour se relever sur le ventre (optionnel).")]
    [SerializeField] private string getUpFromFrontState = "GetUpFront";
    [Tooltip("État de marche / course de l'Animator (le Blend Tree).")]
    [SerializeField] private string locomotionState = "Locomotion";
    [Tooltip("Sans animation pour se relever : durée du passage du sol à debout, en secondes.")]
    [SerializeField] private float getUpBlendTime = 0.8f;

    [Header("Blessures")]
    [Tooltip("Points de vie du joueur.")]
    [SerializeField] private float maxHealth = 100f;
    [Tooltip("Dégâts d'un choc avec une voiture selon sa vitesse (km/h). Mêmes valeurs que pour les passants.")]
    [SerializeField] private AnimationCurve carDamageBySpeed = new AnimationCurve(
        new Keyframe(10f, 5f), new Keyframe(20f, 15f), new Keyframe(30f, 30f), new Keyframe(40f, 50f),
        new Keyframe(50f, 70f), new Keyframe(60f, 95f), new Keyframe(80f, 150f));
    [Tooltip("Dégâts quand une roue roule sur le corps, par passage de roue.")]
    [SerializeField] private float runOverDamage = 35f;
    [Tooltip("Vitesse de choc (m/s) à partir de laquelle une chute ou un choc contre un mur blesse.")]
    [SerializeField] private float impactDamageThreshold = 7f;
    [Tooltip("Dégâts par m/s au-delà de ce seuil (doublés pour la tête).")]
    [SerializeField] private float impactDamagePerMs = 3f;
    [Tooltip("Vie regagnée par seconde, après quelques secondes sans être blessé.")]
    [SerializeField] private float regenPerSecond = 4f;
    [Tooltip("Temps sans blessure avant que la vie remonte, en secondes.")]
    [SerializeField] private float regenDelay = 8f;
    [Tooltip("Temps au sol après un K.O., avant de se relever avec toute sa vie, en secondes.")]
    [SerializeField] private float respawnDelay = 5f;

    private enum State { Standing, Ragdoll, GettingUp, KnockedOut }

    /// <summary>Vrai tant que le joueur est au sol ou en train de se relever.</summary>
    public bool IsDown => state != State.Standing;
    /// <summary>Position du corps (le bassin quand il est au sol).</summary>
    public Vector3 BodyPosition => IsDown && ragdoll != null && ragdoll.IsValid ? ragdoll.Hips.position : transform.position + Vector3.up;
    public Health Health => health;

    public static PlayerRagdoll Instance { get; private set; }

    private ThirdPersonController player;
    private CharacterController controller;
    private PlayerVehicleInteraction vehicles;
    private HumanoidRagdoll ragdoll;
    private Health health;
    private Animator animator;
    private Transform modelTransform;
    private Vector3 modelLocalPosition;
    private Quaternion modelLocalRotation;

    private State state = State.Standing;
    private float fallTime, settledSince, getUpTime, nextImpactDamageTime, nextRunOverTime;
    private bool getUpAnimated;
    private int getUpBackHash, getUpFrontHash, locomotionHash;
    private GUIStyle koStyle;
    private static readonly RaycastHit[] hitBuffer = new RaycastHit[16];

    private void Awake()
    {
        Instance = this;
        player = GetComponent<ThirdPersonController>();
        controller = GetComponent<CharacterController>();
        vehicles = GetComponent<PlayerVehicleInteraction>();
        animator = player.Animator != null ? player.Animator : GetComponentInChildren<Animator>();

        if (!TryGetComponent(out ragdoll)) ragdoll = gameObject.AddComponent<HumanoidRagdoll>();
        ragdoll.Impact += OnRagdollImpact;

        if (!TryGetComponent(out health)) health = gameObject.AddComponent<Health>();
        health.SetMax(maxHealth);
        health.Died += OnKnockedOut;

        if (animator != null && animator.transform != transform && animator.transform.IsChildOf(transform))
        {
            modelTransform = animator.transform;
            modelLocalPosition = modelTransform.localPosition;
            modelLocalRotation = modelTransform.localRotation;
        }
    }

    private void Start()
    {
        getUpBackHash = FindState(getUpFromBackState);
        getUpFrontHash = FindState(getUpFromFrontState);
        locomotionHash = FindState(locomotionState);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (ragdoll != null) ragdoll.Impact -= OnRagdollImpact;
        if (health != null) health.Died -= OnKnockedOut;
    }

    // ------------------------------------------------------------------
    // Boucle
    // ------------------------------------------------------------------

    private void FixedUpdate()
    {
        // Debout et à pied (pas en voiture) : une voiture peut le percuter
        if (state == State.Standing && player.enabled && controller.enabled)
            CheckCarImpact();
        else if (state == State.Ragdoll || state == State.KnockedOut)
            CheckRunOver();
    }

    private void Update()
    {
        switch (state)
        {
            case State.Ragdoll: UpdateRagdoll(); break;
            case State.GettingUp: UpdateGettingUp(); break;
            case State.KnockedOut:
                if (Time.time - fallTime > respawnDelay)
                {
                    health.Revive();
                    StartGetUp();
                }
                break;
        }

        // La vie remonte doucement
        if (!health.IsDead && health.Normalized < 1f && Time.time - health.LastDamageTime > regenDelay)
            health.Heal(regenPerSecond * Time.deltaTime);
    }

    // ------------------------------------------------------------------
    // Chocs
    // ------------------------------------------------------------------

    private void CheckCarImpact()
    {
        Vector3 center = transform.position + Vector3.up * 0.9f;
        foreach (var vehicle in EnterableVehicle.All)
        {
            if (vehicle == null || vehicle.Car == null) continue;
            var body = vehicle.Car.Body;
            var carCollider = vehicle.BodyCollider;
            if (body == null || carCollider == null) continue;

            Vector3 velocity = body.linearVelocity;
            float speed = velocity.magnitude;
            if (speed < 1f) continue;

            Vector3 closest = carCollider.ClosestPoint(center);
            Vector3 offset = center - closest;
            float distance = offset.magnitude;
            // Marge : la distance parcourue par la voiture en un pas de physique (le choc a lieu juste avant le contact)
            float margin = controller.radius + speed * Time.fixedDeltaTime + 0.05f;
            if (distance > margin) continue;
            if (distance > 0.01f && Vector3.Dot(velocity, offset) <= 0f) continue; // la voiture s'éloigne

            float kmh = speed * 3.6f;
            if (kmh < knockdownCarSpeedKmh)
            {
                // Touché au pas : bousculé, il s'écarte sans tomber
                Vector3 push = Flat(velocity).normalized * Mathf.Max(1.5f, speed);
                controller.Move(push * Time.fixedDeltaTime);
                return;
            }

            HitByCar(vehicle, velocity, kmh);
            return;
        }
    }

    // Le pare-chocs fauche les jambes, le haut du corps bascule vers le capot, puis le corps est projeté
    private void HitByCar(EnterableVehicle vehicle, Vector3 carVelocity, float kmh)
    {
        float speed = carVelocity.magnitude;
        Vector3 launch = carVelocity + Vector3.up * Mathf.Min(speed * 0.18f, 4f);
        if (!KnockDown(launch, 1.05f, 0.35f)) return;

        // La voiture perd un peu de vitesse en encaissant le choc (70 kg contre ~1 tonne)
        vehicle.Car.Body.AddForce(-carVelocity * (70f * 0.6f), ForceMode.Impulse);

        // Les passants autour paniquent
        foreach (var pedestrian in PedestrianAI.All)
            if (pedestrian != null && Vector3.Distance(pedestrian.transform.position, transform.position) < 15f)
                pedestrian.Panic(vehicle.transform.position, false);

        health.TakeDamage(carDamageBySpeed.Evaluate(kmh) * Random.Range(0.85f, 1.15f));
    }

    // Chocs du corps pendant la chute (atterrissage, mur, poteau...)
    private void OnRagdollImpact(RagdollPart part, Collision collision)
    {
        if (Time.time - fallTime < 0.25f) return;      // le choc initial est déjà compté
        if (Time.time < nextImpactDamageTime) return;   // un même choc touche plusieurs morceaux à la fois
        if (collision.collider.transform.IsChildOf(transform)) return;

        float impactSpeed = collision.relativeVelocity.magnitude;
        if (impactSpeed < impactDamageThreshold) return;
        nextImpactDamageTime = Time.time + 0.2f;
        health.TakeDamage((impactSpeed - impactDamageThreshold) * impactDamagePerMs * (part.IsHead ? 2f : 1f));
    }

    // Une roue qui roule sur le corps au sol
    private void CheckRunOver()
    {
        if (Time.time < nextRunOverTime) return;
        foreach (var vehicle in EnterableVehicle.All)
        {
            if (vehicle == null || vehicle.Car == null) continue;
            if (vehicle.Car.SpeedKmh < 2f || !vehicle.Car.IsRunningOver(transform)) continue;
            nextRunOverTime = Time.time + 0.35f; // une roue = un passage
            health.TakeDamage(runOverDamage * Mathf.Clamp(vehicle.Car.SpeedKmh / 20f, 0.6f, 1.5f));
            return;
        }
    }

    // ------------------------------------------------------------------
    // Chute et relevé
    // ------------------------------------------------------------------

    /// <summary>Le joueur tombe en ragdoll avec cette vitesse de départ (voir HumanoidRagdoll.EnableRagdoll).</summary>
    public bool KnockDown(Vector3 velocity, float lowRatio, float highRatio)
    {
        if (ragdoll == null || !ragdoll.IsValid || state == State.Ragdoll || state == State.KnockedOut) return false;
        if (!player.enabled) return false; // en voiture

        Vector3 walkVelocity = Flat(transform.forward) * player.CurrentSpeed;

        // Plus de commandes : ni marche, ni arme, ni voiture
        player.IsAiming = false;
        player.enabled = false;
        controller.enabled = false;
        if (vehicles != null) vehicles.enabled = false;
        player.CameraFollowOverride = () => ragdoll.Hips.position - Vector3.up * 0.6f;

        state = State.Ragdoll;
        fallTime = Time.time;
        settledSince = -1f;
        ragdoll.EnableRagdoll(velocity, lowRatio, highRatio, walkVelocity);
        return true;
    }

    private void UpdateRagdoll()
    {
        if (ragdoll.HipsSpeed < 0.3f)
        {
            if (settledSince < 0f) settledSince = Time.time;
        }
        else settledSince = -1f;

        float onGround = Time.time - fallTime;
        bool settled = settledSince >= 0f && Time.time - settledSince > 0.6f;
        if ((onGround > minGroundTime && settled) || onGround > maxGroundTime)
            StartGetUp();
    }

    private void OnKnockedOut()
    {
        // Mort debout (rare) : il s'effondre
        if (state == State.Standing) KnockDown(Flat(transform.forward) * 0.5f, 1f, 1f);
        if (state == State.Ragdoll || state == State.GettingUp)
        {
            state = State.KnockedOut;
            fallTime = Time.time;
        }
        else
        {
            health.Revive(); // pas de ragdoll possible (modèle non Humanoid) : il reste debout
        }
    }

    private void StartGetUp()
    {
        Transform hips = ragdoll.Hips;
        bool faceUp = ragdoll.IsFaceUp;

        // Sur le dos, il se relève face à ses pieds ; sur le ventre, face à sa tête
        Vector3 headToHips = Flat(hips.position - ragdoll.Head.position);
        Vector3 forward = faceUp ? headToHips : -headToHips;
        if (forward.sqrMagnitude < 0.0001f) forward = Flat(transform.forward);
        if (forward.sqrMagnitude < 0.0001f) forward = Vector3.forward;

        Vector3 hipsPosition = hips.position;
        float groundY = FindGround(hipsPosition, out float y) ? y : hipsPosition.y - 0.1f;

        ragdoll.SavePose();
        ragdoll.DisableRagdoll();

        // L'objet racine rejoint le corps (sans que le corps ne bouge à l'écran)
        Quaternion hipsRotation = hips.rotation;
        transform.SetPositionAndRotation(new Vector3(hipsPosition.x, groundY, hipsPosition.z),
                                         Quaternion.LookRotation(forward.normalized, Vector3.up));
        if (modelTransform != null)
            modelTransform.SetLocalPositionAndRotation(modelLocalPosition, modelLocalRotation);
        hips.SetPositionAndRotation(hipsPosition, hipsRotation);
        Physics.SyncTransforms();

        player.CameraFollowOverride = null;
        if (animator != null)
        {
            animator.enabled = true;
            int getUpHash = faceUp ? getUpBackHash : getUpFrontHash;
            getUpAnimated = getUpHash != 0;
            if (getUpAnimated)
            {
                animator.Play(getUpHash, 0, 0f);
                ragdoll.StartBlend(0.3f);
            }
            else
            {
                if (locomotionHash != 0) animator.Play(locomotionHash, 0, 0f);
                ragdoll.StartBlend(getUpBlendTime);
            }
        }

        state = State.GettingUp;
        getUpTime = Time.time;
    }

    private void UpdateGettingUp()
    {
        float elapsed = Time.time - getUpTime;
        bool done;
        if (getUpAnimated && animator != null)
        {
            var info = animator.GetCurrentAnimatorStateInfo(0);
            bool inGetUp = info.shortNameHash == getUpBackHash || info.shortNameHash == getUpFrontHash
                           || info.fullPathHash == getUpBackHash || info.fullPathHash == getUpFrontHash;
            done = elapsed > 6f;
            if (inGetUp && info.normalizedTime >= 0.95f && !animator.IsInTransition(0))
            {
                if (locomotionHash != 0) animator.CrossFadeInFixedTime(locomotionHash, 0.25f, 0);
                done = true;
            }
            else if (!inGetUp && elapsed > 0.3f && !animator.IsInTransition(0))
                done = true;
        }
        else
        {
            done = !ragdoll.IsBlending;
        }
        if (!done) return;

        // On rend la main au joueur
        controller.enabled = true;
        player.enabled = true;
        if (vehicles != null) vehicles.enabled = true;
        state = State.Standing;
    }

    // ------------------------------------------------------------------
    // Interface
    // ------------------------------------------------------------------

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint) return;

        // Barre de vie en bas à gauche, seulement quand il est blessé
        if (health != null && health.Normalized < 0.999f)
        {
            float w = 220f, h = 14f, x = 24f, y = Screen.height - 40f;
            Color previous = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.65f);
            GUI.DrawTexture(new Rect(x - 2f, y - 2f, w + 4f, h + 4f), Texture2D.whiteTexture);
            float n = health.Normalized;
            GUI.color = n > 0.5f ? Color.Lerp(Color.yellow, new Color(0.2f, 0.85f, 0.2f), (n - 0.5f) * 2f)
                                 : Color.Lerp(new Color(0.85f, 0.1f, 0.1f), Color.yellow, n * 2f);
            GUI.DrawTexture(new Rect(x, y, w * n, h), Texture2D.whiteTexture);
            GUI.color = previous;
        }

        if (state == State.KnockedOut)
        {
            if (koStyle == null)
            {
                koStyle = new GUIStyle(GUI.skin.label) { fontSize = 64, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                koStyle.normal.textColor = new Color(0.85f, 0.1f, 0.1f);
            }
            GUI.Label(new Rect(0f, Screen.height * 0.35f, Screen.width, 100f), "K.O.", koStyle);
        }
    }

    // ------------------------------------------------------------------
    // Outils
    // ------------------------------------------------------------------

    private bool FindGround(Vector3 point, out float groundY)
    {
        groundY = point.y;
        int count = Physics.RaycastNonAlloc(point + Vector3.up * 2f, Vector3.down, hitBuffer, 5f, ~0, QueryTriggerInteraction.Ignore);
        float best = float.PositiveInfinity;
        for (int i = 0; i < count; i++)
        {
            var hit = hitBuffer[i];
            if (hit.collider.transform.IsChildOf(transform)) continue;
            if (hit.collider.GetComponentInParent<PedestrianAI>() != null) continue;
            if (hit.distance < best)
            {
                best = hit.distance;
                groundY = hit.point.y;
            }
        }
        return best < float.PositiveInfinity;
    }

    private int FindState(string stateName)
    {
        if (animator == null || string.IsNullOrEmpty(stateName)) return 0;
        int shortHash = Animator.StringToHash(stateName);
        if (animator.HasState(0, shortHash)) return shortHash;
        int fullHash = Animator.StringToHash("Base Layer." + stateName);
        return animator.HasState(0, fullHash) ? fullHash : 0;
    }

    private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
}
