using UnityEngine;

public static partial class SceneEssai
{
    /// <summary>Ruelles de 1,3 à 2,6 m de large, avec des angles et une impasse, et une rangée de poteaux.</summary>
    private static void Element03Camera()
    {
        var g = Groupe("Ruelles", new Vector3(-60f, 0f, 20f));
        var mur = Matiere("Mur", new Color(0.72f, 0.66f, 0.56f));
        void Mur(float x1, float z1, float x2, float z2) => // bloc plein entre deux coins
            Poser("Pâté de maisons", g, new Vector3((x1 + x2) * 0.5f, 0f, (z1 + z2) * 0.5f), new Vector3(Mathf.Abs(x2 - x1), 4f, Mathf.Abs(z2 - z1)), mur);
        // Tour de 24 × 24 m, fermée ; des îlots dedans laissent des ruelles de largeurs différentes
        Mur(-13f, -13f, -12f, 13f); Mur(12f, -13f, 13f, 13f); Mur(-12f, 12f, 12f, 13f); Mur(-12f, -13f, -1f, -12f); Mur(1.6f, -13f, 12f, -12f);
        Mur(-10.7f, -10f, -4f, -2f);   // ruelle de 1,3 m à gauche, 2 m en bas
        Mur(-2.5f, -10f, 3f, -2f);     // 1,5 m
        Mur(5f, -10.5f, 10.2f, -0.5f); // 2 m, 1,8 m
        Mur(-10f, 0f, -3f, 10.4f);     // 2 m, 1,6 m
        Mur(-1.6f, 0f, 3.5f, 4f);      // 1,4 m
        Mur(-1.6f, 5.3f, 3.5f, 10f);   // 1,3 m
        Mur(5.5f, 1.2f, 9.4f, 10.7f);  // 2 m, 2,6 m, 1,3 m
        Mur(3.5f, 7f, 5.5f, 8f);       // impasse

        var p = Groupe("Poteaux", new Vector3(-20f, 0f, 40f));
        for (int i = 0; i < 9; i++) Poser("Poteau " + (i + 1), p, new Vector3(i * 1.6f, 0f, 0f), new Vector3(0.25f, 3.5f, 0.25f), Matiere("Poteau", new Color(0.3f, 0.3f, 0.32f)));

        // Ruelle droite de 1,5 m, et un mur seul pour le changement d'épaule
        var r = Groupe("Ruelle droite", new Vector3(-20f, 0f, 60f));
        Poser("Gauche", r, new Vector3(-1.75f, 0f, 5f), new Vector3(2f, 4f, 10f), mur);
        Poser("Droite", r, new Vector3(1.75f, 0f, 5f), new Vector3(2f, 4f, 10f), mur);
        Poser("Mur seul", Groupe("Mur pour l'épaule", new Vector3(0f, 0f, 60f)), new Vector3(1f, 0f, 5f), new Vector3(1f, 4f, 10f), mur);
    }
}
