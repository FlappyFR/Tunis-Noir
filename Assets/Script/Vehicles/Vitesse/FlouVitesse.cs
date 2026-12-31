using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Le flou d'une vraie caméra (docs/FLOU_DE_VITESSE.md) : règle l'effet Motion Blur d'URP à chaque image. Même longueur de flou à 30 et à 120 images
/// par seconde, rien sous 15 km/h ni à pied, moins quand la caméra tourne, rien quand elle saute. Ajouté à la caméra par PlayerVehicleInteraction.
/// </summary>
[DefaultExecutionOrder(300)] // après toutes les caméras
[RequireComponent(typeof(CarCamera))]
[DisallowMultipleComponent]
public class FlouVitesse : MonoBehaviour
{
    // L'effet d'URP étale chaque pixel sur deux fois son mouvement : il lui faut la moitié
    private const float PourUrp = 0.5f;
    // Presque rien, mais pas zéro : URP continue de noter le mouvement, et le flou revient juste
    private const float Coupe = 0.0002f;

    /// <summary>Interrupteur de test : coupe l'effet entièrement.</summary>
    public static bool Actif { get; set; } = true;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Remettre() => Actif = true;

    /// <summary>Celui de la caméra du joueur, en voiture.</summary>
    public static FlouVitesse DuJoueur { get; private set; }
    public float Kmh => conduite != null ? conduite.VitesseKmh : 0f;
    /// <summary>Part du mouvement d'une image qui devient floue, de 0 à 1.</summary>
    public float Intensite { get; private set; }
    public float Vitesse { get; private set; }
    public float Rotation { get; private set; } = 1f;
    /// <summary>Durée d'image moyenne, en secondes.</summary>
    public float DureeImage { get; private set; } = 1f / 60f;
    /// <summary>Vitesse de rotation de la caméra, en degrés par seconde.</summary>
    public float Tourne { get; private set; }
    /// <summary>L'effet travaille en ce moment.</summary>
    public bool Allume { get; private set; }
    /// <summary>Changements de vue vus depuis le début (tests).</summary>
    public int Coupures { get; private set; }

    private CarCamera voiture;
    private Camera cam;
    private Volume volume;
    private VolumeProfile profil;
    private MotionBlur effet;
    private Borne borne;
    private Material matiere;
    private readonly float[] durees = new float[30];
    private int suivante, notees, aCouper;
    private Vector3 position;
    private Quaternion rotation;
    private bool connue, arriere;
    private float depuisChoc = 100f;
    private CarController derniere;
    private LectureConduite conduite;
    private VecteursVehicule vecteurs;
    private ChocsVehicule chocs;

    private void Awake()
    {
        voiture = GetComponent<CarCamera>();
        cam = GetComponent<Camera>();
    }

    private void OnEnable() { DuJoueur = this; RenderPipelineManager.beginCameraRendering += AvantLImage; }
    private void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= AvantLImage;
        if (DuJoueur == this) DuJoueur = null;
        Eteindre();
        Suivre(null);
    }
    private void OnDestroy()
    {
        if (volume != null) Destroy(volume.gameObject);
        if (profil != null) Destroy(profil);
        CoreUtils.Destroy(matiere);
    }

    /// <summary>La vue vient de sauter ailleurs : pas de flou pendant deux images.</summary>
    public void Couper() { aCouper = Mathf.Max(aCouper, ReglagesVitesse.ParDefaut.imagesCoupees); Coupures++; }

    private void SurChoc(ChocsVehicule.Choc c) { if (c.force > 1f) depuisChoc = 0f; }

    private void Suivre(CarController car)
    {
        if (car == derniere) return;
        if (vecteurs != null) vecteurs.Tenir(false);
        if (chocs != null) chocs.Touchee -= SurChoc;
        (derniere, conduite, vecteurs, chocs) = (car, null, null, null);
        if (car == null) return;
        car.TryGetComponent(out conduite);
        car.TryGetComponent(out vecteurs);
        if (car.TryGetComponent(out chocs)) chocs.Touchee += SurChoc;
    }

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        var r = ReglagesVitesse.ParDefaut;
        var o = OptionsDuJoueur.Actuelles;
        Suivre(voiture.enabled ? voiture.Car : null);
        if (vecteurs != null) vecteurs.Tenir(Actif && o.flou > 0 && !(TailleImage.Reconstruit && TailleImage.CameraTourne)); // sinon la reconstruction laisse une traînée

        // Une moyenne sur quelques images, sinon le flou tremble
        durees[suivante] = dt;
        suivante = (suivante + 1) % durees.Length;
        notees = Mathf.Min(notees + 1, durees.Length);
        int n = Mathf.Min(r.moyenne, notees);
        float somme = 0f;
        for (int i = 1; i <= n; i++) somme += durees[(suivante - i + durees.Length) % durees.Length];
        DureeImage = somme / n;

        SuivreLaCamera(dt, r);
        depuisChoc += dt;

        Vitesse = conduite != null ? ReglagesVitesse.Passage(r.vitesseDuFlou.x, r.vitesseDuFlou.y, conduite.VitesseKmh) : 0f;
        Rotation = Mathf.Lerp(1f, o.flouEnTournant ? r.resteEnTournant : 0f, ReglagesVitesse.Passage(r.rotation.x, r.rotation.y, Tourne));
        Intensite = Mathf.Clamp01(1f / r.pose / DureeImage * Vitesse * Rotation * Mathf.Clamp(o.flou, 0, 100) * 0.01f);
        if (depuisChoc < r.choc.y) Intensite /= Mathf.Max(1f, r.choc.x);
        if (aCouper > 0) { aCouper--; Intensite = 0f; }

        if (!Actif || o.flou <= 0 || Vitesse <= 0f) { Eteindre(); return; }
        if (volume == null) Creer();
        Allume = true;
        volume.enabled = true;
        EffetsImage.Demander(this, true);
        effet.intensity.Override(Mathf.Max(Coupe, Intensite * PourUrp));
        effet.clamp.Override(Mathf.Min(0.2f, r.longueurMaximale));
    }

    // Vitesse de rotation, et sauts : regarder derrière, monter en voiture, voiture déplacée d'un coup
    private void SuivreLaCamera(float dt, ReglagesVitesse r)
    {
        transform.GetPositionAndRotation(out var p, out var q);
        if (connue)
        {
            float angle = Quaternion.Angle(rotation, q), vite = conduite != null ? conduite.VitesseKmh / 3.6f : 0f;
            bool saut = arriere != voiture.IsLookingBack || angle > 35f || (p - position).magnitude > 1.5f + 3f * vite * dt;
            if (saut) { Couper(); Tourne = 0f; }
            else
            {
                float t = angle / dt;
                Tourne = t > Tourne ? Mathf.Lerp(Tourne, t, 1f - Mathf.Exp(-dt / 0.03f)) : Mathf.Lerp(Tourne, t, 1f - Mathf.Exp(-dt / 0.15f));
            }
        }
        (position, rotation, arriere, connue) = (p, q, voiture.IsLookingBack, true);
    }

    private void Eteindre()
    {
        Intensite = 0f;
        if (!Allume) return;
        Allume = false;
        if (volume != null) volume.enabled = false;
        EffetsImage.Demander(this, false);
    }

    private void Creer()
    {
        volume = EffetsImage.Volume("Flou de vitesse", null, EffetsImage.Neutre + 2f, out profil);
        effet = profil.Add<MotionBlur>(true);
        effet.mode.Override(MotionBlurMode.CameraAndObjects);
        effet.quality.Override(MotionBlurQuality.Medium);
        matiere = CoreUtils.CreateEngineMaterial(Resources.Load<Shader>("Vitesse/BorneDuFlou"));
        borne = new Borne(matiere);
    }

    private void AvantLImage(ScriptableRenderContext contexte, Camera c)
    {
        if (c != cam || !Allume || borne == null) return;
        // Rien ne passe à moins de 2 m de la caméra : à petite vitesse, aucun flou ne peut atteindre la limite
        float plusLong = c.pixelHeight * 0.96f / Mathf.Max(0.1f, Mathf.Tan(c.fieldOfView * 0.5f * Mathf.Deg2Rad) * 2f) * conduite.VitesseKmh / 3.6f / 2f * DureeImage * Intensite;
        if (plusLong < ReglagesVitesse.ParDefaut.longueurMaximale * c.pixelWidth && Tourne < 20f) return;
        // En mode « Camera and Objects », URP oublie son propre réglage Clamp : on borne le mouvement noté juste avant qu'il le lise
        matiere.SetVector(Limite, new Vector4(ReglagesVitesse.ParDefaut.longueurMaximale / Mathf.Max(0.0001f, effet.intensity.value * 2f), (float)c.pixelHeight / c.pixelWidth, 0f, 0f));
        c.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(borne);
    }
    private static readonly int Limite = Shader.PropertyToID("_Limite"), Mouvement = Shader.PropertyToID("_MotionVectorTexture");

    private class Borne : ScriptableRenderPass
    {
        private readonly Material matiere;
        public Borne(Material m)
        {
            matiere = m;
            renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
            ConfigureInput(ScriptableRenderPassInput.Motion);
        }

        private class Donnees { public Material matiere; public TextureHandle source; }

        public override void RecordRenderGraph(RenderGraph graphe, ContextContainer image)
        {
            var r = image.Get<UniversalResourceData>();
            if (!r.motionVectorColor.IsValid()) return;
            var d = graphe.GetTextureDesc(r.motionVectorColor);
            // Moitié moins de points de chaque côté : quatre fois moins cher, invisible une fois étalé
            (d.name, d.clearBuffer, d.width, d.height) = ("Mouvement borné", false, Mathf.Max(1, d.width / 2), Mathf.Max(1, d.height / 2));
            var borne = graphe.CreateTexture(d);
            using (var b = graphe.AddRasterRenderPass<Donnees>("Borne du flou", out var x))
            {
                (x.matiere, x.source) = (matiere, r.motionVectorColor);
                b.UseTexture(x.source);
                b.SetRenderAttachment(borne, 0);
                b.SetGlobalTextureAfterPass(borne, Mouvement);
                b.SetRenderFunc(static (Donnees y, RasterGraphContext c) => Blitter.BlitTexture(c.cmd, y.source, new Vector4(1f, 1f, 0f, 0f), y.matiere, 0));
            }
            r.motionVectorColor = borne;
        }
    }
}
