using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Passant qui vit sa vie : il se promène autour de son point de départ, fait des pauses, regarde autour de lui,
/// contourne les obstacles, garde ses distances avec les autres passants et le joueur.
///
/// - Si le joueur pointe une arme sur lui (AimThreat), il sursaute puis s'enfuit en courant.
///   Les passants proches paniquent aussi. Il se calme une fois loin et plus menacé.
/// - Si le joueur lui rentre dedans en courant, ou si une voiture le percute, il tombe en ragdoll,
///   puis se relève et reprend sa marche.
///
/// Mise en place : objet vide "Pedestrian" avec ce script, et le modèle (Humanoid) en enfant,
/// pieds à (0, 0, 0), avec un Animator qui utilise le même Animator Controller que le joueur
/// (paramètres Speed / Grounded ; états optionnels GetUpBack / GetUpFront pour se relever).
/// </summary>
[RequireComponent(typeof(CharacterController))]
[RequireComponent(typeof(HumanoidRagdoll))]
public class PedestrianAI : MonoBehaviour, ICibleVivante, IGuetteur
{
    public enum State { Walking, Idle, Fleeing, Ragdoll, GettingUp, Dead }

    [Header("Corps")]
    [Tooltip("Coché : même corps que le joueur (pieds et mains posés, regard, chutes) et blessures selon la zone touchée. Décoché : ancien corps, plus simple.")]
    [SerializeField] private bool corpsRealiste = true;

    [Header("Références")]
    [Tooltip("Animator du modèle. Vide = cherché dans les enfants.")]
    [SerializeField] private Animator animator;

    [Header("Balade")]
    [Tooltip("Rayon autour du point de départ dans lequel le passant se promène, en mètres.")]
    [SerializeField] private float wanderRadius = 25f;
    [Tooltip("Vitesse de marche, en m/s. 1,4 = un piéton normal.")]
    [SerializeField] private float walkSpeed = 1.4f;
    [Tooltip("Variation de la vitesse d'un passant à l'autre (0.12 = ±12 %), pour qu'ils ne marchent pas tous pareil.")]
    [Range(0f, 0.5f)]
    [SerializeField] private float speedVariation = 0.12f;
    [Tooltip("Chance de faire une pause en arrivant à destination.")]
    [Range(0f, 1f)]
    [SerializeField] private float pauseChance = 0.5f;
    [Tooltip("Durée des pauses (min, max), en secondes.")]
    [SerializeField] private Vector2 pauseDuration = new Vector2(2f, 8f);
    [Tooltip("Temps pour tourner en marchant, en secondes. Plus grand = virages plus doux.")]
    [SerializeField] private float walkTurnTime = 0.35f;
    [Tooltip("Accélération, en m/s².")]
    [SerializeField] private float acceleration = 4f;

    [Header("Test")]
    [Tooltip("Coché : une barre de vie flotte au-dessus de sa tête. Seulement pour faire des essais.")]
    [SerializeField] private bool showHealthBar = false;

    [Header("Fuite")]
    [Tooltip("Vitesse de course, en m/s. Mets la même que le seuil de Running dans le Blend Tree.")]
    [SerializeField] private float runSpeed = 5.5f;
    [Tooltip("Distance maximale à laquelle il peut remarquer une arme, en mètres, si l'arme ne le précise pas " +
             "(sinon c'est la note de discrétion de l'arme qui compte : 24,5 m pour le Glock 17).")]
    [SerializeField] private float detectionDistance = 35f;
    [Tooltip("Champ de vision, en degrés.")]
    [SerializeField] private float fieldOfView = 200f;
    [Tooltip("Coché : il fuit dès qu'il voit une arme à la main, même baissée. Décoché : seulement si on le vise.")]
    [SerializeField] private bool fleesLoweredWeapon = true;
    [Tooltip("En dessous de cette distance, il remarque l'arme même si elle est dans son dos.")]
    [SerializeField] private float alwaysNoticeDistance = 4f;
    [Tooltip("À quelle distance de lui (en mètres) le rayon de visée doit passer pour qu'il se sente visé.")]
    [SerializeField] private float aimTolerance = 1.2f;
    [Tooltip("Temps de réaction (min, max) : il sursaute et regarde la menace avant de partir, en secondes.")]
    [SerializeField] private Vector2 reactionTime = new Vector2(0.2f, 0.6f);
    [Tooltip("Les passants à moins de cette distance de quelqu'un qui panique paniquent aussi.")]
    [SerializeField] private float panicSpreadRadius = 8f;
    [Tooltip("Distance à la menace à partir de laquelle il peut se calmer, en mètres.")]
    [SerializeField] private float calmDistance = 35f;
    [Tooltip("Temps sans être menacé avant de se calmer, en secondes.")]
    [SerializeField] private float calmDelay = 5f;

    [Header("Chute (ragdoll)")]
    [Tooltip("Vitesse du joueur (m/s) à partir de laquelle il fait tomber le passant en le percutant. 3 = en courant.")]
    [SerializeField] private float knockdownPlayerSpeed = 5f;
    [Tooltip("Vitesse d'une voiture (km/h) à partir de laquelle elle renverse le passant.")]
    [SerializeField] private float knockdownCarSpeedKmh = 10f;
    [Tooltip("Temps minimal au sol, en secondes.")]
    [SerializeField] private float minGroundTime = 1.5f;
    [Tooltip("Temps maximal au sol, en secondes (même si le corps bouge encore).")]
    [SerializeField] private float maxGroundTime = 8f;
    [Tooltip("État de l'Animator pour se relever quand il est sur le dos (optionnel).")]
    [SerializeField] private string getUpFromBackState = "GetUpBack";
    [Tooltip("État de l'Animator pour se relever quand il est sur le ventre (optionnel).")]
    [SerializeField] private string getUpFromFrontState = "GetUpFront";
    [Tooltip("État de marche / course de l'Animator (le Blend Tree).")]
    [SerializeField] private string locomotionState = "Locomotion";
    [Tooltip("Sans animation pour se relever : durée du passage du sol à debout, en secondes.")]
    [SerializeField] private float getUpBlendTime = 1f;

    [Header("Blessures")]
    [Tooltip("Dégâts d'un choc avec une voiture selon sa vitesse (km/h). Valeurs inspirées des statistiques réelles : " +
             "à 30 km/h on survit presque toujours, à 50 km/h c'est grave, au-delà de 60 km/h c'est presque toujours mortel.")]
    [SerializeField] private AnimationCurve carDamageBySpeed = new AnimationCurve(
        new Keyframe(10f, 5f), new Keyframe(20f, 15f), new Keyframe(30f, 30f), new Keyframe(40f, 50f),
        new Keyframe(50f, 70f), new Keyframe(60f, 95f), new Keyframe(80f, 150f));
    [Tooltip("Dégâts quand une roue roule sur le corps, par passage de roue.")]
    [SerializeField] private float runOverDamage = 35f;
    [Tooltip("Dégâts quand le joueur le renverse en courant.")]
    [SerializeField] private float shoveDamage = 3f;
    [Tooltip("Vitesse de choc (m/s) à partir de laquelle une chute ou un choc contre un mur blesse.")]
    [SerializeField] private float impactDamageThreshold = 7f;
    [Tooltip("Dégâts par m/s au-delà de ce seuil (doublés pour la tête).")]
    [SerializeField] private float impactDamagePerMs = 3f;
    [Tooltip("Blessé, il marche et court moins vite : vitesse minimale à 0 PV (0.55 = 55 % de sa vitesse normale).")]
    [Range(0.2f, 1f)]
    [SerializeField] private float injuredSpeedFactor = 0.55f;
    [Tooltip("Temps avant que le corps disparaisse après la mort, en secondes (0 = jamais).")]
    [SerializeField] private float corpseLifetime = 120f;

    [Header("Gravité")]
    [SerializeField] private float gravity = -20f;

    private static readonly List<PedestrianAI> all = new List<PedestrianAI>();
    public static IReadOnlyList<PedestrianAI> All => all;

    public State CurrentState => state;
    public bool IsDead => state == State.Dead;
    /// <summary>Vivant, au sol, il ne se relèvera pas (genou, agonie).</summary>
    public bool EstKO => blesse != null && blesse.HorsDeCombat && !IsDead;
    /// <summary>Son corps et ses blessures. Null avec l'ancien corps.</summary>
    public CorpsPNJ Corps => corps;
    public EtatBlesse Blesse => blesse;
    private CorpsPNJ corps;
    private EtatBlesse blesse;
    /// <summary>Position du corps (le bassin, même quand il est au sol en ragdoll).</summary>
    public Vector3 BodyPosition => ragdoll != null && ragdoll.IsValid ? ragdoll.Hips.position : transform.position + Vector3.up;
    /// <summary>Temps avant que le corps disparaisse tout seul après la mort (0 = jamais ; PedestrianSpawner s'en occupe alors).</summary>
    public float CorpseLifetime { get => corpseLifetime; set { corpseLifetime = value; if (value <= 0f && TryGetComponent<DisparitionDesCorps>(out var d)) d.Apres = 0f; } }

    /// <summary>
    /// Zone où le passant a le droit de marcher (vue de dessus, la hauteur est ignorée).
    /// Il ne choisit jamais de destination en dehors et refuse d'y entrer, même en fuyant.
    /// </summary>
    public void SetWalkArea(Bounds area)
    {
        walkArea = area;
        hasWalkArea = true;
    }

    private Bounds walkArea;
    private bool hasWalkArea;

    /// <summary>Un autre script le fait marcher (salut, poste, conversation). Il continue de surveiller les dangers. À redemander à chaque image.</summary>
    public void Prendre() => prisJusqua = Time.frameCount + 1;
    private bool Pris => Time.frameCount <= prisJusqua;
    /// <summary>L'envoie là, en contournant les obstacles, tant qu'il n'a pas peur. À redemander à chaque image. Vrai : il y est.</summary>
    public bool Aller(Vector3 ou, float vitesse, float pres, Vector3 face = default)
    {
        if (state is not (State.Walking or State.Idle) || corps != null && (!corps.Debout || !blesse.PeutAgir || suite != null && suite.Dirige || secours != null && secours.EnCours)) return false;
        Prendre();
        Vector3 d = Flat(ou - transform.position);
        bool arrive = d.magnitude < pres;
        Locomote(arrive ? Vector3.zero : SteerThrottled(d.normalized, Mathf.Min(1.5f, d.magnitude)), arrive ? 0f : vitesse * InjuryFactor, walkTurnTime, Time.deltaTime, arrive ? face : default);
        return arrive;
    }
    private int prisJusqua = -1;

    // Distance (vue de dessus) entre un point et la zone de marche : 0 si le point est dedans
    private float DistanceOutsideArea(Vector3 p)
    {
        if (!hasWalkArea) return 0f;
        float dx = Mathf.Max(walkArea.min.x - p.x, 0f, p.x - walkArea.max.x);
        float dz = Mathf.Max(walkArea.min.z - p.z, 0f, p.z - walkArea.max.z);
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    private Vector3 ClampToArea(Vector3 p)
    {
        if (!hasWalkArea) return p;
        p.x = Mathf.Clamp(p.x, walkArea.min.x, walkArea.max.x);
        p.z = Mathf.Clamp(p.z, walkArea.min.z, walkArea.max.z);
        return p;
    }

    private static readonly int SpeedHash = Animator.StringToHash("Speed");
    private static readonly int GroundedHash = Animator.StringToHash("Grounded");
    private static readonly int CrouchHash = Animator.StringToHash("Crouch");
    private static readonly RaycastHit[] hitBuffer = new RaycastHit[16];
    private static ThirdPersonController player;

    private CharacterController controller;
    private HumanoidRagdoll ragdoll;
    private Sante health;
    private State state = State.Walking;
    private float nextImpactDamageTime, nextRunOverTime;
    private float lastShotTime = float.NegativeInfinity;
    private Vector3 lastShotDirection;

    // Déplacement
    private float myWalkSpeed, myRunSpeed;
    private float currentSpeed, verticalSpeed, turnVelocity;
    private Vector3 pushVelocity;
    private float avoidSide = 1f;

    // Évitement d'obstacles : recalculé quelques fois par seconde seulement (raycasts coûteux), pas à chaque image
    private const float SteerInterval = 0.1f;
    private float nextSteerTime;
    private Vector3 steerDesired, steerResult;

    // Balade
    private Vector3 home, destination;
    private float pauseEnd, nextLookTime;
    private Vector3 lookDirection;
    private Vector3 progressCheckPosition;
    private float progressCheckTime;

    // Fuite
    private Vector3 threatPosition;
    private float lastThreatTime = float.NegativeInfinity;
    private float reactionEnd;
    private float nextThreatCheck;
    private bool panicAfterGetUp;

    // Chute
    private State stateBeforeFall;
    private float fallTime, settledSince, getUpTime;
    private bool getUpAnimated;
    private int getUpBackHash, getUpFrontHash, locomotionHash;

    // Animator
    private Transform modelTransform;
    private Vector3 modelLocalPosition;
    private Quaternion modelLocalRotation;
    private RuntimeAnimatorController knownController;
    private readonly HashSet<int> animatorParameters = new HashSet<int>();

    private void Reset()
    {
        var cc = GetComponent<CharacterController>();
        cc.radius = 0.3f;
        cc.height = 1.8f;
        cc.skinWidth = 0.03f;
        cc.center = new Vector3(0f, 0.93f, 0f);
        cc.stepOffset = 0.35f;
    }

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        controller.minMoveDistance = 0f;
        ragdoll = GetComponent<HumanoidRagdoll>();

        // Vie et barre de vie (ajoutées automatiquement si elles manquent)
        if (!TryGetComponent(out health)) health = gameObject.AddComponent<Sante>();
        if (showHealthBar && !TryGetComponent<HealthBar>(out _)) gameObject.AddComponent<HealthBar>();
        health.HorsDeCombat += (_, _) => Die();
        ragdoll.Impact += OnRagdollImpact;

        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (corpsRealiste && animator != null && animator.isHuman)
        {
            blesse = EtatBlesse.Equiper(gameObject);
            corps = blesse.Corps;
            if (!corps.Valide) { corpsRealiste = false; (corps, blesse) = (null, null); }
            else
            {
                blesse.Blessures.Touche += SurBalle;
                if (TryGetComponent(out reaction)) reaction.Decouvre += Comprendre;
            }
        }
        if (animator != null && corps == null)
        {
            animator.applyRootMotion = false;
            // Hors écran, l'Animator ne recalcule plus les os (le passant continue de se déplacer normalement)
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            if (!animator.TryGetComponent<RootMotionBlocker>(out _))
                animator.gameObject.AddComponent<RootMotionBlocker>();
            if (animator.transform != transform && animator.transform.IsChildOf(transform))
            {
                modelTransform = animator.transform;
                modelLocalPosition = modelTransform.localPosition;
                modelLocalRotation = modelTransform.localRotation;
            }
        }

        // Chaque passant a sa propre allure
        myWalkSpeed = walkSpeed * Random.Range(1f - speedVariation, 1f + speedVariation);
        myRunSpeed = runSpeed * Random.Range(1f - speedVariation * 0.5f, 1f + speedVariation * 0.5f);
        nextThreatCheck = Time.time + Random.Range(0f, 0.2f); // étale les vérifications entre passants
        nextSteerTime = Time.time + Random.Range(0f, SteerInterval);
    }

    private void Start()
    {
        home = transform.position;
        lookDirection = transform.forward;
        getUpBackHash = FindState(getUpFromBackState);
        getUpFrontHash = FindState(getUpFromFrontState);
        locomotionHash = FindState(locomotionState);
        if (player == null) player = FindAnyObjectByType<ThirdPersonController>();

        // Certains commencent par une pause, pour ne pas partir tous en même temps
        if (Random.value < 0.4f) StartPause();
        else PickDestination();
    }

    private void OnEnable() => all.Add(this);
    private void OnDisable() => all.Remove(this);

    // ------------------------------------------------------------------
    // Boucle principale
    // ------------------------------------------------------------------

    private void Update()
    {
        float dt = Time.deltaTime;
        if (corps != null && !SuivreLeCorps()) return;

        switch (state)
        {
            case State.Dead:
                return;

            case State.Ragdoll:
                UpdateRagdoll();
                return;

            case State.GettingUp:
                Locomote(Vector3.zero, 0f, walkTurnTime, dt);
                UpdateGettingUp();
                break;

            case State.Fleeing:
                CheckThreats();
                UpdateFlee(dt);
                break;

            case State.Idle:
                CheckThreats();
                if (state == State.Idle && !Pris) UpdateIdle(dt);
                break;

            default:
                CheckThreats();
                if (state == State.Walking && !Pris) UpdateWalk(dt);
                break;
        }

        UpdateAnimator(dt);
    }

    private void LateUpdate()
    {
        // Le modèle reste collé à la capsule
        if (modelTransform != null && state != State.Ragdoll)
            modelTransform.SetLocalPositionAndRotation(modelLocalPosition, modelLocalRotation);
    }

    // ------------------------------------------------------------------
    // Nouveau corps : c'est lui qui dit s'il est debout, au sol ou mort
    // ------------------------------------------------------------------

    // Faux : il n'est pas maître de lui, il n'y a rien à décider
    private bool SuivreLeCorps()
    {
        if (blesse.Actuel == EtatDuCorps.Mort)
        {
            if (state == State.Dead) return false;
            state = State.Dead; // DisparitionDesCorps le retire, loin des yeux du joueur
            return false;
        }
        switch (corps.Actuelle)
        {
            case CorpsPNJ.Phase.Effondre:
                NoterLaChute();
                state = State.Ragdoll;
                // Les deux jambes touchées : il se traîne loin du danger
                if (corps.Allonge && blesse.Rampe && !blesse.HorsDeCombat && Time.time - lastThreatTime < 20f && (suite == null || !suite.Dirige)) corps.Avancer(Flat(transform.position - threatPosition), 0.4f);
                return false;
            case CorpsPNJ.Phase.SeReleve:
                state = State.GettingUp;
                return false;
        }
        if (state == State.Ragdoll || state == State.GettingUp) RepartirDebout();
        if (suite == null) TryGetComponent(out suite);
        if (suite != null && suite.Dirige) return false; // la douleur décide pour lui
        if (secours == null) TryGetComponent(out secours);
        if (secours != null && secours.EnCours) return false; // il aide un ami
        if (blesse.PeutAgir) return true;
        corps.Avancer(Vector3.zero, 0f);
        return false;
    }

    private void NoterLaChute()
    {
        if (state == State.Ragdoll || state == State.GettingUp) return;
        stateBeforeFall = state == State.Fleeing ? State.Fleeing : State.Walking;
        fallTime = Time.time;
        pushVelocity = Vector3.zero;
        currentSpeed = 0f;
    }

    // Une balle : il sait d'où vient le danger
    private void SurBalle(ImpactBalle i, ResultatImpact r)
    {
        if (i.tireur == null || i.tireur == gameObject) return;
        tireur = i.tireur;
        if (reaction == null || reaction.Actuelle != ReactionBalle.Etape.Flottement) Comprendre();
    }

    private ReactionBalle reaction;
    private SuiteBlesse suite;
    private Secouriste secours;
    private GameObject tireur;

    // Il n'a peur de la balle qu'au moment où il la sent
    private void Comprendre()
    {
        if (tireur == null) return;
        Panic(tireur.transform.position, true);
        if (!corps.Debout) panicAfterGetUp = true; // la peur ne passe pas pendant qu'il se relève
        menace = tireur;
        tireur = null;
    }

    private GameObject menace;
    /// <summary>Il a vu le tireur : il s'y attend.</summary>
    public bool ARepere(GameObject qui) => qui != null && menace != null && (state == State.Fleeing || panicAfterGetUp) && Time.time - lastThreatTime < 20f
        && (menace == qui || menace.transform.IsChildOf(qui.transform) || qui.transform.IsChildOf(menace.transform));

    // Couché, une voiture arrive sur lui : son corps redevient physique, les roues passent vraiment dessus
    private void CheckCarAuSol()
    {
        if (corps == null || !corps.Allonge && !corps.EnChute) return;
        Vector3 bassin = ragdoll.Hips.position;
        foreach (var vehicle in EnterableVehicle.All)
        {
            var body = vehicle.Car.Body;
            if (body == null || vehicle.BodyCollider == null || body.linearVelocity.sqrMagnitude < 0.3f) continue;
            Vector3 ecart = Flat(bassin - vehicle.ClosestBodyPoint(bassin));
            if (ecart.magnitude > 1.1f + body.linearVelocity.magnitude * 0.1f || Vector3.Dot(body.linearVelocity, ecart) < 0f && ecart.magnitude > 0.3f) continue;
            corps.Effondrer(Vector3.zero, 1f, 1f, 0f, false);
            return;
        }
    }

    // Un très gros choc tue, au lieu de laisser une minute d'agonie
    private void Blesser(float degats)
    {
        if (corps != null && degats >= health.PointsDeVie + 25f) health.Tuer();
        else health.RecevoirDegats(degats);
    }

    // Les voitures vont vite : on vérifie au rythme de la physique
    private void FixedUpdate()
    {
        if (state == State.Ragdoll) CheckCarAuSol();
        if (state == State.Ragdoll || state == State.Dead) CheckRunOver();
        else CheckCarImpact();
    }

    // ------------------------------------------------------------------
    // Balade
    // ------------------------------------------------------------------

    private void UpdateWalk(float dt)
    {
        Vector3 toDestination = Flat(destination - transform.position);
        if (toDestination.magnitude < 0.8f)
        {
            if (Random.value < pauseChance) StartPause();
            else PickDestination();
            Locomote(Vector3.zero, 0f, walkTurnTime, dt);
            return;
        }

        Vector3 direction = SteerThrottled(toDestination.normalized, 1.5f);
        Locomote(direction, myWalkSpeed * InjuryFactor, walkTurnTime, dt);

        // Coincé (contre un obstacle qu'il n'arrive pas à contourner) : il change d'idée
        if (Time.time - progressCheckTime > 2.5f)
        {
            if (Flat(transform.position - progressCheckPosition).magnitude < 0.5f) PickDestination();
            progressCheckPosition = transform.position;
            progressCheckTime = Time.time;
        }
    }

    private void StartPause()
    {
        state = State.Idle;
        pauseEnd = Time.time + Random.Range(pauseDuration.x, pauseDuration.y);
        nextLookTime = Time.time + Random.Range(0.5f, 2f);
        lookDirection = transform.forward;
    }

    private void UpdateIdle(float dt)
    {
        // De temps en temps, il tourne la tête et le corps pour regarder ailleurs
        if (Time.time > nextLookTime)
        {
            float angle = Random.Range(40f, 130f) * (Random.value < 0.5f ? -1f : 1f);
            lookDirection = Quaternion.Euler(0f, angle, 0f) * transform.forward;
            nextLookTime = Time.time + Random.Range(1.5f, 4f);
        }

        Locomote(Vector3.zero, 0f, 0.6f, dt, lookDirection);

        if (Time.time > pauseEnd) PickDestination();
    }

    // Par forte chaleur, le trottoir à l'ombre ; en hiver, celui au soleil
    private Vector3 CoteVoulu(Vector3 ou)
    {
        Vector3 mieux = ClampToArea(OmbreTrottoir.Choisir(ou, transform.position));
        if (mieux == ou || !FindGround(mieux, out float sol)) return ou;
        mieux.y = sol;
        return mieux;
    }

    private void PickDestination()
    {
        state = State.Walking;
        progressCheckPosition = transform.position;
        progressCheckTime = Time.time;

        Vector3 fallback = transform.position;
        bool hasFallback = false;
        for (int i = 0; i < 12; i++)
        {
            Vector2 offset = Random.insideUnitCircle * wanderRadius;
            Vector3 candidate = ClampToArea(home + new Vector3(offset.x, 0f, offset.y));
            if (Flat(candidate - transform.position).magnitude < 4f) continue;
            if (!FindGround(candidate, out float groundY)) continue; // pas de sol (bord du terrain)
            candidate.y = groundY;

            if (!hasFallback) { fallback = candidate; hasFallback = true; }

            // On préfère un endroit qu'on voit d'ici (pas derrière un mur)
            Vector3 eye = transform.position + Vector3.up * 1f;
            Vector3 to = candidate + Vector3.up * 1f - eye;
            if (!CastBlocked(eye, 0.25f, to.normalized, to.magnitude))
            {
                destination = CoteVoulu(candidate);
                return;
            }
        }

        if (hasFallback) destination = CoteVoulu(fallback);
        else StartPause(); // nulle part où aller : il attend
    }

    // ------------------------------------------------------------------
    // Fuite
    // ------------------------------------------------------------------

    private void CheckThreats()
    {
        if (Time.time < nextThreatCheck) return;
        nextThreatCheck = Time.time + 0.2f;

        Vector3 chest = transform.position + Vector3.up * 1.3f;
        foreach (var threat in AimThreat.All)
        {
            bool lowered = !threat.IsAiming && threat.ArmeSortie; // arme à la main, mais baissée
            if (!threat.IsAiming && !(lowered && fleesLoweredWeapon)) continue;

            Vector3 threatPos = threat.transform.position;
            float noticeDistance = threat.DistanceRemarquee > 0f ? threat.DistanceRemarquee : detectionDistance;
            noticeDistance = Mathf.Max(alwaysNoticeDistance, noticeDistance * SensMeteo.Vue);
            if (Vector3.Distance(threatPos, transform.position) > noticeDistance) continue;

            // Déjà en fuite : il suffit que la menace soit toujours là et visible pour continuer à fuir
            if (state == State.Fleeing)
            {
                if (HasLineOfSight(threat.transform))
                {
                    threatPosition = threatPos;
                    lastThreatTime = Time.time;
                    menace = threat.gameObject;
                }
                continue;
            }

            if (lowered)
            {
                // Personne ne le vise : il faut qu'il voie l'arme (pas de sixième sens dans le dos)
                if (Vector3.Angle(transform.forward, Flat(threatPos - transform.position)) < fieldOfView * 0.5f
                    && HasLineOfSight(threat.transform))
                {
                    Panic(threatPos, false);
                    menace = threat.gameObject;
                    return;
                }
                continue;
            }

            // Le rayon de visée passe-t-il près de lui ?
            Vector3 aimDir = threat.AimDirection.normalized;
            Vector3 toMe = chest - threat.AimOrigin;
            float along = Vector3.Dot(toMe, aimDir);
            if (along <= 0f) continue;
            if (Vector3.Dot(chest - threatPos, aimDir) <= 0f) continue; // il est derrière le tireur
            float miss = (toMe - aimDir * along).magnitude;
            if (miss > aimTolerance + along * 0.02f) continue;

            // Le voit-il ?
            Vector3 toThreat = Flat(threatPos - transform.position);
            bool close = toThreat.magnitude < alwaysNoticeDistance;
            bool inView = Vector3.Angle(transform.forward, toThreat) < fieldOfView * 0.5f;
            if (close || (inView && HasLineOfSight(threat.transform)))
            {
                Panic(threatPos, true);
                menace = threat.gameObject;
                return;
            }
        }
    }

    /// <summary>Le passant prend peur et s'enfuit loin de threatPos.</summary>
    public void Panic(Vector3 from, bool spreadToOthers)
    {
        if (state == State.Dead) return;
        threatPosition = from;
        lastThreatTime = Time.time;

        if (state == State.Ragdoll || state == State.GettingUp)
        {
            panicAfterGetUp = true;
            return;
        }
        if (state == State.Fleeing) return;

        state = State.Fleeing;
        reactionEnd = Time.time + Random.Range(reactionTime.x, reactionTime.y);

        // La panique se propage aux passants proches (mais pas en chaîne infinie)
        if (spreadToOthers)
        {
            foreach (var other in all)
            {
                if (other == this) continue;
                if (Vector3.Distance(other.transform.position, transform.position) <= panicSpreadRadius)
                    other.Panic(from, false);
            }
        }
    }

    private void UpdateFlee(float dt)
    {
        Vector3 fromThreat = Flat(transform.position - threatPosition);

        // Sursaut : il s'arrête et regarde la menace avant de partir
        if (Time.time < reactionEnd)
        {
            Locomote(Vector3.zero, 0f, 0.12f, dt, -fromThreat);
            return;
        }

        Vector3 away = fromThreat.sqrMagnitude > 0.01f ? fromThreat.normalized : transform.forward;
        Vector3 direction = SteerThrottled(away, 2.5f);
        Locomote(direction, myRunSpeed * InjuryFactor, 0.15f, dt);

        if (fromThreat.magnitude > calmDistance && Time.time - lastThreatTime > calmDelay)
        {
            // Il se calme et reprend sa balade là où il est arrivé
            home = transform.position;
            PickDestination();
        }
    }

    // ------------------------------------------------------------------
    // Chute et relevé
    // ------------------------------------------------------------------

    /// <summary>Appelé par ThirdPersonController quand le joueur touche ce passant.</summary>
    public void OnHitByPlayer(ThirdPersonController by)
    {
        if (state == State.Ragdoll || state == State.GettingUp || state == State.Dead) return;

        Vector3 push = Flat(transform.position - by.transform.position);
        if (by.CurrentSpeed >= knockdownPlayerSpeed)
        {
            // Bousculé au niveau du torse : les pieds restent, le haut part, il bascule en arrière
            KnockDown(by.transform.forward * (by.CurrentSpeed * 0.8f) + Vector3.up * 0.5f, 0.25f, 1f);
            Blesser(shoveDamage);
        }
        else if (push.sqrMagnitude > 0.0001f)
        {
            // Simple bousculade en marchant : il fait un pas de côté
            pushVelocity = push.normalized * 1.2f;
        }
    }

    /// <summary>Vitesse de marche ou de course réduite par les blessures.</summary>
    private float InjuryFactor => corps != null ? 1f : Mathf.Lerp(injuredSpeedFactor, 1f, health.Proportion); // avec le nouveau corps, c'est la zone touchée qui ralentit

    private void CheckCarImpact()
    {
        Vector3 center = transform.position + Vector3.up * 0.9f;
        foreach (var vehicle in EnterableVehicle.All)
        {
            var body = vehicle.Car.Body;
            var carCollider = vehicle.BodyCollider;
            if (body == null || carCollider == null) continue;

            Vector3 velocity = body.linearVelocity;
            float speed = velocity.magnitude;
            if (speed < 1f) continue;

            Vector3 closest = vehicle.ClosestBodyPoint(center);
            Vector3 offset = center - closest;
            float distance = offset.magnitude;
            // Marge : la distance que la voiture parcourt en un pas de physique (le choc a lieu juste avant le contact)
            float margin = controller.radius + speed * Time.fixedDeltaTime + 0.05f;
            if (distance > margin) continue;
            if (distance > 0.01f && Vector3.Dot(velocity, offset) <= 0f) continue; // la voiture s'éloigne

            float kmh = speed * 3.6f;
            if (kmh < knockdownCarSpeedKmh)
            {
                // Touché au pas : il pose les mains sur le capot, recule et proteste, sans tomber
                pushVelocity = Flat(velocity).normalized * Mathf.Max(1.0f, speed);
                if (!TryGetComponent(out MainsSurLeCapot mains)) mains = gameObject.AddComponent<MainsSurLeCapot>();
                if (mains.Commencer(vehicle)) Percute?.Invoke(this, vehicle, kmh);
                if (state == State.Walking || state == State.Idle) { state = State.Idle; pauseEnd = Mathf.Max(pauseEnd, Time.time + 2.7f); nextLookTime = Time.time + 3f; lookDirection = Flat(vehicle.transform.position - transform.position).normalized; }
                return;
            }

            HitByCar(vehicle, velocity, kmh);
            return;
        }
    }

    // Un piéton percuté : le pare-chocs fauche les jambes, le haut du corps bascule vers le capot,
    // puis le corps est projeté. Plus la voiture va vite, plus il est projeté haut et loin.
    private void HitByCar(EnterableVehicle vehicle, Vector3 carVelocity, float kmh)
    {
        float speed = carVelocity.magnitude;
        Vector3 launch = carVelocity + Vector3.up * Mathf.Min(speed * 0.18f, 4f);
        KnockDown(launch, 1.05f, 0.35f);

        // La voiture perd un peu de vitesse en encaissant le choc (70 kg contre ~1 tonne)
        vehicle.Car.Body.AddForce(-carVelocity * (70f * 0.6f), ForceMode.Impulse);

        // Les témoins paniquent et fuient la voiture ; s'il survit, la victime aussi
        AlertNearby(vehicle.transform.position);
        panicAfterGetUp = true;
        threatPosition = vehicle.transform.position;
        lastThreatTime = Time.time;

        float degats = carDamageBySpeed.Evaluate(kmh) * Random.Range(0.85f, 1.15f);
        if (blesse != null) blesse.ResterAuSol(1f + degats * 0.05f);
        Blesser(degats);
        Percute?.Invoke(this, vehicle, kmh);
    }

    /// <summary>Une voiture vient de toucher un passant : lui, la voiture, sa vitesse en km/h.</summary>
    public static event System.Action<PedestrianAI, EnterableVehicle, float> Percute;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void OublierLesAbonnes() => Percute = null;

    // Chocs du corps pendant la chute (atterrissage, mur, poteau...)
    private void OnRagdollImpact(RagdollPart part, Collision collision)
    {
        if (Time.time - fallTime < 0.25f) return;        // le choc initial est déjà compté
        if (Time.time < nextImpactDamageTime) return;     // un même choc touche plusieurs morceaux à la fois
        if (collision.collider.transform.IsChildOf(transform)) return;

        float impactSpeed = collision.relativeVelocity.magnitude;
        if (impactSpeed < impactDamageThreshold) return;

        float damage = (impactSpeed - impactDamageThreshold) * impactDamagePerMs * (part.IsHead ? 2f : 1f);
        nextImpactDamageTime = Time.time + 0.2f;
        Blesser(damage);
    }

    // Une roue qui roule sur le corps au sol
    private void CheckRunOver()
    {
        if (Time.time < nextRunOverTime) return;
        foreach (var vehicle in EnterableVehicle.All)
        {
            if (vehicle.Car.SpeedKmh < 2f || !vehicle.Car.IsRunningOver(transform)) continue;

            nextRunOverTime = Time.time + 0.35f; // une roue = un passage
            float speedFactor = Mathf.Clamp(vehicle.Car.SpeedKmh / 20f, 0.6f, 1.5f);
            Blesser(runOverDamage * speedFactor);
            if (state != State.Dead) AlertNearby(vehicle.transform.position);
            return;
        }
    }

    private void AlertNearby(Vector3 dangerPosition)
    {
        foreach (var other in all)
        {
            if (other == this) continue;
            if (Vector3.Distance(other.transform.position, transform.position) <= panicSpreadRadius * 1.5f)
                other.Panic(dangerPosition, false);
        }
    }

    private void Die()
    {
        if (corps != null) return; // EtatBlesse le fait tomber : KO, agonie ou mort
        // Mort : il s'effondre (s'il était debout) et ne se relève plus.
        // Tué par balle : les jambes lâchent, le haut du corps part un peu dans le sens du tir.
        if (state != State.Ragdoll)
        {
            bool shot = Time.time - lastShotTime < 0.05f;
            Vector3 fall = shot ? Flat(lastShotDirection) * 1.2f : Flat(transform.forward) * 0.5f;
            KnockDown(fall, shot ? 0.1f : 1f, 1f);
        }
        state = State.Dead;
        if (corpseLifetime > 0f) Destroy(gameObject, corpseLifetime);
    }

    // ------------------------------------------------------------------
    // Balles
    // ------------------------------------------------------------------

    /// <summary>
    /// Quelle partie du corps la balle touche-t-elle ? Debout, le passant n'a qu'une capsule, plus large que lui :
    /// au-dessus des épaules, seule la vraie tête compte, sinon la balle passe à côté.
    /// </summary>
    public ZoneTouchee ZoneDe(Collider hitCollider, Vector3 point, Vector3 direction)
    {
        // Au sol (ragdoll) : on sait exactement quel morceau est touché
        if (hitCollider.TryGetComponent<RagdollPart>(out var part)) return part.IsHead ? ZoneTouchee.Tete : ZoneTouchee.Corps;

        direction.Normalize();
        if (ragdoll.IsValid && ragdoll.Head != null)
        {
            // L'os de la tête est à la base du crâne : le centre de la tête est environ 9 cm plus haut
            Vector3 headCenter = ragdoll.Head.position + Vector3.up * 0.09f;
            Vector3 toHead = headCenter - point;
            float along = Mathf.Max(0f, Vector3.Dot(toHead, direction));
            Vector3 closest = point + direction * along;
            if ((closest - headCenter).sqrMagnitude <= HeadRadius * HeadRadius) return ZoneTouchee.Tete;
            return closest.y > ragdoll.Head.position.y - 0.03f ? ZoneTouchee.ACote : ZoneTouchee.Corps;
        }

        float height01 = (point.y - transform.position.y) / Mathf.Max(0.5f, controller.height);
        return height01 > 0.86f ? ZoneTouchee.Tete : ZoneTouchee.Corps;
    }

    private const float HeadRadius = 0.125f;

    /// <summary>Touché par une balle. Les dégâts sont déjà calculés par l'arme (zone et distance comprises).</summary>
    public void ToucheParBalle(in ImpactBalle impact)
    {
        Vector3 push = impact.direction * impact.poussee;
        if (state == State.Dead)
        {
            ragdoll.AddImpulseAtPoint(impact.point, push); // un corps au sol bouge sous l'impact
            return;
        }

        lastShotTime = Time.time;
        lastShotDirection = impact.direction;
        health.RecevoirDegats(impact.degats, impact.tireur);

        if (health.EstHorsDeCombat)
        {
            ragdoll.AddImpulseAtPoint(impact.point, push);
            return;
        }

        // Blessé : il encaisse le choc, puis panique et fuit le tireur
        if (state == State.Ragdoll) ragdoll.AddImpulseAtPoint(impact.point, push);
        else pushVelocity += Flat(impact.direction) * 0.8f;
        if (impact.tireur != null) Panic(impact.tireur.transform.position, true);
    }

    /// <summary>Le passant tombe (ragdoll) avec cette vitesse de départ.</summary>
    public void KnockDown(Vector3 velocity) => KnockDown(velocity, 1f, 1f);

    /// <summary>
    /// Le passant tombe. lowRatio / highRatio : part de la vitesse donnée aux pieds / au haut du corps
    /// (voir HumanoidRagdoll.EnableRagdoll).
    /// </summary>
    public void KnockDown(Vector3 velocity, float lowRatio, float highRatio)
    {
        if (state == State.Dead) return;
        if (!ragdoll.IsValid)
        {
            pushVelocity = Flat(velocity);
            return;
        }
        if (corps != null)
        {
            if (!corps.Effondrer(velocity, lowRatio, highRatio, 0.25f)) return;
            NoterLaChute();
            state = State.Ragdoll;
            return;
        }

        if (state != State.Ragdoll && state != State.GettingUp)
            stateBeforeFall = state == State.Fleeing ? State.Fleeing : State.Walking;

        Vector3 walkVelocity = transform.forward * currentSpeed + pushVelocity;
        state = State.Ragdoll;
        fallTime = Time.time;
        settledSince = -1f;
        currentSpeed = 0f;
        verticalSpeed = 0f;
        pushVelocity = Vector3.zero;
        controller.enabled = false;
        ragdoll.EnableRagdoll(velocity, lowRatio, highRatio, walkVelocity);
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

    private void StartGetUp()
    {
        Transform hips = ragdoll.Hips;
        bool faceUp = ragdoll.IsFaceUp;

        // Sur le dos, il se relève face à ses pieds ; sur le ventre, face à sa tête
        Vector3 headToHips = Flat(hips.position - ragdoll.Head.position);
        Vector3 forward = faceUp ? headToHips : -headToHips;
        if (forward.sqrMagnitude < 0.0001f) forward = Flat(transform.forward);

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

        controller.enabled = true;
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

        state = State.GettingUp;
        getUpTime = Time.time;
    }

    private void UpdateGettingUp()
    {
        float elapsed = Time.time - getUpTime;
        bool done;

        if (getUpAnimated)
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
            {
                done = true; // l'Animator Controller est déjà reparti tout seul vers la marche
            }
        }
        else
        {
            done = !ragdoll.IsBlending;
        }

        if (done) RepartirDebout();
    }

    private void RepartirDebout()
    {
        bool stillScared = panicAfterGetUp || (stateBeforeFall == State.Fleeing && Time.time - lastThreatTime < calmDelay);
        panicAfterGetUp = false;
        if (stillScared)
        {
            state = State.Fleeing;
            reactionEnd = Time.time; // pas de sursaut : il repart directement
        }
        else
        {
            // Il reprend sa marche vers là où il allait
            state = State.Walking;
            progressCheckPosition = transform.position;
            progressCheckTime = Time.time;
        }
    }

    // ------------------------------------------------------------------
    // Déplacement
    // ------------------------------------------------------------------

    /// <summary>Avance dans "direction" (zéro = s'arrêter), en se tournant d'abord vers elle.</summary>
    private void Locomote(Vector3 direction, float targetSpeed, float turnTime, float dt, Vector3 faceDirection = default)
    {
        if (corps != null) { Marcher(direction, targetSpeed, dt, faceDirection); return; }
        Vector3 face = direction.sqrMagnitude > 0.0001f ? direction : faceDirection;
        float turnFactor = 1f;
        if (face.sqrMagnitude > 0.0001f)
        {
            float targetAngle = Mathf.Atan2(face.x, face.z) * Mathf.Rad2Deg;
            float angle = Mathf.SmoothDampAngle(transform.eulerAngles.y, targetAngle, ref turnVelocity, turnTime);
            transform.rotation = Quaternion.Euler(0f, angle, 0f);
            float gap = Mathf.Abs(Mathf.DeltaAngle(angle, targetAngle));
            turnFactor = Mathf.Clamp01(1f - (gap - 45f) / 90f); // ralentit dans les virages serrés
        }

        float goal = direction.sqrMagnitude > 0.0001f ? targetSpeed * turnFactor : 0f;
        float rate = goal > currentSpeed ? acceleration : acceleration * 2.5f;
        currentSpeed = Mathf.MoveTowards(currentSpeed, goal, rate * dt);

        pushVelocity = Vector3.MoveTowards(pushVelocity, Vector3.zero, 4f * dt);

        if (controller.isGrounded && verticalSpeed < 0f) verticalSpeed = -2f;
        else verticalSpeed += gravity * dt;

        Vector3 velocity = transform.forward * currentSpeed + pushVelocity + Vector3.up * verticalSpeed;
        controller.Move(velocity * dt);
    }

    // Nouveau corps : on dit où aller, il s'occupe des pas, des virages et de l'élan
    private void Marcher(Vector3 direction, float vitesse, float dt, Vector3 face)
    {
        currentSpeed = corps.Moteur.VitesseSol;
        if (pushVelocity.sqrMagnitude > 0.04f)
        {
            // Bousculé : il recule d'un vrai pas, sans se retourner
            corps.FaceVers = transform.forward;
            corps.Avancer(pushVelocity, pushVelocity.magnitude);
            corps.FaceVers = transform.forward;
            Vector3 manque = pushVelocity - Vector3.Project(corps.Moteur.Vitesse, pushVelocity);
            if (Vector3.Dot(manque, pushVelocity) > 0f) corps.Moteur.Pousser(manque * dt);
            pushVelocity = Vector3.MoveTowards(pushVelocity, Vector3.zero, 4f * dt);
            pousse = true;
            return;
        }
        if (pousse) { pousse = false; pushVelocity = Vector3.zero; corps.FaceVers = Vector3.zero; }
        corps.Avancer(direction, vitesse, face);
    }
    private bool pousse;

    /// <summary>
    /// Comme Steer, mais le résultat est réutilisé pendant SteerInterval secondes (un passant ne change pas d'avis
    /// 60 fois par seconde). Recalculé tout de suite si la direction voulue change beaucoup (nouvelle destination, fuite).
    /// </summary>
    private Vector3 SteerThrottled(Vector3 desired, float lookAhead)
    {
        if (Time.time >= nextSteerTime || Vector3.Dot(desired, steerDesired) < 0.95f)
        {
            steerDesired = desired;
            steerResult = Steer(desired, lookAhead);
            nextSteerTime = Time.time + SteerInterval;
        }
        return steerResult;
    }

    /// <summary>Direction voulue corrigée : contourne les obstacles, évite les autres, ne tombe pas d'un bord.</summary>
    private Vector3 Steer(Vector3 desired, float lookAhead)
    {
        Vector3 direction = Flat(desired + Separation());
        if (direction.sqrMagnitude < 0.0001f) direction = desired;
        direction.Normalize();

        if (IsDirectionFree(direction, lookAhead)) return direction;

        // On essaie de plus en plus sur le côté, en commençant par le côté choisi la dernière fois (évite d'hésiter)
        for (float angle = 30f; angle <= 150f; angle += 30f)
        {
            for (int s = 0; s < 2; s++)
            {
                float side = s == 0 ? avoidSide : -avoidSide;
                Vector3 candidate = Quaternion.Euler(0f, angle * side, 0f) * direction;
                if (IsDirectionFree(candidate, lookAhead))
                {
                    avoidSide = side;
                    return candidate;
                }
            }
        }
        return -direction;
    }

    private Vector3 Separation()
    {
        Vector3 push = Vector3.zero;
        Vector3 position = transform.position;

        foreach (var other in all)
        {
            if (other == this || other.state == State.Ragdoll || other.state == State.Dead) continue;
            Vector3 away = Flat(position - other.transform.position);
            float distance = away.magnitude;
            if (distance < 1.2f && distance > 0.001f)
                push += away / distance * (1.2f - distance) / 1.2f;
        }

        if (player != null && player.isActiveAndEnabled)
        {
            Vector3 away = Flat(position - player.transform.position);
            float distance = away.magnitude;
            if (distance < 1.5f && distance > 0.001f)
                push += away / distance * (1.5f - distance) / 1.5f;
        }

        return push * 1.5f;
    }

    private bool IsDirectionFree(Vector3 direction, float distance)
    {
        Vector3 origin = transform.position + Vector3.up * 1f;
        if (CastBlocked(origin, controller.radius * 0.9f, direction, distance)) return false;

        // Bord du terrain ou trou devant : on n'y va pas
        Vector3 ahead = transform.position + direction * 0.9f + Vector3.up * 0.5f;
        if (!FindGroundBelow(ahead, 2f, out float solDevant)) return false;
        // Plus de 20 cm d'eau : il n'entre pas
        if (Inondation.Refuse(transform, new Vector3(ahead.x, solDevant, ahead.z))) return false;

        // Zone de marche : on n'en sort pas (et si on est déjà dehors, on ne peut qu'y revenir)
        return DistanceOutsideArea(ahead) <= DistanceOutsideArea(transform.position) + 0.001f;
    }

    private bool CastBlocked(Vector3 origin, float radius, Vector3 direction, float distance)
    {
        int count = Physics.SphereCastNonAlloc(origin, radius, direction, hitBuffer, distance, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            var hit = hitBuffer[i];
            if (hit.collider.transform.IsChildOf(transform)) continue;
            if (hit.normal.y > 0.7f) continue; // sol ou pente douce
            if (hit.distance <= 0f) continue;   // déjà en contact au départ
            return true;
        }
        return false;
    }

    private bool HasLineOfSight(Transform target)
    {
        Vector3 eye = transform.position + Vector3.up * 1.6f;
        Vector3 to = target.position + Vector3.up * 1.5f - eye;
        int count = Physics.RaycastNonAlloc(eye, to.normalized, hitBuffer, to.magnitude, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            var t = hitBuffer[i].collider.transform;
            if (t.IsChildOf(transform) || t.IsChildOf(target)) continue;
            if (t.GetComponentInParent<PedestrianAI>() != null) continue; // les autres passants ne cachent pas la vue
            return false;
        }
        return true;
    }

    private bool FindGround(Vector3 point, out float groundY) => FindGroundBelow(point + Vector3.up * 2f, 5f, out groundY);

    private bool FindGroundBelow(Vector3 from, float distance, out float groundY)
    {
        groundY = from.y;
        int count = Physics.RaycastNonAlloc(from, Vector3.down, hitBuffer, distance, ~0, QueryTriggerInteraction.Ignore);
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

    private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

    // ------------------------------------------------------------------
    // Animator
    // ------------------------------------------------------------------

    private int FindState(string stateName)
    {
        if (animator == null || string.IsNullOrEmpty(stateName)) return 0;
        int shortHash = Animator.StringToHash(stateName);
        if (animator.HasState(0, shortHash)) return shortHash;
        int fullHash = Animator.StringToHash("Base Layer." + stateName);
        return animator.HasState(0, fullHash) ? fullHash : 0;
    }

    private void UpdateAnimator(float dt)
    {
        if (corps != null || animator == null || !animator.enabled || animator.runtimeAnimatorController == null) return;

        if (knownController != animator.runtimeAnimatorController)
        {
            knownController = animator.runtimeAnimatorController;
            animatorParameters.Clear();
            foreach (var p in animator.parameters) animatorParameters.Add(p.nameHash);
        }

        if (animatorParameters.Contains(SpeedHash)) animator.SetFloat(SpeedHash, currentSpeed, 0.1f, dt);
        if (animatorParameters.Contains(GroundedHash)) animator.SetBool(GroundedHash, controller.isGrounded);
        if (animatorParameters.Contains(CrouchHash)) animator.SetBool(CrouchHash, false);
    }

    private void OnDrawGizmosSelected()
    {
        if (!Application.isPlaying) return;
        Gizmos.color = state == State.Fleeing ? Color.red : Color.cyan;
        Gizmos.DrawLine(transform.position + Vector3.up * 0.1f, destination + Vector3.up * 0.1f);
        Gizmos.DrawWireSphere(destination, 0.3f);
        Gizmos.color = new Color(0f, 1f, 1f, 0.2f);
        Gizmos.DrawWireSphere(home, wanderRadius);
    }
}
