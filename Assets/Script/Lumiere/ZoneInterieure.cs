using UnityEngine;

/// <summary>Une pièce (docs/LUMIERE.md, parties 4, 8 et 13).</summary>
public class ZoneInterieure : MonoBehaviour
{
    /// <summary>À quel point l'œil du joueur est dans une pièce sombre, de 0 à 1.</summary>
    public static float Sombre { get; private set; }
}
