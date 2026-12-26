using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Déplacements d'un personnage à la 3e personne : marche, course, sprint et position accroupie.
/// Basé sur un CharacterController (pas de Rigidbody).
///
/// À placer sur un objet vide "Player" dont le modèle 3D est un enfant, pieds à la position (0, 0, 0).
/// Les déplacements sont relatifs à la caméra (voir ThirdPersonCamera).
///
/// Commandes (clavier : positions physiques des touches, donc ZQSD sur AZERTY) :
///   Se déplacer : Z Q S D, flèches, stick gauche (le stick à moitié = marche lente)
///   Courir      : Maj gauche (maintenir), clic du stick gauche (reste actif jusqu'à l'arrêt)
///   Sprinter    : Maj gauche deux fois de suite (et maintenir), deuxième clic du stick gauche
///   S'accroupir : C ou Ctrl gauche, bouton B (Xbox) / Rond (PlayStation)
///
/// Animations (optionnel) : si un Animator est trouvé, ces paramètres lui sont envoyés
/// quand ils existent dans son Animator Controller :
///   Speed    (Float) : vitesse horizontale en m/s
///   Crouch   (Bool)  : accroupi
///   Grounded (Bool)  : au sol
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class ThirdPersonController : MonoBehaviour
{
    [Header("Références")]
    [Tooltip("Caméra qui définit l'avant / l'arrière. Vide = Main Camera.")]
    [SerializeField] private Transform cameraTransform;
    [Tooltip("Animator du modèle (optionnel). Vide = cherché automatiquement dans les enfants.")]
    [SerializeField] private Animator animator;

    [Header("Vitesses (m/s)")]
    [SerializeField] private float walkSpeed = 1.8f;
    [SerializeField] private float runSpeed = 5.5f;
    [Tooltip("Sprint (Maj gauche deux fois de suite). L'arme est alors baissée et on ne peut pas tirer.")]
    [SerializeField] private float sprintSpeed = 6.8f;
    [Tooltip("Temps maximal entre les deux appuis sur Maj gauche pour sprinter, en secondes.")]
    [SerializeField] private float sprintDoubleTapTime = 0.35f;
    [SerializeField] private float crouchSpeed = 1.1f;
    [Tooltip("Accélération au démarrage, en m/s². Plus grand = démarre plus sec. " +
             "10 = la marche est atteinte en 0,2 s, la course en un peu plus d'une demi-seconde.")]
    [SerializeField] private float startAcceleration = 10f;
    [Tooltip("Décélération à l'arrêt, en m/s². Plus grand = s'arrête plus net, moins de glisse. " +
             "24 = arrêt en moins d'un quart de seconde, même en courant.")]
    [SerializeField] private float stopDeceleration = 24f;
    [Tooltip("Temps pour se tourner dans la direction du déplacement, en secondes.")]
    [SerializeField] private float turnSmoothTime = 0.08f;
    [Tooltip("Écart d'angle (en degrés) à partir duquel le personnage s'arrête presque pour se retourner, " +
             "au lieu de décrire un grand arc. Le ralentissement commence à 30°.")]
    [Range(60f, 180f)]
    [SerializeField] private float sharpTurnAngle = 150f;

    [Header("Accroupi")]
    [Tooltip("Coché : une pression pour s'accroupir, une autre pour se relever. Décoché : maintenir la touche.")]
    [SerializeField] private bool crouchToggle = true;
    [Tooltip("Hauteur de la capsule debout, en mètres (remplace celle du CharacterController).")]
    [SerializeField] private float standingHeight = 1.8f;
    [Tooltip("Hauteur de la capsule accroupi, en mètres.")]
    [SerializeField] private float crouchHeight = 1.15f;
    [Tooltip("Vitesse de changement de hauteur, en mètres par seconde.")]
    [SerializeField] private float crouchTransitionSpeed = 4f;
    [Tooltip("Couches qui empêchent de se relever (un plafond bas par exemple).")]
    [SerializeField] private LayerMask ceilingLayers = ~0;

    [Header("Gravité")]
    [SerializeField] private float gravity = -20f;
    [Tooltip("Vitesse de chute maximale, en m/s.")]
    [SerializeField] private float maxFallSpeed = 50f;

    [Header("Animation")]
    [Tooltip("Lissage du paramètre Speed envoyé à l'Animator, en secondes.")]
    [SerializeField] private float animatorSpeedDamping = 0.1f;

    // --- État lisible par les autres scripts (caméra, animations, sons...) ---
    public float CurrentSpeed => new Vector3(velocity.x, 0f, velocity.z).magnitude;
    /// <summary>Vrai en course, et aussi en sprint.</summary>
    public bool IsRunning { get; private set; }
    public bool IsSprinting { get; private set; }
    public bool IsCrouching { get; private set; }
    public bool IsGrounded => controller.isGrounded;
    /// <summary>Hauteur actuelle de la capsule (change pendant la transition accroupi / debout).</summary>
    public float CurrentHeight => controller.height;
    public float RunSpeed => runSpeed;
    public float StandingHeight => standingHeight;
    /// <summary>Mis à vrai par CommandesArmes quand l'arme est levée : le corps suit la caméra et on se déplace en pas chassés.</summary>
    public bool FaceALaCamera { get; set; }
    /// <summary>Un tir vient de partir : même en courant vers l'arrière, le corps reste tourné vers la cible.</summary>
    public bool TirRecent { get; set; }
    /// <summary>Vitesse en proportion de la normale (l'arme en main ralentit). 1 = sans arme.</summary>
    public float MultiplicateurVitesse { get; set; } = 1f;
    /// <summary>Ignore la touche accroupi (le bouton B annule la roue des armes quand elle est ouverte).</summary>
    public bool AccroupiBloque { get; set; }
    /// <summary>Direction du déplacement voulu (longueur 0 à l'arrêt).</summary>
    public Vector3 DirectionDeplacement { get; private set; }

    /// <summary>Si renseigné, la caméra suit ce point au lieu du personnage (le corps au sol pendant un ragdoll).</summary>
    public System.Func<Vector3> CameraFollowOverride { get; set; }
    /// <summary>Point suivi par la caméra.</summary>
    public Vector3 CameraFollowPoint => CameraFollowOverride != null ? CameraFollowOverride() : transform.position;
    public Animator Animator => animator;
    public float Radius => controller != null ? controller.radius : GetComponent<CharacterController>().radius;

    private static readonly int SpeedHash = Animator.StringToHash("Speed");
    private static readonly int SensMarcheHash = Animator.StringToHash("SensMarche");
    private static readonly RaycastHit[] ceilingHits = new RaycastHit[16];
    private static readonly int CrouchHash = Animator.StringToHash("Crouch");
    private static readonly int GroundedHash = Animator.StringToHash("Grounded");

    private CharacterController controller;
    private Vector3 velocity;            // horizontale (x, z) + verticale (y)
    private float turnVelocity;
    private float currentSpeed;          // vitesse vers l'avant du personnage, en m/s
    private Vector3 aimMoveDirection;    // direction des pas chassés en visant
    private bool runLatched;             // course activée au clic du stick, jusqu'à l'arrêt
    private bool sprintLatched;          // sprint demandé (deux appuis), jusqu'à ce qu'on relâche ou qu'on s'arrête
    private float lastRunTap = float.NegativeInfinity;
    private bool crouchWanted;
    private bool hitWall;
    private Vector3 wallNormal;
    private Transform modelTransform;
    private Vector3 modelLocalPosition;
    private Quaternion modelLocalRotation;

    private InputAction moveAction;
    private InputAction runHoldAction;
    private InputAction runToggleAction;
    private InputAction crouchAction;

    private RuntimeAnimatorController knownAnimatorController;
    private readonly HashSet<int> animatorParameters = new HashSet<int>();

    private void Reset()
    {
        var cc = GetComponent<CharacterController>();
        cc.radius = 0.3f;
        cc.skinWidth = 0.03f;
        cc.stepOffset = 0.35f;
        cc.slopeLimit = 50f;
    }

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        // Avec la valeur par défaut (0.001), les petits pas sont ignorés quand le jeu tourne à beaucoup d'images par seconde
        controller.minMoveDistance = 0f;
        SetCapsuleHeight(standingHeight);

        if (animator == null) animator = GetComponentInChildren<Animator>();
        // Le joueur peut être renversé par les voitures (ragdoll) : ajouté automatiquement
        if (!TryGetComponent<PlayerRagdoll>(out _)) gameObject.AddComponent<PlayerRagdoll>();
        // Le script déplace le personnage lui-même : les animations ne doivent jamais le faire bouger
        if (animator != null)
        {
            animator.applyRootMotion = false;
            if (!animator.TryGetComponent<RootMotionBlocker>(out _))
                animator.gameObject.AddComponent<RootMotionBlocker>();

            // Le modèle (enfant) doit rester collé à la capsule : on retient sa place pour la lui imposer
            if (animator.transform != transform && animator.transform.IsChildOf(transform))
            {
                modelTransform = animator.transform;
                modelLocalPosition = modelTransform.localPosition;
                modelLocalRotation = modelTransform.localRotation;
            }
        }

        CreateInputActions();
    }

    private void Start()
    {
        // Erreur fréquente : le script mis à la fois sur le Player et sur son modèle. Les deux déplacements
        // s'additionnent et le modèle part loin de la capsule (et de la caméra). On garde seulement celui du haut.
        if (GetComponentsInParent<ThirdPersonController>(true).Length > 1)
        {
            Debug.LogError($"ThirdPersonController : il y a aussi un ThirdPersonController sur un parent de « {name} ». " +
                           "Il ne doit y en avoir qu'un, sur l'objet Player. Celui-ci est désactivé : retire-le.", this);
            enabled = false;
            if (TryGetComponent<CharacterController>(out var extra)) extra.enabled = false;
            return;
        }

        if (cameraTransform == null)
        {
            // Priorité à la caméra 3e personne : c'est elle qui tourne autour du personnage
            var thirdPersonCamera = FindAnyObjectByType<ThirdPersonCamera>();
            if (thirdPersonCamera != null)
                cameraTransform = thirdPersonCamera.transform;
            else if (Camera.main != null)
                cameraTransform = Camera.main.transform;
        }

        var tpc = cameraTransform != null ? cameraTransform.GetComponent<ThirdPersonCamera>() : null;
        if (tpc == null || !tpc.isActiveAndEnabled)
            Debug.LogWarning("ThirdPersonController : la caméra utilisée n'a pas de ThirdPersonCamera actif. " +
                             "Les touches iront toujours dans la même direction. Ajoute ThirdPersonCamera sur la caméra " +
                             "(et désactive CarCamera) pour que Z avance là où regarde la caméra.", this);
    }

    private void OnEnable()
    {
        // Repart à l'arrêt (par exemple en sortant d'une voiture)
        velocity = Vector3.zero;
        currentSpeed = 0f;
        turnVelocity = 0f;
        runLatched = sprintLatched = false;
        IsRunning = IsSprinting = false;
        DirectionDeplacement = Vector3.zero;

        moveAction.Enable();
        runHoldAction.Enable();
        runToggleAction.Enable();
        crouchAction.Enable();
    }

    private void OnDisable()
    {
        moveAction.Disable();
        runHoldAction.Disable();
        runToggleAction.Disable();
        crouchAction.Disable();
    }

    private void OnDestroy()
    {
        moveAction.Dispose();
        runHoldAction.Dispose();
        runToggleAction.Dispose();
        crouchAction.Dispose();
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        Vector2 input = Vector2.ClampMagnitude(moveAction.ReadValue<Vector2>(), 1f);
        bool hasInput = input.sqrMagnitude > 0.01f;

        // --- Course ---
        if (runToggleAction.WasPressedThisFrame())
        {
            // Stick : premier clic = course, deuxième = sprint, troisième = marche
            if (!runLatched) runLatched = true;
            else if (!sprintLatched) sprintLatched = true;
            else runLatched = sprintLatched = false;
        }
        if (runHoldAction.WasPressedThisFrame())
        {
            sprintLatched = Time.time - lastRunTap <= sprintDoubleTapTime; // deuxième appui rapproché = sprint
            lastRunTap = Time.time;
        }
        if (!hasInput) runLatched = false;
        bool runPressed = runHoldAction.IsPressed() || runLatched;
        if (!runPressed) sprintLatched = false;

        // --- Accroupi ---
        if (crouchToggle)
        {
            if (crouchAction.WasPressedThisFrame() && !AccroupiBloque) crouchWanted = !crouchWanted;
        }
        else
        {
            crouchWanted = crouchAction.IsPressed() && !AccroupiBloque;
        }
        // Se mettre à courir relève le personnage
        bool runJustPressed = runHoldAction.WasPressedThisFrame() || runToggleAction.WasPressedThisFrame();
        if (runJustPressed && runPressed && hasInput && crouchWanted)
            crouchWanted = false;

        UpdateCrouch(dt);
        IsRunning = runPressed && hasInput && !IsCrouching;
        IsSprinting = IsRunning && sprintLatched;

        // --- Direction voulue, relative à la caméra ---
        Vector3 moveDirection = Vector3.zero;
        if (hasInput)
        {
            Vector3 camForward = Vector3.forward, camRight = Vector3.right;
            if (cameraTransform != null)
            {
                camForward = Vector3.ProjectOnPlane(cameraTransform.forward, Vector3.up).normalized;
                camRight = Vector3.ProjectOnPlane(cameraTransform.right, Vector3.up).normalized;
                // Caméra à la verticale : on se rabat sur son "haut"
                if (camForward.sqrMagnitude < 0.01f)
                    camForward = Vector3.ProjectOnPlane(cameraTransform.up, Vector3.up).normalized;
            }
            moveDirection = camForward * input.y + camRight * input.x;
        }

        DirectionDeplacement = moveDirection;
        float maxSpeed = (IsCrouching ? crouchSpeed : IsSprinting ? sprintSpeed : IsRunning ? runSpeed : walkSpeed) * MultiplicateurVitesse;

        // Arme levée : le corps suit la caméra. Sauf si on s'enfuit en courant vers l'arrière sans tirer :
        // personne ne court à reculons, on se retourne.
        bool faceCamera = FaceALaCamera;
        if (faceCamera && IsRunning && !TirRecent && cameraTransform != null)
            faceCamera = Vector3.Angle(Vector3.ProjectOnPlane(cameraTransform.forward, Vector3.up), moveDirection) < 100f;

        Vector3 horizontal;
        if (faceCamera)
        {
            // --- Arme levée : le corps reste tourné vers là où regarde la caméra, on se déplace en pas chassés ---
            Vector3 aimForward = cameraTransform != null ? Vector3.ProjectOnPlane(cameraTransform.forward, Vector3.up) : transform.forward;
            if (aimForward.sqrMagnitude > 0.0001f)
            {
                float aimAngle = Mathf.Atan2(aimForward.x, aimForward.z) * Mathf.Rad2Deg;
                float angle = Mathf.SmoothDampAngle(transform.eulerAngles.y, aimAngle, ref turnVelocity, 0.05f);
                transform.rotation = Quaternion.Euler(0f, angle, 0f);
            }

            float targetAimSpeed = maxSpeed * Mathf.Min(moveDirection.magnitude, 1f);
            float aimRate = targetAimSpeed > currentSpeed ? startAcceleration : stopDeceleration;
            currentSpeed = Mathf.MoveTowards(currentSpeed, targetAimSpeed, aimRate * dt);
            if (hasInput) aimMoveDirection = moveDirection.normalized;
            horizontal = aimMoveDirection * currentSpeed;
        }
        else
        {
            // --- Orientation : le personnage se tourne d'abord vers là où il veut aller ---
            float turnGap = 0f;
            if (hasInput)
            {
                float targetAngle = Mathf.Atan2(moveDirection.x, moveDirection.z) * Mathf.Rad2Deg;
                float angle = Mathf.SmoothDampAngle(transform.eulerAngles.y, targetAngle, ref turnVelocity, turnSmoothTime);
                transform.rotation = Quaternion.Euler(0f, angle, 0f);
                turnGap = Mathf.Abs(Mathf.DeltaAngle(angle, targetAngle));
            }

            // --- Vitesse : toujours dans la direction du corps (comme un vrai marcheur, pas de glisse sur le côté) ---
            // Pour un demi-tour, on ralentit pendant qu'on se retourne au lieu de décrire un grand arc
            float turnFactor = Mathf.Clamp01(1f - (turnGap - 30f) / (sharpTurnAngle - 30f));
            float targetSpeed = maxSpeed * Mathf.Min(moveDirection.magnitude, 1f) * turnFactor; // stick à moitié = moitié de la vitesse
            float rate = targetSpeed > currentSpeed ? startAcceleration : stopDeceleration;
            currentSpeed = Mathf.MoveTowards(currentSpeed, targetSpeed, rate * dt);
            horizontal = transform.forward * currentSpeed;
            aimMoveDirection = transform.forward;
        }

        // --- Gravité ---
        float vertical = velocity.y;
        if (controller.isGrounded && vertical < 0f)
            vertical = -2f; // petite poussée vers le bas pour bien coller aux pentes et aux marches
        else
            vertical = Mathf.Max(vertical + gravity * dt, -maxFallSpeed);

        velocity = new Vector3(horizontal.x, vertical, horizontal.z);
        hitWall = false;
        CollisionFlags flags = controller.Move(velocity * dt);
        if ((flags & CollisionFlags.Above) != 0 && velocity.y > 0f) velocity.y = 0f;

        // Contre un mur : on garde seulement la vitesse qui longe le mur (de face, le personnage s'arrête
        // au lieu de "marcher sur place" contre le mur).
        // Surtout pas relire controller.velocity : au démarrage, le premier pas est si petit que le
        // CharacterController peut l'ignorer, la vitesse retomberait à zéro et le personnage ne partirait jamais.
        if (hitWall && (flags & CollisionFlags.Sides) != 0)
        {
            Vector3 flat = new Vector3(velocity.x, 0f, velocity.z);
            if (Vector3.Dot(flat, wallNormal) < 0f)
            {
                flat = Vector3.ProjectOnPlane(flat, wallNormal);
                velocity.x = flat.x;
                velocity.z = flat.z;
                currentSpeed = flat.magnitude;
            }
        }

        UpdateAnimator(dt);
    }

    // Après les animations : le modèle reste exactement à sa place sous la capsule
    private void LateUpdate()
    {
        if (modelTransform == null) return;
        modelTransform.SetLocalPositionAndRotation(modelLocalPosition, modelLocalRotation);
    }

    // Appelé par le CharacterController pendant Move() pour chaque obstacle touché
    private void OnControllerColliderHit(ControllerColliderHit hit)
    {
        // Un passant : c'est lui qui décide s'il tombe (si on court) ou s'il s'écarte (si on marche)
        var pedestrian = hit.collider.GetComponentInParent<PedestrianAI>();
        if (pedestrian != null)
        {
            pedestrian.OnHitByPlayer(this);
            return;
        }

        if (Mathf.Abs(hit.normal.y) > 0.3f) return; // sol, pente ou plafond : pas un mur
        Vector3 normal = new Vector3(hit.normal.x, 0f, hit.normal.z).normalized;
        if (normal == Vector3.zero) return;
        // Plusieurs murs touchés : on garde celui qui bloque le plus
        if (!hitWall || Vector3.Dot(velocity, normal) < Vector3.Dot(velocity, wallNormal))
            wallNormal = normal;
        hitWall = true;
    }

    // ------------------------------------------------------------------
    // Accroupi
    // ------------------------------------------------------------------

    private void UpdateCrouch(float dt)
    {
        // Impossible de se relever sous un obstacle : on reste accroupi
        if (!crouchWanted && IsCrouching && !CanStandUp())
            crouchWanted = true;

        IsCrouching = crouchWanted;
        float targetHeight = IsCrouching ? crouchHeight : standingHeight;
        if (!Mathf.Approximately(controller.height, targetHeight))
            SetCapsuleHeight(Mathf.MoveTowards(controller.height, targetHeight, crouchTransitionSpeed * dt));
    }

    private bool CanStandUp()
    {
        float radius = controller.radius * 0.95f;
        Vector3 origin = transform.position + Vector3.up * (controller.center.y + controller.height * 0.5f - controller.radius);
        float distance = standingHeight - controller.height + controller.skinWidth;
        if (distance <= 0f) return true;

        int count = Physics.SphereCastNonAlloc(origin, radius, Vector3.up, ceilingHits, distance, ceilingLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
            if (!ceilingHits[i].collider.transform.IsChildOf(transform))
                return false;
        return true;
    }

    /// <summary>Change la hauteur de la capsule en gardant les pieds au même endroit.</summary>
    private void SetCapsuleHeight(float height)
    {
        controller.height = height;
        // + skinWidth : sinon le modèle flotte de quelques centimètres au-dessus du sol
        controller.center = new Vector3(0f, height * 0.5f + controller.skinWidth, 0f);
    }

    // ------------------------------------------------------------------
    // Animator
    // ------------------------------------------------------------------

    private void UpdateAnimator(float dt)
    {
        if (animator == null || animator.runtimeAnimatorController == null) return;

        if (knownAnimatorController != animator.runtimeAnimatorController)
        {
            knownAnimatorController = animator.runtimeAnimatorController;
            animatorParameters.Clear();
            foreach (var p in animator.parameters) animatorParameters.Add(p.nameHash);
        }

        if (animatorParameters.Contains(SpeedHash))
            animator.SetFloat(SpeedHash, CurrentSpeed, animatorSpeedDamping, dt);
        if (animatorParameters.Contains(SensMarcheHash))
        {
            // À reculons (arme levée), la marche est jouée à l'envers. En sprint, les jambes vont plus vite que l'animation de course.
            float sens = CurrentSpeed > 0.2f && Vector3.Angle(transform.forward, new Vector3(velocity.x, 0f, velocity.z)) > 100f ? -1f : 1f;
            animator.SetFloat(SensMarcheHash, sens * Mathf.Max(1f, runSpeed > 0f ? CurrentSpeed / runSpeed : 1f));
        }
        if (animatorParameters.Contains(CrouchHash))
            animator.SetBool(CrouchHash, IsCrouching);
        if (animatorParameters.Contains(GroundedHash))
            animator.SetBool(GroundedHash, controller.isGrounded);
    }

    // ------------------------------------------------------------------
    // Commandes
    // ------------------------------------------------------------------

    private void CreateInputActions()
    {
        moveAction = new InputAction("Move", InputActionType.Value);
        moveAction.AddCompositeBinding("2DVector")
            .With("Up", "<Keyboard>/w")        // "w" = touche Z sur un clavier AZERTY
            .With("Down", "<Keyboard>/s")
            .With("Left", "<Keyboard>/a")      // "a" = touche Q sur un clavier AZERTY
            .With("Right", "<Keyboard>/d");
        moveAction.AddCompositeBinding("2DVector")
            .With("Up", "<Keyboard>/upArrow")
            .With("Down", "<Keyboard>/downArrow")
            .With("Left", "<Keyboard>/leftArrow")
            .With("Right", "<Keyboard>/rightArrow");
        moveAction.AddBinding("<Gamepad>/leftStick");

        runHoldAction = new InputAction("RunHold", InputActionType.Button);
        runHoldAction.AddBinding("<Keyboard>/leftShift");

        runToggleAction = new InputAction("RunToggle", InputActionType.Button);
        runToggleAction.AddBinding("<Gamepad>/leftStickPress");

        crouchAction = new InputAction("Crouch", InputActionType.Button);
        crouchAction.AddBinding("<Keyboard>/c");
        crouchAction.AddBinding("<Keyboard>/leftCtrl");
        crouchAction.AddBinding("<Gamepad>/buttonEast");
    }
}
