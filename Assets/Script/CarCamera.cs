using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Caméra de poursuite qui réagit aux mouvements de la voiture :
/// suit en douceur, recule et élargit le champ de vision avec la vitesse,
/// penche dans les virages, s'enfonce aux freinages, encaisse les bosses,
/// regarde dans le sens de la glisse pendant un drift et tremble légèrement à haute vitesse.
///
/// Regarder autour : la souris (ou le stick droit) fait tourner la caméra autour de la voiture, comme à pied.
/// En roulant, elle revient toute seule derrière la voiture quand on ne la touche plus ; à l'arrêt, elle reste où on l'a mise.
/// Elle se rapproche quand un mur la gêne.
///
/// Regarder derrière : maintenir Ctrl (gauche ou droit) ou cliquer le stick droit de la manette.
/// La caméra passe alors devant la voiture et regarde vers l'arrière.
///
/// À placer sur la Main Camera (qui ne doit PAS être enfant de la voiture), avec ThirdPersonCamera :
/// PlayerVehicleInteraction active l'une ou l'autre et indique quelle voiture suivre.
/// </summary>
[RequireComponent(typeof(Camera))]
public class CarCamera : MonoBehaviour
{
    [SerializeField] private CarController car;

    [Header("Placement")]
    [Tooltip("Distance entre le pare-chocs arrière et la caméra à l'arrêt, en mètres. S'adapte ainsi à la longueur de chaque voiture.")]
    [SerializeField] private float gapBehindCar = 2.25f;
    [Tooltip("Angle de vue vers le bas, en degrés. La caméra tourne autour du toit : plus l'angle est grand, plus elle est haute.")]
    [SerializeField] private float viewAngle = 6.5f;
    [Tooltip("Hauteur du point autour duquel la caméra tourne, en part de la hauteur de la voiture (antenne comprise). Plus grand = caméra plus haute.")]
    [Range(0.5f, 1.5f)]
    [SerializeField] private float pivotHeight = 0.85f;
    [Tooltip("Rapidité avec laquelle la caméra se replace derrière la voiture. Plus petit = plus de retard dans les virages.")]
    [SerializeField] private float rotationSmoothing = 4f;
    [Tooltip("Rapidité avec laquelle les effets (recul, inclinaison...) s'appliquent.")]
    [SerializeField] private float effectSmoothing = 6f;

    [Header("Regarder autour (souris / stick droit)")]
    [Tooltip("Sensibilité de la souris, en degrés par pixel.")]
    [SerializeField] private float mouseSensitivity = 0.12f;
    [Tooltip("Vitesse de rotation au stick droit, en degrés par seconde.")]
    [SerializeField] private float gamepadSensitivity = 180f;
    [SerializeField] private bool invertY = false;
    [Tooltip("Angle minimal (regarder vers le haut), en degrés.")]
    [SerializeField] private float minPitch = -35f;
    [Tooltip("Angle maximal (voir la voiture de dessus), en degrés.")]
    [SerializeField] private float maxPitch = 70f;
    [Tooltip("Temps sans toucher la souris avant que la caméra revienne derrière la voiture, en secondes.")]
    [SerializeField] private float recenterDelay = 2f;
    [Tooltip("Rapidité du retour derrière la voiture. 0 = ne revient jamais.")]
    [SerializeField] private float recenterSpeed = 2.5f;
    [Tooltip("En dessous de cette vitesse (km/h), la caméra ne revient pas : on peut regarder autour tranquillement.")]
    [SerializeField] private float recenterMinSpeedKmh = 10f;

    [Header("Murs")]
    [Tooltip("Couches qui bloquent la caméra. Seul le décor fixe compte : les voitures et les objets mobiles ne la gênent pas.")]
    [SerializeField] private LayerMask collisionLayers = ~0;
    [Tooltip("Garde la caméra à cette distance des murs, en mètres.")]
    [SerializeField] private float collisionRadius = 0.25f;
    [Tooltip("Rapidité avec laquelle la caméra recule une fois l'obstacle passé.")]
    [SerializeField] private float distanceRecovery = 4f;

    [Header("Vitesse")]
    [Tooltip("Champ de vision à l'arrêt.")]
    [SerializeField] private float restFov = 50f;
    [Tooltip("Champ de vision à la vitesse de référence.")]
    [SerializeField] private float speedFov = 62f;
    [Tooltip("Vitesse (km/h) à laquelle les effets de vitesse sont au maximum.")]
    [SerializeField] private float referenceSpeedKmh = 120f;
    [Tooltip("Recul supplémentaire de la caméra à la vitesse de référence, en mètres.")]
    [SerializeField] private float speedPullBack = 1f;

    [Header("Accélération et freinage")]
    [Tooltip("Recul de la caméra par m/s² d'accélération (elle se rapproche au freinage).")]
    [SerializeField] private float accelerationPull = 0.12f;
    [Tooltip("Recul / rapprochement maximal dû à l'accélération, en mètres.")]
    [SerializeField] private float maxAccelerationPull = 1.2f;

    [Header("Virages")]
    [Tooltip("Inclinaison de la caméra par m/s² d'accélération latérale, en degrés.")]
    [SerializeField] private float rollPerG = 0.5f;
    [Tooltip("Inclinaison maximale, en degrés.")]
    [SerializeField] private float maxRoll = 7f;

    [Header("Drift")]
    [Tooltip("Pendant un drift, la caméra se tourne vers la trajectoire réelle de la voiture (0 = jamais, 1 = complètement).")]
    [Range(0f, 1f)]
    [SerializeField] private float driftFollowTrajectory = 0.6f;
    [Tooltip("Champ de vision ajouté pendant un drift.")]
    [SerializeField] private float driftExtraFov = 7f;

    [Header("Bosses et secousses")]
    [Tooltip("Déplacement vertical de la caméra par m/s² d'accélération verticale (bosses, atterrissages).")]
    [SerializeField] private float bumpAmount = 0.02f;
    [Tooltip("Déplacement vertical maximal dû aux bosses, en mètres.")]
    [SerializeField] private float maxBump = 0.4f;
    [Tooltip("Intensité des tremblements à la vitesse de référence, en degrés.")]
    [SerializeField] private float shakeAtSpeed = 0.35f;
    [Tooltip("Fréquence des tremblements.")]
    [SerializeField] private float shakeFrequency = 12f;

    [Header("Pied levé et freinage")]
    [Tooltip("Part des effets de vitesse (recul, champ de vision, tremblements) gardée quand on lâche l'accélérateur. " +
             "0 = la caméra revient au calme, 1 = elle reste comme en pleine accélération.")]
    [Range(0f, 1f)]
    [SerializeField] private float coastingEffects = 0.35f;
    [Tooltip("Part des effets de vitesse gardée pendant un freinage.")]
    [Range(0f, 1f)]
    [SerializeField] private float brakingEffects = 0f;
    [Tooltip("Rapidité avec laquelle la caméra passe d'un mode à l'autre (accélération / pied levé / freinage).")]
    [SerializeField] private float throttleEffectSmoothing = 2f;

    [Header("Regarder derrière")]
    [Tooltip("Coché : une pression bascule la vue arrière, une autre la retire. Décoché : maintenir la touche.")]
    [SerializeField] private bool lookBackToggle = false;

    /// <summary>Vrai quand la caméra montre la vue inverse (devant la voiture, tournée vers l'arrière).</summary>
    public bool IsLookingBack { get; private set; }

    // En dessous de cet angle, la caméra ne descend plus (elle toucherait la route) : elle lève seulement la tête
    private const float LowestOrbit = -7f;
    private static readonly RaycastHit[] castHits = new RaycastHit[32]; // réutilisé : pas d'allocation à chaque image

    private InputAction lookBackAction, lookMouseAction, lookGamepadAction;
    private float lookYaw, lookPitch;         // écart choisi par le joueur par rapport à la vue de derrière, en degrés
    private float lastLookTime;
    private float currentDistance;            // distance réelle, murs compris
    private Camera cam;
    private Rigidbody carBody;
    private BoxCollider carBox;
    private Quaternion heading;
    private Vector3 lastVelocity;
    private Vector3 localAcceleration;        // accélération filtrée, dans le repère de la voiture
    private float currentPull, currentRoll, currentBump;
    private float throttleEngagement;         // 1 = on accélère, coastingEffects = pied levé, brakingEffects = freinage

    /// <summary>Voiture actuellement suivie.</summary>
    public CarController Car => car;

    private void Awake()
    {
        cam = GetComponent<Camera>();
        lookBackAction = new InputAction("LookBack", InputActionType.Button);
        lookBackAction.AddBinding("<Keyboard>/leftCtrl");
        lookBackAction.AddBinding("<Keyboard>/rightCtrl");
        lookBackAction.AddBinding("<Gamepad>/rightStickPress");
        lookMouseAction = new InputAction("LookMouse", InputActionType.Value);
        lookMouseAction.AddBinding("<Mouse>/delta");
        lookGamepadAction = new InputAction("LookGamepad", InputActionType.Value);
        lookGamepadAction.AddBinding("<Gamepad>/rightStick");
    }

    private void OnEnable()
    {
        lookBackAction.Enable();
        lookMouseAction.Enable();
        lookGamepadAction.Enable();
        GameCursor.SetLocked(true);
        SnapToCar(); // repart derrière la voiture quand la caméra est réactivée (en montant dans une voiture)
    }

    private void OnDisable()
    {
        lookBackAction.Disable();
        lookMouseAction.Disable();
        lookGamepadAction.Disable();
        IsLookingBack = false;
    }

    private void OnDestroy()
    {
        lookBackAction.Dispose();
        lookMouseAction.Dispose();
        lookGamepadAction.Dispose();
    }

    /// <summary>Change la voiture suivie (utilisé en montant dans une voiture).</summary>
    public void SetCar(CarController newCar)
    {
        car = newCar;
        SnapToCar();
    }

    private void SnapToCar()
    {
        if (car == null)
        {
            carBody = null;
            return;
        }

        if (transform.IsChildOf(car.transform))
        {
            Debug.LogWarning("CarCamera : la caméra ne doit pas être enfant de la voiture. Elle est détachée automatiquement.", this);
            transform.SetParent(null, true);
        }

        carBody = car.GetComponent<Rigidbody>();
        carBox = car.GetComponent<BoxCollider>();
        heading = FlatRotation(car.transform.forward);
        lastVelocity = carBody.linearVelocity;
        localAcceleration = Vector3.zero;
        currentPull = currentRoll = currentBump = 0f;
        throttleEngagement = 0f;
        lookYaw = lookPitch = 0f;
        currentDistance = float.PositiveInfinity; // pas de mouvement de recul en montant dans la voiture
    }

    private void Update()
    {
        GameCursor.HandleInput();

        if (lookBackToggle)
        {
            if (lookBackAction.WasPressedThisFrame()) IsLookingBack = !IsLookingBack;
        }
        else
        {
            IsLookingBack = lookBackAction.IsPressed();
        }
    }

    private void Start()
    {
        // Sans voiture assignée (ni donnée par PlayerVehicleInteraction), on prend la première trouvée
        if (car == null)
        {
            car = FindAnyObjectByType<CarController>();
            SnapToCar();
        }
    }

    // L'accélération se mesure au rythme de la physique, sinon elle serait saccadée
    private void FixedUpdate()
    {
        if (carBody == null) return;

        Vector3 acceleration = (carBody.linearVelocity - lastVelocity) / Time.fixedDeltaTime;
        lastVelocity = carBody.linearVelocity;

        Vector3 local = car.transform.InverseTransformDirection(acceleration);
        localAcceleration = Vector3.Lerp(localAcceleration, local, 1f - Mathf.Exp(-10f * Time.fixedDeltaTime));
    }

    private void LateUpdate()
    {
        if (carBody == null) return;

        float dt = Time.deltaTime;
        // Les effets de vitesse suivent la vitesse ET l'accélérateur : quand on lâche Z ou qu'on freine,
        // la caméra se calme tout de suite au lieu de rester en "mode vitesse" pendant que la voiture ralentit.
        float throttle = car.ThrottleInput;
        float forwardSpeed = car.ForwardSpeed;
        bool pushing = Mathf.Abs(throttle) > 0.05f && (Mathf.Abs(forwardSpeed) < 0.5f || Mathf.Sign(throttle) == Mathf.Sign(forwardSpeed));
        bool braking = Mathf.Abs(throttle) > 0.05f && !pushing;
        float targetEngagement = pushing ? 1f : braking ? brakingEffects : coastingEffects;
        throttleEngagement = Mathf.Lerp(throttleEngagement, targetEngagement, 1f - Mathf.Exp(-throttleEffectSmoothing * dt));
        float speedFactor = Mathf.Clamp01(car.SpeedKmh / referenceSpeedKmh) * throttleEngagement;
        Vector3 up = Vector3.up;

        // Direction suivie : l'avant de la voiture, tourné vers la trajectoire pendant un drift
        Vector3 forward = car.transform.forward;
        Vector3 flatVelocity = Vector3.ProjectOnPlane(carBody.linearVelocity, up);
        if (flatVelocity.magnitude > 3f && car.ForwardSpeed > 0f)
            forward = Vector3.Slerp(forward, flatVelocity.normalized, car.DriftAmount * driftFollowTrajectory);
        heading = Quaternion.Slerp(heading, FlatRotation(forward), 1f - Mathf.Exp(-rotationSmoothing * dt));

        // Effets lissés
        float k = 1f - Mathf.Exp(-effectSmoothing * dt);
        float targetPull = Mathf.Clamp(localAcceleration.z * accelerationPull, -maxAccelerationPull, maxAccelerationPull);
        float targetRoll = Mathf.Clamp(-localAcceleration.x * rollPerG, -maxRoll, maxRoll);
        float targetBump = Mathf.Clamp(-localAcceleration.y * bumpAmount, -maxBump, maxBump);
        currentPull = Mathf.Lerp(currentPull, targetPull, k);
        currentRoll = Mathf.Lerp(currentRoll, targetRoll, k);
        currentBump = Mathf.Lerp(currentBump, targetBump, k);

        ReadLook(dt);

        // Vue arrière : la caméra passe instantanément devant la voiture, tournée vers l'arrière
        float yaw = IsLookingBack ? 180f : lookYaw;
        float pitch = IsLookingBack ? viewAngle : Mathf.Clamp(viewAngle + lookPitch, minPitch, maxPitch);
        // Les effets d'accélération et de virage sont ceux vus de derrière : de côté ils s'annulent, de face ils s'inversent
        float side = Mathf.Cos(yaw * Mathf.Deg2Rad);

        // La caméra tourne autour du toit, au milieu de la voiture (l'origine du modèle n'est pas toujours centrée)
        Vector3 center = carBox != null ? carBox.center : new Vector3(0f, 0.7f, 0f);
        Vector3 size = carBox != null ? carBox.size : new Vector3(1.8f, 1.4f, 4.4f);
        Vector3 pivot = car.transform.TransformPoint(new Vector3(center.x, 0f, center.z)) + up * ((center.y + size.y * 0.5f) * pivotHeight);

        Quaternion around = heading * Quaternion.Euler(Mathf.Max(pitch, LowestOrbit), yaw, 0f);
        float wanted = size.z * 0.5f + gapBehindCar + speedPullBack * speedFactor + currentPull * side;
        Vector3 position = pivot - around * Vector3.forward * KeepOutOfWalls(pivot, around * Vector3.back, wanted, dt) + up * currentBump;
        transform.position = position;

        // Orientation, puis inclinaison dans les virages et tremblements
        Quaternion rotation = heading * Quaternion.Euler(pitch, yaw, currentRoll * side);

        float shake = shakeAtSpeed * (speedFactor * speedFactor + car.DriftAmount * 0.5f);
        if (shake > 0f)
        {
            float t = Time.time * shakeFrequency;
            rotation *= Quaternion.Euler(
                (Mathf.PerlinNoise(t, 0f) - 0.5f) * 2f * shake,
                (Mathf.PerlinNoise(0f, t) - 0.5f) * 2f * shake,
                0f);
        }
        transform.rotation = rotation;

        // Champ de vision
        float targetFov = Mathf.Lerp(restFov, speedFov, speedFactor)
                          + driftExtraFov * car.DriftAmount;
        cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, targetFov, k);
    }

    private void ReadLook(float dt)
    {
        Vector2 look = Vector2.zero;
        if (Cursor.lockState == CursorLockMode.Locked)
            look += lookMouseAction.ReadValue<Vector2>() * mouseSensitivity; // la souris donne déjà un déplacement par image
        look += lookGamepadAction.ReadValue<Vector2>() * (gamepadSensitivity * dt);

        if (look.sqrMagnitude > 1e-6f && !IsLookingBack)
        {
            lookYaw = Mathf.Repeat(lookYaw + look.x + 180f, 360f) - 180f;
            lookPitch = Mathf.Clamp(lookPitch + (invertY ? look.y : -look.y), minPitch - viewAngle, maxPitch - viewAngle);
            lastLookTime = Time.time;
        }
        else if (Time.time - lastLookTime > recenterDelay && car.ForwardSpeed * 3.6f > recenterMinSpeedKmh)
        {
            float k = 1f - Mathf.Exp(-recenterSpeed * dt);
            lookYaw = Mathf.Lerp(lookYaw, 0f, k);
            lookPitch = Mathf.Lerp(lookPitch, 0f, k);
        }
    }

    // Distance possible dans cette direction sans traverser le décor
    private float KeepOutOfWalls(Vector3 from, Vector3 direction, float wanted, float dt)
    {
        float allowed = wanted;
        int count = Physics.SphereCastNonAlloc(from, collisionRadius, direction, castHits, wanted, collisionLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            var hit = castHits[i];
            // Voitures, passants, pièces tombées : ils passent devant sans faire sauter la caméra
            if (hit.distance <= 0f || hit.rigidbody != null || hit.collider is CharacterController || hit.collider.transform.IsChildOf(car.transform)) continue;
            if (hit.collider.GetComponentInParent<PedestrianAI>() != null) continue;
            allowed = Mathf.Min(allowed, hit.distance);
        }
        // Se rapproche tout de suite (pour ne jamais traverser un mur), recule en douceur
        if (allowed < currentDistance) currentDistance = allowed;
        else currentDistance = Mathf.Lerp(currentDistance, allowed, 1f - Mathf.Exp(-distanceRecovery * dt));
        return currentDistance;
    }

    private static Quaternion FlatRotation(Vector3 direction)
    {
        direction = Vector3.ProjectOnPlane(direction, Vector3.up);
        return direction.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(direction, Vector3.up) : Quaternion.identity;
    }
}
