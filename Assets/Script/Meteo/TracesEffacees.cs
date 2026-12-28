using UnityEngine;

/// <summary>Ce que le temps efface dehors (docs/METEO.md, partie 6) : le sang et les traces de pneus, en 60 s sous la pluie, 20 s sous l'orage, 2 min dans le sable. Et ce qu'il fait au feu.</summary>
public static class TracesEffacees
{
    /// <summary>Part effacée par seconde. 0 par beau temps.</summary>
    public static float ParSeconde(in EtatMeteo e)
    {
        float eau = e.pluie < 0.1f ? 0f : e.pluie <= 10f ? e.pluie / 10f / 60f : Mathf.Lerp(1f / 60f, 1f / 20f, Mathf.InverseLerp(10f, 40f, e.pluie));
        return Mathf.Max(eau, e.poussiere > VentMeteo.SeuilDuSable ? 1f / 120f : 0f);
    }
    public static float Maintenant => Meteo.Actif ? ParSeconde(Meteo.Etat) : 0f;

    /// <summary>Durée d'un feu : × 0,5 sous la pluie, × 0,2 sous l'orage, × 1,3 dans le vent fort ou le sable.</summary>
    public static float DureeDuFeu(in EtatMeteo e, bool abrite)
    {
        if (!abrite && e.pluie >= 0.1f) return e.pluie <= 10f ? Mathf.Lerp(1f, 0.5f, e.pluie / 10f) : Mathf.Lerp(0.5f, 0.2f, Mathf.InverseLerp(10f, 40f, e.pluie));
        return e.vent >= 50f || e.poussiere > VentMeteo.SeuilDuSable ? 1.3f : 1f;
    }
}
