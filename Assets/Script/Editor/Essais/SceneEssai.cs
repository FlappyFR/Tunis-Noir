using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Construit la scène d'essai (Assets/Scenes/Essai.unity) : un sol plat, le joueur, et les éléments ajoutés mécanique par mécanique.
/// Chaque élément est rangé sous un objet qui porte le nom de sa mécanique. Menu « Tunis Noir → Essais → Reconstruire la scène ».
/// </summary>
public static partial class SceneEssai
{
    private static string Dossier => LanceurEssais.Scene.Replace(".unity", "");

    [MenuItem("Tunis Noir/Essais/Reconstruire la scène d'essai", priority = 60)]
    public static void Reconstruire()
    {
        if (!Directory.Exists(Dossier)) { Directory.CreateDirectory(Dossier); AssetDatabase.Refresh(); }
        // Unity refuse d'écrire par-dessus une scène ouverte : si c'est elle, on la remplace
        bool ouverte = SceneManager.GetSceneByPath(LanceurEssais.Scene).isLoaded;
        if (ouverte)
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty) { Debug.LogWarning("La scène d'essai est ouverte et il reste des changements non enregistrés : enregistre-les ou ferme-la d'abord."); return; }
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }
        var active = SceneManager.GetActiveScene();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, ouverte ? NewSceneMode.Single : NewSceneMode.Additive);
        SceneManager.SetActiveScene(scene);
        try
        {
            Base();
            foreach (var m in typeof(SceneEssai).GetMethods(System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static))
                if (m.Name.StartsWith("Element") && m.GetParameters().Length == 0) m.Invoke(null, null);
            if (!EditorSceneManager.SaveScene(scene, LanceurEssais.Scene)) Debug.LogError("Scène d'essai non enregistrée.");
        }
        finally
        {
            if (!ouverte)
            {
                SceneManager.SetActiveScene(active);
                EditorSceneManager.CloseScene(scene, true);
            }
        }
    }

    private static void Base()
    {
        var soleil = new GameObject("Soleil").AddComponent<Light>();
        soleil.type = LightType.Directional;
        soleil.intensity = 1.6f;
        soleil.color = new Color(1f, 0.956f, 0.87f);
        soleil.shadows = LightShadows.Soft;
        soleil.transform.rotation = Quaternion.Euler(48f, 35f, 0f);
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.55f, 0.6f, 0.68f);
        RenderSettings.ambientEquatorColor = new Color(0.45f, 0.44f, 0.42f);
        RenderSettings.ambientGroundColor = new Color(0.25f, 0.23f, 0.2f);

        var sol = Bloc("Sol", null, new Vector3(0f, -0.5f, 0f), new Vector3(400f, 1f, 400f), Matiere("Sol", new Color(0.42f, 0.41f, 0.39f), 400f));
        sol.isStatic = true;

        var joueur = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Characters/Player.prefab"));
        joueur.transform.position = Vector3.zero;
    }

    // ------------------------------------------------------------------
    // Outils
    // ------------------------------------------------------------------

    private static Transform Groupe(string nom, Vector3 position)
    {
        var g = new GameObject(nom).transform;
        g.position = position;
        return g;
    }

    /// <summary>Bloc plein, placé par son centre.</summary>
    private static GameObject Bloc(string nom, Transform parent, Vector3 centre, Vector3 taille, Material matiere = null)
    {
        var o = GameObject.CreatePrimitive(PrimitiveType.Cube);
        o.name = nom;
        if (parent != null) o.transform.SetParent(parent, false);
        o.transform.localPosition = centre;
        o.transform.localScale = taille;
        o.GetComponent<Renderer>().sharedMaterial = matiere != null ? matiere : Matiere("Mur", new Color(0.72f, 0.66f, 0.56f), 2f);
        return o;
    }

    /// <summary>Bloc posé au sol : position = milieu de sa base.</summary>
    private static GameObject Poser(string nom, Transform parent, Vector3 basDuBloc, Vector3 taille, Material matiere = null) =>
        Bloc(nom, parent, basDuBloc + Vector3.up * (taille.y * 0.5f), taille, matiere);

    private static Material Matiere(string nom, Color couleur, float quadrillage = 0f)
    {
        string chemin = $"{Dossier}/{nom}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(chemin);
        if (m != null) return m;
        m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = couleur };
        m.SetFloat("_Smoothness", 0.08f);
        AssetDatabase.CreateAsset(m, chemin);
        return m;
    }
}
