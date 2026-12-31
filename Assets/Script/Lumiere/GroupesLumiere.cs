using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Les groupes de lumière (docs/LUMIERE.md, partie 13) : une lampe n'éclaire que le sien. Dehors, c'est le groupe de base, celui de tout objet et de toute lampe qui n'a rien demandé.
/// </summary>
public static class GroupesLumiere
{
    public const uint Exterieur = 1u, Interieur = 2u, Tous = Exterieur | Interieur;

    public static uint Lire(Light l) => l.GetUniversalAdditionalLightData().renderingLayers & Tous;
    /// <summary>Le soleil, les phares et la lampe du téléphone éclairent tout ; une lampe d'intérieur, sa pièce.</summary>
    public static void Mettre(Light l, uint groupe) { var d = l.GetUniversalAdditionalLightData(); d.renderingLayers = ((uint)d.renderingLayers & ~Tous) | groupe; }
    public static void Mettre(Renderer r, uint groupe) => r.renderingLayerMask = (r.renderingLayerMask & ~Tous) | groupe;
}
