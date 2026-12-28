using UnityEditor;
using UnityEngine;

public static partial class SceneEssai
{
    /// <summary>Le vendeur du bout de la rue, et une ruelle de 90 cm (docs/METEO.md, partie 9).</summary>
    public static readonly Vector3 VendeurDuCarrefour = new Vector3(-5.6f, 0.14f, 118f), RuelleEtroite = new Vector3(-13f, 0.13f, 118f);

    static partial void ParapluiesDuQuartier(Transform g)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(FabriqueHabitants.Dossier + "Moncef.prefab");
        var mur = MatiereRue("Façade blanche", "Enduit", 3f, new Color(1f, 0.98f, 0.94f));
        float x = RuelleEtroite.x, z = RuelleEtroite.z;
        new Maconnerie().Bloc(x - 1.45f, x - 0.45f, 0f, 3.2f, z - 3f, z + 3f).Bloc(x + 0.45f, x + 1.45f, 0f, 3.2f, z - 3f, z + 3f).Finir("Ruelle étroite", g, mur);
        if (prefab == null) return;
        var o = (GameObject)PrefabUtility.InstantiatePrefab(prefab, g);
        o.name = "Mongi";
        o.transform.SetLocalPositionAndRotation(VendeurDuCarrefour, Quaternion.Euler(0f, 90f, 0f));
        var s = new SerializedObject(o.GetComponent<Reconnaissance>());
        s.FindProperty("cle").stringValue = "mongi"; s.FindProperty("nom").stringValue = "Mongi"; s.FindProperty("vend").stringValue = "des mouchoirs"; s.FindProperty("prix").intValue = 1000; s.FindProperty("phraseGarde").stringValue = "";
        s.ApplyModifiedPropertiesWithoutUndo();
        o.AddComponent<VendeurDeParapluies>();
    }
}
