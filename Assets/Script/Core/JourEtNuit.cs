using System;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Le soleil suit HeureJeu : les ombres tournent, le ciel rougit, la nuit tombe, la lune prend le relais. Se place tout seul dans chaque scène
/// qui a un soleil. À 10 h, la lumière vient du même côté que dans la scène d'origine. Aucune météo ici. La course, la force et la couleur viennent de Astres.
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
    /// <summary>Vers la lune, même couchée, sa hauteur en degrés, et sa force (0 le jour, à la nouvelle lune ou couchée).</summary>
    public Vector3 VersLaLune { get; private set; }
    public float HauteurLune { get; private set; }
    public float ClairDeLune { get; private set; }
    /// <summary>Le nord de la scène, en degrés autour de la verticale (docs/CIEL.md, partie 3).</summary>
    public float Nord => decalage;

    // L'ambiance sans rebonds calculés : le ciel, l'horizon, et un sol de la teinte claire des murs, à 60 % de la force du ciel (docs/LUMIERE.md, partie 4)
    private static readonly Color CielClair = new Color(0.55f, 0.60f, 0.68f), HorizonClair = new Color(0.45f, 0.44f, 0.42f), TeinteDesMurs = new Color(1f, 0.93f, 0.82f);
    private AmbientMode mode0;

    private Light soleil;
    private Quaternion rotation0;
    private float force0, decalage, ambiance0, reflets0, angleDuCiel = 999f;
    private Color couleur0, ciel0, horizon0, sol0, lumiere0;
    private Material ciel, cielDOrigine;
    private bool applique, temperature0;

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
        (rotation0, force0, couleur0, temperature0) = (l.transform.rotation, l.intensity, l.color, l.useColorTemperature);
        (ambiance0, reflets0, ciel0, horizon0, sol0, lumiere0) = (RenderSettings.ambientIntensity, RenderSettings.reflectionIntensity, RenderSettings.ambientSkyColor, RenderSettings.ambientEquatorColor, RenderSettings.ambientGroundColor, RenderSettings.ambientLight);
        Vector3 d = -(rotation0 * Vector3.forward);
        Place(10f, 1, out _, out float azimut);
        decalage = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg - azimut;
        if (Mathf.Abs(Mathf.DeltaAngle(decalage, 0f)) < 4f) decalage = 0f; // une scène orientée au nord : le vrai soleil, sans correction
        mode0 = RenderSettings.ambientMode;
        cielDOrigine = RenderSettings.skybox;
        if (cielDOrigine != null && cielDOrigine.HasProperty("_Exposure")) ciel = new Material(cielDOrigine) { name = "Ciel (copie)", hideFlags = HideFlags.HideAndDontSave };
    }

    /// <summary>Vraie place du soleil à Tunis à cette heure-là : hauteur et azimut depuis le nord, en degrés.</summary>
    public static void Place(float heure, int jour, out float hauteur, out float azimut)
    {
        var (h, a) = Astres.Place(heure, Climat.JourDeLAnnee(jour));
        (hauteur, azimut) = ((float)h, (float)a);
    }

    /// <summary>Lever et coucher du soleil ce jour-là, en heures.</summary>
    public static (float lever, float coucher) LeverEtCoucher(int jour)
    {
        var (lever, coucher) = Astres.LeverEtCoucher(Climat.JourDeLAnnee(jour));
        return ((float)lever, (float)coucher);
    }

    private void Update()
    {
        if (soleil == null) { DeLaScene = null; Destroy(gameObject); return; }
        if (!Actif) { if (applique) Rendre(); return; }
        Place(HeureJeu.Heure, HeureJeu.Jour, out float h, out float azimut);
        Hauteur = h;
        VersLeSoleil = -(Quaternion.Euler(h, azimut + decalage + 180f, 0f) * Vector3.forward);
        int jourAn = Climat.JourDeLAnnee(HeureJeu.Jour); var (hl, al) = Astres.Lune(HeureJeu.Heure, jourAn, Lune.Age);
        HauteurLune = (float)hl; VersLaLune = -(Quaternion.Euler(HauteurLune, (float)al + decalage + 180f, 0f) * Vector3.forward); ClairDeLune = Astres.ClairDeLune(h, HauteurLune, Lune.Age);
        applique = true;
        bool nuit = FaitNuit ? h < 1f : h < -1.5f;
        if (nuit != FaitNuit) { FaitNuit = nuit; NuitChange?.Invoke(nuit); }

        float clair = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-9f, 8f, h)), rouge = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1f, 22f, h));
        // Une seule lumière : le soleil, puis la vraie lune. Elle change de côté pendant qu'elle est à zéro
        soleil.transform.rotation = Astres.Lune(h) ? Quaternion.Euler(Mathf.Max(HauteurLune, 3f), (float)al + decalage + 180f, 0f) : Quaternion.Euler(Mathf.Max(h, 1.2f), azimut + decalage + 180f, 0f);
        soleil.intensity = Astres.Lune(h) ? ClairDeLune : Astres.Force(h);
        soleil.useColorTemperature = false;
        soleil.color = Mathf.CorrelatedColorTemperatureToRGB(Astres.Couleur(h)).gamma;
        Color teinte = Color.Lerp(new Color(0.20f, 0.24f, 0.33f), Color.Lerp(Color.white, new Color(1f, 0.82f, 0.68f), rouge), clair);
        RenderSettings.ambientMode = AmbientMode.Trilight;
        Color haut = CielClair * teinte;
        (RenderSettings.ambientSkyColor, RenderSettings.ambientEquatorColor, RenderSettings.ambientGroundColor, RenderSettings.ambientLight) = (haut, HorizonClair * teinte, Sol(haut), haut);
        RenderSettings.reflectionIntensity = reflets0 * Mathf.Lerp(0.05f, 1f, clair);
        if (ciel == null || CielPris) return;
        if (RenderSettings.skybox != ciel) RenderSettings.skybox = ciel;
        ciel.SetFloat("_Exposure", cielDOrigine.GetFloat("_Exposure") * Mathf.Lerp(0.035f, 1f, clair));
        // Les reflets pris dans le ciel ne se refont que quand il a vraiment changé
        if (Mathf.Abs(h - angleDuCiel) < (h is > -12f and < 15f ? 1.5f : 6f)) return;
        angleDuCiel = h;
        DynamicGI.UpdateEnvironment();
    }

    /// <summary>La lumière que le sol et les murs renvoient : 60 % de celle du ciel, dans la teinte des murs.</summary>
    public static Color Sol(Color ciel) { Color c = ciel.linear; float f = 0.6f * (0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b) / (0.2126f * TeinteDesMurs.r + 0.7152f * TeinteDesMurs.g + 0.0722f * TeinteDesMurs.b); c = (TeinteDesMurs * f).gamma; c.a = 1f; return c; }

    private void Rendre()
    {
        applique = false;
        RenderSettings.ambientMode = mode0;
        (soleil.transform.rotation, soleil.intensity, soleil.color, soleil.useColorTemperature) = (rotation0, force0, couleur0, temperature0);
        (RenderSettings.ambientSkyColor, RenderSettings.ambientEquatorColor, RenderSettings.ambientGroundColor, RenderSettings.ambientLight) = (ciel0, horizon0, sol0, lumiere0);
        (RenderSettings.ambientIntensity, RenderSettings.reflectionIntensity, angleDuCiel) = (ambiance0, reflets0, 999f);
        if (ciel != null) RenderSettings.skybox = cielDOrigine;
        if (RenderSettings.ambientMode == AmbientMode.Skybox) DynamicGI.UpdateEnvironment();
        if (FaitNuit) { FaitNuit = false; NuitChange?.Invoke(false); }
    }

    private void OnDestroy() { if (ciel != null) Destroy(ciel); }
}
