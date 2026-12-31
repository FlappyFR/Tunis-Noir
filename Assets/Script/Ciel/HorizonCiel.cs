using UnityEngine;

/// <summary>
/// La ville se fond dans le ciel (docs/CIEL.md, partie 5) : le brouillard prend la couleur du ciel à l'horizon, là où regarde la caméra. Face au couchant il est orange, dos au soleil il est bleu.
/// </summary>
[AddComponentMenu("")] // créé avec CielMeteo
public class HorizonCiel : MonoBehaviour
{
    public Color Couleur { get; private set; } = Color.grey;
    private bool neuf = true;
    /// <summary>Jusqu'où monte la brume dans le ciel, en degrés.</summary>
    public static float HauteurDuVoile(float visibilite) => Mathf.Min(90f, 12000f / Mathf.Max(1f, visibilite));

    /// <summary>ciel : couleur du ciel à l'horizon dans cette direction, air épais compris.</summary>
    internal Color Suivre(Color ciel, bool toutDeSuite)
    {
        ciel.r = Mathf.Min(ciel.r, 1.6f); ciel.g = Mathf.Min(ciel.g, 1.6f); ciel.b = Mathf.Min(ciel.b, 1.6f);
        Couleur = neuf || toutDeSuite ? ciel : Color.Lerp(Couleur, ciel, 1f - Mathf.Exp(-Time.deltaTime * 3f / 0.3f)); neuf = false;
        var c = Couleur; c.a = 1f; return Couleur = c;
    }
}
