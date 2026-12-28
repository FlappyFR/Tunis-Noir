using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using Clipper2Lib;

namespace TunisNoir.Ville
{
    /// <summary>Un fichier de hauteurs (GeoTIFF) : Copernicus pour les montagnes, EMODnet pour le fond de la mer (docs/TERRAIN.md, partie 1).</summary>
    public class Relief
    {
        public int largeur, hauteur; private float[] v; private double lon0, lat0, pasLon, pasLat;

        /// <summary>Lit une image de nombres à virgule : par tuiles, telle quelle ou compressée (Deflate, prédicteur 3).</summary>
        public static Relief Lire(string chemin)
        {
            var b = File.ReadAllBytes(chemin); bool petit = b[0] == 'I'; ulong N(int o, int n) { ulong r = 0; for (int i = 0; i < n; i++) r |= (ulong)b[o + (petit ? i : n - 1 - i)] << 8 * i; return r; }
            int ifd = (int)N(4, 4), nb = (int)N(ifd, 2); var champs = new Dictionary<int, double[]>(); int[] octets = { 0, 1, 1, 2, 4, 8, 1, 1, 2, 4, 8, 4, 8 };
            for (int i = 0; i < nb; i++) { int o = ifd + 2 + i * 12, cle = (int)N(o, 2), genre = (int)N(o + 2, 2), n = (int)N(o + 4, 4); if (genre < 1 || genre > 12) continue; int t = octets[genre], ou = n * t > 4 ? (int)N(o + 8, 4) : o + 8; var l = new double[n]; for (int k = 0; k < n; k++) l[k] = genre == 12 ? BitConverter.Int64BitsToDouble((long)N(ou + k * 8, 8)) : genre == 11 ? 0 : N(ou + k * t, t); champs[cle] = l; }
            var r = new Relief { largeur = (int)champs[256][0], hauteur = (int)champs[257][0] }; r.v = new float[r.largeur * r.hauteur]; int tl = (int)champs[322][0], th = (int)champs[323][0], compression = (int)champs[259][0], predicteur = champs.TryGetValue(317, out var pr) ? (int)pr[0] : 1, parLigne = (r.largeur + tl - 1) / tl;
            if (champs[258][0] != 32 || compression != 1 && compression != 8 || predicteur != 1 && predicteur != 3) throw new InvalidDataException(chemin + " : ce genre de TIFF n'est pas prévu");
            if (champs.TryGetValue(33550, out var pas)) { r.pasLon = pas[0]; r.pasLat = pas[1]; r.lon0 = champs[33922][3]; r.lat0 = champs[33922][4]; } else { var m = champs[34264]; r.pasLon = m[0]; r.pasLat = -m[5]; r.lon0 = m[3]; r.lat0 = m[7]; }
            var brut = new byte[tl * th * 4]; var ligne = new byte[tl * 4]; for (int t = 0; t < champs[324].Length; t++)
            {
                int debut = (int)champs[324][t], taille = (int)champs[325][t]; if (taille == 0) continue; if (compression == 1) Buffer.BlockCopy(b, debut, brut, 0, Math.Min(taille, brut.Length)); else using (var z = new DeflateStream(new MemoryStream(b, debut + 2, taille - 2), CompressionMode.Decompress)) { int lu = 0, k; while (lu < brut.Length && (k = z.Read(brut, lu, brut.Length - lu)) > 0) lu += k; }
                for (int y = 0; y < th; y++)
                {
                    int gy = t / parLigne * th + y; if (gy >= r.hauteur) break; int o = y * tl * 4; if (predicteur == 3) { for (int i = 1; i < tl * 4; i++) brut[o + i] += brut[o + i - 1]; for (int x = 0; x < tl; x++) for (int k = 0; k < 4; k++) ligne[x * 4 + 3 - k] = brut[o + k * tl + x]; } // l'octet le plus fort d'abord
                    else for (int x = 0; x < tl; x++) for (int k = 0; k < 4; k++) ligne[x * 4 + (petit ? k : 3 - k)] = brut[o + x * 4 + k];
                    for (int x = 0; x < tl; x++) { int gx = t % parLigne * tl + x; if (gx >= r.largeur) break; float f = BitConverter.ToSingle(ligne, x * 4); r.v[gy * r.largeur + gx] = float.IsNaN(f) || Math.Abs(f) > 9000 ? 0 : f; }
                }
            }
            return r;
        }

        private double Case(int x, int y) => v[Math.Max(0, Math.Min(hauteur - 1, y)) * largeur + Math.Max(0, Math.Min(largeur - 1, x))];
        public bool Couvre(P2 p) { var (x, y) = Place(p); return x >= 0 && y >= 0 && x <= largeur - 1 && y <= hauteur - 1; }
        private (double, double) Place(P2 p) { CarteOsm.EnDegres(p, out double lon, out double lat); return ((lon - lon0) / pasLon - 0.5, (lat0 - lat) / pasLat - 0.5); }
        public double Hauteur(P2 p) { var (x, y) = Place(p); int i = (int)Math.Floor(x), j = (int)Math.Floor(y); return Geo.Entre(Geo.Entre(Case(i, j), Case(i + 1, j), x - i), Geo.Entre(Case(i, j + 1), Case(i + 1, j + 1), x - i), y - j); }
        /// <summary>Le sol sans les maisons : le milieu des valeurs autour de ce point.</summary>
        public double SansToits(P2 p) { var (x, y) = Place(p); int i = (int)Math.Round(x), j = (int)Math.Round(y); var l = new List<double>(9); for (int a = -1; a <= 1; a++) for (int c = -1; c <= 1; c++) l.Add(Case(i + a, j + c)); l.Sort(); return l[4]; }
        public double Rugosite(P2 p) { var (x, y) = Place(p); int i = (int)Math.Round(x), j = (int)Math.Round(y); double bas = 1e9, haut = -1e9; for (int a = -1; a <= 1; a++) for (int c = -1; c <= 1; c++) { double h = Case(i + a, j + c); bas = Math.Min(bas, h); haut = Math.Max(haut, h); } return haut - bas; }
    }

    /// <summary>
    /// Ce qui entoure la ville : le fond de la mer, les terres d'à côté et les montagnes (docs/TERRAIN.md, parties 4 et 5).
    /// Des carrés de plus en plus grands avec la distance, sans fente entre deux tailles.
    /// </summary>
    public class Alentours
    {
        public const double Pres = 700, Sable = 300;
        /// <summary>Le sommet du Boukornine et ce qui l'entoure.</summary>
        public static readonly P2 Boukornine = CarteOsm.EnMetres(10.333, 36.704);
        private readonly Relief terre, mer; private readonly SolVille sol; private readonly SolVille.Bords bord, plage, digue; private readonly P2 min, max;
        private readonly Dictionary<(int, int), double> hauteurs = new Dictionary<(int, int), double>();
        public const double Unite = 12.5; private const int Racine = 1024; // 12,8 km

        public Alentours(SolVille sol, Relief terre, Relief mer, P2 min, P2 max) { this.sol = sol; this.terre = terre; this.mer = mer; this.min = min; this.max = max; bord = new SolVille.Bords(sol.solide, 25); plage = new SolVille.Bords(sol.zones[SolVille.Genre.Plage], 25); digue = new SolVille.Bords(sol.zones[SolVille.Genre.Digue], 25); }

        private bool DansLaCarte(P2 p) => p.x > min.x && p.x < max.x && p.z > min.z && p.z < max.z;
        private double HorsCarte(P2 p) { double dx = Math.Max(0, Math.Max(min.x - p.x, p.x - max.x)), dz = Math.Max(0, Math.Max(min.z - p.z, p.z - max.z)); return Math.Sqrt(dx * dx + dz * dz); }
        /// <summary>La Terre est ronde : à 50 km, une montagne perd 170 m.</summary>
        private static double Rondeur(P2 p) { double d2 = p.x * p.x + p.z * p.z; return d2 * 0.87 / (2 * 6371000); }

        /// <summary>Le fond, sous l'eau : à la main jusqu'à 300 m du bord, puis les vraies mesures.</summary>
        public double Fond(P2 p)
        {
            double d = bord.A(p, 1200); if (sol.Solide(p)) return -0.4 - Math.Min(3, d * 0.3); double large = mer.Couvre(p) ? Math.Min(-3.5, mer.Hauteur(p)) : -20; if (d >= 1200) return large;
            double dp = plage.A(p, 700), dd = digue.A(p, 700), bancs = 0.45 * SolVille.Bruit(p.x / 38, p.z / 38, 11) * Geo.Passage(15, 60, d); double doux = -0.05 - 0.033 * Math.Min(d, 90) - 0.009 * Math.Max(0, Math.Min(d, 300) - 90) + bancs, raide = -2.4 - 0.006 * Math.Min(d, 300) + bancs * 0.5, k = Geo.Passage(1.0, 2.2, (dp + 4) / (d + 4)); // k : ce bord-ci n'est pas une plage
            if (dd < d + 2) raide = -0.8 - 0.25 * Math.Min(d, 9) - 0.005 * d + 0.35 * SolVille.Bruit(p.x / 3, p.z / 3, 12) * (1 - Geo.Passage(4, 14, d)); return Geo.Entre(Geo.Entre(doux, raide, k), Math.Min(large, -4), Geo.Passage(300, 900, d));
        }
        private double Hauteur(P2 p)
        {
            double loin = HorsCarte(p); if (loin <= 0 || sol.Solide(p)) return Fond(p); double h = loin > 9000 ? terre.Hauteur(p) : terre.SansToits(p); if (!terre.Couvre(p)) h = 0; if (loin < 600 && h > 1.2) h = Geo.Entre(1.2, h, Geo.Passage(0, 600, loin)); // au bord de la carte, le terrain rejoint le nôtre
            if (h > 0.6 || !mer.Couvre(p) || mer.Hauteur(p) > -0.2) { if (h < 0.3 && loin < 2500 && mer.Couvre(p) && mer.Hauteur(p) < 0) return Fond(p); return h <= 0.3 ? -1.5 : h - Rondeur(p); } return Fond(p) - Rondeur(p);
        }
        private double H(int i, int j) { if (!hauteurs.TryGetValue((i, j), out double h)) hauteurs[(i, j)] = h = Hauteur(new P2(i * Unite, j * Unite)); return h; }

        public class Morceaux { public Maille fond = new Maille(), terres = new Maille(), boukornine = new Maille(); }
        public Morceaux Construire()
        {
            var feuilles = new List<(int i, int j, int t)>(); int i0 = (int)Math.Floor(-27000 / Unite / Racine), i1 = (int)Math.Ceiling(60000 / Unite / Racine), j0 = (int)Math.Floor(-85000 / Unite / Racine), j1 = (int)Math.Ceiling(20000 / Unite / Racine);
            for (int i = i0; i < i1; i++) for (int j = j0; j < j1; j++) Couper(i * Racine, j * Racine, Racine, feuilles); var coins = new HashSet<(int, int)>(); foreach (var f in feuilles) { coins.Add((f.i, f.j)); coins.Add((f.i + f.t, f.j)); coins.Add((f.i, f.j + f.t)); coins.Add((f.i + f.t, f.j + f.t)); }
            var r = new Morceaux(); var vus = new Dictionary<(Maille, int, int), int>(); foreach (var f in feuilles)
            {
                // Le tour du carré, avec les coins de ses voisins plus petits : aucune fente
                var tour = new List<(int, int)>(); void Cote(int x0, int z0, int dx, int dz) { int pas = 1; for (int k = 0; k < f.t; k += pas) if (k == 0 || coins.Contains((x0 + dx * k, z0 + dz * k))) tour.Add((x0 + dx * k, z0 + dz * k)); } Cote(f.i, f.j, 1, 0); Cote(f.i + f.t, f.j, 0, 1); Cote(f.i + f.t, f.j + f.t, -1, 0); Cote(f.i, f.j + f.t, 0, -1);
                double haut = tour.Max(q => H(q.Item1, q.Item2)); if (tour.Count > 4) haut = Math.Max(haut, H(f.i + f.t / 2, f.j + f.t / 2)); P2 c = new P2((f.i + f.t * 0.5) * Unite, (f.j + f.t * 0.5) * Unite); double loin = HorsCarte(c); if (haut < 0 && loin > 2500) continue; // au large, l'eau suffit
                if (haut <= -0.35 && loin <= 0 && bord.A(c, f.t * Unite * 2) > f.t * Unite * 1.6 && sol.Solide(c)) continue; // sous la ville, rien ne se voit
                var m = haut > 0 ? P2.Distance(c, Boukornine) < 5200 && c.z < -8500 ? r.boukornine : r.terres : r.fond; int S(int i, int j) { if (vus.TryGetValue((m, i, j), out int k)) return k; P2 p = new P2(i * Unite, j * Unite); int q = Math.Max(1, Math.Min(f.t / 2, 4)); double e = q * Unite, h = H(i, j), dx = (H(i + q, j) - H(i - q, j)) / (2 * e), dz = (H(i, j + q) - H(i, j - q)) / (2 * e), pente = Math.Sqrt(dx * dx + dz * dz); bool eau = m == r.fond; double foret = eau ? Geo.Passage(-1.2, -3.5, h) * Geo.Passage(-0.1, 0.5, SolVille.Bruit(p.x / 55, p.z / 55, 13)) : Geo.Passage(0.06, 0.22, pente) * Geo.Passage(35, 110, h), maisons = eau ? 0 : (1 - Geo.Passage(60, 160, h)) * Geo.Passage(2.5, 6, terre.Rugosite(p)); return vus[(m, i, j)] = k = m.S(p.x, h, p.z, -dx, 1, -dz, p.x, p.z, eau ? Matieres.SableMouille : 0, 255, foret, maisons, Geo.Passage(0.35, 0.8, pente), 0); }
                if (tour.Count == 4) { int a = S(tour[0].Item1, tour[0].Item2), b = S(tour[1].Item1, tour[1].Item2), d = S(tour[2].Item1, tour[2].Item2), e = S(tour[3].Item1, tour[3].Item2); if (Math.Abs(H(f.i, f.j) - H(f.i + f.t, f.j + f.t)) < Math.Abs(H(f.i + f.t, f.j) - H(f.i, f.j + f.t))) { m.TVers(a, b, d, 0, 1, 0); m.TVers(a, d, e, 0, 1, 0); } else { m.TVers(a, b, e, 0, 1, 0); m.TVers(b, d, e, 0, 1, 0); } continue; }
                int centre = S(f.i + f.t / 2, f.j + f.t / 2); for (int k = 0; k < tour.Count; k++) { var a = tour[k]; var b = tour[(k + 1) % tour.Count]; m.TVers(centre, S(a.Item1, a.Item2), S(b.Item1, b.Item2), 0, 1, 0); }
            }
            return r;
        }

        private void Couper(int i, int j, int t, List<(int, int, int)> l)
        {
            double cote = t * Unite; P2 c = new P2((i + t * 0.5) * Unite, (j + t * 0.5) * Unite); bool couper = false; if (t > 1)
            {
                double loin = Math.Max(0, HorsCarte(c) - cote * 0.7071); if (loin <= 0) { double d = bord.A(c, 1400) - cote * 0.7071; couper = d < 40 && t > 1 || d < 200 && t > 4 || d < 900 && t > 16 || t > 32; if (couper && sol.Solide(c) && d > 30) couper = t > 16; }
                else if (cote > 50)
                {
                    // On coupe là où l'œil verrait la différence : un demi-pixel, vu de la ville
                    double vue = Math.Max(1200, loin), permis = vue * 0.0008 + 3.5 * (1 - Geo.Passage(4000, 9000, vue)); if (H(i, j) < -0.3 && H(i + t, j + t) < -0.3) permis = 2 + vue * 0.003; couper = cote > Math.Max(400, vue * 0.35); if (!couper) { double a = H(i, j), b = H(i + t, j), d = H(i, j + t), e = H(i + t, j + t); int pas = Math.Max(1, t / 8); for (int x = 0; x <= t && !couper; x += pas) for (int z = 0; z <= t; z += pas) { double u = x / (double)t, w = z / (double)t; if (Math.Abs(H(i + x, j + z) - Geo.Entre(Geo.Entre(a, b, u), Geo.Entre(d, e, u), w)) > permis) { couper = true; break; } } }
                }
            }
            if (!couper) { l.Add((i, j, t)); return; } int m = t / 2; Couper(i, j, m, l); Couper(i + m, j, m, l); Couper(i, j + m, m, l); Couper(i + m, j + m, m, l);
        }

        /// <summary>Le plus long bord sans aucune sortie, dans la commune (m), et où il est.</summary>
        public double PlusLongQuai { get; private set; } public P2 OuEstCe { get; private set; }
        // En haut de l'échelle, on doit pouvoir marcher : pas le mur d'un hangar, ni la plaine vide
        private bool Libre(P2 p) => sol.GenreEn(p) != null;
        /// <summary>Une échelle tous les 70 m de quai au plus : un nageur n'est jamais piégé (partie 3).</summary>
        public List<(P2 p, P2 versLEau, double haut)> Echelles()
        {
            PlusLongQuai = 0;
            var r = new List<(P2, P2, double)>(); foreach (var c in sol.solide)
            {
                double depuis = 60; for (int i = 0; i < c.Count; i++)
                {
                    P2 a = SolVille.P(c[i]), b = SolVille.P(c[(i + 1) % c.Count]); double l = P2.Distance(a, b); if (l < 1e-6) continue; P2 u = (b - a) * (1 / l); for (double s = 0; s < l; s += 2)
                    {
                        P2 p = a + u * s, n = u.Droite; bool sortie = !DansLaCarte(p) || plage.A(p, 6) < 5 || digue.A(p, 6) < 5; if (!sortie && sol.Solide(p + n * 1.5)) n = n * -1; double h = sol.Hauteur(p - n * 0.4); if (sortie || h < 0.55) { depuis = 0; continue; } depuis += 2; if (depuis > PlusLongQuai && sol.plan.DansLaCommune(p)) { PlusLongQuai = depuis; OuEstCe = p; }
                        if (depuis >= 66 && s > 0.6 && s < l - 0.6 && !sol.Solide(p + n * 1.5) && Libre(p - n * 0.4) && Libre(p - n * 1.2)) { r.Add((p + n * 0.09, n, h)); depuis = 0; }
                    }
                }
            }
            return r;
        }
    }
}
