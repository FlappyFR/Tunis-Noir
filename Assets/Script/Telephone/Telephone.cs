using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Ce que le joueur demande à son téléphone. Les touches qui le demandent sont dans CommandesTelephone.</summary>
public enum ActionTelephone { Haut, Bas, Gauche, Droite, Valider, Retour }

/// <summary>
/// Le téléphone du joueur (docs/TELEPHONE.md) : sorti ou non, ce qui le fait ranger, et les appuis gardés en mémoire pendant qu'il le sort.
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
    public bool Ouvert => Main.Actuelle is TelephoneEnMain.Etape.Sort or TelephoneEnMain.Etape.EnMain;
    /// <summary>Pourquoi il n'a pas pu le sortir, la dernière fois.</summary>
    public string Refus { get; private set; } = "";
    /// <summary>Une action arrive à l'écran, une fois le pouce prêt.</summary>
    public event Action<ActionTelephone> Action;
    public event Action Ouverture, Fermeture;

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
    }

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
    }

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
        etaitOuvert = true;
        Ouverture?.Invoke();
        return true;
    }

    /// <summary>vite : pour viser, courir, ou après un coup.</summary>
    public void Ranger(bool vite = false)
    {
        if (Main.Actuelle == TelephoneEnMain.Etape.Range) return;
        Main.Ranger(vite);
        Fermer();
    }

    private void Fermer()
    {
        if (!etaitOuvert) return;
        etaitOuvert = false;
        enMemoire.Clear();
        Fermeture?.Invoke();
    }

    /// <summary>Un appui du joueur. Pendant la sortie, il est gardé et exécuté dès que le pouce est prêt.</summary>
    public void Recevoir(ActionTelephone a)
    {
        if (!Ouvert) return;
        if (Main.Pret && enMemoire.Count == 0) Executer(a);
        else if (enMemoire.Count < 8) enMemoire.Enqueue(a);
    }

    private void Executer(ActionTelephone a)
    {
        if (Action == null && a == ActionTelephone.Retour) { Ranger(); return; }
        Action?.Invoke(a);
    }

    private void Update()
    {
        if (etaitOuvert && !Ouvert) Fermer(); // un geste plus important a pris les bras
        moteur.VitesseMaximale = Ouvert ? R.vitesse : 0f;
        while (Ouvert && Main.Pret && enMemoire.Count > 0) Executer(enMemoire.Dequeue());
    }
}
