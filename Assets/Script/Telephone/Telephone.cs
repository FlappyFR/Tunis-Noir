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
    public bool Ouvert => Main.Actuelle is TelephoneEnMain.Etape.Sort or TelephoneEnMain.Etape.EnMain && Main.Tenu == TelephoneEnMain.Maniere.Ecran;
    public Lampe Lampe { get; private set; }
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
    public int Barres => 4;
    public bool NotificationEnAttente => false;
    internal bool StatutCache => Ecran.Page != null && Ecran.Page.SansStatut;

    private readonly List<ApplicationTelephone> applications = new List<ApplicationTelephone>();
    private AccueilTelephone accueil;
    private PageTelephone pageAccueil, pageVerrou;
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
        Lampe = gameObject.AddComponent<Lampe>();
        HautParleur = gameObject.AddComponent<HautParleur>();
        Attente = gameObject.AddComponent<PasserLeTemps>();
        Main.Coque = CoqueChoisie;
        Ecran = gameObject.AddComponent<EcranTelephone>();
        Vue = gameObject.AddComponent<VueAgrandie>();
        accueil = new AccueilTelephone(this);
        pageAccueil = new PageTelephone(Ecran, accueil.Accueil);
        pageVerrou = new PageTelephone(Ecran, accueil.Verrou);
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
        if (occupees != null) occupees.Liberer();
        if (posture != null && posture.Actuelle != Posture.AuRepos) posture.MettreAuRepos();
        Refus = "";
        enMemoire.Clear();
        if (!Main.Sortir()) { Refus = "les mains sont prises"; return false; }
        Main.Tenir(TelephoneEnMain.Maniere.Ecran);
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
        if (longtemps || NotificationEnAttente) { FermerLApplication(); Verrouille = true; pageVerrou.Perimer(); Ecran.Montrer(pageVerrou, 0); }
        else if (Ouverte != null) { Ouverte.Pause(false); Ouverte.Ouvrir(0); }
        else AllerAccueil(0);
    }

    /// <summary>Ferme l'écran et le range. vite : pour viser, courir, ou après un coup. Lampe allumée : il garde le téléphone en main, pour éclairer.</summary>
    public void Ranger(bool vite = false)
    {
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

    /// <summary>L'image d'un fond d'écran : un numéro, ou « photo:nom ». Une image disparue est remplacée par la première fournie.</summary>
    public Texture Fond(string nom) => Fond(nom, out _);

    /// <summary>perdu : cette image n'existe plus.</summary>
    public Texture Fond(string nom, out bool perdu)
    {
        perdu = false;
        if (R.fonds == null || R.fonds.Length == 0) return null;
        if (int.TryParse(nom, out int n) && n >= 0 && n < R.fonds.Length) return R.fonds[n];
        perdu = true;
        return R.fonds[0];
    }

    /// <summary>Remplit l'écran verrouillé.</summary>
    internal void MontrerLesNotifications(PageTelephone p) { }

    /// <summary>Un appui du joueur. Pendant la sortie, il est gardé et exécuté dès que le pouce est prêt.</summary>
    public void Recevoir(ActionTelephone a)
    {
        if (!Ouvert) return;
        if (Main.Pret && enMemoire.Count == 0) Executer(a);
        else if (enMemoire.Count < 8) enMemoire.Enqueue(a);
    }

    private void Executer(ActionTelephone a)
    {
        if (Intercepter != null && Intercepter(a)) return;
        if (a != ActionTelephone.Retour) { Ecran.Recevoir(a); return; }
        if (Ouverte == null) Ranger();
        else if (!Ouverte.Retour()) AllerAccueil();
    }

    private void Update()
    {
        if (etaitOuvert && !Ouvert) Fermer(); // un geste plus important a pris les bras
        SurveillerLaLampe();
        if (enregistrerDans > 0f && (enregistrerDans -= Time.deltaTime) <= 0f) EtatTelephone.Enregistrer();
        moteur.VitesseMaximale = Ouvert ? R.vitesse : 0f;
        while (Ouvert && Main.Pret && enMemoire.Count > 0) Executer(enMemoire.Dequeue());
        float dt = Time.deltaTime;
        foreach (var a in applications) a.Vivre(dt);
    }
}
