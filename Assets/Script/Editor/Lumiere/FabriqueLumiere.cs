using UnityEditor;
using UnityEngine;

/// <summary>Crée les fiches de docs/LUMIERE.md qui manquent. Une fiche déjà là n'est jamais écrasée.</summary>
public static partial class FabriqueLumiere
{
    private const string Dossier = "Assets/Resources/Reglages/Lumiere";

    [MenuItem("Tunis Noir/Lumière/Créer les fiches manquantes")]
    public static void Creer()
    {
        if (!AssetDatabase.IsValidFolder(Dossier)) AssetDatabase.CreateFolder("Assets/Resources/Reglages", "Lumiere");
        foreach (NiveauLumiere n in System.Enum.GetValues(typeof(NiveauLumiere))) Fiche<QualiteLumiere>(n.ToString(), q => q.Regler(n));
        Suite();
        AssetDatabase.SaveAssets();
    }

    static partial void Suite();

    private static void Fiche<T>(string nom, System.Action<T> regler) where T : ScriptableObject
    {
        string chemin = $"{Dossier}/{nom}.asset";
        if (AssetDatabase.LoadAssetAtPath<T>(chemin) != null) return;
        var f = ScriptableObject.CreateInstance<T>();
        regler(f);
        AssetDatabase.CreateAsset(f, chemin);
    }
}
