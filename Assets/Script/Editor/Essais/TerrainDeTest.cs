using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// La carte pour essayer soi-même (Assets/Scenes/TerrainDeTest.unity) : les mêmes éléments que la scène des essais automatiques, mais rangés
/// tout près du départ, chacun avec son panneau, et une vraie rue devant pour rouler. Ouvrir la scène, puis Lecture.
/// Un élément ajouté à SceneEssai arrive ici tout seul : menu « Tunis Noir → Essais → Reconstruire le terrain de test ».
/// </summary>
public static partial class SceneEssai
{
    public static string Terrain => LanceurEssais.Scene.Replace("Essai.unity", "TerrainDeTest.unity");

    // Du plus proche au plus loin ; ce qui n'est pas nommé vient à la fin
    private static readonly string[] Ordre = { "Allures", "Portes", "Couverts", "Radio", "Ruelle droite", "Mur pour l'épaule", "Poteaux", "Murs à grimper", "Balcons", "Bâtiment à échelle", "Ruelles", "Sauts et chutes", "Bords à descendre", "Toits à sauter", "Bassin" };
    private static readonly Dictionary<string, string> Panneaux = new Dictionary<string, string>
    {
        ["Allures"] = "PENTES, ESCALIER, MARCHES", ["Portes"] = "PORTES : simple, verrouillée, fragile, bloquée, double", ["Couverts"] = "SE METTRE À COUVERT", ["Radio"] = "RADIO",
        ["Poteaux"] = "POTEAUX", ["Murs à grimper"] = "MURS À GRIMPER, de 0,3 à 2,8 m", ["Ruelles"] = "RUELLES ÉTROITES (caméra)", ["Ruelle droite"] = "RUELLE DE 1,5 M",
        ["Mur pour l'épaule"] = "CHANGER D'ÉPAULE", ["Balcons"] = "BALCONS", ["Bâtiment à échelle"] = "ÉCHELLE", ["Sauts et chutes"] = "SAUTS ET CHUTES, de 0,8 à 5,5 m",
        ["Bords à descendre"] = "BORDS À DESCENDRE", ["Toits à sauter"] = "SAUTER DE TOIT EN TOIT", ["Bassin"] = "PISCINE ET PLONGEOIRS",
    };

    [MenuItem("Tunis Noir/Essais/Reconstruire le terrain de test", priority = 61)]
    public static void ReconstruireLeTerrain()
    {
        if (SceneManager.GetSceneByPath(Terrain).isLoaded) { Debug.LogWarning("Le terrain de test est ouvert : ouvre une autre scène d'abord."); return; }
        var active = SceneManager.GetActiveScene();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        SceneManager.SetActiveScene(scene);
        try
        {
            Base();
            foreach (var m in typeof(SceneEssai).GetMethods(System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static))
                if (m.Name.StartsWith("Element") && m.GetParameters().Length == 0) m.Invoke(null, null);
            Transform Trouver(string nom) => scene.GetRootGameObjects().FirstOrDefault(o => o.name == nom)?.transform;
            var sol = Trouver("Sol");
            sol.position = new Vector3(150f, -0.5f, 0f);
            sol.localScale = new Vector3(800f, 1f, 500f);
            Trouver("Rampe d'escalier").SetParent(Trouver("Allures"), true);

            // La rue passe juste derrière le départ, et file vers la droite. La voiture attend au début.
            Rue(new Vector3(-25f, 0f, -14f)).transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            Legers(Trouver("Rue"));
            Trouver("Voiture").SetPositionAndRotation(new Vector3(-6f, 0f, -16f), Quaternion.Euler(0f, 90f, 0f));
            var autre = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Vehicles/Carthago406/Carthago406.prefab"));
            autre.name = "Autre voiture";
            autre.transform.SetPositionAndRotation(new Vector3(-20f, 0.05f, -16f), Quaternion.Euler(0f, 90f, 0f));
            Panneau(null, "VOITURES : monte et suis la rue.  Poteaux, façades, tunnel, ruelle étroite", new Vector3(0f, 0f, -9.5f), 180f);

            Ranger(scene.GetRootGameObjects().Select(o => o.transform).Where(t => !new[] { "Soleil", "Sol", "Player", "Rue", "Voiture", "Autre voiture", "Panneau" }.Contains(t.name)));
            if (!EditorSceneManager.SaveScene(scene, Terrain)) Debug.LogError("Terrain de test non enregistré.");
        }
        finally
        {
            SceneManager.SetActiveScene(active);
            EditorSceneManager.CloseScene(scene, true);
        }
    }

    // Des rangées de 110 m de large devant le joueur, chaque élément tourné vers lui
    private static void Ranger(IEnumerable<Transform> elements)
    {
        const float large = 110f, ecart = 6f;
        int Rang(Transform t) { int i = System.Array.IndexOf(Ordre, t.name); return i < 0 ? 99 : i; }
        var reste = elements.OrderBy(Rang).ToList();
        float z = 9f;
        while (reste.Count > 0)
        {
            // On remplit la rangée avec les prochains qui tiennent
            var rangee = new List<(Transform t, Bounds b)>();
            float l = 0f;
            foreach (var t in reste.ToArray())
            {
                var b = Boite(t);
                if (rangee.Count > 0 && l + ecart + b.size.x > large) continue;
                l += (rangee.Count > 0 ? ecart : 0f) + b.size.x;
                rangee.Add((t, b));
                reste.Remove(t);
            }
            float x = -l * 0.5f, fond = 0f;
            foreach (var (t, b) in rangee)
            {
                t.position += new Vector3(x - b.min.x, 0f, z - b.min.z);
                Panneau(null, Panneaux.TryGetValue(t.name, out var texte) ? texte : t.name.ToUpperInvariant(), new Vector3(x + Mathf.Min(1.5f, b.size.x * 0.5f), 0f, z - 1.6f), 0f);
                x += b.size.x + ecart;
                fond = Mathf.Max(fond, b.size.z);
            }
            z += fond + 8f;
        }
    }

    private static Bounds Boite(Transform t)
    {
        var r = t.GetComponentsInChildren<Renderer>();
        var b = r[0].bounds;
        foreach (var x in r) b.Encapsulate(x.bounds);
        return b;
    }

    /// <summary>Un panneau sur un pied. lacet 0 : on le lit en regardant vers +z.</summary>
    private static void Panneau(Transform parent, string texte, Vector3 pied, float lacet)
    {
        var o = new GameObject("Panneau").transform;
        if (parent != null) o.SetParent(parent, false);
        o.localPosition = pied;
        o.localRotation = Quaternion.Euler(0f, lacet, 0f);
        var lettres = new GameObject("Texte").AddComponent<TextMesh>();
        lettres.transform.SetParent(o, false);
        lettres.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        lettres.GetComponent<Renderer>().sharedMaterial = MatiereTexte(lettres.font);
        (lettres.text, lettres.fontSize, lettres.characterSize, lettres.anchor, lettres.color) = (texte, 60, 0.03f, TextAnchor.MiddleCenter, Color.white);
        o.localScale = Vector3.one * 1.4f;
        float l = texte.Length * 0.105f + 0.3f;
        lettres.transform.localPosition = new Vector3(0f, 1.75f, -0.03f);
        SansContact(Bloc("Plaque", o, new Vector3(0f, 1.75f, 0f), new Vector3(l, 0.42f, 0.03f), Matiere("Volet", new Color(0.13f, 0.32f, 0.5f))));
        SansContact(Poser("Pied", o, new Vector3(0f, 0f, 0.03f), new Vector3(0.06f, 1.7f, 0.04f), Matiere("Poteau", new Color(0.3f, 0.3f, 0.32f))));
    }

    private static Material MatiereTexte(Font police)
    {
        string chemin = $"{Dossier}/Texte.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(chemin);
        if (m != null) return m;
        m = new Material(Shader.Find("Tunis Noir/Texte de panneau")) { mainTexture = police.material.mainTexture };
        AssetDatabase.CreateAsset(m, chemin);
        return m;
    }
}
