using System.Collections.Generic;
using UnityEngine;

/// <summary>Une rampe d'escalier ou un garde-corps que la main peut suivre. À placer au départ de la rampe ; « arrivee » est l'autre bout, dans son repère.</summary>
[DisallowMultipleComponent]
public class Rampe : MonoBehaviour
{
    public Vector3 arrivee = new Vector3(0f, 2f, 3.6f);
    [Tooltip("Demi-largeur de la main courante, en mètres.")] public float rayon = 0.025f;

    public static readonly List<Rampe> Toutes = new List<Rampe>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() => Toutes.Clear();
    private void OnEnable() { if (!Toutes.Contains(this)) Toutes.Add(this); }
    private void OnDisable() => Toutes.Remove(this);

    public Vector3 A => transform.position;
    public Vector3 B => transform.TransformPoint(arrivee);

    /// <summary>Point de la rampe en face de celui-ci, avancé de « devant » mètres dans cette direction. Faux au-delà des bouts.</summary>
    public bool Suivre(Vector3 ici, Vector3 direction, float devant, out Vector3 point, out Vector3 sens)
    {
        Vector3 a = A, ab = B - a, plat = new Vector3(ab.x, 0f, ab.z);
        sens = ab.normalized * (Vector3.Dot(direction, plat) >= 0f ? 1f : -1f);
        float t = Vector3.Dot(new Vector3(ici.x - a.x, 0f, ici.z - a.z), plat) / Mathf.Max(0.001f, plat.sqrMagnitude);
        t += devant * (Vector3.Dot(direction, plat) >= 0f ? 1f : -1f) / Mathf.Max(0.01f, plat.magnitude);
        point = a + ab * t;
        return t > 0f && t < 1f;
    }

    private void OnDrawGizmosSelected() { Gizmos.color = Color.yellow; Gizmos.DrawLine(A, B); }
}
