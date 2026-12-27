using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Le joueur se sert d'un distributeur : E (triangle), il marche jusqu'à lui, glisse sa carte, tape au clavier, prend ou donne les billets.
/// Il tourne le dos à la rue : un coup ou un pas de côté arrête tout, et rien n'est débité tant que les billets n'ont pas changé de main.
/// </summary>
[DefaultExecutionOrder(-6)] // après les commandes, avant le moteur ; et avant MainsIK pour les mains
[DisallowMultipleComponent]
public class AuDistributeur : MonoBehaviour
{
    public enum Etape { Rien, Approche, Carte, Choix, Tape, Billets, Range }
    private enum Menu { Accueil, Retirer, Deposer, Question, Fini }

    private const float Portee = 2.4f;
    /// <summary>Au-delà, d'un coup, la banque demande d'où vient l'argent.</summary>
    public const long SeuilDeLaQuestion = 5000 * Portefeuille.Dinar;
    /// <summary>Après trois mensonges, elle refuse les gros dépôts.</summary>
    private const int MensongesAcceptes = 3;

    public Etape Actuelle { get; private set; }
    public bool EnCours => Actuelle > Etape.Approche;
    public Distributeur APortee { get; private set; }
    public Distributeur Machine { get; private set; }
    public string Message => Actuelle == Etape.Rien && APortee != null ? "E : distributeur" : "";
    public int Mensonges { get => d.mensonges; private set => d.mensonges = value; }
    /// <summary>Les lignes de l'écran en ce moment, et celle qui est choisie (essais).</summary>
    public IReadOnlyList<(string nom, Action faire)> Lignes => lignes;
    public int Choisie { get; private set; }
    public string Phrase { get; private set; } = "";

    [Serializable] private class Donnees { public int mensonges; }
    private Donnees d = new Donnees();
    private readonly List<(string nom, Action faire)> lignes = new List<(string, Action)>();
    private ThirdPersonController personnage;
    private MoteurDeplacement moteur;
    private GestionnaireEtats etats;
    private CommandesJoueur commandes;
    private InventaireArmes armes;
    private MainsIK mains;
    private Regard regard;
    private Squelette corps;
    private Sante sante;
    private Telephone telephone;
    private Etat etat;
    private InputAction touche, haut, bas, valider, annuler;
    private InputAction[] toutes;
    private Menu menu;
    private Vector3 but;
    private float debut, prochain, coupAvant, touchee = -9f, immobile;
    private int toucheDuClavier, frappes;
    private long montant;
    private bool depot, stickLibre, attendRelachement, pris;
    private GameObject billets;
    private EcranDeDistributeur affichage;

    private void Awake()
    {
        personnage = GetComponent<ThirdPersonController>();
        moteur = GetComponent<MoteurDeplacement>();
        etats = GetComponent<GestionnaireEtats>();
        mains = GetComponent<MainsIK>();
        corps = GetComponent<Squelette>();
        sante = GetComponent<Sante>();
        telephone = GetComponent<Telephone>();
        TryGetComponent(out commandes); TryGetComponent(out armes); TryGetComponent(out regard);
        etat = new Etat("Distributeur", Priorites.Geste) { PrendLeHaut = true, DelaiDuHaut = 0.2f, IK = new Poids(1f, 1f, 1f, 0f), Fin = _ => Lacher() };
        InputAction A(string nom, params string[] t) { var a = new InputAction(nom, InputActionType.Button); foreach (var x in t) a.AddBinding(x); return a; }
        toutes = new[]
        {
            touche = A("Distributeur", "<Keyboard>/e", "<Gamepad>/buttonNorth"),
            haut = A("DabHaut", "<Keyboard>/upArrow", "<Gamepad>/dpad/up"), bas = A("DabBas", "<Keyboard>/downArrow", "<Gamepad>/dpad/down"),
            valider = A("DabValider", "<Keyboard>/enter", "<Keyboard>/numpadEnter", "<Gamepad>/buttonSouth"), annuler = A("DabRetour", "<Keyboard>/backspace", "<Gamepad>/buttonEast"),
        };
        Relire();
        EtatTelephone.Charge += Relire;
        EtatTelephone.AvantDEnregistrer += Garder;
    }

    private void Relire() => d = EtatTelephone.Actuel.Lire<Donnees>("distributeur");
    private void Garder() => EtatTelephone.Actuel.Ecrire("distributeur", d);
    private void OnEnable() { foreach (var a in toutes) a.Enable(); }
    private void OnDisable() { Quitter(); CommandesTelephone.Ailleurs = false; foreach (var a in toutes) a.Disable(); }
    private void OnDestroy()
    {
        foreach (var a in toutes) a.Dispose();
        EtatTelephone.Charge -= Relire;
        EtatTelephone.AvantDEnregistrer -= Garder;
        if (billets != null) Destroy(billets);
        if (affichage != null) Destroy(affichage.gameObject);
    }

    // ------------------------------------------------------------------
    // Le trouver, y aller
    // ------------------------------------------------------------------

    private Distributeur Chercher()
    {
        if (!personnage.isActiveAndEnabled || !moteur.enabled || !moteur.AuSol || etats.Corps != null || armes != null && armes.ArmeAPortee) return null;
        Distributeur choix = null;
        float mieux = Portee;
        foreach (var x in Distributeur.Tous)
        {
            Vector3 v = x.debout.position - transform.position;
            if (Mathf.Abs(v.y) > 0.6f) continue;
            v.y = 0f;
            // Il faut être devant, et le regarder à peu près
            if (v.magnitude < mieux && Vector3.Dot(transform.position - x.clavier.position, x.Face) < 0f && (v.magnitude < 0.8f || Vector3.Dot(v.normalized, transform.forward) > 0.1f)) (mieux, choix) = (v.magnitude, x);
        }
        return choix;
    }

    private void Update()
    {
        if (attendRelachement && Actuelle <= Etape.Approche && !haut.IsPressed() && !bas.IsPressed() && !valider.IsPressed() && !annuler.IsPressed()) CommandesTelephone.Ailleurs = attendRelachement = false;
        switch (Actuelle)
        {
            case Etape.Rien:
                if (Time.time >= prochain) { prochain = Time.time + 0.15f; APortee = Chercher(); }
                if (APortee != null && touche.WasPressedThisFrame()) Aller(APortee);
                return;
            case Etape.Approche: Approcher(); return;
        }
        // Un coup, un pas : il lâche tout
        if (!etat.EnCours || Machine == null || sante.DernierDegat > coupAvant) { Quitter(); return; }
        bool bouge = commandes != null && commandes.VeutBouger();
        if (!bouge) stickLibre = true; else if (stickLibre) { Quitter(); return; }
        SePlacer();
        float t = Time.time - debut;
        switch (Actuelle)
        {
            case Etape.Carte: if (t > 1.15f) { Son(R.dabCarte); Montrer(Menu.Accueil); } break;
            case Etape.Choix: Choisir(); break;
            case Etape.Tape: Taper(t); break;
            case Etape.Billets: Billets(t); break;
            case Etape.Range: if (t > 0.75f) Quitter(); break;
        }
    }

    /// <summary>Va jusqu'à ce distributeur et s'en sert.</summary>
    public bool Aller(Distributeur x)
    {
        if (Actuelle != Etape.Rien || x == null || etats.Corps != null) return false;
        if (telephone != null && telephone.Ouvert) telephone.Ranger();
        if (armes != null && armes.CaseVoulue != 0) armes.Choisir(0);
        (Machine, Actuelle, debut, immobile, stickLibre, APortee) = (x, Etape.Approche, Time.time, -1f, false, null);
        but = x.debout.position;
        return true;
    }

    private void Approcher()
    {
        float t = Time.time - debut;
        if (Machine == null || !personnage.enabled || etats.Corps != null || t > 7f) { Actuelle = Etape.Rien; return; }
        bool bouge = commandes != null && commandes.VeutBouger();
        if (!bouge) stickLibre = true; else if (stickLibre || t > 0.8f) { Actuelle = Etape.Rien; return; }
        Vector3 v = Vector3.ProjectOnPlane(but - transform.position, Vector3.up);
        float loin = v.magnitude;
        if (moteur.VitesseSol < 0.15f) { if (immobile < 0f) immobile = Time.time; } else immobile = -1f;
        bool coince = immobile > 0f && Time.time - immobile > 0.4f && t > 0.6f;
        // Arrivé, et les mains libres
        if (loin < 0.12f || coince && loin < 0.35f)
        {
            moteur.Arreter();
            if (armes != null && armes.ArmeSortie || telephone != null && telephone.Main.MainPrise) return;
            Commencer();
            return;
        }
        if (coince && Time.time - immobile > 1.2f) { Actuelle = Etape.Rien; return; }
        moteur.AccroupiVoulu = false;
        moteur.Ordonner(v.normalized * Mathf.Clamp(loin / 0.35f, 0.3f, 1f), Allure.Marche);
        moteur.FaceVers = loin < 0.7f ? Machine.Face : Vector3.zero;
    }

    private void Commencer()
    {
        if (!etats.Demander(etat)) { Actuelle = Etape.Rien; return; }
        moteur.Arreter();
        (coupAvant, montant, Phrase, frappes) = (sante.DernierDegat, 0, "", 0);
        stickLibre = commandes == null || !commandes.VeutBouger();
        CommandesTelephone.Ailleurs = true;
        Passer(Etape.Carte);
    }

    private void SePlacer()
    {
        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(Machine.Face), 240f * Time.deltaTime);
        Vector3 v = Vector3.ProjectOnPlane(but - transform.position, Vector3.up);
        if (v.sqrMagnitude > 0.0004f) moteur.AvancerAuSol(Vector3.ClampMagnitude(v * 5f, 0.5f) * Time.deltaTime);
    }

    private void Passer(Etape e) => (Actuelle, debut) = (e, Time.time);

    /// <summary>Il s'en va, à n'importe quel moment. Une opération pas finie n'a jamais eu lieu.</summary>
    public void Quitter()
    {
        if (Actuelle == Etape.Rien) return;
        Actuelle = Etape.Rien;
        if (etat.EnCours) etats.Terminer(etat); else Lacher();
        prochain = Time.time + 0.5f;
    }

    private void Lacher()
    {
        Actuelle = Etape.Rien;
        if (mains != null) { mains.Relacher(0); mains.Relacher(1); }
        if (Machine != null) { Machine.Ouvert = false; Machine.Afficher(null); }
        if (billets != null) billets.SetActive(false);
        if (affichage != null) affichage.Montrer(false);
        attendRelachement = true;
        Machine = null;
    }

    // ------------------------------------------------------------------
    // L'écran
    // ------------------------------------------------------------------

    private static ReglagesTelephone R => ReglagesTelephone.ParDefaut;
    private void Son(SonVarie s) { if (Machine != null) SonsDuJeu.Jouer(s, Machine.ecran.position, 1f, 14f); }

    private void Montrer(Menu m)
    {
        (menu, Choisie) = (m, 0);
        lignes.Clear();
        string titre = "";
        void L(string nom, Action faire) => lignes.Add((nom, faire));
        switch (m)
        {
            case Menu.Accueil:
                titre = "Que voulez-vous faire ?";
                L("Retirer", () => Montrer(Menu.Retirer));
                L("Déposer", () => Montrer(Menu.Deposer));
                L("Reprendre la carte", Finir);
                break;
            case Menu.Retirer:
                titre = "Retirer";
                foreach (int n in new[] { 20, 50, 100, 200, 500 }) { long x = n * Portefeuille.Dinar; if (x <= Portefeuille.Compte) L(Portefeuille.Court(x), () => Operer(x, false)); }
                L("Retour", () => Montrer(Menu.Accueil));
                break;
            case Menu.Deposer:
                titre = "Déposer";
                foreach (int n in new[] { 50, 100, 500, 1000 }) { long x = n * Portefeuille.Dinar; if (x < Portefeuille.Especes) L(Portefeuille.Court(x), () => Operer(x, true)); }
                if (Portefeuille.Especes > 0) { long tout = Portefeuille.Especes; L($"Tout, {Portefeuille.Court(tout)}", () => Operer(tout, true)); }
                L("Retour", () => Montrer(Menu.Accueil));
                break;
            case Menu.Question:
                titre = "D'où vient cet argent ?";
                L("Dire la vérité", () => { Phrase = "Merci. C'est noté."; Commander(); });
                L("Inventer quelque chose", Mentir);
                L("Renoncer", () => { Phrase = ""; Montrer(Menu.Accueil); });
                break;
            case Menu.Fini:
                titre = depot ? "Dépôt fait" : "Retrait fait";
                L("Autre opération", () => { Phrase = ""; Montrer(Menu.Accueil); });
                L("Reprendre la carte", Finir);
                Choisie = 1;
                break;
        }
        Passer(Etape.Choix);
        Dessiner(titre);
    }

    private void Dessiner(string titre)
    {
        if (affichage == null) affichage = EcranDeDistributeur.Creer();
        affichage.Remplir(titre, Phrase, lignes, Choisie);
        affichage.Montrer(true);
        Machine.Afficher("DAR FLOUS\n\n" + titre);
        titreActuel = titre;
    }
    private string titreActuel = "";

    private void Choisir()
    {
        int avant = Choisie;
        if (haut.WasPressedThisFrame()) Choisie--;
        if (bas.WasPressedThisFrame()) Choisie++;
        Choisie = (Choisie + lignes.Count) % lignes.Count;
        if (Choisie != avant) { Toucher(); affichage.Remplir(titreActuel, Phrase, lignes, Choisie); }
        if (Time.time - debut < 0.12f) return;
        if (annuler.WasPressedThisFrame()) { Toucher(); if (menu is Menu.Accueil or Menu.Fini) Finir(); else { Phrase = ""; Montrer(Menu.Accueil); } }
        else if (valider.WasPressedThisFrame() || touche.WasPressedThisFrame()) { Toucher(); lignes[Choisie].faire(); }
    }

    // Le doigt appuie sur une touche : pas toujours la même
    private void Toucher() { touchee = Time.time; toucheDuClavier = (toucheDuClavier + 5) % 12; Son(R.dabTouche); }

    // ------------------------------------------------------------------
    // Une opération
    // ------------------------------------------------------------------

    private void Operer(long combien, bool deposer)
    {
        (montant, depot, Phrase) = (combien, deposer, "");
        if (deposer && combien > SeuilDeLaQuestion)
        {
            if (Mensonges >= MensongesAcceptes) { Phrase = "Dépôt refusé. Passez à l'agence."; Montrer(Menu.Accueil); return; }
            Montrer(Menu.Question);
            return;
        }
        Commander();
    }

    private void Mentir() { Mensonges++; Phrase = "Bien. C'est noté."; Commander(); }

    private void Commander() { (frappes, pris) = (0, false); Passer(Etape.Tape); lignes.Clear(); Dessiner("Un instant…"); }

    private void Taper(float t)
    {
        // Son code, quatre touches
        if (frappes < 4) { if (t > 0.15f + frappes * 0.24f) { frappes++; Toucher(); } return; }
        if (t < 1.45f) return;
        Machine.Ouvert = true;
        Son(R.dabBillets);
        Passer(Etape.Billets);
    }

    // L'argent change de main d'un seul coup, au moment où la main touche les billets
    private const float Sortie = 1.1f, Prise = 1.75f, Fin = 2.5f;
    private void Billets(float t)
    {
        if (!pris && t > Prise)
        {
            pris = true;
            if (!(depot ? Portefeuille.Deposer(montant) : Portefeuille.Retirer(montant))) { Machine.Ouvert = false; Phrase = "Opération impossible."; Montrer(Menu.Accueil); return; }
            Son(R.dabPrise);
        }
        if (t > Prise + 0.35f) Machine.Ouvert = false;
        if (t < Fin) return;
        if (billets != null) billets.SetActive(false);
        Phrase = $"Compte : {Portefeuille.Ecrire(Portefeuille.Compte)}\nEn poche : {Portefeuille.Ecrire(Portefeuille.Especes)}";
        Montrer(Menu.Fini);
    }

    private void Finir() { Phrase = ""; lignes.Clear(); affichage.Montrer(false); Machine.Afficher("DAR FLOUS\n\nÀ bientôt"); Son(R.dabCarte); Passer(Etape.Range); }

    // ------------------------------------------------------------------
    // Les mains et les yeux
    // ------------------------------------------------------------------

    private void LateUpdate()
    {
        if (!EnCours || Machine == null || !corps.Valide) return;
        float t = Time.time - debut;
        Vector3 devant = Machine.Face, droite = transform.right, haut = Vector3.up;
        // La main gauche reste sur le bord de la tablette
        Vector3 bord = Machine.clavier.position - droite * 0.23f - devant * 0.075f + haut * -0.012f;
        if (regard != null) regard.Attirer(1, Actuelle == Etape.Billets && t > Sortie * 0.7f ? Machine.fente.position : t < 0.4f && Actuelle == Etape.Tape || Time.time - touchee < 0.3f ? Machine.clavier.position : Machine.ecran.position, 0.3f);
        mains.Poser(0, bord, (haut - devant * 0.35f).normalized, (devant + droite * 0.35f).normalized, 0.9f, 0.35f, Doigts.Detendus);

        if (Actuelle is Etape.Carte or Etape.Range)
        {
            // La carte : elle entre au début, elle ressort à la fin
            float pousse = Actuelle == Etape.Carte ? Mathf.SmoothStep(0f, 1f, (t - 0.55f) / 0.35f) : 1f - Mathf.SmoothStep(0f, 1f, (t - 0.35f) / 0.35f);
            mains.Poser(1, Machine.carte.position - devant * Mathf.Lerp(0.075f, 0.02f, pousse), haut, devant, 1f, 0.35f, Doigts.Pince);
            return;
        }
        if (Actuelle == Etape.Billets) { MainAuxBillets(t, devant, haut); return; }
        // L'index sur une touche : il descend, puis se relève
        float appui = Mathf.Clamp01(1f - Mathf.Abs(Time.time - touchee - 0.06f) / 0.09f);
        Vector3 place = Machine.clavier.position + droite * ((toucheDuClavier % 3 - 1.5f) * 0.046f) + devant * ((1.5f - toucheDuClavier / 3) * 0.028f) + haut * ((1.5f - toucheDuClavier / 3) * 0.014f);
        mains.Poser(1, place + (haut - devant * 0.4f) * Mathf.Lerp(0.055f, 0.002f, appui), (haut - devant * 0.45f).normalized, (devant - haut * 0.55f).normalized, 1f, 0.12f, Doigts.Index);
    }

    private void MainAuxBillets(float t, Vector3 devant, Vector3 haut)
    {
        if (billets == null) billets = Instantiate(R.liasse);
        var os = corps.Bras[1].bas;
        Vector3 fente = Machine.fente.position;
        float sort = Mathf.SmoothStep(0f, 1f, (t - (Sortie - 0.45f)) / 0.45f);
        Vector3 dehors = fente - devant * 0.045f;
        Vector3 paume = (haut * 0.9f - devant * 0.3f).normalized;
        if (depot)
        {
            // Il les sort de sa poche, les présente, la machine les avale
            Vector3 poche = corps.Bassin.position + transform.right * 0.2f + transform.forward * 0.1f - haut * 0.02f;
            bool cherche = t < 0.75f;
            float avale = Mathf.SmoothStep(0f, 1f, (t - Prise) / 0.35f);
            mains.Poser(1, cherche ? poche : dehors - devant * 0.03f, cherche ? transform.right : paume, cherche ? -haut : devant, 1f, cherche ? 0.3f : 0.4f, Doigts.Pince);
            billets.SetActive(t > 0.7f && avale < 1f);
            if (t < Prise) Tenir(os, devant); else billets.transform.position = Vector3.Lerp(dehors, fente + devant * 0.07f, avale);
            return;
        }
        // Les billets sortent, il les prend et les met dans sa poche
        bool vers = t < Prise + 0.05f;
        Vector3 fond = corps.Bassin.position + transform.right * 0.2f + transform.forward * 0.1f - haut * 0.02f;
        Vector3 attente = Machine.clavier.position - devant * 0.12f + transform.right * 0.12f - haut * 0.02f;
        mains.Poser(1, t < Sortie ? attente : vers ? dehors - devant * 0.035f : fond, vers ? paume : transform.right, vers ? devant : -haut, 1f, t < Sortie ? 0.3f : 0.38f, t < Sortie ? Doigts.Detendus : Doigts.Pince);
        billets.SetActive(t > Sortie - 0.45f && t < Fin - 0.18f);
        if (t < Prise) billets.transform.SetPositionAndRotation(Vector3.Lerp(fente + devant * 0.07f, dehors, sort), Quaternion.LookRotation(devant, haut)); else Tenir(os, devant);
    }

    // Entre le pouce et les doigts
    private void Tenir(Transform poignet, Vector3 devant)
    {
        var main = mains.Mains[1];
        billets.transform.SetPositionAndRotation(main.Bout, Quaternion.LookRotation((main.Bout - poignet.position).normalized, transform.up));
    }
}
