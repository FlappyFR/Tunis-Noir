using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Une étendue d'eau : bassin, port, mer (docs/DEPLACEMENT.md, partie 5). À placer au milieu de la surface ; le fond est le décor.
/// Le personnage n'a besoin de rien d'autre pour patauger, nager et plonger.
/// </summary>
[DisallowMultipleComponent]
public class ZoneEau : MonoBehaviour
{
    [Tooltip("Largeur (axe rouge) et longueur (axe bleu) de la surface, en mètres.")] public Vector2 taille = new Vector2(10f, 25f);
    [Tooltip("Plus grande profondeur, en mètres : en dessous, on n'est plus dans cette eau.")] public float profondeurMaximum = 4f;
    [Tooltip("Vitesse de l'eau, en m/s. Zéro : eau calme.")] public Vector3 courant;

    private static readonly List<ZoneEau> toutes = new List<ZoneEau>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() => toutes.Clear();
    private void OnEnable() { if (!toutes.Contains(this)) toutes.Add(this); }
    private void OnDisable() => toutes.Remove(this);

    /// <summary>Hauteur de la surface dans le monde.</summary>
    public float Surface => transform.position.y;

    /// <summary>Ce point est au-dessus ou en dessous de la surface de cette eau.</summary>
    public bool Couvre(Vector3 p)
    {
        Vector3 l = Quaternion.Inverse(Quaternion.Euler(0f, transform.eulerAngles.y, 0f)) * (p - transform.position);
        return Mathf.Abs(l.x) <= taille.x * 0.5f && Mathf.Abs(l.z) <= taille.y * 0.5f;
    }

    /// <summary>L'eau qui passe par la verticale de ce point, ou null. dessus : jusqu'à quelle hauteur au-dessus de la surface on cherche.</summary>
    public static ZoneEau Au(Vector3 p, float dessus = 0f)
    {
        foreach (var z in toutes)
            if (z != null && p.y <= z.Surface + dessus && p.y >= z.Surface - z.profondeurMaximum - 1f && z.Couvre(p)) return z;
        return null;
    }

    /// <summary>Profondeur de l'eau à la verticale de ce point : de la surface au premier décor.</summary>
    public float Profondeur(Vector3 p, MoteurDeplacement moteur) =>
        moteur.Rayon(new Vector3(p.x, Surface + 0.02f, p.z), Vector3.down, profondeurMaximum + 1f, out var fond) ? Mathf.Max(0f, Surface - fond.point.y) : profondeurMaximum;

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.2f, 0.6f, 1f, 0.5f);
        Gizmos.matrix = Matrix4x4.TRS(transform.position, Quaternion.Euler(0f, transform.eulerAngles.y, 0f), Vector3.one);
        Gizmos.DrawWireCube(Vector3.down * profondeurMaximum * 0.5f, new Vector3(taille.x, profondeurMaximum, taille.y));
    }
}
