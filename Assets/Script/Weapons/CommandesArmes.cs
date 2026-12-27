using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Transforme le clavier, la souris et la manette en ordres pour les armes du joueur. Aucune règle de tir ici.
///
/// Clavier et souris :
///   Clic droit (maintenir) viser   |  Clic gauche tirer  |  R recharger / débloquer
///   Tab (maintenir) roue des armes |  Tab (appui court) dernière arme / mains nues
///   Molette, 1 2 3...  changer d'arme (1 = mains nues)
///   E ramasser  |  G lâcher
/// Manette : LT viser, RT tirer, X recharger, LB roue (ou appui court), Y ramasser.
/// Roue ouverte : souris ou stick droit pour choisir, relâcher pour valider, clic droit ou B pour annuler.
/// </summary>
[DefaultExecutionOrder(-20)]
[RequireComponent(typeof(InventaireArmes), typeof(ArmeAFeu))]
[DisallowMultipleComponent]
public class CommandesArmes : MonoBehaviour
{
    [Tooltip("Un appui plus court que cette durée est un appui court : la roue ne s'ouvre pas.")]
    [SerializeField] private float dureeAppuiCourt = 0.2f;
    [Tooltip("Déplacement de la souris, en pixels, pour aller du centre au bord de la roue.")]
    [SerializeField] private float courseSouris = 140f;

    private InventaireArmes inventaire;
    private ArmeAFeu arme;
    private PostureTir posture;
    private BloomEtRecul bloom;
    private ACouvert couvert;
    private RoueDesArmes roue;
    private AimThreat menace;
    private ThirdPersonController personnage;
    private ThirdPersonCamera vue;

    private InputAction viser, tirer, recharger, ramasser, lacher, roueTouche, annuler, molette, sourisDelta, stickDroit;
    private InputAction[] chiffres;

    private float debutAppui = -1f;           // moment où la touche de la roue a été enfoncée (temps réel)
    private bool viseeAttendRelachement;      // le clic droit vient d'annuler la roue : il ne doit pas viser aussitôt
    private Vector2 pointeurSouris;
    private GestionnaireEtats etats;
    private float clicEnAttente = float.NegativeInfinity;
    private int choixEnAttente = -1;

    private bool brasLibres => etats == null || etats.HautLibre;
    private Telephone telephone;
    // Le téléphone garde le clic droit, le clic gauche et la molette tant qu'il est sorti
    private bool viserTenu => viser.IsPressed() && !CommandesTelephone.Actif;

    private void Awake()
    {
        inventaire = GetComponent<InventaireArmes>();
        arme = GetComponent<ArmeAFeu>();
        posture = GetComponent<PostureTir>();
        bloom = GetComponent<BloomEtRecul>();
        personnage = GetComponent<ThirdPersonController>();

        viser = Bouton("Viser", "<Mouse>/rightButton", "<Gamepad>/leftTrigger");
        tirer = Bouton("Tirer", "<Mouse>/leftButton", "<Gamepad>/rightTrigger");
        recharger = Bouton("Recharger", "<Keyboard>/r", "<Gamepad>/buttonWest");
        ramasser = Bouton("Ramasser", "<Keyboard>/e", "<Gamepad>/buttonNorth");
        lacher = Bouton("Lacher", "<Keyboard>/g");
        roueTouche = Bouton("Roue", "<Keyboard>/tab", "<Gamepad>/leftShoulder");
        annuler = Bouton("AnnulerRoue", "<Mouse>/rightButton", "<Gamepad>/buttonEast");
        molette = new InputAction("Molette", InputActionType.Value, "<Mouse>/scroll/y");
        sourisDelta = new InputAction("RoueSouris", InputActionType.Value, "<Mouse>/delta");
        stickDroit = new InputAction("RoueStick", InputActionType.Value, "<Gamepad>/rightStick");
        chiffres = new InputAction[8];
        for (int i = 0; i < chiffres.Length; i++)
            chiffres[i] = Bouton("Case" + i, "<Keyboard>/" + (i + 1)); // « 1 » = touche & sur AZERTY (même position)
    }

    private static InputAction Bouton(string nom, params string[] touches)
    {
        var action = new InputAction(nom, InputActionType.Button);
        foreach (var touche in touches) action.AddBinding(touche);
        return action;
    }

    private System.Collections.Generic.IEnumerable<InputAction> Toutes()
    {
        yield return viser; yield return tirer; yield return recharger; yield return ramasser; yield return lacher;
        yield return roueTouche; yield return annuler; yield return molette; yield return sourisDelta; yield return stickDroit;
        foreach (var c in chiffres) yield return c;
    }

    private void OnEnable() { foreach (var a in Toutes()) a.Enable(); }
    private void OnDisable()
    {
        foreach (var a in Toutes()) a.Disable();
        ToutRelacher();
    }
    private void OnDestroy() { foreach (var a in Toutes()) a.Dispose(); }

    private void Start()
    {
        roue = GetComponent<RoueDesArmes>();
        menace = GetComponent<AimThreat>();
        etats = personnage.Etats;
        couvert = GetComponent<ACouvert>();
        telephone = GetComponent<Telephone>();
        if (etats != null) etats.HautPris += LibererLesBras;
        vue = FindAnyObjectByType<ThirdPersonCamera>();
        if (vue == null) return;
        vue.Recul = bloom;
        if (arme.Regard == null) arme.Regard = vue.transform;
    }

    private void Update()
    {
        if (!inventaire.APied)
        {
            ToutRelacher();
            return;
        }

        posture.Mouvement = LireLeMouvement();
        GererLaRoue();

        // Une fenêtre avec des boutons est ouverte (panneau de test) : la souris ne tire pas
        bool sourisOccupee = GameCursor.SourisLibre || CommandesTelephone.Actif;
        if (!brasLibres)
        {
            GarderEnMemoire(sourisOccupee);
            arme.Viser(false);
            posture.BloquerLaVisee(true);
            AppliquerLaPosture();
            return;
        }
        if (choixEnAttente >= 0) { inventaire.Choisir(choixEnAttente); choixEnAttente = -1; }
        if (!roue.Ouverte)
        {
            if (viseeAttendRelachement && !viserTenu) viseeAttendRelachement = false;
            ChangerDArme(sourisOccupee);
            if (ramasser.WasPressedThisFrame()) inventaire.Ramasser();
            if (lacher.WasPressedThisFrame()) inventaire.Lacher();
        }

        arme.TirBloque = roue.Ouverte;
        posture.BloquerLaVisee(roue.Ouverte);
        arme.Viser(viserTenu && !viseeAttendRelachement && !sourisOccupee);
        if (recharger.WasPressedThisFrame())
        {
            if (telephone != null && arme.AUneArme) telephone.RangerTout(true);
            arme.Recharger();
        }

        if (arme.AUneArme && !sourisOccupee && !ClicDeCapture)
        {
            bool automatique = arme.Fiche.Mode == ModeDeTir.Automatique;
            // Un clic donné juste avant que les bras soient libres (fin d'une roulade) compte encore
            bool clicGarde = clicEnAttente > 0f;
            if (tirer.WasPressedThisFrame() || clicGarde || (automatique && tirer.IsPressed() && posture.EstLevee)) arme.Tirer();
            clicEnAttente = float.NegativeInfinity;
        }

        AppliquerLaPosture();
    }

    // Les bras sont pris par un geste (grimper, rouler...) : le tir attend 0,15 s, le changement d'arme attend la fin du geste
    private void GarderEnMemoire(bool sourisOccupee)
    {
        // Le clic vieillit pendant le geste, pas pendant le court délai qui le suit : sinon il serait toujours oublié
        if (etats.Corps != null && Time.time - clicEnAttente > GestionnaireEtats.Memoire + 0.001f) clicEnAttente = float.NegativeInfinity;
        if (tirer.WasPressedThisFrame() && !sourisOccupee && !ClicDeCapture) clicEnAttente = Time.time;
        if (roue.Ouverte) roue.Annuler();
        debutAppui = -1f;
        for (int i = 0; i < chiffres.Length; i++) if (chiffres[i].WasPressedThisFrame() && inventaire.CaseDisponible(i)) choixEnAttente = i;
        if (roueTouche.WasPressedThisFrame()) choixEnAttente = inventaire.CaseVoulue != 0 ? 0 : 1;
    }

    // Un geste a besoin des bras : la recharge est annulée et l'arme passe au repos
    private void LibererLesBras()
    {
        arme.Interrompre();
        posture.MettreAuRepos();
    }

    // Le clic qui recapture la souris (après Échap) ne doit pas tirer
    private static bool ClicDeCapture => GameCursor.ImageDeCapture == Time.frameCount
        || (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked);

    private Mouvement LireLeMouvement()
    {
        // À couvert, se tasser contre le mur ou faire un demi-pas vers le coin n'est pas marcher
        if (couvert != null && couvert.Actuelle == ACouvert.Phase.Colle && (couvert.Vers != ACouvert.Sortie.Aucune || Mathf.Abs(couvert.VitesseLeLong) < 0.3f)) return Mouvement.Immobile;
        if (personnage.CurrentSpeed < 0.15f) return personnage.IsSprinting ? Mouvement.Sprint : Mouvement.Immobile;
        if (personnage.IsSprinting) return Mouvement.Sprint;
        return personnage.IsRunning ? Mouvement.Course : Mouvement.Marche;
    }

    // Conséquences de la posture sur le corps, la caméra et les passants
    private void AppliquerLaPosture()
    {
        bool levee = posture.Fiche != null && posture.Actuelle != Posture.AuRepos;
        personnage.MultiplicateurVitesse = posture.MultiplicateurVitesse;
        personnage.FaceALaCamera = levee || (arme.Occupee && viserTenu);
        personnage.AuPas = brasLibres && arme.AUneArme && viserTenu && !viseeAttendRelachement && !roue.Ouverte && !GameCursor.SourisLibre;
        personnage.TirRecent = Time.timeAsDouble - arme.DernierTir.moment < 0.5 || arme.TirEnAttente;
        personnage.AccroupiBloque = roue.Ouverte || roue.ImageDeFermeture == Time.frameCount;

        if (vue != null)
        {
            // Pendant une recharge en gardant la visée, la caméra ne recule pas pour revenir aussitôt
            bool course = posture.Mouvement == Mouvement.Course || posture.Mouvement == Mouvement.Sprint;
            vue.IsAiming = posture.ViseeActive || (arme.Occupee && viserTenu && !roue.Ouverte && !course);
            vue.ArmeLevee = levee && !vue.IsAiming;
            if (posture.Fiche != null) vue.DureeVisee = ConversionStats.LeverEnVisee(posture.Fiche.Mobilite);
            vue.RegardBloque = roue.Ouverte;
        }
        if (menace != null)
        {
            menace.IsAiming = levee;
            menace.ArmeSortie = inventaire.CaseEnMain != 0;
            menace.DistanceRemarquee = arme.AUneArme ? ConversionStats.DistanceRemarquee(arme.Fiche.Discretion) : 0f;
        }
    }

    // En voiture ou au sol
    private void ToutRelacher()
    {
        debutAppui = -1f;
        if (roue != null && roue.Ouverte) roue.Annuler();
        arme.TirBloque = false;
        arme.Viser(false);
        posture.BloquerLaVisee(false);
        posture.Mouvement = Mouvement.Immobile;
        if (personnage != null)
        {
            personnage.FaceALaCamera = false;
            personnage.AuPas = false;
            personnage.AccroupiBloque = false;
        }
        if (vue != null) vue.IsAiming = vue.ArmeLevee = vue.RegardBloque = false;
        if (menace != null)
        {
            menace.IsAiming = false;
            menace.ArmeSortie = false;
        }
    }

    // ------------------------------------------------------------------
    // Roue et changement d'arme
    // ------------------------------------------------------------------

    private void GererLaRoue()
    {
        if (roueTouche.WasPressedThisFrame())
        {
            debutAppui = Time.unscaledTime;
            pointeurSouris = Vector2.zero;
        }

        if (roue.Ouverte)
        {
            if (annuler.WasPressedThisFrame())
            {
                roue.Annuler();
                debutAppui = -1f; // il faut relâcher puis réappuyer pour rouvrir
                viseeAttendRelachement = true;
                return;
            }
            Vector2 stick = stickDroit.ReadValue<Vector2>();
            pointeurSouris = Vector2.ClampMagnitude(pointeurSouris + sourisDelta.ReadValue<Vector2>() / Mathf.Max(1f, courseSouris), 1f);
            if (stick.sqrMagnitude > 0.01f) pointeurSouris = Vector2.zero; // la manette prend la main
            roue.Diriger(stick.sqrMagnitude > 0.01f ? stick : pointeurSouris);
        }
        else if (debutAppui >= 0f && roueTouche.IsPressed() && Time.unscaledTime - debutAppui >= dureeAppuiCourt)
        {
            if (telephone != null) telephone.Ranger(true);
            roue.Ouvrir();
        }

        if (debutAppui >= 0f && !roueTouche.IsPressed())
        {
            if (roue.Ouverte)
            {
                int choix = roue.Valider();
                if (choix >= 0) inventaire.Choisir(choix);
            }
            else if (Time.unscaledTime - debutAppui < dureeAppuiCourt)
            {
                inventaire.Alterner();
            }
            debutAppui = -1f;
        }
    }

    private void ChangerDArme(bool sourisOccupee)
    {
        for (int i = 0; i < chiffres.Length; i++)
        {
            if (!chiffres[i].WasPressedThisFrame()) continue;
            inventaire.Choisir(i); // 1 = mains nues, 2 = première arme...
            return;
        }

        float cran = sourisOccupee ? 0f : molette.ReadValue<float>();
        if (Mathf.Abs(cran) < 0.1f) return;
        int sens = cran > 0f ? 1 : -1, nombre = inventaire.NombreDeCases, numero = inventaire.CaseVoulue;
        for (int i = 0; i < nombre; i++)
        {
            numero = (numero + sens + nombre) % nombre;
            if (!inventaire.CaseDisponible(numero)) continue;
            inventaire.Choisir(numero);
            return;
        }
    }
}
