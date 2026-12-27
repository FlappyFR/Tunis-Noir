using UnityEngine;

/// <summary>
/// Le corps du personnage quand il tient une arme : bras, mains, doigts, buste, regard et jambes.
/// Affichage seulement : les temps et les règles viennent de PostureTir, ArmeAFeu et InventaireArmes.
///
/// Se pose par-dessus les animations de marche et de course (pas besoin d'animations de tir) :
///  - au repos, l'arme pend au bout du bras et suit l'animation ;
///  - au jugé, elle est tenue d'une main à la hanche ; en visée, à deux mains devant les yeux ;
///  - recharge, déblocage, ranger et sortir : la main gauche ou droite va vraiment chercher ce qu'il faut.
///
/// Le modèle doit être Humanoid et en pose « en T » dans son prefab (c'est le cas des modèles Mixamo).
/// </summary>
[DefaultExecutionOrder(100)] // après l'animation, la caméra et le contrôleur
[DisallowMultipleComponent]
public class TenueArme : MonoBehaviour
{
    [Header("Place de la poignée, en mètres (droite, haut, avant)")]
    [Tooltip("En visée, depuis le milieu des épaules.")]
    [SerializeField] private Vector3 placeEnVisee = new Vector3(0.03f, 0.165f, 0.46f);
    [Tooltip("Au jugé, depuis le bassin.")]
    [SerializeField] private Vector3 placeAuJuge = new Vector3(0.19f, 0.13f, 0.27f);
    [Tooltip("Pendant une recharge, depuis le milieu des épaules.")]
    [SerializeField] private Vector3 placeRecharge = new Vector3(0.07f, -0.07f, 0.33f);
    [Tooltip("Étui, sur la hanche droite, depuis le bassin.")]
    [SerializeField] private Vector3 placeEtui = new Vector3(0.19f, 0.04f, -0.03f);
    [Tooltip("Chargeurs de réserve, sur la hanche gauche, depuis le bassin.")]
    [SerializeField] private Vector3 placeChargeurs = new Vector3(-0.18f, 0.03f, 0.06f);

    [Header("Mur trop près")]
    [Tooltip("Arme redressée contre le corps, depuis le milieu des épaules.")]
    [SerializeField] private Vector3 placeRepliee = new Vector3(0.12f, -0.12f, 0.2f);
    [Tooltip("Rotation du canon quand l'arme est redressée (x négatif = vers le haut).")]
    [SerializeField] private Vector3 rotationRepliee = new Vector3(-72f, -8f, 0f);
    [Tooltip("Un mur à moins de cette distance devant les épaules fait redresser l'arme, en mètres.")]
    [SerializeField] private float distanceDuMur = 0.6f;

    [Header("Main droite")]
    [Tooltip("Centre de la paume, depuis le poignet (côté paume, vers le pouce, vers les doigts), en mètres.")]
    [SerializeField] private Vector3 paume = new Vector3(0.0195f, -0.009f, 0.077f);
    [Tooltip("Rotation de l'arme par rapport à la main, en degrés.")]
    [SerializeField] private Vector3 rotationArme = new Vector3(-14f, 0f, 0f);

    [Header("Main gauche, en soutien")]
    [Tooltip("Centre de la paume gauche, depuis la poignée, en mètres.")]
    [SerializeField] private Vector3 placeSoutien = new Vector3(-0.030f, -0.022f, 0.012f);
    [Tooltip("Direction des doigts de la main gauche, dans le repère de l'arme.")]
    [SerializeField] private Vector3 doigtsSoutien = new Vector3(0.30f, -0.50f, 0.80f);

    [Header("Vie")]
    [Tooltip("Tremblement naturel de l'arme levée, en degrés. Visuel seulement : n'influence pas les balles.")]
    [Range(0f, 2f)] [SerializeField] private float tremblement = 0.35f;
    [Tooltip("Force visuelle du recul dans les bras.")]
    [Range(0f, 2f)] [SerializeField] private float forceDuRecul = 1f;

    private class Doigt
    {
        public Transform[] os = new Transform[3];
        public Quaternion[] repos = new Quaternion[3];
        public Vector3[] axe = new Vector3[3];      // axe de flexion, dans le repère de l'os
        public Vector3 axeOpposition;               // pouce : pour passer devant la paume
    }

    private class Bras
    {
        public Transform epaule, coude, main;
        public Quaternion repere;                   // du repère de l'os de la main à : avant = doigts, haut = pouce
        public Quaternion mainAuRepos;              // rotation de la main par rapport à l'avant-bras, en pose T
        public Vector3 axeAvantBras;                // direction de l'avant-bras, dans son propre repère
        public readonly Doigt[] doigts = new Doigt[5]; // pouce, index, majeur, annulaire, auriculaire
    }

    private struct Pose
    {
        public Vector3 position;
        public Quaternion rotation;
        public Pose(Vector3 p, Quaternion r) { position = p; rotation = r; }
        public static Pose Melange(in Pose a, in Pose b, float t) =>
            new Pose(Vector3.Lerp(a.position, b.position, t), Quaternion.Slerp(a.rotation, b.rotation, t));
    }

    // Flexion des phalanges : pouce, index, majeur, annulaire, auriculaire (trois valeurs chacun) ; puis opposition du pouce
    private static readonly float[] PriseDroite = { 4f, 14f, 10f,  30f, 38f, 18f,  62f, 76f, 36f,  63f, 76f, 34f,  62f, 72f, 32f,  26f };
    private static readonly float[] PriseSoutien = { 6f, 14f, 8f,  52f, 58f, 28f,  56f, 62f, 32f,  58f, 64f, 34f,  58f, 64f, 34f,  12f };
    private static readonly float[] PriseChargeur = { 18f, 22f, 12f,  14f, 20f, 10f,  40f, 48f, 26f,  46f, 54f, 30f,  50f, 56f, 32f,  34f };
    private static readonly float[] PriseCulasse = { 24f, 28f, 16f,  52f, 44f, 22f,  54f, 46f, 24f,  56f, 48f, 24f,  58f, 48f, 24f,  30f };

    private bool prepare, valide;
    private Animator animator;
    private Transform bassin, tete, mainDroite;
    private Transform[] colonne;
    private Quaternion teteVersAvant;                // repère de l'os de la tête → « regarde devant »
    private Bras droit, gauche;

    private ThirdPersonController personnage;
    private PlayerVehicleInteraction vehicules;
    private IPorteurArme inventaire;
    private AnimationCorps allures;
    private ArmeAFeu arme;
    private PostureTir posture;

    private float niveau, visee, recharge, etui, prise, soutien, regardArme;
    private BloomEtRecul bloom;
    private float coup, coupVoulu, vitesseCoup, coupLateral, angleJambes, vitesseJambes;
    private float etape;                              // avancement de la recharge à l'image précédente
    private Vector3 epaulesLissees, bassinLisse;
    private bool lissageInitialise;
    private ModeleArme modele, modeleEnRecharge;
    private readonly float[] flexionsGauche = new float[16];

    /// <summary>0 = l'arme vise, 1 = redressée contre le corps parce qu'un mur est trop près.</summary>
    public float Repli { get; private set; }
    /// <summary>Vrai : un autre script place l'arme (à couvert), pas de repli automatique.</summary>
    public bool SansRepli { get; set; }
    private MoteurDeplacement moteur;

    // L'arme ne traverse pas un mur : à moins de 60 cm, elle se redresse contre la poitrine
    private void Replier(Vector3 epaules, Vector3 vers, float dt)
    {
        bool trop = false;
        if (!SansRepli && posture.Niveau > 0f && (moteur != null || TryGetComponent(out moteur)))
        {
            // Déjà repliée : il faut un peu plus de place pour la ressortir, sinon elle hésiterait
            float portee = distanceDuMur + (Repli > 0f ? 0.07f : 0f);
            // Droit devant le corps aussi : tout près d'un mur, la caméra vise un point très de côté
            Vector3 devant = buste * Vector3.forward;
            trop = moteur.Rayon(epaules, vers, portee, out _) || moteur.Rayon(epaules + Vector3.down * 0.12f, vers, portee, out _) || moteur.Rayon(epaules, devant, portee, out _);
        }
        Repli = Mathf.MoveTowards(Repli, trop ? 1f : 0f, dt / 0.18f);
        arme.Repliee = Repli > 0.25f;
    }

    /// <summary>1 = la main gauche est prise ailleurs (téléphone) : elle ne vient pas soutenir l'arme.</summary>
    public float SoutienRetenu { get; set; }

    private Pose imposee;
    private float poidsImpose;
    /// <summary>Un autre script place l'arme pour cette image (à couvert) : position de la poignée, direction du canon, poids de 0 à 1.</summary>
    public void Imposer(Vector3 poignee, Quaternion canon, float poids) => (imposee, poidsImpose) = (new Pose(poignee, canon), Mathf.Clamp01(poids));

    // Le bras droit est blessé : l'arme passe dans la main gauche. « droit » est toujours le bras qui tient l'arme.
    private bool gaucher;
    private void ChangerDeMain()
    {
        gaucher = !gaucher;
        AbandonnerLaRecharge();
        (droit, gauche) = (gauche, droit);
        if (droit != null) mainDroite = droit.main;
        lissageInitialise = false;
    }

    private Vector3 Miroir(Vector3 v) => gaucher ? new Vector3(-v.x, v.y, v.z) : v;
    private Quaternion Miroir(Quaternion q) => gaucher ? new Quaternion(q.x, -q.y, -q.z, q.w) : q;

    /// <summary>Os de la main qui tient l'arme (ou le personnage lui-même si le modèle n'est pas Humanoid).</summary>
    public Transform MainDroite { get { Preparer(); return mainDroite; } }

    private void Awake() => Preparer();

    private void Start()
    {
        inventaire = GetComponent<IPorteurArme>();
        allures = GetComponent<AnimationCorps>();
        arme = GetComponent<ArmeAFeu>();
        posture = GetComponent<PostureTir>();
        bloom = GetComponent<BloomEtRecul>();
        personnage = GetComponent<ThirdPersonController>();
        vehicules = GetComponent<PlayerVehicleInteraction>();
        if (arme != null) arme.Tir += SurTir;
    }

    private void OnDestroy() { if (arme != null) arme.Tir -= SurTir; }

    private void SurTir(ArmeAFeu.TirEffectue tir)
    {
        coupVoulu = Mathf.Min(2.4f, coupVoulu + 1.9f);
        // Les bras partent du même côté que la visée
        float cote = bloom != null && bloom.DernierCoup.x > 0f ? Mathf.Clamp(bloom.DernierCoup.y / bloom.DernierCoup.x * 1.8f, -1.2f, 1.2f) : 0f;
        coupLateral = Mathf.Lerp(coupLateral, cote, 0.7f);
    }

    // ------------------------------------------------------------------
    // Préparation : mesures prises une fois, en pose T
    // ------------------------------------------------------------------

    private void Preparer()
    {
        if (prepare) return;
        prepare = true;
        mainDroite = transform;
        animator = TryGetComponent<ThirdPersonController>(out var perso) && perso.Animator != null ? perso.Animator : GetComponentInChildren<Animator>();
        if (animator == null || !animator.isHuman)
        {
            Debug.LogWarning("TenueArme : le modèle doit être Humanoid. L'arme suivra le personnage sans que ses bras bougent.", this);
            return;
        }

        Transform Os(HumanBodyBones b) => animator.GetBoneTransform(b);
        bassin = Os(HumanBodyBones.Hips);
        tete = Os(HumanBodyBones.Head);
        var liste = new System.Collections.Generic.List<Transform>();
        foreach (var b in new[] { HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest })
            if (Os(b) != null) liste.Add(Os(b));
        colonne = liste.ToArray();
        droit = PreparerLeBras(true);
        gauche = PreparerLeBras(false);
        valide = bassin != null && tete != null && colonne.Length > 0 && droit != null && gauche != null;
        if (droit != null) mainDroite = droit.main;
        if (!valide)
        {
            Debug.LogWarning("TenueArme : il manque des os (bras ou colonne) dans l'avatar.", this);
            return;
        }
        teteVersAvant = Quaternion.Inverse(tete.rotation) * animator.transform.rotation;
    }

    private Bras PreparerLeBras(bool droite)
    {
        Transform Os(HumanBodyBones g, HumanBodyBones d) => animator.GetBoneTransform(droite ? d : g);
        var b = new Bras
        {
            epaule = Os(HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm),
            coude = Os(HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm),
            main = Os(HumanBodyBones.LeftHand, HumanBodyBones.RightHand),
        };
        if (b.epaule == null || b.coude == null || b.main == null) return null;

        // En pose T : paumes vers le bas, pouces vers l'avant
        Transform racine = animator.transform;
        var majeur = Os(HumanBodyBones.LeftMiddleProximal, HumanBodyBones.RightMiddleProximal);
        Vector3 versLesDoigts = ((majeur != null ? majeur.position : b.main.position + (b.main.position - b.coude.position)) - b.main.position).normalized;
        Vector3 pouce = Vector3.ProjectOnPlane(racine.forward, versLesDoigts).normalized, versLaPaume = -racine.up;
        b.repere = Quaternion.Inverse(b.main.rotation) * Quaternion.LookRotation(versLesDoigts, pouce);
        b.mainAuRepos = Quaternion.Inverse(b.coude.rotation) * b.main.rotation;
        b.axeAvantBras = Quaternion.Inverse(b.coude.rotation) * (b.main.position - b.coude.position).normalized;

        Vector3 flexion = Vector3.Cross(versLesDoigts, versLaPaume).normalized;
        for (int i = 0; i < 5; i++)
        {
            var doigt = new Doigt();
            int premier = (int)(droite ? HumanBodyBones.RightThumbProximal : HumanBodyBones.LeftThumbProximal) + i * 3;
            for (int j = 0; j < 3; j++)
            {
                var os = animator.GetBoneTransform((HumanBodyBones)(premier + j));
                doigt.os[j] = os;
                if (os == null) continue;
                doigt.repos[j] = os.localRotation;
                Vector3 axe = flexion;
                if (i == 0)
                {
                    // Le pouce plie vers la paume autour de son propre axe
                    var suite = j < 2 ? animator.GetBoneTransform((HumanBodyBones)(premier + j + 1)) : null;
                    Vector3 direction = suite != null ? (suite.position - os.position).normalized : (os.position - doigt.os[j - 1].position).normalized;
                    axe = Vector3.Cross(direction, versLesDoigts * 0.4f - pouce).normalized;
                    if (axe.sqrMagnitude < 0.5f) axe = flexion;
                }
                doigt.axe[j] = Quaternion.Inverse(os.rotation) * axe;
                if (i == 0 && j == 0) doigt.axeOpposition = Quaternion.Inverse(os.rotation) * (droite ? versLesDoigts : -versLesDoigts);
            }
            b.doigts[i] = doigt;
        }
        return b;
    }

    // ------------------------------------------------------------------
    // Chaque image
    // ------------------------------------------------------------------

    private void LateUpdate() => Poser(Time.deltaTime);

    private void Poser(float dt)
    {
        if (inventaire == null) return;
        if (inventaire.MainGauche != gaucher) ChangerDeMain();
        var portee = inventaire.EnMain ?? inventaire.EnMouvement;
        ModeleArme actuel = portee?.Modele;
        if (actuel != modele)
        {
            AbandonnerLaRecharge();
            modele = actuel;
        }
        bool visible = modele != null && modele.gameObject.activeInHierarchy;

        if (vehicules != null && vehicules.IsInVehicle) { ToutRelacher(); return; }
        if (!valide)
        {
            if (visible) modele.transform.SetPositionAndRotation(transform.TransformPoint(0.2f, 1.1f, 0.4f), transform.rotation);
            return;
        }

        prise = Mathf.MoveTowards(prise, visible ? 1f : 0f, dt / 0.12f);
        if (!animator.isActiveAndEnabled || !inventaire.MaitreDeSesGestes)
        {
            // Renversé (ragdoll) : la main garde l'arme, le reste du corps est à la physique
            ToutRelacher();
            Plier(droit, PriseDroite, prise, 0f);
            if (visible) ArmeDansLaMain();
            return;
        }

        AvancerLesPoids(dt);
        if (niveau <= 0f) { Repli = 0f; arme.Repliee = false; }
        if (allures == null) allures = GetComponent<AnimationCorps>();
        if (allures == null || !allures.isActiveAndEnabled) Jambes(dt); // sinon AnimationCorps a déjà tourné les jambes

        // Repère du corps : celui du personnage (stable), pas celui de l'animation
        // À l'arrêt, le torse peut être tourné vers la cible sans que les pieds bougent (Regard)
        if (regardCorps == null) TryGetComponent(out regardCorps);
        Quaternion corps = buste = regardCorps != null && regardCorps.isActiveAndEnabled ? regardCorps.Buste : transform.rotation;
        Vector3 pointVise = arme.AUneArme ? arme.PointVise : transform.position + transform.forward * 20f + Vector3.up * 1.4f;
        float w = 1f - (1f - niveau) * (1f - niveau); // l'arme monte vite puis se cale
        float v = Mathf.SmoothStep(0f, 1f, visee);
        float place = visible ? poidsImpose : 0f;
        poidsImpose = 0f;
        float haut = Mathf.Max(w, recharge, place);

        // Buste penché vers la cible (surtout en visée)
        Vector3 regard = arme.Regard != null ? arme.Regard.forward : transform.forward;
        float inclinaison = Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(regard.y, -1f, 1f)) * Mathf.Rad2Deg, -50f, 50f);
        float part = inclinaison * w * (1f - recharge) * Mathf.Lerp(0.2f, 0.6f, v) / colonne.Length;
        if (Mathf.Abs(part) > 0.01f)
            foreach (var os in colonne) os.rotation = Quaternion.AngleAxis(part, corps * Vector3.right) * os.rotation;

        // Points d'attache lissés : gardent un peu du balancement de la marche, sans ses secousses
        Vector3 origine = transform.position;
        Quaternion inverse = Quaternion.Inverse(corps);
        Vector3 epaules = inverse * ((droit.epaule.position + gauche.epaule.position) * 0.5f - origine);
        Vector3 hanche = inverse * (bassin.position - origine);
        float k = lissageInitialise ? 1f - Mathf.Exp(-16f * dt) : 1f;
        lissageInitialise = true;
        epaulesLissees = Vector3.Lerp(epaulesLissees, epaules, k);
        bassinLisse = Vector3.Lerp(bassinLisse, hanche, k);
        Vector3 ancreEpaules = origine + corps * epaulesLissees, ancreBassin = origine + corps * bassinLisse;

        // Tête tournée vers le point visé
        if (regardArme > 0.001f) Regarder(pointVise, regardArme * Mathf.Lerp(0.55f, 0.85f, v));

        // --- Main droite ---
        Quaternion correction = Miroir(Quaternion.Euler(rotationArme) * (modele != null ? modele.RotationDansLaMain : Quaternion.identity));
        Vector3 decalPaume = Miroir(new Vector3(-paume.x, paume.y, paume.z)); // la paume droite regarde vers la gauche de l'arme
        Quaternion repereMain = droit.main.rotation * droit.repere;
        // Pose de l'arme : position de la POIGNÉE, rotation du canon
        var auRepos = new Pose(droit.main.position + repereMain * decalPaume, repereMain * correction);

        if (haut > 0.0001f || etui > 0.0001f)
        {
            Pose cible = auRepos;
            if (w > 0f)
            {
                var juge = PoseVers(ancreBassin + corps * Miroir(placeAuJuge), pointVise, 75f);
                Quaternion axe = Quaternion.LookRotation(DirectionBornee(pointVise - ancreEpaules, 80f), Vector3.up);
                var enVisee = PoseVers(ancreEpaules + axe * Miroir(placeEnVisee), pointVise, 80f);
                var tenue = Pose.Melange(juge, enVisee, v);
                Replier(ancreEpaules, axe * Vector3.forward, dt);
                if (Repli > 0f) tenue = Pose.Melange(tenue, new Pose(ancreEpaules + corps * Miroir(placeRepliee), corps * Miroir(Quaternion.Euler(rotationRepliee))), Mathf.SmoothStep(0f, 1f, Repli));
                cible = Pose.Melange(auRepos, tenue, w);
                Vivre(ref cible, w, v);
            }
            if (place > 0f) cible = Pose.Melange(cible, imposee, place);
            if (recharge > 0f)
            {
                // Arme ramenée devant la poitrine, chargeur tourné vers la main gauche
                float r = Mathf.SmoothStep(0f, 1f, recharge);
                cible = Pose.Melange(cible, new Pose(ancreEpaules + corps * Miroir(placeRecharge), corps * Miroir(Quaternion.Euler(-16f, -14f, -20f))), r);
            }
            if (etui > 0f)
            {
                float e = Mathf.SmoothStep(0f, 1f, etui);
                cible = Pose.Melange(cible, new Pose(ancreBassin + corps * Miroir(placeEtui), corps * Quaternion.LookRotation(new Vector3(0f, -1f, -0.12f), Vector3.forward)), e);
            }

            Quaternion main = cible.rotation * Quaternion.Inverse(correction);
            Vector3 poignet = cible.position - main * decalPaume;
            float force = Mathf.Max(haut, etui);
            Vector3 coudeVoulu = droit.epaule.position + corps * Miroir(Vector3.Lerp(new Vector3(0.22f, -0.35f, -0.45f), new Vector3(0.32f, -0.55f, 0.05f), Mathf.Max(v * w, recharge)));
            Resoudre(droit, poignet, main * Quaternion.Inverse(droit.repere), Vector3.Lerp(droit.coude.position, coudeVoulu, force));
        }
        float index = w * (1f - recharge);
        Plier(droit, PriseDroite, prise, index);
        if (visible)
        {
            ArmeDansLaMain();
            modele.DetentePressee = Mathf.Clamp01(coup * 1.4f) * index;
        }

        // --- Main gauche ---
        MainGauche(ancreBassin, corps, v, w, visible, dt);
    }

    private void AvancerLesPoids(float dt)
    {
        // Un peu de souplesse quand la posture saute (arme rangée d'un coup), jamais de retard quand elle se lève
        niveau = Mathf.MoveTowards(niveau, posture.Niveau, dt / 0.12f);
        visee = niveau < 0.02f ? posture.ProgressionVisee : Mathf.MoveTowards(visee, posture.ProgressionVisee, dt / 0.08f);
        recharge = Mathf.MoveTowards(recharge, arme.Occupee ? 1f : 0f, dt / 0.2f);
        regardArme = Mathf.MoveTowards(regardArme, posture.Actuelle != Posture.AuRepos ? 1f : 0f, dt / 0.2f);
        soutien = Mathf.MoveTowards(soutien, posture.Niveau > 0f && visee > 0.3f && !arme.Occupee && !inventaire.UneSeuleMain && !gaucher ? 1f : 0f, dt / 0.13f);

        bool versLEtui = inventaire.Etape == InventaireArmes.EtapeChangement.Rangement ? inventaire.ProgressionEtape < 0.7f
                       : inventaire.Etape == InventaireArmes.EtapeChangement.Sortie && inventaire.ProgressionEtape < 0.42f;
        etui = Mathf.MoveTowards(etui, versLEtui ? 1f : 0f, dt / 0.2f);

        // Recul dans les bras : départ progressif mais rapide, puis ramené en douceur par les muscles
        coupVoulu = coupVoulu < 0.005f ? 0f : coupVoulu * Mathf.Exp(-13f * dt);
        if (dt > 0f) coup = Mathf.SmoothDamp(coup, coupVoulu, ref vitesseCoup, 0.045f, float.PositiveInfinity, dt);
        if (coupVoulu == 0f && coup < 0.002f) coup = vitesseCoup = 0f;
    }

    private void ToutRelacher()
    {
        AbandonnerLaRecharge();
        niveau = visee = recharge = etui = soutien = regardArme = coup = coupVoulu = vitesseCoup = angleJambes = vitesseJambes = 0f;
        lissageInitialise = false;
    }

    // ------------------------------------------------------------------
    // Jambes et tête
    // ------------------------------------------------------------------

    // Arme levée, le buste regarde la cible mais les jambes vont là où l'on marche (pas de glissade de côté)
    private void Jambes(float dt)
    {
        float voulu = 0f;
        Vector3 deplacement = inventaire.Direction;
        if (posture.Actuelle != Posture.AuRepos && inventaire.Vitesse > 0.3f && deplacement.sqrMagnitude > 0.01f)
        {
            voulu = Vector3.SignedAngle(transform.forward, deplacement, Vector3.up);
            if (Mathf.Abs(voulu) > 100f) voulu -= Mathf.Sign(voulu) * 180f; // à reculons : la marche est jouée à l'envers
            voulu = Mathf.Clamp(voulu, -55f, 55f);
        }
        angleJambes = Mathf.SmoothDamp(angleJambes, voulu, ref vitesseJambes, 0.1f, 1000f, Mathf.Max(dt, 0.0001f));
        if (Mathf.Abs(angleJambes) < 0.05f) return;
        bassin.rotation = Quaternion.AngleAxis(angleJambes, Vector3.up) * bassin.rotation;
        colonne[0].rotation = Quaternion.AngleAxis(-angleJambes, Vector3.up) * colonne[0].rotation;
    }

    private Regard regardCorps;
    private Quaternion buste = Quaternion.identity;

    private void Regarder(Vector3 point, float force)
    {
        Quaternion actuelle = tete.rotation * teteVersAvant;
        Vector3 direction = DirectionBornee(point - tete.position, 65f);
        Quaternion voulue = Quaternion.LookRotation(direction, Vector3.up);
        tete.rotation = Quaternion.Slerp(Quaternion.identity, voulue * Quaternion.Inverse(actuelle), force) * tete.rotation;
    }

    /// <summary>Direction limitée à un angle autour de l'avant du personnage (un bras ne vise pas dans le dos).</summary>
    private Vector3 DirectionBornee(Vector3 direction, float maximum)
    {
        // Point collé au personnage : on garde la direction du regard
        if (direction.sqrMagnitude < 0.36f) direction = arme != null && arme.Regard != null ? arme.Regard.forward : buste * Vector3.forward;
        direction.Normalize();
        Vector3 local = Quaternion.Inverse(buste) * direction;
        float cote = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, -maximum, maximum);
        float hauteur = Mathf.Clamp(Mathf.Asin(Mathf.Clamp(local.y, -1f, 1f)) * Mathf.Rad2Deg, -70f, 70f);
        return buste * (Quaternion.Euler(-hauteur, cote, 0f) * Vector3.forward);
    }

    private Pose PoseVers(Vector3 position, Vector3 point, float maximum) =>
        new Pose(position, Quaternion.LookRotation(DirectionBornee(point - position, maximum), Vector3.up));

    // Recul et légers mouvements d'une arme tenue par quelqu'un de vivant
    private void Vivre(ref Pose pose, float w, float v)
    {
        float t = Time.time, marche = Mathf.Clamp01(inventaire.Vitesse / 2f);
        float force = tremblement * w * Mathf.Lerp(2.2f, 1f, v) * (1f + marche);
        float x = (Mathf.PerlinNoise(t * 0.9f, 3.1f) - 0.5f) * 2f, y = (Mathf.PerlinNoise(7.7f, t * 0.8f) - 0.5f) * 2f;
        float recul = coup * forceDuRecul * w;
        Vector3 arriere = pose.rotation * Vector3.back;
        pose.position += arriere * (recul * Mathf.Lerp(0.030f, 0.022f, v)) + Vector3.up * (recul * 0.006f) + Vector3.up * (y * force * 0.003f);
        pose.rotation *= Quaternion.Euler(-recul * Mathf.Lerp(8.5f, 5f, v) + x * force, y * force + coupLateral * recul * 1.2f, coupLateral * recul * 1.5f);
    }

    // ------------------------------------------------------------------
    // Arme et main gauche
    // ------------------------------------------------------------------

    // L'arme est posée d'après la vraie position de la main : jamais de vide entre les deux
    private void ArmeDansLaMain()
    {
        Quaternion repere = droit.main.rotation * droit.repere;
        Quaternion rotation = repere * Miroir(Quaternion.Euler(rotationArme) * modele.RotationDansLaMain);
        Vector3 poignee = droit.main.position + repere * Miroir(new Vector3(-paume.x, paume.y, paume.z));
        Transform t = modele.transform;
        Vector3 local = Quaternion.Inverse(t.rotation) * (modele.Poignee.position - t.position);
        t.SetPositionAndRotation(poignee - rotation * (local - modele.DecalageDansLaMain), rotation);
    }

    /// <summary>Poignet et rotation de la main gauche pour que sa paume soit à cet endroit, doigts et pouce dans ces directions.</summary>
    private Pose PaumeGauche(Vector3 centre, Vector3 doigts, Vector3 pouce)
    {
        Quaternion repere = Quaternion.LookRotation(doigts, pouce); // à gauche, la paume regarde vers la « droite » du repère
        return new Pose(centre - repere * new Vector3(paume.x, 0f, paume.z), repere * Quaternion.Inverse(gauche.repere));
    }

    private void MainGauche(Vector3 ancreBassin, Quaternion corps, float v, float w, bool visible, float dt)
    {
        var animee = new Pose(gauche.main.position, gauche.main.rotation);
        Pose cible = animee;
        float force = 0f;
        System.Array.Clear(flexionsGauche, 0, flexionsGauche.Length);
        float flexion = 0f;

        if (visible)
        {
            Transform a = modele.transform;
            Vector3 poignee = modele.Poignee.position;
            Vector3 versDoigts = a.rotation * doigtsSoutien.normalized;
            Pose tenue = PaumeGauche(poignee + a.rotation * placeSoutien, versDoigts, Vector3.ProjectOnPlane(a.up, versDoigts));
            force = soutien * w * (1f - SoutienRetenu);
            cible = Pose.Melange(animee, tenue, Mathf.SmoothStep(0f, 1f, force));
            Ajouter(PriseSoutien, force);
            flexion = force;

            if (arme.Occupee && arme.Modele == modele)
            {
                AnimerLaManipulation(ref cible, ref force, ref flexion, animee, tenue, ancreBassin, corps);
                if (gaucher) force = flexion = 0f; // l'autre bras ne sert plus : tout se fait d'une main, contre lui
            }
            else AbandonnerLaRecharge();
        }
        else AbandonnerLaRecharge();

        if (force > 0.0001f)
        {
            Vector3 coude = gauche.epaule.position + corps * new Vector3(-0.32f, -0.5f, 0.05f);
            Resoudre(gauche, cible.position, cible.rotation, Vector3.Lerp(gauche.coude.position, coude, force));
            if (modeleEnRecharge != null && modeleEnRecharge.ChargeurRetire && etape >= 0.34f) ChargeurDansLaMain();
        }
        if (flexion > 0.001f) Plier(gauche, flexionsGauche, Mathf.Clamp01(flexion), 0f);
    }

    private void Ajouter(float[] pose, float poids)
    {
        for (int i = 0; i < flexionsGauche.Length; i++) flexionsGauche[i] = Mathf.Lerp(flexionsGauche[i], pose[i], poids);
    }

    // Point du chargeur que la main gauche tient, dans le repère de l'arme
    private Vector3 PriseDuChargeur => Quaternion.Inverse(modele.transform.rotation) * (modele.Poignee.position - modele.transform.position)
                                       + modele.SortieDuChargeur * 0.062f;

    private Pose MainSurLeChargeur(Vector3 position, Quaternion rotation)
    {
        // position / rotation : celles de l'arme quand le chargeur est en place. Doigts le long du chargeur, vers le haut.
        Vector3 axe = rotation * -modele.SortieDuChargeur;
        return PaumeGauche(position + rotation * (PriseDuChargeur + new Vector3(-0.014f, 0f, 0f)), axe, Vector3.ProjectOnPlane(rotation * Vector3.back, axe));
    }

    // Recharge et déblocage : la main gauche suit des étapes, en proportion de la durée calculée par ArmeAFeu
    private void AnimerLaManipulation(ref Pose cible, ref float force, ref float flexion, Pose animee, Pose tenue, Vector3 ancreBassin, Quaternion corps)
    {
        if (modeleEnRecharge != modele)
        {
            AbandonnerLaRecharge();
            modeleEnRecharge = modele;
        }
        float p = arme.Progression, avant = etape;
        etape = p;
        Transform a = modele.transform;
        Vector3 bouche = Quaternion.Inverse(a.rotation) * (modele.Bouche.position - a.position);
        Vector3 poignee = Quaternion.Inverse(a.rotation) * (modele.Poignee.position - a.position);

        // Main par-dessus l'arrière de la culasse, pouce vers le tireur
        Pose Culasse(float tiree) => PaumeGauche(a.position + a.rotation * new Vector3(0f, bouche.y + 0.022f, poignee.z - 0.008f - 0.036f * tiree),
                                                 a.rotation * new Vector3(1f, -0.25f, 0.1f), a.rotation * new Vector3(0f, 0f, -1f));

        Pose depart = Pose.Melange(animee, tenue, soutien * Mathf.Clamp01(posture.Niveau));
        if (arme.EnDeblocage)
        {
            // Culasse tirée en arrière, relâchée, puis une deuxième fois pour s'assurer qu'elle est libre
            float tiree = Mathf.Max(Etape(p, 0.30f, 0.42f) - Etape(p, 0.44f, 0.47f), Etape(p, 0.58f, 0.68f) - Etape(p, 0.70f, 0.73f));
            modele.CulasseTiree = tiree;
            // Le son contient l'aller et le retour de la culasse : il part un peu avant qu'elle soit relâchée
            if ((avant < 0.30f && p >= 0.30f) || (avant < 0.56f && p >= 0.56f)) modele.JouerDeblocage();
            Pose surCulasse = Culasse(Mathf.Max(Etape(p, 0.30f, 0.42f) * (1f - Etape(p, 0.47f, 0.56f)), Etape(p, 0.58f, 0.68f)));
            cible = Pose.Melange(Pose.Melange(depart, surCulasse, Etape(p, 0.03f, 0.26f)), tenue, Etape(p, 0.76f, 0.97f));
            Ajouter(PriseCulasse, 1f);
        }
        else
        {
            var chargeurs = new Pose(ancreBassin + corps * placeChargeurs, corps * Quaternion.Euler(10f, 0f, 0f));
            // Place qu'aurait l'arme pour que le chargeur neuf soit à la ceinture
            Pose ceinture = MainSurLeChargeur(chargeurs.position - chargeurs.rotation * PriseDuChargeur, chargeurs.rotation);
            Vector3 dehors = a.rotation * modele.SortieDuChargeur;
            Pose sousLArme = MainSurLeChargeur(a.position + dehors * 0.115f, a.rotation);
            Pose enPlace = MainSurLeChargeur(a.position + dehors * (0.115f * (1f - Etape(p, 0.57f, 0.64f))), a.rotation);

            if (avant < 0.10f && p >= 0.10f) modele.RetirerLeChargeur();
            if (avant < 0.64f && p >= 0.64f) modele.InsererLeChargeur();

            cible = Pose.Melange(depart, ceinture, Etape(p, 0.06f, 0.32f));
            cible = Pose.Melange(cible, sousLArme, Etape(p, 0.36f, 0.55f));
            if (p >= 0.55f) cible = enPlace;
            if (arme.RechargeAVide && modele.ACulasse)
            {
                float tiree = Etape(p, 0.80f, 0.86f);
                cible = Pose.Melange(cible, Culasse(tiree), Etape(p, 0.66f, 0.79f));
                if (p >= 0.64f)
                {
                    modele.CulasseTiree = p < 0.87f ? Mathf.Lerp(0.85f, 1f, tiree) : 0f;
                    modele.ChargeurInsereEnAttente = p >= 0.87f; // la culasse claque en avant et chambre une balle
                    if (avant < 0.87f && p >= 0.87f) modele.JouerCulasse();
                }
                cible = Pose.Melange(cible, tenue, Etape(p, 0.88f, 1f));
                Ajouter(PriseChargeur, 1f);
                Ajouter(PriseCulasse, Etape(p, 0.66f, 0.79f));
            }
            else
            {
                cible = Pose.Melange(cible, tenue, Etape(p, 0.68f, 0.90f));
                Ajouter(PriseChargeur, 1f - Etape(p, 0.68f, 0.90f));
            }
        }
        Ajouter(PriseSoutien, Etape(p, 0.88f, 1f));
        force = 1f;
        flexion = Mathf.Max(flexion, Etape(p, 0f, 0.1f));
        soutien = p > 0.88f ? 1f : Mathf.Min(soutien, 1f - Etape(p, 0f, 0.1f)); // à la fin, la main est déjà en place
    }

    private void ChargeurDansLaMain()
    {
        // L'inverse de MainSurLeChargeur, d'après la vraie position de la main
        Quaternion repere = gauche.main.rotation * gauche.repere;
        Vector3 centre = gauche.main.position + repere * new Vector3(paume.x, 0f, paume.z);
        Vector3 axe = -modeleEnRecharge.SortieDuChargeur;
        Quaternion local = Quaternion.LookRotation(axe, Vector3.ProjectOnPlane(Vector3.back, axe));
        Quaternion rotation = repere * Quaternion.Inverse(local);
        Vector3 position = centre - rotation * (PriseDuChargeur + new Vector3(-0.014f, 0f, 0f));
        modeleEnRecharge.PlaceDuChargeur(out Vector3 enPlace, out Quaternion enPlaceRotation);
        Transform a = modeleEnRecharge.transform;
        modeleEnRecharge.TenirLeChargeur(position + rotation * (Quaternion.Inverse(a.rotation) * (enPlace - a.position)),
                                         rotation * (Quaternion.Inverse(a.rotation) * enPlaceRotation));
    }

    private void AbandonnerLaRecharge()
    {
        etape = 0f;
        if (modeleEnRecharge == null) return;
        modeleEnRecharge.AnnulerLaManipulation();
        modeleEnRecharge = null;
    }

    private static float Etape(float p, float debut, float fin) => Mathf.SmoothStep(0f, 1f, (p - debut) / (fin - debut));

    // ------------------------------------------------------------------
    // Cinématique inverse
    // ------------------------------------------------------------------

    /// <summary>Place la main à cet endroit en pliant l'épaule et le coude. versLeCoude : de quel côté va le coude.</summary>
    private static void Resoudre(Bras b, Vector3 cible, Quaternion rotationMain, Vector3 versLeCoude)
    {
        Vector3 epaule = b.epaule.position;
        float haut = Vector3.Distance(epaule, b.coude.position), bas = Vector3.Distance(b.coude.position, b.main.position);
        Vector3 vers = cible - epaule;
        float longueur = Mathf.Clamp(vers.magnitude, Mathf.Abs(haut - bas) + 0.01f, (haut + bas) * 0.998f);
        Vector3 axe = vers.sqrMagnitude > 1e-6f ? vers.normalized : b.epaule.forward;

        float cos = Mathf.Clamp((haut * haut + longueur * longueur - bas * bas) / (2f * haut * longueur), -1f, 1f);
        float sin = Mathf.Sqrt(1f - cos * cos);
        Vector3 cote = Vector3.ProjectOnPlane(versLeCoude - epaule, axe);
        if (cote.sqrMagnitude < 1e-6f) cote = Vector3.ProjectOnPlane(Vector3.down, axe);
        Vector3 coude = epaule + axe * (haut * cos) + cote.normalized * (haut * sin);

        b.epaule.rotation = Quaternion.FromToRotation(b.coude.position - epaule, coude - epaule) * b.epaule.rotation;
        b.coude.rotation = Quaternion.FromToRotation(b.main.position - b.coude.position, epaule + axe * longueur - b.coude.position) * b.coude.rotation;

        // L'avant-bras tourne avec la main (comme les deux os du vrai), sinon le poignet se vrille
        Quaternion torsion = rotationMain * Quaternion.Inverse(b.coude.rotation * b.mainAuRepos);
        Vector3 axeBras = b.coude.rotation * b.axeAvantBras;
        torsion.ToAngleAxis(out float angle, out Vector3 autour);
        if (angle > 180f) angle -= 360f;
        float selonLeBras = angle * Vector3.Dot(autour, axeBras);
        if (!float.IsNaN(selonLeBras) && !float.IsInfinity(selonLeBras))
            b.coude.rotation = Quaternion.AngleAxis(Mathf.Clamp(selonLeBras, -150f, 150f) * 0.6f, axeBras) * b.coude.rotation;
        b.main.rotation = rotationMain;
    }

    /// <summary>Plie les doigts. index : 0 = allongé le long de l'arme (sécurité), 1 = sur la détente.</summary>
    private void Plier(Bras b, float[] flexions, float poids, float index)
    {
        if (poids <= 0f) return;
        for (int i = 0; i < 5; i++)
        {
            var d = b.doigts[i];
            for (int j = 0; j < 3; j++)
            {
                if (d.os[j] == null) continue;
                float angle = flexions[i * 3 + j];
                if (i == 1 && b == droit) angle = Mathf.Lerp(angle * 0.25f, angle + coup * 6f, index);
                Quaternion pliee = d.repos[j];
                if (i == 0 && j == 0) pliee *= Quaternion.AngleAxis(flexions[15], d.axeOpposition);
                pliee *= Quaternion.AngleAxis(angle, d.axe[j]);
                d.os[j].localRotation = Quaternion.Slerp(d.os[j].localRotation, pliee, poids);
            }
        }
    }
}
