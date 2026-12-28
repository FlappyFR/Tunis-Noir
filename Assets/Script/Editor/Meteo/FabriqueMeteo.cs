using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>Crée les fichiers de réglage de la météo s'ils manquent : une fiche par temps et les tableaux. Ne touche jamais à ceux qui existent.</summary>
public static partial class FabriqueMeteo
{
    [MenuItem("Tunis Noir/Météo/Créer les fiches qui manquent", priority = 80)]
    public static void Fiches()
    {
        Directory.CreateDirectory("Assets/Resources/Meteo/Fiches");
        foreach (Ciel c in System.Enum.GetValues(typeof(Ciel)))
        {
            string chemin = $"Assets/Resources/Meteo/Fiches/{c}.asset";
            if (AssetDatabase.LoadAssetAtPath<FicheMeteo>(chemin) != null) continue;
            var f = ScriptableObject.CreateInstance<FicheMeteo>();
            f.Remplir(c);
            AssetDatabase.CreateAsset(f, chemin);
        }
        const string reglages = "Assets/Resources/Reglages/ReglagesMeteo.asset";
        if (AssetDatabase.LoadAssetAtPath<ReglagesMeteo>(reglages) == null) AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<ReglagesMeteo>(), reglages);
        AssetDatabase.SaveAssets();
    }
}
