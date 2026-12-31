using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Monter dans une voiture et en sortir avec E (bouton Y / Triangle à la manette). En sprint, ou deux appuis : le geste rapide.
///
/// À placer sur le Player, à côté de ThirdPersonController. Ce script garde la touche, les caméras et le lien avec la voiture ;
/// EntreeSortie fait les gestes. Une voiture sans FicheVehicule marche comme avant : le personnage disparaît en montant.
/// - En voiture : E fait sortir. Si la voiture roule trop vite, elle freine d'abord et le personnage sort une fois arrêté.
///   Il sort côté conducteur, ou de l'autre côté si quelque chose bloque.
///
/// Caméras : idéalement une seule Main Camera avec ThirdPersonCamera ET CarCamera. Ce script active l'une ou l'autre.
/// Si CarCamera manque, il est ajouté automatiquement sur la caméra de ThirdPersonCamera.
/// </summary>
[RequireComponent(typeof(ThirdPersonController))]
public class PlayerVehicleInteraction : MonoBehaviour, IOccupant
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

    [Header("Geste rapide")]
    [Tooltip("Deux appuis en moins de ce temps : il se dépêche.")]
    [SerializeField] private float doubleAppui = 0.4f;
    [Tooltip("Blessé depuis moins de ce temps : il se dépêche tout seul.")]
    [SerializeField] private float sousLeFeu = 3f;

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
    private EntreeSortie geste;
    private CommandesJoueur commandes;
    private Sante sante;
    private Etat auVolant;
    private InputAction bouger, rouler;
    private float dernierAppui = float.NegativeInfinity;
    private bool sortieRapide;
    private SautEnMarche saut;
    private SortieRetournee retournee;
    private LectureConduite Conduite => seated.Assis ? seated.Voiture.Conduite : null;

    private void Awake()
    {
        if (!TryGetComponent(out seated)) seated = gameObject.AddComponent<CorpsConducteur>();
        if (!TryGetComponent<MainsVolant>(out _)) gameObject.AddComponent<MainsVolant>();
        if (!TryGetComponent<PiedsPedales>(out _)) gameObject.AddComponent<PiedsPedales>();
        if (!TryGetComponent<RegardConducteur>(out _)) gameObject.AddComponent<RegardConducteur>();
        if (!TryGetComponent<PoidsConducteur>(out _)) gameObject.AddComponent<PoidsConducteur>();
        if (!TryGetComponent<GestesHabitacle>(out _)) gameObject.AddComponent<GestesHabitacle>();
        if (!TryGetComponent<ChangementVitesse>(out _)) gameObject.AddComponent<ChangementVitesse>();
        if (!TryGetComponent<CommandesHabitacle>(out _)) gameObject.AddComponent<CommandesHabitacle>();
        if (!TryGetComponent<RythmeConducteur>(out _)) gameObject.AddComponent<RythmeConducteur>();
        if (!TryGetComponent(out geste)) geste = gameObject.AddComponent<EntreeSortie>();
        if (!TryGetComponent(out saut)) saut = gameObject.AddComponent<SautEnMarche>();
        if (!TryGetComponent(out retournee)) retournee = gameObject.AddComponent<SortieRetournee>();
        if (!TryGetComponent<AmbianceConducteur>(out _)) gameObject.AddComponent<AmbianceConducteur>();
        if (!TryGetComponent<ReactionChocs>(out _)) gameObject.AddComponent<ReactionChocs>();
        if (!TryGetComponent<PanneauVoiture>(out _)) gameObject.AddComponent<PanneauVoiture>();
        if (!TryGetComponent<PanneauVitesse>(out _)) gameObject.AddComponent<PanneauVitesse>();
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
        // Lues pendant les gestes, quand ni la marche ni la conduite n'écoutent : il ne fait jamais attendre le joueur
        bouger = new InputAction("BougerPendantLeGeste", InputActionType.Value);
        bouger.AddCompositeBinding("2DVector").With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s").With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
        bouger.AddCompositeBinding("2DVector").With("Up", "<Keyboard>/upArrow").With("Down", "<Keyboard>/downArrow").With("Left", "<Keyboard>/leftArrow").With("Right", "<Keyboard>/rightArrow");
        bouger.AddBinding("<Gamepad>/leftStick");
        rouler = new InputAction("RoulerPendantLeGeste", InputActionType.Value);
        rouler.AddCompositeBinding("1DAxis").With("Negative", "<Keyboard>/s").With("Positive", "<Keyboard>/w");
        rouler.AddCompositeBinding("1DAxis").With("Negative", "<Keyboard>/downArrow").With("Positive", "<Keyboard>/upArrow");
        rouler.AddCompositeBinding("1DAxis").With("Negative", "<Gamepad>/leftTrigger").With("Positive", "<Gamepad>/rightTrigger");
    }

    private void OnEnable() { interactAction.Enable(); bouger.Enable(); rouler.Enable(); }
    private void OnDisable() { interactAction.Disable(); bouger.Disable(); rouler.Disable(); }
    private void OnDestroy() { interactAction.Dispose(); bouger.Dispose(); rouler.Dispose(); }

    private void Start()
    {
        if (thirdPersonCamera == null) thirdPersonCamera = FindAnyObjectByType<ThirdPersonCamera>();
        if (carCamera == null && thirdPersonCamera != null) carCamera = thirdPersonCamera.GetComponent<CarCamera>();
        if (carCamera == null) carCamera = FindAnyObjectByType<CarCamera>();
        if (carCamera == null && thirdPersonCamera != null) carCamera = thirdPersonCamera.gameObject.AddComponent<CarCamera>();

        if (carCamera != null && !carCamera.TryGetComponent<CamerasVehicule>(out _)) carCamera.gameObject.AddComponent<CamerasVehicule>();
        if (carCamera != null && !carCamera.TryGetComponent<FlouVitesse>(out _)) carCamera.gameObject.AddComponent<FlouVitesse>();
        if (carCamera != null && !carCamera.TryGetComponent<CameraVitesse>(out _)) carCamera.gameObject.AddComponent<CameraVitesse>();
        if (carCamera != null && !carCamera.TryGetComponent<VibrationVitesse>(out _)) carCamera.gameObject.AddComponent<VibrationVitesse>();
        if (thirdPersonCamera == null)
            Debug.LogWarning("PlayerVehicleInteraction : aucune ThirdPersonCamera dans la scène.", this);

        // On commence à pied
        SetCameraMode(null);
    }

    private void Update()
    {
        if (Inconscient) { if (IsInVehicle) CurrentVehicle.Car.HasDriver = false; return; }
        if (!IsInVehicle && !geste.Occupe) nearbyVehicle = FindNearbyVehicle();

        if (interactAction.WasPressedThisFrame())
        {
            bool deuxiemeAppui = Time.time - dernierAppui < doubleAppui;
            dernierAppui = Time.time;
            if (IsInVehicle && !geste.Occupe && seated.Assis && !seated.Libre.HasValue && SortirAutrement(deuxiemeAppui)) { }
            else if (deuxiemeAppui && (geste.Occupe || exitRequested)) { sortieRapide = true; geste.Presser(); }
            else if (IsInVehicle)
            {
                if (!exitRequested && (!geste.Occupe || geste.EnCours == EntreeSortie.Phase.Fermer)) { sortieRapide = EstPresse; RequestExit(); }
            }
            else if (geste.EnCours == EntreeSortie.Phase.Approche) { } // il y va déjà
            else if (nearbyVehicle != null && !WeaponUsesInteract && (VoitureProche || !AutreChoseAFaire))
            {
                if (nearbyVehicle.TryGetComponent<Habitacle>(out var cabine) && cabine.Fiche != null) geste.Monter(nearbyVehicle, EstPresse);
                else Enter(nearbyVehicle);
            }
        }

        // Sortie demandée à grande vitesse : on attend que la voiture ait assez ralenti
        if (!IsInVehicle || !exitRequested) return;
        if (seated.Assis)
        {
            if (CurrentVehicle.Car.SpeedKmh > 2f || EstSonne) return;
            exitRequested = false;
            if (geste.Descendre(sortieRapide)) return;
            Debug.Log("Impossible de sortir : les deux portières sont bloquées.", this);
            CurrentVehicle.Car.HasDriver = true;
        }
        else if (CurrentVehicle.Car.SpeedKmh <= maxExitSpeedKmh) TryExit();
    }

    /// <summary>Il a perdu connaissance au volant : plus personne ne conduit, la voiture s'arrête toute seule.</summary>
    internal bool Inconscient
    {
        get => inconscient;
        set
        {
            if (inconscient == value) return;
            inconscient = value;
            exitRequested = false;
            if (IsInVehicle) CurrentVehicle.Car.HasDriver = !value;
        }
    }
    private bool inconscient;

    // La voiture roule : il se jette dehors, sauf s'il freine déjà (il attend alors l'arrêt ; un deuxième appui le décide à sauter).
    // Elle est renversée : il rampe dehors.
    private bool SortirAutrement(bool insiste)
    {
        if (SortieRetournee.Renversee(CurrentVehicle))
        {
            if (CurrentVehicle.Car.SpeedKmh > 6f || !retournee.Ramper()) return !SortieRetournee.SurLeToit(CurrentVehicle) && SortirDuFlanc();
            exitRequested = false;
            return true;
        }
        if (EstSonne) return false; // il reprend d'abord ses esprits
        if (CurrentVehicle.Car.SpeedKmh <= 2f || (Conduite.Frein > 0.1f && !insiste) || !saut.Sauter()) return false;
        exitRequested = false;
        return true;
    }

    private bool EstSonne { get { if (chocs == null) TryGetComponent(out chocs); return chocs != null && chocs.Sonne; } }
    private ReactionChocs chocs;

    // Couchée sur le flanc, elle n'a pas de vraie sortie animée : il se retrouve debout à côté, là où il y a la place
    private bool SortirDuFlanc()
    {
        if (CurrentVehicle.Car.SpeedKmh > 6f) return false;
        for (int i = 0; i < 8; i++)
        {
            Vector3 p = CurrentVehicle.transform.position + Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward * 2.6f;
            if (!FindGround(p, CurrentVehicle, out float y) || !IsSpaceFree(new Vector3(p.x, y, p.z), player.Radius, player.StandingHeight, CurrentVehicle)) continue;
            DescendreToutDeSuite(new Vector3(p.x, y, p.z));
            return true;
        }
        return false;
    }

    /// <summary>Une voiture est tout près : la touche E sert d'abord à y monter.</summary>
    public bool VoitureProche => !IsInVehicle && nearbyVehicle != null && distanceVoiture < geste.PorteeProche;
    private float distanceVoiture;

    // Une porte à fermer ou un objet à ramasser juste à côté passe avant une voiture éloignée
    private bool AutreChoseAFaire => CompteurElectrique.Proche != null || (TryGetComponent(out PasserPorte portes) && portes.AFermer) || (TryGetComponent(out Ramasser ramasser) && ramasser.APortee) || (TryGetComponent(out SoignerBlesse soin) && soin.APortee != null) || (TryGetComponent(out DeboucherEgout egout) && egout.APortee != null) || (TryGetComponent(out AuDistributeur billets) && (billets.APortee != null || billets.Actuelle != AuDistributeur.Etape.Rien)) || (TryGetComponent(out ChutDansLaRue chut) && chut.Message != "");

    // En sprint, ou blessé il y a un instant
    private bool EstPresse
    {
        get
        {
            if (commandes == null) commandes = GetComponent<CommandesJoueur>();
            if (sante == null) sante = GetComponent<Sante>();
            return (commandes != null && commandes.SprintMaintenu) || (sante != null && Time.time - sante.DernierDegat < sousLeFeu);
        }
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
            // Avec une fiche, il marche tout seul jusqu'à la portière ; sinon, il faut être devant
            bool fiche = geste.APortee(vehicle, out float d);
            if (!fiche) d = vehicle.DistanceToDoor(transform.position);
            if ((fiche || (d <= vehicle.InteractionRadius && !vehicle.TryGetComponent<Habitacle>(out _))) && d < bestDistance)
            {
                best = vehicle;
                bestDistance = d;
            }
        }
        distanceVoiture = bestDistance;
        return best;
    }

    // ------------------------------------------------------------------
    // Monter
    // ------------------------------------------------------------------

    private void Enter(EnterableVehicle vehicle)
    {
        Embarquer(vehicle);
        transform.SetPositionAndRotation(vehicle.transform.position, vehicle.transform.rotation);
        // Il s'assoit au volant. Voiture sans fiche d'habitacle : il disparaît, comme avant.
        if (vehicle.TryGetComponent<Habitacle>(out var cabin) && seated.Asseoir(cabin, true)) player.Etats.Demander(auVolant);
        else SetVisible(false);

        vehicle.Car.HasDriver = true;
        SetCameraMode(vehicle.Car);
    }

    /// <summary>Monte tout de suite au volant, sans geste (tests, début de mission).</summary>
    public void MonterToutDeSuite(EnterableVehicle vehicle) { if (geste.Occupe) geste.Oublier(); if (!IsInVehicle) Enter(vehicle); }

    /// <summary>Descend tout de suite à cet endroit, sans geste (tests, téléportation).</summary>
    public void DescendreToutDeSuite(Vector3 position)
    {
        if (saut != null) saut.Arreter();
        if (retournee != null) retournee.Arreter();
        if (geste.Occupe) geste.Oublier();
        if (IsInVehicle) Exit(position);
    }

    // ------------------------------------------------------------------
    // Utilisé par EntreeSortie
    // ------------------------------------------------------------------

    bool IOccupant.ResteADroite => false;
    float IOccupant.Rayon => player.Radius;
    float IOccupant.Taille => player.StandingHeight;
    bool IOccupant.VeutRouler => VeutRouler;
    bool IOccupant.VeutMarcher => VeutMarcher;
    void IOccupant.Embarquer(EnterableVehicle v) => Embarquer(v);
    void IOccupant.Demarrer() => Demarrer();
    void IOccupant.PrendreLeVolant() => PrendreLeVolant();
    void IOccupant.LacherLeVolant() => LacherLeVolant();
    void IOccupant.Debarquer(Vector3 pieds, Quaternion rotation) => Debarquer(pieds, rotation);
    bool IOccupant.SolSous(Vector3 point, EnterableVehicle v, out float y) => SolSous(point, v, out y);
    bool IOccupant.PlaceLibre(Vector3 pieds, float rayon, float hauteur, EnterableVehicle v) => PlaceLibre(pieds, rayon, hauteur, v);

    /// <summary>Le personnage devient un enfant de la voiture ; ses collisions sont coupées jusqu'à ce qu'il soit ressorti.</summary>
    internal void Embarquer(EnterableVehicle vehicle)
    {
        CurrentVehicle = vehicle;
        nearbyVehicle = null;
        exitRequested = false;
        player.enabled = false;
        characterController.enabled = false;
        transform.SetParent(vehicle.transform, true);
    }

    /// <summary>Assis : les commandes de conduite répondent tout de suite, même s'il n'a pas fini son geste.</summary>
    internal void Demarrer()
    {
        CurrentVehicle.Car.HasDriver = true;
        SetCameraMode(CurrentVehicle.Car);
    }

    /// <summary>Le corps passe de l'entrée à la conduite.</summary>
    internal void PrendreLeVolant()
    {
        transform.SetPositionAndRotation(CurrentVehicle.transform.position, CurrentVehicle.transform.rotation);
        player.Etats.Demander(auVolant);
        Demarrer();
    }

    /// <summary>Il quitte le siège : la caméra revient derrière lui.</summary>
    internal void LacherLeVolant()
    {
        player.Etats.Terminer(auVolant);
        CurrentVehicle.Car.HasDriver = false;
        SetCameraMode(null);
    }

    /// <summary>Il est dehors, debout à cet endroit : ses animations reprennent à partir de sa pose actuelle.</summary>
    internal void Debarquer(Vector3 pieds, Quaternion rotation)
    {
        var vehicle = CurrentVehicle;
        transform.SetParent(originalParent, true);
        transform.SetPositionAndRotation(pieds, rotation);
        Physics.SyncTransforms();
        seated.Reposer();
        if (TryGetComponent(out AnimationCorps anim)) anim.MelangerDepuisLaPose(0.35f);
        seated.Lever();
        player.Etats.Terminer(auVolant);
        characterController.enabled = true;
        player.enabled = true;
        if (vehicle != null) vehicle.Car.HasDriver = false;
        CurrentVehicle = null;
        exitRequested = false;
        SetCameraMode(null);
    }

    /// <summary>Le joueur appuie sur l'accélérateur ou le frein.</summary>
    internal bool VeutRouler => Mathf.Abs(rouler.ReadValue<float>()) > 0.2f;
    internal bool VeutMarcher => bouger.ReadValue<Vector2>().sqrMagnitude > 0.2f;
    internal bool SolSous(Vector3 point, EnterableVehicle vehicle, out float y) => FindGround(point, vehicle, out y);
    internal bool PlaceLibre(Vector3 pieds, float rayon, float hauteur, EnterableVehicle vehicle) => IsSpaceFree(pieds, rayon, hauteur, vehicle);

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
        if (inCar && carCamera != null && carCamera.isActiveAndEnabled && carCamera.Car == car) return;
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
        if (!IsInVehicle && !geste.Occupe && nearbyVehicle != null && !WeaponUsesInteract) text = "E : monter dans la voiture";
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
