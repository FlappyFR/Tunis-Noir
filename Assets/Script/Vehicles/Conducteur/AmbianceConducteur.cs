using UnityEngine;

/// <summary>
/// Quand il ne se passe rien, un petit geste toutes les 15 à 40 s, un seul à la fois et jamais en virage (docs/VOITURE.md, partie 4).
/// Coincé derrière une voiture, il souffle, lève une main du volant, puis klaxonne. Les gestes de main sont dans GestesHabitacle.Ambiance.
/// Ajouté tout seul par PlayerVehicleInteraction.
/// </summary>
[DefaultExecutionOrder(67)] // après PoidsConducteur, avant ReactionChocs et CorpsConducteur
[RequireComponent(typeof(CorpsConducteur), typeof(GestesHabitacle))]
[DisallowMultipleComponent]
public class AmbianceConducteur : MonoBehaviour
{
    [Tooltip("Temps entre deux gestes, en secondes.")] [SerializeField] private Vector2 attente = new Vector2(15f, 40f);
    [Tooltip("Volant plus tourné que cela : pas de geste, en degrés.")] [SerializeField] private float toutDroit = 15f;

    [Header("Embouteillage")]
    [Tooltip("Il commence à s'impatienter après ce temps derrière une voiture arrêtée, en secondes.")] [SerializeField] private float patience = 6f;
    [SerializeField] private float distance = 7f;

    public enum Petit { Aucun, Tapoter, Front, Redresser, Bailler, Eventer, Coude, Passant, Retroviseur, PareSoleil, Souffler, LeverLaMain, Klaxonner, Buee }

    /// <summary>Gestes au hasard permis. Coupé pendant les essais.</summary>
    public static bool Active { get; set; } = true;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Remettre() => Active = true;

    public Petit EnCours { get; private set; }
    public Petit Dernier { get; private set; }
    /// <summary>Temps passé coincé derrière une voiture, en secondes.</summary>
    public float Coince { get; private set; }

    private CorpsConducteur corps;
    private GestesHabitacle gestes;
    private MainsVolant mains;
    private RegardConducteur regard;
    private RythmeConducteur rythme;
    private ReactionChocs chocs;
    private Habitacle h;
    private float prochain, t, calme, arrete, prochainRayon, etape;
    private Light soleil;
    private bool devant;
    private Buee buee;
    private float prochaineBuee;
    private static readonly RaycastHit[] touches = new RaycastHit[12];
    private static readonly Petit[] choix = { Petit.Tapoter, Petit.Front, Petit.Redresser, Petit.Bailler, Petit.Eventer, Petit.Coude, Petit.Passant, Petit.Retroviseur, Petit.PareSoleil };

    private void Awake()
    {
        corps = GetComponent<CorpsConducteur>();
        gestes = GetComponent<GestesHabitacle>();
        TryGetComponent(out mains); TryGetComponent(out regard);
    }

    private void OnDisable() => Finir();

    private void Finir()
    {
        if (EnCours == Petit.Tapoter && mains != null) mains.LeverLesDoigts(0f, 0f);
        EnCours = Petit.Aucun;
    }

    /// <summary>Rien d'autre à faire : tout droit, mains libres, pas de choc.</summary>
    public bool Tranquille
    {
        get
        {
            if (!gestes.Possible || corps.Voiture == null) return false;
            if (rythme == null) TryGetComponent(out rythme);
            if (chocs == null) TryGetComponent(out chocs);
            var c = corps.Voiture.Conduite;
            return Mathf.Abs(corps.Voiture.AngleVolant) < toutDroit && Mathf.Abs(c.AccelerationLaterale) < 1.5f && c.Acceleration.magnitude < 3.5f && !c.FreinAMain && c.Rapport >= 0
                   && gestes.EnCours(0) == null && gestes.EnCours(1) == null && gestes.EnAttente(0) + gestes.EnAttente(1) == 0 && !gestes.ChangeDeVitesse
                   && (rythme == null || !rythme.Bat) && (chocs == null || (!chocs.Sonne && !chocs.Inconscient && chocs.Suite == ""));
        }
    }

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        if (!corps.Assis || !corps.Conduit || corps.Libre.HasValue) { Finir(); h = null; Coince = 0f; return; }
        if (h != corps.Voiture) { h = corps.Voiture; prochain = Time.time + Random.Range(attente.x, attente.y); Coince = arrete = etape = 0f; }
        arrete = h.Conduite.VitesseKmh < 1.5f ? arrete + dt : 0f;
        if (EnCours != Petit.Aucun) { Jouer(dt); return; }
        bool tranquille = Tranquille;
        calme = tranquille ? calme + dt : 0f;
        // Il n'y voit plus : en ligne droite ou à l'arrêt, il essuie. Rien à demander au joueur
        if (buee == null || buee.gameObject != h.gameObject) h.TryGetComponent(out buee);
        if (buee != null && buee.Valeur >= Buee.SeuilEssuyer && !buee.Ventilation && calme > 0.6f && Time.time > prochaineBuee && Faire(Petit.Buee)) { prochaineBuee = Time.time + 20f; return; }
        if (!Active) return;
        Embouteillage(dt, tranquille);
        if (EnCours != Petit.Aucun || calme < 0.8f || Time.time < prochain) return;
        // Un geste possible, et pas deux fois le même de suite
        for (int essai = 0; essai < 12; essai++)
        {
            var p = choix[Random.Range(0, choix.Length)];
            if (p != Dernier && Faire(p)) break;
        }
        prochain = Time.time + Random.Range(attente.x, attente.y);
    }

    /// <summary>Lance ce geste tout de suite. Faux si ce n'est pas le moment.</summary>
    public bool Faire(Petit p)
    {
        if (EnCours != Petit.Aucun || !Tranquille) return false;
        bool ok = p switch
        {
            Petit.Tapoter or Petit.Redresser or Petit.Souffler => true,
            Petit.Front => gestes.EssuyerLeFront(),
            Petit.Bailler => gestes.Bailler(),
            Petit.Eventer => arrete > 2f && gestes.SEventer(),
            Petit.Coude => h.Valeur(PieceVehicule.VitreGauche) > 0.25f && mains.SeMettreALAise(),
            Petit.Passant => arrete > 1f && RegarderUnPassant(),
            Petit.Retroviseur => gestes.ReglerLeRetroviseur(),
            Petit.PareSoleil => Soleil(out bool baisser) && gestes.PareSoleil(baisser),
            Petit.LeverLaMain => gestes.LeverUneMain(),
            Petit.Klaxonner => Klaxonner(),
            Petit.Buee => gestes.EssuyerLaBuee(),
            _ => false,
        };
        if (!ok) return false;
        EnCours = Dernier = p;
        t = 0f;
        return true;
    }

    private bool Klaxonner() { gestes.CoupDeKlaxon(Random.Range(0.25f, 0.6f)); return true; }

    private bool RegarderUnPassant()
    {
        PedestrianAI qui = null;
        float mieux = 18f;
        foreach (var p in PedestrianAI.All)
        {
            if (p == null || p.IsDead) continue;
            Vector3 l = h.transform.InverseTransformPoint(p.BodyPosition);
            if (l.magnitude < mieux && Mathf.Abs(Mathf.Atan2(l.x, l.z)) * Mathf.Rad2Deg < 95f) (qui, mieux) = (p, l.magnitude);
        }
        if (qui == null || regard == null) return false;
        regard.Attirer(qui.BodyPosition + Vector3.up * 0.5f, Random.Range(2f, 3.5f), qui.transform);
        return true;
    }

    // Vrai si le pare-soleil est à bouger : baissé face au soleil, relevé dos au soleil
    private bool Soleil(out bool baisser)
    {
        if (soleil == null) soleil = RenderSettings.sun;
        baisser = false;
        if (soleil == null) return false;
        Vector3 vers = -soleil.transform.forward;
        float haut = Mathf.Asin(Mathf.Clamp(vers.y, -1f, 1f)) * Mathf.Rad2Deg, face = Vector3.Angle(Vector3.ProjectOnPlane(vers, Vector3.up), Vector3.ProjectOnPlane(h.transform.forward, Vector3.up));
        baisser = haut is > 2f and < 50f && face < 45f;
        bool baisse = h.Valeur(PieceVehicule.PareSoleilGauche) > 20f;
        return baisser != baisse && (baisser || face > 80f);
    }

    // ------------------------------------------------------------------
    // Embouteillage
    // ------------------------------------------------------------------

    private void Embouteillage(float dt, bool tranquille)
    {
        if (Time.time > prochainRayon) { prochainRayon = Time.time + 0.4f; devant = VoitureDevant(); }
        if (!devant || h.Conduite.VitesseKmh > 9f || !h.Conduite.MoteurAllume) { Coince = Mathf.Max(0f, Coince - dt * 2f); if (Coince <= 0f) etape = 0f; return; }
        Coince += dt;
        if (!tranquille || calme < 0.6f) return;
        if (etape < 1f && Coince > patience) { if (Faire(Petit.Souffler)) etape = 1f; }
        else if (etape == 1f && Coince > patience + 4f) { if (Faire(Petit.LeverLaMain)) etape = 2f; }
        else if (etape == 2f && Coince > patience + 6.5f) { if (Faire(Petit.Klaxonner)) { etape = 0f; Coince = patience - Random.Range(12f, 24f); prochain = Mathf.Max(prochain, Time.time + 8f); } }
    }

    private bool VoitureDevant()
    {
        int n = Physics.SphereCastNonAlloc(h.transform.TransformPoint(0f, 0.7f, 1.4f), 0.5f, h.transform.forward, touches, distance, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var v = touches[i].collider.GetComponentInParent<EnterableVehicle>();
            if (v != null && v.gameObject != h.gameObject) return true;
        }
        return false;
    }

    // ------------------------------------------------------------------
    // Ce que fait le corps pendant ce temps
    // ------------------------------------------------------------------

    private static float Cloche(float t, float monte, float tient, float descend) =>
        Mathf.SmoothStep(0f, 1f, t / monte) * (1f - Mathf.SmoothStep(0f, 1f, (t - monte - tient) / descend));

    private void Jouer(float dt)
    {
        t += dt;
        // La conduite reprend : tout s'arrête en douceur, au plus tard maintenant
        bool coupe = !gestes.Possible || Mathf.Abs(h.AngleVolant) > 45f || h.Conduite.Acceleration.magnitude > 6f;
        switch (EnCours)
        {
            case Petit.Tapoter:
            {
                // Les quatre doigts roulent sur le volant, cinq fois
                float poids = Cloche(t, 0.15f, 1.7f, 0.25f), u = Mathf.Repeat(t * 3.1f, 1f);
                float leve = (u < 0.2f ? 0f : u < 0.75f ? Mathf.SmoothStep(0f, 1f, (u - 0.2f) / 0.55f) : 1f - Mathf.Pow((u - 0.75f) / 0.25f, 2f)) * poids;
                bool droite = mains.Etat(1) == MainsVolant.EtatMain.Tient;
                mains.LeverLesDoigts(droite ? 0f : leve, droite ? leve : 0f);
                if (t > 2.1f || coupe) Finir();
                break;
            }
            case Petit.Redresser:
            {
                // Il pousse sur ses pieds, le bassin se soulève et recule, puis il se rassoit mieux
                float p = Cloche(t, 0.38f, 0.12f, 0.45f), apres = Cloche(t - 0.5f, 0.4f, 0.1f, 0.6f);
                corps.Bassin += 0.028f * p;
                corps.Hochement += 5f * p - 4f * Mathf.Max(0f, apres);
                corps.Epaules += Vector2.one * (6f * p - 3f * Mathf.Max(0f, apres));
                corps.BustePoids += new Vector3(6f * p - 2f * Mathf.Max(0f, apres), 0f, 2.5f * Mathf.Sin(t * 5f) * p);
                if (t > 1.7f || coupe) Finir();
                break;
            }
            case Petit.Souffler:
            {
                float gonfle = Cloche(t, 0.6f, 0.1f, 0.35f), retombe = Mathf.Max(0f, Cloche(t - 0.75f, 0.5f, 0.35f, 0.7f));
                corps.BustePoids += new Vector3(-3f * gonfle + 5f * retombe, 0f, 0f);
                corps.Hochement += -5f * gonfle + 11f * retombe;
                corps.Epaules += Vector2.one * (-6f * gonfle + 4f * retombe);
                if (t > 2.4f || coupe) Finir();
                break;
            }
            case Petit.Bailler:
            {
                // La tête part en arrière quand la main est devant la bouche
                float p = Cloche(t - 0.35f, 0.65f, 0.55f, 0.6f);
                if (t < 0.35f) p = 0f;
                corps.Hochement -= 13f * p;
                corps.Epaules += Vector2.one * (-7f * p);
                corps.BustePoids += new Vector3(-3.5f * p, 0f, 0f);
                if (t > 2.6f || coupe) Finir();
                break;
            }
            case Petit.LeverLaMain:
                corps.TetePenchee += 6f * Cloche(t, 0.3f, 0.7f, 0.4f);
                if (t > 1.5f && gestes.EnCours(1) == null || coupe) Finir();
                break;
            default:
                if ((t > 0.6f && gestes.EnCours(0) == null && gestes.EnCours(1) == null && gestes.EnAttente(1) == 0) || t > 6f || coupe) Finir();
                break;
        }
    }
}
