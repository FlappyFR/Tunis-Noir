using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Monter dans une voiture et en sortir avec E (bouton Y / Triangle à la manette).
///
/// À placer sur le Player, à côté de ThirdPersonController.
/// - À pied, près de la portière conducteur d'une voiture (n'importe laquelle qui a un CarController) :
///   E fait monter. Le personnage est caché, la voiture obéit aux touches et la caméra passe en mode voiture.
/// - En voiture : E fait sortir. Si la voiture roule trop vite, elle freine d'abord et le personnage sort une fois arrêté.
///   Il sort côté conducteur, ou de l'autre côté si quelque chose bloque.
///
/// Caméras : idéalement une seule Main Camera avec ThirdPersonCamera ET CarCamera. Ce script active l'une ou l'autre.
/// Si CarCamera manque, il est ajouté automatiquement sur la caméra de ThirdPersonCamera.
/// </summary>
[RequireComponent(typeof(ThirdPersonController))]
public class PlayerVehicleInteraction : MonoBehaviour
{
    [Header("Caméras (vide = trouvées automatiquement)")]
    [SerializeField] private ThirdPersonCamera thirdPersonCamera;
    [SerializeField] private CarCamera carCamera;

    [Header("Sortie")]
    [Tooltip("Au-delà de cette vitesse (km/h), E fait d'abord freiner la voiture ; le personnage sort une fois sous cette vitesse.")]
    [SerializeField] private float maxExitSpeedKmh = 10f;
    [Tooltip("Espace entre la carrosserie et le personnage quand il sort, en mètres.")]
    [SerializeField] private float exitClearance = 0.25f;
    [Tooltip("Couches qui empêchent de sortir d'un côté (un mur, une autre voiture...).")]
    [SerializeField] private LayerMask obstacleLayers = ~0;

    [Header("Affichage")]
    [Tooltip("Affiche « E : monter » près d'une portière (texte provisoire, en attendant une vraie interface).")]
    [SerializeField] private bool showPrompt = true;

    /// <summary>Voiture dans laquelle se trouve le personnage, ou null s'il est à pied.</summary>
    public EnterableVehicle CurrentVehicle { get; private set; }
    public bool IsInVehicle => CurrentVehicle != null;

    private ThirdPersonController player;
    private InventaireArmes weapons;
    private CharacterController characterController;
    private Renderer[] renderers;
    private Animator[] animators;
    private Transform originalParent;
    private InputAction interactAction;
    private EnterableVehicle nearbyVehicle;
    private bool exitRequested;
    private GUIStyle promptStyle;
    private CorpsConducteur seated;
    private Etat auVolant;

    private void Awake()
    {
        if (!TryGetComponent(out seated)) seated = gameObject.AddComponent<CorpsConducteur>();
        if (!TryGetComponent<MainsVolant>(out _)) gameObject.AddComponent<MainsVolant>();
        if (!TryGetComponent<PiedsPedales>(out _)) gameObject.AddComponent<PiedsPedales>();
        if (!TryGetComponent<RegardConducteur>(out _)) gameObject.AddComponent<RegardConducteur>();
        if (!TryGetComponent<PoidsConducteur>(out _)) gameObject.AddComponent<PoidsConducteur>();
        if (!TryGetComponent<PanneauVoiture>(out _)) gameObject.AddComponent<PanneauVoiture>();
        auVolant = new Etat("Au volant", Priorites.AuVolant) { PiloteLeCorps = true, PrendLeHaut = true, IK = new Poids() };
        player = GetComponent<ThirdPersonController>();
        weapons = GetComponent<InventaireArmes>();
        characterController = GetComponent<CharacterController>();
        renderers = GetComponentsInChildren<Renderer>(true);
        animators = GetComponentsInChildren<Animator>(true);
        originalParent = transform.parent;

        interactAction = new InputAction("Interact", InputActionType.Button);
        interactAction.AddBinding("<Keyboard>/e");
        interactAction.AddBinding("<Gamepad>/buttonNorth");
    }

    private void OnEnable() => interactAction.Enable();
    private void OnDisable() => interactAction.Disable();
    private void OnDestroy() => interactAction.Dispose();

    private void Start()
    {
        if (thirdPersonCamera == null) thirdPersonCamera = FindAnyObjectByType<ThirdPersonCamera>();
        if (carCamera == null && thirdPersonCamera != null) carCamera = thirdPersonCamera.GetComponent<CarCamera>();
        if (carCamera == null) carCamera = FindAnyObjectByType<CarCamera>();
        if (carCamera == null && thirdPersonCamera != null) carCamera = thirdPersonCamera.gameObject.AddComponent<CarCamera>();

        if (carCamera != null && !carCamera.TryGetComponent<CamerasVehicule>(out _)) carCamera.gameObject.AddComponent<CamerasVehicule>();
        if (thirdPersonCamera == null)
            Debug.LogWarning("PlayerVehicleInteraction : aucune ThirdPersonCamera dans la scène.", this);

        // On commence à pied
        SetCameraMode(null);
    }

    private void Update()
    {
        if (!IsInVehicle)
            nearbyVehicle = FindNearbyVehicle();

        if (interactAction.WasPressedThisFrame())
        {
            if (IsInVehicle)
            {
                if (!exitRequested) RequestExit();
            }
            else if (nearbyVehicle != null && !WeaponUsesInteract)
            {
                Enter(nearbyVehicle);
            }
        }

        // Sortie demandée à grande vitesse : on attend que la voiture ait assez ralenti
        if (IsInVehicle && exitRequested && CurrentVehicle.Car.SpeedKmh <= maxExitSpeedKmh)
            TryExit();
    }

    // Une arme à ramasser à portée est prioritaire sur la voiture pour la touche E
    private bool WeaponUsesInteract => weapons != null && (weapons.ArmeAPortee || weapons.ImageDuRamassage == Time.frameCount);

    private EnterableVehicle FindNearbyVehicle()
    {
        EnterableVehicle best = null;
        float bestDistance = float.PositiveInfinity;
        foreach (var vehicle in EnterableVehicle.All)
        {
            if (!vehicle.CanBeEntered) continue;
            float d = vehicle.DistanceToDoor(transform.position);
            if (d <= vehicle.InteractionRadius && d < bestDistance)
            {
                best = vehicle;
                bestDistance = d;
            }
        }
        return best;
    }

    // ------------------------------------------------------------------
    // Monter
    // ------------------------------------------------------------------

    private void Enter(EnterableVehicle vehicle)
    {
        CurrentVehicle = vehicle;
        nearbyVehicle = null;
        exitRequested = false;

        // Le personnage suit la voiture (enfant de la voiture, au centre)
        player.enabled = false;
        characterController.enabled = false;
        transform.SetParent(vehicle.transform, true);
        transform.SetPositionAndRotation(vehicle.transform.position, vehicle.transform.rotation);
        // Il s'assoit au volant. Voiture sans fiche d'habitacle : il disparaît, comme avant.
        if (vehicle.TryGetComponent<Habitacle>(out var cabin) && seated.Asseoir(cabin, true)) player.Etats.Demander(auVolant);
        else SetVisible(false);

        vehicle.Car.HasDriver = true;
        SetCameraMode(vehicle.Car);
    }

    /// <summary>Monte tout de suite au volant, sans geste (tests, début de mission).</summary>
    public void MonterToutDeSuite(EnterableVehicle vehicle) { if (!IsInVehicle) Enter(vehicle); }

    /// <summary>Descend tout de suite à cet endroit, sans geste (tests, téléportation).</summary>
    public void DescendreToutDeSuite(Vector3 position) { if (IsInVehicle) Exit(position); }

    // ------------------------------------------------------------------
    // Sortir
    // ------------------------------------------------------------------

    private void RequestExit()
    {
        exitRequested = true;
        // Le conducteur lâche les commandes : sans conducteur, la voiture freine toute seule
        CurrentVehicle.Car.HasDriver = false;
    }

    private void TryExit()
    {
        var vehicle = CurrentVehicle;
        float radius = player.Radius;
        float height = player.StandingHeight;

        // D'abord côté conducteur, sinon de l'autre côté
        foreach (bool driverSide in new[] { true, false })
        {
            Vector3 point = vehicle.GetExitPoint(driverSide, exitClearance + radius);
            if (FindGround(point, vehicle, out float groundY)) point.y = groundY;
            if (IsSpaceFree(point, radius, height, vehicle))
            {
                Exit(point);
                return;
            }
        }

        // Les deux côtés sont bloqués : on reste au volant
        Debug.Log("Impossible de sortir : les deux portières sont bloquées.", this);
        vehicle.Car.HasDriver = true;
        exitRequested = false;
    }

    private void Exit(Vector3 position)
    {
        var vehicle = CurrentVehicle;
        Vector3 forward = Vector3.ProjectOnPlane(vehicle.transform.forward, Vector3.up);
        Quaternion rotation = forward.sqrMagnitude > 0.001f ? Quaternion.LookRotation(forward) : Quaternion.identity;

        transform.SetParent(originalParent, true);
        transform.SetPositionAndRotation(position, rotation);
        Physics.SyncTransforms();

        seated.Lever();
        player.Etats.Terminer(auVolant);
        characterController.enabled = true;
        player.enabled = true;
        SetVisible(true);

        vehicle.Car.HasDriver = false;
        CurrentVehicle = null;
        exitRequested = false;
        SetCameraMode(null);
    }

    private static readonly RaycastHit[] groundHits = new RaycastHit[16];

    private bool FindGround(Vector3 point, EnterableVehicle vehicle, out float groundY)
    {
        groundY = point.y;
        int count = Physics.RaycastNonAlloc(point + Vector3.up * 1.5f, Vector3.down, groundHits, 4f, obstacleLayers, QueryTriggerInteraction.Ignore);
        float best = float.PositiveInfinity;
        for (int i = 0; i < count; i++)
        {
            var hit = groundHits[i];
            if (IsIgnored(hit.collider, vehicle)) continue;
            if (hit.distance < best)
            {
                best = hit.distance;
                groundY = hit.point.y;
            }
        }
        return best < float.PositiveInfinity;
    }

    private bool IsSpaceFree(Vector3 feet, float radius, float height, EnterableVehicle vehicle)
    {
        Vector3 bottom = feet + Vector3.up * (radius + 0.05f);
        Vector3 top = feet + Vector3.up * Mathf.Max(radius + 0.05f, height - radius);
        var colliders = Physics.OverlapCapsule(bottom, top, radius, obstacleLayers, QueryTriggerInteraction.Ignore);
        foreach (var col in colliders)
            if (!IsIgnored(col, vehicle))
                return false;
        return true;
    }

    // On ignore la voiture qu'on quitte, ses pièces qui pendent ou sont tombées, et le personnage lui-même
    private bool IsIgnored(Collider col, EnterableVehicle vehicle)
    {
        return col.transform.IsChildOf(vehicle.transform) || col.transform.IsChildOf(transform)
            || col.GetComponentInParent<DetachedPart>() != null;
    }

    // ------------------------------------------------------------------
    // Utilitaires
    // ------------------------------------------------------------------

    private void SetVisible(bool visible)
    {
        foreach (var r in renderers) if (r != null) r.enabled = visible;
        foreach (var a in animators) if (a != null) a.enabled = visible;
    }

    /// <summary>car = null : caméra à pied ; sinon caméra voiture qui suit cette voiture.</summary>
    private void SetCameraMode(CarController car)
    {
        bool inCar = car != null;
        if (inCar && carCamera != null) carCamera.SetCar(car);

        bool sameObject = thirdPersonCamera != null && carCamera != null && thirdPersonCamera.gameObject == carCamera.gameObject;
        if (sameObject)
        {
            thirdPersonCamera.enabled = !inCar;
            carCamera.enabled = inCar;
        }
        else
        {
            // Deux caméras séparées : on allume l'une et on éteint l'autre
            if (thirdPersonCamera != null) thirdPersonCamera.gameObject.SetActive(!inCar);
            if (carCamera != null) carCamera.gameObject.SetActive(inCar);
        }
    }

    private void OnGUI()
    {
        if (!showPrompt || Event.current.type != EventType.Repaint) return;

        string text = null;
        if (!IsInVehicle && nearbyVehicle != null && !WeaponUsesInteract) text = "E : monter dans la voiture";
        else if (IsInVehicle && exitRequested) text = "La voiture s'arrête...";
        if (text == null) return;

        if (promptStyle == null)
        {
            promptStyle = new GUIStyle(GUI.skin.box) { fontSize = 22, alignment = TextAnchor.MiddleCenter };
            promptStyle.normal.textColor = Color.white;
        }
        var size = new Vector2(380f, 44f);
        GUI.Box(new Rect((Screen.width - size.x) * 0.5f, Screen.height - size.y - 60f, size.x, size.y), text, promptStyle);
    }
}
