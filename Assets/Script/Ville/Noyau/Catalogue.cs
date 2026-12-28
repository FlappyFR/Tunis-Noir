using System;
using System.Collections.Generic;
using System.Linq;

namespace TunisNoir.Ville
{
    /// <summary>Les règles d'une pièce de la bibliothèque, sans sa forme (docs/BATIMENTS.md, partie 2).</summary>
    [Serializable]
    public class RegleArchi
    {
        public string nom, categorie, famille, taille = "";
        /// <summary>Accord avec chaque style : italien, art déco, moderne, par étapes, récent, ruine. 1 oui, 0,3 voisin, 0 incompatible.</summary>
        public double[] accords = { 1, 1, 1, 1, 1, 1 };
        /// <summary>1 populaire, 2 moyen, 3 aisé.</summary>
        public int standing = 2;
        /// <summary>De 1 (rare) à 5 (courante).</summary>
        public double frequence = 3;
        public bool bannie;
        /// <summary>Interdite seulement dans ces quartiers, ou sur ces bâtiments (numéros de la carte).</summary>
        public string[] bannieDansLesQuartiers = new string[0]; public long[] bannieSurLesBatiments = new long[0];
        public bool Permise(FicheBatiment f) => !bannie && Array.IndexOf(bannieDansLesQuartiers, f.quartier) < 0 && Array.IndexOf(bannieSurLesBatiments, f.id) < 0;
        public string[] incompatibles = new string[0];
    }

    /// <summary>Choisir une pièce : fréquence × style × standing × rue × nouveauté (docs/BATIMENTS.md, partie 3).</summary>
    public class ChoixPieces
    {
        public readonly List<RegleArchi> regles; private readonly Dictionary<string, List<RegleArchi>> parCategorie;
        private readonly Grille<(P2 p, long id, string rue, string categorie, string famille)> posees = new Grille<(P2, long, string, string, string)>(30);
        public ChoixPieces(IEnumerable<RegleArchi> l) { regles = l.Where(r => !r.bannie).ToList(); parCategorie = regles.GroupBy(r => r.categorie).ToDictionary(g => g.Key, g => g.OrderBy(r => r.nom, StringComparer.Ordinal).ToList()); }

        public bool Existe(string categorie, string famille, string taille) => parCategorie.TryGetValue(categorie, out var l) && l.Any(r => r.famille == famille && (r.taille == "" || r.taille == taille));
        /// <summary>La famille choisie, parmi celles qui existent dans toutes ces tailles. "" si rien ne va.</summary>
        public string Famille(FicheBatiment f, Des d, string decision, string categorie, string[] tailles, P2 ou, IEnumerable<long> voisins, Func<RegleArchi, double> plus = null)
        {
            if (!parCategorie.TryGetValue(categorie, out var tout)) return "";
            var l = tout.Where(r => r.Permise(f)).GroupBy(r => r.famille).Where(g => tailles.All(t => g.Any(r => r.taille == "" || r.taille == t))).Select(g => g.First()).ToList(); if (l.Count == 0) return "";
            int cran = f.standing < 40 ? 1 : f.standing < 68 ? 2 : 3; var pres = posees.Autour(ou, 30).Where(p => p.categorie == categorie && p.id != f.id && P2.Distance(p.p, ou) < 30).Distinct().ToList(); var v = new HashSet<long>(voisins);
            for (int essai = 0; essai < 2; essai++)
            {
                var poids = l.Select(r =>
                {
                    int e = Math.Abs(r.standing - cran); double w = r.frequence * r.accords[(int)f.style] * (e == 0 ? 1 : e == 1 ? 0.4 : 0); if (plus != null) w *= plus(r);
                    if (w <= 0) return 0;
                    if (pres.Any(p => p.famille == r.famille && p.rue == f.rue)) w *= 1.5;
                    if (essai == 0) { if (pres.Any(p => p.famille == r.famille && v.Contains(p.id))) return 0; if (pres.Any(p => p.famille == r.famille)) w *= 0.2; }
                    return w;
                }).ToList();
                int k = d.Choix(decision, poids); if (k >= 0) { posees.Poser(ou, ou, (ou, f.id, f.rue, categorie, l[k].famille)); return l[k].famille; }
            }
            return "";
        }
    }

    /// <summary>Le point de départ du catalogue : les pièces de la bibliothèque de l'équipe, et où elles vont.</summary>
    public static class CatalogueDeBase
    {
        // famille ; tailles ; italien,déco,moderne,étapes,récent,ruine ; standing ; fréquence
        private const string Table = @"
cadre;CasementSingle;WS,WN;1,1,.3,1,0,1;2;4
cadre;CasementDouble;WM,WL;1,1,1,1,0,1;2;5
cadre;Sliding2;WM,WL;0,.3,1,1,1,0;2;4
cadre;Sliding3;WL,WXL;0,0,1,.3,1,0;2;3
cadre;Transom;WL,WXL;0,.3,1,.3,.3,0;2;2
cadre;Barred;WS,WN;1,.3,1,1,0,1;1;1
cadre;Jalousie;WS,WN;0,.3,1,1,0,.3;1;2
cadre;Arched;WN,WM;1,1,0,.3,0,1;3;2
cadre;Lattice;WM,WL;.3,1,0,0,0,.3;3;1
cadre;PVCTiltTurn;WN,WM,WL;0,0,.3,1,1,0;3;4
cadre;FrenchCasement;PF;1,1,1,1,0,1;2;5
cadre;FrenchSliding;PF;0,.3,1,.3,1,0;3;4
porte;PanelWood;D1;1,1,.3,1,0,1;2;5
porte;MetalGrille;D1;0,.3,1,1,.3,.3;1;4
porte;GlazedAlu;D1;0,.3,1,.3,1,0;2;3
porte;DecoSurround;D1;.3,1,.3,0,0,.3;3;2
porte;ModernFlush;D1;0,0,.3,.3,1,0;3;4
porte;WroughtIron;D1;.3,1,1,.3,0,.3;3;2
porte;SheetMetal;D1;0,0,.3,1,0,1;1;4
porte;ArchedWood;D1;1,1,0,.3,0,1;3;1
porte;MetalDouble;D2;0,.3,1,1,.3,.3;1;4
porte;Traditional;D2;1,.3,0,.3,0,1;2;3
porte;StuddedKhoukha;D2;1,.3,0,.3,0,1;3;1
porte;DoubleWoodGlazed;D2;1,1,1,.3,0,.3;2;4
porte;PanelFanlight;D2;1,1,.3,.3,.3,1;3;3
garage;RollUp;G1;.3,.3,1,1,.3,.3;1;5
garage;Sectional;G1;0,0,.3,.3,1,0;3;4
garage;Swing;G1;1,1,1,1,0,1;2;4
garage;SwingWicket;G1;.3,.3,1,1,0,.3;1;3
garage;Folding;G1;.3,.3,1,1,0,.3;1;2
garage;Tilting;G1;0,.3,1,.3,1,0;2;3
vitrine;ShopShutter;SH;1,1,1,1,1,1;2;5
vitrine;ShopGrille;SH;.3,.3,1,1,1,0;2;2
volet;RollerPVC;WN,WM,WL,PF;0,0,1,1,1,0;2;4
volet;RollerAlu;WM,WXL;0,0,.3,.3,1,0;3;3
volet;Persiennes;WN,WM,PF;1,1,.3,1,0,1;2;5
volet;Board;WN,WM;1,.3,0,1,0,1;1;3
volet;Mashrabiya;WM;.3,1,0,0,0,.3;3;1
volet;Italian;WM,WL,PF;1,1,1,.3,0,1;2;4
grille;Flat;WN,WM,WL;1,1,1,1,1,1;1;5
grille;Curved;WN,WM;1,1,.3,1,0,1;2;3
grille;Diamond;WM,WL;.3,1,1,1,.3,.3;2;3
grille;Scrolls;WM;1,1,.3,.3,0,1;3;3
entour;Flat;WN,WM,WL,PF;1,1,1,1,.3,1;2;5
entour;Keystone;WM,PF;1,1,0,0,0,1;3;3
entour;Stone;WM,D1;1,.3,0,.3,0,1;2;2
entour;Arched;WN,WM;1,1,0,0,0,1;3;2
entour;Hood_Sloped;WM,WL;.3,1,1,1,0,.3;2;3
entour;TilePanel;D1,D2;1,1,.3,1,0,1;2;3
entour;Pediment;D1;1,1,0,0,0,1;3;2
entour;Box;WN,WM,WL;0,.3,1,.3,1,0;2;3
entour;Eyebrow_Curved;WN,WM;.3,1,.3,.3,0,.3;2;3
garde;VerticalBars;;1,1,1,1,.3,1;1;5
garde;HorizontalTubes;;0,1,1,.3,1,0;2;3
garde;Decorative;;1,1,.3,1,0,1;2;4
garde;Masonry;;.3,1,1,1,1,.3;1;3
garde;LowWallBars;;0,1,1,1,.3,0;2;4
garde;Glass;;0,0,0,0,1,0;3;5
garde;Claustra;;0,.3,1,1,0,0;1;3
garde;Balusters;;1,.3,0,.3,0,1;3;2
garde;Diamond;;.3,1,1,1,0,.3;2;3
garde;Scrolls;;1,1,0,.3,0,1;3;3
garde;Bombe;;1,1,0,.3,0,1;3;2
muret;Low;;1,1,1,1,1,1;1;5
muret;High;;.3,.3,1,1,1,.3;2;3
muret;Stepped;;0,1,.3,.3,0,.3;2;3
muret;Claustra;;0,.3,1,1,0,0;1;3
muret;Rail;;0,.3,1,.3,1,0;2;2
muret;Cornice;;1,1,0,0,0,1;2;4
muret;Unfinished;;0,0,0,1,0,.3;1;4
muret;Balustrade;;1,1,0,0,0,1;3;3
bandeau;Flush10;;.3,1,1,1,1,.3;1;4
bandeau;Flat20;;1,1,1,1,.3,1;2;4
bandeau;Double25;;1,1,0,0,0,1;3;3
bandeau;Tiled20;;.3,1,0,.3,0,.3;2;1
bandeau;Moulded35;;1,.3,0,0,0,1;3;3
corniche;Cornice30;;1,1,.3,.3,0,1;2;4
corniche;Moulded35;;1,1,0,0,0,1;3;3
corniche;Flat20;;.3,1,1,1,1,.3;1;4
angle;Quoins_Stone;;1,.3,0,0,0,1;3;2
angle;Pilaster_Accent;;1,1,.3,0,0,1;2;2
angle;EdgeTrim;;.3,1,1,.3,.3,.3;2;2
angle;Pilaster_Tiled;;0,1,.3,.3,0,.3;2;1
angle;aucun;;1,1,1,1,1,1;2;7";

        public static readonly Dictionary<string, string> Dimensions = new Dictionary<string, string> { ["WS"] = "WS60x60", ["WN"] = "WN80x120", ["WM"] = "WM120x130", ["WL"] = "WL160x130", ["WXL"] = "WXL240x130", ["PF"] = "PF140x220", ["D1"] = "D1100x220", ["D2"] = "D2150x240", ["G1"] = "G1260x240", ["SH"] = "SH280x270" };
        /// <summary>Le nom du modèle dans la bibliothèque. etat : pour un volet ou une grande porte, Closed, HalfOpen ou Open.</summary>
        public static string Modele(string categorie, string famille, string taille, string etat = "")
        {
            string t = taille != "" ? Dimensions[taille] : "";
            switch (categorie)
            {
                case "cadre": return $"WIN_{famille}_{t}_Static";
                case "porte": return $"DOOR_{famille}_{t}_Intact_Static";
                case "garage": case "vitrine": return $"GARAGE_{famille}_{t}_{(etat == "" ? "Closed" : etat)}_Static";
                case "volet": return $"SHUT_{famille}_{t}_{(etat == "" ? "Open" : etat)}_Static";
                case "grille": return $"RAIL_Grille_Window_{famille}_{t}";
                case "entour": return $"FACADE_{(famille == "TilePanel" || famille == "Pediment" ? "" : famille.StartsWith("Hood") || famille.StartsWith("Eyebrow") ? "" : "Surround_")}{famille}_{t}";
                case "garde": return $"RAIL_{famille}_Seg050";
                case "muret": return $"ROOF_Parapet_{famille}_Seg050";
                case "angle": return $"FACADE_Corner_{famille}";
                default: return famille;
            }
        }

        public static List<RegleArchi> Regles()
        {
            var l = new List<RegleArchi>(); var I = System.Globalization.CultureInfo.InvariantCulture;
            foreach (var ligne in Table.Split('\n'))
            {
                var c = ligne.Trim().Split(';'); if (c.Length < 6) continue;
                foreach (var t in c[2] == "" ? new[] { "" } : c[2].Split(','))
                {
                    var r = new RegleArchi { categorie = c[0], famille = c[1], taille = t, accords = c[3].Split(',').Select(x => double.Parse(x, I)).ToArray(), standing = int.Parse(c[4]), frequence = double.Parse(c[5], I) };
                    r.nom = c[0] is "bandeau" or "corniche" || c[1] == "aucun" ? c[0] + "_" + c[1] : Modele(c[0], c[1], t); l.Add(r);
                }
            }
            return l;
        }
    }
}
