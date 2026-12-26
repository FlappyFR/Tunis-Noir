using UnityEngine;

/// <summary>
/// Toutes les formules qui transforment les notes (0 à 100) d'une FicheArme en valeurs de jeu, et rien d'autre.
/// Aucune valeur propre à une arme ici.
/// </summary>
public static class ConversionStats
{
    // --- Communs aux deux façons de tirer ---

    /// <summary>Points de vie retirés par balle, au corps et à courte distance.</summary>
    public static float DegatsParBalle(float degats) => degats * degats / 100f;
    /// <summary>Distance avant que les dégâts baissent, en mètres.</summary>
    public static float Portee(float portee) => 5f + 0.03f * portee * portee;
    public static float CoupsParMinute(float cadence) => 30f + 0.09f * cadence * cadence;
    /// <summary>Temps minimum entre deux tirs, en secondes.</summary>
    public static float TempsEntreTirs(float cadence) => 60f / CoupsParMinute(cadence);
    /// <summary>Durée d'une recharge, en secondes.</summary>
    public static float DureeRecharge(float recharge) => 5f - 0.04f * recharge;
    /// <summary>Risque d'enrayage par tir, en POURCENTAGE (0,121 veut dire 0,121 %).</summary>
    public static float RisqueEnrayagePourcent(float fiabilite) => (100f - fiabilite) * (100f - fiabilite) / 1000f;
    /// <summary>Risque d'enrayage par tir, en probabilité de 0 à 1 (0,121 % donne 0,00121).</summary>
    public static float ProbabiliteEnrayage(float fiabilite) => RisqueEnrayagePourcent(fiabilite) / 100f;
    /// <summary>Distance à laquelle on remarque l'arme sortie, en mètres.</summary>
    public static float DistanceRemarquee(float discretion) => 60f - 0.5f * discretion;

    // --- Postures ---

    /// <summary>Temps pour lever l'arme en visée depuis le repos, en secondes.</summary>
    public static float LeverEnVisee(float mobilite) => 0.6f - 0.0045f * mobilite;
    /// <summary>Temps pour lever l'arme au jugé depuis le repos, en secondes.</summary>
    public static float LeverAuJuge(float mobilite) => 0.85f * LeverEnVisee(mobilite);
    /// <summary>Temps pour passer du jugé à la visée (et l'inverse), en secondes.</summary>
    public static float DuJugeALaVisee(float mobilite) => 0.5f * LeverEnVisee(mobilite);

    /// <summary>Bloom en visée : ouverture TOTALE du cône, en degrés.</summary>
    public static float BloomEnVisee(float precision)
    {
        float manque = 1f - precision / 100f;
        return 0.05f + 6f * manque * manque;
    }

    /// <summary>Bloom au jugé : ouverture TOTALE du cône, en degrés.</summary>
    public static float BloomAuJuge(float precision, float mobilite) =>
        BloomEnVisee(precision) + 1f + 5f * (1f - mobilite / 100f);

    /// <summary>Vitesse au repos et au jugé, en pourcentage de la vitesse sans arme.</summary>
    public static float VitesseAuJuge(float mobilite) => 70f + 0.3f * mobilite;
    /// <summary>Vitesse en visée, en pourcentage de la vitesse sans arme.</summary>
    public static float VitesseEnVisee(float mobilite) => VitesseAuJuge(mobilite) * (0.4f + 0.3f * mobilite / 100f);

    /// <summary>Recul en visée, en degrés.</summary>
    public static float ReculEnVisee(float controle) => 0.1f + 3f * (1f - controle / 100f);
    /// <summary>Recul au jugé, en degrés.</summary>
    public static float ReculAuJuge(float controle) => ReculEnVisee(controle) * (1.6f - 0.4f * controle / 100f);

    // --- Effets ---

    /// <summary>Passage progressif du jugé (progression 0) à la visée (progression 1).</summary>
    public static float Transition(float valeurJuge, float valeurVisee, float progression) =>
        valeurJuge + (valeurVisee - valeurJuge) * Mathf.Clamp01(progression);

    /// <summary>Effet des tirs répétés sur le bloom : 1 au premier tir, plafonné à « maximum ».</summary>
    public static float TirsRepetes(float tirsRecents, float ajoutParTir, float maximum) =>
        Mathf.Min(maximum, 1f + ajoutParTir * tirsRecents);

    /// <summary>Baisse des dégâts avec la distance : 1 jusqu'à la portée, 0,5 à partir du double.</summary>
    public static float FacteurDistance(float distance, float portee)
    {
        if (distance <= portee) return 1f;
        if (distance >= 2f * portee) return 0.5f;
        return 1f - 0.5f * (distance - portee) / portee;
    }

    /// <summary>Dégâts réellement infligés, zone touchée et distance comprises.</summary>
    public static float DegatsFinaux(float degatsParBalle, float zone, float distance, float portee) =>
        degatsParBalle * zone * FacteurDistance(distance, portee);
}
