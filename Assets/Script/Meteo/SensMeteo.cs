using UnityEngine;

/// <summary>Ce que les gens voient et entendent par ce temps (docs/METEO.md, partie 3). Ces valeurs multiplient des distances ; tout vaut 1 quand la météo est coupée.</summary>
public static class SensMeteo
{
    private static float finDuTonnerre;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() => finDuTonnerre = 0f;

    public static float Vue => Meteo.Actif ? Meteo.Etat.vue : 1f;
    public static float Ouie => (Meteo.Actif ? Meteo.Etat.ouie : 1f) * (TonnerreEnCours ? 0.3f : 1f);
    /// <summary>Points de certitude en moins pour un témoin.</summary>
    public static float Gene => Meteo.Actif ? Meteo.Etat.gene : 0f;
    /// <summary>Un tonnerre proche couvre les autres bruits.</summary>
    public static bool TonnerreEnCours => Time.time < finDuTonnerre;

    /// <summary>Le bruit du tonnerre arrive maintenant. À moins de 3 km, il couvre un tir pendant 1,5 s.</summary>
    public static void Tonner(float kilometres) { if (Meteo.Actif && kilometres < 3f) finDuTonnerre = Time.time + 1.5f; }

    /// <summary>Ce qu'un témoin a vu, de 10 à 100. À 10 m, la nuit, sous l'orage : 40. gene : celle de l'endroit (vitres embuées) ; la plus grande compte.</summary>
    public static float Certitude(float metres, float vue, bool nuit, float bonus = 0f, float gene = 0f, float facteur = 1f) =>
        Mathf.Min(100f, Mathf.Clamp((100f - metres / (vue * Vue) * 60f - Mathf.Max(Gene, gene) - (nuit ? ReglagesRue.ParDefaut.certitudeDeNuit : 0f)) * facteur, 10f, 100f) + bonus);
}
