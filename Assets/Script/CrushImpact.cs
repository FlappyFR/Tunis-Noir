using UnityEngine;

/// <summary>
/// Un contact qui froisse la carrosserie, dans le repère de la voiture (utilisé par VehicleDeformation et DeformableMesh).
///
/// L'obstacle est vu comme une surface plane posée sur la tôle, avec sa vraie largeur et sa vraie hauteur :
/// un mur écrase tout l'avant à plat, un poteau creuse un sillon, un muret n'écrase que le bas.
/// La tôle au contact recule de "depth", et ce recul diminue peu à peu sur "length" mètres derrière elle,
/// comme un accordéon : l'avant ne se retourne jamais à travers l'arrière.
/// </summary>
public struct CrushImpact
{
    /// <summary>Point de la tôle au contact de l'obstacle.</summary>
    public Vector3 point;
    /// <summary>Direction qui entre dans la voiture, perpendiculaire à l'obstacle (unitaire).</summary>
    public Vector3 inward;
    /// <summary>Direction dans laquelle la tôle est poussée (unitaire, surtout vers l'intérieur).</summary>
    public Vector3 direction;
    /// <summary>Les deux axes de la surface de l'obstacle (unitaires).</summary>
    public Vector3 axisA, axisB;
    /// <summary>Étendue de l'obstacle le long de ces axes, par rapport à "point".</summary>
    public float minA, maxA, minB, maxB;
    /// <summary>Recul au contact, longueur froissée derrière, et largeur de l'atténuation sur les bords (m).</summary>
    public float depth, length, margin;
    /// <summary>Distance maximale au point de contact, le long de la surface (m).</summary>
    public float radius;

    /// <summary>Distance de la surface de contact au-delà de laquelle rien ne bouge.</summary>
    public float Reach => radius + margin;

    /// <summary>De combien recule la tôle à cette position (m).</summary>
    public float PushAt(Vector3 position)
    {
        Vector3 rel = position - point;
        float along = Vector3.Dot(rel, inward);
        if (along >= length) return 0f;

        // Distance hors de l'obstacle, le long de sa surface
        float a = Vector3.Dot(rel, axisA), b = Vector3.Dot(rel, axisB);
        float outA = Mathf.Max(minA - a, a - maxA, 0f), outB = Mathf.Max(minB - b, b - maxB, 0f);
        float outside = Mathf.Sqrt(outA * outA + outB * outB);
        outside = Mathf.Max(outside, Mathf.Sqrt(a * a + b * b) - radius);
        if (outside >= margin) return 0f;

        float side = outside <= 0f ? 1f : 1f - Mathf.SmoothStep(0f, 1f, outside / margin);
        float behind = along <= 0f ? 1f : 1f - along / length;
        return depth * side * behind;
    }
}

/// <summary>Comportement de la tôle d'une voiture : zones souples et rigides, durcissement, plis.</summary>
[System.Serializable]
public struct CrushSettings
{
    [Tooltip("Enfoncement maximal de l'avant, en mètres (zone de déformation).")]
    public float frontLimit;
    [Tooltip("Enfoncement maximal de l'arrière, en mètres.")]
    public float rearLimit;
    [Tooltip("Enfoncement maximal de l'habitacle (portières, toit), en mètres : il est bien plus rigide.")]
    public float cabinLimit;
    [Tooltip("Où commence l'avant souple, en mètres devant l'origine de la voiture (axe Z).")]
    public float cabinFrontZ;
    [Tooltip("Où commence l'arrière souple (axe Z, négatif).")]
    public float cabinRearZ;
    [Tooltip("Longueur du passage progressif entre l'habitacle et les zones souples, en mètres.")]
    public float transition;
    [Tooltip("Résistance de la tôle déjà enfoncée : 0 = comme neuve, 1 = ne bouge plus une fois à sa limite.")]
    [Range(0f, 1f)] public float hardening;
    [Tooltip("Force des plis de la tôle froissée. 0 = parfaitement lisse.")]
    [Range(0f, 1f)] public float wrinkles;
    [Tooltip("Taille d'un pli, en mètres.")]
    public float wrinkleSize;

    public static CrushSettings Default => new CrushSettings
    {
        frontLimit = 0.55f, rearLimit = 0.5f, cabinLimit = 0.16f,
        cabinFrontZ = 0.9f, cabinRearZ = -1.1f, transition = 0.5f,
        hardening = 0.6f, wrinkles = 0.2f, wrinkleSize = 0.2f
    };

    public readonly float MaxLimit => Mathf.Max(frontLimit, Mathf.Max(rearLimit, cabinLimit));

    /// <summary>Enfoncement maximal à cette position le long de la voiture (m).</summary>
    public readonly float LimitAt(float z)
    {
        float t = Mathf.Max(transition, 0.01f);
        float front = Mathf.SmoothStep(0f, 1f, (z - cabinFrontZ) / t);
        float rear = Mathf.SmoothStep(0f, 1f, (cabinRearZ - z) / t);
        float limit = cabinLimit + (frontLimit - cabinLimit) * front + (rearLimit - cabinLimit) * rear;
        return Mathf.Max(limit, 0.01f);
    }

    /// <summary>
    /// Décalage des plis par mètre d'enfoncement. Dépend seulement de la position dans la voiture :
    /// toujours identique pour un même choc, et continu d'une pièce à sa voisine.
    /// </summary>
    public readonly Vector3 WrinkleAt(Vector3 p)
    {
        if (wrinkles <= 0f) return Vector3.zero;
        float f = 1f / Mathf.Max(wrinkleSize, 0.05f);
        // +50 : PerlinNoise est symétrique autour de zéro
        float x = p.x * f + 50f, y = p.y * f + 50f, z = p.z * f + 50f;
        return new Vector3(
            Mathf.PerlinNoise(y + z * 0.5f, z - y * 0.5f + 7.3f) - 0.5f,
            Mathf.PerlinNoise(x + 3.1f, z + 11.7f) - 0.5f,
            Mathf.PerlinNoise(x + y * 0.5f + 5.9f, y - x * 0.5f + 1.3f) - 0.5f) * (2f * wrinkles);
    }
}
