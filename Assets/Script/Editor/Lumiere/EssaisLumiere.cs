using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>Les essais de docs/LUMIERE.md. Un fichier par partie ; tous dans des groupes qui commencent par « Lum ».</summary>
public static partial class EssaisLumiere
{
    [Essai("LumBase", 1300)]
    public static async Awaitable CapacitesEtQualite(Banc b)
    {
        b.Egal("la version se lit", CapacitesRendu.Lire("6000.6.12f1"), 60006);
        b.Vrai("avant la 6.7 : ni rebonds, ni reflets dans l'image", CapacitesRendu.Version >= CapacitesRendu.VersionDesRebonds || !CapacitesRendu.Rebonds && !CapacitesRendu.RefletsDansLImage);
        b.Note(CapacitesRendu.Resume);
        var u = (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;
        b.Vrai("Forward+", u.scriptableRenderer is UniversalRenderer r && r.GetType() != null && u.scriptableRenderer.supportedRenderingFeatures != null && Mode(u) == 2, $"mode {Mode(u)}");
        b.Vrai("image HDR, couleurs linéaires, DirectX 12", u.supportsHDR && QualitySettings.activeColorSpace == ColorSpace.Linear && SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D12);
        var depart = LumiereDuJeu.Niveau;
        foreach (var (n, d, c, t) in new[] { (NiveauLumiere.Basse, 60f, 2, 2048), (NiveauLumiere.Moyenne, 100f, 4, 2048), (NiveauLumiere.Haute, 150f, 4, 4096) })
        {
            LumiereDuJeu.Choisir(n); await b.Image(2);
            b.Vrai($"{n} : ses ombres", u.shadowDistance == d && u.shadowCascadeCount == c && u.mainLightShadowmapResolution == t, $"{u.shadowDistance} m, {u.shadowCascadeCount} cascades, {u.mainLightShadowmapResolution}");
            b.Egal($"{n} : son budget", LumiereDuJeu.Qualite.Budget, new[] { 2.5f, 5.7f, 7.8f }[(int)n], 0.01f);
        }
        LumiereDuJeu.Choisir(depart); await b.Image();
    }

    private static int Mode(UniversalRenderPipelineAsset u) => new UnityEditor.SerializedObject(u.rendererDataList[0]).FindProperty("m_RenderingMode").intValue;
}
