using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

/// <summary>
/// L'air tremble quand il fait 33° ou plus et que le soleil est haut (docs/VIE_DE_LA_VOITURE.md, partie 6) : loin sur la route, au-dessus du capot
/// d'un moteur chaud, derrière l'échappement. Un ou deux pixels, jamais au premier plan ni sur l'interface. Coupé, il ne coûte rien.
/// </summary>
[DefaultExecutionOrder(301)] // après toutes les caméras
[AddComponentMenu("")] // créé tout seul
public class AirChaud : MonoBehaviour
{
    public static bool Actif { get; set; } = true;
    /// <summary>Essais : remplace la température du jeu.</summary>
    public static float? TemperatureImposee { get; set; }
    private static AirChaud instance;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Remettre() { instance = null; Actif = true; TemperatureImposee = null; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)] private static void Creer() { instance = new GameObject("Air chaud").AddComponent<AirChaud>(); DontDestroyOnLoad(instance.gameObject); }

    /// <summary>En pixels (écran de 1080 lignes) : route, capot, échappement.</summary>
    public static Vector3 Pixels { get; private set; }
    public static float Temperature => TemperatureImposee ?? (instance != null ? instance.temperature : 0f);

    private CarCamera vue;
    private CarController voiture;
    private LectureConduite conduite;
    private SonMoteur moteur;
    private Material matiere;
    private Passe passe;
    private float temperature, prochaine;
    private Vector3 lisse;
    private static readonly Vector4[] nappes = new Vector4[2], tailles = new Vector4[2];

    private void OnEnable() => RenderPipelineManager.beginCameraRendering += AvantLImage;
    private void OnDisable() { RenderPipelineManager.beginCameraRendering -= AvantLImage; Pixels = Vector3.zero; }
    private void OnDestroy() => CoreUtils.Destroy(matiere);

    private void LateUpdate()
    {
        var cam = OeilDuJoueur.Camera;
        if (cam != null && (vue == null || vue.gameObject != cam.gameObject)) cam.TryGetComponent(out vue);
        var v = cam != null && vue != null && vue.isActiveAndEnabled ? vue.Car : null;
        if (v != voiture)
        {
            voiture = v; (conduite, moteur) = (null, null); lisse = Vector3.zero;
            if (v != null) { v.TryGetComponent(out conduite); v.TryGetComponent(out moteur); }
        }
        if (Time.time >= prochaine) { prochaine = Time.time + 1f; temperature = Climat.Maintenant.temperature; }
        var r = ReglagesVieVoiture.ParDefaut;
        Vector3 but = Vector3.zero;
        float heure = HeureJeu.Heure, chaud = Temperature;
        if (Actif && OptionsDuJoueur.Actuelles.airChaud && conduite != null && chaud >= r.airChaudDes && heure >= r.heuresChaudes.x && heure <= r.heuresChaudes.y && Meteo.Actuel != Temps.Pluie && !ResonanceRue.Couvert)
        {
            float kmh = conduite.VitesseKmh, force = Mathf.Lerp(0.5f, 1f, Mathf.InverseLerp(r.airChaudDes, r.airChaudDes + 5f, chaud));
            force *= Mathf.Min(1f, Mathf.Min(heure - r.heuresChaudes.x, r.heuresChaudes.y - heure) * 2f + 0.2f);
            but.x = r.pixelsDeLAir.x * force * (1f - ReglagesVitesse.Passage(65f, 90f, kmh));
            if (moteur != null && conduite.MoteurAllume)
            {
                if (moteur.TempsDeMarche >= r.capotChaudApres) but.y = r.pixelsDeLAir.y * force * (1f - ReglagesVitesse.Passage(65f, 90f, kmh));
                but.z = r.pixelsDeLAir.z * force * (1f - ReglagesVitesse.Passage(6f, 10f, kmh));
            }
        }
        lisse = Vector3.MoveTowards(lisse, but, Time.deltaTime * 2f);
        Pixels = lisse;
    }

    private void AvantLImage(ScriptableRenderContext contexte, Camera c)
    {
        if (lisse == Vector3.zero || voiture == null || c != OeilDuJoueur.Camera) return;
        if (matiere == null) { matiere = CoreUtils.CreateEngineMaterial(Resources.Load<Shader>("Vitesse/AirChaud")); passe = new Passe(matiere); }
        var r = ReglagesVieVoiture.ParDefaut;
        matiere.SetVector("_AirRoute", new Vector4(lisse.x, r.airSurLaRoute.x, r.airSurLaRoute.y, voiture.transform.position.y));
        Nappe(c, 0, new Vector3(0f, 1.12f, moteur != null ? moteur.Avant.z : 1.4f), new Vector2(0.75f, 0.38f), lisse.y);
        Nappe(c, 1, moteur != null ? moteur.Arriere + new Vector3(0f, 0.12f, -0.15f) : new Vector3(0f, 0.4f, -2.4f), new Vector2(0.4f, 0.4f), lisse.z);
        matiere.SetVectorArray("_AirNappe", nappes);
        matiere.SetVectorArray("_AirTaille", tailles);
        matiere.SetFloat("_AirTemps", Time.time % 3600f);
        c.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(passe);
    }

    // Une petite nappe d'air fixée à la voiture : où elle est à l'écran, et sa taille
    private void Nappe(Camera c, int i, Vector3 place, Vector2 taille, float pixels)
    {
        Vector3 e = c.WorldToViewportPoint(voiture.transform.TransformPoint(place));
        nappes[i] = new Vector4(e.x, e.y, e.z, e.z > 0.5f ? pixels : 0f);
        float h = 0.5f / Mathf.Max(0.5f, e.z) / Mathf.Tan(c.fieldOfView * 0.5f * Mathf.Deg2Rad);
        tailles[i] = new Vector4(taille.x * h / c.aspect, taille.y * h, 0f, 0f);
    }

    private class Passe : ScriptableRenderPass
    {
        private readonly Material matiere;
        public Passe(Material m) { matiere = m; renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing - 1; ConfigureInput(ScriptableRenderPassInput.Depth); requiresIntermediateTexture = true; }
        public override void RecordRenderGraph(RenderGraph graphe, ContextContainer image)
        {
            var r = image.Get<UniversalResourceData>();
            if (r.isActiveTargetBackBuffer) return;
            var d = graphe.GetTextureDesc(r.activeColorTexture);
            (d.name, d.clearBuffer, d.depthBufferBits, d.msaaSamples) = ("Air chaud", false, 0, MSAASamples.None);
            var sortie = graphe.CreateTexture(d);
            graphe.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(r.activeColorTexture, sortie, matiere, 0), "Air chaud");
            r.cameraColor = sortie;
        }
    }
}
