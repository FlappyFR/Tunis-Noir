using System;
using UnityEngine;

/// <summary>Toute la ville vue de loin : une silhouette et un sol par carré, toujours en mémoire.</summary>
public class LoinVille : ScriptableObject { public CarreLoin[] carres = new CarreLoin[0]; }
[Serializable] public struct CarreLoin { public Vector2Int carre; public Mesh batiments, sol; }
