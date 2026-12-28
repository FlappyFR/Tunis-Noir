using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Le soleil et les yeux (docs/VIE_DE_LA_VOITURE.md, partie 5) : éblouissement face au soleil bas, réflexes du conducteur (yeux plissés, pare-soleil),
/// et image trop claire ou trop sombre un instant à la sortie et à l'entrée d'un tunnel. Seulement en voiture. Lit la conduite, n'y touche jamais.
/// </summary>
[DefaultExecutionOrder(68)] // après PoidsConducteur et RegardConducteur, avant CorpsConducteur
[AddComponentMenu("")] // créé tout seul
public class LumiereConduite : MonoBehaviour
{
    /// <summary>Voile autour du soleil.</summary>
    public static bool Voile { get; set; } = true;
    /// <summary>Le conducteur plisse les yeux et baisse le pare-soleil.</summary>
    public static bool Reflexes { get; set; } = true;
    /// <summary>Les yeux qui s'habituent.</summary>
    public static bool Adaptation { get; set; } = true;
    private static LumiereConduite instance;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Remettre() { instance = null; Voile = Reflexes = Adaptation = true; Shader.SetGlobalVector(SoleilId, Vector4.zero); }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)] private static void Creer() { instance = new GameObject("Lumière en conduite").AddComponent<LumiereConduite>(); DontDestroyOnLoad(instance.gameObject); }

    private static readonly int SoleilId = Shader.PropertyToID("_EbloSoleil"), CouleurId = Shader.PropertyToID("_EbloCouleur");
    private static readonly RaycastHit[] touches = new RaycastHit[24];

    /// <summary>À quel point le conducteur a le soleil dans les yeux, de 0 à 1.</summary>
    public static float ContreJour => instance != null ? instance.contreJour : 0f;
    public static float ContreJourDe(LectureConduite c) => instance != null && c != null && c == instance.conduite ? instance.contreJour : 0f;
    /// <summary>Force du voile à l'image, de 0 à 1.</summary>
    public static float ForceDuVoile => instance != null ? instance.voile : 0f;
    /// <summary>Luminosité ajoutée à l'image. 0 = normale.</summary>
    public static float Exposition { get; private set; }
    /// <summary>Part de ciel au-dessus de la caméra, sur 9 rayons.</summary>
    public static float Ciel => instance != null ? instance.ciel : 1f;

    private CarCamera vue;
    private CarController voiture;
    private LectureConduite conduite;
    private Habitacle h;
    private CorpsConducteur corps;
    private GestesHabitacle gestes;
    private Clignement yeux;
    private ReposAuVolant repos;
    private float contreJour, voile, libre = 1f, libreVoile = 1f, prochainSoleil, prochainCiel, ciel = 1f, ouvert = 1f, habitue = 1f, face, dehors, prochainGeste;
    private bool plisse, baisse, occupee;
    private Volume volume;
    private VolumeProfile profil;
    private ColorAdjustments couleurs;
    private MeshRenderer ecran;

    private void OnEnable() => RenderPipelineManager.beginCameraRendering += AvantLImage;
    private void OnDisable() { RenderPipelineManager.beginCameraRendering -= AvantLImage; Shader.SetGlobalVector(SoleilId, Vector4.zero); }
    private void OnDestroy() { if (volume != null) Destroy(volume.gameObject); if (profil != null) Destroy(profil); if (ecran != null) { Destroy(ecran.GetComponent<MeshFilter>().sharedMesh); Destroy(ecran.sharedMaterial); } }

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        var r = ReglagesVieVoiture.ParDefaut;
        var cam = OeilDuJoueur.Camera;
        if (cam != null && (vue == null || vue.gameObject != cam.gameObject)) cam.TryGetComponent(out vue);
        var v = cam != null && vue != null && vue.isActiveAndEnabled ? vue.Car : null;
        if (v != voiture) Changer(v);
        Soleil(cam, r, dt);
        SHabituer(cam, r, dt);
        if (voiture != null) Conducteur(r, dt);
    }

    private void Changer(CarController v)
    {
        if (plisse && yeux != null) yeux.Plisse = 0f;
        voiture = v;
        (conduite, h, corps, gestes, yeux, repos) = (null, null, null, null, null, null);
        (face, dehors, plisse, baisse, occupee) = (0f, 0f, false, false, false);
        prochainCiel = 0f;
        if (v == null) return;
        v.TryGetComponent(out conduite); v.TryGetComponent(out h);
        var qui = FindAnyObjectByType<PlayerVehicleInteraction>();
        if (qui == null) return;
        qui.TryGetComponent(out corps); qui.TryGetComponent(out gestes); qui.TryGetComponent(out yeux); qui.TryGetComponent(out repos);
        ouvert = habitue = -1f; // il est déjà habitué à l'endroit où il monte
    }

    // ------------------------------------------------------------------
    // L'éblouissement
    // ------------------------------------------------------------------

    private void Soleil(Camera cam, ReglagesVieVoiture r, float dt)
    {
        var soleil = RenderSettings.sun;
        float but = 0f, butVoile = 0f;
        if (voiture != null && soleil != null && soleil.isActiveAndEnabled)
        {
            Vector3 vers = -soleil.transform.forward;
            float haut = Mathf.Asin(Mathf.Clamp(vers.y, -1f, 1f)) * Mathf.Rad2Deg;
            float cote = Vector3.Angle(Vector3.ProjectOnPlane(vers, Vector3.up), Vector3.ProjectOnPlane(voiture.transform.forward, Vector3.up));
            float bas = haut <= 0f ? 0f : 1f - ReglagesVitesse.Passage(r.soleilBas - 5f, r.soleilBas, haut);
            bas *= Mathf.Clamp01(CielMeteo.Direct * 1.3f - 0.3f); // les nuages, la brume et le sable l'éteignent
            // La lune n'éblouit personne
            if (JourEtNuit.DeLaScene != null && JourEtNuit.Actif) bas *= Mathf.InverseLerp(-1f, 1f, JourEtNuit.DeLaScene.Hauteur);
            if (bas > 0f && Time.time >= prochainSoleil)
            {
                prochainSoleil = Time.time + 0.1f;
                libre = Bouche(voiture.transform.TransformPoint(-0.35f, 1.15f, 0f), vers, r.porteeDuSoleil) ? 0f : 1f;
                libreVoile = Bouche(cam.transform.position, vers, r.porteeDuSoleil) ? 0f : 1f;
            }
            but = bas * libre * (1f - ReglagesVitesse.Passage(r.soleilDeFace - 8f, r.soleilDeFace, cote));
            // L'image peut regarder ailleurs que la voiture : le voile suit la caméra, et seulement si le conducteur est ébloui
            butVoile = Voile ? but * libreVoile : 0f;
        }
        contreJour = Vers(contreJour, but, dt / 0.35f);
        voile = Vers(voile, butVoile, dt / 0.35f);
        if (voile > 0f && ecran == null) Tendre();
        if (ecran != null && ecran.enabled != voile > 0f) ecran.enabled = voile > 0f;
    }

    private static float Vers(float a, float b, float pas) => Mathf.MoveTowards(a, b, pas);

    private void AvantLImage(ScriptableRenderContext contexte, Camera c)
    {
        var soleil = RenderSettings.sun;
        bool oui = voile > 0f && soleil != null && c == OeilDuJoueur.Camera;
        if (!oui) { Shader.SetGlobalVector(SoleilId, Vector4.zero); return; }
        var r = ReglagesVieVoiture.ParDefaut;
        Vector3 vers = -soleil.transform.forward;
        Shader.SetGlobalVector(SoleilId, new Vector4(vers.x, vers.y, vers.z, voile * r.forceDuVoile * (OptionsDuJoueur.Actuelles.eblouissementReduit ? r.voileReduit : 1f)));
        Shader.SetGlobalVector(CouleurId, r.couleurDuVoile.linear);
    }

    private void Tendre()
    {
        var m = new Mesh { name = "Écran", vertices = new[] { new Vector3(-1f, -1f), new Vector3(-1f, 3f), new Vector3(3f, -1f) }, triangles = new[] { 0, 1, 2 }, bounds = new Bounds(Vector3.zero, Vector3.one * 20000f) };
        var o = new GameObject("Voile du soleil");
        o.transform.SetParent(transform, false);
        o.AddComponent<MeshFilter>().sharedMesh = m;
        ecran = o.AddComponent<MeshRenderer>();
        ecran.sharedMaterial = new Material(Resources.Load<Shader>("Vitesse/Eblouissement"));
        ecran.shadowCastingMode = ShadowCastingMode.Off;
        ecran.motionVectorGenerationMode = MotionVectorGenerationMode.Camera;
    }

    /// <summary>Un mur, un toit, un pont. Les voitures et les passants ne comptent pas.</summary>
    private static bool Bouche(Vector3 ici, Vector3 vers, float longueur)
    {
        int n = Physics.RaycastNonAlloc(ici, vers, touches, longueur, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var c = touches[i].collider;
            if (touches[i].rigidbody == null && c is not CharacterController && c.GetComponentInParent<CarController>() == null && c.GetComponentInParent<PedestrianAI>() == null) return true;
        }
        return false;
    }

    // ------------------------------------------------------------------
    // Les yeux qui s'habituent
    // ------------------------------------------------------------------

    private void SHabituer(Camera cam, ReglagesVieVoiture r, float dt)
    {
        bool utile = Adaptation && voiture != null && cam != null;
        if (utile)
        {
            if (Time.time >= prochainCiel)
            {
                prochainCiel = Time.time + 0.2f;
                int libres = 0;
                for (int i = 0; i < 9; i++)
                {
                    Vector3 vers = i == 0 ? Vector3.up : Quaternion.Euler(0f, i * 45f, 0f) * new Vector3(0f, 1f, 0.75f).normalized;
                    if (!Bouche(cam.transform.position, vers, 40f)) libres++;
                }
                ciel = libres / 9f;
            }
            // Une rue étroite n'est pas un tunnel : seulement quand il ne reste presque plus de ciel
            float but = ReglagesVitesse.Passage(0.05f, 0.5f, ciel);
            if (ouvert < 0f) ouvert = habitue = but;
            ouvert = Vers(ouvert, but, dt / 0.25f);
            habitue = Vers(habitue, ouvert, dt / (ouvert > habitue ? r.habituer.x : r.habituer.y));
        }
        else habitue = Vers(habitue, ouvert, dt / 0.5f);
        // La nuit, dehors et dedans se valent
        Exposition = habitue == ouvert ? 0f : Mathf.Clamp((ouvert - habitue) * r.expositionMaximale, -r.expositionMaximale, r.expositionMaximale) * (1f - HalosFeux.Nuit);
        bool oui = Exposition != 0f;
        if (volume == null)
        {
            if (!oui) return;
            volume = EffetsImage.Volume("Yeux qui s'habituent", null, EffetsImage.Neutre + 1f, out profil);
            couleurs = profil.Add<ColorAdjustments>();
        }
        if (volume.enabled != oui) { volume.enabled = oui; EffetsImage.Demander(this, oui); }
        if (oui) couleurs.postExposure.Override(Exposition);
    }

    // ------------------------------------------------------------------
    // Le conducteur
    // ------------------------------------------------------------------

    private void Conducteur(ReglagesVieVoiture r, float dt)
    {
        bool la = Reflexes && corps != null && gestes != null && corps.Assis && corps.Conduit && !corps.Libre.HasValue && (repos == null || repos.Poids <= 0f);
        if (!la) { if (plisse) { plisse = false; if (yeux != null && (repos == null || repos.Poids <= 0f)) yeux.Plisse = 0f; } return; }
        bool ebloui = contreJour > 0.35f;
        face = ebloui ? face + dt : 0f;
        dehors = ebloui ? 0f : dehors + dt;

        // Le pare-soleil baissé, il n'a presque plus besoin de plisser les yeux
        float abrite = Mathf.Clamp01(h.Valeur(PieceVehicule.PareSoleilGauche) / 60f), p = Mathf.SmoothStep(0f, 1f, contreJour) * Mathf.Lerp(1f, 0.35f, abrite);
        if (p > 0f || plisse)
        {
            plisse = p > 0f;
            if (yeux != null) yeux.Plisse = 0.5f * p;
            corps.Hochement += 4f * p;
            corps.TetePenchee += 3f * p;
        }

        if (Time.time < prochainGeste) return;
        bool mainPrise = gestes.EnCours(1) != null || gestes.EnAttente(1) > 0 || gestes.ChangeDeVitesse;
        if (face > r.avantLePareSoleil && abrite < 0.9f)
        {
            prochainGeste = Time.time + 0.25f;
            if (mainPrise) { if (gestes.EnCours(1) is not ("s'abriter du soleil" or "pare-soleil")) occupee = true; return; }
            // Il a dû attendre, ou il n'a pas de pare-soleil : la main d'abord, plus rapide
            if ((occupee || !h.A(PieceVehicule.PareSoleilGauche)) && gestes.SAbriterDuSoleil()) { occupee = false; prochainGeste = Time.time + (h.A(PieceVehicule.PareSoleilGauche) ? 1f : 6f); }
            else if (gestes.PareSoleil(true)) baisse = true;
        }
        else if (baisse && dehors > r.apresLeSoleil && !mainPrise)
        {
            prochainGeste = Time.time + 0.25f;
            if (abrite < 0.1f || gestes.PareSoleil(false)) baisse = false;
        }
    }
}
