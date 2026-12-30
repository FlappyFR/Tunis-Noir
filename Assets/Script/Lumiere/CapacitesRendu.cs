using UnityEngine;

/// <summary>
/// Ce que cette version d'Unity et cette carte graphique savent faire (docs/LUMIERE.md, partie 1). Personne d'autre ne pose la question ailleurs.
/// Avant la 6.7, les rebonds et les reflets dans l'image restent coupés : le jour où la version change, ils s'ouvrent ici.
/// </summary>
public static class CapacitesRendu
{
    public const int VersionDesRebonds = 60007;

    private static int version = -1;
    /// <summary>6000.6.12f1 donne 60006.</summary>
    public static int Version => version >= 0 ? version : version = Lire(Application.unityVersion);

    /// <summary>La lumière qui rebondit (Surface Cache Global Illumination).</summary>
    public static bool Rebonds => Version >= VersionDesRebonds && SystemInfo.supportsComputeShaders;
    /// <summary>Les reflets dans l'image (Screen Space Reflection).</summary>
    public static bool RefletsDansLImage => Version >= VersionDesRebonds;
    public static bool AgX => Version >= VersionDesRebonds;
    /// <summary>Ground Truth Ambient Occlusion.</summary>
    public static bool ContactPrecis => Version >= VersionDesRebonds;
    /// <summary>La carte est prévue pour le ray tracing. Le jeu n'en lance aucun pour autant.</summary>
    public static bool CarteARayons => SystemInfo.supportsRayTracing;
    /// <summary>Le tri par la carte graphique a besoin des compute shaders.</summary>
    public static bool TriParLaCarte => SystemInfo.supportsComputeShaders;
    /// <summary>La reconstruction de l'image (STP) aussi.</summary>
    public static bool Reconstruction => SystemInfo.supportsComputeShaders;

    public static int Lire(string texte)
    {
        var m = (texte ?? "").Split('.');
        return m.Length >= 2 && int.TryParse(m[0], out int a) && int.TryParse(m[1], out int b) ? a * 10 + b : 0;
    }

    /// <summary>En une ligne, pour le panneau et le compte rendu.</summary>
    public static string Resume => $"Unity {Application.unityVersion}, {SystemInfo.graphicsDeviceType}, {SystemInfo.graphicsDeviceName} ; rebonds {(Rebonds ? "oui" : "attendent la 6.7")}, reflets dans l'image {(RefletsDansLImage ? "oui" : "attendent la 6.7")}";
}
