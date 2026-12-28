using System.Collections.Generic;
using UnityEngine;

/// <summary>Par où les passants quittent la rue : derrière une vraie porte, ou au bout d'une ruelle hors de vue (docs/METEO.md, partie 3). À poser là où le joueur ne voit plus celui qui arrive.</summary>
public class PointSortie : MonoBehaviour
{
    private static readonly List<PointSortie> tous = new List<PointSortie>();
    public static IReadOnlyList<PointSortie> Tous => tous;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() => tous.Clear();
    [Tooltip("Par où passer avant : devant la porte, le bout de la ruelle. Vide : tout droit.")] public Transform[] chemin = new Transform[0];

    private void OnEnable() => tous.Add(this);
    private void OnDisable() => tous.Remove(this);

    public static PointSortie PlusProche(Vector3 p, float loin)
    {
        PointSortie s = null; float mieux = loin * loin;
        foreach (var x in tous) { float d = (x.transform.position - p).sqrMagnitude; if (d < mieux) (mieux, s) = (d, x); }
        return s;
    }

    private void OnDrawGizmos() { Gizmos.color = new Color(1f, 0.6f, 0.2f); Gizmos.DrawWireCube(transform.position + Vector3.up, new Vector3(0.6f, 2f, 0.6f)); Vector3 a = transform.position; for (int i = chemin.Length - 1; i >= 0; i--) if (chemin[i] != null) { Gizmos.DrawLine(a, chemin[i].position); a = chemin[i].position; } }
}
