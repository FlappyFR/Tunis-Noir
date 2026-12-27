using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// La caméra du jeu n'utilise pas les effets d'image d'URP : chaque effet les demande ici quand il en a besoin, et les rend ensuite.
/// Pendant ce temps, un volume neutre annule ceux de la scène (Bloom, Tonemapping, Vignette) : les couleurs ne changent pas.
/// Plus personne ne demande rien : tout est éteint, coût nul.
/// </summary>
[DefaultExecutionOrder(310)]
[AddComponentMenu("")] // créé tout seul
public class EffetsImage : MonoBehaviour
{
    /// <summary>Priorité du volume neutre : les effets du jeu se mettent au-dessus.</summary>
    public const float Neutre = 49f;

    private static EffetsImage instance;
    private readonly HashSet<object> qui = new HashSet<object>();
    private Camera vue;
    private UniversalAdditionalCameraData image;
    private bool avant;
    private Volume neutre;
    private VolumeProfile profil;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Oublier() => instance = null;

    public static bool Allumes => instance != null && instance.image != null;

    /// <summary>oui : cet effet a besoin des effets d'image. non : il n'en a plus besoin.</summary>
    public static void Demander(object effet, bool oui)
    {
        if (instance == null)
        {
            if (!oui || !Application.isPlaying) return;
            instance = new GameObject("Effets d'image") { hideFlags = HideFlags.DontSave }.AddComponent<EffetsImage>();
            instance.Creer();
        }
        if (oui ? instance.qui.Add(effet) : instance.qui.Remove(effet)) instance.Appliquer();
    }

    /// <summary>Un volume qui couvre toute la scène, au-dessus du neutre. À détruire par celui qui le crée.</summary>
    public static Volume Volume(string nom, Transform parent, float priorite, out VolumeProfile profil)
    {
        var o = new GameObject(nom) { hideFlags = HideFlags.DontSave };
        if (parent != null) o.transform.SetParent(parent, false);
        var v = o.AddComponent<Volume>();
        v.isGlobal = true;
        v.priority = priorite;
        profil = ScriptableObject.CreateInstance<VolumeProfile>();
        v.sharedProfile = profil;
        return v;
    }

    private void Creer()
    {
        neutre = Volume("Neutre", transform, Neutre, out profil);
        profil.Add<Bloom>(true).intensity.Override(0f);
        profil.Add<Tonemapping>(true).mode.Override(TonemappingMode.None);
        profil.Add<Vignette>(true).intensity.Override(0f);
        profil.Add<MotionBlur>(true).intensity.Override(0f);
        neutre.enabled = false;
    }

    private void LateUpdate() { if (qui.Count > 0 && (image == null || OeilDuJoueur.Camera != vue)) Appliquer(); }

    private void Appliquer()
    {
        bool oui = qui.Count > 0;
        var c = oui ? OeilDuJoueur.Camera : null;
        if (image != null && c != vue) { image.renderPostProcessing = avant; image = null; }
        vue = c;
        neutre.enabled = oui;
        if (c == null || image != null) return;
        image = c.GetUniversalAdditionalCameraData();
        avant = image.renderPostProcessing;
        // Une caméra qui a déjà ses effets garde les siens
        neutre.enabled = !avant;
        image.renderPostProcessing = true;
    }

    private void OnDestroy()
    {
        if (image != null) image.renderPostProcessing = avant;
        if (profil != null) Destroy(profil);
    }
}
