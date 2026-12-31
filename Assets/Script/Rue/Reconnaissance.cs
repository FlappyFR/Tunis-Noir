using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Comment un habitant accueille le joueur : son niveau dit s'il le connaît, le respect et la peur disent comment.</summary>
public enum Maniere { Regard, SigneDeTete, Signe, GrandSalut, Poli, YeuxBaisses, SeDetourne, Rentre }

/// <summary>
/// Un habitant composé à la main, qui finit par connaître le joueur (docs/LA_RUE_REAGIT.md, partie 5). Il le reconnaît à une certaine distance,
/// le salue à sa manière, attend sa réponse, se vexe s'il est ignoré, et un proche vient lui parler.
/// À poser sur un passant (PedestrianAI) avec une FichePNJ. Ce que vaut le lien est dans Familiarite.
/// </summary>
[DefaultExecutionOrder(-20)]
[DisallowMultipleComponent]
public partial class Reconnaissance : MonoBehaviour
{
    public enum Phase { Tranquille, Hesite, Attend, Rejoint, Discute, Rentre }

    [Header("Qui il est")]
    [Tooltip("Identifiant dans la sauvegarde : ne plus le changer.")] [SerializeField] private string cle = "";
    [SerializeField] private string nom = "";
    [Tooltip("Comment il appelle le joueur.")] [SerializeField] private string surnomDuJoueur = "champion";
    [Header("Son poste")]
    [Tooltip("Il reste où il est posé et y revient. Sinon il se promène comme un passant.")] [SerializeField] private bool resteAuPoste = true;
    [Tooltip("Où il rentre quand il a peur et n'aime pas le joueur. Vide : il lui tourne le dos.")] [SerializeField] private Transform boutique;
    [Header("Ce qu'il vend")]
    [Tooltip("Vide : on peut seulement lui parler.")] [SerializeField] private string vend = "";
    [Tooltip("Prix en millimes (1 DT = 1000).")] [SerializeField] private int prix = 1000;
    [SerializeField] private string phraseDeVente = "";
    [Tooltip("Ce qu'il garde pour un proche. Vide : rien.")] [SerializeField] private string phraseGarde = "";

    private static readonly List<Reconnaissance> tous = new List<Reconnaissance>();
    public static IReadOnlyList<Reconnaissance> Tous => tous;
    /// <summary>Un habitant vient d'accueillir le joueur, ou de réagir à son silence.</summary>
    public static event Action<Reconnaissance, Maniere> Accueille;
    private static readonly List<(double quand, Vector3 ou)> salutsDeLaRue = new List<(double, Vector3)>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Vider() { tous.Clear(); Accueille = null; salutsDeLaRue.Clear(); }
    /// <summary>Une partie vient d'être chargée : les délais entre deux saluts repartent.</summary>
    public static void OublierLaRue() { salutsDeLaRue.Clear(); RepliquesDeRue.Oublier(); foreach (var r in tous) { r.dernierSalut = double.NegativeInfinity; r.passage = false; r.Arreter(); } }

    public string Cle => cle;
    public string Nom => nom;
    public Familiarite.Lien Lien => Familiarite.De(cle);
    public NiveauDeLien Niveau => Familiarite.Niveau(Lien.valeur);
    public Phase Actuelle { get; private set; }
    /// <summary>Dernière manière d'accueillir le joueur (panneau, essais).</summary>
    public Maniere DerniereManiere { get; private set; }
    /// <summary>Il attend que le joueur réponde.</summary>
    public bool AttendUneReponse => Actuelle == Phase.Attend;
    public CorpsPNJ Corps => corps;
    public GesteSocial Gestes => gestes;
    public string NomDuJoueur => ReglagesRue.ParDefaut.nomDuJoueur != "" ? ReglagesRue.ParDefaut.nomDuJoueur : surnomDuJoueur;
    /// <summary>Distance à laquelle il reconnaît le joueur en ce moment (m). 0 : visage caché.</summary>
    public float DistanceDeReconnaissance => ApparenceDuJoueur.VisageCache ? 0f : Familiarite.Distance(Lien.valeur) * Eclairement.Facteur * SensMeteo.Vue;
    /// <summary>Le temps ou une mission lui donne un autre poste : où, et vers où il regarde. Nul : le sien.</summary>
    public (Vector3 ou, Vector3 face, float vitesse)? PosteImpose { get; set; }
    /// <summary>Il se tient à son poste, le sien ou celui qu'on lui a donné.</summary>
    public bool AuPoste => Vector3.ProjectOnPlane((PosteImpose?.ou ?? poste) - transform.position, Vector3.up).magnitude < 0.8f;
    public Vector3 Poste => poste;
    public static bool FaitNuit => JourEtNuit.FaitNuit || HeureJeu.Moment == MomentDuJour.Nuit;

    private static ReglagesRue R => ReglagesRue.ParDefaut;
    private CorpsPNJ corps;
    private PedestrianAI ia;
    private EtatBlesse blesse;
    private ReactionPhoto photo;
    private GesteSocial gestes;
    private FichePNJ fiche;
    private Vector3 poste, faceAuPoste;
    private double dernierSalut = double.NegativeInfinity;
    private bool passage, voit;
    private double perduDepuis;
    private float prochainRegard, debut, finDuRetard, prochainePhrase, cote, loin;
    private Maniere manierePrevue;

    /// <summary>Pour les essais et les outils : fixe l'habitant d'un coup.</summary>
    public void Definir(string cle, string nom, string surnom, bool auPoste = true, Transform boutique = null, string vend = "", int prix = 1000)
    {
        (this.cle, this.nom, surnomDuJoueur, resteAuPoste, this.boutique, this.vend, this.prix) = (cle, nom, surnom, auPoste, boutique, vend, prix);
        (poste, faceAuPoste) = (transform.position, transform.forward);
    }

    private void Awake()
    {
        TryGetComponent(out ia);
        fiche = FichePNJ.De(gameObject);
        if (cle == "") cle = name;
        (poste, faceAuPoste) = (transform.position, Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized);
    }

    private void OnEnable() => tous.Add(this);
    private void OnDisable() { tous.Remove(this); Arreter(); }

    // Le corps est ajouté par PedestrianAI, parfois un instant plus tard
    private bool TrouverLeCorps()
    {
        if (corps != null) return corps.Valide;
        if (!TryGetComponent(out corps) || !corps.Valide) { corps = null; return false; }
        TryGetComponent(out blesse);
        gestes = GesteSocial.De(gameObject);
        return true;
    }

    /// <summary>Il a la tête à dire bonjour : debout, pas blessé, pas en fuite.</summary>
    public bool Disponible
    {
        get
        {
            if (corps == null || !corps.Debout || blesse != null && !blesse.PeutAgir) return false;
            if (ia != null && ia.enabled && ia.CurrentState is not (PedestrianAI.State.Walking or PedestrianAI.State.Idle)) return false;
            if (photo == null) TryGetComponent(out photo);
            return photo == null || !photo.EnCours;
        }
    }

    // ------------------------------------------------------------------
    // Le tableau : comment il accueille
    // ------------------------------------------------------------------

    public static Maniere Choisir(NiveauDeLien n, float respect, float peur)
    {
        if (n == NiveauDeLien.Inconnu) return Maniere.Regard;
        bool craint = peur >= R.peurHaute;
        if (respect <= R.respectBas) return craint ? Maniere.Rentre : Maniere.SeDetourne;
        if (craint) return respect >= R.respectHaut ? Maniere.Poli : Maniere.YeuxBaisses;
        if (n == NiveauDeLien.TeteConnue) return Maniere.SigneDeTete;
        return respect >= R.respectHaut ? Maniere.GrandSalut : Maniere.Signe;
    }

    /// <summary>Ces manières attendent une réponse. Celui qui a peur n'ose pas se vexer.</summary>
    public static bool AttendRetour(Maniere m) => m is Maniere.SigneDeTete or Maniere.Signe or Maniere.GrandSalut;

    private Vector2 Avis => LaRue.PremiereImpression(Quartier.De(transform.position));

    // ------------------------------------------------------------------
    // Le voir venir
    // ------------------------------------------------------------------

    private void Update()
    {
        if (!TrouverLeCorps()) return;
        var j = JoueurDansLaRue.Lire();
        if (!j.existe || !Disponible) { if (Actuelle != Phase.Tranquille) Arreter(); return; }
        if (Time.time >= prochainRegard) { prochainRegard = Time.time + 0.1f; Regarder(j); if (Actuelle == Phase.Tranquille) SaluerUnAutre(); }
        if (alaVitre != null && alaVitre.EnCours) return;
        switch (Actuelle)
        {
            case Phase.Hesite: Hesiter(j); break;
            case Phase.Attend: Attendre(j); break;
            case Phase.Rejoint: Rejoindre(j); break;
            case Phase.Discute: Discuter(j); break;
            case Phase.Rentre: Rentrer(j); break;
            default: if (resteAuPoste) TenirLePoste(); break;
        }
    }

    private void Regarder(in JoueurDansLaRue j)
    {
        loin = Vector3.Distance(j.tete, transform.position + Vector3.up * 1.6f);
        float portee = Portee(j);
        voit = loin < Mathf.Max(portee, R.voitPasser) + 6f && Voit(j);
        // Il est sorti de sa vue quelques secondes, ou le temps a sauté : c'est un nouveau passage
        if (Depuis(perduDepuis) > 3d) { passage = false; if (voitureVue != "") { Familiarite.VoirLaVoiture(Lien, voitureVue); voitureVue = ""; } }
        if (TryGetComponent<Ebloui>(out var yeux) && yeux.NeVoitRien) return; // ébloui, il ne reconnaît personne
        if (!voit || loin > Mathf.Max(portee, R.voitPasser) + 4f) return;
        perduDepuis = RepliquesDeRue.Horloge;
        if (ApparenceDuJoueur.VisageCache) return;
        if (loin < Mathf.Max(portee, R.voitPasser * Eclairement.Facteur)) { Familiarite.Voir(Lien); if (j.enVoiture) voitureVue = j.voiture; }
        if (passage || Actuelle != Phase.Tranquille || loin > portee) return;
        Reconnaitre(j);
    }

    private string voitureVue = ""; // retenue quand elle est passée : avant cela, elle est encore nouvelle

    private float Portee(in JoueurDansLaRue j) =>
        ApparenceDuJoueur.VisageCache || j.embuee && !Familiarite.ConnaitLaVoiture(Lien, j.voiture) ? 0f : Familiarite.Distance(Lien.valeur, j.enVoiture && Familiarite.ConnaitLaVoiture(Lien, j.voiture)) * Eclairement.Facteur * SensMeteo.Vue
        * (1f - Parapluie.GeneDe(j.enVoiture || j.racine == null ? null : j.racine.gameObject, corps.Squelette.Tete.position) / 100f); // la toile lui cache le visage

    private static readonly RaycastHit[] touches = new RaycastHit[12];
    private bool Voit(in JoueurDansLaRue j)
    {
        Vector3 oeil = transform.position + Vector3.up * 1.6f, d = j.tete - oeil;
        // Pas dans son dos, sauf tout près : il l'entend arriver
        if (loin > 4f && Vector3.Angle(transform.forward, Vector3.ProjectOnPlane(d, Vector3.up)) > 115f) return false;
        int n = Physics.RaycastNonAlloc(oeil, d / loin, touches, loin - 0.3f, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var c = touches[i].collider;
            if (c is CharacterController || c.transform.IsChildOf(transform) || c.transform.IsChildOf(j.racine) || j.vehicule != null && c.transform.IsChildOf(j.vehicule)) continue;
            if (c.GetComponentInParent<HumanoidRagdoll>() != null) continue;
            return false;
        }
        return true;
    }

    // ------------------------------------------------------------------
    // Saluer
    // ------------------------------------------------------------------

    private static double Depuis(double quand) { double t = RepliquesDeRue.Horloge - quand; return t < 0d ? double.PositiveInfinity : t; }

    // Un salut toutes les 8 s dans une même rue
    private bool RueLibre()
    {
        for (int i = salutsDeLaRue.Count - 1; i >= 0; i--)
        {
            if (Depuis(salutsDeLaRue[i].quand) >= R.memeRue) { salutsDeLaRue.RemoveAt(i); continue; }
            if ((salutsDeLaRue[i].ou - transform.position).sqrMagnitude < R.longueurDeRue * R.longueurDeRue) return false;
        }
        return true;
    }

    private void Reconnaitre(in JoueurDansLaRue j)
    {
        if (!j.Tranquille || Depuis(dernierSalut) < R.memePersonne || !gestesLibres) return;
        var l = Lien;
        var avis = Avis;
        manierePrevue = Choisir(Niveau, avis.x, avis.y);
        if (NuitDeNeige.Treve) { l.boude = false; l.ignores = 0; } // des gens fâchés depuis des mois se parlent
        if (AttendRetour(manierePrevue) && l.boude) return; // il attend que le joueur commence
        if (manierePrevue is not (Maniere.Regard or Maniere.SeDetourne or Maniere.Rentre) && !RueLibre()) return;
        passage = true;
        dernierSalut = RepliquesDeRue.Horloge;
        // Une tenue ou une voiture qu'il ne connaît pas : il regarde deux fois
        string tenue = ApparenceDuJoueur.Tenue;
        bool autreTenue = l.tenue != "" && l.tenue != tenue && manierePrevue != Maniere.Regard, autreVoiture = NouvelleVoiture(j, l) && manierePrevue != Maniere.Regard;
        l.tenue = tenue;
        if (autreTenue || autreVoiture) { (Actuelle, debut, finDuRetard) = (Phase.Hesite, Time.time, R.retardTenue); return; }
        Accueillir(j);
    }

    private bool gestesLibres => gestes != null && !gestes.EnCours;

    // Il regarde, détourne les yeux, puis regarde encore
    private void Hesiter(in JoueurDansLaRue j)
    {
        float t = Time.time - debut;
        TenirLePoste();
        Vector3 vers = j.tete;
        if (t is < 0.35f or > 0.7f) corps.Regard.Attirer(1, vers, 0.15f);
        if (t >= finDuRetard) Accueillir(j);
    }

    private void Accueillir(in JoueurDansLaRue j)
    {
        var m = DerniereManiere = manierePrevue;
        var l = Lien;
        debut = Time.time;
        Actuelle = AttendRetour(m) ? Phase.Attend : m == Maniere.Rentre ? Phase.Rentre : Phase.Tranquille;
        if (m is not (Maniere.Regard or Maniere.SeDetourne or Maniere.Rentre)) salutsDeLaRue.Add((RepliquesDeRue.Horloge, transform.position));
        bool deLoin = Niveau == NiveauDeLien.Proche && loin > 9f && m == Maniere.GrandSalut;
        switch (m)
        {
            case Maniere.Regard: corps.Regard.Attirer(2, j.tete, 1.2f); break;
            case Maniere.SigneDeTete: Geste(GesteDeRue.SigneDeTete); break;
            case Maniere.Signe: Geste(GesteDeRue.MainLevee); break;
            case Maniere.GrandSalut: Geste(deLoin ? GesteDeRue.Appeler : loin < 4f ? GesteDeRue.MainSurLeCoeur : GesteDeRue.MainLevee); break;
            case Maniere.Poli: Geste(GesteDeRue.SigneDeTete); break;
            case Maniere.YeuxBaisses: Geste(GesteDeRue.BaisserLesYeux); break;
            case Maniere.SeDetourne: Geste(GesteDeRue.DetournerLaTete); break;
        }
        if (m is Maniere.Signe or Maniere.GrandSalut) { if (!Remarquer(j, l)) Dire(deLoin ? "appel" : m == Maniere.GrandSalut ? "grand salut" : "politesse", j); }
        else if (m == Maniere.SigneDeTete && l.absence > 0) Remarquer(j, l);
        else if (m == Maniere.Poli) Dire("poli", j);
        else if (m == Maniere.YeuxBaisses && loin < 6f) Dire("yeux baisses", j);
        Accueille?.Invoke(this, m);
    }

    private void Geste(GesteDeRue g) => gestes.Jouer(g, OuEstLeJoueur);
    private static readonly Func<Vector3> OuEstLeJoueur = () => JoueurDansLaRue.Lire().tete;

    /// <summary>Dit quelque chose de ce sujet. Vitre fermée, le joueur n'entend rien : faux.</summary>
    private bool Dire(string sujet, in JoueurDansLaRue j)
    {
        if (!j.Entend) return false;
        string p = RepliquesDeRue.Choisir(sujet, NomDuJoueur);
        if (p == null) return false;
        SousTitres.Dire(nom, p, 0f, transform, Mathf.Max(12f, DistanceDeReconnaissance + 4f));
        DernierePhrase = p;
        return true;
    }
    /// <summary>La dernière chose qu'il a dite (essais).</summary>
    public string DernierePhrase { get; private set; } = "";

    // ------------------------------------------------------------------
    // La réponse du joueur
    // ------------------------------------------------------------------

    /// <summary>Le joueur le salue : il répond, et s'il attendait, il est content. Faux : il ne veut pas le voir.</summary>
    public bool RecevoirUnSalut()
    {
        if (corps == null || !Disponible || ApparenceDuJoueur.VisageCache || Actuelle == Phase.Rentre) return false;
        var j = JoueurDansLaRue.Lire();
        var avis = Avis;
        bool attendait = AttendUneReponse;
        if (Choisir(NiveauDeLien.DuQuartier, avis.x, avis.y) is Maniere.SeDetourne or Maniere.Rentre) return false;
        Familiarite.Repondre(Lien);
        passage = true;
        if (!attendait)
        {
            // Le joueur a commencé : il répond à sa manière
            dernierSalut = RepliquesDeRue.Horloge;
            Lien.tenue = ApparenceDuJoueur.Tenue;
            Geste(Niveau >= NiveauDeLien.DuQuartier ? GesteDeRue.MainLevee : GesteDeRue.SigneDeTete);
            Dire(Niveau >= NiveauDeLien.DuQuartier ? "politesse" : "premier", j);
        }
        Actuelle = Phase.Tranquille;
        // Un proche ne laisse pas passer comme ça : il vient parler, une fois par jour
        if (Niveau == NiveauDeLien.Proche && avis.x > R.respectBas && avis.y < R.peurHaute && Lien.retenu != HeureJeu.Jour && j.vitesse < 5f) { Lien.retenu = HeureJeu.Jour; (Actuelle, debut) = (Phase.Rejoint, Time.time); }
        return true;
    }

    private void Attendre(in JoueurDansLaRue j)
    {
        TenirLePoste(Vector3.ProjectOnPlane(j.tete - transform.position, Vector3.up));
        if (!gestes.EnCours && Time.time - debut < R.reponse) corps.Regard.Attirer(1, j.tete, 0.2f);
        // Une bagarre commence : personne n'est vexé
        if (!j.Tranquille) { Actuelle = Phase.Tranquille; return; }
        if (Time.time - debut < R.reponse) return;
        Actuelle = Phase.Tranquille;
        int fois = Familiarite.Ignorer(Lien);
        if (fois == R.ignoresAvantPerte) { Geste(GesteDeRue.HausserLesEpaules); Dire("ignore", j); }
        else if (!Lien.boude) Geste(GesteDeRue.HausserLesEpaules);
        else Geste(GesteDeRue.DetournerLaTete);
    }

    // ------------------------------------------------------------------
    // Se déplacer
    // ------------------------------------------------------------------

    /// <summary>Ses jambes sont à nous : le passant ne choisit plus où aller, mais il continue de surveiller les dangers.</summary>
    private void PrendreLesJambes() { if (ia != null && ia.enabled) ia.Prendre(); }

    private void TenirLePoste(Vector3 face = default)
    {
        if (!resteAuPoste) { if (face != default) { PrendreLesJambes(); corps.Avancer(Vector3.zero, 0f, face); } return; }
        if (PosteImpose is { } m) { Aller(m.ou, 0.35f, m.vitesse, m.face); return; }
        Aller(poste, 0.35f, 1.35f, face != default && face.sqrMagnitude > 0.01f && Vector3.Angle(face, faceAuPoste) < 100f ? face : faceAuPoste);
    }

    // Marche jusqu'à ce point. Vrai : il y est.
    private bool Aller(Vector3 but, float pres, float vitesse, Vector3 face)
    {
        PrendreLesJambes();
        Vector3 d = Vector3.ProjectOnPlane(but - transform.position, Vector3.up);
        bool arrive = d.magnitude < pres || deplace == false && d.magnitude < pres + 0.4f;
        deplace = !arrive;
        Vector3 pas = arrive ? Vector3.zero : Evitement.Chercher(transform, d, ref cote, Mathf.Min(1.6f, d.magnitude));
        corps.FaceVers = Vector3.zero;
        corps.Avancer(pas, arrive ? 0f : vitesse, arrive ? face : pas);
        return arrive;
    }
    private bool deplace;

    private void Rejoindre(in JoueurDansLaRue j)
    {
        Vector3 vers = Vector3.ProjectOnPlane(j.tete - transform.position, Vector3.up);
        corps.Regard.Attirer(1, j.tete, 0.2f);
        // Le joueur s'en va, monte en voiture ou se bat : tant pis
        if (j.enVoiture && j.Tranquille) { AllerALaVitre(j); return; }
        if (!j.Tranquille || Time.time - debut > 25f || vers.magnitude > 30f) { Actuelle = Phase.Tranquille; return; }
        // Il ne traverse pas devant une voiture qui arrive
        if (VoitureQuiArrive(vers.normalized)) { PrendreLesJambes(); corps.Avancer(Vector3.zero, 0f, vers); return; }
        if (!Aller(j.tete, 1.7f, vers.magnitude > 6f ? 2f : 1.5f, vers)) return;
        (Actuelle, debut, prochainePhrase) = (Phase.Discute, Time.time, Time.time + 0.4f);
        Familiarite.Parler(Lien);
    }

    private static readonly Collider[] autour = new Collider[24];
    private bool VoitureQuiArrive(Vector3 vers)
    {
        Vector3 devant = transform.position + vers * 2.5f;
        int n = Physics.OverlapSphereNonAlloc(devant, 16f, autour, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var b = autour[i].attachedRigidbody;
            if (b == null || b.mass < 300f || b.linearVelocity.sqrMagnitude < 4f) continue;
            Vector3 d = Vector3.ProjectOnPlane(devant - b.position, Vector3.up), v = b.linearVelocity;
            float dans = Vector3.Dot(d, v) / v.sqrMagnitude;
            if (dans is > 0f and < 3f && (d - v * dans).magnitude < 2.5f) return true;
        }
        return false;
    }

    private void Discuter(in JoueurDansLaRue j)
    {
        Vector3 vers = Vector3.ProjectOnPlane(j.tete - transform.position, Vector3.up);
        corps.Regard.Attirer(1, j.tete, 0.2f);
        PrendreLesJambes();
        corps.Avancer(Vector3.zero, 0f, vers);
        bool part = vers.magnitude > 5f || j.enVoiture || !j.Tranquille;
        if (part || Time.time - debut > R.retient)
        {
            if (j.Tranquille) { Dire("au revoir", j); if (!gestes.EnCours) Geste(vers.magnitude < 4f ? GesteDeRue.MainSurLeCoeur : GesteDeRue.MainLevee); }
            Actuelle = Phase.Tranquille;
            return;
        }
        if (Time.time < prochainePhrase) return;
        prochainePhrase = Time.time + 9f + 6f * UnityEngine.Random.value;
        if (!Prevenir(j) && !Garder(j) && !DuTemps(j)) Dire("discute", j);
        if (UnityEngine.Random.value < 0.4f) Geste(GesteDeRue.HausserLesEpaules);
    }

    private void Rentrer(in JoueurDansLaRue j)
    {
        // Il se tait et rentre. Sans boutique, il tourne le dos jusqu'à ce que le joueur soit passé
        bool dedans = boutique != null && Aller(boutique.position, 0.4f, 1.5f, boutique.forward);
        if (boutique == null) { PrendreLesJambes(); corps.Avancer(Vector3.zero, 0f, Vector3.ProjectOnPlane(transform.position - j.tete, Vector3.up)); }
        float t = Time.time - debut;
        if (t > 6f && (loin > 18f || !voit && dedans && t > 15f) || t > 60f) Actuelle = Phase.Tranquille;
    }

    /// <summary>Il arrête tout et retourne à sa vie.</summary>
    public void Arreter()
    {
        Actuelle = Phase.Tranquille;
        if (alaVitre != null) alaVitre.Arreter();
        if (gestes != null) gestes.Arreter();
    }
}
