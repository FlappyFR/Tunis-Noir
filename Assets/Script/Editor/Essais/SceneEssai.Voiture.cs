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
        // Un passager : il monte quand le joueur est au volant, et descend avec lui
        var passager = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Characters/Rocketbox/Male_Adult_01.prefab"));
        passager.name = "Passager de test";
        passager.transform.SetParent(g, false);
        passager.transform.localPosition = new Vector3(4f, 0f, 1.5f);
        passager.transform.localRotation = Quaternion.Euler(0f, 235f, 0f);
        passager.GetComponentInChildren<Animator>().runtimeAnimatorController = AnimationsDuPassager();
        passager.AddComponent<PassagerVoiture>();
    }

    /// <summary>Marche et attente, partagées avec les passants.</summary>
    internal static RuntimeAnimatorController AnimationsDuPassager() =>
        AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Characters/Pedestrian.prefab").GetComponentInChildren<Animator>().runtimeAnimatorController;
}
