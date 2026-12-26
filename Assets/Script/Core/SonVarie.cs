using UnityEngine;

/// <summary>
/// Un son et ses variantes : à chaque fois, un des fichiers au hasard (jamais deux fois le même de suite),
/// un peu plus grave ou plus aigu, un peu plus ou moins fort. Quelques fichiers suffisent pour ne jamais entendre une répétition.
/// </summary>
[System.Serializable]
public class SonVarie
{
    [Tooltip("Un ou plusieurs fichiers. Vide = muet.")]
    public AudioClip[] fichiers = new AudioClip[0];
    [Range(0f, 1f)] public float volume = 1f;
    [Tooltip("Hauteur : 1 = comme le fichier, moins = plus grave (grosse arme), plus = plus aigu.")]
    [Range(0.5f, 1.5f)] public float hauteur = 1f;
    [Tooltip("Écart de hauteur au hasard à chaque fois (0,04 = 4 % plus grave ou plus aigu).")]
    [Range(0f, 0.3f)] public float variation = 0.04f;

    private const float VariationDuVolume = 0.12f;
    private int dernier = -1;

    /// <summary>Choisit la prochaine variante. Faux s'il n'y a aucun son.</summary>
    public bool Choisir(out AudioClip fichier, out float force, out float ton)
    {
        fichier = null;
        force = volume * Random.Range(1f - VariationDuVolume, 1f);
        ton = hauteur * Random.Range(1f - variation, 1f + variation);
        int nombre = fichiers != null ? fichiers.Length : 0;
        if (nombre == 0) return false;
        int i = Random.Range(0, nombre);
        if (nombre > 1 && i == dernier) i = (i + Random.Range(1, nombre)) % nombre;
        dernier = i;
        fichier = fichiers[i];
        return fichier != null;
    }
}
