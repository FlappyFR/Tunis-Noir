using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Caméra à la 3e personne qui tourne autour du personnage (souris / stick droit),
/// légèrement décalée par-dessus l'épaule, qui se rapproche quand un mur la gêne,
/// descend quand le personnage s'accroupit et élargit un peu le champ de vision en courant.
///
/// À placer sur la Main Camera (qui ne doit PAS être enfant du personnage).
/// Elle peut partager la caméra avec CarCamera : PlayerVehicleInteraction active l'une ou l'autre
/// selon que le personnage est à pied ou en voiture.
///
/// Souris : le curseur est capturé au lancement. Échap le libère, un clic le recapture.
/// </summary>
[RequireComponent(typeof(Camera))]
public class ThirdPersonCamera : MonoBehaviour
{
    [SerializeField] private ThirdPersonController target;

    [Header("Placement")]
    [Tooltip("Distance derrière le personnage, en mètres.")]
    [SerializeField] private float distance = 3.2f;
    [Tooltip("Hauteur du point visé, en proportion de la hauteur du personnage (0.9 = au niveau des yeux).")]
    [SerializeField] private float pivotHeightRatio = 0.9f;
    [Tooltip("Décalage vers la droite (vue par-dessus l'épaule), en mètres. 0 = centré, négatif = épaule gauche.")]
    [SerializeField] private float shoulderOffset = 0.35f;
    [Tooltip("Rapidité avec laquelle la caméra suit le personnage. Plus petit = plus de retard.")]
    [SerializeField] private float followSmoothing = 15f;
    [Tooltip("Retard maximal de la caméra sur le personnage, en mètres.")]
    [SerializeField] private float maxFollowLag = 0.5f;

    [Header("Rotation")]
    [Tooltip("Sensibilité de la souris, en degrés par pixel.")]
    [SerializeField] private float mouseSensitivity = 0.12f;
    [Tooltip("Vitesse de rotation au stick droit, en degrés par seconde.")]
    [SerializeField] private float gamepadSensitivity = 180f;
    [SerializeField] private bool invertY = false;
    [Tooltip("Angle minimal (regarder vers le haut), en degrés.")]
    [SerializeField] private float minPitch = -35f;
    [Tooltip("Angle maximal (regarder vers le bas), en degrés.")]
    [SerializeField] private float maxPitch = 70f;

    [Header("Collisions")]
    [Tooltip("Couches qui bloquent la caméra.")]
    [SerializeField] private LayerMask collisionLayers = ~0;
    [Tooltip("Rayon de la sphère de détection : garde la caméra à cette distance des murs.")]
    [SerializeField] private float collisionRadius = 0.2f;
    [Tooltip("Distance minimale au personnage, en mètres.")]
    [SerializeField] private float minDistance = 0.4f;
    [Tooltip("Rapidité avec laquelle la caméra recule une fois l'obstacle passé.")]
    [SerializeField] private float distanceRecovery = 5f;

    [Header("Champ de vision")]
    [SerializeField] private float baseFov = 60f;
    [Tooltip("Champ de vision ajouté à pleine course.")]
    [SerializeField] private float runExtraFov = 6f;
    [SerializeField] private float fovSmoothing = 4f;

    [Header("Visée (clic droit avec une arme)")]
    [Tooltip("Distance derrière le personnage en visant, en mètres.")]
    [SerializeField] private float aimDistance = 1.45f;
    [Tooltip("Décalage par-dessus l'épaule en visant, en mètres.")]
    [SerializeField] private float aimShoulderOffset = 0.55f;
    [Tooltip("Champ de vision en visant (plus petit = zoom).")]
    [SerializeField] private float aimFov = 52f;
    [Tooltip("Sensibilité de la souris en visant, en proportion de la normale (visée plus précise).")]
    [Range(0.1f, 1f)]
    [SerializeField] private float aimSensitivity = 0.6f;
    [Tooltip("Rapidité du passage en vue de visée.")]
    [SerializeField] private float aimTransitionSpeed = 8f;

    /// <summary>Mis à vrai par CommandesArmes pendant la visée.</summary>
    public bool IsAiming { get; set; }
    /// <summary>Vrai : la souris et le stick ne tournent plus la caméra (roue des armes ouverte).</summary>
    public bool RegardBloque { get; set; }
    /// <summary>Recul des armes : la visée monte à chaque tir puis redescend (calculé par BloomEtRecul).</summary>
    public BloomEtRecul Recul { get; set; }

    private Camera cam;
    private static readonly RaycastHit[] castHits = new RaycastHit[32]; // réutilisé : pas d'allocation à chaque image
    private float yaw, pitch;
    private float currentDistance;
    private float smoothedHeight;
    private Vector3 smoothedTargetPosition;
    private bool initialized;
    private float aimBlend;               // 0 = vue normale, 1 = vue de visée

    private InputAction lookMouseAction;
    private InputAction lookGamepadAction;

    private void Awake()
    {
        cam = GetComponent<Camera>();

        lookMouseAction = new InputAction("LookMouse", InputActionType.Value);
        lookMouseAction.AddBinding("<Mouse>/delta");
        lookGamepadAction = new InputAction("LookGamepad", InputActionType.Value);
        lookGamepadAction.AddBinding("<Gamepad>/rightStick");
    }

    private void OnEnable()
    {
        lookMouseAction.Enable();
        lookGamepadAction.Enable();
        GameCursor.SetLocked(true);
        initialized = false; // se replace derrière le personnage (par exemple en sortant d'une voiture)
    }

    private void OnDisable()
    {
        lookMouseAction.Disable();
        lookGamepadAction.Disable();
    }

    private void OnDestroy()
    {
        lookMouseAction.Dispose();
        lookGamepadAction.Dispose();
    }

    private void Start()
    {
        // On entend le jeu depuis cette caméra : Unity n'accepte qu'une seule « oreille » à la fois.
        // La caméra de voiture séparée garde la sienne : elle n'est jamais allumée en même temps.
        if (TryGetComponent<AudioListener>(out var oreille))
            foreach (var autre in FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude))
                if (autre != oreille && !autre.TryGetComponent<CarCamera>(out _)) autre.enabled = false;

        // Cible glissée depuis le dossier Project (un prefab) au lieu de la scène : elle ne bouge jamais
        if (target != null && !target.gameObject.scene.IsValid())
        {
            Debug.LogWarning("ThirdPersonCamera : la cible est un prefab du dossier Project, pas le personnage de la scène. " +
                             "Le personnage de la scène est utilisé à la place.", this);
            target = null;
        }

        // Plusieurs personnages : on suit celui qui est actif et pas imbriqué dans un autre
        if (target == null)
        {
            foreach (var candidate in FindObjectsByType<ThirdPersonController>(FindObjectsInactive.Exclude))
            {
                if (candidate.GetComponentsInParent<ThirdPersonController>(true).Length == 1)
                {
                    target = candidate;
                    break;
                }
            }
        }

        if (target == null)
        {
            target = FindAnyObjectByType<ThirdPersonController>();
            if (target == null)
            {
                Debug.LogError("ThirdPersonCamera : aucun personnage assigné.", this);
                enabled = false;
                return;
            }
        }

        if (transform.IsChildOf(target.transform))
        {
            Debug.LogWarning("ThirdPersonCamera : la caméra ne doit pas être enfant du personnage. Elle est détachée automatiquement.", this);
            transform.SetParent(null, true);
        }
    }

    private void Initialize()
    {
        // On part derrière le personnage
        yaw = target.transform.eulerAngles.y;
        pitch = 10f;
        currentDistance = distance;
        smoothedTargetPosition = target.CameraFollowPoint;
        smoothedHeight = target.CurrentHeight;
        initialized = true;
    }

    private void Update() => GameCursor.HandleInput();

    /// <summary>Tourne la caméra d'un coup dans cette direction, en degrés (pitch positif = vers le bas).</summary>
    public void Orienter(float nouveauYaw, float nouveauPitch)
    {
        if (!initialized && target != null) Initialize();
        yaw = nouveauYaw;
        pitch = Mathf.Clamp(nouveauPitch, minPitch, maxPitch);
    }

    private void LateUpdate()
    {
        if (target == null) return;
        if (!initialized) Initialize();

        float dt = Time.deltaTime;

        // --- Rotation ---
        aimBlend = Mathf.MoveTowards(aimBlend, IsAiming ? 1f : 0f, aimTransitionSpeed * dt);
        float sensitivity = Mathf.Lerp(1f, aimSensitivity, aimBlend);

        Vector2 look = Vector2.zero;
        if (Cursor.lockState == CursorLockMode.Locked)
            look += lookMouseAction.ReadValue<Vector2>() * (mouseSensitivity * sensitivity); // la souris donne déjà un déplacement par image
        look += lookGamepadAction.ReadValue<Vector2>() * (gamepadSensitivity * sensitivity * dt);
        if (invertY) look.y = -look.y;
        if (RegardBloque || GameCursor.SourisLibre) look = Vector2.zero;

        // La caméra ne tourne QUE par la souris / le stick droit (et le recul des tirs)
        Vector2 recoil = Vector2.zero; // x = haut, y = droite, en degrés
        if (Recul != null)
        {
            look = Recul.Compenser(look); // ce que le joueur corrige lui-même ne redescendra pas deux fois
            recoil = Recul.Recul;
        }
        yaw += look.x;
        pitch = Mathf.Clamp(pitch - look.y, minPitch, maxPitch);
        Quaternion rotation = Quaternion.Euler(Mathf.Clamp(pitch - recoil.x, minPitch, maxPitch), yaw + recoil.y, 0f);

        float distance = Mathf.Lerp(this.distance, aimDistance, aimBlend);
        float shoulderOffset = Mathf.Lerp(this.shoulderOffset, aimShoulderOffset, aimBlend);

        // --- Point suivi (lissé : marches, transition accroupi) ---
        float k = 1f - Mathf.Exp(-followSmoothing * dt);
        smoothedTargetPosition = Vector3.Lerp(smoothedTargetPosition, target.CameraFollowPoint, k);
        // Le lissage ne doit jamais laisser le personnage s'éloigner : retard limité
        Vector3 lag = smoothedTargetPosition - target.CameraFollowPoint;
        if (lag.sqrMagnitude > maxFollowLag * maxFollowLag)
            smoothedTargetPosition = target.CameraFollowPoint + lag.normalized * maxFollowLag;
        smoothedHeight = Mathf.Lerp(smoothedHeight, target.CurrentHeight, k);

        Vector3 head = smoothedTargetPosition + Vector3.up * (smoothedHeight * pivotHeightRatio);
        Vector3 pivot = head + Quaternion.Euler(0f, yaw, 0f) * Vector3.right * shoulderOffset;

        // --- Collisions : on lance une sphère depuis la tête vers la position voulue ---
        Vector3 desired = pivot - rotation * Vector3.forward * distance;
        Vector3 toDesired = desired - head;
        float allowed = distance;
        float castLength = toDesired.magnitude;
        if (castLength > 0.001f)
        {
            int hitCount = Physics.SphereCastNonAlloc(head, collisionRadius, toDesired / castLength, castHits, castLength,
                                                      collisionLayers, QueryTriggerInteraction.Ignore);
            float closest = castLength;
            for (int i = 0; i < hitCount; i++)
            {
                var hit = castHits[i];
                if (hit.collider.transform.IsChildOf(target.transform)) continue;
                // Les passants qui passent devant la caméra ne la font pas sauter vers le joueur
                if (hit.collider.GetComponentInParent<PedestrianAI>() != null) continue;
                if (hit.distance > 0f && hit.distance < closest) closest = hit.distance;
            }
            allowed = Mathf.Max(minDistance, distance * (closest / castLength));
        }

        // Se rapproche immédiatement (pour ne jamais traverser un mur), recule en douceur
        currentDistance = allowed < currentDistance
            ? allowed
            : Mathf.Lerp(currentDistance, allowed, 1f - Mathf.Exp(-distanceRecovery * dt));

        float ratio = currentDistance / distance;
        transform.position = head + (desired - head) * ratio;
        transform.rotation = rotation;

        // --- Champ de vision ---
        float runFactor = target.RunSpeed > 0f && target.IsRunning ? Mathf.Clamp01(target.CurrentSpeed / target.RunSpeed) : 0f;
        float targetFov = Mathf.Lerp(baseFov + runExtraFov * runFactor, aimFov, aimBlend);
        float fovSpeed = IsAiming ? aimTransitionSpeed * 1.5f : fovSmoothing;
        cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, targetFov, 1f - Mathf.Exp(-fovSpeed * dt));
    }
}
