using System;
using System.Collections.Generic;
using System.Linq;

namespace TunisNoir.Ville
{
    public enum GenreMur { Principale, Secondaire, Ruelle, Cour, Mitoyen, Arriere }

    /// <summary>Un morceau de mur qui a partout le même voisinage. s est la distance depuis le début du mur, vu de dehors, de droite à gauche.</summary>
    public class PanMur
    {
        public int mur; public double s0, s1; public GenreMur genre; public long voisin; public double vide; public Troncon rue; public double distanceRue = 99, trottoir; public bool mer, place;
        public double Longueur => s1 - s0;
    }

    /// <summary>Un côté du contour. L'extérieur est à droite quand on va de a vers b.</summary>
    public class Mur
    {
        public int index; public P2 a, b; public bool cour; public readonly List<PanMur> pans = new List<PanMur>();
        public double Longueur => P2.Distance(a, b); public P2 Sens => (b - a).Unite; public P2 Dehors => Sens.Droite;
        public P2 En(double s) => a + Sens * s;
    }

    public class Parcelle { public BatimentCarte bat; public List<Mur> murs = new List<Mur>(); public Troncon rue; public PanMur principal; public HashSet<long> mitoyens = new HashSet<long>(); public bool enCoeurDIlot; }

    /// <summary>Lire la parcelle (docs/BATIMENTS.md, partie 4) : quel mur donne sur quoi.</summary>
    public class AnalyseParcelle
    {
        /// <summary>On regarde depuis l'intérieur du mur : quand deux bâtiments partagent le même mur, partir de dehors serait déjà partir de chez le voisin.</summary>
        private const double Dedans = 0.12;
        public const double Pas = 0.25, Colle = 0.45, DevantRue = 12, LargeurRuelle = 4;
        private readonly PlanVille plan; private readonly Rues.Murs murs; private readonly Grille<Troncon> rues = new Grille<Troncon>(30); private readonly List<List<P2>> plages, places; private readonly AccesLibre acces;

        public AnalyseParcelle(PlanVille p)
        {
            plan = p; murs = new Rues.Murs(p.batiments);
            foreach (var t in p.troncons) for (int i = 1; i < t.ligne.Count; i++) { Geo.Boite(new[] { t.ligne[i - 1], t.ligne[i] }, out var a, out var b); rues.Poser(a, b, t); }
            plages = p.zones.Where(z => z.genre == "plage").Select(z => z.contour).ToList(); places = p.zones.Where(z => z.genre is "place" or "parc").Select(z => z.contour).ToList();
            acces = new AccesLibre(p);
        }

        public Parcelle Lire(BatimentCarte b)
        {
            var p = new Parcelle { bat = b };
            Murs(p, b.contour, false); foreach (var c in b.cours) { var r = new List<P2>(c); r.Reverse(); Murs(p, r, true); }
            foreach (var m in p.murs) Decouper(p, m);
            // La façade principale : la rue la plus importante, puis la plus large vue
            PanMur mieux = null; double score = -1;
            foreach (var m in p.murs) foreach (var n in m.pans)
                {
                    if (m.cour || n.genre == GenreMur.Mitoyen || n.Longueur < 1.6) continue;
                    double s = n.rue != null ? Poids(n.rue.voie.classe) * (1.2 - n.distanceRue / 24) + Math.Min(n.Longueur, 15) / 15 : acces.Atteint(m.En((n.s0 + n.s1) * 0.5) + m.Dehors * 0.8) ? Math.Min(n.vide, 10) / 40 + Math.Min(n.Longueur, 10) / 60 : 0.001;
                    if (s > score) { score = s; mieux = n; }
                }
            p.principal = mieux; p.rue = mieux?.rue; p.enCoeurDIlot = mieux != null && mieux.rue == null;
            foreach (var m in p.murs) foreach (var n in m.pans)
                {
                    if (n.genre == GenreMur.Mitoyen) continue;
                    if (m.cour) n.genre = GenreMur.Cour;
                    else if (n == mieux || mieux?.rue != null && n.rue != null && n.rue.voie.nom == mieux.rue.voie.nom && n.rue.voie.classe == mieux.rue.voie.classe && P2.Produit(m.Dehors, p.murs[mieux.mur].Dehors) > 0.7) n.genre = GenreMur.Principale;
                    else if (n.vide < LargeurRuelle) n.genre = GenreMur.Ruelle;
                    else if (n.rue != null) n.genre = GenreMur.Secondaire;
                    else n.genre = GenreMur.Arriere;
                }
            return p;
        }
        private static double Poids(ClasseVoie c) => c == ClasseVoie.Avenue ? 5 : c == ClasseVoie.Importante ? 4 : c == ClasseVoie.Habitation ? 3 : c == ClasseVoie.Pietonne ? 2 : 1.6;
        private static void Murs(Parcelle p, List<P2> c, bool cour) { for (int i = 0; i < c.Count; i++) p.murs.Add(new Mur { index = p.murs.Count, a = c[i], b = c[(i + 1) % c.Count], cour = cour }); }

        private void Decouper(Parcelle p, Mur m)
        {
            double l = m.Longueur; if (l < 0.05) return; P2 d = m.Dehors; int n = Math.Max(1, (int)Math.Round(l / Pas)); double pas = l / n;
            var qui = new long[n]; var libre = new double[n];
            for (int i = 0; i < n; i++) { P2 q = m.En((i + 0.5) * pas); libre[i] = m.cour ? murs.Rayon(q + d * 0.01, d, 25, out var id, 0) : Math.Max(0, murs.Rayon(q - d * Dedans, d, 25, out id, p.bat.id) - Dedans); if (libre[i] < Colle && !m.cour) qui[i] = id; }
            // Un trou ou un contact de moins de 60 cm ne compte pas
            for (int i = 0; i < n;) { int j = i; while (j < n && qui[j] == qui[i]) j++; if ((j - i) * pas < 0.6 && (i > 0 || j < n)) { long autre = i > 0 ? qui[i - 1] : qui[j]; for (int k = i; k < j; k++) qui[k] = autre; if (i > 0) { i = j; continue; } i = 0; if (qui.All(q => q == qui[0])) break; if (j == n) break; i = j; continue; } i = j; }
            for (int i = 0; i < n;)
            {
                int j = i; while (j < n && qui[j] == qui[i]) j++;
                var pan = new PanMur { mur = m.index, s0 = i * pas, s1 = j * pas, voisin = qui[i], genre = qui[i] != 0 ? GenreMur.Mitoyen : GenreMur.Arriere };
                if (qui[i] != 0) p.mitoyens.Add(qui[i]);
                else { var v = libre.Skip(i).Take(j - i).OrderBy(x => x).ToList(); pan.vide = v[(int)(v.Count * 0.15)]; if (!m.cour) Regarder(p, m, pan); }
                m.pans.Add(pan); i = j;
            }
        }

        private void Regarder(Parcelle p, Mur m, PanMur n)
        {
            P2 d = m.Dehors; double score = 0;
            foreach (double k in new[] { 0.5, 0.2, 0.8 })
            {
                P2 q = m.En(n.s0 + n.Longueur * k);
                foreach (var t in rues.Autour(q, 22).Distinct())
                {
                    P2 c = default; double e = double.MaxValue; for (int i = 1; i < t.ligne.Count; i++) { P2 x = Geo.PlusProche(t.ligne[i - 1], t.ligne[i], q, out _); double y = P2.Distance(x, q); if (y < e) { e = y; c = x; } }
                    double bord = e - t.chaussee * 0.5; if (bord > DevantRue || e < 0.3) continue;
                    if (P2.Produit((c - q).Unite, d) < 0.55) continue;
                    if (murs.Rayon(q + d * 0.02, (c - q).Unite, Math.Max(0.1, e - 0.3), out _, p.bat.id) < e - 0.35) continue; // un autre bâtiment est devant
                    double s = Poids(t.voie.classe) * (1.2 - Math.Max(0, bord) / 24);
                    if (s > score + 0.001 || Math.Abs(s - score) <= 0.001 && n.rue != null && t.Id < n.rue.Id) { score = s; n.rue = t; n.distanceRue = Math.Max(0, bord); }
                }
                if (n.rue != null && k == 0.5) break;
            }
            P2 loin = m.En((n.s0 + n.s1) * 0.5);
            for (double r = 6; r <= 60 && n.vide > 15; r += 9) { P2 q = loin + d * r; if (plages.Any(z => Geo.Dedans(z, q)) || !EnTerre(q)) { n.mer = true; break; } }
            for (double r = 6; r <= 24 && n.vide > 15; r += 6) if (places.Any(z => Geo.Dedans(z, loin + d * r))) { n.place = true; break; }
        }
        private bool EnTerre(P2 q) { bool x = false; foreach (var c in plan.terre) if (Geo.Dedans(c, q)) x = !x; return x; }
        public bool Atteint(P2 q) => acces.Atteint(q);
        public Rues.Murs LesMurs => murs;
    }

    /// <summary>Où peut-on marcher depuis une rue ? Une grille de 50 cm, remplie depuis toutes les rues, arrêtée par les murs.</summary>
    public class AccesLibre
    {
        private readonly P2 min; private readonly int l, h; private readonly byte[] c; private const double T = 0.5;
        public AccesLibre(PlanVille p)
        {
            Geo.Boite(p.batiments.SelectMany(b => b.contour), out var a, out var b2); min = new P2(a.x - 15, a.z - 15); l = (int)((b2.x - a.x + 30) / T) + 1; h = (int)((b2.z - a.z + 30) / T) + 1; c = new byte[l * h];
            foreach (var b in p.batiments)
            {
                Geo.Boite(b.contour, out var u, out var v); int x0 = X(u.x), x1 = X(v.x), z0 = Z(u.z), z1 = Z(v.z);
                for (int z = z0; z <= z1; z++) for (int x = x0; x <= x1; x++) { P2 q = new P2(min.x + (x + 0.5) * T, min.z + (z + 0.5) * T); if (Geo.Dedans(b.contour, q) && !b.cours.Any(k => Geo.Dedans(k, q))) c[z * l + x] = 2; }
            }
            var file = new Queue<int>();
            foreach (var t in p.troncons) for (int i = 1; i < t.ligne.Count; i++) { double d = P2.Distance(t.ligne[i - 1], t.ligne[i]); for (double s = 0; s <= d; s += T) Entrer(t.ligne[i - 1] + (t.ligne[i] - t.ligne[i - 1]) * (d > 0 ? s / d : 0), file); }
            while (file.Count > 0) { int k = file.Dequeue(), x = k % l, z = k / l; Aller(x - 1, z, file); Aller(x + 1, z, file); Aller(x, z - 1, file); Aller(x, z + 1, file); }
        }
        private int X(double v) => (int)((v - min.x) / T); private int Z(double v) => (int)((v - min.z) / T);
        private void Entrer(P2 p, Queue<int> f) => Aller(X(p.x), Z(p.z), f);
        private void Aller(int x, int z, Queue<int> f) { if (x < 0 || z < 0 || x >= l || z >= h || c[z * l + x] != 0) return; c[z * l + x] = 1; f.Enqueue(z * l + x); }
        public bool Atteint(P2 p) { int x = X(p.x), z = Z(p.z); for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) { int u = x + i, v = z + j; if (u >= 0 && v >= 0 && u < l && v < h && c[v * l + u] == 1) return true; } return false; }
    }
}
