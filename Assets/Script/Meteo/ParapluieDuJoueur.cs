using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Le parapluie du joueur (docs/METEO.md, partie 9) : la touche P, l'achat, l'ami qu'on abrite, l'oubli, et la caméra qui voit à travers.
/// À la manette, la flèche gauche salue déjà et change d'épaule : un appui court garde ce rôle, un appui long ouvre ou ferme le parapluie. Sans parapluie, rien ne change.
/// </summary>
[DefaultExecutionOrder(-20)] // avant SalutDuJoueur et la caméra : ils demandent si la flèche est à eux
[RequireComponent(typeof(Parapluie))]
[DisallowMultipleComponent]
public class ParapluieDuJoueur : MonoBehaviour
{
    /// <summary>Prix, en millimes (provisoire).</summary>
    public const int Prix = 8000;
    public const float GainDePartage = 3f;
    private const float AppuiLong = 0.35f;
    /// <summary>Heures de jeu avant que quelqu'un le rapporte.</summary>
    public const double AvantDeRapporter = 4d;

    public static ParapluieDuJoueur DuJoueur { get; private set; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() { DuJoueur = null; Avec = null; }

    /// <summary>L'habitant qui marche sous son parapluie, ou null.</summary>
    public static Reconnaissance Avec { get; private set; }
    /// <summary>Il pleut sur la toile, juste au-dessus de sa tête : pour le son.</summary>
    public static bool SousLaToile => DuJoueur != null && DuJoueur.P.Protege;

    public Parapluie P { get; private set; }
    /// <summary>Par temps sec, on se demande ce qu'il fait là : les gens autour le regardent.</summary>
    public bool AttireLOeil { get; private set; }
    public bool Oublie => d.oublie;
    public Vector3 Ou => d.ou;

    [Serializable] private class Donnees { public bool a, tordu, oublie; public int couleur, retournements; public Vector3 ou; public string scene = ""; public double quand; }
    private Donnees d = new Donnees();
    private InputAction touche, fleche;
    private Squelette corps;
    private MoteurDeplacement moteur;
    private PlayerVehicleInteraction voiture;
    private Ramasser ramasser;
    private MarcherAvec pas;
    private ParapluieAuSol parTerre;
    private float appuye = -1f, prochain, finAvec, loinDepuis, prochaineGoutte;
    private int courte = -1;
    private bool long_;

    private void Awake()
    {
        DuJoueur = this;
        P = GetComponent<Parapluie>(); corps = GetComponent<Squelette>(); moteur = GetComponent<MoteurDeplacement>(); TryGetComponent(out voiture);
        touche = new InputAction("Parapluie", InputActionType.Button, "<Keyboard>/p");
        fleche = new InputAction("ParapluieManette", InputActionType.Button, "<Gamepad>/dpad/left");
        P.Lache += Tombe;
    }
    private void OnEnable() { touche.Enable(); fleche.Enable(); EtatTelephone.AvantDEnregistrer += Ecrire; EtatTelephone.Charge += Relire; }
    private void OnDisable() { touche.Disable(); fleche.Disable(); EtatTelephone.AvantDEnregistrer -= Ecrire; EtatTelephone.Charge -= Relire; Quitter(); }
    private void OnDestroy() { touche.Dispose(); fleche.Dispose(); if (P != null) P.Lache -= Tombe; if (ramasser != null) ramasser.Pris -= Reprendre; }
    private void Start()
    {
        if (TryGetComponent(out ramasser)) ramasser.Pris += Reprendre;
        if (!TryGetComponent(out pas)) pas = gameObject.AddComponent<MarcherAvec>();
        Relire();
    }

    private void Ecrire() { (d.a, d.couleur, d.retournements, d.tordu) = (P.Possede, P.Couleur, P.Retournements, P.Tordu); EtatTelephone.Actuel.Ecrire("parapluie", d); }
    private void Relire()
    {
        d = EtatTelephone.Actuel.Lire<Donnees>("parapluie") ?? new Donnees();
        if (d.a) P.Donner(d.couleur, d.retournements, d.tordu); else P.Oter();
        if (parTerre != null) Destroy(parTerre.gameObject);
        if (d.oublie && d.scene == gameObject.scene.name) Deposer(d.ou);
    }

    // ------------------------------------------------------------------
    // La touche
    // ------------------------------------------------------------------

    private bool Tranquille => P.Possede && (voiture == null || !voiture.IsInVehicle) && moteur.enabled;
    /// <summary>La flèche de la manette est au parapluie : un appui long peut suivre. Les autres attendent AppuiCourt.</summary>
    public static bool Garde(InputAction a) => DuJoueur != null && DuJoueur.Tranquille && a.activeControl != null && a.activeControl.device is Gamepad;
    /// <summary>La flèche vient d'être relâchée vite : elle garde son rôle habituel.</summary>
    public static bool AppuiCourt => DuJoueur != null && DuJoueur.courte == Time.frameCount;

    private void Commander()
    {
        if (touche.WasPressedThisFrame()) Basculer();
        if (fleche.WasPressedThisFrame()) (appuye, long_) = (Tranquille && !CommandesTelephone.Garde(fleche) ? Time.time : -1f, false);
        if (appuye < 0f) return;
        if (fleche.IsPressed()) { if (!long_ && Time.time - appuye >= AppuiLong) { long_ = true; Basculer(); } return; }
        if (!long_) courte = Time.frameCount;
        appuye = -1f;
    }

    /// <summary>Ouvre, ferme, ou le pose contre le mur quand il est à l'intérieur.</summary>
    public bool Basculer()
    {
        if (!Tranquille) return false;
        if (P.Actuelle is Parapluie.Etape.Ouvre or Parapluie.Etape.Ouvert) { P.Fermer(); return true; }
        if (SonMeteo.DansUnePiece(Tete)) return Poser();
        return P.Ouvrir();
    }

    private Vector3 Tete => corps.Valide ? corps.Tete.position + Vector3.up * 0.08f : transform.position + Vector3.up * 1.65f;

    // ------------------------------------------------------------------
    // L'avoir, le perdre, l'oublier
    // ------------------------------------------------------------------

    /// <summary>Un seul à la fois. couleur négative : au hasard, une des trois.</summary>
    public bool Recevoir(int couleur = -1)
    {
        if (P.Possede) return false;
        P.Donner(couleur >= 0 ? couleur : Hasard.Entier("parapluie", ModeleParapluie.Couleurs.Length, (long)(HeureJeu.Total * 60d)));
        return true;
    }

    /// <summary>Il le pose là. S'il part sans lui, il y reste.</summary>
    public bool Poser()
    {
        if (!P.Possede || P.EnMain) return false;
        (d.oublie, d.scene, d.quand) = (true, gameObject.scene.name, HeureJeu.Total);
        d.ou = transform.position + transform.right * 0.45f + transform.forward * 0.15f;
        (d.couleur, d.retournements, d.tordu) = (P.Couleur, P.Retournements, P.Tordu);
        P.Oter(); Deposer(d.ou);
        return true;
    }
    private void Deposer(Vector3 ou)
    {
        parTerre = ParapluieAuSol.Poser(d.couleur, ou + Vector3.up * 0.25f, Quaternion.Euler(0f, 37f, 80f), Vector3.zero, 0f, 0f, ou.y);
        parTerre.gameObject.AddComponent<ObjetARamasser>().nom = "Parapluie";
    }

    // Lâché : il peut le ramasser. Cassé : il n'a plus qu'à en acheter un autre
    private void Tombe(GameObject o, bool casse)
    {
        Quitter();
        if (casse) { o.AddComponent<ObjetOublie>(); return; }
        if (parTerre != null && !d.oublie) parTerre.gameObject.AddComponent<ObjetOublie>();
        parTerre = o.GetComponent<ParapluieAuSol>();
        (d.oublie, d.scene, d.quand, d.ou, d.couleur) = (true, gameObject.scene.name, HeureJeu.Total, o.transform.position, parTerre.Modele.Couleur);
        o.AddComponent<ObjetARamasser>().nom = "Parapluie";
    }

    private void Reprendre(ObjetARamasser o)
    {
        if (o == null || !o.TryGetComponent<ParapluieAuSol>(out var s)) return;
        if (!P.Possede) P.Donner(s.Modele.Couleur, d.retournements, d.tordu);
        d.oublie = false; parTerre = null;
        Destroy(o.gameObject);
    }

    // Quelqu'un du quartier l'a trouvé
    private void Rapporter()
    {
        if (P.Possede) { d.oublie = false; if (parTerre != null) parTerre.gameObject.AddComponent<ObjetOublie>(); parTerre = null; return; } // il en a racheté un
        if (HeureJeu.Total - d.quand < AvantDeRapporter || (transform.position - d.ou).sqrMagnitude < 400f) return;
        foreach (var r in Reconnaissance.Tous)
        {
            if (r.Niveau < NiveauDeLien.DuQuartier || !r.PeutParler || r.Lien.boude || ApparenceDuJoueur.VisageCache || (r.transform.position - transform.position).sqrMagnitude > 9f) continue;
            P.Donner(d.couleur, d.retournements, d.tordu);
            d.oublie = false; if (parTerre != null) Destroy(parTerre.gameObject); parTerre = null;
            SousTitres.Dire(r.Nom, "Tu as oublié ça l'autre jour. Je l'ai reconnu : personne d'autre n'oserait.", 0f, r.transform);
            if (r.Gestes != null && !r.Gestes.EnCours) r.Gestes.Jouer(GesteDeRue.SigneDeTete, () => Tete);
            Rapporteur = r;
            return;
        }
    }
    /// <summary>Le dernier qui l'a rapporté (essais).</summary>
    public Reconnaissance Rapporteur { get; private set; }

    // ------------------------------------------------------------------
    // Le partager
    // ------------------------------------------------------------------

    private void Partager()
    {
        if (!P.Protege || Meteo.Etat.pluie < 0.5f || moteur.VitesseSol > 2.4f || CarteAbri.Abrite(Tete + Vector3.up * 1f)) return;
        foreach (var r in Reconnaissance.Tous)
        {
            if (r.Niveau < NiveauDeLien.TeteConnue || !r.PeutParler || r.Lien.boude || ApparenceDuJoueur.VisageCache || (r.transform.position - transform.position).sqrMagnitude > 1.7f * 1.7f) continue;
            if (Mathf.Abs(r.transform.position.y - transform.position.y) > 0.6f || CarteAbri.Abrite(r.transform.position + Vector3.up * 1.75f) || r.TryGetComponent<Parapluie>(out var sien) && sien.Protege) continue;
            if (r == dernier && Time.time < finAvec + 20f) continue; // il vient de le quitter
            Avec = dernier = r; finAvec = Time.time + 75f; loinDepuis = -1f;
            P.Avec = r.transform; pas.Suivre(r.transform);
            bool premier = Familiarite.Partager(r.Lien, GainDePartage);
            SousTitres.Dire(r.Nom, premier ? "Il y a de la place pour deux ? Que Dieu te garde." : "Encore toi, et encore ton parapluie. Le quartier est sauvé.", 0f, r.transform);
            return;
        }
    }
    private Reconnaissance dernier;

    // Au même pas, à sa gauche
    private void Accompagner()
    {
        var r = Avec;
        float ecart = r != null ? Vector3.ProjectOnPlane(r.transform.position - transform.position, Vector3.up).magnitude : 99f;
        if (ecart > 3.5f) { if (loinDepuis < 0f) loinDepuis = Time.time; } else loinDepuis = -1f;
        if (r == null || !P.Protege || !r.PeutParler || Meteo.Etat.pluie < 0.3f || Time.time > finAvec || loinDepuis > 0f && Time.time - loinDepuis > 2.5f) { Quitter(); return; }
        Vector3 marche = Vector3.ProjectOnPlane(moteur.Vitesse, Vector3.up), devant = marche.magnitude > 0.3f ? marche.normalized : Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        Vector3 cote = -Vector3.Cross(Vector3.up, devant);
        r.PosteImpose = (transform.position + cote * 0.62f + marche * 0.5f, devant, Mathf.Clamp(marche.magnitude + Mathf.Clamp(ecart - 0.6f, 0f, 1f), 0.9f, 2.4f));
    }
    private void Quitter()
    {
        if (Avec != null) { Avec.PosteImpose = null; finAvec = Time.time; }
        if (P != null) P.Avec = null;
        if (pas != null && pas.Compagnon != null) pas.Arreter();
        Avec = null;
    }

    // ------------------------------------------------------------------
    // Chaque image
    // ------------------------------------------------------------------

    private void Update()
    {
        Commander();
        if (Avec != null) Accompagner();
        if (Time.time < prochain) return;
        prochain = Time.time + 0.4f;
        if (d.oublie) Rapporter();
        AttireLOeil = P.Protege && (!Meteo.Actif || Meteo.Etat.pluie < 0.1f) && SolMouille.Humidite < 0.3f;
        if (!P.EnMain) return;
        if (P.Actuelle == Parapluie.Etape.Ouvert && SonMeteo.DansUnePiece(Tete)) { P.Fermer(); return; }
        if (AttireLOeil) SeFaireRegarder(); else if (Avec == null) Partager();
    }

    private void SeFaireRegarder()
    {
        Vector3 t = Tete;
        foreach (var c in CorpsPNJ.Tous)
        {
            if (c == null || !c.Debout || !c.Valide || (c.transform.position - t).sqrMagnitude > 144f) continue;
            if (Vector3.Angle(c.transform.forward, t - c.transform.position) < 95f) c.Regard.Attirer(4, t + Vector3.up * 0.3f, 0.9f);
        }
    }

    // Une fois la caméra et l'objet en place : la toile s'efface si elle est devant l'image, et l'eau tombe des baleines
    private void LateUpdate()
    {
        var m = P.Modele;
        if (m == null || m.Ouverture < 0.5f || !m.gameObject.activeSelf) return;
        var oeil = OeilDuJoueur.Camera;
        if (oeil == null) return;
        if (Devant(oeil.transform.position, oeil.transform.forward, m)) Transparence.De(m.gameObject).Demander(0.18f);
        float pluie = Meteo.Actif ? Meteo.Etat.pluie : 0f;
        if (pluie < 0.5f || Time.time < prochaineGoutte || CarteAbri.Abrite(m.Toile)) return;
        prochaineGoutte = Time.time + 0.6f / Mathf.Clamp(pluie, 2f, 25f);
        float a = UnityEngine.Random.Range(0, 8) * 45f * Mathf.Deg2Rad;
        EffetsEau.Goutte(m.transform.TransformPoint(new Vector3(Mathf.Sin(a) * ModeleParapluie.Rayon, ModeleParapluie.Tige - 0.22f, Mathf.Cos(a) * ModeleParapluie.Rayon)), moteur.Vitesse + Vector3.down * 0.3f, UnityEngine.Random.Range(0.010f, 0.017f), 0.9f);
    }
    /// <summary>La toile est entre l'œil et ce qu'il regarde, ou juste contre lui.</summary>
    public static bool Devant(Vector3 oeil, Vector3 sens, ModeleParapluie m)
    {
        Vector3 c = m.Toile, n = m.transform.up;
        if ((c - oeil).sqrMagnitude < 0.8f * 0.8f) return true;
        // Le disque du bord coupe-t-il le milieu de l'image ?
        float de = Vector3.Dot(sens, n);
        if (Mathf.Abs(de) < 0.02f) return false;
        float x = Vector3.Dot(c - n * 0.05f - oeil, n) / de;
        return x > 0f && x < 8f && (oeil + sens * x - c).sqrMagnitude < 0.62f * 0.62f;
    }
}
