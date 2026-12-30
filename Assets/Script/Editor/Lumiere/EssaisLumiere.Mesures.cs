using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor.Rendering;
using UnityEngine.Rendering.Universal;

public static partial class EssaisLumiere
{
    internal static UniversalRenderPipelineAsset Urp => (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;

    /// <summary>L'avenue de La Goulette, en ville réelle, à cette heure.</summary>
    internal static async Awaitable SurLAvenue(Banc b, float heure, float tourne = 0f)
    {
        await EssaisGoulette.Ouvrir(b);
        HeureJeu.Regler(HeureJeu.Jour, heure);
        SceneGoulette.Trottoir("Avenue Franklin Roosevelt", new TunisNoir.Ville.P2(0, 20), 1.0, out var p, out var s);
        await EssaisGoulette.Poser(b, p, s.eulerAngles.y + tourne);
        b.Vue.Orienter(s.eulerAngles.y + tourne, 0f);
        await b.Attendre(0.5f);
    }

    /// <summary>Unity peut refuser le tri sans erreur : on regarde s'il est vraiment créé.</summary>
    internal static bool TriActif => (bool)typeof(GPUResidentDrawer).GetMethod("IsInitialized", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).Invoke(null, null);

    /// <summary>Le tri par la carte graphique ne reste que s'il fait gagner du temps. Unity l'ignore sans rien dire si BatchRendererGroup Variants n'est pas sur Keep All, ou si un seul des rendus (celui du téléphone) n'est pas en Forward+.</summary>
    [Essai("LumTri", 1310)]
    public static async Awaitable TriParLaCarte(Banc b)
    {
        var u = Urp; var mode = u.gpuResidentDrawerMode; bool cache = u.gpuResidentDrawerEnableOcclusionCullingInCameras;
        await SurLAvenue(b, 14f);
        var telephone = (UniversalRendererData)u.rendererDataList[1]; var chemin = telephone.renderingMode; telephone.renderingMode = RenderingMode.ForwardPlus; await b.Image(2);
        using var m = new MesureLumiere(b);
        void Tri(bool oui) => u.gpuResidentDrawerMode = oui ? GPUResidentDrawerMode.InstancedDrawing : GPUResidentDrawerMode.Disabled;
        try
        {
            foreach (var (nom, tourne) in new[] { ("avenue vers le nord", 0f), ("avenue vers le sud", 180f) })
            {
                await SurLAvenue(b, 14f, tourne);
                Tri(true); u.gpuResidentDrawerEnableOcclusionCullingInCameras = true; await b.Image(120); // les variantes se préparent avant la mesure
                bool actif = TriActif; Tri(false); await b.Image(5);
                b.Vrai("le tri tourne vraiment, puis s'arrête", actif && !TriActif || UnityEditor.Rendering.EditorGraphicsSettings.batchRendererGroupShaderStrippingMode != BatchRendererGroupStrippingMode.KeepAll, $"{actif}, {TriActif}");
                await m.Comparer($"Tri par la carte, {nom}", v => { Tri(v); u.gpuResidentDrawerEnableOcclusionCullingInCameras = false; }, 3, 1f);
                await m.Comparer($"Tri et objets cachés, {nom}", v => { Tri(v); u.gpuResidentDrawerEnableOcclusionCullingInCameras = v; }, 3, 1f);
            }
        }
        finally { u.gpuResidentDrawerMode = mode; u.gpuResidentDrawerEnableOcclusionCullingInCameras = cache; telephone.renderingMode = chemin; }
    }
}
