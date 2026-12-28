using System;
using UnityEngine;

/// <summary>
/// Donne à un PNJ le même corps que le joueur : allures du catalogue, pieds et mains posés sur le vrai décor, regard,
/// chute physique et relevé. Le script qui dirige le PNJ (PedestrianAI, CombattantPNJ...) dit seulement où aller, quoi regarder et quand tomber.
/// Ajoute tout seul les composants nécessaires. Le modèle doit être Humanoid.
/// </summary>
[DefaultExecutionOrder(-30)]
[RequireComponent(typeof(CharacterController))]
[DisallowMultipleComponent]
public class CorpsPNJ : MonoBehaviour
{
    [Tooltip("Au-delà de cette distance de la caméra, plus d'IK : l'animation suffit (m).")] [SerializeField] private float distanceIK = 35f;
    [Tooltip("Durée du relevé depuis le ventre et depuis le dos, en secondes.")] [SerializeField] private Vector2 dureeDuReleve = new Vector2(1.6f, 1.9f);
    [Tooltip("Raccord entre la pose au sol et l'animation, en secondes.")] [SerializeField] private float raccord = 0.35f;

    public enum Phase { Debout, Effondre, SeReleve }

    public Phase Actuelle { get; private set; }
    public bool Debout => Actuelle == Phase.Debout;
    public bool Valide { get; private set; }

    public MoteurDeplacement Moteur { get; private set; }
    public GestionnaireEtats Etats { get; private set; }
    public AnimationCorps Animation { get; private set; }
    public Squelette Squelette { get; private set; }
    public MainsIK Mains { get; private set; }
    public PiedsIK Pieds { get; private set; }
    public Regard Regard { get; private set; }
    public HumanoidRagdoll Ragdoll { get; private set; }
    public AdoucirMembres Doux { get; private set; }
    public Boiterie Boiterie { get; private set; }

    /// <summary>Vitesse que ses blessures lui permettent, en m/s.</summary>
    public float VitesseMaximum { get; set; } = float.PositiveInfinity;
    /// <summary>Il se relève plus ou moins vite : 1 = normal, 2 = deux fois plus long.</summary>
    public float Lenteur { get; set; } = 1f;
    /// <summary>Il se relève (ou s'est relevé) depuis le dos.</summary>
    public bool DepuisLeDos { get; private set; }

    /// <summary>Il vient de tomber. / Il est de nouveau debout. / Il va se relever : le moment de choisir comment.</summary>
    public event Action Tombe, Releve, VaSeRelever;
    /// <summary>Façon du prochain relevé : il retombe à mi-chemin et recommence ; vitesse du geste (1 = normale).</summary>
    public bool EnDeuxFois { get; set; }
    public float AllureDuReleve { get; set; } = 1f;

    private CharacterController capsule;
    private Transform modele;
    private Vector3 placeDuModele;
    private Quaternion rotationDuModele, capDepart;
    private Vector3 cheminFait;
    private Etat auSol, seRelever;
    private Behaviour[] details;
    private float prochaineMesure;
    private bool proche = true;
    private static readonly RaycastHit[] touches = new RaycastHit[16];

    private void Awake()
    {
        capsule = GetComponent<CharacterController>();
        var animator = GetComponentInChildren<Animator>();
        if (animator == null || !animator.isHuman) { Debug.LogWarning($"CorpsPNJ ({name}) : le modèle doit être Humanoid.", this); enabled = false; return; }
        modele = animator.transform != transform ? animator.transform : null;
        if (modele != null) (placeDuModele, rotationDuModele) = (modele.localPosition, modele.localRotation);
        if (!animator.TryGetComponent<RootMotionBlocker>(out _)) animator.gameObject.AddComponent<RootMotionBlocker>();
        // L'ordre compte : chaque composant cherche les précédents en démarrant
        Moteur = Composant<MoteurDeplacement>();
        Etats = Composant<GestionnaireEtats>();
        Squelette = Composant<Squelette>();
        var poids = Composant<PoidsIK>();
        Animation = Composant<AnimationCorps>();
        var foulee = Composant<Foulee>();
        var prevision = Composant<PrevisionPieds>();
        Boiterie = Composant<Boiterie>();
        Pieds = Composant<PiedsIK>();
        Regard = Composant<Regard>();
        var pivot = Composant<PivotSurPlace>();
        Mains = Composant<MainsIK>();
        Composant<BrasDetendus>();
        Doux = Composant<AdoucirMembres>();
        var souffle = Composant<Respiration>();
        var yeux = Composant<Clignement>();
        Ragdoll = Composant<HumanoidRagdoll>();
        Ragdoll.SuivreLesOs = true;
        Valide = Squelette.Valide && Animation.enabled;
        details = new Behaviour[] { foulee, prevision, Pieds, Regard, pivot, Mains, souffle, yeux, Boiterie };

        var rien = new Poids(0f, 0f, 0f, 0f);
        auSol = Terre(NomAuSol, PrioriteAuSol);
        seRelever = new Etat("Se relever", Priorites.SeRelever) { PiloteLeCorps = true, PrendLeHaut = true, DelaiDuHaut = 0.1f, IK = rien, Fin = FinDuReleve };
        prochaineMesure = Time.time + UnityEngine.Random.Range(0f, 0.5f);
    }

    private T Composant<T>() where T : Component => TryGetComponent<T>(out var c) ? c : gameObject.AddComponent<T>();

    // ------------------------------------------------------------------
    // Ordres
    // ------------------------------------------------------------------

    /// <summary>
    /// Marche ou court dans cette direction, à cette vitesse (m/s). Zéro = s'arrête. face : ce vers quoi il se tourne à l'arrêt.
    /// À redonner à chaque image.
    /// </summary>
    public void Avancer(Vector3 direction, float vitesse, Vector3 face = default)
    {
        direction.y = 0f;
        if (Allonge) { rampeVers = direction.sqrMagnitude > 0.0001f && vitesse > 0.02f ? direction.normalized : Vector3.zero; return; }
        vitesse = Mathf.Min(vitesse, VitesseMaximum) * Inondation.Allure(transform.position);
        bool bouge = direction.sqrMagnitude > 0.0001f && vitesse > 0.02f;
        var r = Moteur.Reglages;
        var allure = vitesse < 2.1f ? Allure.Marche : vitesse < r.trot.vitesse + 0.6f || Moteur.SprintInterdit || VitesseMaximum < r.sprint.vitesse ? Allure.Trot : Allure.Sprint;
        Moteur.VitesseDeMarche = allure == Allure.Sprint ? 0f : vitesse;
        Moteur.MultiplicateurVitesse = allure == Allure.Sprint ? vitesse / r.sprint.vitesse : 1f;
        Moteur.Ordonner(bouge ? direction.normalized : Vector3.zero, allure);
        Vector3 devant = bouge ? direction : face;
        devant.y = 0f;
        if (devant.sqrMagnitude > 0.0001f) Regard.YawVoulu = Mathf.Atan2(devant.x, devant.z) * Mathf.Rad2Deg;
    }

    /// <summary>Le corps reste tourné vers cette direction et se déplace de côté (arme levée). Zéro = il se tourne vers où il va.</summary>
    public Vector3 FaceVers { get => Moteur.FaceVers; set { value.y = 0f; Moteur.FaceVers = value; if (value.sqrMagnitude > 0.0001f) Regard.YawVoulu = Mathf.Atan2(value.x, value.z) * Mathf.Rad2Deg; } }

    // ------------------------------------------------------------------
    // Tomber
    // ------------------------------------------------------------------

    /// <summary>
    /// Il s'effondre dans son élan. bas / haut : part de la vitesse donnée aux pieds / au haut du corps.
    /// muscles : temps où le corps résiste encore. conscient : ses bras protègent sa tête.
    /// </summary>
    public bool Effondrer(Vector3 vitesse, float bas = 1f, float haut = 1f, float muscles = 0.3f, bool conscient = true)
    {
        if (!Ragdoll.IsValid || Actuelle == Phase.Effondre && !Allonge && !EnChute) return false;
        bool deja = Actuelle == Phase.Effondre;
        Vector3 marche = Allonge || EnChute ? Vector3.zero : Moteur.Vitesse;
        Allonge = EnChute = false;
        Actuelle = Phase.Effondre; // avant de demander : un relevé en cours est interrompu et sait qu'il est retombé
        auSolDepuis = Time.time;
        reposDepuis = -1f;
        if (!deja) { auSol = Terre(NomAuSol, PrioriteAuSol); Etats.Demander(auSol); }
        Mains.ToutLacher();
        Moteur.Arreter();
        degageDepuis = degageJusqua = -1f;
        capsule.enabled = false;
        Ragdoll.EnableRagdoll(vitesse, bas, haut, marche);
        Ragdoll.Muscles(muscles, conscient);
        if (!conscient) Ragdoll.Inerte();
        physiques.Remove(this);
        physiques.Add(this);
        if (!deja) Tombe?.Invoke();
        return true;
    }

    // ------------------------------------------------------------------
    // Chute animée : l'animation donne la façon de tomber, la physique finit
    // ------------------------------------------------------------------

    public struct DemandeDeChute
    {
        public Geste geste;
        /// <summary>Moment du geste où il commence (s), part de son déplacement gardée, vitesse de lecture.</summary>
        public float debut, chemin, vitesse;
        /// <summary>La physique prend le relais quand la poitrine est à cette hauteur du sol, en mètres. 0 = à la fin du geste.</summary>
        public float contact;
        /// <summary>Vitesse qu'il a déjà (m/s), et ce qu'il en perd par seconde.</summary>
        public Vector3 elan;
        public float frein;
        public bool conscient;
        /// <summary>Ses muscles résistent encore ce temps après le contact (s).</summary>
        public float muscles;
        /// <summary>Ce membre n'a plus aucune force.</summary>
        public Transform sansForce;
        /// <summary>Il s'assoit tout seul : à la fin il reste assis, sans passer par la physique.</summary>
        public bool assis;
        /// <summary>Main qui tient un appui : elle a le droit de toucher le décor. 0 = aucune, 1 = gauche, 2 = droite.</summary>
        public int mainTenue;
        /// <summary>Direction vers laquelle il finit tourné (dos au mur). Zéro = celle du geste.</summary>
        public Vector3 face;
    }

    /// <summary>Il tombe avec une animation, la physique n'a pas encore pris le relais.</summary>
    public bool EnChute { get; private set; }
    public bool ChuteConsciente => EnChute && chute.conscient;
    public Geste GesteDeChute => chute.geste;
    /// <summary>La physique vient de prendre le relais.</summary>
    public event Action AuContact;

    private DemandeDeChute chute;
    private Vector3 elanDeChute;
    private float capDeChute, chuteDepuis;
    private readonly Vector3[] avantLeMur = new Vector3[8];
    private bool mursVus;

    public bool Chuter(in DemandeDeChute d)
    {
        var m = Animation.Catalogue.De(d.geste)?.mesures;
        if (m == null || !Debout || !Ragdoll.IsValid || !Squelette.Animator.enabled) return false;
        chute = d;
        elanDeChute = Plat(d.elan);
        capDepart = transform.rotation;
        cheminFait = m.Chemin(d.debut);
        capDeChute = m.Cap(d.debut);
        Actuelle = Phase.Effondre;
        EnChute = true;
        mursVus = false;
        auSolDepuis = chuteDepuis = Time.time;
        reposDepuis = -1f;
        auSol = Terre(NomAuSol, PrioriteAuSol);
        auSol.IK = new Poids(1f, 0f, 1f, 0f);
        Etats.Demander(auSol);
        Moteur.Arreter();
        Animation.Jouer(d.geste, 0.16f, d.vitesse, d.debut);
        Tombe?.Invoke();
        return true;
    }

    /// <summary>Il s'assoit par terre, sans tomber. Faux : pas la place derrière lui.</summary>
    public bool SAsseoir()
    {
        if (Moteur.Rayon(transform.position + Vector3.up * 0.4f, -transform.forward, 0.75f, out _)) return false;
        return Chuter(new DemandeDeChute { geste = Geste.ChuteAssis, debut = 0.08f, chemin = 0.45f, vitesse = 0.7f, frein = 4f, conscient = true, assis = true });
    }

    private void AvancerLaChute()
    {
        var m = Animation.MesuresDuGeste;
        float dt = Time.deltaTime, t = Animation.TempsDuGeste, depuis = Time.time - chuteDepuis;
        if (m != null && chute.face != Vector3.zero && chute.conscient && t >= m.duree - 0.03f) { ResterAssis(); return; }
        if (m == null || Animation.GesteEnCours != chute.geste || t >= m.duree - 0.03f || depuis > 2.5f) { FinirEnPhysique(); return; }
        auSol.IK = new Poids(1f - Mathf.InverseLerp(0.1f, 0.4f, depuis), 0f, 1f, 0f);
        Vector3 chemin = m.Chemin(t);
        Vector3 pas = capDepart * Quaternion.Euler(0f, -capDeChute, 0f) * (chemin - cheminFait) * chute.chemin + elanDeChute * dt;
        cheminFait = chemin;
        elanDeChute *= Mathf.Exp(-chute.frein * dt);
        if (chute.face != Vector3.zero) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(chute.face), 260f * dt);
        else transform.rotation = capDepart * Quaternion.Euler(0f, m.Cap(t) - capDeChute, 0f);
        if (!Moteur.AvancerAuSol(pas) || ToucheUnMur()) { FinirEnPhysique(); return; }
        if (chute.assis && (t >= m.duree - 0.06f || Sol(Squelette.Bassin.position, out float s, out _) && Squelette.Bassin.position.y - s < 0.2f)) { ResterAssis(); return; }
        if (chute.contact <= 0f) return;
        float poitrine = Squelette.Colonne[^1].position.y, bassin = Squelette.Bassin.position.y;
        if (Sol(Squelette.Colonne[^1].position, out float y, out _) && poitrine - y < chute.contact || Sol(Squelette.Bassin.position, out y, out _) && bassin - y < 0.19f) FinirEnPhysique();
    }

    private void FinirEnPhysique()
    {
        var protection = GetComponent<ProtectionChute>();
        bool protege = protection != null && protection.SEstProtege;
        Effondrer(Vector3.zero, 1f, 1f, chute.muscles, chute.conscient && !protege);
        if (chute.sansForce != null) Ragdoll.SansForce(chute.sansForce);
        Ragdoll.JambesMolles();
        AuContact?.Invoke();
    }

    // Assis contre le mur : il y reste, vivant, sans passer par la physique
    private void ResterAssis()
    {
        EnChute = false;
        Allonge = true;
        PoseAuSol = chute.geste;
        poseDeRepos = Geste.SolAssis;
        auSol.IK = new Poids(0f, 0f, 1f, 0f);
        Moteur.ChangerHauteur(Moteur.Reglages.hauteurAccroupi);
        AuContact?.Invoke();
    }

    // Une partie du corps arrive contre un mur, un meuble ou quelqu'un : la physique prend le relais avant qu'elle le traverse
    private bool ToucheUnMur()
    {
        if (chute.face != Vector3.zero) return false; // il glisse le long du mur, exprès
        var s = Squelette;
        bool touche = false;
        Vector3 recul = Vector3.zero;
        for (int i = 0; i < avantLeMur.Length; i++)
        {
            Transform o = i switch { 0 => s.Tete, 1 => s.Colonne[^1], 2 => s.Bassin, 3 => s.Bras[0].bas, 4 => s.Bras[1].bas, 5 => s.Jambes[0].milieu, 6 => s.Jambes[1].milieu, _ => s.Bras[0].milieu };
            float r = i == 0 ? 0.14f : i < 3 ? 0.2f : i < 5 ? 0.13f : 0.07f; // les mains : les doigts dépassent du poignet
            Vector3 p = i == 0 ? o.position + o.rotation * Quaternion.Inverse(s.ReposTete) * new Vector3(0f, 0.108f, 0.04f) : o.position; // le milieu du crâne, pas la nuque
            if (mursVus && !touche && !(chute.mainTenue > 0 && (i is 3 or 4 or 7))) // accroché, ses bras ont le droit de toucher
            {
                Vector3 d = p - avantLeMur[i];
                float l = d.magnitude;
                if (l > 0.001f)
                {
                    int n = Physics.SphereCastNonAlloc(avantLeMur[i], r, d / l, touches, l * 2f + 0.03f, ~0, QueryTriggerInteraction.Ignore);
                    for (int k = 0; k < n && !touche; k++)
                    {
                        var c = touches[k].collider;
                        if (c.transform.IsChildOf(transform)) continue;
                        Vector3 point = touches[k].point, normale = touches[k].normal;
                        if (touches[k].distance > 0f ? Mathf.Abs(normale.y) >= 0.6f : !EntreDedans(c, avantLeMur[i], d, out point, out normale)) continue;
                        touche = true;
                        // Un geste rapide est déjà un peu entré quand on s'en aperçoit : il ressort avant que la physique commence
                        float trop = r - Vector3.Dot(p - point, normale);
                        if (trop > 0f) recul = Vector3.ProjectOnPlane(normale, Vector3.up).normalized * Mathf.Min(trop, 0.1f);
                    }
                }
            }
            avantLeMur[i] = p;
        }
        mursVus = true;
        transform.position += recul;
        return touche;
    }

    // Il était déjà contre ce mur quand il a commencé à tomber : seul un geste vers lui compte
    private static bool EntreDedans(Collider c, Vector3 de, Vector3 vers, out Vector3 point, out Vector3 normale)
    {
        point = normale = Vector3.zero;
        if (c is MeshCollider { convex: false } or TerrainCollider) return false; // Unity ne sait pas y chercher le point le plus proche
        point = c.ClosestPoint(de);
        Vector3 n = de - point;
        normale = n.normalized;
        return n.sqrMagnitude > 1e-6f && Mathf.Abs(normale.y) < 0.6f && Vector3.Dot(vers, n) < 0f;
    }

    private static Etat Terre(string nom, int priorite) => new Etat(nom, priorite) { PiloteLeCorps = true, PrendLeHaut = true, IK = new Poids(0f, 0f, 0f, 0f) };

    /// <summary>Nom et priorité de l'état au sol : à terre 90, KO 95, agonie ou mort 100. Compte tout de suite s'il est déjà tombé.</summary>
    public void MarquerAuSol(string nom, int priorite)
    {
        (NomAuSol, PrioriteAuSol) = (nom, priorite);
        if (Actuelle != Phase.Effondre || auSol == null || !auSol.EnCours || auSol.Priorite == priorite && auSol.Nom == nom) return;
        var suivant = Terre(nom, priorite);
        if (!Etats.Accepte(suivant)) Etats.Interrompre(auSol);
        auSol = suivant;
        Etats.Demander(auSol);
    }
    public string NomAuSol { get; private set; } = "À terre";
    public int PrioriteAuSol { get; private set; } = Priorites.CorpsEffondre;

    private float auSolDepuis, reposDepuis = -1f;
    /// <summary>Temps passé au sol, en secondes.</summary>
    public float TempsAuSol => Actuelle == Phase.Effondre ? Time.time - auSolDepuis : 0f;
    /// <summary>Son corps physique ne bouge presque plus.</summary>
    public bool AuRepos => Actuelle == Phase.Effondre && !EnChute && !EstTire && (Allonge || Time.time < degageJusqua || reposDepuis >= 0f && Time.time - reposDepuis > 0.3f || TempsAuSol > 6f);

    // ------------------------------------------------------------------
    // Pas plus de 8 corps physiques
    // ------------------------------------------------------------------

    /// <summary>Nombre de corps qui peuvent utiliser la physique en même temps. Au-delà, les plus anciens se figent dès qu'ils ne bougent plus.</summary>
    public const int CorpsPhysiquesMaximum = 8;
    private static readonly System.Collections.Generic.List<CorpsPNJ> physiques = new System.Collections.Generic.List<CorpsPNJ>(), tous = new System.Collections.Generic.List<CorpsPNJ>();
    /// <summary>Tous les corps présents dans la scène.</summary>
    public static System.Collections.Generic.IReadOnlyList<CorpsPNJ> Tous => tous;
    public static int NombreDeCorpsPhysiques => physiques.Count;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void OublierLesCorps() { physiques.Clear(); tous.Clear(); }

    private void OnDestroy() => physiques.Remove(this);
    private void OnEnable() => tous.Add(this);
    private void OnDisable() => tous.Remove(this);

    private static void LimiterLesCorps()
    {
        for (int i = 0; i < physiques.Count && physiques.Count > CorpsPhysiquesMaximum; i++)
        {
            var c = physiques[i];
            if (c == null) { physiques.RemoveAt(i--); continue; }
            if (!c.AuRepos) continue;
            c.Ragdoll.Figer(true);
            physiques.RemoveAt(i--);
        }
    }

    // ------------------------------------------------------------------
    // Au sol, vivant
    // ------------------------------------------------------------------

    /// <summary>Couché ou assis par terre, vivant : c'est de nouveau une animation qui le fait bouger.</summary>
    public bool Allonge { get; private set; }
    public Geste PoseAuSol { get; private set; }
    /// <summary>Peut-il se traîner par terre, et à quelle vitesse (m/s). 0 = non.</summary>
    public float VitesseAuSol { get; set; }
    private Vector3 rampeVers;
    private Geste poseDeRepos;

    /// <summary>La physique a fini son travail : il respire, bouge un peu et peut presser sa plaie. Faux s'il n'est pas à terre.</summary>
    public bool Allonger(Geste pose, float melange = 0.7f)
    {
        if (Actuelle != Phase.Effondre || EnChute || Animation.Catalogue.De(pose) == null || !Allonge && SousUneVoiture()) return false;
        if (Allonge && pose == PoseAuSol) return true;
        bool ventre = pose is Geste.SolVentre or Geste.SolCote or Geste.Ramper;
        Vector3 normale;
        if (!Allonge)
        {
            if (!PlacePourSAllonger(pose is Geste.SolAssis ? 0.45f : 0.98f, 1.08f, out Vector3 decalage) || SeDegager(decalage)) return false; // coincé : il reste comme il est tombé
            normale = RejoindreLeCorps(ventre);
            Decaler(decalage);
        }
        else { normale = Moteur.NormaleDuSol; if (ventre == SurLeDos(PoseAuSol)) Retourner(); }
        Allonge = true;
        PoseAuSol = pose;
        if (pose is not (Geste.Ramper or Geste.RamperAssis)) poseDeRepos = pose;
        Moteur.AvancerAuSol(Vector3.zero);
        Animation.VitesseDuGeste = 1f;
        Animation.MelangerDepuisLaPose(melange, false, normale);
        Animation.InclinerAvecLeSol(1f);
        Animation.Jouer(pose, melange, 1f, UnityEngine.Random.value * Animation.Catalogue.De(pose).mesures.duree * 0.8f);
        return true;
    }

    // Il se dégage d'abord de ce qui le gêne. Vrai : il faut encore attendre
    private bool SeDegager(Vector3 decalage)
    {
        if (decalage.sqrMagnitude < 0.0009f || degageDepuis >= 0f && Time.time - degageDepuis > 2.2f) return false;
        if (degageDepuis < 0f) degageDepuis = Time.time;
        (degageVers, degageJusqua) = (decalage.normalized * Mathf.Clamp(decalage.magnitude * 2.5f, 0.25f, 0.7f), Time.time + 0.1f);
        return true;
    }

    private Vector3 degageVers;
    private float degageDepuis = -1f, degageJusqua = -1f;
    private void FixedUpdate()
    {
        if (Actuelle != Phase.Effondre || Allonge) return;
        if (EstTire) Ragdoll.Tirer(prise, vitesseDeLaPrise); else if (Time.time < degageJusqua) Ragdoll.Trainer(degageVers);
    }

    private Vector3 prise;
    private float vitesseDeLaPrise, tireJusqua = -1f;
    /// <summary>Quelqu'un le tire en ce moment.</summary>
    public bool EstTire => Time.time < tireJusqua;

    /// <summary>Quelqu'un le tient sous les bras : son buste suit cette prise, le reste traîne. À redonner à chaque image.</summary>
    public void TirePar(Vector3 point, float vitesse)
    {
        if (Actuelle != Phase.Effondre || EnChute) return;
        if (Allonge) Effondrer(Vector3.zero, 0f, 0f, 0.3f, false);
        (prise, vitesseDeLaPrise, tireJusqua, reposDepuis) = (point, vitesse, Time.time + 0.12f, -1f);
        if (Ragdoll.Fige) { Ragdoll.Figer(false); if (!physiques.Contains(this)) physiques.Add(this); }
    }
    public void Lacher() { tireJusqua = -1f; reposDepuis = -1f; auSolDepuis = Time.time; }

    // Tombé contre un mur, il n'a pas la place de s'étendre : son corps glisse un peu, au lieu de traverser le mur
    private bool PlacePourSAllonger(float haut, float bas, out Vector3 decalage)
    {
        decalage = Vector3.zero;
        Vector3 bassin = Ragdoll.Hips.position, tete = Plat(Ragdoll.Head.position - bassin);
        tete = tete.sqrMagnitude > 0.0001f ? tete.normalized : Plat(transform.forward);
        float versTete = Libre(bassin, tete, haut + bas), versPieds = Libre(bassin, -tete, haut + bas);
        if (versTete >= haut && versPieds >= bas) return true;
        if (versTete + versPieds < haut + bas - 0.1f) return false;
        decalage = tete * (versTete < haut ? versTete - haut : bas - versPieds);
        return true;
    }

    // Place libre dans cette direction, à ras du sol, sur la largeur du corps
    private float Libre(Vector3 de, Vector3 vers, float loin)
    {
        Vector3 cote = Vector3.Cross(Vector3.up, vers);
        float place = loin;
        de.y = (Sol(de, out float y, out _) ? y : de.y) + 0.22f;
        for (int k = -1; k <= 1; k++)
        {
            int n = Physics.RaycastNonAlloc(de + cote * (k * 0.2f) - vers * 0.1f, vers, touches, loin + 0.1f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (touches[i].distance - 0.1f < place && Mathf.Abs(touches[i].normal.y) < 0.6f && touches[i].collider.GetComponentInParent<HumanoidRagdoll>() == null) place = Mathf.Max(0f, touches[i].distance - 0.1f);
        }
        return place;
    }

    // L'objet va à la bonne place, le corps affiché le rejoint pendant le raccord
    private void Decaler(Vector3 d)
    {
        if (d.sqrMagnitude < 0.0001f) return;
        var bassin = Squelette.Bassin;
        var (p, q) = (bassin.position, bassin.rotation);
        capsule.enabled = false;
        transform.position += d;
        Physics.SyncTransforms();
        capsule.enabled = true;
        bassin.SetPositionAndRotation(p, q);
    }

    private static readonly Collider[] autour = new Collider[24];
    /// <summary>Une voiture est au-dessus de lui ou le touche : reprendre sa capsule la ferait sauter en l'air.</summary>
    public bool SousUneVoiture()
    {
        Vector3 p = Ragdoll.Hips.position;
        int n = Physics.OverlapCapsuleNonAlloc(p + Vector3.up * 0.2f, p + Vector3.up * 0.8f, 0.55f, autour, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var corps = autour[i].attachedRigidbody;
            if (corps != null && corps.mass > 300f) return true;
        }
        return false;
    }

    private static bool SurLeDos(Geste g) => g is not (Geste.SolVentre or Geste.SolCote or Geste.Ramper);

    // Du dos au ventre ou l'inverse : l'objet se tourne vers l'autre bout du corps, qui lui ne bouge pas
    private void Retourner()
    {
        Transform bassin = Squelette.Bassin;
        var (p, q) = (bassin.position, bassin.rotation);
        transform.rotation *= Quaternion.Euler(0f, 180f, 0f);
        bassin.SetPositionAndRotation(p, q);
    }

    private void VivreAuSol()
    {
        if (EnChute) { AvancerLaChute(); return; }
        if (!Allonge)
        {
            bool calme = Ragdoll.HipsSpeed < 0.25f;
            if (!calme) reposDepuis = -1f; else if (reposDepuis < 0f) reposDepuis = Time.time;
            if (!Ragdoll.Fige && !physiques.Contains(this)) physiques.Add(this); // une balle l'a réveillé
            if (physiques.Count > CorpsPhysiquesMaximum) LimiterLesCorps();
            return;
        }
        Animation.InclinerAvecLeSol(1f);
        Vector3 pas = Vector3.zero;
        if (rampeVers != Vector3.zero && VitesseAuSol > 0f)
        {
            bool assis = PoseAuSol is Geste.SolAssis or Geste.RamperAssis or Geste.ChuteMur;
            if (PoseAuSol is not (Geste.Ramper or Geste.RamperAssis)) Allonger(assis ? Geste.RamperAssis : Geste.Ramper, 0.9f);
            else
            {
                // Assis, il recule en poussant ; sur le ventre, il se tire en avant
                Vector3 devant = assis ? -rampeVers : rampeVers;
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(devant), 55f * Time.deltaTime);
                float droit = Mathf.Clamp01(Vector3.Dot(transform.forward, devant)), v = VitesseAuSol * droit;
                pas = transform.forward * ((assis ? -v : v) * Time.deltaTime);
                float origine = Animation.MesuresDuGeste != null ? Animation.MesuresDuGeste.vitesse : 0.4f;
                Animation.VitesseDuGeste = Mathf.Clamp(Mathf.Max(v, 0.12f) / Mathf.Max(0.1f, origine), 0.3f, 2f);
            }
        }
        else if (PoseAuSol is Geste.Ramper or Geste.RamperAssis) Allonger(PoseAuSol == Geste.RamperAssis ? Geste.SolAssis : poseDeRepos is Geste.SolCote ? Geste.SolCote : Geste.SolVentre, 0.6f);
        else if (faceAuSol != Vector3.zero)
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(faceAuSol), 70f * Time.deltaTime);
        rampeVers = faceAuSol = Vector3.zero;
        Moteur.AvancerAuSol(pas);
    }

    /// <summary>Assis ou couché, il se tourne vers cette direction en s'aidant des mains. À redonner à chaque image.</summary>
    public void TournerAuSol(Vector3 vers) => faceAuSol = Plat(vers).sqrMagnitude > 0.01f ? Plat(vers).normalized : Vector3.zero;
    private Vector3 faceAuSol;

    /// <summary>L'objet rejoint le corps couché, sans que rien ne bouge à l'écran. Le corps n'est plus physique. ventre : il va finir sur le ventre (sinon : comme il est tombé).</summary>
    public Vector3 RejoindreLeCorps(bool? ventre = null)
    {
        Transform bassin = Ragdoll.Hips;
        DepuisLeDos = ventre.HasValue ? !ventre.Value : Ragdoll.IsFaceUp;
        // Sur le dos, il se relève face à ses pieds ; sur le ventre, face à sa tête
        Vector3 versLesPieds = Plat(bassin.position - Ragdoll.Head.position), devant = DepuisLeDos ? versLesPieds : -versLesPieds;
        if (devant.sqrMagnitude < 0.0001f) devant = Plat(transform.forward);
        if (devant.sqrMagnitude < 0.0001f) devant = Vector3.forward;
        Vector3 place = bassin.position;
        float y = Sol(place, out float sol, out Vector3 normale) ? sol : place.y - 0.1f;
        Ragdoll.DisableRagdoll();
        physiques.Remove(this);
        Quaternion rotation = bassin.rotation;
        capDepart = Quaternion.LookRotation(devant.normalized, Vector3.up);
        transform.SetPositionAndRotation(new Vector3(place.x, y, place.z), capDepart);
        if (modele != null) modele.SetLocalPositionAndRotation(placeDuModele, rotationDuModele);
        bassin.SetPositionAndRotation(place, rotation);
        Moteur.ChangerHauteur(Moteur.Reglages.hauteurAccroupi);
        Physics.SyncTransforms();
        capsule.enabled = true;
        Moteur.Arreter();
        Squelette.Animator.enabled = true;
        cheminFait = Vector3.zero;
        return normale;
    }

    /// <summary>Il se relève. blesse : en s'aidant d'un genou, une jambe raide. Faux s'il n'est pas à terre.</summary>
    public bool SeRelever(bool blesse = false)
    {
        if (Actuelle != Phase.Effondre || EnChute || SousUneVoiture()) return false;
        (EnDeuxFois, AllureDuReleve, etapeDuReleve) = (false, 1f, 0);
        VaSeRelever?.Invoke();
        bool mur = Allonge && PoseAuSol == Geste.ChuteMur;
        if (mur) { ReleverLeLongDuMur(); return true; }
        Vector3 decalage = Vector3.zero;
        if (!Allonge && PlacePourSAllonger(0.9f, 1.1f, out decalage) && SeDegager(decalage)) return false;
        Vector3 normale = RejoindreLeCorps();
        Decaler(decalage);
        Etats.Terminer(auSol);
        Allonge = false;
        Animation.VitesseDuGeste = 1f;
        Actuelle = Phase.SeReleve;
        bool lent = blesse && !DepuisLeDos && Animation.Catalogue.De(Geste.ReleverBlesse) != null;
        var geste = lent ? Geste.ReleverBlesse : DepuisLeDos ? Geste.ReleverDos : Geste.ReleverVentre;
        var m = Animation.Catalogue.De(geste)?.mesures;
        float duree = lent ? m.duree * Mathf.Clamp(Lenteur * 0.75f, 0.8f, 1.4f) : (DepuisLeDos ? dureeDuReleve.y : dureeDuReleve.x) * Lenteur;
        duree /= AllureDuReleve;
        seRelever.Duree = EnDeuxFois ? duree * 1.9f : duree;
        vitesseDuReleve = m != null ? m.duree / duree : 1f;
        seRelever.IK = new Poids(0f, 0.5f, 1f, 0f);
        if (m == null || !Etats.Demander(seRelever)) { Actuelle = Phase.Debout; Releve?.Invoke(); return true; }
        Moteur.AvancerAuSol(Vector3.zero);
        Animation.MelangerDepuisLaPose(raccord, true, normale);
        Animation.InclinerAvecLeSol(1f);
        Animation.Jouer(geste, raccord, m.duree / duree);
        return true;
    }

    // En deux fois : il retombe à mi-chemin, souffle, et recommence
    private int etapeDuReleve;
    private float vitesseDuReleve, pauseDuReleve;
    private void SeReprendre(float part)
    {
        if (etapeDuReleve == 0 && part > 0.54f) { etapeDuReleve = 1; Animation.VitesseDuGeste = -0.75f * vitesseDuReleve; }
        else if (etapeDuReleve == 1 && part < 0.3f) { etapeDuReleve = 2; Animation.VitesseDuGeste = 0f; pauseDuReleve = Time.time + 0.5f; }
        else if (etapeDuReleve == 2 && Time.time > pauseDuReleve) { etapeDuReleve = 3; Animation.VitesseDuGeste = vitesseDuReleve; }
    }

    // Assis contre un mur : il remonte le long du mur, le même geste à l'envers
    private bool aLEnvers;
    private void ReleverLeLongDuMur()
    {
        Etats.Terminer(auSol);
        Allonge = false;
        Actuelle = Phase.SeReleve;
        DepuisLeDos = true;
        var m = Animation.Catalogue.De(Geste.ChuteMur).mesures;
        capDepart = transform.rotation;
        cheminFait = m.Chemin(m.duree);
        seRelever.Duree = 1.7f * Lenteur;
        seRelever.IK = new Poids(0f, 0.5f, 1f, 0f);
        if (!Etats.Demander(seRelever)) { Actuelle = Phase.Debout; Releve?.Invoke(); return; }
        aLEnvers = true;
        Animation.VitesseDuGeste = -m.duree / seRelever.Duree;
        Animation.TempsDuGeste = m.duree - 0.01f;
    }

    private void Update()
    {
        if (seRelever != null && seRelever.EnCours) AvancerLeReleve();
        if (Actuelle == Phase.Effondre) VivreAuSol();
        if (Time.time >= prochaineMesure) Mesurer();
    }

    private void AvancerLeReleve()
    {
        var m = Animation.MesuresDuGeste;
        float t = Animation.TempsDuGeste, part = m != null ? Mathf.Clamp01(t / m.duree) : 1f;
        if (aLEnvers) part = 1f - part;
        else if (EnDeuxFois) SeReprendre(part);
        if (m != null)
        {
            Vector3 chemin = m.Chemin(t);
            Moteur.AvancerAuSol(capDepart * (chemin - cheminFait));
            cheminFait = chemin;
            transform.rotation = capDepart * Quaternion.Euler(0f, m.Cap(t), 0f);
        }
        // Couché, tout le corps suit la pente ; debout, ce sont les pieds qui s'y adaptent
        float debout = Mathf.InverseLerp(0.3f, 0.7f, part);
        Animation.InclinerAvecLeSol(1f - debout);
        seRelever.IK = new Poids(debout, 0.5f, 1f, 0f);
        Mains.AppuyerAuSol();
        Doux.Suivre(1f - Mathf.InverseLerp(0.8f, 0.98f, part));
        float h = Mathf.Clamp(Squelette.Tete.position.y + 0.18f - transform.position.y, Moteur.Reglages.hauteurAccroupi, Moteur.Reglages.hauteurDebout);
        if (h > Moteur.Hauteur && Moteur.PlaceLibre(h)) Moteur.ChangerHauteur(h);
        if (part >= 0.999f) Etats.Terminer(seRelever);
    }

    private void FinDuReleve(bool interrompu)
    {
        aLEnvers = false;
        Animation.VitesseDuGeste = 1f;
        Mains.ToutLacher();
        if (Actuelle != Phase.SeReleve) return; // retombé
        Actuelle = Phase.Debout;
        Animation.FinirLeGeste(0.3f);
        Regard.YawVoulu = transform.eulerAngles.y;
        Releve?.Invoke();
    }

    /// <summary>Debout tout de suite, sans geste (essais, réapparition).</summary>
    public void RemettreDebout()
    {
        if (Ragdoll != null && Ragdoll.IsValid) Ragdoll.DisableRagdoll();
        physiques.Remove(this);
        Allonge = EnChute = false;
        Animation.VitesseDuGeste = 1f;
        (NomAuSol, PrioriteAuSol) = ("À terre", Priorites.CorpsEffondre);
        if (modele != null) modele.SetLocalPositionAndRotation(placeDuModele, rotationDuModele);
        Actuelle = Phase.Debout;
        Etats.ToutArreter();
        Squelette.Animator.enabled = true;
        Moteur.ChangerHauteur(Moteur.Reglages.hauteurDebout);
        capsule.enabled = true;
        Moteur.Arreter();
        Animation.FinirLeGeste(0.05f);
        Regard.YawVoulu = transform.eulerAngles.y;
    }

    // ------------------------------------------------------------------
    // Niveau de détail
    // ------------------------------------------------------------------

    private void Mesurer()
    {
        prochaineMesure = Time.time + 0.5f;
        var oeil = OeilDuJoueur.Camera;
        bool pres = oeil == null || (oeil.transform.position - transform.position).sqrMagnitude < distanceIK * distanceIK * (proche ? 1.2f : 1f);
        if (pres == proche) return;
        proche = pres;
        foreach (var d in details) if (d != null) d.enabled = pres;
        // Loin et hors de l'écran, les os ne sont plus recalculés
        Squelette.Animator.cullingMode = pres ? AnimatorCullingMode.AlwaysAnimate : AnimatorCullingMode.CullUpdateTransforms;
    }

    /// <summary>Assez près de la caméra pour que l'IK soit calculée.</summary>
    public bool Proche => proche;

    // Le modèle reste collé à la capsule
    private void LateUpdate()
    {
        if (modele != null && (Actuelle != Phase.Effondre || Allonge || EnChute)) modele.SetLocalPositionAndRotation(placeDuModele, rotationDuModele);
    }

    // ------------------------------------------------------------------
    // Outils
    // ------------------------------------------------------------------

    /// <summary>Le sol sous ce point, sans compter les personnages.</summary>
    public bool Sol(Vector3 point, out float y, out Vector3 normale)
    {
        (y, normale) = (point.y, Vector3.up);
        int n = Physics.RaycastNonAlloc(point + Vector3.up * 0.3f, Vector3.down, touches, 5f, ~0, QueryTriggerInteraction.Ignore);
        float mieux = float.PositiveInfinity;
        for (int i = 0; i < n; i++)
        {
            var t = touches[i];
            if (t.distance >= mieux || t.collider.GetComponentInParent<HumanoidRagdoll>() != null) continue;
            (mieux, y, normale) = (t.distance, t.point.y, t.normal.y > 0.7f ? t.normal : Vector3.up);
        }
        return mieux < float.PositiveInfinity;
    }

    private static Vector3 Plat(Vector3 v) => new Vector3(v.x, 0f, v.z);
}
