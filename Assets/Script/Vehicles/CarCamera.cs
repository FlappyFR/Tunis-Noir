using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Caméra de poursuite sobre : elle suit la voiture en douceur, toujours à la même distance, à l'arrêt comme à pleine vitesse.
/// Ni tremblement, ni inclinaison, ni à-coup au freinage ; seul le champ de vision s'ouvre peu à peu avec la vitesse.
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
    [Tooltip("Distance entre le pare-chocs arrière et la caméra, en mètres. S'adapte ainsi à la longueur de chaque voiture.")]
    [SerializeField] private float gapBehindCar = 2.67f;
    [Tooltip("Angle de vue vers le bas, en degrés. La caméra tourne autour du toit : plus l'angle est grand, plus elle est haute.")]
    [SerializeField] private float viewAngle = 6.5f;
    [Tooltip("Hauteur du point autour duquel la caméra tourne, en part de la hauteur de la voiture (antenne comprise). Plus grand = caméra plus haute.")]
    [Range(0.5f, 1.5f)]
    [SerializeField] private float pivotHeight = 0.85f;
    [Tooltip("Rapidité avec laquelle la caméra se replace derrière la voiture. Plus petit = plus de retard dans les virages.")]
    [SerializeField] private float rotationSmoothing = 4f;
    [Tooltip("Rapidité avec laquelle la caméra suit la hauteur de la voiture. Plus petit = les bosses se sentent moins.")]
    [SerializeField] private float heightSmoothing = 8f;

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

    [Header("Champ de vision")]
    [Tooltip("Champ de vision à l'arrêt.")]
    [SerializeField] private float restFov = 55f;
    [Tooltip("Degrés ajoutés à la vitesse maximale. La vue s'élargit en continu, de 0 km/h jusqu'à cette vitesse.")]
    [Range(0f, 15f)]
    [SerializeField] private float speedWidening = 11f;
    [Tooltip("Temps (secondes) que met la vue à suivre la vitesse. Plus grand = plus doux.")]
    [SerializeField] private float wideningTime = 0.9f;

    [Header("Drift")]
    [Tooltip("Pendant un drift, la caméra se tourne vers la trajectoire réelle de la voiture (0 = jamais, 1 = complètement).")]
    [Range(0f, 1f)]
    [SerializeField] private float driftFollowTrajectory = 0.6f;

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
    private float missing;                    // distance perdue à cause d'un mur
    private Camera cam;
    private Rigidbody carBody;
    private BoxCollider carBox;
    private Quaternion heading;
    private float fovVelocity;
    private float smoothHeight;               // hauteur de la voiture, lissée

    /// <summary>Écart choisi par le joueur avec la vue de derrière, en degrés : x à droite, y vers le bas.</summary>
    public Vector2 EcartRegard => new Vector2(lookYaw, lookPitch);
    /// <summary>Dernière fois que le joueur a tourné la caméra (Time.time).</summary>
    public float DernierRegard => lastLookTime;

    /// <summary>Recul et angle ajoutés par la vue éloignée (voir CamerasVehicule). 0 = vue normale.</summary>
    public float DistanceEnPlus { get; set; }
    public float AngleEnPlus { get; set; }

    /// <summary>Réactions à la conduite (voir CameraVitesse), en mètres et en degrés. La règle des murs s'applique après.</summary>
    public float ReculEnPlus { get; set; }
    public float HauteurEnPlus { get; set; }
    public float LacetEnPlus { get; set; }
    public float Roulis { get; set; }
    /// <summary>Vibration (voir VibrationVitesse), en degrés.</summary>
    public Vector2 Tremble { get; set; }
    /// <summary>Degrés ajoutés au champ de vision à la place de l'élargissement d'origine. null = celui d'origine.</summary>
    public float? ChampEnPlus { get; set; }

    /// <summary>Voiture actuellement suivie.</summary>
    public CarController Car => car;

    private void Awake()
    {
        cam = GetComponent<Camera>();
        lookBackAction = new InputAction("LookBack", InputActionType.Button);
        lookBackAction.AddBinding("<Keyboard>/leftCtrl");
        lookBackAction.AddBinding("<Keyboard>/rightCtrl");
        lookBackAction.AddBinding("<Keyboard>/c");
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
        smoothHeight = car.transform.position.y;
        fovVelocity = 0f;
        lookYaw = lookPitch = 0f;
        missing = 0f; // pas de mouvement de recul en montant dans la voiture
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

    private void LateUpdate()
    {
        if (carBody == null) return;

        float dt = Time.deltaTime;
        Vector3 up = Vector3.up;

        // Direction suivie : l'avant de la voiture, tourné vers la trajectoire pendant un drift
        Vector3 forward = car.transform.forward;
        Vector3 flatVelocity = Vector3.ProjectOnPlane(carBody.linearVelocity, up);
        if (flatVelocity.magnitude > 3f && car.ForwardSpeed > 0f)
            forward = Vector3.Slerp(forward, flatVelocity.normalized, car.DriftAmount * driftFollowTrajectory);
        heading = Quaternion.Slerp(heading, FlatRotation(forward), 1f - Mathf.Exp(-rotationSmoothing * dt));

        ReadLook(dt);

        // Vue arrière : la caméra passe instantanément devant la voiture, tournée vers l'arrière
        float yaw = IsLookingBack ? 180f : lookYaw;
        float pitch = IsLookingBack ? viewAngle : Mathf.Clamp(viewAngle + AngleEnPlus + lookPitch, minPitch, maxPitch);
        // La caméra tourne autour du toit, au milieu de la voiture (l'origine du modèle n'est pas toujours centrée)
        Vector3 center = carBox != null ? carBox.center : new Vector3(0f, 0.7f, 0f);
        Vector3 size = carBox != null ? carBox.size : new Vector3(1.8f, 1.4f, 4.4f);
        Vector3 pivot = car.transform.TransformPoint(new Vector3(center.x, 0f, center.z)) + up * ((center.y + size.y * 0.5f) * pivotHeight);

        // Les bosses et la suspension ne secouent pas la caméra ; jamais plus de 40 cm de retard (côtes, sauts)
        float carHeight = car.transform.position.y;
        smoothHeight = Mathf.Lerp(smoothHeight, carHeight, 1f - Mathf.Exp(-heightSmoothing * dt));
        smoothHeight = Mathf.Clamp(smoothHeight, carHeight - 0.4f, carHeight + 0.4f);
        pivot.y += smoothHeight - carHeight + HauteurEnPlus;

        Quaternion around = heading * Quaternion.Euler(Mathf.Max(pitch, LowestOrbit), yaw, 0f);
        float wanted = size.z * 0.5f + gapBehindCar + DistanceEnPlus + ReculEnPlus;
        Vector3 position = pivot - around * Vector3.forward * KeepOutOfWalls(pivot, around * Vector3.back, wanted, dt);
        transform.position = position;

        transform.rotation = heading * Quaternion.Euler(pitch + Tremble.y, yaw + LacetEnPlus + Tremble.x, Roulis);

        float speed = Mathf.Clamp01(car.SpeedKmh / car.MaxSpeedKmh);
        float champ = restFov + (ChampEnPlus ?? speedWidening * speed);
        cam.fieldOfView = Mathf.SmoothDamp(cam.fieldOfView, champ, ref fovVelocity, wideningTime, Mathf.Infinity, dt);
        // À l'arrêt, elle revient exactement au départ
        if (Mathf.Abs(cam.fieldOfView - champ) < 0.02f && Mathf.Abs(fovVelocity) < 0.05f) (cam.fieldOfView, fovVelocity) = (champ, 0f);
    }

    private void ReadLook(float dt)
    {
        Vector2 look = Vector2.zero;
        if (Cursor.lockState == CursorLockMode.Locked && !CommandesTelephone.PrendLaSouris) // téléphone ouvert : la souris bouge le doigt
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
        missing = Mathf.Max(wanted - allowed, missing * Mathf.Exp(-distanceRecovery * dt));
        return wanted - missing;
    }

    private static Quaternion FlatRotation(Vector3 direction)
    {
        direction = Vector3.ProjectOnPlane(direction, Vector3.up);
        return direction.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(direction, Vector3.up) : Quaternion.identity;
    }
}
