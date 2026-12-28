using System;
using System.Collections.Generic;
using System.Linq;

namespace TunisNoir.Ville
{
    /// <summary>Mur : place au milieu de la plaque. Poteau : place au pied. PoteauPartage : une deuxième plaque, plus bas, sur un poteau déjà posé.</summary>
    public enum SupportPanneau { Mur, Poteau, PoteauPartage }
    public class PanneauPose { public string rue; public P2 p, face; public double y; public SupportPanneau support; public long batiment, noeud; }

    /// <summary>
    /// Où va chaque plaque de rue : au coin, sur le premier mur qui regarde la rue, comme dans la vraie ville. Sans mur, sur un poteau au bord du trottoir.
    /// Une plaque par rue et par croisement, et jamais deux fois la même rue à moins de 30 m. Le résultat est toujours le même.
    /// </summary>
    public static class PanneauxDeRue
    {
        public const double Hauteur = 2.7, Largeur = 0.8, SousPoteau = 0.36, Ecart = 30, EcartPoteau = 45;
        private class Pan { public FicheBatiment f; public P2 a, b; }
        private class Coin { public string rue; public long noeud; public P2 place; public readonly List<(VoieCarte v, int i, int sens)> departs = new List<(VoieCarte, int, int)>(); }

        public static List<PanneauPose> Placer(PlanVille plan, SolVille sol, IEnumerable<FicheBatiment> fiches)
        {
            var pans = new Grille<Pan>(10); var maisons = new Grille<FicheBatiment>(20);
            foreach (var f in fiches)
            {
                P2 min = new P2(f.contour.Min(p => p.x), f.contour.Min(p => p.z)), max = new P2(f.contour.Max(p => p.x), f.contour.Max(p => p.z)); maisons.Poser(min, max, f);
                for (int i = 0, j = f.contour.Count - 1; i < f.contour.Count; j = i++) { P2 a = f.contour[j], b = f.contour[i]; pans.Poser(new P2(Math.Min(a.x, b.x), Math.Min(a.z, b.z)), new P2(Math.Max(a.x, b.x), Math.Max(a.z, b.z)), new Pan { f = f, a = a, b = b }); }
            }
            var morceaux = plan.troncons.GroupBy(t => t.voie).ToDictionary(g => g.Key, g => g.ToList()); var routes = new Grille<Troncon>(20);
            foreach (var t in plan.troncons.Where(t => !t.voie.pont)) for (int i = 1; i < t.ligne.Count; i++) { P2 a = t.ligne[i - 1], b = t.ligne[i]; double e = t.chaussee * 0.5 + 1; routes.Poser(new P2(Math.Min(a.x, b.x) - e, Math.Min(a.z, b.z) - e), new P2(Math.Max(a.x, b.x) + e, Math.Max(a.z, b.z) + e), t); }
            bool Batie(P2 p) => maisons.Autour(p, 0.01).Any(f => Geo.Dedans(f.contour, p));
            // Les coins : chaque rue nommée, à chaque croisement avec une autre
            var voies = plan.voies.Where(v => v.nom != null && v.ligne.Any(plan.DansLaCommune)).ToList(); var chez = new Dictionary<long, HashSet<string>>(); foreach (var v in voies) foreach (long n in v.noeuds) { if (!chez.TryGetValue(n, out var s)) chez[n] = s = new HashSet<string>(); s.Add(v.nom); }
            var coins = new Dictionary<(long, string), Coin>(); void Depart(VoieCarte v, int i) { if (!plan.DansLaCommune(v.ligne[i])) return; var cle = (v.noeuds[i], v.nom); if (!coins.TryGetValue(cle, out var c)) coins[cle] = c = new Coin { rue = v.nom, noeud = v.noeuds[i], place = v.ligne[i] }; if (i > 0) c.departs.Add((v, i, -1)); if (i < v.ligne.Count - 1) c.departs.Add((v, i, 1)); }
            foreach (var v in voies.Where(v => v.panneau && !v.pont && v.noeuds.Count == v.ligne.Count).OrderBy(v => v.id)) for (int i = 0; i < v.noeuds.Count; i++) if (chez[v.noeuds[i]].Count > 1) Depart(v, i);
            var ordre = coins.Values.OrderBy(c => c.noeud).ThenBy(c => c.rue, StringComparer.Ordinal).ToList(); var poses = new List<PanneauPose>(); var parRue = new Dictionary<string, List<PanneauPose>>(); var pres = new Grille<PanneauPose>(5);
            bool Loin(string rue, P2 p, double d) => !parRue.TryGetValue(rue, out var l) || l.All(q => P2.Distance(q.p, p) >= d);
            void Ajouter(PanneauPose q) { poses.Add(q); if (!parRue.TryGetValue(q.rue, out var l)) parRue[q.rue] = l = new List<PanneauPose>(); l.Add(q); pres.Poser(q.p, q.p, q); }
            Troncon Morceau(VoieCarte v, P2 p) => morceaux.TryGetValue(v, out var l) ? l.OrderBy(t => Geo.ALigne(t.ligne, p)).First() : null;

            PanneauPose AuMur(Coin c, double max)
            {
                PanneauPose choix = null; double mieux = double.MaxValue;
                foreach (var (v, i, sens) in c.departs) for (double s = 1.5; s <= max && s < mieux; s += 0.5)
                    {
                        if (!Avancer(v, i, sens, s, out P2 a, out P2 u) || !plan.DansLaCommune(a)) break; if (Batie(a)) continue; var t = Morceau(v, a); if (t == null) break;
                        foreach (int cote in new[] { 1, -1 })
                        {
                            P2 n = u.Droite * cote, b = a + n * (t.chaussee * 0.5 + (cote > 0 == sens > 0 ? t.trottoirDroite : t.trottoirGauche) + 4.5); Pan mur = null; double d = 2, ou = 0; foreach (var m in pans.Autour(new P2(Math.Min(a.x, b.x), Math.Min(a.z, b.z)), new P2(Math.Max(a.x, b.x), Math.Max(a.z, b.z)))) if (Geo.Croise(a, b, m.a, m.b, out double x, out double y) && x > 0 && x < d && x <= 1 && y >= 0 && y <= 1) { d = x; ou = y; mur = m; }
                            if (mur == null || mur.f.Haut < 3) continue; double l = P2.Distance(mur.a, mur.b); if (ou * l < 0.6 || (1 - ou) * l < 0.6) continue; P2 face = (mur.b - mur.a).Unite.Droite; if (P2.Produit(face, n) > 0) face = face * -1; if (P2.Produit(face, n) > -0.9) continue;
                            P2 p = mur.a + (mur.b - mur.a) * ou + face * 0.012; double sousMur = sol.Hauteur(p + face * 0.4), haut = sousMur + Hauteur; if (haut + 0.25 > sol.Seuil(mur.f) + mur.f.Haut || pres.Autour(p, 1.2).Any(q => P2.Distance(q.p, p) < 1.1) || Batie(p + face * 0.5)) continue;
                            double note = s + Math.Max(0, d * P2.Distance(a, b) - t.chaussee * 0.5 - 2) * 0.3; if (note >= mieux) continue; mieux = note; choix = new PanneauPose { rue = c.rue, noeud = c.noeud, p = p, face = face, y = haut, support = SupportPanneau.Mur, batiment = mur.f.id };
                        }
                    }
                return choix;
            }
            PanneauPose AuPoteau(Coin c, double max, bool partout = false)
            {
                // Deux rues au même coin : un seul poteau
                var deja = c.noeud < 0 ? null : poses.Where(q => q.noeud == c.noeud && q.support == SupportPanneau.Poteau && !poses.Any(o => o.support == SupportPanneau.PoteauPartage && P2.Distance(o.p, q.p) < 0.1)).FirstOrDefault(); if (deja != null && c.departs.Count > 0) { var (v0, i0, s0) = c.departs[0]; if (Avancer(v0, i0, s0, 3, out _, out P2 u0) || Avancer(v0, i0, s0, 0.5, out _, out u0)) return new PanneauPose { rue = c.rue, noeud = c.noeud, p = deja.p, face = u0.Droite, y = deja.y - SousPoteau, support = SupportPanneau.PoteauPartage }; }
                PanneauPose choix = null; double mieux = double.MaxValue;
                foreach (var (v, i, sens) in c.departs) for (double s = 1.5; s <= max && s < mieux; s += 0.5)
                    {
                        if (!Avancer(v, i, sens, s, out P2 a, out P2 u) || !plan.DansLaCommune(a)) break; var t = Morceau(v, a); if (t == null) break;
                        foreach (int cote in new[] { 1, -1 }) foreach (double bord in new[] { 0.45, 0.9 })
                            {
                                P2 n = u.Droite * cote, p = a + n * (t.chaussee * 0.5 + bord); var g = sol.GenreEn(p); if (g is null or SolVille.Genre.Route or SolVille.Genre.Pietonne or SolVille.Genre.Rail || g == SolVille.Genre.Marais && !partout) continue; double note = s + (g == SolVille.Genre.Trottoir ? 0 : 6) + bord; if (note >= mieux) continue;
                                if (routes.Autour(p, 0.01).Any(r => Geo.ALigne(r.ligne, p) < r.chaussee * 0.5 + 0.35) || maisons.Autour(p, 0.6).Any(f => Geo.Dedans(f.contour, p) || Geo.AuContour(f.contour, p) < 0.55) || pres.Autour(p, 1.6).Any(q => q.support == SupportPanneau.Poteau && P2.Distance(q.p, p) < 1.5)) continue;
                                mieux = note; choix = new PanneauPose { rue = c.rue, noeud = c.noeud, p = p, face = n * -1, y = sol.Hauteur(p), support = SupportPanneau.Poteau };
                            }
                    }
                return choix;
            }
            foreach (var c in ordre) if (Loin(c.rue, c.place, Ecart)) { var q = AuMur(c, 18); if (q != null) Ajouter(q); }
            foreach (var c in ordre) if (Loin(c.rue, c.place, EcartPoteau)) { var q = AuPoteau(c, 20); if (q != null) Ajouter(q); }
            // Les rues qui n'ont encore rien : partout où c'est possible, d'un bout à l'autre
            foreach (var g in voies.Where(v => v.panneau).GroupBy(v => v.nom).Where(g => !parRue.ContainsKey(g.Key)).OrderBy(g => g.Key, StringComparer.Ordinal))
            {
                var essais = new List<Coin>(); foreach (var v in g.OrderBy(v => v.id)) for (int i = 0; i < v.ligne.Count; i++) { var c = new Coin { rue = g.Key, noeud = -1, place = v.ligne[i] }; if (i > 0) c.departs.Add((v, i, -1)); if (i < v.ligne.Count - 1) c.departs.Add((v, i, 1)); essais.Add(c); }
                var q = essais.Select(c => AuMur(c, 30)).FirstOrDefault(x => x != null) ?? essais.Select(c => AuPoteau(c, 30, true)).FirstOrDefault(x => x != null); if (q != null) Ajouter(q);
            }
            return poses;
        }
        /// <summary>À s mètres de ce point de la rue, en la suivant. u : la direction où l'on va.</summary>
        private static bool Avancer(VoieCarte v, int i, int sens, double s, out P2 a, out P2 u)
        {
            a = v.ligne[i]; u = default; for (int j = i + sens; j >= 0 && j < v.ligne.Count; j += sens) { P2 d = v.ligne[j] - a; double l = d.Longueur; if (l < 1e-6) continue; u = d.Unite; if (s <= l) { a = a + u * s; return true; } s -= l; a = v.ligne[j]; } return false;
        }
    }
}
