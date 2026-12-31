using UnityEngine;

/// <summary>
/// Passer d'une vitesse à une autre sans à-coup : l'effort monte, tient, puis se relâche avant d'arriver (courbe en S).
/// Découpé en petits pas : le résultat ne dépend pas du nombre d'images par seconde.
/// </summary>
public static class CourbeAllure
{
    private const float Pas = 1f / 240f;

    /// <summary>Vitesse après dt secondes.</summary>
    /// <param name="effort">Accélération du moment, gardée d'une image à l'autre (négative : il freine).</param>
    /// <param name="maximum">Accélération ou freinage le plus fort, en m/s².</param>
    /// <param name="montee">Temps pour arriver à ce maximum, puis pour le relâcher. 0 : tout de suite.</param>
    /// <param name="distance">Chemin fait pendant ce temps.</param>
    public static float Avancer(float vitesse, float cible, ref float effort, float maximum, float montee, float dt, out float distance)
    {
        distance = 0f;
        int n = Mathf.Max(1, Mathf.CeilToInt(dt / Pas - 0.01f));
        float h = dt / n;
        for (int i = 0; i < n; i++)
        {
            float ecart = cible - vitesse, avant = vitesse;
            if (effort * ecart <= 0f) effort = 0f; // il change d'avis : l'effort repart de zéro dans l'autre sens
            if (Mathf.Abs(ecart) < 0.0005f) { vitesse = cible; effort = 0f; distance += vitesse * h; continue; }
            float force = maximum;
            if (montee > 0.001f)
            {
                float secousse = maximum / montee;
                force = Mathf.Min(Mathf.Abs(effort) + secousse * h, Mathf.Min(maximum, Mathf.Sqrt(2f * secousse * Mathf.Abs(ecart))));
            }
            effort = Mathf.Sign(ecart) * force;
            vitesse = Mathf.MoveTowards(vitesse, cible, force * h);
            distance += (avant + vitesse) * 0.5f * h;
        }
        return vitesse;
    }

    /// <summary>Chemin qu'il lui faut encore pour s'arrêter.</summary>
    public static float DistanceDArret(float vitesse, float effort, float freinage, float montee)
    {
        float total = 0f;
        for (int i = 0; i < 90 && vitesse > 0f; i++)
        {
            vitesse = Avancer(vitesse, 0f, ref effort, freinage, montee, 1f / 60f, out float d);
            total += d;
        }
        return total;
    }

    /// <summary>Temps et chemin pour passer de l'arrêt à cette vitesse, ou l'inverse (calcul exact, pour les essais).</summary>
    public static (float temps, float distance) Passage(float vitesse, float maximum, float montee)
    {
        float t = vitesse >= maximum * montee ? vitesse / maximum + montee : 2f * Mathf.Sqrt(vitesse * montee / maximum);
        return (t, vitesse * t * 0.5f);
    }
}
