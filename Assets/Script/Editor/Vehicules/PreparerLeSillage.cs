using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>Fabrique les objets que le passage des voitures fait bouger : papiers, sachets, feuilles, linge, auvent, pigeon (Assets/Environment/Sillage).</summary>
public static class PreparerLeSillage
{
    public const string Dossier = "Assets/Environment/Sillage/";

    [MenuItem("Tunis Noir/Rue/Préparer les objets légers")]
    public static void Preparer()
    {
        Image("Feuille", true); Image("Papier", false); Image("Tissu", false); Image("Sachet", false);
        var papier = Matiere("Papier", "Papier", Color.white, 0.1f, false);
        var feuille = Matiere("Feuille verte", "Feuille", new Color(0.8f, 0.85f, 0.6f), 0.25f, true);
        var seche = Matiere("Feuille sèche", "Feuille", new Color(1.35f, 0.8f, 0.42f), 0.12f, true);
        var noir = Matiere("Sachet noir", "Sachet", new Color(1.6f, 1.6f, 1.7f), 0.62f, false);
        // Le plastique clair n'a pas d'image à lui : seulement le relief du même plastique
        var blanc = Matiere("Sachet blanc", "Sachet", new Color(0.86f, 0.87f, 0.88f), 0.6f, false, false);
        var bleu = Matiere("Sachet bleu", "Sachet", new Color(0.12f, 0.27f, 0.55f), 0.6f, false, false);

        string fbx = Dossier + "ObjetsLegers.fbx";
        var im = (ModelImporter)AssetImporter.GetAtPath(fbx);
        if (im.materialImportMode != ModelImporterMaterialImportMode.None || im.animationType != ModelImporterAnimationType.None) { im.materialImportMode = ModelImporterMaterialImportMode.None; im.animationType = ModelImporterAnimationType.None; im.SaveAndReimport(); }
        var formes = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<Mesh>().ToDictionary(m => m.name);
        Leger("Papier à plat", formes["Papier 1"], papier, ReagitAuSillage.Genre.Papier);
        Leger("Papier froissé", formes["Papier 2"], papier, ReagitAuSillage.Genre.Papier);
        for (int i = 1; i <= 3; i++) Leger("Feuille " + i, formes["Feuille " + i], i == 1 ? feuille : seche, ReagitAuSillage.Genre.Feuille);
        Leger("Sachet noir", formes["Sachet"], noir, ReagitAuSillage.Genre.Sac);
        Leger("Sachet blanc", formes["Sachet"], blanc, ReagitAuSillage.Genre.Sac);
        Leger("Sachet bleu", formes["Sachet"], bleu, ReagitAuSillage.Genre.Sac);

        Etoffe("Linge blanc", new Vector2(0.85f, 1.15f), false, Matiere("Linge blanc", "Tissu", new Color(1.55f, 1.55f, 1.6f), 0.05f, false));
        Etoffe("Linge bleu", new Vector2(0.6f, 0.75f), false, Matiere("Linge bleu", "Tissu", new Color(0.35f, 0.62f, 1.1f), 0.05f, false));
        Etoffe("Linge rouge", new Vector2(0.55f, 0.9f), false, Matiere("Linge rouge", "Tissu", new Color(1.2f, 0.32f, 0.28f), 0.05f, false));
        Etoffe("Auvent", new Vector2(2.6f, 1.5f), true, Matiere("Auvent", "Tissu", new Color(0.3f, 0.75f, 0.5f), 0.08f, false));
        Pigeon();
        AssetDatabase.SaveAssets();
        Debug.Log("[Sillage] prêts : " + string.Join(", ", AssetDatabase.FindAssets("t:Prefab", new[] { Dossier.TrimEnd('/') }).Select(g => System.IO.Path.GetFileNameWithoutExtension(AssetDatabase.GUIDToAssetPath(g)))));
    }

    private static void Image(string nom, bool ajouree)
    {
        string c = Dossier + nom + "_couleur" + (ajouree ? ".png" : ".jpg"), n = Dossier + nom + "_relief.jpg";
        if (AssetImporter.GetAtPath(c) is TextureImporter i && ajouree && !i.alphaIsTransparency) { (i.alphaIsTransparency, i.mipMapsPreserveCoverage, i.alphaTestReferenceValue) = (true, true, 0.4f); i.SaveAndReimport(); }
        if (AssetImporter.GetAtPath(n) is TextureImporter r && r.textureType != TextureImporterType.NormalMap) { r.textureType = TextureImporterType.NormalMap; r.SaveAndReimport(); }
    }

    private static Material Matiere(string nom, string image, Color teinte, float brillance, bool ajouree, bool couleur = true)
    {
        string chemin = Dossier + nom + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(chemin);
        bool neuve = m == null;
        if (neuve) m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.color = teinte;
        m.SetTexture("_BaseMap", couleur ? AssetDatabase.LoadAssetAtPath<Texture2D>(Dossier + image + "_couleur" + (image == "Feuille" ? ".png" : ".jpg")) : null);
        m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Dossier + image + "_relief.jpg"));
        m.EnableKeyword("_NORMALMAP");
        m.SetFloat("_Smoothness", brillance);
        // Mince : visible des deux côtés
        m.SetFloat("_Cull", 0f); m.doubleSidedGI = true;
        if (ajouree) { m.SetFloat("_AlphaClip", 1f); m.SetFloat("_Cutoff", 0.4f); m.EnableKeyword("_ALPHATEST_ON"); m.renderQueue = 2450; }
        if (neuve) AssetDatabase.CreateAsset(m, chemin); else EditorUtility.SetDirty(m);
        return m;
    }

    private static void Garder(GameObject o, string nom) { PrefabUtility.SaveAsPrefabAsset(o, Dossier + nom + ".prefab"); Object.DestroyImmediate(o); }

    private static ReagitAuSillage Reagit(GameObject o, ReagitAuSillage.Genre genre, System.Action<SerializedObject> plus = null)
    {
        var r = o.AddComponent<ReagitAuSillage>();
        var so = new SerializedObject(r);
        so.FindProperty("genre").enumValueIndex = (int)genre;
        plus?.Invoke(so);
        so.ApplyModifiedPropertiesWithoutUndo();
        return r;
    }

    private static void Leger(string nom, Mesh forme, Material m, ReagitAuSillage.Genre genre)
    {
        var o = new GameObject(nom, typeof(MeshFilter), typeof(MeshRenderer));
        o.GetComponent<MeshFilter>().sharedMesh = forme;
        var r = o.GetComponent<MeshRenderer>();
        (r.sharedMaterial, r.shadowCastingMode) = (m, genre == ReagitAuSillage.Genre.Feuille ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.TwoSided);
        Reagit(o, genre);
        Garder(o, nom);
    }

    private static void Etoffe(string nom, Vector2 taille, bool tendue, Material m)
    {
        var o = new GameObject(nom, typeof(MeshFilter), typeof(MeshRenderer));
        var r = o.GetComponent<MeshRenderer>();
        (r.sharedMaterial, r.shadowCastingMode) = (m, UnityEngine.Rendering.ShadowCastingMode.TwoSided);
        Reagit(o, ReagitAuSillage.Genre.Etoffe, so => { so.FindProperty("etoffe").vector2Value = taille; so.FindProperty("tendue").boolValue = tendue; });
        Garder(o, nom);
    }

    private static void Pigeon()
    {
        string fbx = Dossier + "Pigeon.fbx";
        var im = (ModelImporter)AssetImporter.GetAtPath(fbx);
        if (im.animationType != ModelImporterAnimationType.Legacy)
        {
            im.animationType = ModelImporterAnimationType.Legacy;
            im.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            im.SaveAndReimport();
        }
        var clips = im.defaultClipAnimations;
        foreach (var c in clips) { c.name = c.name.Contains("|") ? c.name.Substring(c.name.LastIndexOf('|') + 1) : c.name; c.wrapMode = WrapMode.Loop; c.loop = true; }
        im.clipAnimations = clips;
        im.SaveAndReimport();
        var racine = new GameObject("Pigeon");
        var modele = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(fbx));
        modele.name = "Modèle";
        modele.transform.SetParent(racine.transform, false);
        var anim = modele.TryGetComponent<Animation>(out var a) ? a : modele.AddComponent<Animation>();
        foreach (var c in AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__"))) { if (anim.GetClip(c.name) == null) anim.AddClip(c, c.name); if (c.name == "Pose") anim.clip = c; }
        anim.playAutomatically = false;
        AudioClip Envol(int i) => AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Vent/Envol_" + i + ".wav");
        Reagit(racine, ReagitAuSillage.Genre.Pigeon, so =>
        {
            var l = so.FindProperty("envol"); l.arraySize = 3;
            for (int i = 0; i < 3; i++) l.GetArrayElementAtIndex(i).objectReferenceValue = Envol(i + 1);
        });
        Debug.Log("[Sillage] pigeon : " + string.Join(", ", anim.Cast<AnimationState>().Select(s => s.name + " " + s.length.ToString("0.00") + " s")) + ", taille " + modele.GetComponentInChildren<Renderer>().bounds.size);
        Garder(racine, "Pigeon");
    }
}
