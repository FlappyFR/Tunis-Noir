using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>Les fiches de sol de départ (docs/TERRAIN.md, « Sentir le sol »). Ne touche jamais à celles qui existent : l'équipe les règle dans l'inspecteur.</summary>
public static class FichesSols
{
    private const string Dossier = "Assets/Resources/Sols/";
    [MenuItem("Tunis Noir/Ville/Créer les fiches de sol qui manquent")]
    public static void Creer()
    {
        Directory.CreateDirectory(Dossier); int n = 0; void Un(string nom, float volume, float hauteur, float vibration, float regulier, float joints, params string[] sols) { string p = Dossier + nom + ".asset"; if (File.Exists(p)) return; var t = ScriptableObject.CreateInstance<TypeSol>(); (t.volume, t.hauteur, t.vibration, t.regulier, t.joints, t.sols) = (volume, hauteur, vibration, regulier, joints, sols); AssetDatabase.CreateAsset(t, p); n++; }
        Un("Bitume usé", 1f, 1f, 0.035f, 0f, 1f, "Route", "Parking"); Un("Dalles", 1.05f, 1.08f, 0.07f, 0.8f, 0.6f, "Pietonne", "Place"); Un("Carrelage de trottoir", 1.05f, 1.16f, 0.05f, 0.6f, 0.4f, "Trottoir", "Cour"); Un("Sable", 0.55f, 0.72f, 0.05f, 0f, 1f, "Plage");
        Un("Terre", 0.85f, 0.86f, 0.14f, 0f, 1f, "Terrain", "Parc"); Un("Croûte de sel", 0.9f, 0.8f, 0.1f, 0f, 1f, "Marais"); Un("Rails", 1.05f, 1.25f, 0.2f, 1f, 1.5f, "Rail"); Un("Quai", 1f, 0.95f, 0.09f, 0.5f, 2f, "Digue");
        AssetDatabase.SaveAssets(); Debug.Log(n + " fiches de sol créées.");
    }
}
