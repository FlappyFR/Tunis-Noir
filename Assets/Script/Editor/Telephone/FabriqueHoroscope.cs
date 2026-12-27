using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>Les douze premières phrases de l'horoscope, et la chaise du clin d'œil. Peut être relancé : les fiches déjà là ne changent pas.</summary>
public static class FabriqueHoroscope
{
    private const string Dossier = "Assets/Resources/Telephone/Horoscope", Chaise = "Assets/Environment/ChaisePlastique/";

    private static readonly (string cle, string texte, string scene)[] Phrases =
    {
        ("01_claquettes", "Méfie-toi d'un homme en claquettes.", "claquettes"),
        ("02_chat", "Un chat te juge. Il a raison.", ""),
        ("03_argent", "Quelqu'un te doit de l'argent. Lui le sait.", ""),
        ("04_troisieme_appel", "Ne réponds pas au troisième appel.", ""),
        ("05_chaise", "Aujourd'hui, tu trouveras une chaise.", ""),
        ("06_secret", "Ta voiture a un secret.", ""),
        ("07_cafe", "On parle de toi au café. En bien, bizarrement.", ""),
        ("08_pain", "Le pain sera décevant.", ""),
        ("09_vieil_homme", "Un vieil homme a la réponse. Tu n'as pas la question.", ""),
        ("10_echelles", "Évite les échelles et les beaux-frères.", ""),
        ("11_gagner", "Tu vas gagner. On ne sait pas quoi.", ""),
        ("12_assis", "Reste assis cinq minutes.", ""),
    };

    [MenuItem("Tunis Noir/Téléphone/Préparer l'horoscope")]
    public static string Preparer()
    {
        Directory.CreateDirectory(Dossier);
        AssetDatabase.Refresh();
        var chaise = PreparerLaChaise();
        int n = 0;
        foreach (var (cle, texte, scene) in Phrases)
        {
            string chemin = $"{Dossier}/{cle}.asset";
            var f = AssetDatabase.LoadAssetAtPath<FichePrediction>(chemin);
            if (f == null)
            {
                f = ScriptableObject.CreateInstance<FichePrediction>();
                (f.cle, f.texte, f.scene) = (cle.Substring(3), texte, scene);
                AssetDatabase.CreateAsset(f, chemin);
                n++;
            }
            if (f.cle == "chaise" && f.clinDOeil == null) { f.clinDOeil = chaise; EditorUtility.SetDirty(f); }
        }
        AssetDatabase.SaveAssets();
        return $"horoscope : {n} phrases neuves, chaise {(chaise != null ? "oui" : "NON")}";
    }

    // Chaise monobloc de Poly Haven (CC0)
    private static GameObject PreparerLaChaise()
    {
        string prefab = Chaise + "ChaisePlastique.prefab";
        var deja = AssetDatabase.LoadAssetAtPath<GameObject>(prefab);
        if (deja != null) return deja;
        var modele = AssetDatabase.LoadAssetAtPath<GameObject>(Chaise + "ChaisePlastique.fbx");
        if (modele == null) return null;
        var normale = (TextureImporter)AssetImporter.GetAtPath(Chaise + "ChaisePlastique_normale.jpg");
        if (normale.textureType != TextureImporterType.NormalMap) { normale.textureType = TextureImporterType.NormalMap; normale.SaveAndReimport(); }
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Chaise + "ChaisePlastique_couleur.jpg"));
        m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Chaise + "ChaisePlastique_normale.jpg"));
        m.EnableKeyword("_NORMALMAP");
        m.SetFloat("_Smoothness", 0.38f);
        AssetDatabase.CreateAsset(m, Chaise + "ChaisePlastique.mat");
        var o = new GameObject("ChaisePlastique");
        var corps = Object.Instantiate(modele, o.transform);
        corps.name = "Modèle";
        var bornes = new Bounds();
        bool un = false;
        foreach (var r in corps.GetComponentsInChildren<Renderer>())
        {
            r.sharedMaterial = m;
            if (un) bornes.Encapsulate(r.bounds); else { bornes = r.bounds; un = true; }
        }
        // 86 cm de haut, posée sur le sol
        float e = 0.86f / bornes.size.y;
        corps.transform.localScale *= e;
        corps.transform.localPosition = new Vector3(-bornes.center.x * e, -bornes.min.y * e, -bornes.center.z * e);
        // L'assise et le dossier : on peut s'y asseoir pour attendre
        var assise = o.AddComponent<BoxCollider>();
        (assise.center, assise.size) = (new Vector3(0f, 0.22f, 0f), new Vector3(0.52f, 0.44f, 0.50f));
        var dos = o.AddComponent<BoxCollider>();
        (dos.center, dos.size) = (new Vector3(0f, 0.63f, -0.26f), new Vector3(0.44f, 0.44f, 0.06f));
        var c = o.AddComponent<Rigidbody>();
        (c.mass, c.linearDamping, c.angularDamping) = (2.8f, 0.1f, 0.4f);
        var g = PrefabUtility.SaveAsPrefabAsset(o, prefab);
        Object.DestroyImmediate(o);
        return g;
    }
}
