using System.Collections.Generic;
using UnityEngine;

/// <summary>Un reflet fixe : une par rue ou place, une par intérieur (docs/LUMIERE.md, partie 5). ZoneInterieure en pose une toute seule.</summary>
[DisallowMultipleComponent]
public class SondeFixe : MonoBehaviour
{
    [Tooltip("La boîte où ce reflet sert, en mètres.")] public Vector3 taille = new Vector3(30f, 10f, 30f);
    [Tooltip("Intérieur : ses murs renvoient l'image au bon endroit.")] public bool piece;
    public static readonly List<SondeFixe> Toutes = new List<SondeFixe>();
    public ReflectionProbe Sonde { get; private set; }
    internal int moment = -1;

    private void Start()
    {
        Sonde = gameObject.AddComponent<ReflectionProbe>();
        SondesDeReflet.Preparer(Sonde, taille, 128);
        (Sonde.boxProjection, Sonde.importance, Sonde.farClipPlane, Sonde.blendDistance) = (piece, piece ? 3 : 1, piece ? 30f : 120f, piece ? 0.3f : 3f);
        Toutes.Add(this);
    }
    private void OnDestroy() => Toutes.Remove(this);
}
