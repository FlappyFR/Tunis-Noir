using UnityEditor;
using UnityEngine;

public static partial class SceneEssai
{
    // Les sons de la ville autour de la rue des habitants (docs/LA_RUE_REAGIT.md, partie 1)
    private static void ElementVille()
    {
        var g = Groupe("Sons de la ville", RueDesHabitants);
        Son("Café", g, new Vector3(1f, 1.6f, 8f));
        Son("Souk", g, new Vector3(-29f, 1.6f, 6f));
        Son("Balcon", g, new Vector3(12f, 4.2f, 7f));
        Son("Friture", g, new Vector3(18f, 1.2f, 6.5f));
        Son("École", g, new Vector3(40f, 2f, 22f));
        Son("Chantier", g, new Vector3(-24f, 2f, 48f));
        // Un petit minaret, au loin
        var pierre = MatiereRue("Façade ocre", "EnduitUse", 3f, new Color(1f, 0.86f, 0.66f));
        new Maconnerie().Bloc(56f, 59.4f, 0f, 15f, 40f, 43.4f).Bloc(55.7f, 59.7f, 15f, 15.4f, 39.7f, 43.7f).Bloc(56.8f, 58.6f, 15.4f, 18f, 40.8f, 42.6f).Finir("Minaret", g, pierre);
        Son("Appel à la prière", g, new Vector3(57.7f, 16.5f, 41.7f));
        Son("Mer", Groupe("Bruit de l'eau", new Vector3(-40f, 0f, -130f)), new Vector3(0f, 0.5f, 0f));
    }

    private static void Son(string nom, Transform parent, Vector3 place)
    {
        var p = AssetDatabase.LoadAssetAtPath<GameObject>(FabriqueVille.Dossier + nom + ".prefab");
        if (p == null) { Debug.LogWarning("Son de ville à fabriquer d'abord : " + nom); return; }
        ((GameObject)PrefabUtility.InstantiatePrefab(p, parent)).transform.localPosition = place;
    }
}
