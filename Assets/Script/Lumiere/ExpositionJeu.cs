using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Le seul script qui touche à la luminosité de l'image (docs/LUMIERE.md, partie 8) : l'heure, le lieu, les yeux qui s'habituent, la chaleur et le réglage du joueur s'additionnent ici.
/// Il pose aussi ce qui ne change jamais : la courbe des couleurs, les lampes qui débordent un peu, le grain et le tramage contre les bandes.
/// </summary>
[DefaultExecutionOrder(300)] // après tout ce qu'il lit, avant EffetsImage
[AddComponentMenu("")] // créé tout seul
public class ExpositionJeu : MonoBehaviour
{
    public const float Crepuscule = 0.6f, Nuit = 1f, Interieur = 0.8f, Seuil = 1.1f, Halo = 0.25f, Grain = 0.08f, ReglageMaximum = 1f;
    /// <summary>Faux : l'image d'avant, sans aucun effet permanent.</summary>
    public static bool Actif { get; set; } = true;
    private static ExpositionJeu instance;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() { instance = null; Actif = true; Base = Lieu = Yeux = Total = 0f; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)] private static void Creer() { instance = new GameObject("Exposition").AddComponent<ExpositionJeu>(); DontDestroyOnLoad(instance.gameObject); }

    public static float Base { get; private set; }
    public static float Lieu { get; private set; }
    public static float Yeux { get; private set; }
    /// <summary>Ce qui est posé sur l'image à cette image.</summary>
    public static float Total { get; private set; }

    private Volume volume;
    private VolumeProfile profil;
    private ColorAdjustments couleurs;
    private UniversalAdditionalCameraData camera_;
    private Camera vue;
    private bool tramageAvant;

    /// <summary>L'heure seule : 0 le jour, 0,6 au crépuscule, 1 la nuit.</summary>
    public static float DeLHeure(float hauteur) => hauteur >= -1f
        ? Crepuscule * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-1f, 8f, hauteur)))
        : Mathf.Lerp(Nuit, Crepuscule, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-8f, -1f, hauteur)));

    private void LateUpdate()
    {
        var cam = Actif ? OeilDuJoueur.Camera : null;
        if (cam != vue) Changer(cam);
        if (volume == null) { if (!Actif) return; Monter(); }
        if (volume.enabled != Actif) { volume.enabled = Actif; EffetsImage.Demander(this, Actif); }
        if (!Actif) { Base = Lieu = Yeux = Total = 0f; return; }
        Base = JourEtNuit.Actif && JourEtNuit.DeLaScene != null ? DeLHeure(JourEtNuit.DeLaScene.Hauteur) : 0f;
        Lieu = Interieur * ZoneInterieure.Sombre;
        Yeux = LumiereConduite.Exposition;
        float total = Base + Lieu + Yeux + CielMeteo.Chaleur + Mathf.Clamp(OptionsDuJoueur.Actuelles.luminosite, -10, 10) * 0.1f * ReglageMaximum;
        if (total == Total && couleurs.postExposure.overrideState) return;
        Total = total;
        couleurs.postExposure.Override(total);
    }

    private void Changer(Camera c)
    {
        if (camera_ != null) camera_.dithering = tramageAvant;
        vue = c; camera_ = null;
        if (c == null) return;
        camera_ = c.GetUniversalAdditionalCameraData();
        tramageAvant = camera_.dithering;
        camera_.dithering = true;
    }

    private void Monter()
    {
        volume = EffetsImage.Volume("Image du jeu", transform, EffetsImage.Neutre + 0.2f, out profil);
        volume.enabled = false;
        couleurs = profil.Add<ColorAdjustments>();
        profil.Add<Tonemapping>().mode.Override(CapacitesRendu.AgX && Enum.TryParse("AgX", out TonemappingMode agx) ? agx : TonemappingMode.Neutral);
        var b = profil.Add<Bloom>(); b.threshold.Override(Seuil); b.intensity.Override(Halo); b.scatter.Override(0.6f); b.downscale.Override(BloomDownscaleMode.Quarter); b.maxIterations.Override(4);
        var g = profil.Add<FilmGrain>(); g.type.Override(FilmGrainLookup.Thin1); g.intensity.Override(Grain); g.response.Override(0.8f);
    }

    private void OnDestroy() { Changer(null); if (profil != null) Destroy(profil); }
}
