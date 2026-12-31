using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>La règle qui choisit la taille calculée, sans rien d'Unity : docs/LUMIERE.md, partie 12.</summary>
public sealed class AdapterTaille
{
    public const float Pas = 0.05f, Minimum = 0.5f, Repos = 2f;
    public float Taille { get; private set; } = 1f;
    private float somme, sommeCarte, sommeProcesseur, temps, bonDepuis, dernier = 99f;

    public void Repartir(float taille) { Taille = taille; somme = sommeCarte = sommeProcesseur = temps = bonDepuis = 0f; dernier = Repos; }

    /// <summary>Une image de plus. dt, carte et processeur en secondes ; voulu : la durée visée. Vrai : la taille vient de changer.</summary>
    public bool Image(float dt, float carte, float processeur, float voulu, float maximum)
    {
        somme += dt * dt; sommeCarte += carte * dt; sommeProcesseur += processeur * dt; temps += dt; dernier += dt;
        if (Taille > maximum) { Taille = maximum; dernier = 0f; return true; }
        if (temps < 1f) return false;
        float image = somme / temps, g = sommeCarte / temps, c = sommeProcesseur / temps; float duree = temps;
        somme = sommeCarte = sommeProcesseur = temps = 0f;
        // Sans mesure de la carte, l'image entière en tient lieu
        bool carteEnCause = g <= 0f || g >= c; float cout = g > 0f ? g : image;
        bonDepuis = cout < voulu * 0.85f ? bonDepuis + duree : 0f;
        if (dernier < Repos) return false;
        if (image > voulu * 1.1f && carteEnCause && Taille > Minimum + 0.001f) { Taille = Mathf.Max(Minimum, Taille - Pas); dernier = bonDepuis = 0f; return true; }
        if (bonDepuis >= 5f && Taille < maximum - 0.001f) { Taille = Mathf.Min(maximum, Taille + Pas); dernier = bonDepuis = 0f; return true; }
        return false;
    }
}

/// <summary>Le jeu calcule une image plus petite, et STP reconstruit la taille normale. L'interface reste en pleine taille. Rend le réglage du projet en partant.</summary>
[DefaultExecutionOrder(-990)] // après LumiereDuJeu
[AddComponentMenu("")] // créé tout seul
public class TailleImage : MonoBehaviour
{
    public const float Voulu = 1f / 60f, TourneVite = 30f;
    public static bool Actif { get; set; } = true;
    private static TailleImage instance;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() { instance = null; Actif = true; Reconstruit = CameraTourne = false; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)] private static void Creer() { instance = new GameObject("Taille de l'image").AddComponent<TailleImage>(); DontDestroyOnLoad(instance.gameObject); }

    public static float Taille { get; private set; } = 1f;
    /// <summary>STP travaille en ce moment.</summary>
    public static bool Reconstruit { get; private set; }
    /// <summary>La caméra tourne à plus de 30° par seconde : le mouvement de chaque objet doit être juste, sinon il laisse une traînée.</summary>
    public static bool CameraTourne { get; private set; }
    /// <summary>Mesures de la dernière image, en millisecondes.</summary>
    public static float Carte { get; private set; }
    public static float Processeur { get; private set; }

    private readonly AdapterTaille regle = new AdapterTaille();
    private readonly FrameTiming[] mesures = new FrameTiming[1];
    private UniversalRenderPipelineAsset rendu; private Camera oeil;
    private float avantTaille, vitesse; private UpscalingFilterSelection avantFiltre;
    private Quaternion derniere = Quaternion.identity; private float finDuTour;

    private void LateUpdate()
    {
        var cam = oeil = OeilDuJoueur.Camera;
        if (cam != null)
        {
            var q = cam.transform.rotation; float dt = Time.deltaTime;
            if (dt > 0f) vitesse = Mathf.Lerp(vitesse, Quaternion.Angle(q, derniere) / dt, 1f - Mathf.Exp(-dt / 0.05f));
            derniere = q; if (vitesse > TourneVite) finDuTour = Time.time + 0.3f;
        }
        CameraTourne = Time.time < finDuTour;

        int choix = OptionsDuJoueur.Actuelles.tailleDeLImage; // 0 : automatique, 100 : coupée, sinon une taille fixe
        bool oui = Actif && choix != 100 && SystemInfo.supportsComputeShaders;
        FrameTimingManager.CaptureFrameTimings();
        bool mesure = FrameTimingManager.GetLatestTimings(1, mesures) > 0;
        if (mesure) (Carte, Processeur) = ((float)mesures[0].gpuFrameTime, (float)System.Math.Max(mesures[0].cpuMainThreadFrameTime, mesures[0].cpuRenderThreadFrameTime));
        if (!oui) { if (Reconstruit) Rendre(); return; }
        float maximum = LumiereDuJeu.Qualite.taille;
        if (!Reconstruit)
        {
            if (GraphicsSettings.currentRenderPipeline is not UniversalRenderPipelineAsset u) return;
            rendu = u; (avantTaille, avantFiltre) = (u.renderScale, u.upscalingFilter);
            Reconstruit = true; regle.Repartir(maximum); Poser(maximum); RenderPipelineManager.beginCameraRendering += AvantDeDessiner;
        }
        if (choix > 0) { float fixe = Mathf.Clamp(choix * 0.01f, AdapterTaille.Minimum, 0.99f); if (Taille != fixe) Poser(fixe); return; }
        if (regle.Image(Time.unscaledDeltaTime, mesure ? Carte * 0.001f : 0f, mesure ? Processeur * 0.001f : 0f, Voulu, maximum) || Taille != regle.Taille) Poser(regle.Taille);
    }

    private static void Poser(float t) => Taille = t;
    // Seulement l'œil du joueur : le téléphone, les photos et les rétroviseurs gardent leur pleine taille
    private void AvantDeDessiner(ScriptableRenderContext _, Camera c)
    {
        if (rendu == null) return;
        bool lui = c == oeil;
        (rendu.renderScale, rendu.upscalingFilter) = lui ? (Taille, UpscalingFilterSelection.STP) : (1f, avantFiltre);
    }
    private void Rendre() { RenderPipelineManager.beginCameraRendering -= AvantDeDessiner; if (rendu != null) (rendu.renderScale, rendu.upscalingFilter) = (avantTaille, avantFiltre); rendu = null; Reconstruit = false; Taille = 1f; }
    private void OnDestroy() => Rendre();
}
