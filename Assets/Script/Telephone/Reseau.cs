using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Le réseau téléphonique : 4 barres en ville, moins loin du centre ou dans une ZoneReseau, 0 pendant une coupure.
/// Le système d'événements de la ville appelle CouperReseau.
/// </summary>
public static class Reseau
{
    private class Coupure { public Bounds? zone; public double fin; }
    private static readonly List<Coupure> coupures = new List<Coupure>();
    internal static readonly List<ZoneReseau> zones = new List<ZoneReseau>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Vider() { coupures.Clear(); zones.Clear(); Retour = null; }

    /// <summary>Une coupure vient de finir, ou d'être annulée : relire les barres.</summary>
    public static event Action Retour;

    /// <summary>Coupe le réseau. zone : null = toute la ville. heures : durée, en heures de jeu.</summary>
    public static void CouperReseau(Bounds? zone, double heures)
    {
        var c = new Coupure { zone = zone, fin = HeureJeu.Total + heures };
        coupures.Add(c);
        HeureJeu.Prevoir(c.fin, () => { if (coupures.Remove(c)) Retour?.Invoke(); });
    }

    /// <summary>Annule toutes les coupures en cours.</summary>
    public static void Retablir() { coupures.Clear(); Retour?.Invoke(); }

    /// <summary>Le mauvais temps est passé : relire les barres.</summary>
    internal static void Revenir() => Retour?.Invoke();

    /// <summary>Barres à cet endroit, de 0 à 4.</summary>
    public static int Barres(Vector3 p)
    {
        foreach (var c in coupures) if (c.zone == null || c.zone.Value.Contains(p)) return 0;
        int n = 4;
        var r = ReglagesTelephone.ParDefaut;
        float d = new Vector2(p.x - r.centreDeLaVille.x, p.z - r.centreDeLaVille.z).magnitude;
        if (d > r.finDuReseau) n = 0;
        else if (d > r.rayonDeLaVille) n = d > Mathf.Lerp(r.rayonDeLaVille, r.finDuReseau, 0.5f) ? 1 : 2;
        foreach (var z in zones) if (z != null && z.Contient(p)) n = Mathf.Min(n, z.Barres);
        return Mathf.Max(0, n - ConsequencesMeteo.BarresEnMoins);
    }
}
