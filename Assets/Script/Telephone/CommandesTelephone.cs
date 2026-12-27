using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Les touches du téléphone (docs/TELEPHONE.md, « Commandes »). Aucune application ne lit une touche elle-même.
///   F / flèche droite de la manette : sortir. F court : ranger. En voiture : F / X, car LB + flèche du haut sert déjà aux essuie-glaces.
///   Souris ou flèches : se déplacer. Clic gauche, Entrée, A : valider. Clic droit court, Retour arrière, B : retour.
///   Clic droit tenu ou gâchette : viser. Molette enfoncée ou stick droit : tourner la caméra.
/// Tant que le téléphone est sorti, ces touches lui appartiennent (Actif) : les armes, le saut, la caméra et la vie les ignorent.
/// </summary>
[DefaultExecutionOrder(-25)] // avant CommandesArmes et CommandesJoueur
[RequireComponent(typeof(Telephone))]
[DisallowMultipleComponent]
public class CommandesTelephone : MonoBehaviour
{
    /// <summary>Le téléphone a la souris, les flèches, A, B et la croix de la manette.</summary>
    public static bool Actif => sorti || Ailleurs;
    private static bool sorti;
    /// <summary>Un autre écran se sert des mêmes touches (le distributeur). La souris, elle, reste à la caméra.</summary>
    public static bool Ailleurs { get; set; }
    /// <summary>La souris bouge le pouce, pas la caméra. Molette enfoncée : l'inverse. Dans un viseur, c'est la caméra d'abord.</summary>
    public static bool PrendLaSouris => sorti && viseur == (Mouse.current != null && Mouse.current.middleButton.isPressed);
    private static bool viseur;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() => sorti = Ailleurs = viseur = false;

    /// <summary>Cette touche de la manette sert au téléphone en ce moment : les autres scripts l'ignorent.</summary>
    public static bool Garde(InputAction a) => Actif && a.activeControl != null && a.activeControl.device is Gamepad;

    private Telephone telephone;
    private InventaireArmes inventaire;
    private ReglagesTelephone R;
    private InputAction sortir, sortirManette, sortirEnVoiture, haut, bas, gauche, droite, valider, clic, retour, retourSouris, retourManette, gachette, souris, molette;
    private InputAction[] toutes;
    private float tenueSortir = -1f, tenueRetour = -1f, tenueB = -1f, repetition;
    private ActionTelephone direction;
    private bool attendRelachement, ouvertParCetAppui;

    private void Awake()
    {
        telephone = GetComponent<Telephone>();
        R = ReglagesTelephone.ParDefaut;
        toutes = new[]
        {
            sortir = Bouton("Telephone", "<Keyboard>/f"), sortirManette = Bouton("TelephoneManette", "<Gamepad>/dpad/right"), sortirEnVoiture = Bouton("TelephoneEnVoiture", "<Gamepad>/buttonWest"),
            haut = Bouton("TelHaut", "<Keyboard>/upArrow", "<Gamepad>/dpad/up"), bas = Bouton("TelBas", "<Keyboard>/downArrow", "<Gamepad>/dpad/down"),
            gauche = Bouton("TelGauche", "<Keyboard>/leftArrow", "<Gamepad>/dpad/left"), droite = Bouton("TelDroite", "<Keyboard>/rightArrow", "<Gamepad>/dpad/right"),
            valider = Bouton("TelValider", "<Keyboard>/enter", "<Keyboard>/numpadEnter", "<Gamepad>/buttonSouth"), clic = Bouton("TelClic", "<Mouse>/leftButton"),
            retour = Bouton("TelRetour", "<Keyboard>/backspace"), retourSouris = Bouton("TelRetourSouris", "<Mouse>/rightButton"), retourManette = Bouton("TelRetourB", "<Gamepad>/buttonEast"),
            gachette = Bouton("TelViser", "<Gamepad>/leftTrigger"),
            souris = new InputAction("TelSouris", InputActionType.Value, "<Mouse>/delta"), molette = new InputAction("TelMolette", InputActionType.Value, "<Mouse>/scroll/y"),
        };
    }

    private static InputAction Bouton(string nom, params string[] touches)
    {
        var a = new InputAction(nom, InputActionType.Button);
        foreach (var t in touches) a.AddBinding(t);
        return a;
    }

    private void Start() { inventaire = GetComponent<InventaireArmes>(); NoterLesAppuis(); }
    private void OnEnable() { foreach (var a in toutes) a.Enable(); }
    // Le moment exact de l'appui, entre deux images : un jeu de réflexe ne doit pas dépendre du nombre d'images par seconde
    private void NoterLesAppuis()
    {
        valider.started += c => telephone.MomentDeLAppui = c.time;
        clic.started += c => telephone.MomentDeLAppui = c.time;
    }

    private void OnDisable() { foreach (var a in toutes) a.Disable(); sorti = false; Oublier(); }
    private void OnDestroy() { foreach (var a in toutes) a.Dispose(); }

    private void Oublier() { tenueSortir = tenueRetour = tenueB = -1f; repetition = 0f; attendRelachement = ouvertParCetAppui = false; }

    private bool UneArmeEnMain => inventaire != null && inventaire.CaseVoulue != 0 && !telephone.AuVolant.Conduit;
    // La flèche droite règle la radio quand il conduit
    private InputAction DeLaManette => telephone.AuVolant.Conduit ? sortirEnVoiture : sortirManette;

    // Touches partagées avec le jeu : après la fermeture, elles ne lui reviennent qu'une fois relâchées
    private bool Enfoncees => valider.IsPressed() || clic.IsPressed() || retourSouris.IsPressed() || retourManette.IsPressed() || haut.IsPressed() || bas.IsPressed() || gauche.IsPressed() || droite.IsPressed();

    private void Update()
    {
        float dt = Time.deltaTime;
        bool avant = telephone.Ouvert;
        ToucheDeSortie(dt);
        viseur = telephone.Ouvert && telephone.Appareil.Actif && telephone.Ecran.Page?.Declencheur != null;
        if (telephone.Ouvert && avant) Naviguer(dt);
        else { tenueRetour = tenueB = -1f; repetition = 0f; }
        telephone.Appuie = telephone.Ouvert && (telephone.Pret || telephone.AuVolant.Allume) && (clic.IsPressed() || valider.IsPressed());

        if (telephone.Ouvert) attendRelachement = true;
        else if (attendRelachement && !Enfoncees) attendRelachement = false;
        sorti = telephone.Ouvert || attendRelachement;
    }

    private void ToucheDeSortie(float dt)
    {
        // La flèche droite sort le téléphone. Une fois sorti, elle sert à se déplacer dans l'écran.
        // Pendant que ça sonne, elle ne sert qu'à décrocher ou à refuser. En ligne, elle raccroche.
        bool conduit = telephone.AuVolant.Conduit;
        if (tenueSortir < 0f) manette = DeLaManette;
        bool appui = sortir.WasPressedThisFrame() || manette.WasPressedThisFrame() && (!Actif || conduit || telephone.Appels.Entrant);
        if (telephone.EnAppel && inventaire != null && UneArmeEnMain && (retourSouris.WasPressedThisFrame() || gachette.WasPressedThisFrame())) { Rendre(); return; }
        if (appui)
        {
            tenueSortir = 0f;
            fait = false;
            aLaManette = !sortir.WasPressedThisFrame();
            pourLAppel = telephone.Appels.Entrant || telephone.EnAppel;
            sonnait = telephone.Appels.Entrant;
        }
        if (pourLAppel) { ToucheDAppel(dt); return; }
        if (appui)
        {
            // Rangé : il sort tout de suite. Lampe allumée : on attend de savoir si l'appui est court.
            ouvertParCetAppui = !telephone.Ouvert && !telephone.Lampe.Allumee;
            if (ouvertParCetAppui) telephone.Sortir();
        }
        if (tenueSortir < 0f) return;
        if (aLaManette ? manette.IsPressed() : sortir.IsPressed())
        {
            tenueSortir += dt;
            if (tenueSortir > R.maintenu && !fait && !conduit) { fait = true; telephone.BasculerLaLampe(); }
            return;
        }
        if (!fait && !ouvertParCetAppui) { if (telephone.Ouvert) telephone.Ranger(); else telephone.Sortir(); }
        tenueSortir = -1f;
    }
    private bool fait, aLaManette, pourLAppel, sonnait;
    private InputAction manette;

    private void ToucheDAppel(float dt)
    {
        if (tenueSortir < 0f) { pourLAppel = false; return; }
        if (aLaManette ? manette.IsPressed() : sortir.IsPressed())
        {
            tenueSortir += dt;
            if (tenueSortir > R.maintenu && !fait) { fait = true; if (sonnait) telephone.AuDoigt(telephone.Appels.Refuser); }
            return;
        }
        if (!fait) { if (sonnait) telephone.AuDoigt(telephone.Appels.Decrocher); else telephone.AuDoigt(() => { if (telephone.EnAppel) telephone.Appels.Raccrocher(); }); }
        (tenueSortir, pourLAppel) = (-1f, false);
    }

    private void Naviguer(float dt)
    {
        // Viser reste toujours possible
        if (gachette.WasPressedThisFrame() && UneArmeEnMain) { Rendre(); return; }
        if (retourSouris.WasPressedThisFrame()) tenueRetour = 0f;
        else if (tenueRetour >= 0f)
        {
            if (retourSouris.IsPressed())
            {
                tenueRetour += dt;
                if (tenueRetour > R.viser && UneArmeEnMain) { Rendre(); return; }
            }
            else { tenueRetour = -1f; telephone.Recevoir(ActionTelephone.Retour); }
        }

        if (retourManette.WasPressedThisFrame()) tenueB = 0f;
        else if (tenueB >= 0f)
        {
            if (retourManette.IsPressed()) { tenueB += dt; if (tenueB > R.maintenu) { tenueB = -1f; telephone.Ranger(); return; } }
            else { tenueB = -1f; telephone.Recevoir(ActionTelephone.Retour); }
        }
        if (retour.WasPressedThisFrame()) telephone.Recevoir(ActionTelephone.Retour);
        if (valider.WasPressedThisFrame()) telephone.Recevoir(ActionTelephone.Valider);
        // Le clic qui recapture la souris (après Échap) ne touche pas l'écran
        if (viseur && !PrendLaSouris) telephone.Ecran.LaisserLaSouris();
        if (clic.WasPressedThisFrame() && GameCursor.ImageDeCapture != Time.frameCount)
        {
            if (viseur && !PrendLaSouris) { if (telephone.Pret) telephone.AuDoigt(() => telephone.Ecran.Page?.Declencheur?.Invoke()); }
            else { telephone.Ecran.ClicSouris(); telephone.Recevoir(ActionTelephone.Valider); }
        }

        // Le doigt va toucher : l'endroit choisi ne bouge plus
        if (PrendLaSouris && !telephone.AuVolant.ToucheEnAttente) telephone.Ecran.Bouger(souris.ReadValue<Vector2>() * R.vitesseDeLaSouris);
        float m = molette.ReadValue<float>();
        if (m != 0f) telephone.Ecran.Defiler(Mathf.Abs(m) >= 60f ? m / 120f : m);

        Fleche(haut, ActionTelephone.Haut, dt);
        Fleche(bas, ActionTelephone.Bas, dt);
        Fleche(gauche, ActionTelephone.Gauche, dt);
        // Pendant que ça sonne, la flèche droite de la manette décroche
        if (!(telephone.Appels.Entrant || pourLAppel) || droite.activeControl?.device is not Gamepad) Fleche(droite, ActionTelephone.Droite, dt);
    }

    // Tenue, une flèche se répète : après 0,35 s, puis toutes les 0,11 s
    private void Fleche(InputAction a, ActionTelephone sens, float dt)
    {
        if (a.WasPressedThisFrame()) { direction = sens; repetition = 0.35f; telephone.Recevoir(sens); return; }
        if (direction != sens || repetition <= 0f || !a.IsPressed()) return;
        repetition -= dt;
        if (repetition > 0f) return;
        repetition = 0.11f;
        telephone.Recevoir(sens);
    }

    // Il vise : le téléphone est rangé en vitesse, et la visée part tout de suite
    private void Rendre()
    {
        telephone.Ranger(true);
        Oublier();
    }
}
