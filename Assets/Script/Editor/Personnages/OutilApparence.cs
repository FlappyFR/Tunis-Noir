using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>Installe un modèle Humanoid comme apparence du joueur. L'ancien modèle reste là, désactivé.</summary>
public static class OutilApparence
{
    public const string CheminJoueur = "Assets/Characters/Player.prefab";
    public const string CheminRocketbox = "Assets/Characters/Rocketbox/Male_Adult_01.prefab";
    private const string DossierRocketbox = "Assets/Characters/Rocketbox/";

    [MenuItem("Tunis Noir/Personnage/Changer l'apparence du joueur (modèle choisi dans le projet)")]
    private static void Menu()
    {
        var modele = Selection.activeGameObject;
        if (modele == null || !AssetDatabase.Contains(modele) || modele.GetComponentInChildren<Animator>() == null)
        {
            EditorUtility.DisplayDialog("Changer l'apparence", "Choisis d'abord un modèle Humanoid (prefab ou FBX) dans la fenêtre Project.", "D'accord");
            return;
        }
        var joueur = PrefabUtility.LoadPrefabContents(CheminJoueur);
        string erreur = Remplacer(joueur, modele);
        if (erreur == null) PrefabUtility.SaveAsPrefabAsset(joueur, CheminJoueur);
        PrefabUtility.UnloadPrefabContents(joueur);
        EditorUtility.DisplayDialog("Changer l'apparence", erreur ?? $"Le joueur a maintenant l'apparence « {modele.name} ».\nL'ancien modèle est resté dans Player.prefab, désactivé.", "D'accord");
    }

    /// <summary>Renvoie null si tout va bien, sinon l'explication du problème.</summary>
    public static string Remplacer(GameObject joueur, GameObject modele)
    {
        var a = modele.GetComponentInChildren<Animator>(true);
        if (a == null || a.avatar == null || !a.avatar.isValid || !a.avatar.isHuman) return $"« {modele.name} » n'est pas un modèle Humanoid valide.";
        var ancien = joueur.GetComponentInChildren<Animator>();
        var nouveau = (GameObject)PrefabUtility.InstantiatePrefab(modele, joueur.transform);
        nouveau.transform.localPosition = ancien != null ? ancien.transform.localPosition : Vector3.zero;
        nouveau.transform.localRotation = Quaternion.identity;
        foreach (var t in nouveau.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = joueur.layer;
        if (ancien != null) ancien.gameObject.SetActive(false);
        // Les scripts qui gardaient un lien vers l'ancien modèle retrouvent le nouveau tout seuls
        foreach (var m in joueur.GetComponents<MonoBehaviour>())
        {
            var so = new SerializedObject(m);
            var p = so.FindProperty("animator");
            if (p == null || p.propertyType != SerializedPropertyType.ObjectReference) continue;
            p.objectReferenceValue = null;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        return null;
    }

    /// <summary>
    /// Le corps de zezette a des pieds nus sous ses chaussures : les orteils les traversent dès que le pied plie.
    /// Fabrique une copie du corps sans les pieds et la donne au joueur. Le modèle d'origine n'est pas modifié.
    /// </summary>
    [MenuItem("Tunis Noir/Personnage/Enlever les pieds nus sous les chaussures")]
    public static string EnleverPieds()
    {
        const string temporaire = "Assets/Characters/Zezette/_copie_lisible.fbx", sortie = "Assets/Characters/Zezette/Corps_sans_pieds.asset";
        var joueur = PrefabUtility.LoadPrefabContents(CheminJoueur);
        try
        {
            var a = joueur.GetComponentInChildren<Animator>();
            var rendu = a.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(r => r.name == "Body");
            if (rendu == null) return "pas de maillage « Body »";
            AssetDatabase.CopyAsset("Assets/Characters/Zezette/zezette.fbx", temporaire);
            var i = (ModelImporter)AssetImporter.GetAtPath(temporaire);
            i.isReadable = true;
            i.SaveAndReimport();
            var source = AssetDatabase.LoadAllAssetsAtPath(temporaire).OfType<Mesh>().First(m => m.name == "Body");
            var copie = Object.Instantiate(source);
            copie.name = "Corps sans pieds";
            var pieds = new[] { HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot, HumanBodyBones.LeftToes, HumanBodyBones.RightToes }.Select(a.GetBoneTransform).ToList();
            var poids = copie.boneWeights;
            float DansLePied(BoneWeight w) => (pieds.Contains(rendu.bones[w.boneIndex0]) ? w.weight0 : 0f) + (pieds.Contains(rendu.bones[w.boneIndex1]) ? w.weight1 : 0f)
                                            + (pieds.Contains(rendu.bones[w.boneIndex2]) ? w.weight2 : 0f) + (pieds.Contains(rendu.bones[w.boneIndex3]) ? w.weight3 : 0f);
            var enlever = poids.Select(w => DansLePied(w) > 0.5f).ToArray();
            int avant = 0, apres = 0;
            for (int s = 0; s < copie.subMeshCount; s++)
            {
                var t = copie.GetTriangles(s);
                var garde = new System.Collections.Generic.List<int>();
                for (int k = 0; k < t.Length; k += 3)
                    if (!(enlever[t[k]] && enlever[t[k + 1]] && enlever[t[k + 2]])) { garde.Add(t[k]); garde.Add(t[k + 1]); garde.Add(t[k + 2]); }
                avant += t.Length / 3; apres += garde.Count / 3;
                copie.SetTriangles(garde, s);
            }
            copie.UploadMeshData(false); // lisible : les zones du corps mesurent la silhouette
            AssetDatabase.DeleteAsset(sortie);
            AssetDatabase.CreateAsset(copie, sortie);
            rendu.sharedMesh = copie;
            PrefabUtility.SaveAsPrefabAsset(joueur, CheminJoueur);
            return $"{avant - apres} triangles enlevés sur {avant}";
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(joueur);
            AssetDatabase.DeleteAsset(temporaire);
        }
    }

    /// <summary>Donne aux passants le même corps sans pieds que le joueur.</summary>
    [MenuItem("Tunis Noir/Personnage/Enlever les pieds nus des passants")]
    public static string EnleverPiedsDesPassants()
    {
        const string passant = "Assets/Characters/Pedestrian.prefab", corps = "Assets/Characters/Zezette/Corps_sans_pieds.asset";
        var sansPieds = AssetDatabase.LoadAssetAtPath<Mesh>(corps);
        if (sansPieds == null) return "fabrique d'abord le corps sans pieds du joueur";
        var racine = PrefabUtility.LoadPrefabContents(passant);
        try
        {
            var rendu = racine.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(r => r.name == "Body");
            if (rendu == null || rendu.sharedMesh == null) return "pas de maillage « Body »";
            if (rendu.sharedMesh == sansPieds) return "déjà fait";
            // Même modèle d'origine : mêmes sommets, mêmes os
            if (rendu.sharedMesh.vertexCount != sansPieds.vertexCount || rendu.sharedMesh.bindposeCount != sansPieds.bindposeCount) return "ce n'est pas le même corps";
            rendu.sharedMesh = sansPieds;
            PrefabUtility.SaveAsPrefabAsset(racine, passant);
            return "fait";
        }
        finally { PrefabUtility.UnloadPrefabContents(racine); }
    }

    /// <summary>Second modèle : un adulte de Microsoft Rocketbox (licence MIT), pour vérifier que rien ne dépend du premier.</summary>
    [MenuItem("Tunis Noir/Personnage/Préparer le modèle Rocketbox")]
    public static string PreparerRocketbox()
    {
        string fbx = DossierRocketbox + "Male_Adult_01.fbx";
        var i = (ModelImporter)AssetImporter.GetAtPath(fbx);
        i.animationType = ModelImporterAnimationType.Human;
        i.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        i.importAnimation = false;
        i.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        i.SaveAndReimport();
        foreach (var n in new[] { "m002_body_normal.png", "m002_head_normal.png" })
        {
            var t = (TextureImporter)AssetImporter.GetAtPath(DossierRocketbox + n);
            if (t.textureType != TextureImporterType.NormalMap) { t.textureType = TextureImporterType.NormalMap; t.SaveAndReimport(); }
        }
        var transparent = (TextureImporter)AssetImporter.GetAtPath(DossierRocketbox + "m002_opacity_color.png");
        if (!transparent.alphaIsTransparency) { transparent.alphaIsTransparency = true; transparent.SaveAndReimport(); }

        var source = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
        var objet = (GameObject)PrefabUtility.InstantiatePrefab(source);
        foreach (var r in objet.GetComponentsInChildren<Renderer>(true))
            r.sharedMaterials = r.sharedMaterials.Select(m => Matiere(m != null ? m.name : "body")).ToArray();
        var ap = objet.AddComponent<ApparencePersonnage>();
        ap.source = "Microsoft Rocketbox, Male_Adult_01 (licence MIT)";
        ap.lien = "https://github.com/microsoft/Microsoft-Rocketbox";
        PrefabUtility.SaveAsPrefabAsset(objet, CheminRocketbox);
        var animator = objet.GetComponentInChildren<Animator>();
        string etat = animator == null ? "sans Animator" : $"humain {animator.avatar.isHuman}, valide {animator.avatar.isValid}, taille {objet.GetComponentsInChildren<Renderer>().Max(r => r.bounds.max.y):0.00} m";
        Object.DestroyImmediate(objet);
        return etat;
    }

    private static Material Matiere(string nom)
    {
        string piece = nom.Contains("head") ? "head" : nom.Contains("opacity") ? "opacity" : "body";
        string chemin = DossierRocketbox + "m002_" + piece + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(chemin);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, chemin); }
        m.SetFloat("_Smoothness", piece == "head" ? 0.35f : 0.2f);
        if (piece == "opacity")
        {
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(DossierRocketbox + "m002_opacity_color.png"));
            m.SetFloat("_AlphaClip", 1f); m.SetFloat("_Cutoff", 0.35f); m.SetFloat("_Cull", 0f);
            m.EnableKeyword("_ALPHATEST_ON");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
        }
        else
        {
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{DossierRocketbox}m002_{piece}_color.jpg"));
            m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{DossierRocketbox}m002_{piece}_normal.png"));
            m.EnableKeyword("_NORMALMAP");
        }
        EditorUtility.SetDirty(m);
        return m;
    }
}
