using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

/// <summary>
/// Petit écran noir au lancement. Le temps est arrêté pendant que tout se prépare : shaders, textures, sol sous le joueur.
/// Puis le jeu tourne quelques images derrière l'écran, le temps que les corps se posent, et l'image apparaît en fondu.
/// </summary>
[DefaultExecutionOrder(-10000)]
[AddComponentMenu("")] // créé tout seul
public class EcranDeChargement : MonoBehaviour
{
    // Au plus long, il laisse jouer quand même
    private const float dureeMaximum = 12f, dureeMinimum = 0.6f, attenteDuSol = 3f, tempsPourSePoser = 0.5f, fondu = 0.45f, tempsParImage = 0.03f;
    private const int coteImage = 256;

    /// <summary>L'écran cache encore le jeu.</summary>
    public static bool EnCours { get; private set; }
    /// <summary>Temps qu'il a fallu, en secondes, et nombre de matières préparées (essais).</summary>
    public static float Duree { get; private set; }
    public static int Matieres { get; private set; }
    /// <summary>Un sol a été trouvé sous le joueur.</summary>
    public static bool SolTrouve { get; private set; }

    private CanvasGroup voile;
    private RectTransform barre;
    private float tempsAvant = 1f;
    private bool sonAvant;
    private Mesh cube;
    private Camera oeil;
    private RenderTexture petite;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Vider() { EnCours = SolTrouve = false; Duree = 0f; Matieres = 0; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Creer()
    {
#if UNITY_EDITOR
        CompilerAvantDAfficher();
        // Les essais préparent leur scène eux-mêmes
        if (UnityEditor.SessionState.GetString("TunisNoir.Essais.Filtre", "") != "") return;
#endif
        Lancer();
    }

    /// <summary>Montre l'écran et prépare la scène.</summary>
    public static EcranDeChargement Lancer()
    {
        var e = new GameObject("Écran de chargement") { layer = 5 }.AddComponent<EcranDeChargement>();
        DontDestroyOnLoad(e.gameObject);
        return e;
    }

#if UNITY_EDITOR
    // Dans l'éditeur, un shader pas encore compilé s'affiche en bleu. Pendant le jeu, on attend qu'il soit prêt au lieu de montrer ce bleu.
    private static void CompilerAvantDAfficher()
    {
        UnityEditor.ShaderUtil.allowAsyncCompilation = false;
    }

    // Hors du jeu, l'éditeur reprend son propre réglage
    [UnityEditor.InitializeOnLoadMethod]
    private static void RendreLeReglage() => UnityEditor.EditorApplication.playModeStateChanged += etat =>
    {
        if (etat == UnityEditor.PlayModeStateChange.EnteredEditMode) UnityEditor.ShaderUtil.allowAsyncCompilation = UnityEditor.EditorSettings.asyncShaderCompilation;
    };
#endif

    private void Awake()
    {
        EnCours = true;
        (tempsAvant, sonAvant) = (Time.timeScale > 0f ? Time.timeScale : 1f, AudioListener.pause);
        Time.timeScale = 0f;
        AudioListener.pause = true;
        var toile = gameObject.AddComponent<Canvas>();
        toile.renderMode = RenderMode.ScreenSpaceOverlay;
        toile.sortingOrder = 32000;
        var echelle = gameObject.AddComponent<CanvasScaler>();
        echelle.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        echelle.referenceResolution = new Vector2(1920f, 1080f);
        echelle.matchWidthOrHeight = 1f;
        voile = gameObject.AddComponent<CanvasGroup>();
        InterfaceJeu.Etendre(InterfaceJeu.Rectangle("Noir", transform, Vector2.zero, Vector2.zero, Vector2.zero, Color.black).rectTransform);
        var fond = InterfaceJeu.Rectangle("Fond", transform, new Vector2(0.5f, 0f), new Vector2(0f, 90f), new Vector2(260f, 2f), new Color(1f, 1f, 1f, 0.12f));
        barre = InterfaceJeu.Rectangle("Avance", fond.transform, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(0f, 2f), new Color(1f, 1f, 1f, 0.75f)).rectTransform;
    }

    private void Avancer(float part) => barre.sizeDelta = new Vector2(260f * Mathf.Clamp01(part), 2f);

    private IEnumerator Start()
    {
        float debut = Time.realtimeSinceStartup;
        bool Trop() => Time.realtimeSinceStartup - debut > dureeMaximum;
        // Deux images : les autres scripts créent leurs objets
        yield return null;
        yield return null;
        Avancer(0.1f);

        // 1. Chaque matière de la scène est dessinée une fois, hors de l'écran : son shader et ses textures sont alors prêts
        PreparerLOeil();
        var lot = Trouver();
        Matieres = lot.Count;
        for (int i = 0; i < lot.Count && !Trop();)
        {
            float t0 = Time.realtimeSinceStartup;
            do
            {
                for (int k = 0; k < 24 && i < lot.Count; k++, i++) Montrer(lot[i], k);
                Dessiner();
            } while (i < lot.Count && Time.realtimeSinceStartup - t0 < tempsParImage);
            Avancer(Mathf.Lerp(0.1f, 0.6f, i / (float)lot.Count));
            yield return null;
        }

        // 2. Un tour sur place depuis la caméra du joueur : les vrais objets, leurs ombres, leurs textures
        var vue = Camera.main;
        for (int i = 0; i < 8 && vue != null && !Trop(); i++)
        {
            oeil.transform.SetPositionAndRotation(vue.transform.position, Quaternion.Euler(8f, vue.transform.eulerAngles.y + i * 45f, 0f));
            oeil.farClipPlane = vue.farClipPlane;
            oeil.cullingMask = vue.cullingMask;
            Dessiner();
            Avancer(Mathf.Lerp(0.6f, 0.85f, (i + 1) / 8f));
            yield return null;
        }
        while (EncoreDuTravail() && !Trop()) yield return null;

        // 3. Le sol sous le joueur doit exister avant qu'il ne tombe dessus
        Physics.SyncTransforms();
        float attente = Time.realtimeSinceStartup;
        var joueur = FindAnyObjectByType<CommandesJoueur>();
        while (joueur != null && !(SolTrouve = SolSous(joueur.transform)) && Time.realtimeSinceStartup - attente < attenteDuSol) yield return null;
        while (Time.realtimeSinceStartup - debut < dureeMinimum) yield return null;
        Avancer(0.95f);

        // 4. Le jeu tourne derrière l'écran : les voitures se posent sur leurs roues, les passants prennent leur pose
        Time.timeScale = tempsAvant;
        float pose = 0f;
        while (pose < tempsPourSePoser && !Trop()) { pose += Time.deltaTime; yield return null; }
        Avancer(1f);
        AudioListener.pause = sonAvant;
        Duree = Time.realtimeSinceStartup - debut;
        EnCours = false;
        for (float t = 0f; t < fondu; t += Mathf.Min(Time.unscaledDeltaTime, 0.05f))
        {
            voile.alpha = 1f - Mathf.SmoothStep(0f, 1f, t / fondu);
            yield return null;
        }
        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        if (oeil != null) Destroy(oeil.gameObject);
        if (petite != null) petite.Release();
        if (!EnCours) return;
        // Coupé en route : le jeu ne reste pas arrêté
        EnCours = false;
        Time.timeScale = tempsAvant;
        AudioListener.pause = sonAvant;
    }

    private static bool SolSous(Transform joueur)
    {
        foreach (var t in Physics.RaycastAll(joueur.position + Vector3.up * 1f, Vector3.down, 60f, ~0, QueryTriggerInteraction.Ignore))
            if (!t.collider.transform.IsChildOf(joueur)) return true;
        return false;
    }

    private static bool EncoreDuTravail()
    {
#if UNITY_EDITOR
        if (UnityEditor.ShaderUtil.anythingCompiling) return true;
#endif
        return Texture.streamingTextureLoadingCount > 0 || Texture.streamingTexturePendingLoadCount > 0;
    }

    private void PreparerLOeil()
    {
        var o = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube = o.GetComponent<MeshFilter>().sharedMesh;
        Destroy(o);
        petite = new RenderTexture(coteImage, coteImage, 24, RenderTextureFormat.DefaultHDR);
        oeil = new GameObject("Oeil du chargement").AddComponent<Camera>();
        oeil.enabled = false;
        oeil.targetTexture = petite;
        oeil.nearClipPlane = 0.1f;
        oeil.farClipPlane = 30f;
        if (Camera.main != null) oeil.transform.position = Camera.main.transform.position;
    }

    // Les matières de tout ce qui peut s'afficher, y compris les objets encore cachés et les prefabs déjà chargés
    private static List<Material> Trouver()
    {
        var vues = new HashSet<Material>();
        foreach (var r in Resources.FindObjectsOfTypeAll<Renderer>())
            foreach (var m in r.sharedMaterials)
                if (m != null && m.shader != null && m.shader.isSupported) vues.Add(m);
        return new List<Material>(vues);
    }

    private void Montrer(Material m, int place)
    {
        Vector3 p = oeil.transform.TransformPoint(new Vector3((place % 6 - 2.5f) * 0.5f, (place / 6 - 1.5f) * 0.5f, 4f));
        var reglage = new RenderParams(m) { camera = oeil, shadowCastingMode = ShadowCastingMode.On, receiveShadows = true, worldBounds = new Bounds(p, Vector3.one) };
        Graphics.RenderMesh(reglage, cube, 0, Matrix4x4.TRS(p, oeil.transform.rotation, Vector3.one * 0.35f));
    }

    private void Dessiner()
    {
        var demande = new RenderPipeline.StandardRequest { destination = petite };
        if (RenderPipeline.SupportsRenderRequest(oeil, demande)) RenderPipeline.SubmitRenderRequest(oeil, demande);
    }
}
