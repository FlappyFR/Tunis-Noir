using UnityEditor;
using UnityEngine;

/// <summary>Crée les fiches du ciel qui manquent : une par temps, une par qualité. Ne touche jamais à une fiche déjà là.</summary>
public static class FabriqueCiel
{
    [MenuItem("Tunis Noir/Ciel/Créer les fiches qui manquent")]
    public static void Creer()
    {
        Dossier("Assets/Resources/Meteo", "FichesCiel"); Dossier("Assets/Resources/Reglages", "Ciel");
        foreach (Ciel c in System.Enum.GetValues(typeof(Ciel))) Neuve<FicheCiel>($"Assets/Resources/Meteo/FichesCiel/{c}.asset", f => f.Remplir(c));
        foreach (NiveauLumiere n in System.Enum.GetValues(typeof(NiveauLumiere))) Neuve<QualiteCiel>($"Assets/Resources/Reglages/Ciel/{n}.asset", q => q.Regler(n));
        AssetDatabase.SaveAssets();
    }
    /// <summary>Remet les fiches déjà là aux valeurs de départ (réglage du ciel).</summary>
    public static void Remettre() { foreach (Ciel c in System.Enum.GetValues(typeof(Ciel))) { var f = AssetDatabase.LoadAssetAtPath<FicheCiel>($"Assets/Resources/Meteo/FichesCiel/{c}.asset"); if (f != null) { f.Remplir(c); EditorUtility.SetDirty(f); } } AssetDatabase.SaveAssets(); }
    /// <summary>La visibilité de METEO.md, qui décide : 10 km au grand soleil, 150 m dans le sable.</summary>
    public static void RendreLaVisibilite() { foreach (var (c, v) in new[] { (Ciel.GrandSoleil, 10000f), (Ciel.VentDeSable, 150f) }) { var f = AssetDatabase.LoadAssetAtPath<FicheMeteo>($"Assets/Resources/Meteo/Fiches/{c}.asset"); if (f != null) { f.visibilite = v; EditorUtility.SetDirty(f); } } AssetDatabase.SaveAssets(); }
    private static void Dossier(string dans, string nom) { if (!AssetDatabase.IsValidFolder(dans + "/" + nom)) AssetDatabase.CreateFolder(dans, nom); }
    private static void Neuve<T>(string ou, System.Action<T> remplir) where T : ScriptableObject { if (AssetDatabase.LoadAssetAtPath<T>(ou) != null) return; var o = ScriptableObject.CreateInstance<T>(); remplir(o); AssetDatabase.CreateAsset(o, ou); }
}
