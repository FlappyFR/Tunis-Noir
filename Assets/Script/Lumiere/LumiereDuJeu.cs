using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Pose la fiche de qualité choisie sur le rendu, et rend les réglages du projet en partant. Le fichier URP n'est jamais enregistré : seules ses valeurs en mémoire changent pendant le jeu.
/// </summary>
[DefaultExecutionOrder(-995)]
[AddComponentMenu("")] // créé tout seul
public class LumiereDuJeu : MonoBehaviour
{
    public static NiveauLumiere Niveau { get; private set; } = NiveauLumiere.Moyenne;
    public static QualiteLumiere Qualite => QualiteLumiere.De(Niveau);
    /// <summary>Le niveau vient de changer.</summary>
    public static event Action<NiveauLumiere> Change;
    private static LumiereDuJeu instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() { instance = null; Change = null; Niveau = NiveauLumiere.Moyenne; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)] private static void Creer() { instance = new GameObject("Lumière du jeu").AddComponent<LumiereDuJeu>(); DontDestroyOnLoad(instance.gameObject); }

    private struct Avant { public float distance, bord; public int cascades, taille; public HDRColorBufferPrecision hdr; public bool imageHdr, reflets; public int msaa; }
    private UniversalRenderPipelineAsset rendu;
    private Avant avant; private bool refletsLus;

    private void Awake() => Appliquer();
    private void OnDestroy() => Rendre();

    public static void Choisir(NiveauLumiere n)
    {
        if (n == Niveau && instance != null && instance.rendu != null) return;
        Niveau = n;
        if (instance != null) instance.Appliquer();
        Change?.Invoke(n);
    }

    private void Appliquer()
    {
        if (GraphicsSettings.currentRenderPipeline is not UniversalRenderPipelineAsset u) return;
        if (rendu != u)
        {
            Rendre();
            rendu = u;
            avant = new Avant { distance = u.shadowDistance, bord = u.cascadeBorder, cascades = u.shadowCascadeCount, taille = u.mainLightShadowmapResolution, hdr = u.hdrColorBufferPrecision, imageHdr = u.supportsHDR, msaa = u.msaaSampleCount };
        }
        if (!refletsLus) (avant.reflets, refletsLus) = (QualitySettings.realtimeReflectionProbes, true);
        var q = Qualite;
        u.shadowDistance = q.distance;
        u.shadowCascadeCount = q.cascades;
        u.cascadeBorder = BordDe(q);
        u.mainLightShadowmapResolution = q.tailleDeLOmbre;
        u.supportsHDR = true;
        u.hdrColorBufferPrecision = q.hdr64 ? HDRColorBufferPrecision._64Bits : HDRColorBufferPrecision._32Bits;
        u.msaaSampleCount = 1;
        QualitySettings.realtimeReflectionProbes = true; // sans quoi Unity ignore les sondes en silence
        soleil = null;
    }

    private Light soleil;
    // Les bords doux se règlent sur la lumière elle-même : URP n'a pas de réglage général modifiable
    private void Update()
    {
        var l = RenderSettings.sun;
        if (l == null || l == soleil) return;
        soleil = l;
        l.GetUniversalAdditionalLightData().softShadowQuality = Qualite.bords;
        GroupesLumiere.Mettre(l, GroupesLumiere.Tous);
    }

    /// <summary>La part de la dernière cascade qui s'efface, pour que l'ombre finisse sur les derniers mètres voulus.</summary>
    public static float BordDe(QualiteLumiere q) => Mathf.Clamp01(q.effacement / q.distance);

    private void Rendre()
    {
        if (rendu == null) return;
        (rendu.shadowDistance, rendu.cascadeBorder, rendu.shadowCascadeCount, rendu.mainLightShadowmapResolution) = (avant.distance, avant.bord, avant.cascades, avant.taille);
        (rendu.hdrColorBufferPrecision, rendu.supportsHDR, rendu.msaaSampleCount) = (avant.hdr, avant.imageHdr, avant.msaa);
        if (refletsLus) QualitySettings.realtimeReflectionProbes = avant.reflets;
        refletsLus = false;
        rendu = null;
    }
}
