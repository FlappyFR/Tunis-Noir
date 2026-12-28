using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Contrôleur de voiture simple basé sur des WheelColliders.
/// À placer sur l'objet racine de la voiture (celui qui porte le Rigidbody).
///
/// Commandes (clavier : positions physiques des touches, donc ZQSD sur AZERTY) :
///   Accélérer / reculer : Z / S, flèches haut / bas, gâchettes droite / gauche de la manette
///   Tourner             : Q / D, flèches gauche / droite, stick gauche
///   Frein à main        : Espace, bouton A (Xbox) / Croix (PlayStation)
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class CarController : MonoBehaviour
{
    [System.Serializable]
    public class Wheel
    {
        [Tooltip("Le WheelCollider de cette roue.")]
        public WheelCollider collider;

        [Tooltip("Le Transform de la roue visible (optionnel). Il suit le WheelCollider.")]
        public Transform mesh;

        [Tooltip("Étrier de frein visible (optionnel). Il suit la suspension et le braquage, mais ne tourne pas avec la roue.")]
        public Transform brakeMesh;

        [Tooltip("Cette roue tourne avec le volant (roues avant en général).")]
        public bool steer;

        [Tooltip("Cette roue reçoit la puissance du moteur.")]
        public bool motor;

        // Calculés au lancement : orientation de départ des meshes et centre réel de la roue,
        // pour que la roue tourne autour de son axe même si son pivot n'est pas parfaitement placé.
        [System.NonSerialized] public Quaternion meshRotationOffset;
        [System.NonSerialized] public Vector3 meshLocalCenter;
        [System.NonSerialized] public Quaternion brakeRotationOffset;
        [System.NonSerialized] public Vector3 brakeLocalCenter;
        [System.NonSerialized] public float baseSidewaysStiffness;
        // Dernières valeurs données au WheelCollider : on ne les réécrit que si elles changent
        [System.NonSerialized] public float appliedSprungMass = -1f;
        [System.NonSerialized] public float appliedSidewaysStiffness = -1f;
        // Dégâts de la roue (VehicleWheelDamage)
        [System.NonSerialized] public float baseForwardStiffness = 1f, grip = 1f, appliedGrip = 1f, adherence = 1f;
        [System.NonSerialized] public float steerOffset, appliedSteerOffset, visualTilt, drag;
    }

    [Header("Roues")]
    [SerializeField] private Wheel[] wheels = new Wheel[4];
    [Tooltip("Au lancement, place les WheelColliders au centre des roues visibles et ajuste le Box Collider à la carrosserie.")]
    [SerializeField] private bool fitCollidersToModel = true;

    [Header("Moteur")]
    [Tooltip("Vitesse maximale en marche avant, en km/h.")]
    [SerializeField] private float maxSpeedKmh = 110f;
    [Tooltip("Temps pour passer de 0 à 100 km/h, en secondes (sur sol plat, sans patinage). " +
             "Si la vitesse max est sous 100 km/h : temps pour atteindre 90 % de la vitesse max.")]
    [SerializeField] private float zeroTo100Time = 8f;
    [Tooltip("Vitesse maximale en marche arrière, en km/h.")]
    [SerializeField] private float reverseMaxSpeedKmh = 30f;

    [Header("Freins")]
    [SerializeField] private float brakeTorque = 3000f;
    [SerializeField] private float handbrakeTorque = 5000f;

    [Header("Conducteur")]
    [Tooltip("Coché : la voiture se conduit dès le lancement, sans avoir à monter dedans (pratique pour la tester seule). " +
             "Décoché : il faut monter dedans avec E.")]
    [SerializeField] private bool driverAtStart = false;
    [Tooltip("Freinage quand personne ne conduit, en proportion du frein normal (la voiture s'arrête et reste garée).")]
    [Range(0f, 1f)]
    [SerializeField] private float noDriverBrake = 0.6f;

    [Header("Ralentissement (pied levé)")]
    [Tooltip("Frein moteur : décélération quand on lâche l'accélérateur, en m/s², à vitesse max. " +
             "Il agit sur les roues motrices et diminue à basse vitesse (moteur à bas régime).")]
    [SerializeField] private float engineBraking = 1.2f;
    // Ces deux résistances ne s'appliquent que pied levé : en accélération, elles sont déjà comprises
    // dans le calcul du moteur (sinon la vitesse max et le 0-100 réglés ne seraient plus respectés).
    [Tooltip("Résistance au roulement des pneus, en m/s² (identique à toutes les vitesses).")]
    [SerializeField] private float rollingResistance = 0.15f;
    [Tooltip("Résistance de l'air à vitesse max, en m/s². Elle augmente avec le carré de la vitesse.")]
    [SerializeField] private float airResistance = 0.8f;
    [Tooltip("Sous cette vitesse (km/h), pied levé, la voiture finit de s'arrêter et reste immobile, même en pente.")]
    [SerializeField] private float stopSpeedKmh = 3f;

    [Header("Drift (frein à main)")]
    [Tooltip("Vitesse minimale pour qu'un coup de frein à main fasse partir l'arrière, en km/h.")]
    [SerializeField] private float handbrakeSlideSpeedKmh = 25f;
    [Tooltip("Adhérence latérale des roues arrière tant que le frein à main est tiré (1 = normale).")]
    [Range(0.1f, 1f)]
    [SerializeField] private float handbrakeRearGrip = 0.45f;
    [Tooltip("Adhérence arrière minimale pendant la glisse, une fois le frein à main lâché. " +
             "Elle remonte vers 1 à mesure que la voiture se réaligne.")]
    [Range(0.1f, 1f)]
    [SerializeField] private float slidingRearGrip = 0.7f;
    [Tooltip("Vitesse de retour de l'adhérence, par seconde. Trop rapide = l'arrière « raccroche » d'un coup.")]
    [SerializeField] private float gripRecoveryRate = 1.5f;
    [Tooltip("Angle de glisse (en degrés) sous lequel la voiture est considérée comme réalignée.")]
    [SerializeField] private float slideEndAngle = 6f;

    [Header("Aide au contrôle de la glisse")]
    [Tooltip("Aide quand on contre-braque : la voiture se réaligne plus facilement (0 = aucune aide, physique pure).")]
    [Range(0f, 1f)]
    [SerializeField] private float counterSteerAssist = 0.5f;
    [Tooltip("Angle de glisse (en degrés) au-delà duquel l'anti tête-à-queue commence à agir.")]
    [SerializeField] private float spinProtectionAngle = 45f;
    [Tooltip("Force de l'anti tête-à-queue au-delà de cet angle (0 = aucune).")]
    [Range(0f, 1f)]
    [SerializeField] private float spinProtection = 0.6f;

    [Header("Direction")]
    [Tooltip("Angle de braquage max à l'arrêt, en degrés.")]
    [SerializeField] private float maxSteerAngle = 30f;
    [Tooltip("Angle de braquage à vitesse max : plus petit pour rester stable à haute vitesse.")]
    [SerializeField] private float steerAngleAtMaxSpeed = 10f;
    [Tooltip("Vitesse de rotation des roues avant, en degrés par seconde. Plus petit = plus doux.")]
    [SerializeField] private float steerSpeed = 60f;
    [Tooltip("Vitesse de retour des roues au centre quand on lâche la direction, en degrés par seconde.")]
    [SerializeField] private float steerReturnSpeed = 90f;

    [Header("Suspension")]
    [Tooltip("Débattement total de la suspension, en mètres.")]
    [SerializeField] private float suspensionDistance = 0.2f;
    [Tooltip("Fermeté, en oscillations par seconde (Hz). 1 = très souple, 1.5 = berline, 2.5 = sportive, 4+ = course.")]
    [SerializeField] private float suspensionFrequency = 1.5f;
    [Tooltip("Amortissement. 0.2 = rebondit longtemps, 0.5 = un petit rebond, 1 = aucun rebond.")]
    [Range(0.05f, 1.5f)]
    [SerializeField] private float suspensionDamping = 0.45f;
    [Tooltip("Position de repos dans le débattement : 0 = détendue à fond, 1 = comprimée à fond.")]
    [Range(0f, 1f)]
    [SerializeField] private float suspensionRestPosition = 0.5f;
    [Tooltip("Barre antiroulis avant, en newtons. Limite la prise de roulis dans les virages.")]
    [SerializeField] private float antiRollFront = 6000f;
    [Tooltip("Barre antiroulis arrière, en newtons. Plus forte qu'à l'avant = la voiture survire plus.")]
    [SerializeField] private float antiRollRear = 4000f;

    [Header("Stabilité")]
    [Tooltip("Déplace le centre de gravité par rapport au centre de la carrosserie. Y négatif = plus bas, plus stable.")]
    [SerializeField] private Vector3 centerOfMassOffset = new Vector3(0f, -0.5f, 0f);

    private Rigidbody rb;
    private float currentSteerAngle;
    private const float SteerOffsetRate = 20f; // degrés par seconde
    private float rearGrip = 1f;
    private Vector4 appliedSuspensionSettings = new Vector4(-1f, -1f, -1f, -1f);
    private bool driftActive;
    private WheelCollider frontLeft, frontRight, rearLeft, rearRight;   // pour les barres antiroulis
    private InputAction throttleAction;
    private InputAction steerAction;
    private InputAction handbrakeAction;

    // ------------------------------------------------------------------
    // Réglages modifiables depuis d'autres scripts (bonus de vitesse, améliorations, etc.)
    // Exemple : GetComponent<CarController>().MaxSpeedKmh = 150f;
    // ------------------------------------------------------------------

    /// <summary>Vitesse maximale en marche avant, en km/h.</summary>
    public float MaxSpeedKmh { get => maxSpeedKmh; set => maxSpeedKmh = Mathf.Max(1f, value); }

    /// <summary>Temps de 0 à 100 km/h en secondes. Plus petit = accélération plus forte.</summary>
    public float ZeroTo100Time { get => zeroTo100Time; set => zeroTo100Time = Mathf.Max(0.5f, value); }

    /// <summary>Vitesse maximale en marche arrière, en km/h.</summary>
    public float ReverseMaxSpeedKmh { get => reverseMaxSpeedKmh; set => reverseMaxSpeedKmh = Mathf.Max(1f, value); }

    // ------------------------------------------------------------------
    // État de la voiture, en lecture seule (utilisé par la caméra)
    // ------------------------------------------------------------------

    /// <summary>Vitesse vers l'avant en m/s (négative en marche arrière).</summary>
    public float ForwardSpeed => Vector3.Dot(rb.linearVelocity, transform.forward);

    /// <summary>Vitesse en km/h, toujours positive.</summary>
    public float SpeedKmh => rb.linearVelocity.magnitude * 3.6f;

    /// <summary>Angle entre la direction de la voiture et sa trajectoire, en degrés (signé).</summary>
    public float SlipAngle { get; private set; }

    /// <summary>Intensité du drift, de 0 (aucun) à 1 (glisse à 35° ou plus).</summary>
    public float DriftAmount { get; private set; }

    public bool IsDrifting => driftActive;

    /// <summary>Vrai quand le joueur conduit cette voiture. Sinon, elle ignore les touches et reste freinée.</summary>
    public bool HasDriver { get; set; }

    /// <summary>
    /// Vrai quand une IA conduit (TrafficCar). Elle passe ses commandes par SetAIInput ;
    /// si le joueur prend le volant (HasDriver), ce sont ses touches qui comptent.
    /// </summary>
    public bool AIControlled { get; set; }

    /// <summary>Moteur cassé (voiture détruite) : plus aucune puissance, seuls les freins et le volant répondent.</summary>
    public bool EngineBroken { get; set; }

    /// <summary>Moteur calé dans l'eau d'une inondation (voir EffetsMeteoConduite) : plus de puissance, mais la voiture n'est pas cassée et on peut y monter.</summary>
    public bool EngineStalled { get; set; }

    private float aiThrottle, aiSteer;
    private bool aiHandbrake;

    /// <summary>Commandes de l'IA : throttle -1..1 (négatif en roulant = freiner), steer -1..1.</summary>
    public void SetAIInput(float throttle, float steer, bool handbrake = false)
    {
        aiThrottle = Mathf.Clamp(throttle, -1f, 1f);
        aiSteer = Mathf.Clamp(steer, -1f, 1f);
        aiHandbrake = handbrake;
    }

    // ------------------------------------------------------------------
    // Dégâts des roues (réglés par VehicleWheelDamage)
    // ------------------------------------------------------------------

    /// <summary>Part du braquage encore disponible : 1 = direction en bon état.</summary>
    public float SteeringRange { get; set; } = 1f;
    public int WheelCount => wheels.Length;
    public WheelCollider GetWheelCollider(int i) => wheels[i] != null ? wheels[i].collider : null;
    public Transform GetWheelMesh(int i) => wheels[i] != null ? wheels[i].mesh : null;
    public bool IsSteerWheel(int i) => wheels[i] != null && wheels[i].steer;

    /// <summary>
    /// État d'une roue abîmée. steerOffset : décalage de braquage permanent (degrés) ; visualTilt : inclinaison de la roue visible
    /// (degrés, le WheelCollider reste droit) ; grip : adhérence (1 = normale) ; drag : freinage permanent (N·m).
    /// </summary>
    public void SetWheelDamage(int i, float steerOffset, float visualTilt, float grip, float drag)
    {
        var w = wheels[i];
        if (w == null || w.collider == null) return;
        w.steerOffset = steerOffset;
        w.visualTilt = visualTilt;
        w.grip = grip;
        w.drag = drag;
    }

    /// <summary>Adhérence donnée par la météo à une roue : 1 par temps sec. Seul EffetsMeteoConduite l'appelle.</summary>
    public void SetWheelAdherence(int i, float adherence) { if (wheels[i] != null) wheels[i].adherence = adherence; }

    /// <summary>Angle de braquage maximal (degrés) à la vitesse actuelle : steer = 1 donne cet angle.</summary>
    public float CurrentMaxSteerAngle =>
        SteeringRange * Mathf.Lerp(maxSteerAngle, steerAngleAtMaxSpeed, Mathf.Clamp01(Mathf.Abs(ForwardSpeed) / (maxSpeedKmh / 3.6f)));

    /// <summary>Accélération obtenue avec l'accélérateur à fond à cette vitesse (m/s), sur sol plat.</summary>
    public float MaxAccelerationAt(float speed)
    {
        float vmax = maxSpeedKmh / 3.6f;
        float targetSpeed = Mathf.Min(100f / 3.6f, 0.9f * vmax);
        float a0 = -vmax / Mathf.Max(0.5f, zeroTo100Time) * Mathf.Log(1f - targetSpeed / vmax);
        return Mathf.Max(0.1f, a0 * (1f - Mathf.Clamp01(Mathf.Abs(speed) / vmax)));
    }

    /// <summary>Décélération (m/s²) obtenue avec la pédale de frein à fond, limitée par l'adhérence.</summary>
    public float MaxBrakeDeceleration
    {
        get
        {
            int count = 0;
            float radius = 0f;
            foreach (var w in wheels)
            {
                if (w == null || w.collider == null) continue;
                count++;
                radius += w.collider.radius;
            }
            if (count == 0 || rb == null) return 8f;
            radius /= count;
            return Mathf.Clamp(brakeTorque * count / (radius * rb.mass), 1f, 8f);
        }
    }

    /// <summary>Distance entre essieux avant et arrière, en mètres.</summary>
    public float Wheelbase
    {
        get
        {
            float front = 0f, rear = 0f;
            int nf = 0, nr = 0;
            foreach (var w in wheels)
            {
                if (w == null || w.collider == null) continue;
                float z = transform.InverseTransformPoint(w.collider.transform.position).z;
                if (w.steer) { front += z; nf++; } else { rear += z; nr++; }
            }
            return nf > 0 && nr > 0 ? Mathf.Max(1f, front / nf - rear / nr) : 2.6f;
        }
    }

    public float ThrottleInput { get; private set; }
    public float SteerInput { get; private set; }
    public Rigidbody Body => rb;

    /// <summary>Vrai si une des roues roule actuellement sur un objet enfant de "root" (un corps au sol par exemple).</summary>
    public bool IsRunningOver(Transform root)
    {
        foreach (var w in wheels)
        {
            if (w == null || w.collider == null) continue;
            if (w.collider.GetGroundHit(out WheelHit hit) && hit.collider != null && hit.collider.transform.IsChildOf(root))
                return true;
        }
        return false;
    }

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();

        foreach (var w in wheels)
            if (w == null || w.collider == null)
                Debug.LogError($"{name} : une roue de CarController n'a pas de WheelCollider assigné.", this);

        ApplySuspensionGeometry();
        if (fitCollidersToModel)
            FitCollidersToModel();

        // Centre de gravité : centre de la carrosserie + décalage
        var box = GetComponent<BoxCollider>();
        if (box != null)
            rb.centerOfMass = box.center + centerOfMassOffset;
        else
        {
            rb.ResetCenterOfMass();
            rb.centerOfMass += centerOfMassOffset;
        }

        // Une forme de collision par pièce (boîte désactivée) : on garde l'inertie de la boîte,
        // pour que la conduite ne dépende pas de ces formes ni des pièces perdues en route
        if (box != null && !box.enabled)
        {
            Vector3 s = box.size, d = centerOfMassOffset;
            rb.inertiaTensorRotation = Quaternion.identity;
            rb.inertiaTensor = rb.mass * new Vector3(
                (s.y * s.y + s.z * s.z) / 12f + d.y * d.y + d.z * d.z,
                (s.x * s.x + s.z * s.z) / 12f + d.x * d.x + d.z * d.z,
                (s.x * s.x + s.y * s.y) / 12f + d.x * d.x + d.y * d.y);
        }

        foreach (var w in wheels)
            if (w != null && w.collider != null)
            {
                w.baseSidewaysStiffness = w.collider.sidewaysFriction.stiffness;
                w.baseForwardStiffness = w.collider.forwardFriction.stiffness;
            }

        RecordWheelVisuals();
        FindAntiRollPairs();
        CreateInputActions();

        HasDriver = driverAtStart;
        // Toute voiture peut accueillir le joueur : la portière est ajoutée automatiquement si elle manque
        if (!TryGetComponent<EnterableVehicle>(out _))
            gameObject.AddComponent<EnterableVehicle>();
        // Et toute voiture a des points de vie (chocs, balles)
        if (!TryGetComponent<VehicleDamage>(out _))
            gameObject.AddComponent<VehicleDamage>();
    }

    private void OnEnable()
    {
        throttleAction.Enable();
        steerAction.Enable();
        handbrakeAction.Enable();
    }

    private void OnDisable()
    {
        throttleAction.Disable();
        steerAction.Disable();
        handbrakeAction.Disable();
    }

    private void OnDestroy()
    {
        throttleAction.Dispose();
        steerAction.Dispose();
        handbrakeAction.Dispose();
    }

    // La physique se fait dans FixedUpdate
    // Pneu crevé : il freine la voiture au point de contact, et la tire de son côté. Ce n'est pas un brakeTorque :
    // avec le moteur, même un tout petit frein bloquerait la roue. Nul à l'arrêt, donc sans tremblement.
    private void ApplyWheelDrag(Wheel w)
    {
        if (!w.collider.GetGroundHit(out WheelHit hit)) return;
        Vector3 velocity = Vector3.ProjectOnPlane(rb.GetPointVelocity(hit.point), hit.normal);
        float force = w.drag / Mathf.Max(w.collider.radius, 0.05f);
        rb.AddForceAtPosition(-Vector3.ClampMagnitude(velocity, 1f) * force, hit.point);
    }

    // Téléphone ouvert sur son support : les flèches du clavier servent à l'écran, il conduit avec les lettres
    private static float ReadKeys(InputAction action, Key less, Key more)
    {
        float value = action.ReadValue<float>();
        if (!CommandesTelephone.Actif || Keyboard.current is not { } keys || !(keys.upArrowKey.isPressed || keys.downArrowKey.isPressed || keys.leftArrowKey.isPressed || keys.rightArrowKey.isPressed)) return value;
        if (action.activeControl != null && action.activeControl.device is Gamepad) return value;
        return (keys[more].isPressed ? 1f : 0f) - (keys[less].isPressed ? 1f : 0f);
    }

    private void FixedUpdate()
    {
        // Sans conducteur, les touches ne font rien (elles servent au personnage à pied)
        bool aiDriving = AIControlled && !HasDriver;
        float throttle = HasDriver ? ReadKeys(throttleAction, Key.S, Key.W) : aiDriving ? aiThrottle : 0f;
        float steer = HasDriver ? ReadKeys(steerAction, Key.A, Key.D) : aiDriving ? aiSteer : 0f;
        bool handbrake = HasDriver ? handbrakeAction.IsPressed() && !CommandesTelephone.Garde(handbrakeAction) : aiDriving && aiHandbrake;
        if ((EngineBroken || EngineStalled) && throttle > 0f && ForwardSpeed > -0.5f) throttle = 0f;           // plus de moteur : pas d'accélération
        if ((EngineBroken || EngineStalled) && throttle < 0f && ForwardSpeed < 0.5f) throttle = 0f;             // ni de marche arrière
        ThrottleInput = throttle;
        SteerInput = steer;

        float forwardSpeed = ForwardSpeed;
        float maxSpeed = maxSpeedKmh / 3.6f;
        float speedFactor = Mathf.Clamp01(Mathf.Abs(forwardSpeed) / maxSpeed);

        // On braque moins quand on va vite
        float targetSteerAngle = steer * SteeringRange * Mathf.Lerp(maxSteerAngle, steerAngleAtMaxSpeed, speedFactor);

        // Les roues avant tournent progressivement vers l'angle voulu au lieu d'y sauter d'un coup
        bool returningToCenter = Mathf.Abs(targetSteerAngle) < Mathf.Abs(currentSteerAngle);
        float speed = returningToCenter ? steerReturnSpeed : steerSpeed;
        currentSteerAngle = Mathf.MoveTowards(currentSteerAngle, targetSteerAngle, speed * Time.fixedDeltaTime);

        // Appuyer dans le sens opposé au mouvement = freiner (puis reculer une fois arrêté)
        bool braking = Mathf.Abs(forwardSpeed) > 0.5f
                       && Mathf.Abs(throttle) > 0.01f
                       && Mathf.Sign(throttle) != Mathf.Sign(forwardSpeed);

        // Puissance : la force diminue à l'approche de la vitesse max (en avant ou en arrière)
        bool reversing = throttle < 0f && !braking;
        float directionMaxSpeed = reversing ? reverseMaxSpeedKmh / 3.6f : maxSpeed;
        float powerFactor = 1f - Mathf.Clamp01(Mathf.Abs(forwardSpeed) / directionMaxSpeed);
        float wheelTorque = GetMotorTorquePerWheel();

        // Pied levé : frein moteur sur les roues motrices (plus fort à haut régime),
        // et immobilisation une fois presque arrêté pour ne pas rouler indéfiniment
        bool coasting = Mathf.Abs(throttle) < 0.05f;
        float engineBrakeTorque = coasting
            ? GetTorquePerMotorWheel(engineBraking * Mathf.Lerp(0.4f, 1f, speedFactor))
            : 0f;
        bool holdStopped = coasting && Mathf.Abs(forwardSpeed) < stopSpeedKmh / 3.6f;

        UpdateDrift(handbrake, throttle);

        foreach (var w in wheels)
        {
            if (w == null || w.collider == null) continue;

            // Roue tordue : elle garde un décalage, atteint en douceur pour ne pas secouer la voiture
            w.appliedSteerOffset = Mathf.MoveTowards(w.appliedSteerOffset, w.steerOffset, SteerOffsetRate * Time.fixedDeltaTime);
            float wheelAngle = (w.steer ? currentSteerAngle : 0f) + w.appliedSteerOffset;
            if (w.steer || wheelAngle != w.collider.steerAngle)
                w.collider.steerAngle = wheelAngle;

            float grip = w.grip * w.adherence; // la météo, une seule fois, à partir des valeurs d'origine
            if (w.motor)
                // Pneu crevé ou roue tordue : elle transmet moins de couple, sinon elle patinerait dans le vide
                w.collider.motorTorque = braking ? 0f : throttle * wheelTorque * powerFactor * grip;

            float stiffness = w.baseSidewaysStiffness * grip * (w.steer ? 1f : rearGrip);
            if (Mathf.Abs(stiffness - w.appliedSidewaysStiffness) > 1e-4f)
            {
                WheelFrictionCurve friction = w.collider.sidewaysFriction;
                friction.stiffness = stiffness;
                w.collider.sidewaysFriction = friction;
                w.appliedSidewaysStiffness = stiffness;
            }
            if (Mathf.Abs(grip - w.appliedGrip) > 1e-4f)
            {
                WheelFrictionCurve friction = w.collider.forwardFriction;
                friction.stiffness = w.baseForwardStiffness * grip;
                w.collider.forwardFriction = friction;
                w.appliedGrip = grip;
            }

            float brake = braking ? brakeTorque * Mathf.Abs(throttle) : 0f;
            if (w.motor) brake = Mathf.Max(brake, engineBrakeTorque);
            if (holdStopped) brake = Mathf.Max(brake, brakeTorque * 0.5f);
            if (!HasDriver && !aiDriving) brake = Mathf.Max(brake, brakeTorque * noDriverBrake);
            if (handbrake && !w.steer)                  // frein à main sur les roues non directrices (arrière)
                brake = handbrakeTorque;
            w.collider.brakeTorque = brake;
            if (w.drag > 0f) ApplyWheelDrag(w);
        }

        ApplySlideAssist(steer);
        if (coasting) ApplyRollingAndAirResistance(maxSpeed);
        UpdateSuspensionSprings();
        ApplyAntiRoll(frontLeft, frontRight, antiRollFront);
        ApplyAntiRoll(rearLeft, rearRight, antiRollRear);
    }

    // Les roues visibles suivent la position et la rotation calculées par les WheelColliders
    private void LateUpdate()
    {
        foreach (var w in wheels)
        {
            if (w == null || w.collider == null) continue;

            w.collider.GetWorldPose(out Vector3 position, out Quaternion rotation);
            // Roue tordue : seule l'image penche, le WheelCollider reste droit
            Quaternion tilt = w.visualTilt != 0f ? Quaternion.AngleAxis(w.visualTilt, w.collider.transform.forward) : Quaternion.identity;

            // L'étrier d'abord : sur certains modèles la roue est son enfant, et le placer après la décalerait
            if (w.brakeMesh != null)
                PlaceAroundWheelCenter(w.brakeMesh,
                    tilt * w.collider.transform.rotation * Quaternion.Euler(0f, w.collider.steerAngle, 0f) * w.brakeRotationOffset,
                    w.brakeLocalCenter, position);

            if (w.mesh != null)
                PlaceAroundWheelCenter(w.mesh, tilt * rotation * w.meshRotationOffset, w.meshLocalCenter, position);
        }
    }

    // ------------------------------------------------------------------
    // Moteur
    // ------------------------------------------------------------------

    // Couple par roue motrice pour obtenir le 0-100 km/h demandé.
    // La force baisse linéairement avec la vitesse : v(t) = vmax × (1 - e^(-a0·t / vmax)),
    // donc l'accélération au démarrage doit être a0 = -vmax / t × ln(1 - v / vmax).
    private float GetMotorTorquePerWheel()
    {
        float vmax = maxSpeedKmh / 3.6f;
        float targetSpeed = Mathf.Min(100f / 3.6f, 0.9f * vmax);
        float a0 = -vmax / Mathf.Max(0.5f, zeroTo100Time) * Mathf.Log(1f - targetSpeed / vmax);
        return GetTorquePerMotorWheel(a0);
    }

    // Couple à appliquer sur chaque roue motrice pour accélérer (ou freiner) la voiture de "acceleration" m/s²
    private float GetTorquePerMotorWheel(float acceleration)
    {
        int motorCount = 0;
        float radius = 0f;
        foreach (var w in wheels)
        {
            if (w == null || w.collider == null || !w.motor) continue;
            motorCount++;
            radius += w.collider.radius;
        }
        if (motorCount == 0) return 0f;
        radius /= motorCount;

        // Force totale = masse × accélération, répartie sur les roues motrices ; couple = force × rayon
        return rb.mass * acceleration * radius / motorCount;
    }

    // Résistance des pneus (constante) et de l'air (proportionnelle au carré de la vitesse), pied levé
    private void ApplyRollingAndAirResistance(float maxSpeed)
    {
        Vector3 velocity = rb.linearVelocity;
        float speed = velocity.magnitude;
        if (speed < 0.01f) return;

        float relative = speed / maxSpeed;
        float deceleration = airResistance * relative * relative;
        if (IsAnyWheelGrounded()) deceleration += rollingResistance;

        // Ne jamais freiner plus que la vitesse restante (sinon la voiture repartirait en arrière)
        deceleration = Mathf.Min(deceleration, speed / Time.fixedDeltaTime);
        rb.AddForce(-velocity / speed * deceleration, ForceMode.Acceleration);
    }

    private bool IsAnyWheelGrounded()
    {
        foreach (var w in wheels)
            if (w != null && w.collider != null && w.collider.isGrounded)
                return true;
        return false;
    }

    // ------------------------------------------------------------------
    // Drift
    // ------------------------------------------------------------------

    // Repère quand l'arrière glisse et règle son adhérence.
    // Signe des angles : SlipAngle > 0 quand la trajectoire part à droite du nez de la voiture.
    private void UpdateDrift(bool handbrake, float throttle)
    {
        Vector3 flatVelocity = Vector3.ProjectOnPlane(rb.linearVelocity, transform.up);
        float speed = flatVelocity.magnitude;
        bool movingForward = speed > 3f && Vector3.Dot(flatVelocity, transform.forward) > 0f;
        SlipAngle = speed > 3f ? Vector3.SignedAngle(transform.forward, flatVelocity, transform.up) : 0f;
        float absSlip = Mathf.Abs(SlipAngle);
        if (absSlip > 90f) absSlip = 180f - absSlip;      // en marche arrière, on mesure par rapport à l'arrière

        // Le frein à main fait partir l'arrière ; la glisse dure tant que la voiture n'est pas réalignée
        if (handbrake && movingForward && speed * 3.6f >= handbrakeSlideSpeedKmh)
            driftActive = true;
        if (driftActive && (!movingForward || (!handbrake && absSlip < slideEndAngle)))
            driftActive = false;

        // Adhérence arrière visée :
        //  - frein à main tiré : faible, l'arrière décroche ;
        //  - frein à main lâché : plus l'angle est grand, moins l'arrière accroche (la glisse se tient
        //    à l'accélérateur), et l'adhérence revient à mesure que la voiture se réaligne.
        //    Elle revient progressivement pour éviter que l'arrière raccroche d'un coup et fasse partir la voiture de l'autre côté.
        float targetGrip = 1f;
        if (driftActive)
            targetGrip = handbrake ? handbrakeRearGrip
                                   : Mathf.Lerp(1f, slidingRearGrip, Mathf.Clamp01(absSlip / 30f));
        float rate = targetGrip < rearGrip ? 4f : gripRecoveryRate;
        rearGrip = Mathf.MoveTowards(rearGrip, targetGrip, rate * Time.fixedDeltaTime);

        DriftAmount = driftActive ? Mathf.Clamp01((absSlip - 5f) / 30f) : 0f;
    }

    // Aide discrète pendant une glisse : n'ajoute aucune vitesse, agit seulement sur la rotation de la voiture.
    //  - Contre-braquer (tourner les roues du côté où part la voiture) aide à la réaligner.
    //  - Au-delà d'un certain angle, un anti tête-à-queue freine la rotation.
    private void ApplySlideAssist(float steer)
    {
        if (!driftActive) return;

        float absSlip = Mathf.Abs(SlipAngle);
        if (absSlip < 3f || absSlip > 90f) return;

        Vector3 up = transform.up;
        float side = Mathf.Sign(SlipAngle);                  // côté vers lequel il faut tourner pour se réaligner
        float yawRate = Vector3.Dot(rb.angularVelocity, up); // rad/s, positif = vers la droite
        float torque = 0f;

        // Contre-braquage : steer du même signe que la glisse
        float counterSteer = Mathf.Max(0f, steer * side);
        torque += side * counterSteer * counterSteerAssist * 4f * Mathf.Clamp01(absSlip / 20f);

        // Anti tête-à-queue : au-delà de l'angle limite, ramène le nez et freine la rotation qui aggrave la glisse
        if (absSlip > spinProtectionAngle)
        {
            float excess = Mathf.Clamp01((absSlip - spinProtectionAngle) / 20f);
            torque += side * excess * spinProtection * 6f;
            if (yawRate * side < 0f)
                torque -= yawRate * excess * spinProtection * 4f;
        }

        if (torque != 0f)
            rb.AddTorque(up * torque, ForceMode.Acceleration);
    }

    // ------------------------------------------------------------------
    // Suspension
    // ------------------------------------------------------------------

    private void ApplySuspensionGeometry()
    {
        foreach (var w in wheels)
        {
            if (w == null || w.collider == null) continue;
            w.collider.suspensionDistance = suspensionDistance;
            JointSpring spring = w.collider.suspensionSpring;
            spring.targetPosition = suspensionRestPosition;
            w.collider.suspensionSpring = spring;
        }
    }

    // Raideur et amortissement calculés à partir de la masse portée par chaque roue :
    // la fréquence et l'amortissement restent les mêmes quelle que soit la masse de la voiture.
    private void UpdateSuspensionSprings()
    {
        int count = 0;
        foreach (var w in wheels) if (w != null && w.collider != null) count++;
        if (count == 0) return;

        // Réglages modifiés (dans l'Inspector pendant le jeu par exemple) : on réapplique tout
        var settings = new Vector4(suspensionFrequency, suspensionDamping, suspensionRestPosition, suspensionDistance);
        bool settingsChanged = settings != appliedSuspensionSettings;
        appliedSuspensionSettings = settings;

        foreach (var w in wheels)
        {
            if (w == null || w.collider == null) continue;
            var wc = w.collider;
            float sprungMass = wc.sprungMass > 0f ? wc.sprungMass : rb.mass / count;
            // Rien n'a changé depuis la dernière fois : inutile de réécrire le ressort (coûteux à chaque pas de physique)
            if (!settingsChanged && Mathf.Abs(sprungMass - w.appliedSprungMass) <= 0.001f * sprungMass) continue;
            w.appliedSprungMass = sprungMass;
            float omega = 2f * Mathf.PI * suspensionFrequency;

            JointSpring spring = wc.suspensionSpring;
            spring.spring = sprungMass * omega * omega;
            spring.damper = 2f * suspensionDamping * Mathf.Sqrt(spring.spring * sprungMass);
            spring.targetPosition = suspensionRestPosition;
            wc.suspensionSpring = spring;
            wc.suspensionDistance = suspensionDistance;
        }
    }

    // Barre antiroulis : quand une roue s'enfonce plus que l'autre sur le même essieu,
    // on pousse la carrosserie vers le haut du côté comprimé et vers le bas de l'autre.
    private void ApplyAntiRoll(WheelCollider left, WheelCollider right, float stiffness)
    {
        if (left == null || right == null || stiffness <= 0f) return;

        bool leftGrounded = TryGetSuspensionTravel(left, out float leftTravel);
        bool rightGrounded = TryGetSuspensionTravel(right, out float rightTravel);
        float force = (leftTravel - rightTravel) * stiffness;

        if (leftGrounded)
            rb.AddForceAtPosition(left.transform.up * -force, left.transform.position);
        if (rightGrounded)
            rb.AddForceAtPosition(right.transform.up * force, right.transform.position);
    }

    // 0 = suspension comprimée à fond, 1 = détendue à fond (ou roue en l'air)
    private static bool TryGetSuspensionTravel(WheelCollider wc, out float travel)
    {
        travel = 1f;
        if (!wc.GetGroundHit(out WheelHit hit)) return false;
        float hitHeight = wc.transform.InverseTransformPoint(hit.point).y - wc.center.y;
        travel = Mathf.Clamp01((-hitHeight - wc.radius) / wc.suspensionDistance);
        return true;
    }

    private void FindAntiRollPairs()
    {
        foreach (var w in wheels)
        {
            if (w == null || w.collider == null) continue;
            float x = transform.InverseTransformPoint(w.collider.transform.position).x;
            if (w.steer)
            {
                if (x < 0f && (frontLeft == null || x < LocalX(frontLeft))) frontLeft = w.collider;
                if (x > 0f && (frontRight == null || x > LocalX(frontRight))) frontRight = w.collider;
            }
            else
            {
                if (x < 0f && (rearLeft == null || x < LocalX(rearLeft))) rearLeft = w.collider;
                if (x > 0f && (rearRight == null || x > LocalX(rearRight))) rearRight = w.collider;
            }
        }
    }

    private float LocalX(WheelCollider wc) => transform.InverseTransformPoint(wc.transform.position).x;

    // ------------------------------------------------------------------
    // Alignement sur le modèle 3D
    // ------------------------------------------------------------------

    // Place chaque WheelCollider au centre réel de sa roue visible, et le Box Collider sur la carrosserie
    private void FitCollidersToModel()
    {
        var wheelVisuals = new List<Transform>();
        float wheelCenterY = float.MinValue;
        float frontZ = 0f, rearZ = 0f;
        int frontCount = 0, rearCount = 0;

        foreach (var w in wheels)
        {
            if (w == null || w.mesh == null) continue;
            wheelVisuals.Add(w.mesh);
            if (w.brakeMesh != null) wheelVisuals.Add(w.brakeMesh);
            if (!TryGetWorldBounds(w.mesh, out Bounds wb))
            {
                Debug.LogWarning($"{w.mesh.name} ne contient aucun mesh visible : roue ignorée.", w.mesh);
                continue;
            }

            Vector3 center = wb.center;   // une roue est symétrique : le centre de sa boîte est son axe
            Vector3 localCenter = transform.InverseTransformPoint(center);
            wheelCenterY = Mathf.Max(wheelCenterY, localCenter.y);
            if (w.steer) { frontZ += localCenter.z; frontCount++; }
            else         { rearZ += localCenter.z;  rearCount++; }

            if (w.collider != null)
            {
                var wc = w.collider;
                wc.radius = wb.extents.y;
                // Au repos, la roue est descendue de (1 - targetPosition) × suspensionDistance sous le collider
                float drop = wc.suspensionDistance * (1f - wc.suspensionSpring.targetPosition);
                wc.transform.SetPositionAndRotation(
                    center + transform.up * drop - transform.rotation * wc.center,
                    transform.rotation);
            }
        }

        // Box Collider = carrosserie sans les roues, au-dessus de l'axe des roues
        var box = GetComponent<BoxCollider>();
        if (box != null && TryGetLocalBounds(transform, wheelVisuals, out Bounds body))
        {
            float bottom = wheelCenterY > float.MinValue ? Mathf.Max(body.min.y, wheelCenterY) : body.min.y;
            Vector3 min = new Vector3(body.min.x, bottom, body.min.z);
            box.center = (min + body.max) / 2f;
            box.size = body.max - min;
        }

        if (frontCount > 0 && rearCount > 0 && frontZ / frontCount < rearZ / rearCount)
            Debug.LogWarning("Les roues directrices sont à l'arrière : le modèle est tourné dans le mauvais sens. " +
                             "Ajoutez 180 à la rotation Y du modèle.", this);
    }

    // Mémorise, pour chaque roue visible, son orientation de départ et la position de son centre réel
    private void RecordWheelVisuals()
    {
        foreach (var w in wheels)
        {
            if (w == null || w.collider == null) continue;

            Vector3 center = w.mesh != null && TryGetWorldBounds(w.mesh, out Bounds b) ? b.center
                           : w.mesh != null ? w.mesh.position
                           : w.collider.transform.position;
            Quaternion restRotation = w.collider.transform.rotation;

            if (w.mesh != null)
            {
                w.meshRotationOffset = Quaternion.Inverse(restRotation) * w.mesh.rotation;
                w.meshLocalCenter = w.mesh.InverseTransformPoint(center);
            }
            if (w.brakeMesh != null)
            {
                w.brakeRotationOffset = Quaternion.Inverse(restRotation) * w.brakeMesh.rotation;
                w.brakeLocalCenter = w.brakeMesh.InverseTransformPoint(center);
            }
        }
    }

    // Oriente "t", puis le déplace pour que le centre de la roue tombe exactement sur la position du WheelCollider
    private static void PlaceAroundWheelCenter(Transform t, Quaternion rotation, Vector3 localCenter, Vector3 wheelPosition)
    {
        t.rotation = rotation;
        t.position += wheelPosition - t.TransformPoint(localCenter);
    }

    private static bool TryGetWorldBounds(Transform root, out Bounds bounds)
    {
        bounds = default;
        bool found = false;
        foreach (var r in root.GetComponentsInChildren<Renderer>())
        {
            if (!found) { bounds = r.bounds; found = true; }
            else bounds.Encapsulate(r.bounds);
        }
        return found;
    }

    // Boîte englobante des meshes, exprimée dans le repère de "space", en ignorant ceux sous "exclude"
    private bool TryGetLocalBounds(Transform space, List<Transform> exclude, out Bounds bounds)
    {
        bounds = default;
        bool found = false;
        foreach (var r in GetComponentsInChildren<Renderer>())
        {
            if (exclude != null && exclude.Exists(e => r.transform.IsChildOf(e))) continue;
            Bounds lb = r.localBounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = lb.center + Vector3.Scale(lb.extents,
                    new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 p = space.InverseTransformPoint(r.transform.TransformPoint(corner));
                if (!found) { bounds = new Bounds(p, Vector3.zero); found = true; }
                else bounds.Encapsulate(p);
            }
        }
        return found;
    }

    // ------------------------------------------------------------------
    // Commandes
    // ------------------------------------------------------------------

    private void CreateInputActions()
    {
        // Accélérateur : -1 (reculer) à +1 (avancer)
        throttleAction = new InputAction("Throttle", InputActionType.Value);
        throttleAction.AddCompositeBinding("1DAxis")
            .With("Negative", "<Keyboard>/s")
            .With("Positive", "<Keyboard>/w");          // "w" = touche Z sur un clavier AZERTY
        throttleAction.AddCompositeBinding("1DAxis")
            .With("Negative", "<Keyboard>/downArrow")
            .With("Positive", "<Keyboard>/upArrow");
        throttleAction.AddCompositeBinding("1DAxis")
            .With("Negative", "<Gamepad>/leftTrigger")
            .With("Positive", "<Gamepad>/rightTrigger");

        // Direction : -1 (gauche) à +1 (droite)
        steerAction = new InputAction("Steer", InputActionType.Value);
        steerAction.AddCompositeBinding("1DAxis")
            .With("Negative", "<Keyboard>/a")           // "a" = touche Q sur un clavier AZERTY
            .With("Positive", "<Keyboard>/d");
        steerAction.AddCompositeBinding("1DAxis")
            .With("Negative", "<Keyboard>/leftArrow")
            .With("Positive", "<Keyboard>/rightArrow");
        steerAction.AddBinding("<Gamepad>/leftStick/x");

        handbrakeAction = new InputAction("Handbrake", InputActionType.Button);
        handbrakeAction.AddBinding("<Keyboard>/space");
        handbrakeAction.AddBinding("<Gamepad>/buttonSouth");
    }

#if UNITY_EDITOR
    // ------------------------------------------------------------------
    // Outil d'éditeur : Inspector → menu ⋮ du composant → "Aligner la voiture sur le modèle".
    // Fait le même alignement qu'au lancement, mais l'enregistre dans la scène.
    // ------------------------------------------------------------------
    [ContextMenu("Aligner la voiture sur le modèle")]
    private void AlignToModel()
    {
        var allTransforms = GetComponentsInChildren<Transform>(true);
        UnityEditor.Undo.RegisterCompleteObjectUndo(allTransforms, "Aligner la voiture");
        foreach (var w in wheels)
            if (w != null && w.collider != null)
                UnityEditor.Undo.RecordObject(w.collider, "Aligner la voiture");
        var box = GetComponent<BoxCollider>();
        if (box != null) UnityEditor.Undo.RecordObject(box, "Aligner la voiture");

        // Centrer l'objet racine sur le modèle (la voiture ne bouge pas, seul son point d'origine se déplace)
        if (TryGetLocalBounds(transform, null, out Bounds carBounds))
        {
            Vector3 delta = transform.TransformVector(new Vector3(carBounds.center.x, 0f, carBounds.center.z));
            var children = new List<Transform>();
            foreach (Transform child in transform) children.Add(child);
            transform.position += delta;
            foreach (var child in children) child.position -= delta;
        }

        // Placer chaque pivot au centre réel de sa roue
        foreach (var w in wheels)
        {
            if (w == null || w.mesh == null || !TryGetWorldBounds(w.mesh, out Bounds wb)) continue;
            MovePivotKeepingChildren(w.mesh, wb.center);
            if (w.brakeMesh != null) MovePivotKeepingChildren(w.brakeMesh, wb.center);
        }

        ApplySuspensionGeometry();
        FitCollidersToModel();
        Debug.Log("Voiture alignée sur le modèle.", this);
    }

    private void MovePivotKeepingChildren(Transform pivot, Vector3 worldPosition)
    {
        var children = new List<(Transform t, Vector3 pos, Quaternion rot)>();
        foreach (Transform child in pivot) children.Add((child, child.position, child.rotation));
        pivot.SetPositionAndRotation(worldPosition, transform.rotation);
        foreach (var c in children) c.t.SetPositionAndRotation(c.pos, c.rot);
    }
#endif
}
