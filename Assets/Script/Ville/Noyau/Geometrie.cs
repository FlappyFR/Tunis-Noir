using System;
using System.Collections.Generic;

namespace TunisNoir.Ville
{
    /// <summary>Un point du plan, en mètres : x vers l'est, z vers le nord. L'origine ne change jamais (docs/BATIMENTS.md, partie 1).</summary>
    [Serializable]
    public struct P2
    {
        public double x, z;
        public P2(double x, double z) { this.x = x; this.z = z; }
        public static P2 operator +(P2 a, P2 b) => new P2(a.x + b.x, a.z + b.z);
        public static P2 operator -(P2 a, P2 b) => new P2(a.x - b.x, a.z - b.z);
        public static P2 operator *(P2 a, double k) => new P2(a.x * k, a.z * k);
        public double Longueur => Math.Sqrt(x * x + z * z);
        public P2 Unite { get { double l = Longueur; return l > 1e-9 ? new P2(x / l, z / l) : new P2(0, 0); } }
        /// <summary>Tourné d'un quart de tour vers la droite.</summary>
        public P2 Droite => new P2(z, -x);
        public static double Produit(P2 a, P2 b) => a.x * b.x + a.z * b.z;
        public static double Croix(P2 a, P2 b) => a.x * b.z - a.z * b.x;
        public static double Distance(P2 a, P2 b) => (a - b).Longueur;
        public override string ToString() => FormattableString.Invariant($"({x:0.00}, {z:0.00})");
    }

    /// <summary>Outils de géométrie du plan, sans Unity.</summary>
    public static class Geo
    {
        /// <summary>Positive si le contour tourne dans le sens inverse des aiguilles (x à droite, z en haut).</summary>
        public static double AireSignee(IList<P2> c) { double a = 0; for (int i = 0, j = c.Count - 1; i < c.Count; j = i++) a += c[j].x * c[i].z - c[i].x * c[j].z; return a * 0.5; }
        public static double Aire(IList<P2> c) => Math.Abs(AireSignee(c));
        public static double Perimetre(IList<P2> c) { double l = 0; for (int i = 0, j = c.Count - 1; i < c.Count; j = i++) l += P2.Distance(c[j], c[i]); return l; }

        public static P2 Centre(IList<P2> c)
        {
            double a = 0, x = 0, z = 0; P2 o = c[0]; // près du contour : pas de perte de précision
            for (int i = 0, j = c.Count - 1; i < c.Count; j = i++) { P2 p = c[j] - o, q = c[i] - o; double k = p.x * q.z - q.x * p.z; a += k; x += (p.x + q.x) * k; z += (p.z + q.z) * k; }
            if (Math.Abs(a) < 1e-9) { x = z = 0; foreach (var p in c) { x += p.x; z += p.z; } return new P2(x / c.Count, z / c.Count); }
            return new P2(o.x + x / (3 * a), o.z + z / (3 * a));
        }

        public static bool Dedans(IList<P2> c, P2 p)
        {
            bool d = false;
            for (int i = 0, j = c.Count - 1; i < c.Count; j = i++)
                if (c[i].z > p.z != c[j].z > p.z && p.x < (c[j].x - c[i].x) * (p.z - c[i].z) / (c[j].z - c[i].z) + c[i].x) d = !d;
            return d;
        }

        public static P2 PlusProche(P2 a, P2 b, P2 p, out double t)
        {
            P2 d = b - a; double l = P2.Produit(d, d);
            t = l < 1e-12 ? 0 : Math.Max(0, Math.Min(1, P2.Produit(p - a, d) / l));
            return a + d * t;
        }
        public static double Ecart(P2 a, P2 b, P2 p) => P2.Distance(PlusProche(a, b, p, out _), p);
        public static double AuContour(IList<P2> c, P2 p) { double m = double.MaxValue; for (int i = 0, j = c.Count - 1; i < c.Count; j = i++) m = Math.Min(m, Ecart(c[j], c[i], p)); return m; }
        public static double ALigne(IList<P2> l, P2 p) { double m = double.MaxValue; for (int i = 1; i < l.Count; i++) m = Math.Min(m, Ecart(l[i - 1], l[i], p)); return m; }

        /// <summary>Croisement de deux segments, bouts compris.</summary>
        public static bool Croise(P2 a, P2 b, P2 c, P2 d, out double t, out double u)
        {
            P2 r = b - a, s = d - c; double k = P2.Croix(r, s); t = u = 0;
            if (Math.Abs(k) < 1e-12) return false;
            t = P2.Croix(c - a, s) / k; u = P2.Croix(c - a, r) / k;
            return t >= 0 && t <= 1 && u >= 0 && u <= 1;
        }

        /// <summary>Le contour se coupe lui-même.</summary>
        public static bool SeCoupe(IList<P2> c)
        {
            int n = c.Count;
            for (int i = 0; i < n; i++)
                for (int j = i + 2; j < n; j++)
                {
                    if (i == 0 && j == n - 1) continue;
                    if (Croise(c[i], c[(i + 1) % n], c[j], c[(j + 1) % n], out _, out _)) return true;
                }
            return false;
        }

        public static void Boite(IEnumerable<P2> c, out P2 min, out P2 max)
        {
            min = new P2(double.MaxValue, double.MaxValue); max = new P2(double.MinValue, double.MinValue);
            foreach (var p in c) { min = new P2(Math.Min(min.x, p.x), Math.Min(min.z, p.z)); max = new P2(Math.Max(max.x, p.x), Math.Max(max.z, p.z)); }
        }

        /// <summary>Le passage doux des autres fichiers : 0 avant a, 1 après b.</summary>
        public static double Passage(double a, double b, double v) { double t = Math.Max(0, Math.Min(1, (v - a) / (b - a))); return t * t * (3 - 2 * t); }
        public static double Entre(double a, double b, double t) => a + (b - a) * t;
        public static double Borne(double v, double a, double b) => Math.Max(a, Math.Min(b, v));
    }
}
