using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Caméra de poursuite qui réagit aux mouvements de la voiture :
/// suit en douceur, recule et élargit le champ de vision avec la vitesse,
/// penche dans les virages, s'enfonce aux freinages, encaisse les bosses,
/// regarde dans le sens de la glisse pendant un drift et tremble légèrement à haute vitesse.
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
    [Tooltip("Distance derrière la voiture à l'arrêt, en mètres.")]
    [SerializeField] private float distance = 4.5f;
    [Tooltip("Hauteur de la caméra au-dessus de la voiture, en mètres.")]
    [SerializeField] private float height = 1.5f;
    [Tooltip("Hauteur du point visé sur la voiture.")]
    [SerializeField] private float lookHeight = 0.9f;
    [Tooltip("Rapidité avec laquelle la caméra se replace derrière la voiture. Plus petit = plus de retard dans les virages.")]
    [SerializeField] private float rotationSmoothing = 4f;
    [Tooltip("Rapidité avec laquelle les effets (recul, inclinaison...) s'appliquent.")]
    [SerializeField] private float effectSmoothing = 6f;

    [Header("Vitesse")]
    [Tooltip("Champ de vision à l'arrêt.")]
    [SerializeField] private float baseFov = 60f;
    [Tooltip("Champ de vision à la vitesse de référence.")]
    [SerializeField] private float fastFov = 80f;
    [Tooltip("Vitesse (km/h) à laquelle les effets de vitesse sont au maximum.")]
    [SerializeField] private float referenceSpeedKmh = 120f;
    [Tooltip("Recul supplémentaire de la caméra à la vitesse de référence, en mètres.")]
    [SerializeField] private float extraDistanceAtSpeed = 1f;
    [Tooltip("La caméra vise un peu devant la voiture quand elle roule vite, en mètres.")]
    [SerializeField] private float lookAheadAtSpeed = 2.5f;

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
    [Tooltip("Part des effets de vitesse (recul, champ de vision, visée devant, tremblements) gardée quand on lâche l'accélérateur. " +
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

    private InputAction lookBackAction;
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
    }

    private void OnEnable()
    {
        lookBackAction.Enable();
        GameCursor.SetLocked(true);
        SnapToCar(); // repart derrière la voiture quand la caméra est réactivée (en montant dans une voiture)
    }

    private void OnDisable()
    {
        lookBackAction.Disable();
        IsLookingBack = false;
    }

    private void OnDestroy() => lookBackAction.Dispose();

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

        // Vue arrière : la caméra passe instantanément devant la voiture, tournée vers l'arrière.
        // Les effets d'accélération et de virage s'inversent pour rester cohérents avec ce point de vue.
        Quaternion viewHeading = IsLookingBack ? heading * Quaternion.Euler(0f, 180f, 0f) : heading;
        float viewSign = IsLookingBack ? -1f : 1f;

        // Position
        float totalDistance = distance + extraDistanceAtSpeed * speedFactor + currentPull * viewSign;
        // Point suivi : le centre du Box Collider (vu de dessus), à la hauteur de l'origine de la voiture
        Vector3 carPosition = carBox != null
            ? car.transform.TransformPoint(new Vector3(carBox.center.x, 0f, carBox.center.z))
            : car.transform.position;
        Vector3 position = carPosition
                           - viewHeading * Vector3.forward * totalDistance
                           + up * (height + currentBump);
        transform.position = position;

        // Orientation : vise la voiture (un peu au-delà à haute vitesse), puis inclinaison et tremblements
        Vector3 lookTarget = carPosition + up * lookHeight + viewHeading * Vector3.forward * (lookAheadAtSpeed * speedFactor);
        Quaternion rotation = Quaternion.LookRotation(lookTarget - position, up) * Quaternion.Euler(0f, 0f, currentRoll * viewSign);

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
        float targetFov = Mathf.Lerp(baseFov, fastFov, speedFactor)
                          + driftExtraFov * car.DriftAmount;
        cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, targetFov, k);
    }

    private static Quaternion FlatRotation(Vector3 direction)
    {
        direction = Vector3.ProjectOnPlane(direction, Vector3.up);
        return direction.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(direction, Vector3.up) : Quaternion.identity;
    }
}
