using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Sonné : l'image devient floue et les couleurs se séparent un peu, puis tout revient. Ajouté tout seul au personnage par ReactionChocs.
/// </summary>
[DisallowMultipleComponent]
public class VisionTrouble : MonoBehaviour
{
    [Tooltip("Flou au plus fort, de 0 à 1.")] [Range(0f, 1f)] [SerializeField] private float flou = 0.9f;
    [Tooltip("Décoché : jamais de flou (confort).")] [SerializeField] private bool actif = true;

    /// <summary>Force actuelle, de 0 à 1.</summary>
    public float Force { get; private set; }

    private Volume volume, neutre;
    private VolumeProfile profil, sansEffet;
    private UniversalAdditionalCameraData image;
    private bool avant;
    private DepthOfField net;
    private float voulue, retour = 1f;

    /// <summary>force : 0 à 1 ; dure tant de secondes, puis s'efface en « retour » secondes.</summary>
    public void Troubler(float force, float duree, float retour = 1f)
    {
        voulue = Mathf.Max(voulue, Mathf.Clamp01(force));
        fin = Mathf.Max(fin, Time.time + duree);
        this.retour = Mathf.Max(0.1f, retour);
    }
    private float fin;

    private void Creer()
    {
        var o = new GameObject("Vision trouble") { hideFlags = HideFlags.DontSave };
        o.transform.SetParent(transform, false);
        volume = o.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 50f;
        profil = ScriptableObject.CreateInstance<VolumeProfile>();
        net = profil.Add<DepthOfField>(true);
        net.mode.Override(DepthOfFieldMode.Gaussian);
        net.gaussianStart.Override(0f);
        net.gaussianMaxRadius.Override(1f);
        net.highQualitySampling.Override(true);
        profil.Add<ChromaticAberration>(true).intensity.Override(0.35f);
        profil.Add<Vignette>(true).intensity.Override(0.42f);
        volume.sharedProfile = profil;
        // La caméra du jeu n'utilise pas les effets d'image : on les allume seulement pendant ce temps, sans changer les couleurs
        neutre = o.AddComponent<Volume>();
        neutre.isGlobal = true;
        neutre.priority = 49f;
        sansEffet = ScriptableObject.CreateInstance<VolumeProfile>();
        sansEffet.Add<Bloom>(true).intensity.Override(0f);
        sansEffet.Add<Tonemapping>(true).mode.Override(TonemappingMode.None);
        sansEffet.Add<Vignette>(true).intensity.Override(0f);
        neutre.sharedProfile = sansEffet;
    }

    private void Allumer(bool visible)
    {
        volume.enabled = neutre.enabled = visible;
        if (visible)
        {
            var c = OeilDuJoueur.Camera;
            image = c != null ? c.GetUniversalAdditionalCameraData() : null;
            if (image == null) return;
            avant = image.renderPostProcessing;
            image.renderPostProcessing = true;
        }
        else if (image != null) { image.renderPostProcessing = avant; image = null; }
    }

    private void Update()
    {
        if (Time.time >= fin) voulue = 0f;
        Force = Mathf.MoveTowards(Force, actif ? voulue : 0f, Time.deltaTime / (Force < voulue ? 0.08f : retour));
        bool visible = Force > 0.001f;
        if (volume == null) { if (!visible) return; Creer(); volume.enabled = false; }
        if (volume.enabled != visible || (visible && image == null)) Allumer(visible);
        if (!visible) return;
        // Le flou va et vient, comme les yeux qui cherchent à faire le point
        float onde = 0.85f + 0.15f * Mathf.Sin(Time.time * 3.1f);
        volume.weight = Mathf.Clamp01(Force * 1.3f);
        net.gaussianEnd.Override(Mathf.Lerp(60f, 1.5f, Mathf.Sqrt(Force) * flou * onde));
    }

    private void OnDisable() { Force = voulue = 0f; if (volume != null && volume.enabled) Allumer(false); }
    private void OnDestroy() { if (profil != null) Destroy(profil); if (sansEffet != null) Destroy(sansEffet); }
}
