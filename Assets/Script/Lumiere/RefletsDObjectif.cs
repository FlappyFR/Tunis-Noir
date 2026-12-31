using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Reflets d'objectif, très légers (docs/LUMIERE.md, partie 7) : le soleil, et les pleins phares de face. Ils disparaissent dès que la source est cachée.</summary>
[DefaultExecutionOrder(180)]
[AddComponentMenu("")] // créé tout seul
public class RefletsDObjectif : MonoBehaviour
{
    public static bool Actif { get; set; } = true;
    private static readonly List<(Vector3 place, float force)> demandes = new List<(Vector3, float)>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() { Actif = true; demandes.Clear(); Allumes = 0; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)] private static void Creer() => DontDestroyOnLoad(new GameObject("Reflets d'objectif").AddComponent<RefletsDObjectif>().gameObject);
    public static int Allumes { get; private set; }

    /// <summary>De pleins phares regardent l'œil, à cette image. Les deux plus forts gagnent.</summary>
    public static void Phare(Vector3 place, float force) { if (Actif && force > 0.05f) demandes.Add((place, force)); }

    private LensFlareDataSRP forme;
    private LensFlareComponentSRP soleil;
    private readonly LensFlareComponentSRP[] phares = new LensFlareComponentSRP[2];

    private void Awake()
    {
        forme = ScriptableObject.CreateInstance<LensFlareDataSRP>();
        LensFlareDataElementSRP E(float ou, float taille, float n, Color c, SRPLensFlareType t) { var e = new LensFlareDataElementSRP { position = ou, uniformScale = taille, localIntensity = n, tint = c, flareType = t, blendMode = SRPLensFlareBlendMode.Additive, modulateByLightColor = false, fallOff = 0.8f, edgeOffset = 0.2f }; if (t == SRPLensFlareType.Polygon) (e.sideCount, e.sdfRoundness) = (7, 0.3f); return e; }
        forme.elements = new[]
        {
            E(0f, 1.6f, 0.35f, new Color(1f, 0.9f, 0.75f), SRPLensFlareType.Circle),
            E(0.6f, 0.18f, 0.10f, new Color(0.6f, 0.8f, 1f), SRPLensFlareType.Polygon),
            E(1.3f, 0.35f, 0.06f, new Color(1f, 0.7f, 0.5f), SRPLensFlareType.Polygon),
            E(1.7f, 0.12f, 0.10f, new Color(0.7f, 1f, 0.8f), SRPLensFlareType.Polygon),
        };
        for (int i = 0; i < 2; i++) { var o = new GameObject("Reflet de phare " + (i + 1)); o.transform.SetParent(transform, false); phares[i] = Poser(o, 0.6f, 0.12f); phares[i].enabled = false; }
    }
    private LensFlareComponentSRP Poser(GameObject o, float taille, float cache)
    {
        var f = o.AddComponent<LensFlareComponentSRP>();
        (f.lensFlareData, f.scale, f.useOcclusion, f.occlusionRadius, f.sampleCount, f.allowOffScreen, f.attenuationByLightShape, f.environmentOcclusion) = (forme, taille, true, cache, 24, false, false, true);
        (f.maxAttenuationDistance, f.maxAttenuationScale) = (120f, 120f);
        return f;
    }

    private void LateUpdate()
    {
        var s = RenderSettings.sun; Allumes = 0;
        if (s != null && (soleil == null || soleil.gameObject != s.gameObject)) { if (soleil != null) Destroy(soleil); soleil = s.GetComponent<LensFlareComponentSRP>(); if (soleil == null) soleil = Poser(s.gameObject, 1f, 0.35f); }
        if (soleil != null)
        {
            float h = JourEtNuit.Actif && JourEtNuit.DeLaScene != null ? JourEtNuit.DeLaScene.Hauteur : -90f;
            soleil.intensity = Actif && h > -1f ? 0.5f * Mathf.Clamp01((h + 1f) / 3f) * CielMeteo.Direct : 0f;
            soleil.enabled = soleil.intensity > 0.01f; if (soleil.enabled) Allumes++;
        }
        demandes.Sort((a, b) => b.force.CompareTo(a.force));
        for (int i = 0; i < 2; i++) { bool oui = i < demandes.Count; phares[i].enabled = oui; if (!oui) continue; Allumes++; phares[i].transform.position = demandes[i].place; phares[i].intensity = 0.5f * demandes[i].force; }
        demandes.Clear();
    }
    private void OnDestroy() { if (soleil != null) Destroy(soleil); Destroy(forme); }
}
