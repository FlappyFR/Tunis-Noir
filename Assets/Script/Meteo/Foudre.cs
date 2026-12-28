using UnityEngine;

/// <summary>L'orage qui approche, les éclairs, le tonnerre, les coupures (docs/METEO.md, partie 2). Étape 6.</summary>
public static partial class Foudre
{
    /// <summary>L'orage arrive, de 0 à 1 : le ciel vire au violet avant la première goutte.</summary>
    public static float Approche { get; private set; }
}
