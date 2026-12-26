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

    /// <summary>Il vient de tomber. / Il est de nouveau debout.</summary>
    public event Action Tombe, Releve;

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
        vitesse = Mathf.Min(vitesse, VitesseMaximum);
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
        if (!Ragdoll.IsValid || Actuelle == Phase.Effondre && !Allonge) return false;
        bool deja = Actuelle == Phase.Effondre;
        Vector3 marche = Allonge ? Vector3.zero : Moteur.Vitesse;
        Allonge = false;
        Actuelle = Phase.Effondre; // avant de demander : un relevé en cours est interrompu et sait qu'il est retombé
        auSolDepuis = Time.time;
        reposDepuis = -1f;
        if (!deja) { auSol = Terre(NomAuSol, PrioriteAuSol); Etats.Demander(auSol); }
        Mains.ToutLacher();
        Moteur.Arreter();
        capsule.enabled = false;
        Ragdoll.EnableRagdoll(vitesse, bas, haut, marche);
        Ragdoll.Muscles(muscles, conscient);
        physiques.Remove(this);
        physiques.Add(this);
        if (!deja) Tombe?.Invoke();
        return true;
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
    public bool AuRepos => Actuelle == Phase.Effondre && (Allonge || reposDepuis >= 0f && Time.time - reposDepuis > 0.3f || TempsAuSol > 6f);

    // ------------------------------------------------------------------
    // Pas plus de 8 corps physiques
    // ------------------------------------------------------------------

    /// <summary>Nombre de corps qui peuvent utiliser la physique en même temps. Au-delà, les plus anciens se figent dès qu'ils ne bougent plus.</summary>
    public const int CorpsPhysiquesMaximum = 8;
    private static readonly System.Collections.Generic.List<CorpsPNJ> physiques = new System.Collections.Generic.List<CorpsPNJ>();
    public static int NombreDeCorpsPhysiques => physiques.Count;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void OublierLesCorps() => physiques.Clear();

    private void OnDestroy() => physiques.Remove(this);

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
        if (Actuelle != Phase.Effondre || Animation.Catalogue.De(pose) == null || !Allonge && SousUneVoiture()) return false;
        if (Allonge && pose == PoseAuSol) return true;
        bool ventre = pose is Geste.SolVentre or Geste.SolCote or Geste.Ramper;
        Vector3 normale;
        if (!Allonge) normale = RejoindreLeCorps(ventre);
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
            bool assis = PoseAuSol is Geste.SolAssis or Geste.RamperAssis;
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
        if (Actuelle != Phase.Effondre || SousUneVoiture()) return false;
        Vector3 normale = RejoindreLeCorps();
        Etats.Terminer(auSol);
        Allonge = false;
        Animation.VitesseDuGeste = 1f;
        Actuelle = Phase.SeReleve;
        bool lent = blesse && !DepuisLeDos && Animation.Catalogue.De(Geste.ReleverBlesse) != null;
        var geste = lent ? Geste.ReleverBlesse : DepuisLeDos ? Geste.ReleverDos : Geste.ReleverVentre;
        var m = Animation.Catalogue.De(geste)?.mesures;
        float duree = lent ? m.duree * Mathf.Clamp(Lenteur * 0.75f, 0.8f, 1.4f) : (DepuisLeDos ? dureeDuReleve.y : dureeDuReleve.x) * Lenteur;
        seRelever.Duree = duree;
        seRelever.IK = new Poids(0f, 0.5f, 1f, 0f);
        if (m == null || !Etats.Demander(seRelever)) { Actuelle = Phase.Debout; Releve?.Invoke(); return true; }
        Moteur.AvancerAuSol(Vector3.zero);
        Animation.MelangerDepuisLaPose(raccord, true, normale);
        Animation.InclinerAvecLeSol(1f);
        Animation.Jouer(geste, raccord, m.duree / duree);
        return true;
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
        Allonge = false;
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
        var oeil = Camera.main;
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
        if (modele != null && (Actuelle != Phase.Effondre || Allonge)) modele.SetLocalPositionAndRotation(placeDuModele, rotationDuModele);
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
