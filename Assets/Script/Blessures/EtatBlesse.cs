using System;
using UnityEngine;

/// <summary>Les six états d'une personne blessée (docs/ZONES_DU_CORPS.md, partie 3).</summary>
public enum EtatDuCorps { Debout, Boiteux, ATerre, KO, Agonie, Mort }

/// <summary>
/// Dit ce qu'une personne blessée peut encore faire : tenir debout, courir, se relever, se battre. Applique les tableaux du document :
/// vitesse maximum, temps au sol, KO, agonie, mort. La façon de réagir et de tomber vient de ReactionBalle quand il est là.
/// </summary>
[DefaultExecutionOrder(-28)] // après CorpsPNJ
[RequireComponent(typeof(CorpsPNJ), typeof(Blessures))]
[DisallowMultipleComponent]
public class EtatBlesse : MonoBehaviour
{
    [Header("Vitesses maximum, en m/s")]
    [Tooltip("Cuisse ou bassin : il marche en traînant la jambe.")] [SerializeField] private float vitesseCuisse = 1.2f;
    [SerializeField] private float vitesseMollet = 2.2f;
    [Tooltip("Un genou brisé il y a longtemps : il boite, mais il peut encore trottiner.")] [SerializeField] private float vitesseVieilleJambe = 3.2f;
    [SerializeField] private float vitessePied = 2.8f;
    [Tooltip("Ventre : trot au maximum.")] [SerializeField] private float vitesseVentre = 3.4f;
    [Tooltip("Les deux jambes : il rampe.")] [SerializeField] private float vitesseRampe = 0.4f;
    [Header("Durées, en secondes")]
    [Tooltip("Temps au sol après une balle à la cuisse ou au bassin.")] [SerializeField] private float solCuisse = 3f;
    [Tooltip("Temps au sol après une bousculade ou une chute.")] [SerializeField] private float solSimple = 1.2f;
    [SerializeField] private float dureePlie = 2f;
    [Tooltip("Sans soin, l'agonie finit par la mort.")] [SerializeField] private float dureeAgonie = 60f;

    public EtatDuCorps Actuel { get; private set; }
    /// <summary>Ancien état, nouvel état.</summary>
    public event Action<EtatDuCorps, EtatDuCorps> Change;

    public bool EstVivant => Actuel != EtatDuCorps.Mort;
    /// <summary>KO, en agonie ou mort : le combat est fini pour lui.</summary>
    public bool HorsDeCombat => Actuel >= EtatDuCorps.KO;
    public bool Sonne => Time.time < sonneJusqua;
    public bool Assomme => Time.time < assommeJusqua;
    public bool Conscient => EstVivant && !Assomme && !Evanoui;
    /// <summary>En agonie depuis un moment, il ne bouge plus mais respire encore.</summary>
    public bool Evanoui => Actuel == EtatDuCorps.Agonie && Time.time - agonieDepuis > dureeAgonie * 0.4f;
    /// <summary>Debout, maître de lui : il peut marcher, viser, parler.</summary>
    public bool PeutAgir => corps.Debout && Actuel <= EtatDuCorps.Boiteux && !Sonne && !gesteDeDouleur.EnCours && (corps.Etats.Corps == null || corps.Etats.Corps.Priorite < Priorites.Choc);
    /// <summary>Jambe malade : 0 gauche, 1 droite, -1 aucune.</summary>
    public int JambeMalade { get; private set; } = -1;
    /// <summary>Les deux jambes sont touchées : il ne se relève plus, il rampe.</summary>
    public bool Rampe { get; private set; }
    /// <summary>Il préfère rester au sol, même s'il peut se relever (peur).</summary>
    public bool ResteAuSol { get; set; }
    /// <summary>Temps restant avant la mort, sans soin.</summary>
    public float ResteDAgonie => Actuel == EtatDuCorps.Agonie ? Mathf.Max(0f, agonieDepuis + dureeAgonie - Time.time) : 0f;
    /// <summary>Souffle divisé par 2 : une balle dans un poumon.</summary>
    public float FacteurSouffle { get; private set; } = 1f;

    /// <summary>Montre l'impact à sa façon (délai, pas, chute choisie). Renvoie faux : la chute simple est utilisée.</summary>
    public Func<ImpactBalle, ResultatImpact, bool> Reaction;

    public CorpsPNJ Corps => corps;
    public Blessures Blessures => blessures;
    public Sante Sante { get; private set; }

    private CorpsPNJ corps;
    private Blessures blessures;
    private MainPlaie main;
    private Etat gesteDeDouleur, etatSonne;
    private float sonneJusqua = -1f, assommeJusqua = -1f, auSolJusqua, agonieDepuis;
    private bool impactEnCours;
    private Vector3 elanDuGeste;

    private void Awake()
    {
        corps = GetComponent<CorpsPNJ>();
        blessures = GetComponent<Blessures>();
        Sante = GetComponent<Sante>();
        if (!TryGetComponent(out main)) main = gameObject.AddComponent<MainPlaie>();
        Sante.EntreEnAgonie = true;
        // Tout ce qui sert à la première balle est chargé avant elle
        Sang.Preparer();
        SonsDuCorps.ParDefaut.Charger();
        _ = ReglagesZones.ParDefaut.table;
        _ = ReglagesReactions.ParDefaut.table;
        gesteDeDouleur = new Etat("Touché", Priorites.Choc) { PiloteLeCorps = true, PrendLeHaut = true, FinAutomatique = true, IK = new Poids(1f, 0.4f, 1f, 0f), VerrouillerLesPieds = true, Fin = _ => FinDuGeste() };
        etatSonne = new Etat("Sonné", Priorites.Choc) { PiloteLeCorps = true, PrendLeHaut = true, IK = new Poids(1f, 0.2f, 1f, 0f), Fin = _ => FinDuGeste() };
    }

    /// <summary>Donne à cette personne tout ce qu'il faut pour être blessée : corps, zones, états, réactions. Sans effet si elle l'a déjà.</summary>
    public static EtatBlesse Equiper(GameObject qui)
    {
        if (!qui.TryGetComponent<CorpsPNJ>(out _)) qui.AddComponent<CorpsPNJ>();
        FichePNJ.De(qui);
        if (!qui.TryGetComponent<Blessures>(out _)) qui.AddComponent<Blessures>();
        if (!qui.TryGetComponent<EtatBlesse>(out var e)) e = qui.AddComponent<EtatBlesse>();
        if (!qui.TryGetComponent<Adrenaline>(out _)) qui.AddComponent<Adrenaline>();
        if (!qui.TryGetComponent<ReactionImpact>(out _)) qui.AddComponent<ReactionImpact>();
        if (!qui.TryGetComponent<ExtremitesAuSol>(out _)) qui.AddComponent<ExtremitesAuSol>();
        if (!qui.TryGetComponent<ProtectionChute>(out _)) qui.AddComponent<ProtectionChute>();
        if (!qui.TryGetComponent<AppuiDecor>(out _)) qui.AddComponent<AppuiDecor>();
        if (!qui.TryGetComponent<ReactionBalle>(out _)) qui.AddComponent<ReactionBalle>();
        if (!qui.TryGetComponent<SuiteBlesse>(out _)) qui.AddComponent<SuiteBlesse>();
        if (!qui.TryGetComponent<VoixBlesse>(out _)) qui.AddComponent<VoixBlesse>();
        if (!qui.TryGetComponent<TracesDeSang>(out _)) qui.AddComponent<TracesDeSang>();
        if (!qui.TryGetComponent<Secouriste>(out _)) qui.AddComponent<Secouriste>();
        if (!qui.TryGetComponent<DisparitionDesCorps>(out _)) qui.AddComponent<DisparitionDesCorps>();
        if (qui.TryGetComponent<ArmePNJ>(out _) && !qui.TryGetComponent<LacherArme>(out _)) qui.AddComponent<LacherArme>();
        return e;
    }

    private void OnEnable()
    {
        blessures.VaEtreTouche += Avant;
        blessures.Touche += Apres;
        Sante.HorsDeCombat += Perdre;
        Sante.IssueChangee += Perdre;
        corps.Tombe += EstTombe;
        corps.Releve += EstReleve;
        corps.AuContact += EstArrive;
    }

    private void OnDisable()
    {
        blessures.VaEtreTouche -= Avant;
        blessures.Touche -= Apres;
        Sante.HorsDeCombat -= Perdre;
        Sante.IssueChangee -= Perdre;
        corps.Tombe -= EstTombe;
        corps.Releve -= EstReleve;
        corps.AuContact -= EstArrive;
    }

    private void Passer(EtatDuCorps e)
    {
        if (e == Actuel) return;
        var avant = Actuel;
        Actuel = e;
        if (e == EtatDuCorps.Mort) UnePerte?.Invoke(this);
        switch (e)
        {
            case EtatDuCorps.KO: corps.MarquerAuSol("KO", Priorites.KO); break;
            case EtatDuCorps.Agonie: agonieDepuis = Time.time; corps.MarquerAuSol("Agonie", Priorites.HorsDeCombat); break;
            case EtatDuCorps.Mort: corps.MarquerAuSol("Mort", Priorites.HorsDeCombat); break;
            case EtatDuCorps.ATerre: corps.MarquerAuSol("À terre", Priorites.CorpsEffondre); break;
        }
        Change?.Invoke(avant, e);
        if (e >= EtatDuCorps.KO && avant < EtatDuCorps.KO) Adrenaline.SignalerLaChute(this);
    }

    // ------------------------------------------------------------------
    // Balles
    // ------------------------------------------------------------------

    private void Avant(ImpactBalle i, ResultatImpact r) => impactEnCours = true;

    // Hors de combat. Pour une balle, la suite se décide dans Apres, une fois tout connu
    private void Perdre(Sante s, GameObject auteur)
    {
        if (impactEnCours) return;
        SuivreLIssue();
        if (corps.Debout || corps.Actuelle == CorpsPNJ.Phase.SeReleve) corps.Effondrer(transform.forward * 0.4f, 0.2f, 1f, Actuel == EtatDuCorps.Mort ? 0f : 0.35f, Actuel != EtatDuCorps.Mort);
        else if (Actuel == EtatDuCorps.Mort && (corps.Allonge || corps.EnChute)) corps.Effondrer(Vector3.zero, 1f, 1f, 0f, false);
    }

    private void SuivreLIssue()
    {
        var e = Sante.Issue switch { Issue.Mort => EtatDuCorps.Mort, Issue.Agonie => EtatDuCorps.Agonie, Issue.KO => EtatDuCorps.KO, _ => Actuel };
        if (e != Actuel && Sante.Issue != Issue.Aucune) Passer(e);
    }

    private void Apres(ImpactBalle i, ResultatImpact r)
    {
        impactEnCours = false;
        if (r.zone == ZoneDuCorps.Genou && Sante.Issue == Issue.KO && Actuel != EtatDuCorps.KO) KOAuGenou = true;
        SuivreLIssue();
        Limites();
        if (r.sonne > 0f) sonneJusqua = Mathf.Max(sonneJusqua, Time.time + r.sonne);
        if (r.assomme > 0f) assommeJusqua = Time.time + r.assomme;
        if (Actuel == EtatDuCorps.ATerre) auSolJusqua = Mathf.Max(auSolJusqua, Time.time + 1.5f);
        if (Reaction != null && Reaction(i, r)) return;
        Simple(i, r);
    }

    // La réaction la plus simple : l'effet du tableau, tout de suite
    private void Simple(in ImpactBalle i, in ResultatImpact r)
    {
        Vector3 d = Plat(i.direction), poussee = i.direction * i.poussee;
        if (!corps.Debout && corps.Actuelle != CorpsPNJ.Phase.SeReleve)
        {
            // Déjà par terre : le corps bouge sous l'impact
            if (corps.Allonge) corps.Effondrer(d * 0.2f, 1f, 1f, Conscient ? 0.4f : 0f, false);
            corps.Ragdoll.AddImpulseAtPoint(i.point, poussee * 0.6f);
            return;
        }
        switch (Actuel)
        {
            case EtatDuCorps.Mort: Tomber(i, 0.5f, 0f, false); return;
            case EtatDuCorps.Agonie: Tomber(i, 0.4f, 0.25f, true); return;
            case EtatDuCorps.KO: Tomber(i, 0.4f, 0.6f, true); return;
        }
        if (Assomme) { Tomber(i, 0.5f, 0f, false); return; }
        if (Sonne) { Tituber(); return; }
        if (Rampe) { Tomber(i, 0.4f, 0.5f, true); return; }
        switch (r.zone)
        {
            case ZoneDuCorps.Cuisse or ZoneDuCorps.Bassin: Tomber(i, 0.45f, 0.5f, true); auSolJusqua = Time.time + solCuisse; break;
            case ZoneDuCorps.Mollet: Geste(i.touche.cote == 0 ? global::Geste.GenouATerreG : global::Geste.GenouATerreD, 1.5f + 0.25f, Vector3.zero); break;
            case ZoneDuCorps.Pied: Geste(global::Geste.Trebucher, 0.7f, corps.Moteur.VitesseSol > 0.5f ? corps.Moteur.Vitesse : transform.forward * 0.9f, 2.2f); break;
            case ZoneDuCorps.Foie: Geste(global::Geste.PlieDouleur, dureePlie, Vector3.zero); break;
        }
    }

    /// <summary>Il s'effondre. force : vitesse donnée au haut du corps dans le sens de la balle (m/s), sobre : personne ne vole.</summary>
    public void Tomber(in ImpactBalle i, float force, float muscles, bool conscient)
    {
        Vector3 d = Plat(i.direction);
        bool jambe = CalculImpact.EstUneJambe(i.touche.zone);
        corps.Effondrer(d * force, jambe ? 0.6f : 0.1f, jambe ? 0.2f : 1f, muscles, conscient);
        if (jambe && i.touche.cote >= 0) corps.Ragdoll.SansForce(corps.Squelette.Jambes[i.touche.cote].haut);
        corps.Ragdoll.AddImpulseAtPoint(i.point, i.direction * (i.poussee * (Actuel == EtatDuCorps.Mort ? 1f : 0.6f)));
    }

    /// <summary>Un geste de douleur, debout. duree en secondes ; elan : vitesse de départ (m/s).</summary>
    public bool Geste(Geste g, float duree, Vector3 elan, float vitesse = 0f)
    {
        var m = corps.Animation.Catalogue.De(g)?.mesures;
        if (m == null) return false;
        gesteDeDouleur.Duree = duree;
        if (gesteDeDouleur.EnCours) corps.Etats.Interrompre(gesteDeDouleur);
        if (!corps.Etats.Demander(gesteDeDouleur)) return false;
        elanDuGeste = Plat(elan);
        corps.Moteur.Arreter();
        corps.Animation.Jouer(g, 0.14f, vitesse > 0f ? vitesse : m.duree / duree);
        return true;
    }

    /// <summary>Il fait un geste de douleur en ce moment.</summary>
    public bool EnDouleur => gesteDeDouleur.EnCours || etatSonne.EnCours;

    private void FinDuGeste()
    {
        if (!corps.Debout) return;
        corps.Animation.FinirLeGeste(0.35f);
        corps.Moteur.Arreter();
        corps.Regard.YawVoulu = transform.eulerAngles.y;
    }

    // Sonné : il titube sur place, sans rien pouvoir faire
    private void Tituber()
    {
        if (etatSonne.EnCours || !corps.Debout) return;
        if (gesteDeDouleur.EnCours) corps.Etats.Interrompre(gesteDeDouleur);
        if (corps.Etats.Demander(etatSonne)) { corps.Moteur.Arreter(); corps.Animation.Jouer(global::Geste.Vaciller, 0.15f, 0.8f); }
    }

    // ------------------------------------------------------------------
    // Ce que ses plaies lui permettent
    // ------------------------------------------------------------------

    private void Limites()
    {
        float v = float.PositiveInfinity, boite = 0f;
        bool gauche = false, droite = false, sprint = true;
        int pire = -1;
        float souffle = 1f;
        foreach (var p in blessures.Plaies)
        {
            float limite = p.zone switch
            {
                ZoneDuCorps.Cuisse or ZoneDuCorps.Bassin or ZoneDuCorps.Genou => vitesseCuisse, ZoneDuCorps.Mollet => vitesseMollet, ZoneDuCorps.Pied => vitessePied, ZoneDuCorps.Ventre or ZoneDuCorps.Foie => vitesseVentre,
                _ => float.PositiveInfinity,
            };
            float force = p.zone switch { ZoneDuCorps.Cuisse or ZoneDuCorps.Bassin or ZoneDuCorps.Genou => 1f, ZoneDuCorps.Mollet => 0.8f, ZoneDuCorps.Pied => 0.5f, _ => 0f };
            int cote = p.zone == ZoneDuCorps.Bassin ? (corps.Squelette.Bassin.InverseTransformPoint(p.Point).x < 0f ? 0 : 1) : p.cote;
            if (CalculImpact.EstUneJambe(p.zone) && !p.soignee) { gauche |= cote == 0; droite |= cote == 1; } // bandée, elle le porte de nouveau
            if (force > boite) (boite, pire) = (force, cote);
            v = Mathf.Min(v, limite);
            if (p.zone == ZoneDuCorps.Poumons) { sprint = false; souffle = 0.5f; }
        }
        if (ancienneJambe >= 0 && boite < 0.6f) { (boite, pire) = (0.6f, ancienneJambe); v = Mathf.Min(v, vitesseVieilleJambe); }
        // Chaque balle de plus l'alourdit
        int n = blessures.Plaies.Count;
        if (n > 1) v = Mathf.Min(v, 6f) * Mathf.Max(0.6f, 1f - 0.12f * (n - 1));
        JambeMalade = pire;
        Rampe = gauche && droite;
        FacteurSouffle = souffle;
        corps.VitesseMaximum = v;
        corps.Moteur.SprintInterdit = !sprint || v < 5f;
        if (corps.Moteur.Souffle != null) corps.Moteur.Souffle.Multiplicateur = 1f / souffle;
        corps.Boiterie.Regler(pire, boite);
        corps.Lenteur = pire >= 0 ? 1.7f : blessures.Plaies.Count > 0 ? 1.35f : 1f;
        corps.VitesseAuSol = Rampe && !HorsDeCombat || PeutRamper ? vitesseRampe : 0f;
        if (Actuel <= EtatDuCorps.Boiteux && corps.Debout) Passer(pire >= 0 ? EtatDuCorps.Boiteux : EtatDuCorps.Debout);
    }

    /// <summary>C'est une balle au genou qui l'a mis KO : il est conscient et ses bras vont bien.</summary>
    public bool KOAuGenou { get; private set; }

    /// <summary>KO, il se traîne quand même (un chef vers son arme).</summary>
    public bool PeutRamper { get => peutRamper; set { peutRamper = value; Limites(); } }
    private bool peutRamper;

    // ------------------------------------------------------------------
    // Au sol
    // ------------------------------------------------------------------

    private void EstTombe()
    {
        auSolJusqua = Mathf.Max(auSolJusqua, Time.time + solSimple);
        if (Actuel < EtatDuCorps.ATerre) Passer(EtatDuCorps.ATerre);
    }

    // Une balle l'a mis par terre : il lui faut un moment avant de vouloir se relever, plus ou moins selon son courage
    private void EstArrive() => auSolJusqua = Mathf.Max(auSolJusqua, Time.time + Mathf.Lerp(2.6f, 1.1f, FichePNJ.De(gameObject).Courage));

    private void EstReleve()
    {
        if (HorsDeCombat) return;
        Passer(JambeMalade >= 0 ? EtatDuCorps.Boiteux : EtatDuCorps.Debout);
    }

    /// <summary>Reste au sol au moins ce temps encore, en secondes.</summary>
    public void ResterAuSol(float secondes) => auSolJusqua = Mathf.Max(auSolJusqua, Time.time + secondes);

    /// <summary>Pose voulue au sol. Null = choisie d'après la blessure et la façon dont il est tombé.</summary>
    public Geste? PoseVoulue { get; set; }

    private Geste PoseAuSol()
    {
        if (PoseVoulue.HasValue) return PoseVoulue.Value;
        bool dos = corps.Allonge ? corps.PoseAuSol is not (global::Geste.SolVentre or global::Geste.SolCote or global::Geste.Ramper) : corps.Ragdoll.IsFaceUp;
        if (Evanoui) return dos ? global::Geste.SolInerte : global::Geste.SolVentre;
        if (Rampe && !HorsDeCombat) return global::Geste.SolVentre;
        if (Actuel == EtatDuCorps.KO) return dos ? global::Geste.SolAssis : global::Geste.SolCote; // il tient sa jambe
        if (Actuel == EtatDuCorps.Agonie) return dos ? global::Geste.SolDos : global::Geste.SolCote;
        return dos ? JambeMalade >= 0 ? global::Geste.SolAssis : global::Geste.SolDos : global::Geste.SolCote;
    }

    private void Update()
    {
        if (etatSonne.EnCours && !Sonne) corps.Etats.Terminer(etatSonne);
        if (etatSonne.EnCours && corps.Animation.TempsDuGeste >= corps.Animation.DureeDuGeste - 0.35f) corps.Animation.Jouer(global::Geste.Vaciller, 0.3f, 0.8f);
        if (gesteDeDouleur.EnCours || etatSonne.EnCours)
        {
            float reste = gesteDeDouleur.EnCours ? 1f - gesteDeDouleur.Progression : 0f;
            corps.Moteur.AvancerAuSol(elanDuGeste * (Mathf.Lerp(0.2f, 1f, reste) * Time.deltaTime));
        }
        if (Actuel == EtatDuCorps.Agonie && ResteDAgonie <= 0f) { Sante.Tuer(); return; }
        if (corps.Actuelle == CorpsPNJ.Phase.Effondre) VivreAuSol();
        GererLaMain();
    }

    private void VivreAuSol()
    {
        if (!corps.AuRepos || Actuel == EtatDuCorps.Mort || Assomme) return;
        if (Actuel == EtatDuCorps.ATerre && !Rampe && !ResteAuSol && Time.time >= auSolJusqua) { main.Lacher(); corps.SeRelever(JambeMalade >= 0); return; }
        // Un relevé tout proche : pas la peine de s'installer
        if (!corps.Allonge && Actuel == EtatDuCorps.ATerre && !Rampe && !ResteAuSol && auSolJusqua - Time.time < 0.5f) return;
        if (!corps.Allonge || corps.PoseAuSol is not (global::Geste.Ramper or global::Geste.RamperAssis) && (Evanoui || PoseVoulue.HasValue)) corps.Allonger(PoseAuSol(), 0.8f);
    }

    /// <summary>Il sait qu'il est touché : sa main peut aller à la plaie. ReactionBalle le retarde.</summary>
    public bool SaitQuIlEstTouche { get; set; } = true;

    private void GererLaMain()
    {
        if (!Conscient || !SaitQuIlEstTouche || corps.Actuelle == CorpsPNJ.Phase.SeReleve || corps.Actuelle == CorpsPNJ.Phase.Effondre && !corps.Allonge && !corps.EnChute) { main.Lacher(); return; }
        main.Choisir(blessures);
    }

    // ------------------------------------------------------------------
    // Les soins
    // ------------------------------------------------------------------

    /// <summary>KO ou en agonie, quelqu'un l'a soigné : il vivra, mais ne se battra plus.</summary>
    public bool Secouru { get; private set; }
    /// <summary>Quelqu'un l'a déjà remis debout : cela n'arrive qu'une fois.</summary>
    public bool DejaReleve { get; private set; }
    /// <summary>L'allié qui s'occupe de lui en ce moment.</summary>
    public Secouriste Aide { get; set; }
    /// <summary>Quelqu'un vient de le soigner : lui, et qui.</summary>
    public event Action<EtatBlesse, GameObject> Soigne;
    /// <summary>Pour n'importe qui : quelqu'un vient d'être soigné (par qui) ; quelqu'un vient de mourir.</summary>
    public static event Action<EtatBlesse, GameObject> UnSoin;
    public static event Action<EtatBlesse> UnePerte;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Vider() { UnSoin = null; UnePerte = null; }

    /// <summary>Une jambe brisée autrefois : il boite pour toujours, et ce genou cède plus vite.</summary>
    public void VieilleBlessure(int jambe) { ancienneJambe = blessures.VieuxGenou = jambe; Limites(); }
    private int ancienneJambe = -1;

    private const float VieRendue = 25f;

    /// <summary>
    /// Quelqu'un l'a soigné : il ne saigne plus. KO ou en agonie, il est seulement sauvé. À terre, il se relève, boiteux, avec 25 points de vie, une seule fois.
    /// </summary>
    public bool RecevoirDesSoins(GameObject par)
    {
        if (!EstVivant || Secouru) return false;
        blessures.Panser();
        main.Lacher();
        if (HorsDeCombat)
        {
            Secouru = true;
            Sante.Sauver(VieRendue - Sante.PointsDeVie);
        }
        else
        {
            if (Sante.PointsDeVie < VieRendue) Sante.Soigner(VieRendue - Sante.PointsDeVie);
            if (Actuel == EtatDuCorps.ATerre && !DejaReleve)
            {
                DejaReleve = true;
                ResteAuSol = peutRamper = false;
                PoseVoulue = null;
                auSolJusqua = Time.time + 0.4f;
                if (TryGetComponent<SuiteBlesse>(out var suite)) suite.RemettreANeuf(); // on s'est occupé de lui : il n'a plus aussi peur
            }
        }
        Limites();
        foreach (var p in blessures.Plaies) Bandage.Poser(this, p.zone, p.cote);
        Soigne?.Invoke(this, par);
        UnSoin?.Invoke(this, par);
        return true;
    }

    /// <summary>Tout oublier (essais, réapparition).</summary>
    public void RemettreANeuf()
    {
        Secouru = DejaReleve = false;
        Aide = null;
        ancienneJambe = blessures.VieuxGenou = -1;
        Bandage.Retirer(this);
        if (TryGetComponent<Protection>(out var p)) p.RemettreANeuf();
        main.Lacher();
        Sang.Effacer(transform);
        blessures.RemettreANeuf();
        sonneJusqua = assommeJusqua = -1f;
        auSolJusqua = 0f;
        ResteAuSol = peutRamper = KOAuGenou = false;
        PoseVoulue = null;
        SaitQuIlEstTouche = true;
        if (TryGetComponent<SuiteBlesse>(out var suite)) suite.RemettreANeuf();
        if (TryGetComponent<ReactionBalle>(out var reaction)) reaction.RemettreANeuf();
        if (TryGetComponent<VoixBlesse>(out var voix)) voix.RemettreANeuf();
        corps.RemettreDebout();
        Actuel = EtatDuCorps.Debout;
        Limites();
    }

    private static Vector3 Plat(Vector3 v) { v.y = 0f; return v.sqrMagnitude > 1e-6f ? v.normalized * Mathf.Min(1f, v.magnitude) : Vector3.zero; }
}
