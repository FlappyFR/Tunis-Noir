using UnityEditor;
using UnityEngine;

public static partial class SceneEssai
{
    /// <summary>Milieu de la rue des habitants : l'épicerie, le café et l'étal du pêcheur, sur le même trottoir.</summary>
    public static readonly Vector3 RueDesHabitants = new Vector3(-160f, 0f, 130f);

    // Une petite rue où trois personnes finissent par connaître le joueur (docs/LA_RUE_REAGIT.md, partie 5)
    private static void ElementHabitants()
    {
        var g = Groupe("Rue des habitants", RueDesHabitants);
        var bitume = MatiereRue("Rue bitume", "Bitume", 4f, new Color(0.8f, 0.8f, 0.8f), 0.18f);
        var trottoir = MatiereRue("Rue trottoir", "Trottoir", 2.4f, new Color(0.95f, 0.93f, 0.9f));
        Material[] murs = { MatiereRue("Façade ocre", "EnduitUse", 3f, new Color(1f, 0.86f, 0.66f)), MatiereRue("Façade blanche", "Enduit", 3f, new Color(1f, 0.98f, 0.94f)), MatiereRue("Façade usée", "EnduitUse", 3f, Color.white) };
        var volet = Matiere("Volet", new Color(0.13f, 0.32f, 0.5f));
        var bois = Matiere("Bois", new Color(0.33f, 0.20f, 0.11f));
        var metal = Matiere("Métal", new Color(0.62f, 0.62f, 0.60f));
        new Maconnerie().Bloc(-30f, 30f, 0f, 0.012f, -4f, 4f, false).Finir("Bitume", g, bitume);
        new Maconnerie().Bloc(-30f, 30f, 0f, 0.14f, 4f, 7f).Bloc(-30f, 30f, 0f, 0.14f, -7f, -4f).Finir("Trottoirs", g, trottoir);
        for (int i = 0; i < 3; i++)
        {
            // Une pièce ouverte sur le trottoir : l'habitant peut y rentrer
            float c = -12f + i * 12f;
            new Maconnerie().Bloc(c - 6f, c - 1.2f, 0f, 4.6f, 7f, 7.3f).Bloc(c + 1.2f, c + 6f, 0f, 4.6f, 7f, 7.3f).Bloc(c - 1.2f, c + 1.2f, 2.5f, 4.6f, 7f, 7.3f)
                .Bloc(c - 6f, c - 5.8f, 0f, 4.6f, 7.3f, 13f).Bloc(c + 5.8f, c + 6f, 0f, 4.6f, 7.3f, 13f).Bloc(c - 5.8f, c + 5.8f, 0f, 4.6f, 12.8f, 13f).Bloc(c - 6f, c + 6f, 4.6f, 4.8f, 7f, 13f).Finir("Boutique " + (i + 1), g, murs[i]);
            new Maconnerie().Bloc(c - 5.8f, c + 5.8f, 0f, 0.14f, 7f, 12.8f).Finir("Sol " + (i + 1), g, trottoir);
            new Maconnerie().Bloc(c - 2.4f, c + 2.4f, 2.62f, 2.7f, 5.7f, 7f, false).Finir("Auvent " + (i + 1), g, volet);
        }
        // L'épicerie : des cageots pleins
        Color[] fruits = { new Color(0.75f, 0.2f, 0.1f), new Color(0.85f, 0.5f, 0.08f), new Color(0.3f, 0.45f, 0.12f) };
        for (int i = 0; i < 3; i++)
        {
            Poser("Cageot", g, new Vector3(-15.4f + i * 0.75f, 0.14f, 6.5f), new Vector3(0.68f, 0.55f, 0.6f), bois);
            Poser("Fruits", g, new Vector3(-15.4f + i * 0.75f, 0.69f, 6.5f), new Vector3(0.6f, 0.07f, 0.52f), Matiere("Fruits " + (i + 1), fruits[i]));
        }
        // Le café : une table et deux chaises
        Rond("Plateau", g, new Vector3(3.2f, 0.88f, 6f), 0.7f, 0.03f, Vector3.up, metal);
        Rond("Pied", g, new Vector3(3.2f, 0.5f, 6f), 0.06f, 0.72f, Vector3.up, metal);
        foreach (float x in new[] { 2.4f, 4f })
        {
            Poser("Chaise", g, new Vector3(x, 0.55f, 6f), new Vector3(0.4f, 0.04f, 0.4f), volet);
            Poser("Dossier", g, new Vector3(x + (x < 3f ? -0.19f : 0.19f), 0.59f, 6f), new Vector3(0.03f, 0.42f, 0.4f), volet);
            for (int k = 0; k < 4; k++) Poser("Pied", g, new Vector3(x + (k % 2 == 0 ? -0.17f : 0.17f), 0.14f, 6f + (k < 2 ? -0.17f : 0.17f)), new Vector3(0.03f, 0.41f, 0.03f), metal);
        }
        // Le pêcheur : un étal de glace
        Poser("Étal", g, new Vector3(14.6f, 0.14f, 6.3f), new Vector3(1.6f, 0.75f, 0.8f), Matiere("Volet", default));
        Poser("Glace", g, new Vector3(14.6f, 0.89f, 6.3f), new Vector3(1.5f, 0.06f, 0.7f), Matiere("Glace", new Color(0.86f, 0.92f, 0.95f)));
        for (int i = 0; i < 5; i++) Poser("Poisson", g, new Vector3(14.05f + i * 0.27f, 0.95f, 6.25f + i % 2 * 0.1f), new Vector3(0.1f, 0.05f, 0.42f), metal);

        Habitant("Moncef", g, new Vector3(-12f + 1.8f, 0.14f, 6.2f), -12f);
        Habitant("Walid", g, new Vector3(-1.6f, 0.14f, 6f), 0f);
        Habitant("Am Salah", g, new Vector3(13.2f, 0.14f, 6f), 12f);
    }

    private static void Habitant(string nom, Transform rue, Vector3 place, float porte)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(FabriqueHabitants.Dossier + nom + ".prefab");
        if (prefab == null) { Debug.LogWarning("Habitant à fabriquer d'abord : " + nom); return; }
        var dedans = new GameObject("Chez " + nom).transform;
        dedans.SetParent(rue, false);
        dedans.localPosition = new Vector3(porte, 0.14f, 10.5f); // le dos à la rue
        var o = (GameObject)PrefabUtility.InstantiatePrefab(prefab, rue);
        o.transform.SetLocalPositionAndRotation(place, Quaternion.Euler(0f, 180f, 0f));
        var s = new SerializedObject(o.GetComponent<Reconnaissance>());
        s.FindProperty("boutique").objectReferenceValue = dedans;
        s.ApplyModifiedPropertiesWithoutUndo();
    }
}
