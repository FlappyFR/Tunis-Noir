using System;
using System.Collections.Generic;
using System.Linq;
using Clipper2Lib;

namespace TunisNoir.Ville
{
    /// <summary>Pont vers Clipper2 : le plan est compté en dixièmes de millimètre, donc deux calculs donnent toujours le même point.</summary>
    public static class Decoupe
    {
        public const double Echelle = 10000;
        public static Path64 Vers(IList<P2> c) { var p = new Path64(c.Count); foreach (var q in c) p.Add(new Point64((long)Math.Round(q.x * Echelle), (long)Math.Round(q.z * Echelle))); return p; }
        public static Paths64 Vers(IEnumerable<IList<P2>> l) { var r = new Paths64(); foreach (var c in l) if (c.Count > 2) r.Add(Vers(c)); return r; }
        public static List<P2> De(Path64 p) { var l = new List<P2>(p.Count); foreach (var q in p) l.Add(new P2(q.X / Echelle, q.Y / Echelle)); return l; }
        public static List<List<P2>> De(Paths64 p) => p.Select(De).ToList();
        public static Paths64 Union(Paths64 a) => Clipper.Union(a, FillRule.NonZero);
        public static Paths64 Union(Paths64 a, Paths64 b) => Clipper.Union(a, b, FillRule.NonZero);
        public static Paths64 Moins(Paths64 a, Paths64 b) => a.Count == 0 ? a : Clipper.Difference(a, b, FillRule.NonZero);
        public static Paths64 Et(Paths64 a, Paths64 b) => Clipper.Intersect(a, b, FillRule.NonZero);
        public static Paths64 Gonfler(Paths64 a, double m, JoinType coin = JoinType.Miter) => Clipper.InflatePaths(a, m * Echelle, coin, EndType.Polygon, 2.0, 0.01 * Echelle);
        public static Paths64 Ruban(IEnumerable<IList<P2>> lignes, double demi, EndType bout = EndType.Round) { var r = new Paths64(); foreach (var l in lignes) if (l.Count > 1) r.Add(Vers(l)); return Clipper.InflatePaths(r, demi * Echelle, JoinType.Round, bout, 2.0, 0.02 * Echelle); }
        public static double Aire(Paths64 a) => a.Sum(Clipper.Area) / (Echelle * Echelle);
        /// <summary>Enlève les lambeaux plus étroits que 2 × m.</summary>
        public static Paths64 Ouvrir(Paths64 a, double m) => Gonfler(Gonfler(a, -m), m);
    }

    /// <summary>Nettoyer les contours de la carte (docs/BATIMENTS.md, partie 1). Aucun coin ne bouge de plus de 30 cm.</summary>
    public static class Contours
    {
        public const double BougeMax = 0.30, Colle = 0.40;

        /// <summary>De combien le contour nettoyé s'éloigne de celui de la carte, dans les deux sens.</summary>
        public static double EcartALaCarte(List<P2> c, List<P2> brut) => Math.Max(c.Max(q => Geo.AuContour(brut, q)), brut.Max(q => Geo.AuContour(c, q)));

        /// <summary>Retire les points alignés à moins de 5 cm et les côtés de moins de 20 cm.</summary>
        public static List<P2> Simplifier(List<P2> c)
        {
            var l = new List<P2>(c);
            for (bool encore = true; encore && l.Count > 3;)
            {
                encore = false;
                for (int i = 0; i < l.Count && l.Count > 3; i++)
                {
                    P2 a = l[(i + l.Count - 1) % l.Count], b = l[i], d = l[(i + 1) % l.Count];
                    if (P2.Distance(b, d) < 0.20) { l[i] = (b + d) * 0.5; l.RemoveAt((i + 1) % l.Count); encore = true; break; }
                    if (Geo.Ecart(a, d, b) < 0.05) { l.RemoveAt(i); encore = true; break; }
                }
            }
            return l;
        }

        /// <summary>Redresse à 90° les angles entre 85 et 95°. Rend null si un point devait bouger de plus de 30 cm.</summary>
        public static List<P2> Redresser(List<P2> c)
        {
            // La direction du bâtiment : celle de ses murs, à un quart de tour près, les plus longs comptant davantage
            double sx = 0, sy = 0;
            for (int i = 0; i < c.Count; i++) { P2 d = c[(i + 1) % c.Count] - c[i]; double a = Math.Atan2(d.z, d.x) * 4, l = d.Longueur; sx += Math.Cos(a) * l * l; sy += Math.Sin(a) * l * l; }
            double axe = Math.Atan2(sy, sx) / 4;
            var droites = new List<(P2 p, P2 d)>();
            for (int i = 0; i < c.Count; i++)
            {
                P2 a = c[i], b = c[(i + 1) % c.Count], d = b - a;
                double angle = Math.Atan2(d.z, d.x), quart = Math.Round((angle - axe) / (Math.PI / 2)) * (Math.PI / 2) + axe;
                if (Math.Abs(angle - quart) < 5 * Math.PI / 180) angle = quart;
                droites.Add(((a + b) * 0.5, new P2(Math.Cos(angle), Math.Sin(angle))));
            }
            return Refaire(c, droites);
        }

        /// <summary>Les coins sont les croisements des droites des murs.</summary>
        public static List<P2> Refaire(List<P2> origine, List<(P2 p, P2 d)> droites)
        {
            var l = new List<P2>();
            for (int i = 0; i < droites.Count; i++)
            {
                var a = droites[(i + droites.Count - 1) % droites.Count]; var b = droites[i];
                double k = P2.Croix(a.d, b.d); P2 p;
                if (Math.Abs(k) < 0.05) { P2 q = origine[i]; p = b.p + b.d * P2.Produit(q - b.p, b.d); }
                else p = a.p + a.d * (P2.Croix(b.p - a.p, b.d) / k);
                if (P2.Distance(p, origine[i]) > BougeMax) return null;
                l.Add(p);
            }
            return Geo.SeCoupe(l) ? null : l;
        }

        /// <summary>Deux murs face à face séparés de moins de 40 cm deviennent un mur mitoyen : chacun fait la moitié du chemin.</summary>
        public static int Coller(IList<BatimentCarte> tous)
        {
            int faits = 0;
            var grille = new Grille<int>(20);
            for (int i = 0; i < tous.Count; i++) { Geo.Boite(tous[i].contour, out var a, out var b); grille.Poser(a, b, i); }
            var fixes = new HashSet<(int, int)>();
            for (int i = 0; i < tous.Count; i++)
            {
                if (tous[i].illisible) continue;
                Geo.Boite(tous[i].contour, out var a, out var b);
                foreach (int j in grille.Autour(a - new P2(1, 1), b + new P2(1, 1)).Where(j => j > i).Distinct().OrderBy(j => tous[j].id).ToList())
                {
                    if (tous[j].illisible) continue;
                    if (Paire(tous[i], tous[j], i, j, fixes)) faits++;
                }
            }
            return faits;
        }

        private static bool Paire(BatimentCarte A, BatimentCarte B, int ia, int ib, HashSet<(int, int)> fixes)
        {
            bool fait = false;
            for (int i = 0; i < A.contour.Count; i++)
                for (int j = 0; j < B.contour.Count; j++)
                {
                    P2 a0 = A.contour[i], a1 = A.contour[(i + 1) % A.contour.Count], b0 = B.contour[j], b1 = B.contour[(j + 1) % B.contour.Count];
                    P2 da = (a1 - a0).Unite, db = (b1 - b0).Unite;
                    if (P2.Produit(da, db) > -0.985) continue; // face à face : les deux contours tournent dans le même sens
                    double t0 = P2.Produit(b1 - a0, da), t1 = P2.Produit(b0 - a0, da), la = P2.Distance(a0, a1);
                    double de = Math.Max(0, t0), fin = Math.Min(la, t1);
                    if (fin - de < 0.8) continue;
                    // Écart entre les deux murs, au milieu de la partie commune
                    P2 m = a0 + da * ((de + fin) * 0.5); double e = P2.Croix(da, m - b0) ; P2 n = da.Droite;
                    double ecart = P2.Produit(b0 + db * P2.Produit(m - b0, db) - m, n);
                    if (Math.Abs(ecart) < 0.002 && Math.Abs(P2.Croix(da, db)) < 0.001) { fixes.Add((ia, i)); fixes.Add((ib, j)); continue; }
                    if (Math.Abs(ecart) >= Colle) continue;
                    bool fa = fixes.Contains((ia, i)), fb = fixes.Contains((ib, j));
                    if (fa && fb) continue;
                    double part = fa ? 0 : fb ? 1 : 0.5; // celui qui est déjà collé à un autre ne bouge plus
                    P2 dir = fa ? da : fb ? db * -1 : (da - db).Unite, point = m + n * (ecart * part);
                    var na = fa ? A.contour : Deplacer(A, i, point, dir); var nb = fb ? B.contour : Deplacer(B, j, point, dir * -1);
                    if (na == null || nb == null) continue;
                    A.contour = na; B.contour = nb; fixes.Add((ia, i)); fixes.Add((ib, j)); fait = true;
                }
            return fait;
        }

        private static List<P2> Deplacer(BatimentCarte b, int mur, P2 p, P2 d)
        {
            var droites = new List<(P2, P2)>();
            for (int i = 0; i < b.contour.Count; i++) { P2 u = b.contour[i], v = b.contour[(i + 1) % b.contour.Count]; droites.Add(i == mur ? (p, d) : ((u + v) * 0.5, (v - u).Unite)); }
            var l = Refaire(b.carte, droites);
            return l;
        }
    }

    /// <summary>Range des choses par cases, pour ne chercher que tout près.</summary>
    public class Grille<T>
    {
        private readonly double pas; private readonly Dictionary<(int, int), List<T>> cases = new Dictionary<(int, int), List<T>>();
        public Grille(double pas) { this.pas = pas; }
        private int I(double v) => (int)Math.Floor(v / pas);
        public void Poser(P2 a, P2 b, T quoi) { for (int x = I(a.x); x <= I(b.x); x++) for (int z = I(a.z); z <= I(b.z); z++) { if (!cases.TryGetValue((x, z), out var l)) cases[(x, z)] = l = new List<T>(); l.Add(quoi); } }
        public IEnumerable<T> Autour(P2 a, P2 b) { for (int x = I(a.x); x <= I(b.x); x++) for (int z = I(a.z); z <= I(b.z); z++) if (cases.TryGetValue((x, z), out var l)) foreach (var t in l) yield return t; }
        public IEnumerable<T> Autour(P2 p, double r) => Autour(new P2(p.x - r, p.z - r), new P2(p.x + r, p.z + r));
    }
}
