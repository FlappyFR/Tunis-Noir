using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Le seul à couper et remettre le courant : un quartier entier (docs/METEO.md, partie 2), ou un seul immeuble quand on touche à son compteur (docs/LUMIERE.md, partie 9). Coupé : lampadaires, enseignes et fenêtres s'éteignent d'un coup. Feux de circulation, caméras et rideaux électriques n'existent pas encore : ils n'auront qu'à lire Coupe().
/// </summary>
public static class ReseauElectrique
{
    [Serializable] public class Panne { public string quartier = ""; public double de, fin; public string raison = ""; /* -1 : seulement ce côté de l'avenue (voir Quartier.Cote) */ public int cote; }
    [Serializable] private class Donnees { public List<Panne> pannes = new List<Panne>(); }
    private static Donnees d = new Donnees();
    private static readonly HashSet<string> coupes = new HashSet<string>();

    /// <summary>Le courant vient de partir (vrai) ou de revenir (faux) dans ce quartier.</summary>
    public static event Action<string, bool> Change;
    public static IReadOnlyList<Panne> Pannes => d.pannes;

    // Un seul immeuble : à qui il est, et sa boîte
    private static readonly List<(object cle, Bounds boite)> immeubles = new List<(object, Bounds)>();
    /// <summary>Les immeubles privés de courant en ce moment, un par un.</summary>
    public static IReadOnlyList<(object cle, Bounds boite)> Immeubles => immeubles;
    public static void CouperImmeuble(object cle, Bounds boite) { if (!immeubles.Exists(i => i.cle == cle)) immeubles.Add((cle, boite)); }
    public static void RetablirImmeuble(object cle) => immeubles.RemoveAll(i => i.cle == cle);
    public static bool ImmeubleCoupe(Vector3 place) { for (int i = 0; i < immeubles.Count; i++) if (immeubles[i].boite.Contains(place)) return true; return false; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() { d = new Donnees(); coupes.Clear(); immeubles.Clear(); Change = null; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
    private static void Ecouter()
    {
        EtatTelephone.AvantDEnregistrer += () => EtatTelephone.Actuel.Ecrire("courant", d);
        EtatTelephone.Charge += () => d = EtatTelephone.Actuel.Lire<Donnees>("courant");
        d = EtatTelephone.Actuel.Lire<Donnees>("courant");
    }

    /// <summary>Coupe ce quartier. debut : voir HeureJeu.Total ; minutes : réelles.</summary>
    public static Panne Couper(string quartier, double debut, float minutes, string raison)
    {
        var p = new Panne { quartier = quartier, de = debut, fin = debut + minutes * 60d / 150d, raison = raison };
        d.pannes.Add(p);
        return p;
    }
    public static void Retablir(string quartier) => d.pannes.RemoveAll(p => p.quartier == quartier);

    public static bool Coupee(string quartier) => coupes.Count > 0 && coupes.Contains(quartier);
    public static bool Coupe(Vector3 place) => coupes.Count > 0 && Coupe(Quartier.De(place), place);
    /// <summary>Le courant est coupé ici, dans ce quartier déjà connu. Une coupure « choisie » épargne l'autre côté de l'avenue.</summary>
    public static bool Coupe(string quartier, Vector3 place)
    {
        if (!Coupee(quartier)) return false;
        double t = HeureJeu.Total;
        foreach (var p in d.pannes) if (p.quartier == quartier && p.de <= t) { if (p.cote == 0) return true; int c = Quartier.Cote(quartier, place); if (c == 0 || c == p.cote) return true; }
        return false;
    }

    internal static void Rafraichir()
    {
        if (d.pannes.Count == 0 && coupes.Count == 0) return;
        double t = HeureJeu.Total;
        d.pannes.RemoveAll(p => p.fin <= t);
        foreach (var p in d.pannes) if (p.de <= t && coupes.Add(p.quartier)) Change?.Invoke(p.quartier, true);
        List<string> rendus = null;
        foreach (var q in coupes) if (!d.pannes.Exists(p => p.quartier == q && p.de <= t)) (rendus ??= new List<string>()).Add(q);
        if (rendus != null) foreach (var q in rendus) { coupes.Remove(q); Change?.Invoke(q, false); }
    }
}
