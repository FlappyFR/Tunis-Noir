using UnityEngine;

/// <summary>
/// Quand le choc est trop fort, le corps du joueur n'est plus animé : il tombe selon la physique, puis se relève (docs/DEPLACEMENT.md, partie 3).
///  - il s'effondre : chute de plus de 5 m, voiture à plus de 10 km/h, éjection, explosion, plus de 40 points de dégâts d'un coup ;
///  - chaque os garde la vitesse qu'il avait, l'impact est donné à l'endroit touché, les bras protègent la tête pendant 0,4 s ;
///  - une fois le bassin immobile, il se relève depuis le dos ou depuis le ventre, plus ou moins vite selon sa vie ;
///  - à 0 PV : hors de combat. Il ne se relève pas ; après « Respawn Delay » secondes, il revient avec toute sa vie.
/// La vie elle-même (segments, remplissage, soins) est gérée par Sante, son affichage par BarreDeVie.
///
/// Ajouté automatiquement au personnage par ThirdPersonController : rien à faire.
/// Le modèle doit être Humanoid (comme pour les passants).
/// </summary>
[RequireComponent(typeof(ThirdPersonController))]
public class PlayerRagdoll : MonoBehaviour
{
    [Header("Chute")]
    [Tooltip("Vitesse d'une voiture (km/h) à partir de laquelle elle renverse le joueur. En dessous, il est seulement bousculé.")]
    [SerializeField] private float knockdownCarSpeedKmh = 10f;
    [Tooltip("Au-delà de cette vitesse (km/h), il s'effondre d'un coup. En dessous, il résiste un peu plus longtemps.")]
    [SerializeField] private float vitesseEffondrement = 30f;
    [Tooltip("Dégâts reçus d'un seul coup qui le font tomber.")] [SerializeField] private float degatsQuiFontTomber = 40f;
    [Tooltip("Temps pendant lequel le corps résiste encore, en secondes.")] [SerializeField] private float muscles = 0.4f;

    [Header("Se relever")]
    [Tooltip("Temps minimal au sol, en secondes. Ensuite, bouger le stick suffit.")] [SerializeField] private float auSolMinimum = 0.8f;
    [Tooltip("Temps maximal, même si le corps bouge encore.")] [SerializeField] private float auSolMaximum = 8f;
    [Tooltip("Le bassin doit aller moins vite que ça (m/s) pendant ce temps (s).")] [SerializeField] private float vitesseImmobile = 0.3f;
    [SerializeField] private float tempsImmobile = 0.5f;
    [Tooltip("Durée du relevé, en secondes.")] [SerializeField] private float depuisLeVentre = 1.2f, depuisLeDos = 1.4f;
    [Tooltip("Raccord entre la pose au sol et l'animation, en secondes.")] [SerializeField] private float raccord = 0.3f;
    [Tooltip("En dessous de ces points de vie, il est plus lent.")] [SerializeField] private float blesse = 50f, tresBlesse = 25f;
    [SerializeField] private float lenteurBlesse = 1.3f, lenteurTresBlesse = 1.6f;

    [Header("Blessures")]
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
    [Tooltip("Temps au sol après un K.O., avant de se relever avec toute sa vie, en secondes.")]
    [SerializeField] private float respawnDelay = 5f;

    private enum State { Standing, Ragdoll, GettingUp, KnockedOut }

    /// <summary>Vrai tant que le joueur est au sol ou en train de se relever.</summary>
    public bool IsDown => state != State.Standing;
    /// <summary>Le corps est au sol, livré à la physique.</summary>
    public bool Effondre => state == State.Ragdoll || state == State.KnockedOut;
    /// <summary>Il se relève en ce moment.</summary>
    public bool SeReleve => state == State.GettingUp;
    /// <summary>Il s'est relevé (ou se relève) depuis le dos. Sinon depuis le ventre.</summary>
    public bool DepuisLeDos { get; private set; }
    /// <summary>Durée du dernier relevé, en secondes.</summary>
    public float DureeDuReleve { get; private set; }
    public HumanoidRagdoll Corps => ragdoll;
    /// <summary>Position du corps (le bassin quand il est au sol).</summary>
    public Vector3 BodyPosition => Effondre && ragdoll != null && ragdoll.IsValid ? ragdoll.Hips.position : transform.position + Vector3.up;
    public Sante Sante => health;

    /// <summary>Il vient de s'effondrer. / Il vient de se relever.</summary>
    public event System.Action CorpsEffondre, Releve;

    public static PlayerRagdoll Instance { get; private set; }

    private ThirdPersonController player;
    private CharacterController controller;
    private PlayerVehicleInteraction vehicles;
    private HumanoidRagdoll ragdoll;
    private Sante health;
    private Animator animator;
    private Transform modelTransform;
    private Vector3 modelLocalPosition;
    private Quaternion modelLocalRotation;
    private MoteurDeplacement moteur;
    private GestionnaireEtats etats;
    private AnimationCorps corps;
    private MainsIK mains;
    private Squelette squelette;
    private AdoucirMembres doux;
    private CommandesJoueur commandes;
    private Etat auSol, horsDeCombat, seRelever, vacille;

    private State state = State.Standing;
    private float fallTime, settledSince, premierContact, nextImpactDamageTime, nextRunOverTime, solSousLeCorps;
    private Quaternion capDepart;
    private Vector3 cheminFait;
    private bool plafondBas, blessureTenue;
    private float finDeLaMain;
    private GUIStyle koStyle;
    private static readonly RaycastHit[] hitBuffer = new RaycastHit[16];

    private void Awake()
    {
        Instance = this;
        player = GetComponent<ThirdPersonController>();
        controller = GetComponent<CharacterController>();
        vehicles = GetComponent<PlayerVehicleInteraction>();
        animator = player.Animator != null ? player.Animator : GetComponentInChildren<Animator>();
        moteur = GetComponent<MoteurDeplacement>();
        etats = GetComponent<GestionnaireEtats>();
        corps = GetComponent<AnimationCorps>();
        mains = GetComponent<MainsIK>();
        squelette = GetComponent<Squelette>();
        if (!TryGetComponent(out doux)) doux = gameObject.AddComponent<AdoucirMembres>();
        commandes = GetComponent<CommandesJoueur>();

        if (!TryGetComponent(out ragdoll)) ragdoll = gameObject.AddComponent<HumanoidRagdoll>();
        ragdoll.SuivreLesOs = true;
        ragdoll.Impact += OnRagdollImpact;

        if (!TryGetComponent(out health)) health = gameObject.AddComponent<Sante>();
        health.HorsDeCombat += OnKnockedOut;
        health.SanteChangee += OnSanteChangee;
        // Barre de vie, effets et soins : ajoutés tout seuls s'ils manquent
        if (!TryGetComponent<BarreDeVie>(out _)) gameObject.AddComponent<BarreDeVie>();
        if (!TryGetComponent<EffetsSante>(out _)) gameObject.AddComponent<EffetsSante>();
        if (!TryGetComponent<SoinsJoueur>(out _)) gameObject.AddComponent<SoinsJoueur>();
        if (!TryGetComponent<PanneauDeTest>(out _)) gameObject.AddComponent<PanneauDeTest>();

        if (animator != null && animator.transform != transform && animator.transform.IsChildOf(transform))
        {
            modelTransform = animator.transform;
            modelLocalPosition = modelTransform.localPosition;
            modelLocalRotation = modelTransform.localRotation;
        }

        var rien = new Poids(0f, 0f, 0f, 0f);
        auSol = new Etat("Corps effondré", Priorites.CorpsEffondre) { PiloteLeCorps = true, PrendLeHaut = true, IK = rien };
        horsDeCombat = new Etat("Hors de combat", Priorites.HorsDeCombat) { PiloteLeCorps = true, PrendLeHaut = true, IK = rien };
        seRelever = new Etat("Se relever", Priorites.SeRelever) { PiloteLeCorps = true, PrendLeHaut = true, DelaiDuHaut = 0.1f, IK = new Poids(1f, 0.5f, 1f, 0f), Fin = FinDuReleve };
        vacille = new Etat("Vacille", Priorites.SeRelever) { Duree = 1f, FinAutomatique = true, PiloteLeCorps = true, PrendLeHaut = true, IK = new Poids(1f, 0.3f, 1f, 0f), VerrouillerLesPieds = true, Fin = _ => corps.FinirLeGeste(0.35f) };
    }

    private void OnEnable() => Instance = this;

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (ragdoll != null) ragdoll.Impact -= OnRagdollImpact;
        if (health != null) { health.HorsDeCombat -= OnKnockedOut; health.SanteChangee -= OnSanteChangee; }
    }

    // ------------------------------------------------------------------
    // Boucle
    // ------------------------------------------------------------------

    private void FixedUpdate()
    {
        VerifierLaSortie();
        // Debout et à pied (pas en voiture) : une voiture peut le percuter
        if ((state == State.Standing || state == State.GettingUp) && player.enabled && controller.enabled)
            CheckCarImpact();
        else if (Effondre)
            CheckRunOver();
    }

    private void Update()
    {
        SeMettreAVaciller();
        switch (state)
        {
            case State.Ragdoll: UpdateRagdoll(); break;
            case State.GettingUp: UpdateGettingUp(); break;
            case State.KnockedOut:
                SuivreLeCorps();
                if (Time.time - fallTime > respawnDelay)
                {
                    health.RemettreANeuf();
                    StartGetUp();
                }
                break;
        }
        if (blessureTenue) TenirSaBlessure();
    }

    // ------------------------------------------------------------------
    // Chocs
    // ------------------------------------------------------------------

    private void CheckCarImpact()
    {
        Vector3 center = transform.position + Vector3.up * 0.9f;
        foreach (var vehicle in EnterableVehicle.All)
        {
            if (vehicle == null || vehicle.Car == null || (vehicle == evitee && Time.time < finEvitee)) continue;
            var body = vehicle.Car.Body;
            var carCollider = vehicle.BodyCollider;
            if (body == null || carCollider == null) continue;

            Vector3 velocity = body.linearVelocity;
            float speed = velocity.magnitude;
            if (speed < 1f) continue;

            Vector3 closest = vehicle.ClosestBodyPoint(center);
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
        // Choc léger : il se débat plus longtemps avant de tomber
        if (kmh < vitesseEffondrement) ragdoll.Muscles(muscles * 2f);

        // La voiture perd un peu de vitesse en encaissant le choc (70 kg contre ~1 tonne)
        vehicle.Car.Body.AddForce(-carVelocity * (70f * 0.6f), ForceMode.Impulse);

        // Les passants autour paniquent
        foreach (var pedestrian in PedestrianAI.All)
            if (pedestrian != null && Vector3.Distance(pedestrian.transform.position, transform.position) < 15f)
                pedestrian.Panic(vehicle.transform.position, false);

        health.RecevoirDegats(carDamageBySpeed.Evaluate(kmh) * Random.Range(0.85f, 1.15f), vehicle.gameObject);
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
        health.RecevoirDegats((impactSpeed - impactDamageThreshold) * impactDamagePerMs * (part.IsHead ? 2f : 1f));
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
            health.RecevoirDegats(runOverDamage * Mathf.Clamp(vehicle.Car.SpeedKmh / 20f, 0.6f, 1.5f), vehicle.gameObject);
            return;
        }
    }

    // Beaucoup de dégâts d'un seul coup, d'où qu'ils viennent : il tombe
    private void OnSanteChangee(float avant, float apres, float plafond)
    {
        // Une balle ne le fait pas tomber tant qu'il lui reste de la vie (docs/ZONES_DU_CORPS.md, partie 4)
        if (avant - apres > degatsQuiFontTomber && apres > 0f && !Effondre && !health.ParBalle) KnockDown(Vector3.zero, 1f, 1f);
    }

    // ------------------------------------------------------------------
    // S'effondrer
    // ------------------------------------------------------------------

    /// <summary>Il s'effondre, poussé à l'endroit touché (explosion, projectile lourd). impulsion en kg·m/s.</summary>
    public bool Effondrer(Vector3 point, Vector3 impulsion)
    {
        if (!Effondre && !KnockDown(Vector3.zero, 1f, 1f)) return false;
        ragdoll.AddImpulseAtPoint(point, impulsion);
        return true;
    }

    /// <summary>
    /// Le joueur tombe. Chaque os garde sa vitesse ; velocity s'y ajoute, plus ou moins selon la hauteur (voir HumanoidRagdoll.EnableRagdoll).
    /// </summary>
    public bool KnockDown(Vector3 velocity, float lowRatio, float highRatio)
    {
        if (ragdoll == null || !ragdoll.IsValid || Effondre) return false;
        // À moitié entré ou sorti d'une voiture : il en tombe
        if (!player.enabled && TryGetComponent(out EntreeSortie portiere)) portiere.Lacher();
        if (!player.enabled) return false; // en voiture

        Vector3 walkVelocity = Flat(transform.forward) * player.CurrentSpeed;
        state = State.Ragdoll; // avant de demander : un relevé en cours est interrompu et sait qu'il est retombé
        etats.Demander(auSol);
        blessureTenue = aVaciller = false;

        // Plus de commandes : ni marche, ni arme, ni voiture
        player.enabled = false;
        controller.enabled = false;
        if (vehicles != null) vehicles.enabled = false;

        fallTime = Time.time;
        vite = false;
        settledSince = premierContact = -1f;
        solSousLeCorps = transform.position.y;
        player.CameraFollowOverride = PointSuivi;
        ragdoll.EnableRagdoll(velocity, lowRatio, highRatio, walkVelocity);
        ragdoll.Muscles(health.EstHorsDeCombat ? 0.12f : muscles, !health.EstHorsDeCombat);
        CorpsEffondre?.Invoke();
        return true;
    }

    /// <summary>Debout tout de suite, sans geste (téléportation, essais).</summary>
    public void RemettreDebout()
    {
        blessureTenue = aVaciller = false;
        if (!IsDown) return;
        state = State.Standing;
        ragdoll.DisableRagdoll();
        if (modelTransform != null) modelTransform.SetLocalPositionAndRotation(modelLocalPosition, modelLocalRotation);
        player.CameraFollowOverride = null;
        controller.enabled = player.enabled = true;
        if (animator != null) animator.enabled = true;
        if (vehicles != null) vehicles.enabled = true;
        etats.ToutArreter();
        moteur.ChangerHauteur(moteur.Reglages.hauteurDebout);
        corps.FinirLeGeste(0.05f);
        Releve?.Invoke();
    }

    /// <summary>Il vient de sauter de cette voiture : elle passe à côté de lui sans le percuter.</summary>
    public void EviterLaVoiture(EnterableVehicle voiture, float secondes) => (evitee, finEvitee) = (voiture, Time.time + secondes);
    private EnterableVehicle evitee;
    private float finEvitee;

    /// <summary>Il n'est pas tombé, il est seulement couché : il se relève sans attendre.</summary>
    public void SeReleverVite() => vite = Effondre;
    private bool vite;

    /// <summary>Il quitte cette voiture en vol : son corps la traverse tant qu'il n'en est pas sorti, puis il peut la heurter. À appeler juste après KnockDown.</summary>
    public void SortirDe(GameObject voiture)
    {
        FinirDeSortir();
        var siens = new System.Collections.Generic.List<Collider>();
        foreach (var part in GetComponentsInChildren<RagdollPart>(true)) if (part.TryGetComponent(out Collider c)) siens.Add(c);
        foreach (var autre in voiture.GetComponentsInChildren<Collider>())
        {
            if (autre.isTrigger || !autre.enabled || autre is WheelCollider || autre.transform.IsChildOf(transform)) continue;
            foreach (var c in siens) { Physics.IgnoreCollision(c, autre, true); aTraverser.Add((c, autre)); }
        }
        debutDeSortie = Time.time;
    }
    private readonly System.Collections.Generic.List<(Collider corps, Collider voiture)> aTraverser = new System.Collections.Generic.List<(Collider, Collider)>();
    private float debutDeSortie;

    // Chaque os retrouve la tôle dès qu'il n'est plus dedans
    private void VerifierLaSortie()
    {
        if (aTraverser.Count == 0 || Time.time - debutDeSortie < 0.1f) return;
        bool tout = Time.time - debutDeSortie > 3f || !Effondre;
        for (int i = aTraverser.Count - 1; i >= 0; i--)
        {
            var (c, v) = aTraverser[i];
            if (c != null && v != null)
            {
                if (!tout && c.bounds.Intersects(v.bounds) && Physics.ComputePenetration(c, c.transform.position, c.transform.rotation, v, v.transform.position, v.transform.rotation, out _, out float dedans) && dedans > 0.005f) continue;
                Physics.IgnoreCollision(c, v, false);
            }
            aTraverser.RemoveAt(i);
        }
    }
    private void FinirDeSortir()
    {
        foreach (var (c, v) in aTraverser) if (c != null && v != null) Physics.IgnoreCollision(c, v, false);
        aTraverser.Clear();
    }

    /// <summary>Les chocs du corps ne blessent pas pendant ce temps (les dégâts de la chute sont déjà comptés).</summary>
    public void IgnorerLesChocs(float secondes) => nextImpactDamageTime = Mathf.Max(nextImpactDamageTime, Time.time + secondes);

    // La caméra suit la place des pieds sous le bassin : aucun à-coup quand il se relève
    private Vector3 PointSuivi()
    {
        Vector3 bassin = ragdoll.Hips.position;
        return new Vector3(bassin.x, Mathf.Max(solSousLeCorps, bassin.y - 0.95f), bassin.z);
    }

    private void SuivreLeCorps()
    {
        Vector3 bassin = ragdoll.Hips.position;
        float sol = FindGround(bassin, out float y, out _) ? y : bassin.y - 0.95f;
        solSousLeCorps = Mathf.Lerp(solSousLeCorps, sol, 1f - Mathf.Exp(-12f * Time.deltaTime));
        if (premierContact < 0f && bassin.y - sol < 0.5f) premierContact = Time.time;
    }

    private void UpdateRagdoll()
    {
        SuivreLeCorps();
        if (ragdoll.HipsSpeed < vitesseImmobile)
        {
            if (settledSince < 0f) settledSince = Time.time;
        }
        else settledSince = -1f;

        if (vite && Time.time - fallTime > 0.12f) { vite = false; StartGetUp(); return; }
        bool pose = premierContact >= 0f && Time.time - premierContact > auSolMinimum;
        bool immobile = settledSince >= 0f && Time.time - settledSince > tempsImmobile;
        bool insiste = ragdoll.HipsSpeed < 1f && commandes.VeutBouger();
        if ((pose && (immobile || insiste)) || Time.time - fallTime > auSolMaximum) StartGetUp();
    }

    private void OnKnockedOut(Sante personnage, GameObject auteur)
    {
        // Mort au volant : il s'affaisse sur son siège, puis se réveille
        if (state == State.Standing && vehicles != null && vehicles.IsInVehicle && TryGetComponent(out ReactionChocs assis) && assis.Assommer(respawnDelay, true)) return;
        // Mort debout (rare) ou en se relevant : il s'effondre
        if (state == State.Standing || state == State.GettingUp) KnockDown(Flat(transform.forward) * 0.5f, 1f, 1f);
        if (state == State.Ragdoll)
        {
            state = State.KnockedOut;
            fallTime = Time.time;
            etats.Demander(horsDeCombat);
        }
        else
        {
            health.RemettreANeuf(); // pas de ragdoll possible (modèle non Humanoid) : il reste debout
        }
    }

    // ------------------------------------------------------------------
    // Se relever
    // ------------------------------------------------------------------

    private void StartGetUp()
    {
        Transform hips = ragdoll.Hips;
        // Sur le côté, il bascule vers le plus proche
        DepuisLeDos = ragdoll.IsFaceUp;

        // Sur le dos, il se relève face à ses pieds ; sur le ventre, face à sa tête
        Vector3 headToHips = Flat(hips.position - ragdoll.Head.position);
        Vector3 forward = DepuisLeDos ? headToHips : -headToHips;
        if (forward.sqrMagnitude < 0.0001f) forward = Flat(transform.forward);
        if (forward.sqrMagnitude < 0.0001f) forward = Vector3.forward;

        Vector3 hipsPosition = hips.position;
        float groundY = FindGround(hipsPosition, out float y, out Vector3 normale) ? y : hipsPosition.y - 0.1f;
        ragdoll.DisableRagdoll();

        // L'objet racine rejoint le corps (sans que le corps ne bouge à l'écran)
        Quaternion hipsRotation = hips.rotation;
        capDepart = Quaternion.LookRotation(forward.normalized, Vector3.up);
        transform.SetPositionAndRotation(new Vector3(hipsPosition.x, groundY, hipsPosition.z), capDepart);
        if (modelTransform != null)
            modelTransform.SetLocalPositionAndRotation(modelLocalPosition, modelLocalRotation);
        hips.SetPositionAndRotation(hipsPosition, hipsRotation);
        moteur.ChangerHauteur(moteur.Reglages.hauteurAccroupi);
        Physics.SyncTransforms();

        player.CameraFollowOverride = null;
        plafondBas = !moteur.PlaceDebout();
        controller.enabled = true;
        player.enabled = true;
        etats.Terminer(auSol);
        etats.Terminer(horsDeCombat);
        if (animator != null) animator.enabled = true;
        state = State.GettingUp;

        float vie = health.PointsDeVie;
        float lenteur = vie < tresBlesse ? lenteurTresBlesse : vie <= blesse ? lenteurBlesse : 1f;
        DureeDuReleve = (DepuisLeDos ? depuisLeDos : depuisLeVentre) * lenteur;
        seRelever.Duree = DureeDuReleve;
        seRelever.IK = new Poids(0f, 0.5f, 1f, 0f);
        cheminFait = Vector3.zero;
        var geste = DepuisLeDos ? Geste.ReleverDos : Geste.ReleverVentre;
        var m = corps.Catalogue != null ? corps.Catalogue.De(geste)?.mesures : null;
        if (m == null || !etats.Demander(seRelever)) { Debout(); return; }
        moteur.AvancerAuSol(Vector3.zero); // mesure la pente dès maintenant
        corps.MelangerDepuisLaPose(raccord, true, normale);
        corps.InclinerAvecLeSol(1f);
        corps.Jouer(geste, raccord, m.duree / DureeDuReleve);
    }

    private void UpdateGettingUp()
    {
        if (!seRelever.EnCours) return;
        var m = corps.MesuresDuGeste;
        float t = corps.TempsDuGeste, part = m != null ? Mathf.Clamp01(t / m.duree) : 1f;
        if (m != null)
        {
            // Le corps avance du chemin de l'acteur
            Vector3 chemin = m.Chemin(t);
            bool sol = moteur.AvancerAuSol(capDepart * (chemin - cheminFait));
            cheminFait = chemin;
            transform.rotation = capDepart * Quaternion.Euler(0f, m.Cap(t), 0f);
            if (!sol && moteur.VitesseVerticale < -2f) { etats.Terminer(seRelever); return; } // le sol s'est dérobé
        }
        // Couché, tout le corps suit la pente ; debout, ce sont les pieds qui s'y adaptent
        float debout = Mathf.InverseLerp(0.3f, 0.7f, part);
        corps.InclinerAvecLeSol(1f - debout);
        seRelever.IK = new Poids(debout, 0.5f, 1f, 0f);
        mains.AppuyerAuSol();
        doux.Suivre(1f - Mathf.InverseLerp(0.8f, 0.98f, part));
        if (part > 0.45f && !blessureTenue && health.PointsDeVie <= blesse) { blessureTenue = true; finDeLaMain = Time.time + DureeDuReleve * 0.55f + 0.7f + (health.PointsDeVie < tresBlesse ? vacille.Duree : 0f); }

        // Pas la place de se redresser : il reste accroupi
        float tete = squelette.Tete.position.y + 0.18f - transform.position.y;
        if (plafondBas && tete > moteur.Reglages.hauteurAccroupi) { moteur.AccroupiVoulu = true; etats.Terminer(seRelever); return; }
        float h = Mathf.Clamp(tete, moteur.Reglages.hauteurAccroupi, moteur.Reglages.hauteurDebout);
        if (h > moteur.Hauteur && moteur.PlaceLibre(h)) moteur.ChangerHauteur(h);
        if (part >= 0.999f) etats.Terminer(seRelever);
    }

    private void FinDuReleve(bool interrompu)
    {
        mains.ToutLacher();
        if (state != State.GettingUp) return; // retombé
        Debout();
        if (!interrompu && health.PointsDeVie < tresBlesse && !moteur.AccroupiVoulu) aVaciller = true;
        corps.FinirLeGeste(moteur.AccroupiVoulu ? 0.35f : 0.25f);
    }
    private bool aVaciller;

    private void Debout()
    {
        // On rend la main au joueur
        if (vehicles != null) vehicles.enabled = true;
        state = State.Standing;
        Releve?.Invoke();
    }

    private void SeMettreAVaciller()
    {
        // Demandé une fois l'état précédent vraiment fini
        if (!aVaciller) return;
        aVaciller = false;
        if (state == State.Standing && etats.Demander(vacille)) corps.Jouer(Geste.Vaciller, 0.25f);
    }

    // Une main sur le flanc touché
    private void TenirSaBlessure()
    {
        if (Time.time > finDeLaMain || Effondre || !player.enabled) { blessureTenue = false; return; }
        if (squelette.Colonne.Length == 0) return;
        mains.PoserSurLeCorps(1, squelette.Colonne[0], new Vector3(0.04f, 0.07f, 0.125f), new Vector3(0.25f, 0.1f, 1f), new Vector3(-1f, -0.15f, 0.1f), 1f, 0.35f);
    }

    // ------------------------------------------------------------------
    // Interface
    // ------------------------------------------------------------------

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint) return;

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

    private bool FindGround(Vector3 point, out float groundY, out Vector3 normale)
    {
        groundY = point.y;
        normale = Vector3.up;
        int count = Physics.RaycastNonAlloc(point + Vector3.up * 0.3f, Vector3.down, hitBuffer, 5f, ~0, QueryTriggerInteraction.Ignore);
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
                normale = hit.normal.y > 0.7f ? hit.normal : Vector3.up;
            }
        }
        return best < float.PositiveInfinity;
    }

    private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
}
