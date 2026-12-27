using System;
using UnityEngine;

/// <summary>
/// En déséquilibre, sa main libre va chercher un appui : mur, table, voiture, poteau, rambarde, quelqu'un
/// (docs/REACTIONS_AUX_BALLES.md, partie 4). Un bon appui compte comme un pied de plus ; un objet léger cède et part avec lui.
/// Donne seulement une cible à MainsIK. Peut servir ailleurs : ivresse, fatigue, bousculade.
/// </summary>
[DefaultExecutionOrder(41)] // juste après MainPlaie, avant MainsIK
[RequireComponent(typeof(CorpsPNJ), typeof(Rattrapage))]
[DisallowMultipleComponent]
public class AppuiDecor : MonoBehaviour
{
    public enum Genre { Rien, Mur, Rebord, Poteau, Personne, Leger }

    [Tooltip("Il cherche un appui jusqu'à cette distance, en mètres.")] [SerializeField] private float portee = 0.9f;
    [Tooltip("Hauteur d'un appui au-dessus du sol (min, max), en mètres.")] [SerializeField] private Vector2 hauteur = new Vector2(0.6f, 1.4f);
    [Tooltip("La main y va en ce temps, en secondes.")] [SerializeField] private float duree = 0.2f;
    [Tooltip("Sous cette secousse, un bon appui empêche de tomber.")] [SerializeField] private float secousseMaximum = 35f;
    [Tooltip("Un objet plus léger que ça cède (kg).")] [SerializeField] private float masseLegere = 40f;
    [Tooltip("En tombant, la main glisse jusqu'à cette hauteur du sol, puis lâche.")] [SerializeField] private float lacheA = 0.6f;
    [Tooltip("Distance d'une personne qui peut servir d'appui, sans compter l'épaisseur des corps.")] [SerializeField] private float personneA = 0.7f;
    [Tooltip("Au-dessus de ce courage, l'autre le retient. En dessous, il s'écarte.")] [Range(0f, 1f)] [SerializeField] private float courageDeRetenir = 0.5f;

    public Genre Quoi { get; private set; }
    /// <summary>Main qui s'appuie : 0 gauche, 1 droite, -1 aucune.</summary>
    public int Main { get; private set; } = -1;
    public Vector3 Point { get; private set; }
    public Vector3 Normale { get; private set; } = Vector3.up;
    /// <summary>La paume est vraiment posée dessus.</summary>
    public bool Tient { get; private set; }
    /// <summary>Temps mis par la main pour arriver, en secondes (essais).</summary>
    public float TempsDePose { get; private set; }
    /// <summary>L'appui peut porter une partie de son poids.</summary>
    public bool Solide => Main >= 0 && Quoi is Genre.Mur or Genre.Rebord or Genre.Poteau or Genre.Personne;
    /// <summary>Il s'y accroche debout, sans avancer.</summary>
    public bool SeTient => etat != null && etat.EnCours;
    /// <summary>Celui qui le retient, ou null. Et celui qui vient de s'écarter.</summary>
    public CorpsPNJ Aide { get; private set; }
    public CorpsPNJ SEstEcarte { get; private set; }
    /// <summary>Plus basse hauteur de la main sur l'appui pendant la dernière chute, au-dessus du sol (essais).</summary>
    public float PlusBas { get; private set; } = 9f;
    /// <summary>Traces laissées pendant le dernier appui.</summary>
    public int Traces { get; private set; }
    /// <summary>La paume vient d'arriver.</summary>
    public event Action Touche;

    private CorpsPNJ corps;
    private Rattrapage rattrapage;
    private MainPlaie plaie;
    private Blessures blessures;
    private ArmePNJ arme;
    private Etat etat;
    private Transform suivi;
    private Rigidbody leger;
    private Vector3 pointLocal, normaleLocale, doigtsLocaux, elan;
    private float depuis, finDeLEtat, finDeLaMain, tireJusqua, epauleAvant, derniereTrace;
    private float[] pliure;
    private bool fin;
    private readonly float[] sangSurLaMain = { -99f, -99f };
    private static readonly Collider[] autour = new Collider[32];

    private void Awake()
    {
        corps = GetComponent<CorpsPNJ>();
        rattrapage = GetComponent<Rattrapage>();
        etat = new Etat("Se tient", Priorites.Choc) { PiloteLeCorps = true, PrendLeHaut = true, IK = new Poids(1f, 0.5f, 1f, 0f), VerrouillerLesPieds = true };
    }

    private void Start() { TryGetComponent(out plaie); TryGetComponent(out blessures); }
    private void OnDisable() => Lacher();

    /// <summary>Son appui le retient-il, avec cette secousse ?</summary>
    public bool Retient(float secousse) => Solide && secousse < secousseMaximum;

    // ------------------------------------------------------------------
    // Chercher
    // ------------------------------------------------------------------

    private struct Choix { public Genre quoi; public int main; public Vector3 point, normale, doigts; public Transform suivi; public Rigidbody leger; public CorpsPNJ aide; public float[] pliure; public float note; }
    private Choix mieux;

    /// <summary>Il se relève : une main au mur, s'il y en a un.</summary>
    public bool ChercherEnSeRelevant()
    {
        if (Time.time < prochaineRecherche) return false;
        prochaineRecherche = Time.time + 0.15f;
        return enSeRelevant = Chercher(transform.forward, true);
    }
    private bool enSeRelevant;
    private float prochaineRecherche;

    /// <summary>Cherche un appui autour de lui, plutôt dans cette direction, et y envoie sa main libre. Faux : rien à sa portée.</summary>
    public bool Chercher(Vector3 vers) => Chercher(vers, false);

    private bool Chercher(Vector3 vers, bool releve)
    {
        if (!corps.Debout && !releve || !corps.Proche || !corps.Squelette.Valide) return false;
        Lacher();
        if (arme == null) TryGetComponent(out arme);
        vers.y = 0f;
        vers = vers.sqrMagnitude > 0.0001f ? vers.normalized : transform.forward;
        mieux = new Choix { main = -1, note = 9f };
        SEstEcarte = null;
        Vector3 p = transform.position;
        // Ni droit derrière lui : la main n'y va pas
        for (int i = -4; i <= 4; i++) Essayer(p, Quaternion.Euler(0f, i * 30f, 0f) * transform.forward, 0f, vers);
        // Ce qui est fin passe entre ces directions : on vise aussi le point le plus proche de chaque objet
        int n = Physics.OverlapSphereNonAlloc(p + Vector3.up, portee + 0.15f, autour, ~0, QueryTriggerInteraction.Ignore);
        CorpsPNJ peureux = null;
        for (int i = 0; i < n; i++)
        {
            var c = autour[i];
            if (c.transform.IsChildOf(transform)) continue;
            var autre = c.GetComponentInParent<CorpsPNJ>();
            if (autre != null) { if (autre != mieux.aide && !Quelquun(autre, vers)) peureux = autre; continue; }
            if (c is not (BoxCollider or SphereCollider or CapsuleCollider) && !(c is MeshCollider m && m.convex)) continue;
            Vector3 la = c.ClosestPoint(p + Vector3.up * 1.1f), d = la - p;
            float h = d.y;
            d.y = 0f;
            if (d.sqrMagnitude > 0.0025f && Vector3.Angle(d, transform.forward) < 130f) Essayer(p, d.normalized, h, vers);
        }
        if (peureux != null && mieux.quoi != Genre.Personne) SEcarter(peureux);
        if (mieux.main < 0) return false;
        Prendre(mieux);
        return true;
    }

    private static readonly float[] hauteurs = { 1.3f, 1.1f, 0.9f, 0.7f };
    private void Essayer(Vector3 p, Vector3 d, float aussi, Vector3 vers)
    {
        for (int i = aussi > 0f ? -1 : 0; i < hauteurs.Length; i++)
        {
            float h = i < 0 ? aussi : hauteurs[i];
            if (h < hauteur.x || h > hauteur.y || !corps.Moteur.Rayon(p + Vector3.up * h, d, portee, out var t) || Mathf.Abs(t.normal.y) > 0.5f) continue;
            // Le dessus est à sa portée : la main s'y pose, plutôt que contre la tranche
            if (corps.Moteur.Rayon(new Vector3(t.point.x, p.y + hauteur.y + 0.1f, t.point.z) + d * 0.045f, Vector3.down, hauteur.y - hauteur.x + 0.1f, out var dessus) && dessus.normal.y > 0.75f && dessus.point.y - p.y < hauteur.y) Noter(dessus, d, vers, true);
            else Noter(t, d, vers, false);
        }
        // Un plateau fin passe entre les rayons : on le cherche par le dessus
        for (float k = 0.35f; k < portee; k += 0.17f)
            if (corps.Moteur.Rayon(p + d * k + Vector3.up * (hauteur.y + 0.1f), Vector3.down, hauteur.y - hauteur.x + 0.1f, out var t) && t.normal.y > 0.75f) { Noter(t, d, vers, true); break; }
    }

    private void Noter(in RaycastHit t, Vector3 d, Vector3 vers, bool dessus)
    {
        var c = t.collider;
        if (c is CharacterController || c.GetComponentInParent<HumanoidRagdoll>() != null) return; // les gens : à part
        var rb = c.attachedRigidbody;
        bool cede = rb != null && !rb.isKinematic && rb.mass < masseLegere;
        if (rb != null && !cede && rb.linearVelocity.sqrMagnitude > 0.5f) return; // une voiture qui roule
        Vector3 taille = c.bounds.size;
        bool fin = Mathf.Min(taille.x, taille.z) < 0.14f, poteau = !dessus && Mathf.Max(taille.x, taille.z) < 0.3f;
        for (int main = 0; main < 2; main++)
        {
            if (!Libre(main)) continue;
            Vector3 n = t.normal, doigts;
            float[] pose = Doigts.Plats;
            if (dessus) { doigts = d; if (fin) pose = Doigts.Volant; }
            else if (poteau) { doigts = Vector3.Cross(Vector3.up, n) * (main == 1 ? 1f : -1f); pose = Doigts.Volant; }
            else doigts = Vector3.up * 0.85f + Vector3.ProjectOnPlane(transform.forward, n) * 0.35f;
            Proposer(new Choix { quoi = cede ? Genre.Leger : dessus ? Genre.Rebord : poteau ? Genre.Poteau : Genre.Mur, main = main, point = t.point, normale = n, doigts = doigts, suivi = c.transform, leger = cede ? rb : null, pliure = pose }, vers, cede ? 0.7f : 0f);
        }
    }

    private void Proposer(Choix c, Vector3 vers, float malus)
    {
        var bras = corps.Squelette.Bras[c.main];
        Vector3 epaule = bras.haut.position, la = transform.InverseTransformPoint(c.point);
        float loin = Vector3.Distance(epaule, c.point), trop = loin - bras.longueur * 0.95f, cote = la.x * (c.main == 0 ? -1f : 1f);
        if (trop > 0.35f || cote < -0.22f || la.z < -0.45f) return;
        // Rien entre l'épaule et l'appui
        Vector3 d = c.point - epaule;
        if (corps.Moteur.Rayon(epaule, d.normalized, loin - 0.05f, out var t) && t.collider.transform != c.suivi && (c.aide == null || !t.collider.transform.IsChildOf(c.aide.transform))) return;
        d.y = 0f;
        c.note = malus + Mathf.Max(0f, trop) * 3f + d.magnitude * 0.8f + (1f - Vector3.Dot(d.normalized, vers)) * 0.35f + Mathf.Max(0f, -cote) * 2f + Mathf.Max(0f, -la.z) + Mathf.Abs(c.point.y - transform.position.y - 1.1f) * 0.4f
            + (plaie != null && plaie.Main == c.main ? 0.4f : 0f);
        if (c.note < mieux.note) mieux = c;
    }

    // Une main libre : pas celle qui tient une arme, pas un bras touché
    private bool Libre(int c)
    {
        if (arme != null && (arme.EnMain != null || arme.EnMouvement != null) && c == (arme.MainGauche ? 0 : 1)) return false;
        if (blessures != null) foreach (var p in blessures.Plaies) if (p.cote == c && CalculImpact.EstUnBras(p.zone) && !p.soignee) return false;
        return true;
    }

    // ------------------------------------------------------------------
    // Quelqu'un tout près
    // ------------------------------------------------------------------

    // Faux : il est là, mais il n'a pas le courage
    private bool Quelquun(CorpsPNJ autre, Vector3 vers)
    {
        Vector3 d = autre.transform.position - transform.position;
        if (Mathf.Abs(d.y) > 0.5f) return true;
        d.y = 0f;
        if (!autre.Debout || d.magnitude > personneA + 0.3f || Vector3.Angle(d, transform.forward) > 130f) return true;
        if (autre.TryGetComponent<EtatBlesse>(out var e) && (!e.Conscient || !e.PeutAgir)) return true;
        if (TryGetComponent<ReactionBalle>(out var r) && r.DernierImpact.tireur == autre.gameObject) return true; // celui qui lui a tiré dessus
        if (FichePNJ.De(autre.gameObject).Courage < courageDeRetenir) return false;
        int pres = Vector3.Distance(autre.Squelette.Bras[0].haut.position, transform.position) < Vector3.Distance(autre.Squelette.Bras[1].haut.position, transform.position) ? 0 : 1;
        Transform epaule = autre.Squelette.Bras[pres].haut;
        Vector3 vers1 = (transform.position - autre.transform.position).normalized;
        for (int main = 0; main < 2; main++)
            if (Libre(main)) Proposer(new Choix { quoi = Genre.Personne, main = main, point = epaule.position + Vector3.up * 0.06f + vers1 * 0.03f, normale = (Vector3.up + vers1 * 0.5f).normalized, doigts = d, suivi = epaule, aide = autre, pliure = Doigts.Detendus }, vers, -0.2f);
        return true;
    }

    private void SEcarter(CorpsPNJ autre)
    {
        SEstEcarte = autre;
        if (autre.TryGetComponent<Rattrapage>(out var pas)) pas.Commencer(autre.transform.position - transform.position, 15f, -1, false);
        autre.Regard.Attirer(1, transform.position + Vector3.up * 1.2f, 1.5f);
    }

    // ------------------------------------------------------------------
    // Tenir
    // ------------------------------------------------------------------

    private void Prendre(in Choix c)
    {
        (Quoi, Main, Point, Normale, suivi, leger, Aide, pliure) = (c.quoi, c.main, c.point, c.normale, c.suivi, c.leger, c.aide, c.pliure);
        (pointLocal, normaleLocale, doigtsLocaux) = (suivi.InverseTransformPoint(c.point), suivi.InverseTransformDirection(c.normale), suivi.InverseTransformDirection(c.doigts));
        (Tient, fin, TempsDePose, PlusBas, Traces) = (false, false, 0f, 9f, 0);
        (busteAvant, vitesseDuBuste) = (corps.Squelette.Colonne[^1].position, Vector3.zero);
        (depuis, finDeLaMain, tireJusqua, derniereTrace) = (Time.time, Time.time + 4f, -1f, 99f);
        epauleAvant = corps.Squelette.Bras[Main].haut.position.y;
        if (Aide != null) Aide.Regard.Attirer(1, transform.position + Vector3.up * 1.3f, 2f);
    }

    /// <summary>Accroché à son appui, il reste debout et reprend son équilibre pendant ce temps.</summary>
    public void SeTenir(float combien, Vector3 vitesse)
    {
        if (Main < 0 || !corps.Debout) return;
        elan = Vector3.ClampMagnitude(new Vector3(vitesse.x, 0f, vitesse.z), 1.2f) * 0.6f;
        finDeLEtat = Time.time + combien;
        finDeLaMain = finDeLEtat + (arme != null && arme.EnMain != null ? 0f : 2.5f);
        if (!etat.EnCours) corps.Etats.Demander(etat);
    }

    public void Lacher()
    {
        if (etat != null && etat.EnCours) corps.Etats.Terminer(etat);
        if (Main >= 0 && corps.Mains != null) corps.Mains.Relacher(Main);
        if (rattrapage != null) (rattrapage.Freinage, rattrapage.Attirance) = (1f, Vector3.zero);
        (Main, Quoi, Tient, suivi, leger, Aide, enSeRelevant) = (-1, Genre.Rien, false, null, null, null, false);
    }

    private void Update()
    {
        if (!SeTient) return;
        float dt = Time.deltaTime;
        elan *= Mathf.Exp(-5f * dt);
        corps.Moteur.AvancerAuSol((elan + Rapprocher()) * dt);
        if (Time.time >= finDeLEtat) corps.Etats.Terminer(etat);
    }

    // Où va le poignet quand la paume est sur l'appui
    private Vector3 Poignet => suivi == null ? Point : Point - Vector3.ProjectOnPlane(suivi.TransformDirection(doigtsLocaux), Normale).normalized * 0.08f + Normale * 0.035f;

    /// <summary>Ce qui manque pour garder le coude plié, en mètres, vers l'appui.</summary>
    public Vector3 Manque
    {
        get
        {
            if (Main < 0) return Vector3.zero;
            var bras = corps.Squelette.Bras[Main];
            Vector3 d = Poignet - bras.haut.position;
            float trop = d.magnitude - bras.longueur * 0.9f;
            d.y = 0f;
            return trop > 0f ? d.normalized * trop : Vector3.zero;
        }
    }

    // Trop loin : tout le corps va vers l'appui
    private Vector3 Rapprocher() => Vector3.ClampMagnitude(Manque * 7f, 0.9f);

    private void LateUpdate()
    {
        for (int c = 0; plaie != null && c < 2; c++) if (plaie.Presse && (plaie.Main == c || plaie.DeuxMains)) sangSurLaMain[c] = Time.time;
        if (Main < 0) return;
        var s = corps.Squelette;
        Vector3 buste = s.Colonne[^1].position;
        if (Time.deltaTime > 0f) vitesseDuBuste = Vector3.Lerp(vitesseDuBuste, Vector3.ClampMagnitude((buste - busteAvant) / Time.deltaTime, 6f), 0.5f);
        busteAvant = buste;
        bool chute = corps.EnChute;
        if (corps.Debout) enSeRelevant = false;
        if (suivi == null || !s.Animator.enabled || !corps.Debout && !(chute && corps.ChuteConsciente) && !(enSeRelevant && corps.Actuelle == CorpsPNJ.Phase.SeReleve) || Aide != null && !Aide.Debout) { Lacher(); return; }
        Point = suivi.TransformPoint(pointLocal);
        Normale = suivi.TransformDirection(normaleLocale);
        var bras = s.Bras[Main];
        Vector3 epaule = bras.haut.position;
        float loin = Vector3.Distance(epaule, Poignet) - bras.longueur;
        if (chute && Tient && !Glisser(epaule, ref loin)) { Lacher(); return; }
        if (!chute && (Time.time > finDeLaMain || loin > (Tient ? 0.1f : 0.5f) || !SeTient && !rattrapage.EnCours && Time.time - depuis > 0.4f && corps.Moteur.VitesseSol > 0.5f)) { Lacher(); return; }
        if (chute && !Tient && Time.time - depuis > 0.6f) { Lacher(); return; } // il n'a pas eu le temps
        corps.Mains.Poser(Main, Point, Normale, suivi.TransformDirection(doigtsLocaux), 1f, duree, pliure, Quoi == Genre.Personne ? default : new Vector3(Main == 0 ? -0.35f : 0.35f, -0.85f, -0.3f)); // le coude pend ; il passe seulement au-dessus de l'épaule de quelqu'un
        corps.Mains.Reserver(Main);
        var m = corps.Mains.Mains[Main];
        if (!Tient && m.Poids > 0.97f && loin < 0.03f)
        {
            Tient = true;
            TempsDePose = Time.time - depuis;
            Tacher();
            if (leger != null)
            {
                // Il pèse dessus de tout son poids : l'objet part du côté où il tombe
                tireJusqua = Time.time + 0.7f;
                leger.AddForceAtPosition((OuIlTombe * 1.3f + Vector3.up * 0.4f) * leger.mass, Point, ForceMode.Impulse);
            }
            Touche?.Invoke();
        }
        if (Quoi == Genre.Leger && Tient)
        {
            if (Time.time > tireJusqua) { Lacher(); return; }
            // Tant qu'il la tient, son poids l'entraîne (environ 60 N pour une chaise)
            leger.AddForceAtPosition(OuIlTombe * (8f * leger.mass * Time.deltaTime), Point, ForceMode.Impulse);
        }
        rattrapage.Freinage = Tient && Solide ? 0.6f : 1f;
        rattrapage.Attirance = Solide ? Rapprocher() : Vector3.zero;
        if (Aide != null) Aider();
    }

    // Le côté où part son buste ; sans élan, il tire l'objet vers lui
    private Vector3 OuIlTombe
    {
        get
        {
            Vector3 v = new Vector3(vitesseDuBuste.x, 0f, vitesseDuBuste.z), d = transform.position - Point;
            d.y = 0f;
            return (v.magnitude > 0.4f ? v : d).normalized;
        }
    }
    private Vector3 busteAvant, vitesseDuBuste;

    // Il tombe : la main descend avec lui le long de l'appui, puis lâche
    private bool Glisser(Vector3 epaule, ref float loin)
    {
        float descente = epauleAvant - epaule.y;
        epauleAvant = epaule.y;
        corps.Sol(epaule, out float sol, out _);
        PlusBas = Mathf.Min(PlusBas, Point.y - sol);
        if (Quoi is Genre.Mur or Genre.Poteau)
        {
            Vector3 p = Point + Vector3.down * Mathf.Max(0f, descente);
            // Le bras tire : la main glisse aussi de côté
            Vector3 cote = Vector3.ProjectOnPlane(epaule - p, Normale);
            cote.y = 0f;
            if (loin > -0.03f && Quoi == Genre.Mur) p += Vector3.ClampMagnitude(cote, 1.5f * Time.deltaTime);
            if (p.y - sol < lacheA) return false;
            Point = p;
            pointLocal = suivi.InverseTransformPoint(p);
            loin = Vector3.Distance(epaule, Poignet) - corps.Squelette.Bras[Main].longueur;
            if (Tient && derniereTrace - p.y > 0.13f) Tacher();
        }
        return loin < (Quoi == Genre.Leger ? 0.35f : 0.04f); // un objet léger suit la main
    }

    // La paume a touché la plaie, ou le bras saigne : elle laisse une trace
    private void Tacher()
    {
        if (Quoi is not (Genre.Mur or Genre.Poteau) || Traces >= 5) return;
        bool sang = Time.time - sangSurLaMain[Main] < 20f;
        if (!sang) return;
        derniereTrace = Point.y;
        Traces++;
        Sang.TraceDeMain(Point + Normale * 0.01f, Normale, 0.15f);
    }

    // L'autre le tient par le bras
    private void Aider()
    {
        int c = Vector3.Distance(Aide.Squelette.Bras[0].haut.position, transform.position) < Vector3.Distance(Aide.Squelette.Bras[1].haut.position, transform.position) ? 0 : 1;
        var mien = corps.Squelette.Bras[Vector3.Distance(corps.Squelette.Bras[0].haut.position, Aide.transform.position) < Vector3.Distance(corps.Squelette.Bras[1].haut.position, Aide.transform.position) ? 0 : 1];
        Vector3 p = Vector3.Lerp(mien.haut.position, mien.milieu.position, 0.55f), n = Vector3.ProjectOnPlane(Aide.Squelette.Bras[c].haut.position - p, mien.milieu.position - mien.haut.position).normalized;
        Aide.Mains.Poser(c, p + n * 0.045f, n, Vector3.Cross(n, Vector3.up) * (c == 0 ? 1f : -1f) + Vector3.up * 0.3f, 1f, 0.3f, Doigts.Detendus);
        Aide.Mains.Reserver(c);
    }

    private void FixedUpdate()
    {
        if (leger == null || !Tient || Time.time > tireJusqua) return;
        // Il l'entraîne : l'objet suit la main qui part
        Vector3 epaule = corps.Squelette.Bras[Main].haut.position, veut = epaule + (Point - epaule).normalized * (corps.Squelette.Bras[Main].longueur * 0.85f) + Vector3.down * 0.1f;
        leger.AddForceAtPosition(Vector3.ClampMagnitude((veut - Point) * 90f - leger.GetPointVelocity(Point) * 6f, 30f) * leger.mass, Point);
    }
}
