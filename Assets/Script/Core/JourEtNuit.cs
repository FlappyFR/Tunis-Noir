using System;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Le soleil suit HeureJeu : les ombres tournent, le ciel rougit, la nuit tombe, la lune prend le relais. Se place tout seul dans chaque scène
/// qui a un soleil. À 10 h, la lumière vient du même côté que dans la scène d'origine. Aucune météo ici.
/// </summary>
[DefaultExecutionOrder(-990)] // juste après l'horloge
[DisallowMultipleComponent]
public class JourEtNuit : MonoBehaviour
{
    /// <summary>Faux : la lumière de la scène ne bouge plus et redevient celle d'origine.</summary>
    public static bool Actif { get; set; } = true;
    public static JourEtNuit DeLaScene { get; private set; }
    /// <summary>La nuit tombe (vrai) ou le jour se lève (faux) : lampadaires, vitrines, phares.</summary>
    public static event Action<bool> NuitChange;
    public static bool FaitNuit { get; private set; }
    /// <summary>CielMeteo dessine le ciel : ici on ne garde que le soleil et la lune.</summary>
    internal static bool CielPris { get; set; }
    public Light Soleil => soleil;
    /// <summary>Le ciel de la scène, tel qu'il était avant nous.</summary>
    internal Material CielDOrigine => cielDOrigine;
    /// <summary>Vers le vrai soleil, même sous l'horizon.</summary>
    public Vector3 VersLeSoleil { get; private set; }

    private const float Latitude = 36.8f, MidiSolaire = 12.2f; // Tunis

    private Light soleil;
    private Quaternion rotation0;
    private float force0, decalage, ambiance0, reflets0, angleDuCiel = 999f;
    private Color couleur0, ciel0, horizon0, sol0, lumiere0;
    private Material ciel, cielDOrigine;
    private bool applique;

    /// <summary>Hauteur du soleil, en degrés. Négatif : sous l'horizon.</summary>
    public float Hauteur { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Vider() { DeLaScene = null; NuitChange = null; FaitNuit = false; Actif = true; CielPris = false; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Lancer()
    {
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= NouvelleScene;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += NouvelleScene;
        SInstaller();
    }

    private static void NouvelleScene(UnityEngine.SceneManagement.Scene s, UnityEngine.SceneManagement.LoadSceneMode m) => SInstaller();

    private static void SInstaller()
    {
        if (DeLaScene != null) return;
        var l = RenderSettings.sun;
        if (l == null) foreach (var x in FindObjectsByType<Light>(FindObjectsInactive.Exclude)) if (x.type == LightType.Directional && (l == null || x.intensity > l.intensity)) l = x;
        if (l == null) return;
        DeLaScene = new GameObject("Jour et nuit").AddComponent<JourEtNuit>();
        DeLaScene.Prendre(l);
    }

    private void Prendre(Light l)
    {
        soleil = l;
        (rotation0, force0, couleur0) = (l.transform.rotation, l.intensity, l.useColorTemperature ? l.color * Mathf.CorrelatedColorTemperatureToRGB(l.colorTemperature) : l.color);
        (ambiance0, reflets0, ciel0, horizon0, sol0, lumiere0) = (RenderSettings.ambientIntensity, RenderSettings.reflectionIntensity, RenderSettings.ambientSkyColor, RenderSettings.ambientEquatorColor, RenderSettings.ambientGroundColor, RenderSettings.ambientLight);
        Vector3 d = -(rotation0 * Vector3.forward);
        Place(10f, 1, out _, out float azimut);
        decalage = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg - azimut;
        cielDOrigine = RenderSettings.skybox;
        if (cielDOrigine != null && cielDOrigine.HasProperty("_Exposure")) ciel = new Material(cielDOrigine) { name = "Ciel (copie)", hideFlags = HideFlags.HideAndDontSave };
    }

    /// <summary>Vraie place du soleil à Tunis à cette heure-là : hauteur et azimut depuis le nord, en degrés.</summary>
    public static void Place(float heure, int jour, out float hauteur, out float azimut)
    {
        float declinaison = -23.44f * Mathf.Cos(2f * Mathf.PI * (Climat.JourDeLAnnee(jour) + 10) / 365f) * Mathf.Deg2Rad, h = 15f * (heure - MidiSolaire) * Mathf.Deg2Rad, l = Latitude * Mathf.Deg2Rad;
        float s = Mathf.Sin(l) * Mathf.Sin(declinaison) + Mathf.Cos(l) * Mathf.Cos(declinaison) * Mathf.Cos(h);
        hauteur = Mathf.Asin(s) * Mathf.Rad2Deg;
        azimut = Mathf.Atan2(-Mathf.Sin(h) * Mathf.Cos(declinaison), Mathf.Sin(declinaison) * Mathf.Cos(l) - Mathf.Cos(declinaison) * Mathf.Sin(l) * Mathf.Cos(h)) * Mathf.Rad2Deg;
    }

    /// <summary>Lever et coucher du soleil ce jour-là, en heures.</summary>
    public static (float lever, float coucher) LeverEtCoucher(int jour)
    {
        float declinaison = -23.44f * Mathf.Cos(2f * Mathf.PI * (Climat.JourDeLAnnee(jour) + 10) / 365f) * Mathf.Deg2Rad;
        float demi = Mathf.Acos(Mathf.Clamp((Mathf.Sin(-0.83f * Mathf.Deg2Rad) - Mathf.Sin(Latitude * Mathf.Deg2Rad) * Mathf.Sin(declinaison)) / (Mathf.Cos(Latitude * Mathf.Deg2Rad) * Mathf.Cos(declinaison)), -1f, 1f)) * Mathf.Rad2Deg / 15f;
        return (MidiSolaire - demi, MidiSolaire + demi);
    }

    private void Update()
    {
        if (soleil == null) { DeLaScene = null; Destroy(gameObject); return; }
        if (!Actif) { if (applique) Rendre(); return; }
        Place(HeureJeu.Heure, HeureJeu.Jour, out float h, out float azimut);
        Hauteur = h;
        VersLeSoleil = -(Quaternion.Euler(h, azimut + decalage + 180f, 0f) * Vector3.forward);
        applique = true;
        bool nuit = FaitNuit ? h < 1f : h < -1.5f;
        if (nuit != FaitNuit) { FaitNuit = nuit; NuitChange?.Invoke(nuit); }

        float jour = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-3f, 14f, h)), clair = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-9f, 8f, h)), rouge = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1f, 22f, h));
        if (h > -4f)
        {
            soleil.transform.rotation = Quaternion.Euler(Mathf.Max(h, 1.2f), azimut + decalage + 180f, 0f);
            soleil.intensity = force0 * jour;
            soleil.color = Color.Lerp(couleur0, couleur0 * new Color(1f, 0.56f, 0.28f), rouge);
        }
        else
        {
            // La lune, à l'opposé, bien plus faible
            soleil.transform.rotation = Quaternion.Euler(Mathf.Clamp(20f - h * 0.6f, 25f, 60f), azimut + decalage, 0f);
            soleil.intensity = force0 * 0.075f * Mathf.InverseLerp(-4f, -12f, h);
            soleil.color = new Color(0.62f, 0.74f, 1f);
        }
        Color teinte = Color.Lerp(new Color(0.075f, 0.095f, 0.15f), Color.Lerp(Color.white, new Color(1f, 0.82f, 0.68f), rouge), clair);
        (RenderSettings.ambientSkyColor, RenderSettings.ambientEquatorColor, RenderSettings.ambientGroundColor, RenderSettings.ambientLight) = (ciel0 * teinte, horizon0 * teinte, sol0 * teinte, lumiere0 * teinte);
        RenderSettings.reflectionIntensity = reflets0 * Mathf.Lerp(0.05f, 1f, clair);
        if (RenderSettings.ambientMode == AmbientMode.Skybox) RenderSettings.ambientIntensity = ambiance0 * Mathf.Lerp(0.6f, 1f, clair);
        if (ciel == null || CielPris) return;
        if (RenderSettings.skybox != ciel) RenderSettings.skybox = ciel;
        ciel.SetFloat("_Exposure", cielDOrigine.GetFloat("_Exposure") * Mathf.Lerp(0.035f, 1f, clair));
        // L'ambiance prise dans le ciel ne se refait que quand il a vraiment changé
        if (Mathf.Abs(h - angleDuCiel) < (h is > -12f and < 15f ? 1.5f : 6f)) return;
        angleDuCiel = h;
        if (RenderSettings.ambientMode == AmbientMode.Skybox) DynamicGI.UpdateEnvironment();
    }

    private void Rendre()
    {
        applique = false;
        (soleil.transform.rotation, soleil.intensity, soleil.color) = (rotation0, force0, couleur0);
        (RenderSettings.ambientSkyColor, RenderSettings.ambientEquatorColor, RenderSettings.ambientGroundColor, RenderSettings.ambientLight) = (ciel0, horizon0, sol0, lumiere0);
        (RenderSettings.ambientIntensity, RenderSettings.reflectionIntensity, angleDuCiel) = (ambiance0, reflets0, 999f);
        if (ciel != null) RenderSettings.skybox = cielDOrigine;
        if (RenderSettings.ambientMode == AmbientMode.Skybox) DynamicGI.UpdateEnvironment();
        if (FaitNuit) { FaitNuit = false; NuitChange?.Invoke(false); }
    }

    private void OnDestroy() { if (ciel != null) Destroy(ciel); }
}
