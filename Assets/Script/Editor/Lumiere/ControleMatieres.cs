using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// La clarté des matières (docs/LUMIERE.md, partie 13) : ce que chacune renvoie vraiment, sa texture multipliée par sa teinte. Rouge : trop claire. Bleu : trop sombre. Violet : ni métal ni autre chose.
/// Corrige seulement par la teinte. Ne touche jamais une texture, un fichier d'origine ni un véhicule.
/// </summary>
public class ControleMatieres : EditorWindow
{
    public const float Minimum = 0.03f, Maximum = 0.85f;
    /// <summary>À poser sur une matière voulue noire : le fond d'un trou, des cheveux. Le verre noir (écran, visière) est reconnu tout seul.</summary>
    public const string Exception = "HorsControle";

    public enum Avis { Juste, TropClaire, TropSombre, MetalFlou, NonMesuree }
    public struct Mesure { public Material matiere; public float clarte; public Avis avis; public bool intouchable; }

    [MenuItem("Tunis Noir/Lumière/Contrôle des matières")]
    private static void Ouvrir() => GetWindow<ControleMatieres>("Matières");

    // ------------------------------------------------------------------
    // Mesurer
    // ------------------------------------------------------------------

    private static readonly Dictionary<Texture, float> moyennes = new Dictionary<Texture, float>();

    /// <summary>Part de lumière que renvoie la texture en moyenne, sans ses parties transparentes.</summary>
    public static float Moyenne(Texture t)
    {
        if (t == null) return 1f;
        if (moyennes.TryGetValue(t, out float deja)) return deja;
        const int N = 64;
        var rt = RenderTexture.GetTemporary(N, N, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var avant = RenderTexture.active;
        Graphics.Blit(t, rt);
        RenderTexture.active = rt;
        var l = new Texture2D(N, N, TextureFormat.RGBA32, false);
        l.ReadPixels(new Rect(0, 0, N, N), 0, 0); l.Apply();
        RenderTexture.active = avant; RenderTexture.ReleaseTemporary(rt);
        float s = 0f, poids = 0f;
        foreach (var p in l.GetPixels()) { s += Clarte(p) * p.a; poids += p.a; }
        DestroyImmediate(l);
        return moyennes[t] = poids > 0f ? s / poids : 1f;
    }

    public static float Clarte(Color c) { c = c.linear; return 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b; }

    public static Mesure Mesurer(Material m)
    {
        var r = new Mesure { matiere = m, avis = Avis.NonMesuree, clarte = -1f };
        if (m == null) return r;
        string chemin = AssetDatabase.GetAssetPath(m);
        r.intouchable = !chemin.EndsWith(".mat") || chemin.Contains("ThirdParty") || chemin.Contains("/Vehicles/") || chemin.StartsWith("Packages");
        if (m.shader.name != "Universal Render Pipeline/Lit" || AssetDatabase.GetLabels(m).Contains(Exception)) return r;
        bool carte = m.GetTexture("_MetallicGlossMap") != null;
        float metal = m.GetFloat("_Metallic");
        r.clarte = Moyenne(m.GetTexture("_BaseMap")) * Clarte(m.GetColor("_BaseColor"));
        r.avis = !carte && metal is > 0f and < 1f ? Avis.MetalFlou
            : carte || metal >= 1f || m.IsKeywordEnabled("_EMISSION") || m.GetFloat("_Surface") > 0f ? Avis.Juste // métaux, lampes, vitres
            
            : r.clarte < Minimum && m.GetFloat("_Smoothness") >= 0.85f ? Avis.Juste // verre noir : il ne montre que ses reflets
            : r.clarte > Maximum ? Avis.TropClaire : r.clarte < Minimum ? Avis.TropSombre : Avis.Juste;
        return r;
    }

    /// <summary>Les matières du projet, hors fichiers d'origine.</summary>
    public static List<Mesure> DuProjet() => AssetDatabase.FindAssets("t:Material", new[] { "Assets" }).Select(AssetDatabase.GUIDToAssetPath).Where(p => p.EndsWith(".mat") && !p.Contains("ThirdParty"))
        .Select(AssetDatabase.LoadAssetAtPath<Material>).Where(m => m != null).Select(Mesurer).ToList();

    /// <summary>Les matières vues dans la scène ouverte.</summary>
    public static List<Mesure> DeLaScene() => FindObjectsByType<Renderer>(FindObjectsInactive.Exclude).SelectMany(r => r.sharedMaterials).Where(m => m != null).Distinct().Select(Mesurer).ToList();

    public static bool Faute(in Mesure m) => m.avis is Avis.TropClaire or Avis.TropSombre or Avis.MetalFlou;

    // ------------------------------------------------------------------
    // Corriger
    // ------------------------------------------------------------------

    /// <summary>Ramène la teinte dans les bornes, ou le métal à 0 ou 1. Faux : rien à faire ici (la texture elle-même est trop sombre, ou le fichier ne nous appartient pas).</summary>
    public static bool Corriger(in Mesure x)
    {
        if (x.intouchable || !Faute(x)) return false;
        var m = x.matiere;
        Undo.RecordObject(m, "Corriger la matière");
        if (x.avis == Avis.MetalFlou) m.SetFloat("_Metallic", m.GetFloat("_Metallic") >= 0.5f && x.clarte > Minimum ? 1f : 0f);
        var y = Mesurer(m);
        if (y.avis is Avis.TropClaire or Avis.TropSombre)
        {
            Color c = m.GetColor("_BaseColor"), l = c.linear;
            float but = y.avis == Avis.TropClaire ? 0.80f : 0.033f, k = but / Mathf.Max(0.0001f, y.clarte);
            // Un noir presque pur n'a plus de teinte à garder : on y ajoute un peu de gris
            Color n = k > 8f ? l + Color.white * ((but - y.clarte) / Mathf.Max(0.05f, Moyenne(m.GetTexture("_BaseMap")))) : l * k;
            n = new Color(Mathf.Clamp01(n.r), Mathf.Clamp01(n.g), Mathf.Clamp01(n.b)).gamma; n.a = c.a;
            m.SetColor("_BaseColor", n);
        }
        EditorUtility.SetDirty(m);
        return !Faute(Mesurer(m));
    }

    // ------------------------------------------------------------------
    // La fenêtre, et les couleurs dans la vue de la scène (rien n'est changé dans la scène)
    // ------------------------------------------------------------------

    private List<Mesure> liste = new List<Mesure>();
    private Vector2 ou;
    private Material rouge, bleu, violet;

    private void OnEnable() { SceneView.duringSceneGui += Peindre; Relire(); }
    private void OnDisable() { SceneView.duringSceneGui -= Peindre; DestroyImmediate(rouge); DestroyImmediate(bleu); DestroyImmediate(violet); SceneView.RepaintAll(); }
    private void OnHierarchyChange() => Relire();
    private void Relire() { moyennes.Clear(); liste = DeLaScene().Where(m => Faute(m)).OrderBy(m => m.avis).ToList(); Repaint(); SceneView.RepaintAll(); }

    private static Material Teinte(Color c) { var m = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = c, hideFlags = HideFlags.HideAndDontSave }; m.SetFloat("_ZTest", 4f); return m; }

    private void Peindre(SceneView v)
    {
        if (Event.current.type != EventType.Repaint || liste.Count == 0) return;
        if (rouge == null) (rouge, bleu, violet) = (Teinte(Color.red), Teinte(new Color(0.1f, 0.3f, 1f)), Teinte(Color.magenta));
        foreach (var f in FindObjectsByType<MeshFilter>(FindObjectsInactive.Exclude))
        {
            if (f.sharedMesh == null || !f.TryGetComponent<MeshRenderer>(out var r) || !r.enabled) continue;
            var ms = r.sharedMaterials;
            for (int i = 0; i < ms.Length && i < f.sharedMesh.subMeshCount; i++)
                foreach (var x in liste) if (x.matiere == ms[i]) { (x.avis == Avis.TropClaire ? rouge : x.avis == Avis.TropSombre ? bleu : violet).SetPass(0); Graphics.DrawMeshNow(f.sharedMesh, f.transform.localToWorldMatrix * Matrix4x4.Scale(Vector3.one * 1.001f), i); break; }
        }
    }

    private void OnGUI()
    {
        EditorGUILayout.HelpBox("Rouge : trop claire (plus de 85 %). Bleu : trop sombre (moins de 3 %). Violet : Metallic entre 0 et 1.", MessageType.Info);
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Relire la scène")) Relire();
            if (GUILayout.Button("Corriger les teintes")) { foreach (var m in liste) Corriger(m); AssetDatabase.SaveAssets(); Relire(); }
        }
        if (liste.Count == 0) { EditorGUILayout.LabelField("Rien à signaler."); return; }
        ou = EditorGUILayout.BeginScrollView(ou);
        foreach (var m in liste)
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.ObjectField(m.matiere, typeof(Material), false);
                GUILayout.Label($"{m.clarte:P0}, {m.avis}{(m.intouchable ? " (fichier d'origine)" : "")}", GUILayout.Width(220f));
            }
        EditorGUILayout.EndScrollView();
    }
}
