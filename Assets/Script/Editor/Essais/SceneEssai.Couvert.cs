using UnityEngine;

public static partial class SceneEssai
{
    /// <summary>À couvert : murs hauts et bas, muret trop bas, mur trop étroit, mur qui baisse, pâté de maisons à contourner. Le joueur arrive du côté -z, la face est en z = 0.</summary>
    private static void ElementCouvert()
    {
        var beton = Matiere("Beton", new Color(0.55f, 0.54f, 0.52f), 2f);
        var g = Groupe("Couverts", new Vector3(20f, 0f, -60f));
        void Mur(string nom, float x, float largeur, float h, float e = 0.3f, float z = 0f) => Poser(nom, g, new Vector3(x, 0f, z + e * 0.5f), new Vector3(largeur, h, e), beton);
        Mur("Mur haut de 2,2 m", 0f, 4f, 2.2f);
        Mur("Mur bas de 1 m", 9f, 3f, 1f);
        Mur("Mur bas de 1,3 m", 18f, 3f, 1.3f);
        Mur("Muret de 0,7 m", 27f, 3f, 0.7f);
        Mur("Poteau large de 0,5 m", 34f, 0.5f, 2.2f);
        Mur("Mur bas de 0,85 m", 41f, 3f, 0.85f);
        // Un mur haut, puis plus bas, sans rupture
        Mur("Mur haut avant le mur bas", 49f, 3f, 2.2f);
        Mur("Mur bas après le mur haut", 52f, 3f, 1.15f);
        Mur("Bloc à contourner", 62f, 2.6f, 2.2f, 2.6f);
        // Deux couverts face à face, séparés de 6 m
        Mur("Premier couvert", 74f, 2.5f, 2f);
        Mur("Deuxième couvert", 76.5f, 2.5f, 1.2f, 0.3f, 6f);
        Mur("Mur bas de 1,5 m", 86f, 3f, 1.5f);
    }
}
