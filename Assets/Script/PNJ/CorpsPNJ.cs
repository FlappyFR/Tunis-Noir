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
        details = new Behaviour[] { foulee, prevision, Pieds, Regard, pivot, Mains, souffle, yeux };

        var rien = new Poids(0f, 0f, 0f, 0f);
        auSol = new Etat("À terre", Priorites.CorpsEffondre) { PiloteLeCorps = true, PrendLeHaut = true, IK = rien };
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
        vitesse = Mathf.Min(vitesse, VitesseMaximum);
        direction.y = 0f;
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
        if (!Ragdoll.IsValid || Actuelle == Phase.Effondre) return false;
        Vector3 marche = Moteur.Vitesse;
        Actuelle = Phase.Effondre; // avant de demander : un relevé en cours est interrompu et sait qu'il est retombé
        Etats.Demander(auSol);
        Mains.ToutLacher();
        Moteur.Arreter();
        capsule.enabled = false;
        Ragdoll.EnableRagdoll(vitesse, bas, haut, marche);
        Ragdoll.Muscles(muscles, conscient);
        Tombe?.Invoke();
        return true;
    }

    /// <summary>L'objet rejoint le corps couché, sans que rien ne bouge à l'écran. Le corps n'est plus physique.</summary>
    public Vector3 RejoindreLeCorps()
    {
        Transform bassin = Ragdoll.Hips;
        DepuisLeDos = Ragdoll.IsFaceUp;
        // Sur le dos, il se relève face à ses pieds ; sur le ventre, face à sa tête
        Vector3 versLesPieds = Plat(bassin.position - Ragdoll.Head.position), devant = DepuisLeDos ? versLesPieds : -versLesPieds;
        if (devant.sqrMagnitude < 0.0001f) devant = Plat(transform.forward);
        if (devant.sqrMagnitude < 0.0001f) devant = Vector3.forward;
        Vector3 place = bassin.position;
        float y = Sol(place, out float sol, out Vector3 normale) ? sol : place.y - 0.1f;
        Ragdoll.DisableRagdoll();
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

    /// <summary>Il se relève. Faux s'il n'est pas à terre.</summary>
    public bool SeRelever()
    {
        if (Actuelle != Phase.Effondre) return false;
        Vector3 normale = RejoindreLeCorps();
        Etats.Terminer(auSol);
        Actuelle = Phase.SeReleve;
        var geste = DepuisLeDos ? Geste.ReleverDos : Geste.ReleverVentre;
        var m = Animation.Catalogue.De(geste)?.mesures;
        float duree = (DepuisLeDos ? dureeDuReleve.y : dureeDuReleve.x) * Lenteur;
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
        if (modele != null && Actuelle != Phase.Effondre) modele.SetLocalPositionAndRotation(placeDuModele, rotationDuModele);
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
