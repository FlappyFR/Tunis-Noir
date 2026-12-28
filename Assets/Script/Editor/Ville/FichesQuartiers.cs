using System.Collections.Generic;
using System.IO;
using System.Linq;
using TunisNoir.Ville;
using UnityEditor;
using UnityEngine;

/// <summary>Les fiches de quartier et le dictionnaire des styles : créés une fois à partir du document, ensuite l'équipe les règle dans l'Inspecteur.</summary>
public static class FichesQuartiers
{
    public const string Dossier = "Assets/Ville/Quartiers/", Styles = "Assets/Ville/Quartiers/Styles.asset";
    public static List<QuartierArchi> Lire() { var l = AssetDatabase.FindAssets("t:FicheQuartierArchi", new[] { "Assets/Ville/Quartiers" }).Select(g => AssetDatabase.LoadAssetAtPath<FicheQuartierArchi>(AssetDatabase.GUIDToAssetPath(g))).OrderBy(f => f.ordre).ThenBy(f => f.name, System.StringComparer.Ordinal).Select(f => f.donnees).ToList(); return l.Count > 0 ? l : QuartiersLaGoulette.Creer(); }
    public static List<RegleArchi> Regles() { var d = AssetDatabase.LoadAssetAtPath<DictionnaireStyles>(Styles); return d != null && d.regles.Count > 0 ? d.regles : CatalogueDeBase.Regles(); }
    [MenuItem("Tunis Noir/Ville/Créer les fiches de quartier manquantes")]
    public static void Creer()
    {
        Directory.CreateDirectory(Dossier); int k = 0; foreach (var q in QuartiersLaGoulette.Creer()) { string p = Dossier + string.Concat(q.nom.Where(c => c != ',' && c != '\'')) + ".asset"; k++; if (File.Exists(p)) continue; var f = ScriptableObject.CreateInstance<FicheQuartierArchi>(); f.ordre = k; f.donnees = q; AssetDatabase.CreateAsset(f, p); }
        if (!File.Exists(Styles)) { var d = ScriptableObject.CreateInstance<DictionnaireStyles>(); d.regles = CatalogueDeBase.Regles(); AssetDatabase.CreateAsset(d, Styles); } AssetDatabase.SaveAssets();
    }
}
