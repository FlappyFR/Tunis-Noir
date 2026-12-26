using UnityEngine;

public static partial class SceneEssai
{
    /// <summary>Sauts et chutes : des plateformes de hauteurs connues, un muret, un mur, une pente descendante.</summary>
    private static void ElementSauts()
    {
        var g = Groupe("Sauts et chutes", new Vector3(100f, 0f, 0f));
        var beton = Matiere("Beton", new Color(0.55f, 0.54f, 0.52f), 2f);
        float[] hauteurs = { 0.8f, 2f, 4f, 4.9f, 5.5f };
        for (int i = 0; i < hauteurs.Length; i++)
            Poser($"Plateforme de {hauteurs[i]} m", g, new Vector3(i * 8f, 0f, 0f), new Vector3(5f, hauteurs[i], 14f), beton); // de z = -7 à z = 7
        Poser("Muret de 0,8 m", g, new Vector3(-10f, 0f, 20f), new Vector3(5f, 0.8f, 0.5f), beton);
        Poser("Mur de 3 m", g, new Vector3(-18f, 0f, 20f), new Vector3(5f, 3f, 0.4f), beton);
        // Pente de 15 degrés qui descend vers +z, et sa plateforme de départ
        var pente = Bloc("Pente de 15 degrés", g, Vector3.zero, new Vector3(6f, 0.4f, 24f), beton).transform;
        pente.localRotation = Quaternion.Euler(15f, 0f, 0f);
        pente.localPosition = new Vector3(44f, 12f * Mathf.Sin(15f * Mathf.Deg2Rad) - 0.2f, 12f * Mathf.Cos(15f * Mathf.Deg2Rad));
        Poser("Départ de la pente", g, new Vector3(44f, 0f, -6f), new Vector3(6f, 24f * Mathf.Sin(15f * Mathf.Deg2Rad), 12f), beton);
    }
}
