using UnityEditor;
using UnityEngine;

public static partial class SceneEssai
{
    // Une Carthago garée à côté du départ, pour essayer tout ce qui touche à la voiture. Les essais créent la leur.
    private static void ElementVoiture()
    {
        var g = Groupe("Voiture", new Vector3(-14f, 0f, 10f));
        var auto = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Vehicles/Carthago406/Carthago406.prefab"));
        auto.transform.SetParent(g, false);
        auto.transform.localPosition = new Vector3(0f, 0.05f, 0f);
    }
}
