using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>Place les lampes de la Carthago, et pose FeuxVehicule sur son prefab.</summary>
public static class PreparerLesFeux
{
    [MenuItem("Tunis Noir/Voiture/Préparer les feux")]
    public static void Tout()
    {
        const string carthago = "Assets/Vehicles/Carthago406/Carthago406.prefab";
        Poser(carthago, "Assets/Vehicles/Carthago406/Feux Carthago.asset", Carthago(AssetDatabase.LoadAssetAtPath<GameObject>(carthago).transform));
        var r = ReglagesVieVoiture.ParDefaut;
        r.faisceaux = new[] { Forme("Faisceau_croisement"), Forme("Faisceau_route") };
        EditorUtility.SetDirty(r);
        AssetDatabase.SaveAssets();
        Debug.Log("[Feux] prêts " + r.faisceaux.All(x => x != null));
    }

    private static FicheFeux.Zone Z(Feu feu, int cote, bool avant, Vector3 centre, Vector3 demi, string vitre = "") => new FicheFeux.Zone { feu = feu, cote = cote, avant = avant, centre = centre, demi = demi, vitre = vitre };

    // Les ampoules du modèle ont chacune leur matière : on prend leur milieu. Le modèle n'a pas de feu de recul : il est ajouté au bas de la vitre rouge
    private static List<FicheFeux.Zone> Carthago(Transform racine)
    {
        var l = new List<FicheFeux.Zone>();
        foreach (var r in racine.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (!r.name.EndsWith("light_L_LOD0") && !r.name.EndsWith("light_R_LOD0") || r.name.StartsWith("Glass")) continue;
            var forme = r.GetComponent<MeshFilter>().sharedMesh;
            int cote = r.name.Contains("_L_") ? -1 : 1;
            for (int i = 0; i < r.sharedMaterials.Length; i++)
            {
                string n = r.sharedMaterials[i].name;
                Feu? f = n.Contains("Light_Head") ? Feu.Croisement : n.Contains("Light_Tail") ? Feu.Position : n.Contains("Light_Brake") ? Feu.Stop : n.Contains("Light_Indicator") ? Feu.Clignotant : (Feu?)null;
                if (f == null) continue;
                var b = new Bounds(); bool vide = true;
                var points = forme.vertices;
                foreach (int k in forme.GetIndices(i)) { Vector3 p = racine.InverseTransformPoint(r.transform.TransformPoint(points[k])); if (vide) { b = new Bounds(p, Vector3.zero); vide = false; } else b.Encapsulate(p); }
                // L'ampoule est minuscule : c'est la vitre autour d'elle qu'on voit s'allumer
                bool avant = r.name.StartsWith("Head");
                Vector3 demi = f switch { Feu.Croisement => new Vector3(0.075f, 0.034f, 0.2f), Feu.Stop => new Vector3(0.050f, 0.046f, 0.2f), Feu.Position => new Vector3(0.044f, 0.044f, 0.2f), _ => new Vector3(0.050f, 0.034f, 0.2f) };
                l.Add(Z(f.Value, cote, avant, b.center, demi, "Glass_" + r.name));
            }
        }
        foreach (int cote in new[] { -1, 1 }) l.Add(Z(Feu.Recul, cote, false, new Vector3(0.585f * cote, 0.802f, -2.2f), new Vector3(0.040f, 0.020f, 0.2f), cote < 0 ? "Glass_Taillight_L_LOD0" : "Glass_Taillight_R_LOD0"));
        return l;
    }

    // Ce que laisse passer le verre d'un phare : beaucoup vers le loin, peu devant le pare-chocs, rien au-dessus de l'horizon
    private static Texture2D Forme(string nom)
    {
        string p = "Assets/Textures/Phares/" + nom + ".png";
        AssetDatabase.ImportAsset(p);
        var i = (TextureImporter)AssetImporter.GetAtPath(p);
        if (i.wrapMode != TextureWrapMode.Clamp || i.mipmapEnabled)
        {
            (i.textureType, i.sRGBTexture, i.mipmapEnabled, i.wrapMode, i.textureCompression) = (TextureImporterType.Default, true, false, TextureWrapMode.Clamp, TextureImporterCompression.Uncompressed);
            i.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
    }

    private static void Poser(string prefab, string chemin, List<FicheFeux.Zone> zones)
    {
        var fiche = AssetDatabase.LoadAssetAtPath<FicheFeux>(chemin);
        if (fiche == null) AssetDatabase.CreateAsset(fiche = ScriptableObject.CreateInstance<FicheFeux>(), chemin);
        fiche.zones = zones;
        EditorUtility.SetDirty(fiche);
        var racine = PrefabUtility.LoadPrefabContents(prefab);
        try
        {
            if (!racine.TryGetComponent(out LectureConduite _)) racine.AddComponent<LectureConduite>();
            if (!racine.TryGetComponent(out FeuxVehicule f)) f = racine.AddComponent<FeuxVehicule>();
            var s = new SerializedObject(f);
            s.FindProperty("fiche").objectReferenceValue = fiche;
            s.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(racine, prefab);
        }
        finally { PrefabUtility.UnloadPrefabContents(racine); }
        Debug.Log($"[Feux] {prefab} : " + string.Join(" ; ", zones.Select(z => $"{z.feu} {z.cote} {z.centre:F2}")));
    }
}
