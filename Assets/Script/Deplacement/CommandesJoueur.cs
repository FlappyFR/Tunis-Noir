using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Lit le clavier, la souris et la manette, et donne des ordres au corps du joueur (MoteurDeplacement et les gestes).
/// Aucune règle de déplacement ici.
///
/// Clavier (positions physiques, donc ZQSD sur AZERTY) :
///   Z Q S D se déplacer  |  Alt marcher (bascule)  |  Maj sprinter (maintenir)  |  Ctrl ou C s'accroupir (bascule)
///   Espace sauter, enjamber ou grimper (le jeu choisit) ; suspendu : remonter  |  suspendu, Ctrl ou C : lâcher
/// Manette : stick gauche (à moitié = marche), appui sur le stick gauche sprinter, appui sur le stick droit s'accroupir, A sauter ou grimper, B lâcher.
/// </summary>
[DefaultExecutionOrder(-8)] // après CommandesArmes (qui dit si le joueur vise), avant MoteurDeplacement
[RequireComponent(typeof(ThirdPersonController), typeof(MoteurDeplacement))]
[DisallowMultipleComponent]
public class CommandesJoueur : MonoBehaviour
{
    [Tooltip("Stick poussé moins loin que ça : marche. Au-delà : trot.")]
    [Range(0.3f, 0.95f)] [SerializeField] private float seuilDuTrot = 0.65f;

    /// <summary>Marche choisie avec la touche Alt.</summary>
    public bool MarcheChoisie { get; private set; }
    /// <summary>Direction brute demandée par le joueur (x = droite, y = avant).</summary>
    public Vector2 Stick { get; private set; }
    public bool SprintMaintenu { get; private set; }

    /// <summary>Le joueur pousse le stick ou une touche de direction. Marche aussi quand ce composant est désactivé (corps au sol).</summary>
    public bool VeutBouger()
    {
        if (!bouger.enabled) bouger.Enable();
        if (!fleches.enabled) fleches.Enable();
        return bouger.ReadValue<Vector2>().sqrMagnitude > 0.09f || !CommandesTelephone.Actif && fleches.ReadValue<Vector2>().sqrMagnitude > 0.09f;
    }

    /// <summary>La dernière commande donnée vient de la manette (et non du clavier ou de la souris).</summary>
    public static bool ALaManette { get; private set; }

    private ThirdPersonController personnage;
    private ThirdPersonCamera vue;
    private MoteurDeplacement moteur;
    private Telephone telephone;
    private InputAction bouger, fleches, marcher, sprinter, sprinterStick, accroupir, sauter, lacher, couvrir;
    private ACouvert couvert;
    private Nage nage;
    private Saut saut;
    private Grimper grimper;
    private Suspension suspension;
    private RattrapageBord rattrapage;
    private MonterEchelle echelle;
    private bool sprintDuStick;   // clic du stick gauche : le sprint reste jusqu'à ce que le stick revienne au centre
    private bool stickAuTrot;
    private bool sprintGagne, visait;

    private void Awake()
    {
        personnage = GetComponent<ThirdPersonController>();
        moteur = GetComponent<MoteurDeplacement>();

        bouger = new InputAction("Bouger", InputActionType.Value);
        bouger.AddCompositeBinding("2DVector")
            .With("Up", "<Keyboard>/w")        // « w » = touche Z sur un clavier AZERTY
            .With("Down", "<Keyboard>/s")
            .With("Left", "<Keyboard>/a")      // « a » = touche Q sur un clavier AZERTY
            .With("Right", "<Keyboard>/d");
        // Les flèches à part : elles sont au téléphone quand il est sorti
        fleches = new InputAction("BougerAuxFleches", InputActionType.Value);
        fleches.AddCompositeBinding("2DVector")
            .With("Up", "<Keyboard>/upArrow")
            .With("Down", "<Keyboard>/downArrow")
            .With("Left", "<Keyboard>/leftArrow")
            .With("Right", "<Keyboard>/rightArrow");
        bouger.AddBinding("<Gamepad>/leftStick");
        marcher = Bouton("Marcher", "<Keyboard>/leftAlt");
        sprinter = Bouton("Sprinter", "<Keyboard>/leftShift");
        sprinterStick = Bouton("SprinterStick", "<Gamepad>/leftStickPress");
        accroupir = Bouton("Accroupir", "<Keyboard>/leftCtrl", "<Keyboard>/c", "<Gamepad>/rightStickPress");
        sauter = Bouton("Sauter", "<Keyboard>/space", "<Gamepad>/buttonSouth");
        lacher = Bouton("Lacher", "<Gamepad>/buttonEast");
        couvrir = Bouton("ACouvert", "<Keyboard>/q", "<Gamepad>/rightShoulder"); // « q » = touche A sur un clavier AZERTY
    }

    private void Start()
    {
        saut = GetComponent<Saut>();
        grimper = GetComponent<Grimper>();
        suspension = GetComponent<Suspension>();
        rattrapage = GetComponent<RattrapageBord>();
        echelle = GetComponent<MonterEchelle>();
        couvert = GetComponent<ACouvert>();
        nage = GetComponent<Nage>();
        telephone = GetComponent<Telephone>();
    }

    private static InputAction Bouton(string nom, params string[] touches)
    {
        var action = new InputAction(nom, InputActionType.Button);
        foreach (var touche in touches) action.AddBinding(touche);
        return action;
    }

    private System.Collections.Generic.IEnumerable<InputAction> Toutes()
    {
        yield return bouger; yield return fleches; yield return marcher; yield return sprinter; yield return sprinterStick; yield return accroupir; yield return sauter; yield return lacher; yield return couvrir;
    }

    private void OnEnable()
    {
        sprintDuStick = false;
        foreach (var a in Toutes()) a.Enable();
    }

    private void OnDisable()
    {
        foreach (var a in Toutes()) a.Disable();
        Stick = Vector2.zero;
        SprintMaintenu = false;
    }

    private void OnDestroy() { foreach (var a in Toutes()) a.Dispose(); }

    private void Update()
    {
        bool telephoneSorti = telephone != null && telephone.Ouvert;
        Stick = Vector2.ClampMagnitude(bouger.ReadValue<Vector2>() + (CommandesTelephone.Actif ? Vector2.zero : fleches.ReadValue<Vector2>()), 1f);
        float force = Stick.magnitude;
        bool bouge = force > 0.1f;
        if (bouge && bouger.activeControl != null) ALaManette = bouger.activeControl.device is Gamepad;
        else if (Mouse.current != null && Mouse.current.delta.ReadValue().sqrMagnitude > 4f) ALaManette = false;

        if (marcher.WasPressedThisFrame()) MarcheChoisie = !MarcheChoisie;
        bool sAccroupit = accroupir.WasPressedThisFrame() && !personnage.AccroupiBloque;
        if ((sAccroupit || lacher.WasPressedThisFrame() && !CommandesTelephone.Garde(lacher)) && LacherPrise()) sAccroupit = false;
        if (sAccroupit && couvert != null && couvert.EnCours) { couvert.BasculerAccroupi(); sAccroupit = false; }
        bool dansLEau = nage != null && nage.EnCours;
        if (sAccroupit && !dansLEau) moteur.AccroupiVoulu = !moteur.AccroupiVoulu;

        if (sprinterStick.WasPressedThisFrame()) sprintDuStick = true;
        if (!bouge) sprintDuStick = false;
        SprintMaintenu = sprinter.IsPressed() || sprintDuStick;
        if (dansLEau) { Nager(); return; }

        // Stick à moitié : marche. Deux seuils, pour ne pas hésiter entre marche et trot
        stickAuTrot = force > (stickAuTrot ? seuilDuTrot - 0.08f : seuilDuTrot + 0.04f);
        // Viser et sprinter en même temps : la dernière commande donnée gagne
        if (personnage.AuPas && !visait) sprintGagne = false;
        if (sprinter.WasPressedThisFrame() || sprinterStick.WasPressedThisFrame()) sprintGagne = true;
        visait = personnage.AuPas;
        bool sprinte = SprintMaintenu && moteur.Souffle.PeutSprinter && (!personnage.AuPas || sprintGagne);
        if (telephoneSorti)
        {
            // Sprinter range le téléphone. Sinon il marche, même si la touche était déjà tenue en le sortant.
            if (bouge && (sprinter.WasPressedThisFrame() || sprinterStick.WasPressedThisFrame())) telephone.Ranger(true);
            else { sprinte = false; stickAuTrot = false; }
        }
        if (telephone != null && telephone.EnAppel) sprinte = false; // au téléphone : le trot au plus
        Allure allure = sprinte ? Allure.Sprint : MarcheChoisie || personnage.AuPas || !stickAuTrot ? Allure.Marche : Allure.Trot;

        // Une fois l'allure choisie, le stick ne règle plus que la petite marche du tout début de sa course
        float intensite = !bouge ? 0f : allure == Allure.Marche && !MarcheChoisie && !personnage.AuPas ? Mathf.Clamp(force / 0.5f, 0.35f, 1f) : 1f;
        moteur.Ordonner(DansLeMonde(Stick) * intensite, allure);
        moteur.FaceVers = DirectionDuCorps(allure);

        if (couvert != null)
        {
            if (couvrir.WasPressedThisFrame()) couvert.Demander(moteur.VitesseSol > 0.5f ? moteur.Vitesse : transform.forward, AvantDeLaVue());
            if (couvert.EnCours) couvert.Diriger(DansLeMonde(Stick), sprinter.WasPressedThisFrame() || sprinterStick.WasPressedThisFrame() || (SprintMaintenu && couvert.SprintRelache));
            if (couvert.EnCours && !SprintMaintenu) couvert.SprintRelache = true;
        }

        if (sauter.WasPressedThisFrame() && !CommandesTelephone.Garde(sauter))
        {
            if (telephoneSorti) telephone.Ranger(true);
            SauterOuGrimper();
        }
    }

    // Dans l'eau : le saut fait monter ou sortir, s'accroupir fait descendre ou plonger
    private void Nager()
    {
        moteur.Ordonner(DansLeMonde(Stick), Allure.Marche);
        moteur.FaceVers = Vector3.zero;
        bool descend = accroupir.IsPressed() || lacher.IsPressed(), monte = sauter.IsPressed();
        nage.Diriger(DirectionDeNage(), SprintMaintenu, (monte ? 1f : 0f) - (descend ? 1f : 0f));
        if (nage.Phase != PhaseNage.Surface) return;
        if (accroupir.WasPressedThisFrame() || lacher.WasPressedThisFrame()) nage.Plonger();
        else if (sauter.WasPressedThisFrame()) nage.Sortir();
    }

    // Sous l'eau, il va où regarde la caméra, vers le haut comme vers le bas. Elle est toujours un peu au-dessus de lui : 10° vers le bas veut dire « tout droit ».
    private Vector3 DirectionDeNage()
    {
        Vector3 plat = DansLeMonde(Stick);
        if (nage.Phase == PhaseNage.Surface || personnage.Vue == null || Stick.sqrMagnitude < 0.01f) return plat;
        float penche = Mathf.DeltaAngle(0f, personnage.Vue.eulerAngles.x) - 10f;
        penche = Mathf.Sign(penche) * Mathf.Max(0f, Mathf.Abs(penche) - 6f) * 1.15f;
        Vector3 avant = AvantDeLaVue(), droite = Vector3.Cross(Vector3.up, avant);
        return (Quaternion.AngleAxis(Mathf.Clamp(penche, -85f, 85f), droite) * avant * Stick.y + droite * Stick.x).normalized;
    }

    private void SauterOuGrimper()
    {
        if (couvert != null && couvert.EnCours) { couvert.Sauter(); return; }
        if (suspension != null && suspension.EnCours) { suspension.Remonter(); return; }
        if (echelle != null && (echelle.EnCours || (moteur.AuSol && echelle.Demander(moteur.DirectionVoulue.sqrMagnitude > 0.01f ? moteur.DirectionVoulue.normalized : transform.forward)))) return;
        if (nage != null && nage.DemanderPlongeon()) return;
        if (grimper != null && grimper.Demander()) return;
        if (rattrapage != null && !moteur.AuSol) rattrapage.DemanderUnElan();
        if (saut != null) saut.Demander();
    }

    // Suspendu ou à l'échelle : la touche fait lâcher. En l'air, il renonce seulement à s'accrocher.
    private bool LacherPrise()
    {
        if (suspension != null && suspension.EnCours) { suspension.Lacher(); return true; }
        if (echelle != null && echelle.EnCours) { echelle.Lacher(); return true; }
        if (rattrapage == null || moteur.AuSol && !rattrapage.EnCours) return false;
        bool tenait = rattrapage.EnCours;
        rattrapage.Refuser();
        return tenait;
    }

    /// <summary>Direction du stick, relative à la caméra, de longueur 1 (ou 0).</summary>
    public Vector3 DansLeMonde(Vector2 stick)
    {
        if (stick.sqrMagnitude < 0.01f) return Vector3.zero;
        Vector3 avant = AvantDeLaVue(), droite = Vector3.Cross(Vector3.up, avant);
        return (avant * stick.y + droite * stick.x).normalized;
    }

    public Vector3 AvantDeLaVue()
    {
        var oeil = personnage.Vue;
        if (oeil == null) return Vector3.forward;
        if (vue == null) vue = oeil.GetComponent<ThirdPersonCamera>();
        // Pendant qu'on regarde autour de soi, on continue d'aller dans la direction d'avant
        if (vue != null && vue.isActiveAndEnabled && vue.YawDuCorps != vue.Yaw) return Quaternion.Euler(0f, vue.YawDuCorps, 0f) * Vector3.forward;
        Vector3 avant = Vector3.ProjectOnPlane(oeil.forward, Vector3.up);
        if (avant.sqrMagnitude < 0.0001f) avant = Vector3.ProjectOnPlane(oeil.up, Vector3.up); // caméra à la verticale
        return avant.normalized;
    }

    // Arme levée : le corps suit la caméra. Sauf si on s'enfuit en courant vers l'arrière sans tirer :
    // personne ne court à reculons, on se retourne.
    private Vector3 DirectionDuCorps(Allure allure)
    {
        // En photo : il marche dans tous les sens en gardant son cadrage. À l'arrêt, PivotSurPlace le tourne.
        if (personnage.Cadre) return moteur.DirectionVoulue.sqrMagnitude < 0.0001f && moteur.VitesseSol < 0.3f ? Vector3.zero : AvantDeLaVue();
        if (!personnage.FaceALaCamera || allure == Allure.Sprint) return Vector3.zero;
        // À l'arrêt, les pieds restent en place : le torse suit la visée, et PivotSurPlace tourne le corps si besoin
        if (moteur.DirectionVoulue.sqrMagnitude < 0.0001f && moteur.VitesseSol < 0.3f) return transform.forward;
        Vector3 avant = AvantDeLaVue();
        bool court = allure != Allure.Marche && !personnage.TirRecent && moteur.DirectionVoulue.sqrMagnitude > 0.01f;
        return court && Vector3.Angle(avant, moteur.DirectionVoulue) >= 100f ? Vector3.zero : avant;
    }
}
