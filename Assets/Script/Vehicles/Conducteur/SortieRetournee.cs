using UnityEngine;

/// <summary>
/// La voiture est sur le toit (docs/VOITURE.md, partie 4) : une main au plafond, il défait sa ceinture, tombe sur les épaules,
/// se retourne, casse la vitre du coude si elle a tenu, puis rampe dehors. En 3 s. Ensuite il se relève comme après une chute.
/// Ajouté tout seul par PlayerVehicleInteraction.
/// </summary>
[DefaultExecutionOrder(-4)]
[RequireComponent(typeof(EntreeSortie), typeof(CorpsConducteur))]
[DisallowMultipleComponent]
public class SortieRetournee : MonoBehaviour
{
    [Tooltip("Durée totale, en secondes.")] [SerializeField] private float duree = 3f;
    [Tooltip("Épaisseur du corps couché : hauteur du bassin au-dessus du sol, en mètres.")] [SerializeField] private float hauteurCouche = 0.15f;
    [Tooltip("Distance entre le bassin et le milieu de la voiture à la fin, en mètres.")] [SerializeField] private float distance = 1.95f;

    public bool EnCours { get; private set; }
    public float Temps => t;
    public string Etape { get; private set; } = "";

    /// <summary>La voiture est sur le toit.</summary>
    public static bool SurLeToit(Component voiture) => voiture.transform.up.y < -0.5f;
    /// <summary>Elle est sur le toit ou couchée sur le flanc : aucune portière ne s'ouvre normalement.</summary>
    public static bool Renversee(Component voiture) => voiture.transform.up.y < 0.5f;

    private EntreeSortie geste;
    private CorpsConducteur corps;
    private MainsVolant mains;
    private GestesHabitacle gestes;
    private PlayerVehicleInteraction lien;
    private ThirdPersonController personnage;
    private PoidsConducteur poids;
    private Etat etat;
    private System.Action suite;

    private Habitacle h;
    private float t, attendu, plafond, solDehors;
    private int cote;
    private Vector3 assise, dehors;
    private bool lachee, cassee;
    private readonly Vector3[] appui = new Vector3[2];
    private readonly int[] numero = { -1, -1 };

    private void Awake()
    {
        geste = GetComponent<EntreeSortie>();
        corps = GetComponent<CorpsConducteur>();
        mains = GetComponent<MainsVolant>();
        gestes = GetComponent<GestesHabitacle>();
        lien = GetComponent<PlayerVehicleInteraction>();
        personnage = GetComponent<ThirdPersonController>();
        poids = GetComponent<PoidsConducteur>();
        etat = new Etat("Sortir d'une voiture retournée", Priorites.Geste) { PiloteLeCorps = true, PrendLeHaut = true, Duree = 6f, PartEngagee = 2f, IK = new Poids() };
    }

    /// <summary>Commence à sortir. Faux s'il n'y a la place d'aucun côté, ou si la voiture n'est pas sur le toit.</summary>
    public bool Ramper()
    {
        if (EnCours || geste.Occupe || !corps.Assis || corps.Libre.HasValue || !SurLeToit(corps.Voiture)) return false;
        h = corps.Voiture;
        if (!TrouverLeCote(corps.Conduit ? -1 : 1) && !TrouverLeCote(corps.Conduit ? 1 : -1)) return false;
        if (!geste.Confier(this)) return false;
        EnCours = true;
        t = attendu = 0f;
        lachee = cassee = false;
        numero[0] = numero[1] = -1;
        suite = null;
        assise = corps.PostureAssise().bassin;
        lien.LacherLeVolant();
        h.Conduite.PrendreLeContact(null);
        personnage.Etats.Demander(etat);
        // Le plafond, sous lui maintenant : le plus haut de l'habitacle, dans le repère de la voiture
        plafond = h.PointAuRepos(ContactVehicule.AssiseConducteur).y + h.Fiche.hauteurSousPlafond;
        if (gestes != null) gestes.Partir(true);
        return true;
    }

    private bool TrouverLeCote(int c)
    {
        dehors = Vector3.ProjectOnPlane(h.transform.right * c, Vector3.up).normalized;
        Vector3 loin = h.transform.TransformPoint(new Vector3(0f, 0.9f, 0f)) + dehors * (distance + 0.7f);
        var voiture = lien.CurrentVehicle;
        if (!Physics.Raycast(new Vector3(loin.x, h.transform.TransformPoint(new Vector3(0f, 1.0f, 0f)).y + 1f, loin.z), Vector3.down, out var sol, 3f, ~0, QueryTriggerInteraction.Ignore) || sol.collider.transform.IsChildOf(h.transform)) return false;
        // Assez de place pour un corps couché, de la vitre jusqu'au bout
        Vector3 debut = sol.point - dehors * 1.6f + Vector3.up * 0.35f;
        foreach (var x in Physics.OverlapCapsule(debut + dehors * 0.4f, sol.point + Vector3.up * 0.35f, 0.24f, ~0, QueryTriggerInteraction.Ignore))
            if (!x.transform.IsChildOf(h.transform) && !x.transform.IsChildOf(transform) && x.GetComponentInParent<DetachedPart>() == null) return false;
        (cote, solDehors) = (c, sol.point.y);
        return true;
    }

    private void Update()
    {
        if (suite == null) return;
        var s = suite; suite = null; s();
    }

    private static float Doux(float a, float b, float x) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, x));

    private void LateUpdate()
    {
        if (!EnCours || suite != null) return;
        if (!corps.Assis || h == null || !geste.EstConfieA(this)) { Arreter(); return; }
        t += Time.deltaTime * (3f / duree);
        // Suspendu à sa ceinture : il s'appuie d'une main au plafond, l'autre défait la boucle
        if (!lachee)
        {
            Etape = "se détache";
            if (mains.Preter(0, this)) AuPlafond(0, assise + new Vector3(-0.12f, 0f, 0.22f), 0.22f);
            if (t < 0.45f) return;
            if (gestes != null && !gestes.PretASortir && attendu < 1f) { attendu += Time.deltaTime; t = 0.45f; return; }
            lachee = true;
            if (gestes != null) gestes.Quitter();
            mains.Rendre(0, this);
            corps.Libre = corps.PostureAssise();
            corps.Raccorder(0.12f);
        }

        Transform v = h.transform;
        Vector3 hautLocal = v.InverseTransformDirection(Vector3.up), avantLocal = Vector3.ProjectOnPlane(Vector3.forward, hautLocal).normalized;
        // Le corps remis à l'endroit : le haut du monde, l'avant de la voiture
        Quaternion endroit = Quaternion.LookRotation(avantLocal, hautLocal);
        // Il roule sur l'épaule, du côté où il va sortir
        float roule = Doux(0.45f, 1.15f, t);
        Quaternion repere = Quaternion.Slerp(Quaternion.identity, Quaternion.AngleAxis(-cote * 90f, Vector3.forward), Mathf.Min(1f, roule * 2f));
        if (roule > 0.5f) repere = Quaternion.Slerp(Quaternion.AngleAxis(-cote * 90f, Vector3.forward), endroit, roule * 2f - 1f);
        float lacetDehors = Vector3.SignedAngle(avantLocal, Vector3.ProjectOnPlane(v.InverseTransformDirection(dehors), hautLocal), hautLocal);

        // Bassin : tombe au plafond, puis avance par la vitre
        float chute = Mathf.Pow(Mathf.InverseLerp(0.45f, 0.80f, t), 2f), rampe = Mathf.InverseLerp(1.35f, 3f, t);
        float pousse = rampe + 0.022f * Mathf.Sin(rampe * Mathf.PI * 8f - Mathf.PI * 0.5f) * Mathf.Sin(rampe * Mathf.PI); // par à-coups, à chaque appui
        Vector3 dedans = v.TransformPoint(new Vector3(assise.x * 0.75f - cote * 0.12f, plafond, assise.z - 0.02f));
        float parcours = Vector3.Dot(v.TransformPoint(new Vector3(0f, plafond, assise.z)) + dehors * distance - dedans, dehors);
        Vector3 surLeSol = dedans + dehors * (parcours * pousse);
        // Le plafond, le rebord du toit à passer, puis la route
        float franchi = Vector3.Dot(surLeSol - v.TransformPoint(new Vector3(0f, plafond, assise.z)), dehors);
        surLeSol.y = Mathf.Lerp(dedans.y, solDehors, Doux(0.55f, 1.0f, franchi)) + 0.05f * Mathf.Exp(-Mathf.Pow((franchi - 0.72f) / 0.25f, 2f));
        Vector3 bassin = Vector3.Lerp(v.TransformPoint(assise), surLeSol + Vector3.up * hauteurCouche, chute);

        float couche = Doux(0.80f, 1.35f, t), tourne = Doux(0.70f, 1.35f, t);
        corps.Libre = new CorpsConducteur.Posture
        {
            bassin = corps.Local(bassin), repere = repere, rampe = couche,
            lacet = lacetDehors * tourne, dos = Mathf.Lerp(corps.Dossier, -84f, couche),
            // En tombant, il rentre la tête et arrondit le dos : les épaules touchent d'abord
            courbe = 34f * Mathf.Sin(Mathf.InverseLerp(0.45f, 1.2f, t) * Mathf.PI), cote = 7f * Mathf.Sin(rampe * Mathf.PI * 4f) * couche, assise = 1f - couche,
        };
        corps.Regard = Vector2.Lerp(corps.Regard, new Vector2(lacetDehors * tourne, Mathf.Lerp(-20f, 8f, couche)), 1f - Mathf.Exp(-9f * Time.deltaTime));

        // La vitre a tenu : un coup de coude
        if (!cassee && t > 1.28f)
        {
            cassee = true;
            string vitre = cote < 0 ? "Glass_Door_L" : "Glass_Door_R";
            if (h.TryGetComponent(out VehicleGlassDamage vitres)) vitres.BriserLaVitre(vitre, bassin + dehors * 0.5f, dehors * 2f);
        }
        Etape = t < 0.85f ? "tombe sur les épaules" : t < 1.35f ? "se retourne" : "rampe";

        // Bras : ils amortissent, puis tirent l'un après l'autre, coudes au sol
        for (int c = 0; c < 2; c++)
        {
            if (t < 1.2f) { AuPlafond(c, corps.Local(bassin) + repere * new Vector3((c == 0 ? -1f : 1f) * 0.22f, 0f, 0.34f), 0.16f); continue; }
            Tirer(c, bassin, rampe);
        }
        // Jambes : elles suivent, un genou pousse après l'autre
        for (int c = 0; c < 2; c++) Pousser(c, bassin, couche, rampe, endroit, lacetDehors);

        transform.SetPositionAndRotation(new Vector3(bassin.x, bassin.y - hauteurCouche, bassin.z), Quaternion.LookRotation(dehors));
        if (t >= 3f) suite = SeRelever;
    }

    // Une paume contre le plafond, sous lui
    private void AuPlafond(int c, Vector3 pres, float temps)
    {
        Vector3 vers = h.transform.InverseTransformDirection(Vector3.down);
        Vector3 point = new Vector3(pres.x, plafond, pres.z);
        corps.Mains[c].Viser("plafond", Prise.Sur(c, point, vers, new Vector3(c == 0 ? -0.2f : 0.2f, 0f, 1f), 0.03f, 0.07f, Doigts.Plats), temps);
    }

    // Quatre appuis, un bras puis l'autre : la main se pose loin devant, reste sur place pendant que le corps avance, puis repart
    private void Tirer(int c, Vector3 bassin, float rampe)
    {
        float cycle = rampe * 2f + (c == 0 ? 0f : 0.5f);
        int n = Mathf.FloorToInt(cycle);
        Vector3 droite = Vector3.Cross(Vector3.up, dehors);
        if (n != numero[c])
        {
            numero[c] = n;
            Vector3 p = bassin + dehors * 0.97f + droite * ((c == 0 ? -1f : 1f) * 0.24f);
            appui[c] = new Vector3(p.x, Sol(p, bassin.y), p.z);
        }
        Vector3 paume = Vector3.down, doigts = dehors + droite * (c == 0 ? 0.35f : -0.35f);
        corps.Mains[c].Viser(n, Prise.Sur(c, corps.Local(appui[c]), h.transform.InverseTransformDirection(paume), h.transform.InverseTransformDirection(doigts), 0.03f, 0.06f, Doigts.Plats), 0.26f, h.transform.InverseTransformDirection(Vector3.up), 0.07f);
    }

    // Le sol ou le toit renversé sous ce point
    private float Sol(Vector3 p, float reference)
    {
        if (Physics.Raycast(new Vector3(p.x, reference + 0.12f, p.z), Vector3.down, out var s, 0.7f, ~0, QueryTriggerInteraction.Ignore) && !s.collider.transform.IsChildOf(transform)) return s.point.y;
        return reference - hauteurCouche;
    }

    private void Pousser(int c, Vector3 bassin, float couche, float rampe, Quaternion endroit, float lacet)
    {
        Vector3 droite = Vector3.Cross(Vector3.up, dehors);
        float cote = c == 0 ? -1f : 1f, phase = Mathf.Max(0f, Mathf.Sin((rampe * 2f + (c == 0 ? 0.5f : 0f)) * Mathf.PI * 2f)) * Mathf.Sin(Mathf.Clamp01(rampe * 1.15f) * Mathf.PI);
        float longueur = corps.Corps.Jambes[c].longueur;
        Vector3 p = bassin - dehors * (longueur * Mathf.Lerp(0.93f, 0.62f, phase)) + droite * (cote * Mathf.Lerp(0.12f, 0.27f, phase));
        p.y = bassin.y - hauteurCouche + 0.09f;
        Vector3 pointe = (-dehors + Vector3.down * 0.35f + droite * (cote * 0.25f)).normalized;
        // Repliées contre lui pendant la chute, elles se tendent quand il se couche
        Vector3 pres = bassin + dehors * 0.05f + droite * (cote * 0.12f) - dehors * (0.55f * couche) + Vector3.up * (0.28f * (1f - couche));
        corps.Pieds[c].Viser("rampe", corps.Local(Vector3.Lerp(pres, p, couche)), h.transform.InverseTransformDirection(Vector3.Slerp(dehors, pointe, couche)), 0.3f);
    }

    // Sur le ventre, dehors : il se relève
    private void SeRelever()
    {
        var voiture = h;
        Vector3 bassin = corps.Monde(corps.Libre.Value.bassin);
        Finir();
        lien.Debarquer(new Vector3(bassin.x, solDehors, bassin.z), Quaternion.LookRotation(dehors));
        var mou = GetComponent<PlayerRagdoll>();
        if (!mou.KnockDown(Vector3.zero, 1f, 1f)) return;
        mou.SortirDe(voiture.gameObject);
        mou.IgnorerLesChocs(1f);
        mou.SeReleverVite();
    }

    private void Finir()
    {
        EnCours = false;
        Etape = "";
        geste.Reprendre(this);
        personnage.Etats.Terminer(etat);
    }

    public void Arreter() { if (!EnCours) return; suite = null; mains.Rendre(0, this); Finir(); }
}
