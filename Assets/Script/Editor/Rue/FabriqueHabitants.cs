using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Fabrique les habitants composés à la main (docs/LA_RUE_REAGIT.md) : un passant du jeu avec un modèle Rocketbox, une fiche et une Reconnaissance.
/// Les modèles sont dans Assets/Characters/Rocketbox (Microsoft, licence MIT). Un habitant déjà fabriqué n'est jamais modifié.
/// </summary>
public static class FabriqueHabitants
{
    public const string Dossier = "Assets/Characters/Habitants/";
    private const string Modeles = "Assets/Characters/Rocketbox/";

    [MenuItem("Tunis Noir/Rue/Fabriquer les habitants")]
    public static string Tout()
    {
        Directory.CreateDirectory(Dossier);
        AssetDatabase.Refresh();
        var s = new System.Text.StringBuilder();
        s.AppendLine(Habitant("Moncef", "Male_Adult_03", "m004", "epicier_moncef", "mon fils", 0.45f, 0.35f, TypeDePersonne.PersonneAgee, "une bouteille d'eau", 800, "Et voilà mon fils, bien fraîche.", "Tiens, je t'ai gardé le journal."));
        s.AppendLine(Habitant("Walid", "Male_Adult_08", "m014", "serveur_walid", "champion", 0.5f, 0.55f, TypeDePersonne.Employe, "un café", 1000, "Un express pour {0}, un !", "Ta table est libre, je l'ai gardée."));
        s.AppendLine(Habitant("Am Salah", "Male_Adult_05", "m009", "pecheur_salah", "capitaine", 0.7f, 0.25f, TypeDePersonne.Travailleur, "", 0, "", "Il me reste un loup de ce matin. Il est pour toi."));
        // Le faux quartier de la météo : mêmes modèles, en attendant d'autres visages
        s.AppendLine(Habitant("Si Béchir", "Male_Adult_03", "m004", "vieux_bechir", "mon petit", 0.8f, 0.4f, TypeDePersonne.PersonneAgee, "", 0, "", ""));
        s.AppendLine(Habitant("Nizar", "Male_Adult_08", "m014", "serveur_nizar", "chef", 0.45f, 0.6f, TypeDePersonne.Employe, "", 0, "", ""));
        s.AppendLine(Habitant("Am Hédi", "Male_Adult_05", "m009", "pecheur_hedi", "capitaine", 0.7f, 0.2f, TypeDePersonne.Travailleur, "", 0, "", ""));
        AssetDatabase.SaveAssets();
        return s.ToString();
    }

    private static string Habitant(string nom, string modele, string textures, string cle, string surnom, float courage, float temperament, TypeDePersonne genre, string vend, int prix, string vente, string garde)
    {
        string chemin = Dossier + nom + ".prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(chemin) != null) return nom + " : déjà là";
        var apparence = Modele(modele, textures);
        if (apparence == null) return nom + " : modèle introuvable";
        var g = PrefabUtility.LoadPrefabContents("Assets/Characters/Pedestrian.prefab");
        try
        {
            var ancien = g.GetComponentInChildren<Animator>();
            if (PrefabUtility.IsPartOfPrefabInstance(ancien.gameObject)) PrefabUtility.UnpackPrefabInstance(PrefabUtility.GetOutermostPrefabInstanceRoot(ancien.gameObject), PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            Object.DestroyImmediate(ancien.gameObject);
            var m = (GameObject)PrefabUtility.InstantiatePrefab(apparence, g.transform);
            m.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            g.name = nom;
            var f = new SerializedObject(g.AddComponent<FichePNJ>());
            f.FindProperty("courage").floatValue = courage;
            f.FindProperty("temperament").floatValue = temperament;
            f.FindProperty("genre").enumValueIndex = (int)genre;
            f.ApplyModifiedPropertiesWithoutUndo();
            var r = new SerializedObject(g.AddComponent<Reconnaissance>());
            void Texte(string champ, string v) => r.FindProperty(champ).stringValue = v;
            Texte("cle", cle); Texte("nom", nom); Texte("surnomDuJoueur", surnom); Texte("vend", vend); Texte("phraseDeVente", vente); Texte("phraseGarde", garde);
            r.FindProperty("prix").intValue = prix;
            r.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(g, chemin);
            return nom + " : fabriqué";
        }
        finally { PrefabUtility.UnloadPrefabContents(g); }
    }

    /// <summary>Le modèle prêt à servir : import Humanoid et trois matières, comme Male_Adult_01.</summary>
    public static GameObject Modele(string nom, string textures)
    {
        string fbx = Modeles + nom + ".fbx", chemin = Modeles + nom + ".prefab";
        var deja = AssetDatabase.LoadAssetAtPath<GameObject>(chemin);
        if (deja != null) return deja;
        if (AssetImporter.GetAtPath(fbx) is not ModelImporter i) return null;
        i.animationType = ModelImporterAnimationType.Human;
        i.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        i.importAnimation = false;
        i.SaveAndReimport();
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
        var o = (GameObject)PrefabUtility.InstantiatePrefab(source);
        var rendu = o.GetComponentsInChildren<SkinnedMeshRenderer>(true).OrderByDescending(x => x.sharedMesh.vertexCount).First();
        rendu.sharedMaterials = rendu.sharedMaterials.Select(m =>
        {
            string n = m != null ? m.name.ToLowerInvariant() : "";
            return Matiere(textures, n.Contains("head") ? "head" : n.Contains("opacity") ? "opacity" : "body");
        }).ToArray();
        var p = PrefabUtility.SaveAsPrefabAsset(o, chemin);
        Object.DestroyImmediate(o);
        return p;
    }

    private static Material Matiere(string textures, string partie)
    {
        string chemin = $"{Modeles}{textures}_{partie}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(chemin);
        if (m != null) return m;
        // Les mêmes réglages que le personnage déjà là, avec d'autres textures
        m = new Material(AssetDatabase.LoadAssetAtPath<Material>($"{Modeles}m002_{partie}.mat"));
        string couleur = $"{Modeles}{textures}_{partie}_color.{(partie == "opacity" ? "png" : "jpg")}";
        // Cheveux et cils : la couleur déborde sous la transparence, sinon les mèches ont un bord noir
        if (partie == "opacity" && AssetImporter.GetAtPath(couleur) is TextureImporter { alphaIsTransparency: false } c) { c.alphaIsTransparency = true; c.SaveAndReimport(); }
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(couleur));
        string relief = $"{Modeles}{textures}_{partie}_normal.png";
        if (partie != "opacity" && AssetImporter.GetAtPath(relief) is TextureImporter t)
        {
            if (t.textureType != TextureImporterType.NormalMap) { t.textureType = TextureImporterType.NormalMap; t.SaveAndReimport(); }
            m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(relief));
        }
        AssetDatabase.CreateAsset(m, chemin);
        return m;
    }
}
