using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using TunisNoir.Ville;
using UnityEditor;
using UnityEngine;

/// <summary>La carte et le sol de La Goulette, calculés une fois par session de l'éditeur (docs/BATIMENTS.md, partie 1 ; docs/TERRAIN.md, partie 2).</summary>
public static class VilleCalculee
{
    public const string Carte = "docs/Cartes/", Osm = Carte + "osm/", Points = Carte + "points_hauteur.csv", Corrections = Carte + "corrections.csv", Garages = Carte + "garages.csv", Commerces = Carte + "commerces_ouverts.csv", Noms = Carte + "noms_rues.csv", Mesures = Carte + "mesures_rues.csv", Zones = Carte + "complements/zones.csv", Hauteurs = Carte + "complements/hauteurs.csv", Manquants = Carte + "complements/batiments_manquants.geojson", Dependance = "TunisNoir/Ville/carte", Fiches = "Assets/Ville/Fiches/";
    private static PlanVille plan; private static SolVille sol; private static CoherenceVille ville; private static string empreinte = "";

    /// <summary>Les carrés savent ainsi qu'ils doivent se refaire quand la carte ou une hauteur change.</summary>
    [InitializeOnLoadMethod] private static void Declarer() { if (!AssetDatabase.IsAssetImportWorkerProcess()) AssetDatabase.RegisterCustomDependency(Dependance, Hash128.Compute(Empreinte())); }
    public static void Oublier() { plan = null; sol = null; ville = null; Declarer(); }
    private static string Empreinte()
    {
        var s = new StringBuilder("sol 11;"); if (Directory.Exists(Osm)) foreach (var f in Directory.GetFiles(Osm, "*.osm").OrderBy(f => f, StringComparer.Ordinal)) s.Append(Path.GetFileName(f)).Append(Hash128.Compute(File.ReadAllText(f))); foreach (var f in new[] { Points, Garages, Noms, Mesures, Zones, File.Exists(Zones) ? Manquants : "" }) if (File.Exists(f)) s.Append(Hash128.Compute(File.ReadAllText(f).Replace("\r", ""))); return s.ToString();
    }
    private static void Verifier() { var e = Empreinte(); if (e == empreinte) return; plan = null; sol = null; ville = null; empreinte = e; }

    public static PlanVille Plan() { Verifier(); if (plan != null) return plan; var c = new CarteOsm(); foreach (var f in Directory.GetFiles(Osm, "*.osm").OrderBy(f => f, StringComparer.Ordinal)) c.Lire(f); return plan = PlanVille.Construire(c, QuartiersLaGoulette.Reglages(), LireRues(), LireComplements()); }
    /// <summary>Les hauteurs ne sont pas dans l'empreinte : elles ne changent pas le sol, seulement les fiches.</summary>
    private static Complements LireComplements() { string[] L(string p) => File.Exists(p) ? File.ReadAllLines(p) : new string[0]; var c = Complements.Lire(L(Zones), L(Hauteurs), L(Manquants)); foreach (var f in c.fautes) Debug.LogWarning("Compléments : " + f); return c; }
    private static RuesConnues LireRues() { string[] L(string p) => File.Exists(p) ? File.ReadAllLines(p) : new string[0]; var r = RuesConnues.Lire(L(Noms), L(Mesures)); foreach (var f in r.fautes) Debug.LogWarning("Rues : " + f); return r; }
    public static SolVille Sol()
    {
        var p = Plan(); if (sol != null) return sol; var points = File.Exists(Points) ? SolVille.LirePoints(File.ReadLines(Points)) : PointsLaGoulette.Creer(p); return sol = new SolVille(p, points, LireGarages());
    }
    private static List<P2> LireGarages() { var l = new List<P2>(); if (!File.Exists(Garages)) return l; foreach (var s in File.ReadLines(Garages).Skip(1)) { var c = s.Split(','); if (c.Length > 1) l.Add(new P2(double.Parse(c[0], CultureInfo.InvariantCulture), double.Parse(c[1], CultureInfo.InvariantCulture))); } return l; }

    /// <summary>Ce que l'équipe a changé, carré par carré. Les bâtiments verrouillés et les relances viennent de là.</summary>
    public static Dictionary<long, FicheBatiment> Sauvees() { var d = new Dictionary<long, FicheBatiment>(); if (Directory.Exists(Fiches)) foreach (var f in Directory.GetFiles(Fiches, "*.carre")) foreach (var b in FicheBatiment.Lire(File.ReadLines(f))) d[b.id] = b; return d; }
    /// <summary>Toutes les décisions, pour toute la ville : elles dépendent des voisins.</summary>
    public static CoherenceVille Ville() { var p = Plan(); if (ville != null) return ville; p.complements = LireComplements(); var relances = Sauvees().Where(x => x.Value.relances.Count > 0).ToDictionary(x => x.Key, x => x.Value.relances); return ville = Decideur.Tout(p, FichesQuartiers.Lire(), FichesQuartiers.Regles(), LireCorrections(), relances, LireCommerces()); }
    public static void OublierLesDecisions() => ville = null;

    public static List<CommerceReel> LireCommerces() { var fautes = new List<string>(); var l = CommerceReel.Lire(File.Exists(Commerces) ? File.ReadAllLines(Commerces) : new string[0], fautes); foreach (var f in fautes) Debug.LogWarning("Commerces : " + f); return l; }
    public static List<Correction> LireCorrections()
    {
        var l = new List<Correction>(); if (!File.Exists(Corrections)) return l; var I = CultureInfo.InvariantCulture;
        foreach (var s in File.ReadLines(Corrections).Skip(1)) { var c = s.Split(','); if (c.Length < 6 || c[0].Trim() == "" || c[0].StartsWith("#")) continue; int.TryParse(c[1], out int n); l.Add(new Correction { id = long.Parse(c[0], I), niveaux = n, type = c[2].Trim(), epoque = c[3].Trim(), couleur = c[4].Trim(), remarque = c[5].Trim(), usage = c.Length > 6 ? c[6].Trim() : "" }); }
        return l;
    }
}
