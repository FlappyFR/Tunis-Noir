using System.Collections.Generic;
using System.Linq;
using TunisNoir.Ville;
using UnityEditor;
using UnityEngine;

/// <summary>Écrit le réseau de circulation avec les mêmes rues, les mêmes largeurs et les mêmes stops que le sol de la ville.</summary>
public static class FabriqueReseau
{
    public const string Chemin = "Assets/Ville/ReseauVille.asset";

    [MenuItem("Tunis Noir/Ville/Refaire le réseau de circulation")]
    public static ReseauVille Ecrire()
    {
        var plan = VilleCalculee.Plan(); var sol = VilleCalculee.Sol(); var tout = plan.troncons.Where(t => t.voie.classe <= ClasseVoie.Habitation && t.voie.service is not ("driveway" or "parking_aisle") && t.ligne.All(p => sol.GenreEn(p) == SolVille.Genre.Route)).OrderBy(t => t.Id).ToList();
        var libre = Libres(plan, tout); var bons = tout.Where(t => libre[t] >= (t.voie.sensUnique ? 2.8 : 4.4)).ToList(); var garde = Reliees(bons); var num = new Dictionary<long, int>(); var noeuds = new List<Vector3>(); Vector3 V(P2 p) => new Vector3((float)p.x, (float)sol.Hauteur(p), (float)p.z);
        int Noeud(long id, P2 p) { if (!num.TryGetValue(id, out int k)) { num[id] = k = noeuds.Count; noeuds.Add(V(p)); } return k; }
        RegleCarrefour Regle(Troncon t, bool debut) => sol.marquages.arrets.TryGetValue((t, debut), out bool stop) ? stop ? RegleCarrefour.Stop : RegleCarrefour.Cedez : RegleCarrefour.Priorite;
        var rues = garde.Select(t => new ReseauVille.Rue { nom = t.voie.RueOuDesservie, a = Noeud(t.debut, t.ligne[0]), b = Noeud(t.fin, t.ligne[t.ligne.Count - 1]), sensUnique = t.voie.sensUnique, largeur = (float)libre[t], versA = Regle(t, true), versB = Regle(t, false), points = t.ligne.Select(V).ToArray() }).ToArray();
        var r = GenerateurVille.Asset<ReseauVille>(Chemin); r.noeuds = noeuds.ToArray(); r.rues = rues; r.laissees = tout.Count - garde.Count; r.passages = sol.marquages.signaux.Where(s => s.genre == "passage piéton").Select(s => new ReseauVille.PassagePieton { rue = s.rue, place = V(s.p), sens = new Vector3((float)s.vers.x, 0f, (float)s.vers.z) }).ToArray(); EditorUtility.SetDirty(r); AssetDatabase.SaveAssetIfDirty(r); return r;
    }

    /// <summary>La largeur où une voiture passe vraiment : quelques coins de bâtiments de la carte dépassent sur la chaussée.</summary>
    private static Dictionary<Troncon, double> Libres(PlanVille plan, List<Troncon> l)
    {
        var g = new Grille<BatimentCarte>(25); foreach (var b in plan.batiments) { Geo.Boite(b.contour, out var a, out var z); g.Poser(a, z, b); } var r = new Dictionary<Troncon, double>();
        foreach (var t in l) { Geo.Boite(t.ligne, out var a, out var z); P2 e = new P2(t.chaussee, t.chaussee); double demi = t.chaussee * 0.5; foreach (var b in g.Autour(a - e, z + e).Distinct()) { foreach (var p in b.contour) demi = System.Math.Min(demi, Geo.ALigne(t.ligne, p)); foreach (var p in t.ligne) demi = Geo.Dedans(b.contour, p) ? 0 : System.Math.Min(demi, Geo.AuContour(b.contour, p)); } r[t] = demi * 2; }
        return r;
    }

    /// <summary>Le plus grand ensemble de rues où l'on peut aller de partout à partout en respectant les sens uniques : une voiture n'y reste jamais bloquée.</summary>
    private static List<Troncon> Reliees(List<Troncon> l)
    {
        var suite = new Dictionary<long, List<long>>(); var retour = new Dictionary<long, List<long>>(); void Arc(long a, long b) { if (!suite.TryGetValue(a, out var x)) suite[a] = x = new List<long>(); x.Add(b); if (!retour.TryGetValue(b, out var y)) retour[b] = y = new List<long>(); y.Add(a); }
        foreach (var t in l) { Arc(t.debut, t.fin); if (!t.voie.sensUnique) Arc(t.fin, t.debut); }
        HashSet<long> Atteints(long d, Dictionary<long, List<long>> g) { var vus = new HashSet<long> { d }; var pile = new Stack<long>(); pile.Push(d); while (pile.Count > 0) if (g.TryGetValue(pile.Pop(), out var v)) foreach (long n in v) if (vus.Add(n)) pile.Push(n); return vus; }
        var reste = new HashSet<long>(suite.Keys); var mieux = new HashSet<long>(); while (reste.Count > mieux.Count) { long d = reste.Min(); var ensemble = Atteints(d, suite); ensemble.IntersectWith(Atteints(d, retour)); ensemble.Add(d); reste.ExceptWith(ensemble); if (ensemble.Count > mieux.Count) mieux = ensemble; }
        return l.Where(t => mieux.Contains(t.debut) && mieux.Contains(t.fin)).ToList();
    }
}
