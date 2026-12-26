using UnityEngine;

/// <summary>Partie du corps touchée par une balle.</summary>
public enum ZoneTouchee
{
    Corps,
    Tete,
    /// <summary>La balle passe à côté du corps (par exemple entre la tête et l'épaule) : elle continue sa route.</summary>
    ACote,
}

/// <summary>Une balle qui touche quelqu'un. Les dégâts sont déjà calculés : zone et distance comprises.</summary>
public struct ImpactBalle
{
    public float degats;
    public ZoneTouchee zone;
    public float distance;
    public Collider collider;
    public Vector3 point;
    public Vector3 direction;
    /// <summary>Poussée de la balle, en N·s.</summary>
    public float poussee;
    public GameObject tireur;

    // --- Pour les personnes découpées en zones (Blessures) ---

    /// <summary>Dégâts de l'arme à cette distance, avant la zone.</summary>
    public float degatsImpact;
    public FicheArme arme;
    public TypeDeDegats type;
    public Penetration penetration;
    /// <summary>Ce qui est touché, membre et organe compris.</summary>
    public ZonesDuCorps.Touche touche;
}

/// <summary>Quelqu'un qu'une balle peut toucher (passant, mannequin...). Appelé par ArmeAFeu.</summary>
public interface ICibleVivante
{
    /// <summary>Quelle partie du corps ce rayon touche-t-il ? « point » est l'endroit où il atteint « collider ».</summary>
    ZoneTouchee ZoneDe(Collider collider, Vector3 point, Vector3 direction);

    /// <summary>Reçoit la balle : perd de la vie et réagit.</summary>
    void ToucheParBalle(in ImpactBalle impact);
}
