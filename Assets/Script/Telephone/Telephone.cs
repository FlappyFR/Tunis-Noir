using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Ce que le joueur demande à son téléphone. Les touches qui le demandent sont dans CommandesTelephone.</summary>
public enum ActionTelephone { Haut, Bas, Gauche, Droite, Valider, Retour }

/// <summary>
/// Le téléphone du joueur (docs/TELEPHONE.md) : sorti ou non, ce qui le fait ranger, l'application ouverte et le retour.
/// Les applications passent par ici pour se parler. Il ne connaît aucune d'elles : il lit les fiches de Resources/Telephone/Applications.
/// </summary>
[DefaultExecutionOrder(-24)] // après CommandesTelephone, avant les armes et le moteur
[RequireComponent(typeof(TelephoneEnMain))]
[DisallowMultipleComponent]
public class Telephone : MonoBehaviour
{
    public static Telephone DuJoueur { get; private set; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() => DuJoueur = null;

    public TelephoneEnMain Main { get; private set; }
    /// <summary>Il le sort ou il l'a en main. Faux dès qu'il commence à le ranger.</summary>
    public bool Ouvert => Main.Actuelle is TelephoneEnMain.Etape.Sort or TelephoneEnMain.Etape.EnMain && Main.FaceALEcran || AuVolant.Ouvert && !AuVolant.EnLigne;
    /// <summary>Le téléphone est à l'oreille, ou en mains libres : la souris, les flèches et le saut restent au jeu.</summary>
    public bool EnAppel => Main.Actuelle is TelephoneEnMain.Etape.Sort or TelephoneEnMain.Etape.EnMain && Main.Tenu == TelephoneEnMain.Maniere.Oreille || AuVolant.EnLigne;
    /// <summary>Quand il conduit, le téléphone est sur le support de la voiture.</summary>
    public TelephoneAuVolant AuVolant { get; private set; }
    /// <summary>Temps réel du dernier appui sur Entrée, A ou le clic (Time.realtimeSinceStartup).</summary>
    public double MomentDeLAppui { get; internal set; }
    /// <summary>L'écran éclaire.</summary>
    public bool EcranAllume => Main.EcranAllume || AuVolant.EcranAllume;
    /// <summary>L'écran répond aux appuis.</summary>
    public bool Pret => AuVolant.Conduit ? AuVolant.Pret : Main.Pret;
    /// <summary>L'objet, dans sa main ou sur le support. Null : dans la poche.</summary>
    public Transform Objet => AuVolant.Support != null && AuVolant.Support.Telephone != null ? AuVolant.Support.Telephone : Main.Visible ? Main.Objet.transform : null;
    public Appels Appels { get; private set; }
    public Lampe Lampe { get; private set; }
    public AppareilPhoto Appareil { get; private set; }
    public HautParleur HautParleur { get; private set; }
    /// <summary>Attendre une heure (Réveil).</summary>
    public PasserLeTemps Attente { get; private set; }
    /// <summary>Pourquoi il n'a pas pu le sortir, la dernière fois.</summary>
    public string Refus { get; private set; } = "";
    public event Action Ouverture, Fermeture;
    /// <summary>Pour les essais : reçoit les actions à la place de l'écran s'il renvoie vrai.</summary>
    public Func<ActionTelephone, bool> Intercepter;

    public EcranTelephone Ecran { get; private set; }
    public VueAgrandie Vue { get; private set; }
    public IReadOnlyList<ApplicationTelephone> Applications => applications;
    /// <summary>L'application à l'écran, ou null (accueil, écran verrouillé).</summary>
    public ApplicationTelephone Ouverte { get; private set; }
    public bool Verrouille { get; private set; }
    /// <summary>Le joueur garde le doigt sur l'écran (clic gauche, Entrée ou A tenus).</summary>
    public bool Appuie { get; set; }
    /// <summary>Barres de réseau, de 0 à 4.</summary>
    public int Barres { get; private set; } = 4;
    /// <summary>Le réseau change : ancien nombre de barres, puis nouveau.</summary>
    public event System.Action<int, int> ReseauChange;
    public CentreNotifications Notifications { get; private set; }
    public bool NotificationEnAttente => Notifications != null && Notifications.EnAttente.Count > 0;
    internal bool StatutCache => Ecran.Page != null && Ecran.Page.SansStatut;

    private readonly List<ApplicationTelephone> applications = new List<ApplicationTelephone>();
    private AccueilTelephone accueil;
    private PageTelephone pageAccueil, pageVerrou, pageRoute;
    private bool aServi;

    private ReglagesTelephone R;
    private ThirdPersonController personnage;
    private MoteurDeplacement moteur;
    private GestionnaireEtats etats;
    private Sante sante;
    private Nage nage;
    private ArmeAFeu arme;
    private PostureTir posture;
    private InventaireArmes inventaire;
    private MainsOccupees occupees;
    private readonly Queue<ActionTelephone> enMemoire = new Queue<ActionTelephone>();
    private bool etaitOuvert;

    private void Awake()
    {
        R = ReglagesTelephone.ParDefaut;
        Main = GetComponent<TelephoneEnMain>();
        personnage = GetComponent<ThirdPersonController>();
        moteur = GetComponent<MoteurDeplacement>();
        etats = GetComponent<GestionnaireEtats>();
        if (!TryGetComponent<CommandesTelephone>(out _)) gameObject.AddComponent<CommandesTelephone>();
        ThemeTelephone.Appliquer(EtatTelephone.Actuel.reglages);
        AuVolant = gameObject.AddComponent<TelephoneAuVolant>();
        AuVolant.Preparer(this);
        // Il monte en voiture pendant un appel : la conversation continue en mains libres
        Main.Coupe += () => { if (Appels.EnCours && !Appels.Entrant && Appels.Etape != EtapeDAppel.Fin && AuVolant.Monte) AuVolant.EnLigne = true; };
        Lampe = gameObject.AddComponent<Lampe>();
        HautParleur = gameObject.AddComponent<HautParleur>();
        Attente = gameObject.AddComponent<PasserLeTemps>();
        Appels = gameObject.AddComponent<Appels>();
        Appels.Preparer(this);
        Notifications = gameObject.AddComponent<CentreNotifications>();
        Notifications.Preparer(this);
        Appareil = gameObject.AddComponent<AppareilPhoto>();
        Appareil.Preparer(this);
        Notifications.Change += () => pageVerrou?.Redessiner();
        Main.Coque = CoqueChoisie;
        Ecran = gameObject.AddComponent<EcranTelephone>();
        Vue = gameObject.AddComponent<VueAgrandie>();
        accueil = new AccueilTelephone(this);
        pageAccueil = new PageTelephone(Ecran, accueil.Accueil);
        pageVerrou = new PageTelephone(Ecran, accueil.Verrou);
        pageRoute = new PageTelephone(Ecran, accueil.EnRoute);
        InstallerLesApplications();
        EtatTelephone.Charge += SauvegardeChargee;
    }

    private void InstallerLesApplications()
    {
        var fiches = new List<FicheApplication>(Resources.LoadAll<FicheApplication>("Telephone/Applications"));
        fiches.Sort((a, b) => a.ordre.CompareTo(b.ordre));
        foreach (var f in fiches) Installer(f);
    }

    /// <summary>Ajoute une application : sa fiche nomme la classe qui la dessine.</summary>
    public ApplicationTelephone Installer(FicheApplication f)
    {
        Type type = null;
        if (!string.IsNullOrEmpty(f.ecran)) foreach (var code in AppDomain.CurrentDomain.GetAssemblies()) if ((type = code.GetType(f.ecran)) != null) break;
        var a = type != null && typeof(ApplicationTelephone).IsAssignableFrom(type) ? (ApplicationTelephone)Activator.CreateInstance(type) : new ApplicationAbsente();
        applications.Add(a);
        a.Installer(this, f);
        return a;
    }

    /// <summary>Retire une application installée en cours de partie.</summary>
    public void Desinstaller(ApplicationTelephone a)
    {
        if (a == Ouverte) AllerAccueil();
        a.Retirer();
        applications.Remove(a);
    }

    public ApplicationTelephone Trouver(string cle) => applications.Find(a => a.Fiche.cle == cle);
    public T Trouver<T>() where T : ApplicationTelephone => applications.Find(a => a is T) as T;

    private void Start()
    {
        sante = GetComponent<Sante>();
        nage = GetComponent<Nage>();
        arme = GetComponent<ArmeAFeu>();
        posture = GetComponent<PostureTir>();
        inventaire = GetComponent<InventaireArmes>();
        occupees = GetComponent<MainsOccupees>();
        if (sante != null) sante.SanteChangee += SanteChangee;
        if (arme != null) arme.Tir += Tire;
    }

    private void OnEnable() => DuJoueur = this;
    private void OnDisable()
    {
        if (DuJoueur == this) DuJoueur = null;
        moteur.VitesseMaximale = 0f;
    }
    private void OnDestroy()
    {
        if (sante != null) sante.SanteChangee -= SanteChangee;
        if (arme != null) arme.Tir -= Tire;
        EtatTelephone.Charge -= SauvegardeChargee;
        foreach (var a in applications) a.Retirer();
    }

    private void OnApplicationQuit() { if (aServi) EtatTelephone.Enregistrer(); }

    private void Tire(ArmeAFeu.TirEffectue _) { Affrontement.Signaler(); Ranger(true); }
    private void SanteChangee(float avant, float apres, float plafond)
    {
        if (apres > avant - 0.5f) return;
        Affrontement.Signaler();
        Ranger(true);
    }

    // ------------------------------------------------------------------
    // Sortir, ranger
    // ------------------------------------------------------------------

    /// <summary>Peut-il le sortir maintenant ? Sinon, dit pourquoi.</summary>
    public bool PeutSortir(out string raison)
    {
        raison = "";
        if (sante != null && sante.EstHorsDeCombat) raison = "hors de combat";
        else if (AuVolant.Conduit) return AuVolant.Peut(out raison);
        else if (nage != null && (nage.EnCours || nage.Profondeur > 0.9f)) raison = "pas dans l'eau";
        else if (Affrontement.EnCours) raison = "pas pendant un combat";
        else if (!personnage.isActiveAndEnabled || !moteur.enabled || etats.Corps is { PrendLeHaut: true } || !etats.HautLibre) raison = "les mains sont prises";
        else if (!moteur.AuSol || moteur.Glisse) raison = "pas en l'air";
        else if (arme != null && arme.Occupee) raison = "les mains sont prises";
        return raison == "";
    }

    public bool Sortir()
    {
        if (Ouvert) return true;
        if (!PeutSortir(out string raison)) { Refus = raison; return false; }
        if (AuVolant.Conduit) AuVolant.Ouvrir();
        else
        {
            if (occupees != null) occupees.Liberer();
            if (posture != null && posture.Actuelle != Posture.AuRepos) posture.MettreAuRepos();
            if (!Main.Sortir()) { Refus = "les mains sont prises"; return false; }
            if (!Main.FaceALEcran) Main.Tenir(TelephoneEnMain.Maniere.Ecran);
        }
        Refus = "";
        enMemoire.Clear();
        if (!etaitOuvert) Allumer();
        etaitOuvert = true;
        Ouverture?.Invoke();
        return true;
    }

    // Ce qu'il trouve en l'allumant : la page qu'il lisait, l'accueil, ou l'écran verrouillé
    private void Allumer()
    {
        aServi = true;
        Ecran.PrendreLaSouris(!CommandesJoueur.ALaManette);
        var etat = EtatTelephone.Actuel;
        bool longtemps = HeureJeu.Total - etat.dernierUsage > R.verrouApres || HeureJeu.Total < etat.dernierUsage;
        if (EtatTelephone.Actuel.reglages.mode == 0) HautParleur.Jouer(R.deverrou, 0.35f);
        // Il le sort parce qu'il vient de vibrer : droit au message
        if (Notifications.Bandeau != null) { OuvrirLaNotification(Notifications.Bandeau); return; }
        // En roulant, il n'y a que les appels : droit dessus
        if (AuVolant.Roule) { if (Ouverte == null || !Ouverte.Fiche.enConduisant) Ouvrir("telephone"); else { Ouverte.Pause(false); Ouverte.Ouvrir(0); } return; }
        if (longtemps || NotificationEnAttente) { FermerLApplication(); Verrouille = true; pageVerrou.Perimer(); Ecran.Montrer(pageVerrou, 0); }
        else if (Ouverte != null) { Ouverte.Pause(false); Ouverte.Ouvrir(0); }
        else AllerAccueil(0);
    }

    // ------------------------------------------------------------------
    // Pendant un appel (voir Appels)
    // ------------------------------------------------------------------

    /// <summary>Le porte à l'oreille, depuis la poche ou depuis la main. Faux si ses mains sont prises (voir Refus).</summary>
    internal bool PorterALOreille()
    {
        if (EnAppel) return true;
        if (AuVolant.Conduit)
        {
            (Refus, aServi, etaitOuvert, AuVolant.EnLigne) = ("", true, true, true);
            enMemoire.Clear();
            return true;
        }
        return PrendreALOreille();
    }

    private bool PrendreALOreille()
    {
        if (!Ouvert)
        {
            Lampe.Regler(false);
            if (!PeutSortir(out string raison)) { Refus = raison; return false; }
            if (occupees != null) occupees.Liberer();
            if (posture != null && posture.Actuelle != Posture.AuRepos) posture.MettreAuRepos();
            if (!Main.Sortir()) { Refus = "les mains sont prises"; return false; }
        }
        Refus = "";
        aServi = etaitOuvert = true;
        enMemoire.Clear();
        Main.Tenir(TelephoneEnMain.Maniere.Oreille);
        return true;
    }

    /// <summary>L'appel est fini : il regarde l'écran.</summary>
    internal void RegarderLaFin()
    {
        if (!EnAppel) return;
        AuVolant.EnLigne = false;
        if (Main.MainPrise) Main.Tenir(TelephoneEnMain.Maniere.Ecran);
        MontrerLAppel();
    }

    /// <summary>Une action du joueur sur l'écran, venue d'une touche : en voiture, elle part quand son doigt arrive. À pied, tout de suite.</summary>
    internal void AuDoigt(Action action) { if (AuVolant.Conduit) AuVolant.Toucher(action); else action(); }

    // Il descend de voiture en pleine conversation : il porte le téléphone à l'oreille dès que sa main est libre
    private void SuivreLAppel(float dt)
    {
        if (!AuVolant.EnLigne || AuVolant.Monte) { sansMain = 0f; return; }
        if (!Appels.EnCours) { AuVolant.EnLigne = false; return; }
        if (PrendreALOreille() || (sansMain += dt) > 3f) AuVolant.EnLigne = false;
    }
    private float sansMain;

    // La voiture démarre ou s'arrête : l'application ouverte attend, puis reprend où elle en était
    private void SurveillerLaRoute()
    {
        if (AuVolant.Roule == roulait) return;
        roulait = AuVolant.Roule;
        pageAccueil.Perimer();
        if (Ouverte == null) { if (Ouvert && !Verrouille) Ecran.Montrer(pageAccueil, 0); return; }
        if (Ouverte.Fiche.enConduisant) return;
        if (roulait) { Ouverte.Pause(true); if (Ouvert) Ecran.Montrer(pageRoute, 0); }
        else if (Ouvert) { Ouverte.Pause(false); Ouverte.Ouvrir(0); }
    }
    private bool roulait;
    /// <summary>Cette application attend que la voiture s'arrête.</summary>
    internal bool AttendLArret(ApplicationTelephone a) => AuVolant.Roule && !a.Fiche.enConduisant;

    /// <summary>Il a senti une vibration : il touche sa poche, ou jette un coup d'œil au support.</summary>
    internal void SentirVibrer() { if (AuVolant.Conduit) AuVolant.SentirVibrer(); else if (!Main.MainPrise) Main.SentirVibrer(); }

    /// <summary>ranger : il a parlé, il le remet dans sa poche. Sinon il le garde, pour rappeler ou écrire.</summary>
    internal void AppelFini(bool ranger)
    {
        if (ranger && Ouvert) Ranger();
        if (Ouverte is ApplicationAppels a) a.QuitterLAppel();
    }

    /// <summary>Sorti, il affiche l'appel en cours.</summary>
    internal void MontrerLAppel()
    {
        if (!Ouvert && !AuVolant.EcranAllume || Trouver("telephone") is not ApplicationAppels a) return;
        if (Verrouille || Ouverte != a) Ouvrir(a);
        a.MontrerLAppel();
    }

    /// <summary>Ferme l'écran et le range. vite : pour viser, courir, ou après un coup. Lampe allumée : il garde le téléphone en main, pour éclairer.</summary>
    public void Ranger(bool vite = false)
    {
        if (AuVolant.Ouvert) { AuVolant.Fermer(); Fermer(); return; }
        if (Main.Actuelle == TelephoneEnMain.Etape.Range) return;
        if (Lampe.Allumee && Main.Actuelle != TelephoneEnMain.Etape.Rentre)
        {
            if (!Ouvert) return;
            Main.Tenir(TelephoneEnMain.Maniere.Lampe);
            Fermer();
            return;
        }
        Main.Ranger(vite);
        Fermer();
    }

    /// <summary>Range tout, lampe comprise : il a besoin de ses deux mains.</summary>
    public void RangerTout(bool vite = false)
    {
        Lampe.Regler(false);
        Ranger(vite);
    }

    /// <summary>Allume ou éteint la lampe, téléphone en main ou dans la poche. Faux si c'est impossible (voir Refus).</summary>
    public bool BasculerLaLampe()
    {
        if (Lampe.Allumee)
        {
            bool ecran = Ouvert;
            Lampe.Regler(false);
            if (!ecran) Main.Ranger();
            return true;
        }
        if (Lampe.GeneeParLArme) { Refus = "arme à deux mains"; return false; }
        if (AuVolant.Conduit) { Refus = "il est sur son support"; return false; }
        if (Main.Actuelle is TelephoneEnMain.Etape.Range or TelephoneEnMain.Etape.Rentre)
        {
            if (!PeutSortir(out string raison)) { Refus = raison; return false; }
            if (occupees != null) occupees.Liberer();
            if (!Main.Sortir()) { Refus = "les mains sont prises"; return false; }
        }
        Refus = "";
        Lampe.Regler(true);
        Main.Tenir(TelephoneEnMain.Maniere.Lampe);
        Fermer();
        return true;
    }

    // Les gestes qui prennent les deux mains éteignent la lampe
    private void SurveillerLaLampe()
    {
        if (!Lampe.Allumee) return;
        if (sante != null && sante.EstHorsDeCombat || nage != null && (nage.EnCours || nage.Profondeur > 1.1f) || !personnage.isActiveAndEnabled
            || arme != null && arme.Occupee || Lampe.GeneeParLArme) RangerTout(true);
    }

    private static Color CoqueChoisie => ThemeTelephone.Coques[Mathf.Clamp(EtatTelephone.Actuel.reglages.coque, 0, ThemeTelephone.Coques.Length - 1)].couleur;

    /// <summary>Un réglage a changé : tout s'applique tout de suite, et s'enregistre une seconde plus tard.</summary>
    public void ReglagesChanges()
    {
        Main.Coque = CoqueChoisie;
        Ouverte?.PerimerLesPages();
        pageAccueil.Perimer();
        Ecran.ReglagesChanges();
        enregistrerDans = 1f;
    }
    private float enregistrerDans;

    private void Fermer()
    {
        if (!etaitOuvert) return;
        etaitOuvert = Appuie = false;
        enMemoire.Clear();
        EtatTelephone.Actuel.dernierUsage = HeureJeu.Total;
        Ouverte?.Pause(true);
        if (EtatTelephone.Actuel.reglages.mode == 0) HautParleur.Jouer(R.verrou, 0.35f);
        Fermeture?.Invoke();
        EtatTelephone.Enregistrer();
    }

    private void SauvegardeChargee()
    {
        FermerLApplication();
        ThemeTelephone.Appliquer(EtatTelephone.Actuel.reglages);
        Main.Coque = CoqueChoisie;
        if (Ouvert) AllerAccueil(0);
    }

    // ------------------------------------------------------------------
    // Applications
    // ------------------------------------------------------------------

    /// <summary>Ouvre une application, d'où que vienne la demande.</summary>
    public void Ouvrir(ApplicationTelephone a)
    {
        if (a == null || a == Ouverte) return;
        bool deLAccueil = Ouverte == null;
        FermerLApplication();
        Verrouille = false;
        Ouverte = a;
        if (AttendLArret(a)) { Ecran.Montrer(pageRoute, deLAccueil ? 1 : 0); return; }
        a.Ouvrir(deLAccueil ? 1 : 0);
    }

    public void Ouvrir(string cle) => Ouvrir(Trouver(cle));

    /// <summary>Donne quelque chose à une autre application (envoyer une photo, montrer un lieu). Faux si elle n'en veut pas.</summary>
    public bool Partager(string cle, PartageTelephone partage)
    {
        var a = Trouver(cle);
        return a != null && a.Partager(partage);
    }

    public void AllerAccueil(int sens = -1)
    {
        FermerLApplication();
        Verrouille = false;
        pageAccueil.Perimer();
        Ecran.Montrer(pageAccueil, sens, true);
    }

    private void FermerLApplication()
    {
        if (Ouverte == null) return;
        var a = Ouverte;
        Ouverte = null;
        a.Fermer();
    }

    /// <summary>Le joueur touche l'écran là où il n'y a rien.</summary>
    internal void ToucherLeVide() { if (Verrouille) AllerAccueil(1); }

    /// <summary>Une photo prise par le joueur, ou null si elle n'existe plus.</summary>
    public Texture Image(string photo) => AlbumPhotos.Image(photo);

    /// <summary>L'image d'un fond d'écran : un numéro, ou « photo:nom ». Une image disparue est remplacée par la première fournie.</summary>
    public Texture Fond(string nom) => Fond(nom, out _);

    /// <summary>perdu : cette image n'existe plus.</summary>
    public Texture Fond(string nom, out bool perdu)
    {
        perdu = false;
        if (R.fonds == null || R.fonds.Length == 0) return null;
        if (int.TryParse(nom, out int n) && n >= 0 && n < R.fonds.Length) return R.fonds[n];
        if (nom != null && nom.StartsWith("photo:") && AlbumPhotos.Image(nom.Substring(6)) is { } photo) return photo;
        perdu = true;
        return R.fonds[0];
    }

    /// <summary>Remplit l'écran verrouillé.</summary>
    internal void MontrerLesNotifications(PageTelephone p)
    {
        int n = 0;
        foreach (var x in Notifications.EnAttente)
        {
            if (n++ >= 4) break;
            var ici = x;
            const float H = 118f;
            var c = PageTelephone.Forme(p.Contenu, PageTelephone.Marge, p.Y, p.LargeurUtile, H, new Color(0.07f, 0.08f, 0.1f, 0.78f), ThemeTelephone.Arrondi(26), "Notification").rectTransform;
            PageTelephone.Icone(PageTelephone.Forme(c, 18f, 27f, 64f, 64f, Notifications.Couleur(x), ThemeTelephone.Porte).transform, Notifications.Icone(x), 0f, 2f, 64f, 36, Color.white);
            float l = p.LargeurUtile - 120f;
            PageTelephone.Ecrire(c, x.titre, 98f, 18f, l - 90f, 34f, 27, Color.white, 3);
            PageTelephone.Ecrire(c, Calendrier.Relatif(x.quand), 98f, 20f, l, 30f, 21, new Color(1f, 1f, 1f, 0.6f), 1, TextAnchor.UpperRight, fixe: true);
            PageTelephone.Ecrire(c, (x.texte ?? "").Replace('\n', ' '), 98f, 60f, l, 34f, 24, new Color(1f, 1f, 1f, 0.88f));
            p.Toucher(c, () => OuvrirLaNotification(ici), 26);
            p.Y += H + 10f;
        }
        if (Notifications.EnAttente.Count == 0) return;
        if (Notifications.EnAttente.Count > 4) { PageTelephone.Ecrire(p.Contenu, $"et {Notifications.EnAttente.Count - 4} de plus", 0f, p.Y + 2f, PageTelephone.L, 30f, 22, Color.white, 1, TextAnchor.UpperCenter); p.Y += 36f; }
        var effacer = PageTelephone.Forme(p.Contenu, 170f, p.Y + 6f, 200f, 52f, new Color(0f, 0f, 0f, 0.45f), ThemeTelephone.Arrondi(25), "Effacer").rectTransform;
        PageTelephone.Ecrire(effacer, "Tout effacer", 0f, 0f, 200f, 50f, 22, Color.white, 2, TextAnchor.MiddleCenter, fixe: true);
        p.Toucher(effacer, () => Notifications.ToutEffacer(), 25);
    }

    /// <summary>Ouvre ce que montre cette notification.</summary>
    public void OuvrirLaNotification(Notification n)
    {
        var a = Trouver(n.application);
        Notifications.Oublier(n.application, n.argument);
        if (a == null) { AllerAccueil(1); return; }
        if (a == Ouverte) a.RevenirAuDebut(); else Ouvrir(a);
        a.OuvrirDepuisUneNotification(n.argument);
    }

    private float prochainesBarres;
    private void LireLeReseau()
    {
        if ((prochainesBarres -= Time.deltaTime) > 0f) return;
        prochainesBarres = 0.5f;
        int b = Reseau.Barres(transform.position), avant = Barres;
        if (b == avant) return;
        Barres = b;
        ReseauChange?.Invoke(avant, b);
    }

    /// <summary>Un appui du joueur. Pendant la sortie, il est gardé et exécuté dès que le pouce est prêt.</summary>
    public void Recevoir(ActionTelephone a)
    {
        if (!Ouvert) return;
        if (Pret && enMemoire.Count == 0) Traiter(a);
        else if (enMemoire.Count < 8) enMemoire.Enqueue(a);
    }

    // En voiture, choisir ne demande aucun geste ; toucher, si
    private void Traiter(ActionTelephone a)
    {
        if (a is ActionTelephone.Valider or ActionTelephone.Retour) AuDoigt(() => { if (Ouvert) Executer(a); });
        else Executer(a);
    }

    private void Executer(ActionTelephone a)
    {
        if (Intercepter != null && Intercepter(a)) return;
        if (a != ActionTelephone.Retour) { Ecran.Recevoir(a); return; }
        if (Ouverte == null) Ranger();
        else if (Ecran.Page == pageRoute || !Ouverte.Retour()) AllerAccueil();
    }

    private void Update()
    {
        AuVolant.Avancer();
        SuivreLAppel(Time.deltaTime);
        SurveillerLaRoute();
        if (etaitOuvert && !Ouvert && !EnAppel) Fermer(); // un geste plus important a pris les bras
        SurveillerLaLampe();
        LireLeReseau();
        if (enregistrerDans > 0f && (enregistrerDans -= Time.deltaTime) <= 0f) EtatTelephone.Enregistrer();
        moteur.VitesseMaximale = Ouvert ? R.vitesse : 0f;
        while (Ouvert && Pret && enMemoire.Count > 0) Traiter(enMemoire.Dequeue());
        float dt = Time.deltaTime;
        foreach (var a in applications) a.Vivre(dt);
    }
}
