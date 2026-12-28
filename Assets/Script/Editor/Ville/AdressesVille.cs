#if !VILLE_SANS_ADDRESSABLES
using System.Linq;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.AddressableAssets.Settings.GroupSchemas;

/// <summary>Donne une adresse à chaque carré : « carre_x_z ». Un paquet par carré.</summary>
public static class AdressesVille
{
    public const string Groupe = "Ville";
    public static void Mettre(ReglagesVille r)
    {
        var s = AddressableAssetSettingsDefaultObject.GetSettings(true); var g = s.FindGroup(Groupe); if (g == null) g = s.CreateGroup(Groupe, false, false, false, null, typeof(BundledAssetGroupSchema), typeof(ContentUpdateGroupSchema)); g.GetSchema<BundledAssetGroupSchema>().BundleMode = BundledAssetGroupSchema.BundlePackingMode.PackSeparately;
        var voulus = r.carres.ToDictionary(c => AssetDatabase.AssetPathToGUID(VilleCalculee.Fiches + CarreVille.Nom(c) + ".carre"), CarreVille.Nom); foreach (var e in g.entries.ToList()) if (!voulus.ContainsKey(e.guid)) g.RemoveAssetEntry(e, false);
        foreach (var v in voulus.OrderBy(v => v.Value, System.StringComparer.Ordinal)) { var e = s.FindAssetEntry(v.Key); if (e != null && e.address == v.Value && e.parentGroup == g) continue; e = s.CreateOrMoveEntry(v.Key, g, false, false); e.address = v.Value; } EditorUtility.SetDirty(g); EditorUtility.SetDirty(s);
    }
}
#else
public static class AdressesVille { public static void Mettre(ReglagesVille r) { } }
#endif
