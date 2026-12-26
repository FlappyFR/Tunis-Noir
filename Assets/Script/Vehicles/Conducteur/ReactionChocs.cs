using UnityEngine;

/// <summary>
/// Ce que le corps assis fait d'un choc (docs/VOITURE.md, partie 6) : il se crispe avant, part à l'opposé, se cogne, reste sonné, puis secoue la tête,
/// touche son front, regarde les dégâts et s'énerve ou souffle. Les blessures vont à Sante. Très fort de face et sans ceinture : il passe par le pare-brise.
/// La force vient de ChocsVehicule. Ajouté tout seul par PlayerVehicleInteraction.
/// </summary>
[DefaultExecutionOrder(69)] // après tous ceux qui placent le corps, juste avant CorpsConducteur
[RequireComponent(typeof(CorpsConducteur), typeof(PoidsConducteur))]
[DisallowMultipleComponent]
public class ReactionChocs : MonoBehaviour
{
    [Header("Force du choc, en m/s")]
    [SerializeField] private float seRattrape = 1.5f;
    [SerializeField] private float sonne = 4f;
    [Tooltip("Au-dessus, les mains lâchent le volant.")] [SerializeField] private float lache = 8f;
    [Tooltip("Au-dessus, il perd connaissance, ou il est éjecté.")] [SerializeField] private float assomme = 12f;

    [Header("Durées, en secondes")]
    [SerializeField] private float sonneCourt = 0.5f;
    [SerializeField] private float sonneLong = 1.5f;
    [SerializeField] private float inconscience = 3.5f;

    [Header("Blessures : degats = x × (force - y)²")]
    [SerializeField] private Vector2 blessure = new Vector2(1.2f, 5f);
    [Tooltip("Part des dégâts avec la ceinture.")] [Range(0f, 1f)] [SerializeField] private float avecCeinture = 0.4f;

    [Header("Il a vu venir l'obstacle")]
    [Tooltip("Il se crispe tant de secondes avant.")] [SerializeField] private float avance = 0.2f;
    [Tooltip("Vitesse d'approche minimale, en m/s.")] [SerializeField] private float approche = 2.5f;

    private struct MainLibre { public bool vole; public Vector3 place, vitesse; }

    private CorpsConducteur corps;
    private PoidsConducteur poids;
    private MainsVolant volant;
    private PiedsPedales pieds;
    private GestesHabitacle gestes;
    private RegardConducteur regard;
    private ChangementVitesse boite;
    private EntreeSortie entree;
    private PlayerVehicleInteraction lien;
    private PlayerRagdoll mou;
    private Sante sante;
    private VisionTrouble vision;
    private CamerasVehicule cameras;
    private Habitacle h;
    private ChocsVehicule chocs;
    private VehicleGlassDamage vitres;
    private EquipementVoiture equipement;

    private readonly MainLibre[] mains = new MainLibre[2];
    private float debut = -100f, finSonne = -1f, finBras, dejaInflige, crispe, tombe, finSursaut = -1f, regardeDerriere = -1f, prochainRayon, coteDuChoc, elanTombe;
    private ChocsVehicule.Choc choc;
    private int suite;
    private bool mort;

    /// <summary>Force du dernier choc ressenti, en m/s.</summary>
    public float DerniereForce => choc.force;
    public Vector3 DernierElan => choc.elan;
    public bool Sonne => Time.time < finSonne;
    public bool Inconscient { get; private set; }
    /// <summary>De 0 à 1 : crispé avant un choc.</summary>
    public float Crispe => crispe;
    /// <summary>Ses mains ont lâché le volant.</summary>
    public bool MainsLachees => mains[0].vole || mains[1].vole;
    /// <summary>Dégâts du dernier choc (essais).</summary>
    public float DerniersDegats => dejaInflige;
    public bool Ejecte { get; private set; }
    /// <summary>Ce qu'il fait après le choc.</summary>
    public string Suite { get; private set; } = "";
    /// <summary>Le dernier choc l'a fait se cogner au volant.</summary>
    public bool SEstCogne { get; private set; }

    private void Awake()
    {
        corps = GetComponent<CorpsConducteur>();
        poids = GetComponent<PoidsConducteur>();
        TryGetComponent(out volant); TryGetComponent(out pieds); TryGetComponent(out regard);
        poids.Cogne += SurCogne;
    }

    private void OnEnable() => PedestrianAI.Percute += SurPieton;
    private void OnDisable() { PedestrianAI.Percute -= SurPieton; Quitter(); }
    private void OnDestroy() { if (poids != null) poids.Cogne -= SurCogne; }

    /// <summary>Points de vie perdus pour un choc de cette force.</summary>
    public float Blessure(float force, bool ceinture) => force <= blessure.y ? 0f : blessure.x * (force - blessure.y) * (force - blessure.y) * (ceinture ? avecCeinture : 1f);

    // ------------------------------------------------------------------
    // Voiture
    // ------------------------------------------------------------------

    private void Connaitre()
    {
        if (corps.Voiture == h && h != null) return;
        Quitter();
        h = corps.Voiture;
        if (h == null) return;
        // Ajoutés après nous par PlayerVehicleInteraction
        TryGetComponent(out gestes); TryGetComponent(out boite); TryGetComponent(out entree); TryGetComponent(out lien); TryGetComponent(out mou); TryGetComponent(out sante);
        if (h.TryGetComponent(out chocs)) chocs.Touchee += SurChoc;
        h.TryGetComponent(out equipement);
        if (h.TryGetComponent(out VehicleDamageManager d)) vitres = d.Glass;
        if (vitres != null) vitres.GlassChanged += SurVitre;

    }

    private void Quitter()
    {
        if (h is null) return;
        if (chocs != null) chocs.Touchee -= SurChoc;
        if (vitres != null) vitres.GlassChanged -= SurVitre;
        if (Inconscient) Reprendre();
        LacherLesMains();
        (h, chocs, vitres, equipement) = (null, null, null, null);
        (finSonne, debut, crispe, tombe, suite, Suite) = (-1f, -100f, 0f, 0f, 0, "");
        finSursaut = regardeDerriere = -1f;
        if (gestes != null) gestes.Bloque = false;
        if (pieds != null) pieds.Freiner = false;
        if (corps != null) corps.BusteChoc = Vector3.zero;
    }

    private void LacherLesMains()
    {
        for (int c = 0; c < 2; c++) mains[c].vole = false;
        if (volant != null) { volant.Rendre(0, this); volant.Rendre(1, this); }
    }

    // ------------------------------------------------------------------
    // Le choc
    // ------------------------------------------------------------------

    private void SurChoc(ChocsVehicule.Choc c)
    {
        if (!corps.Assis || h == null) return;
        // À moitié dehors : il est renversé
        if (corps.Libre.HasValue && c.force > 2.5f && entree != null && mou != null && entree.Lacher())
        {
            if (sante != null && c.force > blessure.y) sante.RecevoirDegats(Blessure(c.force, false), h.gameObject);
            mou.KnockDown(h.transform.TransformDirection(c.elan) * 0.8f, 1f, 1f);
            return;
        }
        if (c.nouveau) { dejaInflige = 0f; SEstCogne = Ejecte = false; }
        choc = c;
        debut = Time.time;
        suite = 0; Suite = "";
        coteDuChoc = Mathf.Clamp(-c.elan.x / 4f, -1f, 1f);
        poids.Choquer(c.elan, crispe);
        if (corps.Conduit && CamerasDuJoueur) cameras.Secouer(c.force);

        if (c.force > assomme && c.Frontal && !poids.Ceinture && lien != null && mou != null && !corps.Libre.HasValue) { Ejecter(c); return; }

        float degats = Blessure(c.force, poids.Ceinture), enPlus = degats - dejaInflige;
        dejaInflige = Mathf.Max(dejaInflige, degats);
        if (c.force >= seRattrape && regard != null) regard.Attirer(h.transform.TransformPoint(c.point), 0.5f, h.transform);
        if (c.force >= sonne)
        {
            float long_ = Mathf.InverseLerp(lache - 0.5f, lache + 0.5f, c.force);
            finSonne = Time.time + Mathf.Lerp(sonneCourt, sonneLong, long_);
            finBras = Time.time + 0.45f;
            if (gestes != null) gestes.Interrompre();
            if (boite != null) boite.Interrompre();
            Vision.Troubler(Mathf.Lerp(0.25f, 1f, Mathf.InverseLerp(sonne, assomme, c.force)), Mathf.Lerp(0.15f, 1.1f, long_), Mathf.Lerp(0.4f, 1.6f, long_));
        }
        else if (gestes != null && corps.Conduit && c.force >= seRattrape && c.elan.z < -1f) gestes.SeRattraper();
        if (c.force > lache) Jeter(c);
        if (c.force >= lache && equipement != null && Random.value < 0.3f && c.Frontal && !c.simule) equipement.BloquerLeKlaxon(Random.Range(3f, 7f));
        if (c.force > assomme) Assommer(inconscience);
        if (enPlus > 0.01f && sante != null) sante.RecevoirDegats(enPlus, h.gameObject); // en dernier : à 0, il s'effondre sur le volant
    }

    private VisionTrouble Vision { get { if (vision == null && !TryGetComponent(out vision)) vision = gameObject.AddComponent<VisionTrouble>(); return vision; } }
    private bool CamerasDuJoueur { get { if (cameras == null) cameras = FindAnyObjectByType<CamerasVehicule>(); return cameras != null; } }

    private void SurCogne(float vitesse) { if (Time.time - debut < 0.6f) SEstCogne = true; }

    // Les bras et les mains continuent sur leur lancée
    private void Jeter(ChocsVehicule.Choc c)
    {
        float part = Mathf.Lerp(0.3f, 0.8f, Mathf.InverseLerp(4f, assomme, c.force));
        if (volant != null && corps.Conduit) volant.Arracher(this);
        for (int k = 0; k < 2; k++)
        {
            Vector3 v = -c.elan * (part * 0.55f);
            if (v.z < 0f) v.z *= 0.25f; // vers l'arrière, le dossier arrête les coudes
            v += new Vector3(k == 0 ? -0.6f : 0.6f, 0.9f, 0f);
            mains[k] = new MainLibre { vole = true, place = corps.Mains[k].Actuelle.poignet, vitesse = Vector3.ClampMagnitude(v, 6f) };
        }
    }

    // À travers le pare-brise, à la vitesse qu'avait la voiture
    private void Ejecter(ChocsVehicule.Choc c)
    {
        var voiture = h;
        Vector3 v = c.simule ? voiture.transform.forward * c.force : c.vitesseAvant;
        if (vitres != null) vitres.BriserLePareBrise(corps.Corps.Tete.position + voiture.transform.forward * 0.4f, voiture.transform.forward * (c.force * 0.35f));
        Vector3 assise = voiture.transform.InverseTransformPoint(voiture.Point(ContactVehicule.AssiseConducteur));
        Vector3 pieds_ = voiture.transform.TransformPoint(new Vector3(assise.x, 0f, assise.z));
        float degats = Blessure(c.force, false);
        Ejecte = true;
        lien.Debarquer(pieds_, Quaternion.LookRotation(Vector3.ProjectOnPlane(voiture.transform.forward, Vector3.up)));
        mou.KnockDown(v + voiture.transform.up * 1.6f, 0.92f, 1.04f);
        mou.SortirDe(voiture.gameObject);
        mou.IgnorerLesChocs(0.5f);
        dejaInflige = degats;
        if (sante != null) sante.RecevoirDegats(degats, voiture.gameObject);
    }

    /// <summary>Il perd connaissance sur son siège. auBout : il se réveille avec toute sa vie (hors de combat).</summary>
    public bool Assommer(float duree, bool auBout = false)
    {
        if (!corps.Assis || h == null || corps.Libre.HasValue) return false;
        finInconscience = Mathf.Max(finInconscience, Time.time + duree);
        mort |= auBout;
        if (!Inconscient)
        {
            Inconscient = true;
            if (gestes != null) gestes.Interrompre();
            if (lien != null) lien.Inconscient = true;
            if (!MainsLachees) Jeter(new ChocsVehicule.Choc { force = 1f, elan = Vector3.zero });
        }
        Vision.Troubler(1f, duree - 0.5f, 1.5f);
        return true;
    }
    private float finInconscience;

    private void Reprendre()
    {
        Inconscient = false;
        finInconscience = 0f;
        if (mort && sante != null) sante.RemettreANeuf();
        mort = false;
        if (lien != null) lien.Inconscient = false;
        finSonne = Time.time + 0.8f;
        debut = Time.time;
        suite = 0;
    }

    // ------------------------------------------------------------------
    // Vitres, piétons
    // ------------------------------------------------------------------

    private void SurVitre(string nom, VehicleGlassState etat)
    {
        if (etat != VehicleGlassState.Broken || !nom.Contains("Windshield") || gestes == null || MainsLachees || Inconscient) return;
        gestes.ProtegerLesYeux();
    }

    // Il a touché quelqu'un : il sursaute, puis regarde dans le rétroviseur
    private void SurPieton(PedestrianAI qui, EnterableVehicle voiture, float kmh)
    {
        if (h == null || voiture == null || voiture.gameObject != h.gameObject) return;
        finSursaut = Time.time + 0.35f;
        if (regard != null) regard.Attirer(qui.BodyPosition, 0.6f);
        regardeDerriere = kmh > 10f ? Time.time + 1f : -1f;
    }

    // ------------------------------------------------------------------
    // Chaque image
    // ------------------------------------------------------------------

    private void LateUpdate()
    {
        if (!corps.Assis) { Quitter(); return; }
        Connaitre();
        float dt = Time.deltaTime;
        if (h == null || dt <= 0f) return;
        if (Inconscient && Time.time >= finInconscience) Reprendre();
        bool sonneOuPire = Sonne || Inconscient;
        if (gestes != null) gestes.Bloque = sonneOuPire;
        if (corps.Libre.HasValue) { corps.BusteChoc = Vector3.zero; return; }

        SeCrisper(dt);
        float t = Time.time - debut;
        tombe = Mathf.SmoothDamp(tombe, Inconscient ? 1f : Sonne ? Mathf.Lerp(0.35f, 0.7f, Mathf.InverseLerp(sonne, assomme, choc.force)) : 0f, ref elanTombe, Inconscient ? 0.22f : 0.18f, 20f, dt);

        // Crispé : le dos dans le siège, la tête rentrée. Sonné : la tête tombe. Inconscient : affaissé sur le volant, ou dans la ceinture
        Vector3 buste = new Vector3(-4f * crispe + tombe * (Inconscient ? poids.Ceinture ? 15f : 27f : 8f), 0f, tombe * coteDuChoc * 7f);
        corps.Hochement += 7f * crispe + tombe * (Inconscient ? 34f : 22f);
        corps.TetePenchee += tombe * (coteDuChoc >= 0f ? 9f : -9f);
        corps.Regard = Vector2.Lerp(corps.Regard, new Vector2(coteDuChoc * 8f, -14f), Mathf.Clamp01(tombe * 1.4f));
        corps.Epaules += Vector2.one * (6f * crispe);
        // Capot relevé : il se penche pour voir la route
        bool cache = corps.Conduit && chocs != null && chocs.CapotLeve && Mathf.Abs(h.Conduite.Vitesse) > 1.2f && !sonneOuPire;
        penche = Mathf.MoveTowards(penche, cache ? 1f : 0f, dt / 0.6f);
        float p = Mathf.SmoothStep(0f, 1f, penche);
        buste += new Vector3(5f, 0f, -10f) * p;
        corps.TetePenchee -= 6f * p;
        corps.BusteChoc = buste;

        // Un choc moyen : les mains tiennent, les coudes partent
        if (Time.time < finBras && !MainsLachees && corps.Conduit)
            for (int c = 0; c < 2; c++)
            {
                Vector3 lance = -choc.elan.normalized + new Vector3(c == 0 ? -1.1f : 1.1f, 0.25f, 0f);
                corps.Coudes[c] = Vector3.Lerp(corps.Coudes[c] == Vector3.zero ? new Vector3(c == 0 ? -0.42f : 0.42f, -1f, -0.12f) : corps.Coudes[c], lance, Mathf.Clamp01((finBras - Time.time) / 0.3f) * 0.8f);
            }
        if (MainsLachees) Voler(dt, t);
        if (!sonneOuPire) Ensuite(dt);
        if (regardeDerriere > 0f && Time.time > regardeDerriere) { regardeDerriere = -1f; if (regard != null) regard.RegarderLeRetroviseur(1.1f); }
        TenirLaPortiere();
        Tonneau();
    }
    private float penche;

    /// <summary>La voiture est renversée : une main au plafond, l'autre sur le volant.</summary>
    public bool AuPlafond { get; private set; }

    private void Tonneau()
    {
        bool renverse = h.transform.up.y < 0.35f && !Inconscient && !MainsLachees && (entree == null || !entree.Occupe);
        if (h.transform.up.y < 0.6f) DesordreHabitacle.De(h);
        if (renverse && volant != null && corps.Conduit && !volant.Preter(1, this)) renverse = false;
        if (!renverse)
        {
            if (AuPlafond && volant != null) volant.Rendre(1, this);
            AuPlafond = false;
            return;
        }
        AuPlafond = true;
        // Le plafond, un peu devant et à droite de sa tête ; la paume pousse vers le haut de la voiture
        Vector3 assise = h.PointAuRepos(corps.Conduit ? ContactVehicule.AssiseConducteur : ContactVehicule.AssisePassager);
        Vector3 point = new Vector3(assise.x + 0.16f, assise.y + h.Fiche.hauteurSousPlafond - 0.035f, assise.z + 0.14f);
        corps.Mains[1].Viser("plafond", Prise.Sur(1, point, Vector3.up, new Vector3(0.25f, 0f, 1f), 0.03f, 0.075f, Doigts.Plats), 0.22f, new Vector3(0.2f, 0f, 0.3f), 0.05f);
        corps.Coudes[1] = new Vector3(0.7f, -0.6f, 0.35f);
        // Suspendu à sa ceinture, il se tasse et se retient
        corps.Hochement += 8f;
        corps.Bassin += poids.Ceinture ? 0.02f : 0.035f;
    }

    // Un rayon devant la voiture : l'obstacle sera là dans moins de 0,2 s
    private void SeCrisper(float dt)
    {
        bool voit = Time.time < finSursaut;
        if (!Inconscient && Time.time >= prochainRayon)
        {
            prochainRayon = Time.time + 0.03f;
            imminent = false;
            Vector3 v = h.Conduite.Corps.linearVelocity;
            float vite = v.magnitude;
            // On ne se crispe pas dans son dos : il faut avoir vu l'obstacle, sauf en marche arrière quand il se retourne
            if (vite > approche && (h.Conduite.Vitesse > 0f || (regard != null && regard.SeRetourne)))
            {
                Vector3 sens = v / vite, depart = h.transform.TransformPoint(0f, 0.65f, h.Conduite.Vitesse > 0f ? 1.6f : -1.6f);
                int n = Physics.SphereCastNonAlloc(depart, 0.45f, sens, touches, vite * (avance + 0.12f) + 0.4f, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++)
                {
                    var c = touches[i].collider;
                    if (touches[i].distance <= 0f || c.transform.IsChildOf(h.transform) || c.transform.IsChildOf(transform) || touches[i].normal.y > 0.6f || c.GetComponentInParent<DetachedPart>() != null) continue;
                    // Il arrive dessus de face, il ne le frôle pas
                    float versLui = -Vector3.Dot(v, touches[i].normal);
                    if (c.attachedRigidbody != null) versLui += Vector3.Dot(c.attachedRigidbody.linearVelocity, touches[i].normal);
                    if (versLui > approche) { imminent = true; break; }
                }
            }
        }
        voit |= imminent;
        crispe = Mathf.MoveTowards(crispe, voit ? 1f : 0f, dt / (voit ? 0.09f : 0.35f));
        if (pieds != null) pieds.Freiner = crispe > 0.2f && corps.Conduit && imminent;
    }
    private bool imminent;
    private static readonly RaycastHit[] touches = new RaycastHit[16];

    // Mains livrées à la physique : un poids au bout d'un bras, retenu par l'épaule
    private void Voler(float dt, float t)
    {
        bool fini = !Sonne && !Inconscient;
        for (int c = 0; c < 2; c++)
        {
            if (!mains[c].vole) continue;
            var m = mains[c];
            float cote = c == 0 ? -1f : 1f;
            Vector3 epaule = corps.Local(corps.Corps.Bras[c].haut.position);
            float longueur = corps.Corps.Bras[c].longueur;
            // Molles, elles finissent sur les cuisses
            Vector3 repos = corps.SurLaCuisse(c).poignet;
            float raideur = Mathf.Lerp(8f, 60f, Mathf.InverseLerp(0.12f, 0.6f, t)), frein = Mathf.Lerp(3f, 11f, Mathf.InverseLerp(0.1f, 0.6f, t));
            for (float reste = Mathf.Min(dt, 0.05f); reste > 0f; reste -= 0.01f)
            {
                float d = Mathf.Min(0.01f, reste);
                m.vitesse += ((repos - m.place) * raideur - m.vitesse * frein + Vector3.down * 3f) * d;
                m.place += m.vitesse * d;
                Vector3 r = m.place - epaule;
                if (r.magnitude > longueur * 0.94f)
                {
                    r = r.normalized;
                    m.place = epaule + r * (longueur * 0.94f);
                    m.vitesse -= r * Mathf.Max(0f, Vector3.Dot(m.vitesse, r));
                }
                // Le tableau de bord, la portière, le toit et le volant les arrêtent
                Borner(ref m.place.x, ref m.vitesse.x, -0.66f, corps.Conduit ? 0.30f : 0.66f);
                Borner(ref m.place.y, ref m.vitesse.y, 0.46f, 1.12f);
                Borner(ref m.place.z, ref m.vitesse.z, 0.02f, m.place.y > 0.86f ? 0.36f : 0.20f);
            }
            mains[c] = m;
            Vector3 vers = (m.place - corps.Local(corps.Corps.Bras[c].milieu.position)).normalized;
            Prise repose = corps.SurLaCuisse(c);
            Quaternion flasque = Quaternion.LookRotation((vers + Vector3.down * 0.25f).normalized, new Vector3(-cote * 0.6f, 0.4f, 0.5f));
            float pose = Mathf.InverseLerp(0.12f, 0.02f, Vector3.Distance(m.place, repos));
            corps.Mains[c].Placer(this, new Prise { poignet = m.place, rotation = Quaternion.Slerp(flasque, repose.rotation, pose), doigts = Doigts.Detendus });
            corps.Coudes[c] = new Vector3(cote * 0.75f, -1f, 0.25f); // les coudes restent devant le dossier
        }
        if (fini) LacherLesMains(); // elles reviennent au volant par un vrai trajet
    }

    private static void Borner(ref float x, ref float v, float min, float max)
    {
        if (x < min) { x = min; if (v < 0f) v *= -0.2f; }
        else if (x > max) { x = max; if (v > 0f) v *= -0.2f; }
    }

    // Une fois ses esprits revenus : il secoue la tête, touche son front, regarde les dégâts, puis s'énerve ou souffle
    private void Ensuite(float dt)
    {
        if (choc.force < sonne || debut < 0f || suite > 4) return;
        float t = Time.time - Mathf.Max(finSonne, debut);
        if (t < 0f) return;
        bool lent = Mathf.Abs(h.Conduite.Vitesse) < 4f;
        if (t < 0.75f)
        {
            if (suite == 0) { suite = 1; Suite = "secoue la tête"; }
            corps.Regard += new Vector2(13f * Mathf.Sin(t * Mathf.PI * 2f * 2.6f) * Mathf.Sin(t / 0.75f * Mathf.PI), 0f);
        }
        else if (suite == 1) { suite = 2; if (choc.force >= 5.5f && lent && gestes != null && gestes.ToucherLeFront()) Suite = "touche son front"; }
        else if (suite == 2 && t > 1.9f) { suite = 3; Suite = "regarde les dégâts"; if (regard != null) regard.Attirer(h.transform.TransformPoint(choc.point), lent ? 1.4f : 0.6f, h.transform); }
        else if (suite == 3 && t > 3.4f)
        {
            suite = 4;
            bool enerve = choc.force >= 6f ? Random.value < 0.75f : Random.value < 0.35f;
            if (enerve && lent && gestes != null && gestes.SEnerver()) Suite = "s'énerve";
            else { Suite = "souffle"; soupir = 0f; }
        }
        else if (suite == 4)
        {
            if (Suite == "souffle" && soupir < 1f)
            {
                soupir = Mathf.Min(1f, soupir + dt / 1.7f);
                // Il gonfle la poitrine, puis tout retombe
                float gonfle = Mathf.Sin(Mathf.Clamp01(soupir / 0.4f) * Mathf.PI * 0.5f) * (1f - Mathf.SmoothStep(0f, 1f, (soupir - 0.4f) / 0.35f)), retombe = Mathf.Sin(Mathf.Clamp01((soupir - 0.4f) / 0.6f) * Mathf.PI);
                corps.BusteChoc += new Vector3(-3f * gonfle + 5f * retombe, 0f, 0f);
                corps.Hochement += -4f * gonfle + 11f * retombe;
                corps.Epaules += Vector2.one * (-5f * gonfle + 4f * retombe);
            }
            else if (t > 6f) { suite = 5; Suite = ""; }
        }
    }
    private float soupir;

    // Portière tordue qui s'ouvre en roulant : il la retient
    private void TenirLaPortiere()
    {
        if (!corps.Conduit || gestes == null || Inconscient || Sonne || Mathf.Abs(h.Conduite.VitesseKmh) < 8f) return;
        var p = Portiere.De(h, -1);
        if (p != null && p.Existe && p.Tordue && p.Angle > 2.6f) gestes.RetenirLaPortiere(p); // elle bâille : il la laisse. Elle s'ouvre : il l'attrape
    }
}
