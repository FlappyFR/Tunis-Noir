using System;
using System.Collections.Generic;
using System.Linq;

namespace TunisNoir.Ville
{
    /// <summary>Un morceau de rue entre deux carrefours, recentré entre les vraies façades, avec sa propre largeur.</summary>
    public class Troncon
    {
        public VoieCarte voie; public int numero; public List<P2> ligne; public long debut, fin;
        public double chaussee, trottoirGauche, trottoirDroite, espace;
        /// <summary>Une ruelle sans trottoir : l'eau descend au milieu, dans un caniveau de 50 cm. decale : il n'est pas toujours bien au milieu.</summary>
        public bool centre; public double decale;
        /// <summary>« réel » si la largeur est mesurée ou écrite sur la carte et que les murs lui laissent la place, sinon « déduit ».</summary>
        public string Statut => voie.largeurDe is "document" or "carte" && Math.Abs(chaussee - (voie.mesure is { chaussee: > 0 } m ? m.chaussee : voie.chaussee)) < 0.05 ? "réel" : "déduit";
        /// <summary>Un nombre qui ne dépend que de la carte, pour les tirages.</summary>
        public long Id => voie.id * 100 + numero;
        public double Longueur { get { double l = 0; for (int i = 1; i < ligne.Count; i++) l += P2.Distance(ligne[i - 1], ligne[i]); return l; } }
    }

    /// <summary>La largeur vient de l'espace entre les vraies façades (docs/TERRAIN.md, partie 2).</summary>
    public static class Rues
    {
        public const double Vue = 22, DecalageMax = 3;

        public class Murs
        {
            private readonly Grille<(P2 a, P2 b, long id)> g = new Grille<(P2 a, P2 b, long id)>(10);
            public Murs(IEnumerable<BatimentCarte> l) { foreach (var b in l) { Poser(b.contour, b.id); foreach (var c in b.cours) Poser(c, b.id); } }
            private void Poser(List<P2> c, long id) { for (int i = 0; i < c.Count; i++) { P2 u = c[i], v = c[(i + 1) % c.Count]; g.Poser(new P2(Math.Min(u.x, v.x), Math.Min(u.z, v.z)), new P2(Math.Max(u.x, v.x), Math.Max(u.z, v.z)), (u, v, id)); } }
            /// <summary>Distance du premier mur dans cette direction, ou la portée si rien. sauf : un bâtiment qu'on ne regarde pas.</summary>
            public double Rayon(P2 q, P2 n, double portee, out long quoi, long sauf = 0)
            {
                double m = portee; P2 fin = q + n * portee; quoi = 0;
                foreach (var (a, b, id) in g.Autour(new P2(Math.Min(q.x, fin.x), Math.Min(q.z, fin.z)), new P2(Math.Max(q.x, fin.x), Math.Max(q.z, fin.z))))
                    if (id != sauf && Geo.Croise(q, fin, a, b, out var t, out _) && t * portee < m) { m = t * portee; quoi = id; }
                return m;
            }
        }

        /// <summary>Un rond-point est rond : la courbe passe par chaque point de la carte, sans coin entre eux (Catmull-Rom).</summary>
        private static P2 Courbe(VoieCarte v, int i, double t)
        {
            var l = v.ligne; int n = l.Count; bool ferme = v.noeuds[0] == v.noeuds[n - 1]; P2 b = l[i - 1], c = l[i], a = i > 1 ? l[i - 2] : ferme ? l[n - 2] : b, d = i < n - 1 ? l[i + 1] : ferme ? l[1] : c;
            return (b * 2 + (c - a) * t + (a * 2 - b * 5 + c * 4 - d) * (t * t) + (b * 3 - a - c * 3 + d) * (t * t * t)) * 0.5;
        }
        /// <summary>Un petit rond-point garde son îlot : la chaussée n'y prend pas plus de 38 % de la largeur de l'anneau.</summary>
        private static double PlaceDansLAnneau(VoieCarte v)
        {
            if (!v.rondPoint || v.noeuds[0] != v.noeuds[v.noeuds.Count - 1]) return double.MaxValue; Geo.Boite(v.ligne, out var a, out var b); return Math.Max(4, Math.Min(b.x - a.x, b.z - a.z) * 0.38);
        }

        public static List<Troncon> Decouper(PlanVille plan)
        {
            var murs = new Murs(plan.batiments);
            var compte = new Dictionary<long, int>();
            foreach (var v in plan.voies) for (int i = 0; i < v.noeuds.Count; i++) { compte.TryGetValue(v.noeuds[i], out int n); compte[v.noeuds[i]] = n + (i == 0 || i == v.noeuds.Count - 1 ? 1 : 2); }

            // 1. Couper aux carrefours, avec un point tous les 6 m
            var l = new List<Troncon>(); var cle = new List<List<long>>(); long fil = -1;
            foreach (var v in plan.voies)
            {
                int num = 0; var pts = new List<P2> { v.ligne[0] }; var ids = new List<long> { v.noeuds[0] };
                for (int i = 1; i < v.ligne.Count; i++)
                {
                    P2 a = v.ligne[i - 1], b = v.ligne[i]; double d = P2.Distance(a, b); int n = Math.Max(1, (int)Math.Ceiling(d / (v.rondPoint ? 1.5 : 6)));
                    for (int k = 1; k < n; k++) { double q = (double)k / n; pts.Add(v.rondPoint ? Courbe(v, i, q) : a + (b - a) * q); ids.Add(fil--); }
                    pts.Add(b); ids.Add(v.noeuds[i]);
                    if (i == v.ligne.Count - 1 || compte[v.noeuds[i]] > 2)
                    {
                        if (pts.Count > 1) { l.Add(new Troncon { voie = v, numero = num++, ligne = pts, debut = ids[0], fin = ids[ids.Count - 1] }); cle.Add(ids); }
                        pts = new List<P2> { b }; ids = new List<long> { v.noeuds[i] };
                    }
                }
            }

            // 2. Le milieu vrai : chaque point demande à glisser de côté. Un carrefour écoute toutes ses rues à la fois.
            for (int tour = 0; tour < 3; tour++)
            {
                var somme = new Dictionary<long, double[]>();
                for (int s = 0; s < l.Count; s++)
                {
                    var t = l[s]; if (t.voie.pont) continue; int n = t.ligne.Count; var o = new double[n]; var ok = new bool[n]; var nor = new P2[n];
                    for (int i = 0; i < n; i++)
                    {
                        P2 u = (t.ligne[Math.Min(n - 1, i + 1)] - t.ligne[Math.Max(0, i - 1)]).Unite; nor[i] = u.Droite;
                        double dr = murs.Rayon(t.ligne[i], nor[i], Vue, out _), g = murs.Rayon(t.ligne[i], nor[i] * -1, Vue, out _);
                        ok[i] = dr + g < 24 && dr + g > 1; o[i] = (dr - g) * 0.5;
                        // Une rue mesurée dont un seul côté est bâti : elle s'écarte juste assez du mur pour avoir sa vraie largeur
                        if (!ok[i] && t.voie.mesure is { chaussee: > 0 } m) { double demi = m.chaussee * 0.5 + m.trottoir; if (dr < demi && g > demi) { ok[i] = true; o[i] = Math.Max(dr - demi, demi - g); } else if (g < demi && dr > demi) { ok[i] = true; o[i] = Math.Min(demi - g, dr - demi); } }
                    }
                    // Un seul renfoncement ne doit pas tordre la rue : la médiane de neuf points
                    for (int i = 0; i < n; i++)
                    {
                        var v = new List<double>(); for (int k = Math.Max(0, i - 4); k <= Math.Min(n - 1, i + 4); k++) if (ok[k]) v.Add(o[k]);
                        double cible = 0, poids = 0.05; if (v.Count > 1) { v.Sort(); cible = Geo.Borne(v[v.Count / 2], -1.5, 1.5); poids = 1; }
                        if (!somme.TryGetValue(cle[s][i], out var m)) somme[cle[s][i]] = m = new double[5];
                        P2 q = nor[i]; m[0] += poids * q.x * q.x; m[1] += poids * q.x * q.z; m[2] += poids * q.z * q.z; m[3] += poids * cible * q.x; m[4] += poids * cible * q.z;
                    }
                }
                for (int s = 0; s < l.Count; s++)
                    for (int i = 0; i < l[s].ligne.Count; i++)
                    {
                        if (!somme.TryGetValue(cle[s][i], out var m)) continue;
                        double a = m[0] + 0.02, b = m[1], c = m[2] + 0.02, det = a * c - b * b; P2 d = new P2((m[3] * c - m[4] * b) / det, (m[4] * a - m[3] * b) / det);
                        if (d.Longueur > DecalageMax) d = d.Unite * DecalageMax;
                        l[s].ligne[i] = l[s].ligne[i] + d;
                    }
                // Un léger lissage, sans toucher aux carrefours
                foreach (var t in l) for (int passe = 0; passe < 6 && !t.voie.pont; passe++) { var p = new List<P2>(t.ligne); for (int i = 1; i < p.Count - 1; i++) t.ligne[i] = p[i] * 0.5 + (p[i - 1] + p[i + 1]) * 0.25; }
            }

            // 3. chaussée = minimum(largeur typique, espace entre façades − 2 × trottoir)
            foreach (var t in l)
            {
                Largeur(t, murs); var v = t.voie; t.chaussee = Math.Min(t.chaussee, PlaceDansLAnneau(v)); t.centre = !v.pont && v.classe is ClasseVoie.Ruelle or ClasseVoie.Habitation && !v.rondPoint && t.trottoirGauche + t.trottoirDroite <= 0 && t.chaussee <= 4.6 && t.espace <= 10 && v.service is not ("driveway" or "parking_aisle") && v.trottoirsCarte is null or "no" && t.Longueur >= 12;
                if (t.centre && HasardStable.Chance(v.id, "caniveau/décalé", 0.25)) t.decale = Math.Min(0.6, t.chaussee * 0.5 - 0.7) * (HasardStable.Chance(v.id, "caniveau/gauche", 0.5) ? -1 : 1);
            }
            return l;
        }

        private static void Largeur(Troncon t, Murs murs)
        {
            var gauche = new List<double>(); var droite = new List<double>(); double l = t.Longueur, marge = Math.Min(6, l * 0.25), fait = 0;
            for (int i = 1; i < t.ligne.Count; i++)
            {
                P2 a = t.ligne[i - 1], d = t.ligne[i] - a; double m = d.Longueur; if (m < 0.01) continue; P2 u = d * (1 / m), n = u.Droite;
                for (double s = 0.5; s < m; s += 1.5) { if (fait + s < marge || fait + s > l - marge) continue; P2 q = a + u * s; droite.Add(murs.Rayon(q, n, Vue, out _)); gauche.Add(murs.Rayon(q, n * -1, Vue, out _)); }
                fait += m;
            }
            var v = t.voie; double g = Centile(gauche, 0.12), dr = Centile(droite, 0.12), libre = 2 * Math.Min(g, dr), voulu = v.chaussee; t.espace = g + dr;
            t.trottoirGauche = t.trottoirDroite = 0; if (v.pont) { t.chaussee = voulu; if (v.classe <= ClasseVoie.Importante) t.trottoirGauche = t.trottoirDroite = 1.5; return; }
            if (v.mesure is { chaussee: > 0 } vrai)
            {
                // La largeur du document. Les murs de la carte gardent le dernier mot : le trottoir cède d'abord, la chaussée ensuite
                bool sans = vrai.trottoir <= 0; t.chaussee = sans ? vrai.chaussee : Geo.Borne(libre - 1.2, Math.Min(3.2, vrai.chaussee), vrai.chaussee); if (sans) return;
                double d2 = t.chaussee * 0.5; t.trottoirGauche = g - d2 < 0.6 ? 0 : Math.Min(vrai.trottoir, g - d2); t.trottoirDroite = dr - d2 < 0.6 ? 0 : Math.Min(vrai.trottoir, dr - d2); return;
            }
            if (v.classe == ClasseVoie.Pietonne) { t.chaussee = Geo.Borne(libre - 0.2, 1.0, voulu); return; }
            if (v.classe == ClasseVoie.Ruelle) { t.chaussee = Geo.Borne(libre - 0.2, 2.4, voulu); return; }
            double ideal = v.classe == ClasseVoie.Avenue ? 2.5 : v.classe == ClasseVoie.Importante ? 2 : 1.6, minimum = v.classe == ClasseVoie.Habitation ? 3.2 : 5.5;
            // S'il manque de la place, le trottoir cède d'abord, jusqu'à 60 cm. Ensuite la chaussée. Trop étroit pour les deux : pas de trottoir
            double trottoir = v.trottoirsCarte == "no" ? 0 : Math.Min(ideal, Math.Max(0.6, (libre - voulu) * 0.5));
            if (trottoir <= 0 || libre - 2 * trottoir < minimum) { t.chaussee = Geo.Borne(libre, 2.4, voulu); return; }
            t.chaussee = Math.Min(voulu, libre - 2 * trottoir);
            double demi = t.chaussee * 0.5;
            t.trottoirGauche = Geo.Borne(g - demi, trottoir, ideal + 1.5); t.trottoirDroite = Geo.Borne(dr - demi, trottoir, ideal + 1.5);
        }
        private static double Centile(List<double> l, double c) { if (l.Count == 0) return Vue; l.Sort(); return l[(int)Math.Min(l.Count - 1, l.Count * c)]; }
    }
}
