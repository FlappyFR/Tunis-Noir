using UnityEngine;

/// <summary>La nuit où il neige (docs/METEO.md, partie 8). Écrite à l'étape 12 ; en attendant, la route n'en sait rien.</summary>
public static partial class NuitDeNeige
{
    /// <summary>Adhérence de la route enneigée. 1 : pas de neige.</summary>
    public static float Adherence { get; private set; } = 1f;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() => Adherence = 1f;
}
