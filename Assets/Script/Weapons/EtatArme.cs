using System;
using UnityEngine;

/// <summary>Ce qui change en jeu pour une arme précise : ses balles et son enrayage. Conservé quand l'arme est rangée.</summary>
[Serializable]
public class EtatArme
{
    [Tooltip("Balles dans le chargeur.")]
    [Min(0)] public int balles;
    [Tooltip("Balles en réserve.")]
    [Min(0)] public int reserve;
    [Tooltip("Arme enrayée : elle ne tire plus tant qu'elle n'est pas débloquée.")]
    public bool enrayee;
    [Tooltip("Points de fiabilité perdus : une balle a touché l'arme.")]
    [Min(0f)] public float usure;

    public EtatArme() { }

    public EtatArme(int balles, int reserve, bool enrayee = false)
    {
        this.balles = balles;
        this.reserve = reserve;
        this.enrayee = enrayee;
    }

    /// <summary>Une arme neuve : chargeur plein et réserve de départ.</summary>
    public static EtatArme Neuf(FicheArme fiche) => new EtatArme(fiche.Chargeur, fiche.ReserveDeDepart);
}
