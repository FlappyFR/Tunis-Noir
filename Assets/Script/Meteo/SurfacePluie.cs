using System.Collections.Generic;
using UnityEngine;

/// <summary>Cette surface a son propre bruit sous la pluie : un toit en tôle, une bâche, un bassin (docs/METEO.md, partie 11). À poser sur l'objet ; les voitures comptent toutes seules comme de la tôle.</summary>
[DisallowMultipleComponent]
public class SurfacePluie : MonoBehaviour
{
    public enum Genre { Tole, Bache, Eau }
    public Genre genre;
    private static readonly List<SurfacePluie> toutes = new List<SurfacePluie>();
    public static IReadOnlyList<SurfacePluie> Toutes => toutes;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() => toutes.Clear();
    private Collider forme;
    private void Awake() => TryGetComponent(out forme);
    private void OnEnable() => toutes.Add(this);
    private void OnDisable() => toutes.Remove(this);
    /// <summary>Le point de cette surface le plus près de l'oreille.</summary>
    public Vector3 Point(Vector3 oreille) => forme != null ? forme.bounds.ClosestPoint(oreille) : transform.position;
}
