using System;
using System.Collections.Generic;
using System.Linq;

namespace TunisNoir.Ville
{
    public enum StyleArchi { Italien, ArtDeco, Moderne, Etapes, Recent, Ruine }
    public enum TypeBatiment { MaisonPatio, MaisonItalienne, Villa, ImmeubleAncien, ImmeubleModerne, MaisonEtapes, LogementCollectif, ImmeubleRecent, Hotel, Atelier, Public, Ruine, Chantier, Annexe, Abri, Reserve }

    /// <summary>Les règles d'un quartier (docs/BATIMENTS.md, partie 6). Des hypothèses de départ : l'équipe les corrige avec ses photos.</summary>
    [Serializable]
    public class QuartierArchi
    {
        public string nom;
        /// <summary>Parts : italien, art déco, moderne, par étapes, récent, ruine.</summary>
        public double[] styles = new double[6];
        public double niveaux = 2, etat = 50, standing = 50;
        /// <summary>La part des maisons inventées qui n'ont qu'un rez-de-chaussée.</summary>
        public double rdc;
        public int ecartMax = 1;
        /// <summary>Familles de teintes de la palette, avec leur poids.</summary>
        public string[] teintes = { "blanc", "creme" }; public double[] poidsTeintes = { 3, 2 };
        /// <summary>Bleu, vert, blanc, brun, bois.</summary>
        public double[] menuiseries = { 3, 1, 2, 1, 1 };
        public double linge = 0.6, paraboles = 0.7, enseignes = 0.5, arbres = 0.3;
        /// <summary>Le contour dessiné sur la carte, en mètres : x puis z.</summary>
        public double[] contour = new double[0];
        /// <summary>Ou bien : tout ce qui est à moins de demiLargeur de ces rues. Ces quartiers-là passent avant les autres.</summary>
        public string[] rues = new string[0]; public double demiLargeur = 45;
        [NonSerialized] public List<P2> polygone; [NonSerialized] public List<List<P2>> lignes;
    }

    /// <summary>À quel quartier appartient un point, avec un mélange de 60 m aux frontières.</summary>
    public class CarteQuartiers
    {
        public const double Melange = 60;
        public readonly List<QuartierArchi> tous;
        public CarteQuartiers(IEnumerable<QuartierArchi> l, PlanVille plan)
        {
            tous = l.OrderByDescending(q => q.rues.Length > 0).ToList();
            foreach (var q in tous)
            {
                q.polygone = new List<P2>(); for (int i = 0; i + 1 < q.contour.Length; i += 2) q.polygone.Add(new P2(q.contour[i], q.contour[i + 1]));
                q.lignes = plan.voies.Where(v => v.nom != null && q.rues.Contains(v.nom)).Select(v => v.ligne).ToList();
            }
        }
        /// <summary>La part de chaque quartier en ce point. La somme fait 1.</summary>
        public double[] Parts(P2 p)
        {
            var w = new double[tous.Count]; double reste = 1; int proche = 0; double pd = double.MaxValue;
            for (int i = 0; i < w.Length; i++)
            {
                var q = tous[i]; double d; // positif dehors
                if (q.rues.Length > 0) { if (q.lignes.Count == 0) continue; d = q.lignes.Min(l => Geo.ALigne(l, p)) - q.demiLargeur; if (q.polygone.Count > 2 && !Geo.Dedans(q.polygone, p)) d = Math.Max(d, Geo.AuContour(q.polygone, p)); }
                else { if (q.polygone.Count < 3) continue; d = Geo.AuContour(q.polygone, p); if (Geo.Dedans(q.polygone, p)) d = -d; }
                if (d < pd) { pd = d; proche = i; }
                double k = reste * (1 - Geo.Passage(-Melange * 0.5, Melange * 0.5, d)); w[i] = k; reste -= k;
            }
            double somme = w.Sum(); if (somme < 0.01) { w = new double[tous.Count]; w[proche] = 1; return w; }
            for (int i = 0; i < w.Length; i++) w[i] /= somme;
            return w;
        }
        public double Mixte(double[] parts, Func<QuartierArchi, double> f) { double v = 0; for (int i = 0; i < parts.Length; i++) if (parts[i] > 0) v += parts[i] * f(tous[i]); return v; }
        public QuartierArchi Dominant(double[] parts) { int m = 0; for (int i = 1; i < parts.Length; i++) if (parts[i] > parts[m]) m = i; return tous[m]; }
    }

    /// <summary>Le point de départ pour La Goulette : tableau de la partie 6. Une autre ville aura simplement une autre liste.</summary>
    public static class QuartiersLaGoulette
    {
        public static ReglagesImport Reglages() => new ReglagesImport { limite = 7209745, min = CarteOsm.EnMetres(10.290, 36.803), max = CarteOsm.EnMetres(10.322, 36.835) };
        public static List<QuartierArchi> Creer() => new List<QuartierArchi>
        {
            Q("Avenue Franklin-Roosevelt", 15, 25, 25, 15, 20, 0, 3, 60, 62, 2, "creme 4,blanc 4,ocre 2,rose 1,bleu 1", "3,1,3,1,1", .5, .6, .8, .5, 38, new[] { "Avenue Franklin Roosevelt", "Rue Franklin Roosevelt" }),
            Q("Front de mer", 5, 20, 25, 15, 35, 0, 4, 70, 72, 2, "blanc 6,creme 2,sable 2,bleu 1", "4,1,4,1,0", .4, .6, .6, .5, 40, new[] { "Avenue de la République" }),
            Q("Centre, avenue Habib-Bourguiba", 15, 20, 35, 15, 15, 0, 4, 55, 55, 2, "creme 4,blanc 3,gris 2,ocre 2,rose 1", "2,1,3,2,1", .5, .8, .9, .4, 42, new[] { "Avenue Habib Bourguiba" }, -330, -110, -190, -260, 260, 430, 100, 430, -130, 20, -330, 30).Bas(.3),
            Q("Petite Sicile", 40, 10, 10, 10, 20, 10, 2, 35, 38, 1, "ocre 4,rose 3,creme 3,sable 2,blanc 1", "3,3,1,3,2", .8, .7, .4, .2, 0, null, -640, -330, -170, -560, -130, -330, -190, -260, -330, -110, -420, -20, -640, -100).Bas(.55),
            Q("La Goulette Neuve", 5, 15, 35, 35, 10, 0, 2, 50, 45, 1, "blanc 5,creme 3,gris 2,bleu 1,vert 1", "4,1,2,2,1", .8, .8, .4, .3, 0, null, -330, 30, -130, 20, 100, 430, -150, 430, -420, 250).Bas(.95),
            Q("Casino", 10, 25, 30, 20, 15, 0, 3, 60, 58, 1, "blanc 4,creme 4,rose 1,ocre 1,bleu 1", "3,2,3,1,1", .6, .7, .5, .4, 0, null, -150, 430, 260, 430, 700, 430, 640, 505, 160, 930, -80, 800).Bas(.95),
            Q("Khereddine", 10, 25, 25, 25, 15, 0, 2, 60, 60, 1, "blanc 5,creme 3,sable 1,bleu 1,rose 1", "4,2,2,1,1", .6, .7, .4, .6, 0, null, 160, 930, 640, 505, 950, 560, 1400, 1300, 700, 1600, 300, 1300).Bas(.95),
            Q("Le Bac et bord du port", 5, 0, 30, 45, 5, 15, 1, 30, 28, 1, "gris 4,blanc 2,creme 2,sable 2", "2,1,2,3,1", .6, .5, .3, .1, 0, null, -1800, 700, -640, 250, -640, -330, -170, -560, 400, -600, 500, -1500, -1800, -1500),
        };
        /// <summary>Hors des avenues, la plupart des maisons n'ont qu'un rez-de-chaussée (PGES 2017, p. 26).</summary>
        private static QuartierArchi Bas(this QuartierArchi q, double part) { q.rdc = part; return q; }
        private static QuartierArchi Q(string nom, double it, double ad, double mo, double et, double re, double ru, double niv, double etat, double standing, int ecart, string teintes, string menuiseries, double linge, double paraboles, double enseignes, double arbres, double demi, string[] rues, params double[] contour)
        {
            var t = teintes.Split(','); var I = System.Globalization.CultureInfo.InvariantCulture;
            return new QuartierArchi { nom = nom, styles = new[] { it, ad, mo, et, re, ru }, niveaux = niv, etat = etat, standing = standing, ecartMax = ecart, teintes = t.Select(x => x.Split(' ')[0]).ToArray(), poidsTeintes = t.Select(x => double.Parse(x.Split(' ')[1], I)).ToArray(), menuiseries = menuiseries.Split(',').Select(x => double.Parse(x, I)).ToArray(), linge = linge, paraboles = paraboles, enseignes = enseignes, arbres = arbres, rues = rues ?? new string[0], demiLargeur = demi, contour = contour };
        }
    }

    /// <summary>Les teintes du jeu : la couleur vient d'ici, jamais des textures. L'ordre ne change jamais, on ajoute à la fin.</summary>
    public static class Palette
    {
        public static readonly (string famille, uint rvb)[] Murs =
        {
            ("blanc", 0xEFEDE6), ("blanc", 0xE8E6DE), ("blanc", 0xF1EEE2), ("blanc", 0xE3E4E0), ("blanc", 0xEBE4D8), ("blanc", 0xDEDDD6),
            ("creme", 0xE6D9BC), ("creme", 0xE9DDC6), ("creme", 0xDFCDA8), ("creme", 0xE2D3B6), ("creme", 0xD8C8A6), ("creme", 0xEADFBF),
            ("ocre", 0xD2A25E), ("ocre", 0xC99455), ("ocre", 0xDBB47A), ("ocre", 0xC78A4A), ("ocre", 0xD9AC66), ("ocre", 0xBE8B57),
            ("rose", 0xD9AE9A), ("rose", 0xCF9C88), ("rose", 0xE0BCA8), ("rose", 0xC98F80), ("rose", 0xDDB0A6),
            ("sable", 0xD6C6A8), ("sable", 0xCBB995), ("sable", 0xC7B79B), ("sable", 0xDACDB2), ("sable", 0xBFAE8E),
            ("gris", 0xC9C7C0), ("gris", 0xBDBBB4), ("gris", 0xD2D0C8), ("gris", 0xAEADA7), ("gris", 0xC2C4C2),
            ("bleu", 0xB9CEDA), ("bleu", 0xA3BFD0), ("bleu", 0xC9D9DF), ("bleu", 0x8FB1C6),
            ("vert", 0xBFCDB4), ("vert", 0xAEC2A8), ("vert", 0xCBD6BF), ("vert", 0x9DB59B),
            ("ciment", 0xA6A39C), ("ciment", 0x98958E), ("ciment", 0xB0ACA3), ("brique", 0xB3714F), ("brique", 0xA9664A)
        };
        public static readonly (string famille, uint rvb)[] Menuiseries =
        {
            ("bleu", 0x2F5F93), ("bleu", 0x3E74A8), ("bleu", 0x24507F), ("bleu", 0x5B8DB8), ("vert", 0x2F5D46), ("vert", 0x3F7256), ("vert", 0x55806A), ("blanc", 0xE6E4DC), ("blanc", 0xDAD8D0), ("blanc", 0xEDEBE5),
            ("brun", 0x5B3F2B), ("brun", 0x6E4E36), ("brun", 0x4A3324), ("bois", 0x8A6240), ("bois", 0x9A7350), ("alu", 0xB8BABB), ("alu", 0x8E9193), ("anthracite", 0x3C4043), ("rouille", 0x7A4A33), ("noir", 0x26282A)
        };
        public static readonly string[] FamillesMenuiserie = { "bleu", "vert", "blanc", "brun", "bois" };
        public static List<int> De((string famille, uint rvb)[] p, string famille) { var l = new List<int>(); for (int i = 0; i < p.Length; i++) if (p[i].famille == famille) l.Add(i); return l; }
    }
}
