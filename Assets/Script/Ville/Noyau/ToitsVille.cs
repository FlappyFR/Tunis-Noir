using System;
using System.Collections.Generic;
using System.Linq;

namespace TunisNoir.Ville
{
    /// <summary>
    /// Les terrasses où l'on vit, et ce qui s'accroche aux façades (docs/BATIMENTS.md, parties 7 et 9).
    /// Chaque objet a une place qui se justifie, et ne tombe jamais sur un autre ni trop près du bord.
    /// </summary>
    public class ToitsVille
    {
        /// <summary>Les deux seules directions possibles pour une parabole : azimut, puis inclinaison.</summary>
        public const double AzimutA = 207, InclinaisonA = 44, AzimutB = 175, InclinaisonB = 47;
        private readonly CoherenceVille ville; public ToitsVille(CoherenceVille ville) { this.ville = ville; }
        /// <summary>Rayon d'encombrement de chaque pièce posée au sol du toit.</summary>
        private static readonly Dictionary<string, double> Rayon = new Dictionary<string, double> { ["ROOF_StairRoom_A"] = 2.2, ["ROOF_StairRoom_B"] = 2.4, ["ROOF_Extension_Room"] = 2.8, ["ROOF_Extension_Unfinished"] = 2.7, ["ROOF_Pergola_Wood"] = 2.3, ["ROOF_WaterTank_Horizontal"] = 0.95, ["ROOF_WaterTank_Vertical"] = 0.65, ["ROOF_WaterTank_Pair"] = 0.9, ["ROOF_SolarWaterHeater"] = 1.2, ["ROOF_TV_Antenna"] = 0.5, ["ROOF_Dish_Stand"] = 0.55, ["ROOF_Clothesline"] = 1.5, ["ROOF_RebarStub"] = 0.2, ["ROOF_RoofHVAC"] = 0.7, ["ROOF_VentStack_Masonry"] = 0.55, ["ROOF_Skylight_Dome"] = 0.8, ["ROOF_PV_Panels"] = 1.3, ["ROOF_RoofHatch"] = 0.8 };

        public void Poser(FicheBatiment f)
        {
            if (f.type is TypeBatiment.Reserve) return; var d = ville.De(f); var p = ville.parcelles[f.id];
            if (f.type is not (TypeBatiment.Abri or TypeBatiment.Annexe or TypeBatiment.Ruine)) Toit(f, p, d); Facade(f, p, d);
        }

        private class Terrasse { public List<P2> contour; public List<List<P2>> trous = new List<List<P2>>(); public double y; public List<(P2 p, double r)> pris = new List<(P2, double)>(); public double aire; }
        private void Toit(FicheBatiment f, Parcelle p, Des d)
        {
            int n = f.niveaux.Count; var haut = f.niveaux[n - 1]; var l = new List<Terrasse> { new Terrasse { contour = haut.contour ?? f.contour, y = f.Haut } }; if (haut.contour == null) l[0].trous = f.cours; l[0].aire = Geo.Aire(l[0].contour) - l[0].trous.Sum(Geo.Aire);
            if (haut.contour != null) { var basse = new Terrasse { contour = f.contour, y = haut.bas, aire = Geo.Aire(f.contour) - Geo.Aire(haut.contour) }; basse.trous.AddRange(f.cours); basse.trous.Add(haut.contour); if (basse.aire > 6) l.Add(basse); }
            var t0 = l[0]; bool etapes = f.style == StyleArchi.Etapes, populaire = f.standing < 48; int foyers = Math.Max(1, f.foyers.Count);
            if (f.type == TypeBatiment.Atelier) { if (d.Chance("toit/event", 0.5)) Mettre(f, l, "ROOF_VentStack_Masonry", "event", d, 0, 1); return; }
            // Cage d'escalier : toujours, à partir de 2 niveaux
            if (n >= 2) { bool cage = t0.aire > 45 && Mettre(f, l, d.Chance("toit/cage", 0.5) ? "ROOF_StairRoom_A" : "ROOF_StairRoom_B", "cage", d, 0, 1, true); if (!cage) cage = Mettre(f, l, "ROOF_StairRoom_A", "cage", d, 1, 1, true); if (!cage) Mettre(f, l, "ROOF_RoofHatch", "trappe", d, 0, 1, true); }
            if (t0.aire > 70 && d.Chance("toit/piece", 0.25)) Mettre(f, l, etapes ? "ROOF_Extension_Unfinished" : "ROOF_Extension_Room", "piece ajoutee", d, 0, 1, true);
            if (d.Chance("toit/linge", populaire ? 0.85 : 0.6)) { Mettre(f, l, "ROOF_Clothesline", "linge", d, 0, 1); if (foyers > 3) Mettre(f, l, "ROOF_Clothesline", "linge", d, 0, 2); }
            if (d.Chance("toit/citerne", 0.45)) Mettre(f, l, d.Parmi("toit/citerne/modele", "ROOF_WaterTank_Horizontal", "ROOF_WaterTank_Vertical", "ROOF_WaterTank_Pair"), "citerne", d, 0, 1);
            if (d.Chance("toit/solaire", f.style == StyleArchi.Recent ? 0.3 : 0.15)) Mettre(f, l, "ROOF_SolarWaterHeater", "solaire", d, 0, 1, false, 180);
            if (f.style == StyleArchi.Recent && d.Chance("toit/panneaux", 0.15)) Mettre(f, l, "ROOF_PV_Panels", "panneaux", d, 0, 1, false, 180);
            if (d.Chance("toit/antenne", 0.4)) Mettre(f, l, "ROOF_TV_Antenna", "antenne", d, 0, 1);
            if (f.type is TypeBatiment.Hotel || f.metier.Contains("restaurant") && d.Chance("toit/clim", 0.4)) Mettre(f, l, "ROOF_RoofHVAC", "climatisation", d, 0, 1);
            if (f.annee < 1975 && d.Chance("toit/conduit", 0.35)) Mettre(f, l, "ROOF_VentStack_Masonry", "conduit", d, 0, 1);
            if (f.standing > 65 && t0.aire > 60 && d.Chance("toit/pergola", 0.2)) Mettre(f, l, "ROOF_Pergola_Wood", "pergola", d, 0, 1);
            // Une parabole par foyer environ. Toutes regardent au même endroit.
            if (d.Chance("toit/paraboles", 0.7)) for (int i = 0; i < Math.Min(foyers, 6); i++) { bool a = d.Chance("toit/satellite", 0.72); Mettre(f, l, "ROOF_Dish_Stand", a ? "parabole A" : "parabole B", d, 0, i + 1, false, (a ? AzimutA : AzimutB) + 2 * d.Cloche("toit/parabole/" + i)); }
            if (d.Chance("toit/mobilier", 0.3)) f.poses.Add(Libre(l, "vie:mobilier", 0.9, d, "mobilier", null)); if (d.Chance("toit/perdu", 0.2)) f.poses.Add(Libre(l, "vie:" + d.Parmi("toit/perdu/quoi", "ballon", "velo", "poupee"), 0.4, d, "perdu", null)); if (d.Chance("toit/elevage", 0.08)) f.poses.Add(Libre(l, "vie:" + d.Parmi("toit/elevage/quoi", "poulailler", "pigeonnier", "jardin en bidons"), 1, d, "elevage", null));
            f.poses.RemoveAll(x => x == null);
            // Les fers en attente : aux coins, sur les maisons qui espèrent encore un étage
            if (etapes && d.Chance("toit/fers", 0.7)) { var c = Decoupe.De(Decoupe.Gonfler(new Clipper2Lib.Paths64 { Decoupe.Vers(t0.contour) }, -0.42)).FirstOrDefault(); if (c != null) for (int i = 0; i < c.Count && i < 8; i++) { P2 a = c[(i + c.Count - 1) % c.Count], b = c[i], e = c[(i + 1) % c.Count]; if (P2.Croix((b - a).Unite, (e - b).Unite) > 0.5 && t0.pris.All(q => P2.Distance(q.p, b) > q.r + 0.1)) f.poses.Add(new Pose { piece = "ROOF_RebarStub", x = b.x, z = b.z, y = t0.y, angle = 0, role = "fers" }); } }
        }
        private static double AngleMur(List<P2> c, P2 p) { double m = double.MaxValue, a = 0; for (int i = 0; i < c.Count; i++) { P2 u = c[i], v = c[(i + 1) % c.Count]; double e = Geo.Ecart(u, v, p); if (e < m) { m = e; P2 d = (v - u).Unite.Droite; a = Math.Atan2(d.x, d.z) * 180 / Math.PI; } } return a; }
        private static bool Mettre(FicheBatiment f, List<Terrasse> l, string piece, string role, Des d, int terrasse, int numero, bool gros = false, double angle = double.NaN) { var q = Libre(l, piece, Rayon[piece], d, role + numero, terrasse, gros); if (q == null) return false; q.angle = Math.Round(double.IsNaN(angle) ? q.angle : (angle % 360 + 360) % 360, 2); q.role = role; f.poses.Add(q); return true; }
        private static Pose Libre(List<Terrasse> l, string piece, double r, Des d, string cle, int? terrasse, bool gros = false)
        {
            for (int k = 0; k < l.Count; k++)
            {
                var t = l[((terrasse ?? (d.Chance("toit/ou/" + cle, 0.6) ? 0 : 1)) + k) % l.Count]; if (terrasse == 1 && l.Count < 2) return null; Geo.Boite(t.contour, out var a, out var b); Pose mieux = null; double score = double.MaxValue;
                for (int i = 0; i < 40; i++)
                {
                    P2 q = new P2(d.Entre($"toit/x/{cle}{i}", a.x, b.x), d.Entre($"toit/z/{cle}{i}", a.z, b.z)); if (!Geo.Dedans(t.contour, q)) continue; double bord = Geo.AuContour(t.contour, q); if (bord < r + (gros ? 0.35 : 0.45)) continue;
                    if (t.trous.Any(h => Geo.Dedans(h, q) || Geo.AuContour(h, q) < r + 0.45) || t.pris.Any(x => P2.Distance(x.p, q) < x.r + r + 0.15)) continue;
                    // Les objets se rangent près des bords : le milieu reste libre pour marcher
                    double s = bord - r; if (s < score) { score = s; mieux = new Pose { piece = piece, x = Math.Round(q.x, 2), z = Math.Round(q.z, 2), y = Math.Round(t.y, 3), angle = Math.Round((AngleMur(t.contour, q) + 180 + 360) % 360, 1), role = cle }; }
                }
                if (mieux != null) { t.pris.Add((new P2(mieux.x, mieux.z), r)); return mieux; }
                if (terrasse == 1) return null;
            }
            return null;
        }

        /// <summary>Climatiseurs, compteurs, numéro, lampe, boîte aux lettres, auvents : chacun a une raison d'être là.</summary>
        private void Facade(FicheBatiment f, Parcelle p, Des d)
        {
            var murs = p.murs; Pose Sur(Mur m, double s, double y, string piece, string role, double dehors = 0) { P2 q = m.En(s) + m.Dehors * dehors; return new Pose { piece = piece, x = Math.Round(q.x, 3), z = Math.Round(q.z, 3), y = Math.Round(y, 3), angle = Math.Round((Math.Atan2(m.Dehors.x, m.Dehors.z) * 180 / Math.PI + 360) % 360, 2), role = role }; }
            bool Libre(int mur, int niveau, double s0, double s1, double y0, double y1) { foreach (var o in f.ouvertures) if (o.mur == mur && o.niveau == niveau) { double large = o.volet.EndsWith("Open") && !o.volet.StartsWith("Roller") ? o.Largeur : o.Largeur * 0.5; if (s1 > o.s - large - 0.12 && s0 < o.s + large + 0.12 && y1 > o.appui - 0.1 && y0 < o.appui + o.Hauteur + 0.15) return false; } return true; }
            var porte = f.ouvertures.Where(o => o.niveau == 0 && o.piece == "hall" && o.Porte).OrderBy(o => o.s).FirstOrDefault();
            if (porte != null && f.niveaux[0].contour == null)
            {
                var m = murs[porte.mur]; double droite = porte.s + porte.Largeur * 0.5 + 0.35, gauche = porte.s - porte.Largeur * 0.5 - 0.35; bool dr = droite < m.Longueur - 0.4 && Libre(porte.mur, 0, droite - 0.15, droite + 0.15, 1, 2.2), ga = gauche > 0.4 && Libre(porte.mur, 0, gauche - 0.15, gauche + 0.15, 1, 2.2); double s = dr ? droite : gauche;
                if (dr || ga)
                {
                    f.poses.Add(Sur(m, s, 1.75, "DET_HouseNumber_Plate", "numero")); if (f.foyers.Count > 1) f.poses.Add(Sur(m, s, 1.3, "DET_Intercom_Panel", "sonnettes"));
                    if (dr && ga) { if (d.Chance("facade/compteur", 0.7) && Libre(porte.mur, 0, gauche - 0.55, gauche, 0.5, 1.7) && gauche > 0.8) f.poses.Add(Sur(m, gauche - 0.2, 1.0, "DET_ElectricMeterBox", "compteur")); else if (d.Chance("facade/boite", 0.5)) f.poses.Add(Sur(m, gauche, 1.2, "DET_Mailbox", "boite aux lettres")); }
                }
                if (d.Chance("facade/lampe", 0.55)) f.poses.Add(Sur(m, porte.s, Math.Min(porte.Hauteur + 0.45, f.niveaux[0].hauteur - 0.35), f.style is StyleArchi.Italien or StyleArchi.ArtDeco ? "DET_WallLight_Lantern" : "DET_WallLight_Bar", "lampe"));
                else if (porte.entour == "" && porte.Hauteur + 0.4 < f.niveaux[0].hauteur && d.Chance("facade/auvent", 0.4)) f.poses.Add(Sur(m, porte.s, porte.Hauteur + 0.15, d.Parmi("facade/auvent/modele", "DET_Awning_Concrete", "DET_Awning_Concrete", "DET_Awning_Tiled"), "auvent"));
            }
            // Un climatiseur à côté d'une fenêtre de chambre ou de séjour, jamais dans le vide
            double clim = f.style == StyleArchi.Recent ? 0.35 : f.standing > 55 ? 0.26 : 0.16; if (f.type is TypeBatiment.Ruine or TypeBatiment.Abri or TypeBatiment.Annexe or TypeBatiment.Atelier) clim = 0;
            foreach (var o in f.ouvertures.Where(o => o.logement >= 0 && (o.niveau > 0 || o.appui >= 0.9) && o.piece is "chambre" or "sejour").ToList())
            {
                var niv = f.niveaux[o.niveau]; string cle = $"m{o.mur}e{o.niveau}s{(int)(o.s * 10)}"; if (niv.contour != null || !d.Chance("facade/clim/" + cle, clim)) continue; var m = murs[o.mur]; double large = o.volet.EndsWith("Open") && !o.volet.StartsWith("Roller") ? o.Largeur : o.Largeur * 0.5;
                foreach (double s in new[] { o.s + large + 0.6, o.s - large - 0.6 }) { if (s < 0.6 || s > m.Longueur - 0.6 || !Libre(o.mur, o.niveau, s - 0.42, s + 0.42, 1.35, 2.15) || !m.pans.Any(n => n.genre != GenreMur.Mitoyen && s > n.s0 + 0.5 && s < n.s1 - 0.5 && n.vide > 1.2) || f.balcons.Any(b => b.mur == o.mur && b.niveau == o.niveau && s + 0.5 > b.s0 && s - 0.5 < b.s1)) continue; double y = niv.bas + (o.niveau == 0 ? 2.3 : 1.55); if (f.poses.Any(q => q.piece.StartsWith("DET_AC") && Math.Abs(q.y - y) < 0.9 && P2.Distance(new P2(q.x, q.z), m.En(s)) < 1)) continue; if (o.niveau == 0 && niv.hauteur < 3.05) continue; f.poses.Add(Sur(m, s, y, d.Chance("facade/clim/grand" + cle, 0.25) ? "DET_AC_Split_Large" : "DET_AC_Split_Small", "climatiseur")); break; }
            }
            // Une parabole de façade, quand il n'y en a pas sur le toit
            if (!f.poses.Any(q => q.role.StartsWith("parabole")) && f.niveaux.Count >= 2 && d.Chance("facade/parabole", 0.45)) { bool a = d.Chance("toit/satellite", 0.72); double az = a ? AzimutA : AzimutB; P2 vise = new P2(Math.Sin(az * Math.PI / 180), Math.Cos(az * Math.PI / 180)); foreach (var m in murs.Where(m => !m.cour && m.Longueur > 2 && P2.Produit(m.Dehors, vise) > 0.35).OrderByDescending(m => P2.Produit(m.Dehors, vise)).ThenBy(m => m.index)) { var pan = m.pans.FirstOrDefault(n => n.genre != GenreMur.Mitoyen && n.vide > 2 && n.Longueur > 2); if (pan == null) continue; double s = pan.s0 + 0.7; int e = f.niveaux.Count - 1; if (f.niveaux[e].contour != null) e--; if (!Libre(m.index, e, s - 0.5, s + 0.5, 1.8, 2.8)) continue; var q = Sur(m, s, f.niveaux[e].bas + 2.1, "DET_Dish_Wall_Small", a ? "parabole A" : "parabole B"); q.angle = Math.Round(az + 2 * d.Cloche("toit/parabole/0"), 2); f.poses.Add(q); break; } }
            // Les balcons servent : 85 % ont quelque chose dessus
            foreach (var b in f.balcons.Where(b => b.profondeur > 0 && !b.ferme)) { string cle = $"m{b.mur}e{b.niveau}s{(int)(b.s0 * 10)}"; if (d.Chance("balcon/vie/" + cle, 0.85)) b.contenu = d.Parmi("balcon/quoi/" + cle, "plantes", "linge", "chaises", "gaz", "linge", "plantes", "velo", "tapis"); }
            if (f.metier.Contains("restaurant") || f.metier is "café" or "casse-croûte") f.notes.Add("terrasse possible : laisser 1,2 m de passage");
        }
    }

    /// <summary>Tout décider, pour toute la ville, dans un ordre fixe (docs/BATIMENTS.md, partie 3).</summary>
    public static class Decideur
    {
        public static CoherenceVille Tout(PlanVille plan, IEnumerable<QuartierArchi> quartiers, IEnumerable<RegleArchi> regles, IEnumerable<Correction> corrections = null, Dictionary<long, SortedDictionary<string, int>> relances = null, IEnumerable<CommerceReel> commerces = null)
        {
            var ville = new CoherenceVille(plan, quartiers, corrections, relances, commerces); var pieces = new ChoixPieces(regles); var g = new GrammaireFacade(ville, pieces); var b = new BiographieBatiment(ville, pieces); var t = new ToitsVille(ville);
            foreach (var f in ville.fiches) { g.Construire(f); Coins(ville, f); b.Raconter(f); t.Poser(f); }
            Adresses(ville); ControlesVille.Corriger(ville); Usages.Decider(ville); return ville;
        }
        private static void Coins(CoherenceVille v, FicheBatiment f)
        {
            if (f.angle == "") return; var murs = v.parcelles[f.id].murs; int n = f.contour.Count; bool Libre(int i, double s) => murs[i].pans.Any(p => s >= p.s0 - 0.01 && s <= p.s1 + 0.01 && p.genre != GenreMur.Mitoyen);
            for (int i = 0; i < n; i++) { int j = (i + n - 1) % n; P2 u = (f.contour[(i + 1) % n] - f.contour[i]).Unite, w = (f.contour[i] - f.contour[j]).Unite; if (P2.Croix(w, u) > 0.9 && Libre(i, 0.4) && Libre(j, murs[j].Longueur - 0.4) && murs[i].Longueur > 1.2 && murs[j].Longueur > 1.2) f.coins.Add(i); }
        }
        /// <summary>Un numéro par porte, impairs d'un côté, pairs de l'autre, dans le sens de la rue.</summary>
        private static void Adresses(CoherenceVille v)
        {
            foreach (var g in v.fiches.Where(f => f.rue != "" && v.parcelles[f.id].rue != null).GroupBy(f => f.rue))
            {
                P2 a = new P2(0, 0), b = a; double loin = -1; var pts = v.plan.voies.Where(x => x.nom == g.Key).SelectMany(x => new[] { x.ligne[0], x.ligne[x.ligne.Count - 1] }).ToList(); foreach (var p in pts) foreach (var q in pts) { double d = P2.Distance(p, q); if (d > loin + 1e-6) { loin = d; a = p; b = q; } }
                if (a.x + a.z > b.x + b.z) { var t = a; a = b; b = t; } P2 u = (b - a).Unite; int impair = 1, pair = 2;
                foreach (var f in g.OrderBy(f => P2.Produit(v.plan.Batiment(f.id).Centre - a, u)).ThenBy(f => f.id)) { P2 c = v.plan.Batiment(f.id).Centre; double m = double.MaxValue; bool gauche = false; foreach (var l in v.plan.voies.Where(x => x.nom == g.Key)) for (int i = 1; i < l.ligne.Count; i++) { double e = Geo.Ecart(l.ligne[i - 1], l.ligne[i], c); if (e < m) { m = e; P2 d = l.ligne[i] - l.ligne[i - 1]; if (P2.Produit(d, u) < 0) d = d * -1; gauche = P2.Croix(d, c - l.ligne[i - 1]) > 0; } } if (gauche) { f.numero = impair; impair += 2; } else { f.numero = pair; pair += 2; } }
            }
        }
    }

    /// <summary>Les contrôles de la partie « Tests » de docs/BATIMENTS.md, sur les fiches seules. Un défaut relance seulement la décision fautive.</summary>
    public static class ControlesVille
    {
        public static string Porte(FicheBatiment f) { var o = f.ouvertures.FirstOrDefault(x => x.niveau == 0 && x.piece == "hall" && x.Porte); return o == null ? "" : o.cadre + "|" + o.taille + "|" + o.teinte + "|" + o.entour; }
        public static string Facade(FicheBatiment f) => $"{f.niveaux.Count}|{f.niveaux[0].teinte}|{f.familleFenetre}|{f.familleGarde}|{f.familleVolet}|{f.menuiserie}|" + string.Join(",", f.ouvertures.Where(o => o.mur == f.murPrincipal).Select(o => o.taille + o.niveau));

        public static void Corriger(CoherenceVille v)
        {
            var place = v.fiches.ToDictionary(f => f.id, f => v.plan.Batiment(f.id).Centre); var g = new Grille<FicheBatiment>(40); foreach (var f in v.fiches) g.Poser(place[f.id], place[f.id], f);
            foreach (var f in v.fiches)
            {
                string porte = Porte(f); if (porte != "") for (int essai = 1; essai <= 10; essai++)
                    {
                        var six = g.Autour(place[f.id], 80).Where(o => o != f && Porte(o) != "").OrderBy(o => P2.Distance(place[o.id], place[f.id])).ThenBy(o => o.id).Take(6); if (six.All(o => Porte(o) != Porte(f))) break;
                        var o1 = f.ouvertures.First(x => x.niveau == 0 && x.piece == "hall" && x.Porte); int m = HasardStable.Entier(f.id, "porte/teinte#" + essai, 0, Palette.Menuiseries.Length - 2); if (Palette.Menuiseries[m].famille == "rouille") m = 0; o1.teinte = m;
                    }
                for (int essai = 1; essai <= 10; essai++)
                {
                    var pres = g.Autour(place[f.id], 60).Where(o => o.id < f.id && P2.Distance(place[o.id], place[f.id]) < 60 && Facade(o) == Facade(f)).ToList(); if (pres.Count == 0 || f.type == TypeBatiment.Reserve || f.ouvertures.Count == 0) break;
                    var l = Palette.De(Palette.Menuiseries, Palette.Menuiseries[f.menuiserie].famille); int t = l[HasardStable.Entier(f.id, "menuiserie#" + essai, 0, l.Count - 1)]; foreach (var o in f.ouvertures) if (o.teinte == f.menuiserie) o.teinte = t; f.menuiserie = t;
                }
            }
        }

        public static List<string> Verifier(CoherenceVille v)
        {
            var r = new List<string>(); void Dire(FicheBatiment f, string s) => r.Add($"{f.id} ({f.type}) : {s}");
            foreach (var f in v.fiches)
            {
                var b = v.plan.Batiment(f.id); var p = v.parcelles[f.id]; if (b.niveauxReels > 0 && !v.corrections.ContainsKey(f.id) && f.type is not (TypeBatiment.Reserve or TypeBatiment.Atelier or TypeBatiment.Abri or TypeBatiment.Annexe) && f.niveaux.Count != b.niveauxReels) Dire(f, $"hauteur réelle modifiée : {b.niveauxReels} -> {f.niveaux.Count}");
                if (f.type == TypeBatiment.Reserve) { if (f.ouvertures.Count > 0) Dire(f, "un lieu réservé a été généré"); continue; }
                if (!f.notes.Any(x => x.Contains("local fermé") || x.Contains("pas de porte possible")) && !f.ouvertures.Any(o => o.niveau == 0 && (o.Porte || o.Commerce || o.Vehicule || o.PorteFenetre))) Dire(f, "aucune porte");
                for (int e = 0; e < f.niveaux.Count; e++)
                {
                    var murs = GrammaireFacade.MursDuNiveau(f, p, e); foreach (var o in f.ouvertures.Where(o => o.niveau == e))
                    {
                        var m = murs[o.mur]; double s0 = o.s - o.Largeur * 0.5, s1 = o.s + o.Largeur * 0.5; if (s0 < 0.2 || s1 > m.Longueur - 0.2) Dire(f, $"ouverture coupée par un angle, étage {e}"); if (o.appui + o.Hauteur > f.niveaux[e].hauteur - 0.2) Dire(f, $"ouverture coupée par un plancher, étage {e}");
                        foreach (var n in m.pans) if (n.genre == GenreMur.Mitoyen && s1 > n.s0 + 0.01 && s0 < n.s1 - 0.01 && !(v.parId.TryGetValue(n.voisin, out var w) && f.niveaux[e].bas + o.appui > w.HautTotal)) Dire(f, $"fenêtre sur un mur mitoyen, étage {e}");
                        foreach (var q in f.ouvertures) if (q != o && q.mur == o.mur && q.niveau == e && Math.Abs(q.s - o.s) < (q.Largeur + o.Largeur) * 0.5) Dire(f, $"deux ouvertures l'une sur l'autre, étage {e}");
                    }
                }
                foreach (var q in f.balcons) { if (!f.ouvertures.Any(o => o.PorteFenetre && o.niveau == q.niveau && o.mur == q.mur && o.s > q.s0 && o.s < q.s1)) Dire(f, "balcon sans porte-fenêtre"); if (q.profondeur > 0) { var pan = GrammaireFacade.MursDuNiveau(f, p, q.niveau)[q.mur].pans.FirstOrDefault(n => (q.s0 + q.s1) * 0.5 > n.s0 && (q.s0 + q.s1) * 0.5 < n.s1); if (pan?.rue != null && f.niveaux[q.niveau].bas - 0.25 < 4.5 && q.profondeur > pan.distanceRue + 0.01) Dire(f, "balcon au-dessus de la route à moins de 4,5 m"); if (f.niveaux[q.niveau].bas - 0.25 < 2.5) Dire(f, "balcon trop bas"); } }
                foreach (var q in f.poses.Where(q => q.role.StartsWith("parabole"))) if (Math.Abs(q.angle - 207) > 2.01 && Math.Abs(q.angle - 175) > 2.01) Dire(f, "parabole au hasard");
                if (!f.niveauxReels && !v.exceptions.Contains(f.id)) foreach (long x in v.voisins[f.id]) { var o = v.parId[x]; if (!CoherenceVille.Petit(o) && !CoherenceVille.Petit(f) && f.niveaux.Count > v.NombreDeNiveaux(x) + v.EcartMax(f, o)) Dire(f, $"écart de hauteur avec {x}"); }
                if (f.bizarreries.Count > 1) Dire(f, "deux bizarreries"); if (f.type is not (TypeBatiment.Abri or TypeBatiment.Annexe) && (f.histoire.Count < 2 || f.histoire.Count > 7)) Dire(f, $"{f.histoire.Count} événements");
            }
            var place = v.fiches.ToDictionary(f => f.id, f => v.plan.Batiment(f.id).Centre); var g = new Grille<FicheBatiment>(40); foreach (var f in v.fiches) g.Poser(place[f.id], place[f.id], f);
            foreach (var f in v.fiches) { if (Porte(f) != "" && g.Autour(place[f.id], 80).Where(o => o != f && Porte(o) != "").OrderBy(o => P2.Distance(place[o.id], place[f.id])).Take(6).Any(o => Porte(o) == Porte(f))) Dire(f, "même porte parmi les 6 plus proches"); if (f.ouvertures.Count > 0 && f.type != TypeBatiment.Annexe && g.Autour(place[f.id], 60).Any(o => o.id < f.id && P2.Distance(place[o.id], place[f.id]) < 60 && Facade(o) == Facade(f))) Dire(f, "façade identique à moins de 60 m"); }
            return r;
        }
    }
}
