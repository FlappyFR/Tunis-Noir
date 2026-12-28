using System;
using System.Collections.Generic;
using System.Linq;

namespace TunisNoir.Ville
{
    /// <summary>
    /// Des volumes aux ouvertures (docs/BATIMENTS.md, parties 7, 8 et 9) : hauteurs, retraits, travées, portes, fenêtres, balcons.
    /// Ne connaît ni les maillages ni la scène : on peut essayer toute la ville en chiffres.
    /// </summary>
    public class GrammaireFacade
    {
        public const double MargeAngle = 0.6, LargeurMin = 2.4, LargeurMax = 4.2;
        private readonly CoherenceVille ville; private readonly ChoixPieces pieces;
        public GrammaireFacade(CoherenceVille ville, ChoixPieces pieces) { this.ville = ville; this.pieces = pieces; }

        /// <summary>Le nombre de travées d'une façade, leur largeur, et la marge à chaque bout.</summary>
        public static int Travees(double longueur, double cible, out double largeur, out double marge, double min = LargeurMin)
        {
            marge = MargeAngle; double utile = longueur - 2 * marge; largeur = 0; if (utile < min) return 0;
            int n = Math.Max(1, (int)Math.Round(utile / cible)); while (n > 1 && utile / n < min) n--; while (utile / n > LargeurMax && utile / (n + 1) >= min) n++;
            largeur = utile / n; if (largeur > LargeurMax) { largeur = LargeurMax; marge = (longueur - n * largeur) * 0.5; }
            return n;
        }
        public static double Cible(StyleArchi s) => s == StyleArchi.Italien ? 3.0 : s == StyleArchi.ArtDeco ? 3.3 : s == StyleArchi.Moderne ? 3.4 : s == StyleArchi.Recent ? 3.6 : 3.2;

        /// <summary>Hauteurs d'étage : tableau de la partie 7.</summary>
        public static (double commerce, double rdc, double etage, double muret) Hauteurs(StyleArchi s) => s switch { StyleArchi.Italien => (4.5, 4, 3.8, 0.9), StyleArchi.Ruine => (4.5, 4, 3.8, 0.9), StyleArchi.ArtDeco => (4.5, 4, 3.8, 0.9), StyleArchi.Etapes => (3.8, 3.1, 3.1, 1), StyleArchi.Moderne => (4, 3.2, 3.2, 1), _ => (4.2, 3.2, 3, 1.1) };

        public void Construire(FicheBatiment f)
        {
            var p = ville.parcelles[f.id]; var d = ville.De(f); var g = ville.De(f, true); f.epaisseur = f.style is StyleArchi.Italien or StyleArchi.ArtDeco or StyleArchi.Ruine ? 0.4 : 0.25;
            if (p.principal != null) f.murPrincipal = p.principal.mur;
            Commerce(f, p, d); Volumes(f, p, d, g);
            if (f.type is TypeBatiment.Reserve) return;
            Ouvertures(f, p, d, g);
            Balcons(f, p, d, g);
            Familles(f, p, d, g);
            Logements(f, p, d);
        }

        // ----- Commerce au rez-de-chaussée -----
        private static readonly string[] Metiers = { "café", "restaurant de poisson", "casse-croûte", "épicerie", "boulangerie", "pâtisserie", "pharmacie", "coiffeur", "barbier", "téléphonie", "quincaillerie", "vêtements", "boucherie", "légumes", "poissonnerie", "garage", "laverie", "tabac", "banque", "agence immobilière", "bureau", "salle de sport", "dépôt" };
        private static readonly double[] PoidsMetiers = { 9, 7, 6, 5, 4, 4, 3, 4, 4, 4, 3, 4, 3, 4, 3, 2, 2, 3, 1, 2, 3, 1, 2 };
        private readonly Grille<(P2 p, string metier, long id)> metiers = new Grille<(P2, string, long)>(60);
        private void Commerce(FicheBatiment f, Parcelle p, Des d)
        {
            if (p.principal == null || f.type is TypeBatiment.Reserve or TypeBatiment.Abri or TypeBatiment.Annexe or TypeBatiment.Ruine or TypeBatiment.Public or TypeBatiment.Atelier or TypeBatiment.Villa or TypeBatiment.MaisonPatio && f.destination == "logement") return;
            string dit = f.destination switch { "café" => "café", "restaurant" => "restaurant de poisson", "banque" => "banque", "poste" => "bureau", "bureau" => "bureau", "marché" => "légumes", "commerce" => "?", _ => "" };
            if (f.type == TypeBatiment.Hotel) { f.metier = "hôtel"; return; }
            if (dit == "" && !(p.principal.Longueur >= 4 && d.Chance("commerce", ville.PartDeCommerces(f) * (f.type == TypeBatiment.LogementCollectif ? 0.4 : 1)))) return;
            if (p.principal.Longueur < 3.4) return;
            P2 c = p.bat.Centre; var pres = metiers.Autour(c, 160).Distinct().ToList(); var colles = new HashSet<string>(pres.Where(x => ville.voisins[f.id].Contains(x.id)).Select(x => x.metier));
            if (dit is "" or "?")
            {
                var w = PoidsMetiers.Select((q, i) => { string m = Metiers[i]; if (colles.Contains(m)) return m is "restaurant de poisson" or "garage" or "café" ? q * 1.5 : 0; int n = pres.Count(x => x.metier == m && P2.Distance(x.p, c) < 60); if (m == "épicerie") return pres.Any(x => x.metier == m && P2.Distance(x.p, c) < 150) ? 0.2 : 30; if (m is "restaurant de poisson" or "café") return q; return q / (1 + 2 * n); }).ToList();
                dit = Metiers[d.Choix("metier", w)];
            }
            f.metier = dit; if (f.destination == "logement") f.destination = "logement et commerce"; metiers.Poser(c, c, (c, dit, f.id)); f.rideauBaisse = f.lieu == "" && d.Chance("rideau", 0.12);
        }

        // ----- Volumes -----
        private void Volumes(FicheBatiment f, Parcelle p, Des d, Des g)
        {
            int n = ville.NombreDeNiveaux(f.id); var h = Hauteurs(f.style); double decale = g.Chance("aligne", 0.7) ? 0 : 0.3 * g.Cloche("aligne/ecart"); int teinte = ville.teinte[f.id];
            string enduit = f.style switch { StyleArchi.Italien or StyleArchi.Ruine => g.Parmi("enduit", "chaux", "chaux", "lisse"), StyleArchi.ArtDeco => g.Parmi("enduit", "lisse", "taloche", "projete"), StyleArchi.Moderne => g.Parmi("enduit", "projete", "taloche", "lisse"), StyleArchi.Etapes => g.Parmi("enduit", "taloche", "projete", "taloche"), _ => g.Parmi("enduit", "lisse", "lisse", "taloche") };
            if (f.type is TypeBatiment.Atelier) { f.niveaux.Add(new NiveauBati { bas = 0, hauteur = g.Entre("hauteur", 4.5, plan(f) > 1500 ? 8 : 6), teinte = teinte, enduit = "taloche" }); f.muretHauteur = 0.35; f.muret = "Low"; f.toit = "tole"; return; }
            if (f.type is TypeBatiment.Abri or TypeBatiment.Annexe) { f.niveaux.Add(new NiveauBati { bas = 0, hauteur = d.Entre("hauteur", 2.5, 2.9), teinte = teinte, enduit = "taloche" }); f.muretHauteur = 0.12; f.muret = "Low"; f.epaisseur = 0.2; return; }
            if (f.type is TypeBatiment.Reserve) { double t = 4; for (int i = 0; i < Math.Max(n, f.lieu == "lieu de culte" || f.lieu == "historique" ? 2 : 1); i++) f.niveaux.Add(new NiveauBati { bas = i * t, hauteur = t, teinte = Palette.De(Palette.Murs, "gris")[3], enduit = "lisse" }); f.muretHauteur = 0; return; }
            double y = 0; for (int i = 0; i < n; i++) { double e = (i == 0 ? f.metier != "" ? h.commerce : h.rdc : h.etage) + (i == 0 ? decale : 0); f.niveaux.Add(new NiveauBati { bas = y, hauteur = Math.Round(e, 2), teinte = teinte, enduit = enduit }); y += Math.Round(e, 2); }
            f.muretHauteur = h.muret;
            if (f.hauteurReelle > 3) { double voulu = f.hauteurReelle - f.muretHauteur, k = voulu / y; if (k > 0.6 && k < 1.7) { y = 0; foreach (var v in f.niveaux) { v.hauteur *= k; v.bas = y; y += v.hauteur; } f.notes.Add("hauteur réelle connue : répartie entre les étages"); } }

            // Dernier niveau en retrait, ou étage ajouté sur une partie seulement
            if (n < 2 || p.principal == null) return; var bat = p.bat; var haut = f.niveaux[n - 1];
            if (f.style is StyleArchi.Recent or StyleArchi.Moderne && n >= 3 && g.Chance("retrait", f.style == StyleArchi.Recent ? 0.45 : 0.15)) { var c = Reculer(bat.contour, p, g.Entre("retrait/profondeur", 1.5, 3)); if (c != null) { haut.contour = c; haut.epoque = "retrait"; } }
            else if (f.style == StyleArchi.Etapes && g.Chance("partiel", 0.35) || f.type is TypeBatiment.Villa or TypeBatiment.MaisonPatio && n == 2 && g.Chance("partiel", 0.5)) { var c = Couper(bat.contour, p, d.Chance("partiel/cote", 0.5), d.Entre("partiel/part", 0.4, 0.65)); if (c != null) { haut.contour = c; haut.epoque = "partiel"; } }
        }
        private double plan(FicheBatiment f) => ville.plan.Batiment(f.id).Aire;
        /// <summary>Le contour moins une bande le long de la façade principale.</summary>
        private static List<P2> Reculer(List<P2> contour, Parcelle p, double profondeur)
        {
            var bandes = new Clipper2Lib.Paths64(); foreach (var m in p.murs) if (!m.cour && m.pans.Any(x => x.genre == GenreMur.Principale)) { P2 d = m.Dehors, a = m.a - m.Sens * 3, b = m.b + m.Sens * 3; bandes.Add(Decoupe.Vers(new List<P2> { a + d * 3, b + d * 3, b - d * profondeur, a - d * profondeur })); }
            return Garder(Decoupe.Moins(new Clipper2Lib.Paths64 { Decoupe.Vers(contour) }, Decoupe.Union(bandes)), contour, 0.5);
        }
        private static List<P2> Couper(List<P2> contour, Parcelle p, bool gauche, double part)
        {
            var m = p.murs[p.principal.mur]; P2 u = m.Sens; double a = contour.Min(q => P2.Produit(q, u)), b = contour.Max(q => P2.Produit(q, u)), c = gauche ? a + (b - a) * part : b - (b - a) * part; P2 n = u.Droite, o = u * c; double L = 200;
            var demi = gauche ? new List<P2> { o + n * L, o - n * L, o - n * L - u * L, o + n * L - u * L } : new List<P2> { o + n * L, o + n * L + u * L, o - n * L + u * L, o - n * L };
            return Garder(Decoupe.Et(new Clipper2Lib.Paths64 { Decoupe.Vers(contour) }, new Clipper2Lib.Paths64 { Decoupe.Vers(demi) }), contour, 0.3);
        }
        private static List<P2> Garder(Clipper2Lib.Paths64 r, List<P2> contour, double part)
        {
            var c = Decoupe.De(r).OrderByDescending(Geo.Aire).FirstOrDefault(); if (c == null || Geo.Aire(c) < Math.Max(22, Geo.Aire(contour) * part)) return null; c = Contours.Simplifier(c); if (Geo.AireSignee(c) < 0) c.Reverse();
            return c.Count < 3 || Geo.SeCoupe(c) ? null : c;
        }

        /// <summary>Les morceaux de mur d'un niveau. Un niveau en retrait a ses propres murs : ceux qui n'ont pas bougé gardent leur voisinage.</summary>
        public static List<Mur> MursDuNiveau(FicheBatiment f, Parcelle p, int niveau)
        {
            var c = f.niveaux[niveau].contour; if (c == null) return p.murs;
            var l = new List<Mur>(); P2 face = p.principal != null ? p.murs[p.principal.mur].Dehors : new P2(0, 1);
            for (int i = 0; i < c.Count; i++)
            {
                var m = new Mur { index = i, a = c[i], b = c[(i + 1) % c.Count] }; l.Add(m); bool trouve = false;
                foreach (var o in p.murs)
                {
                    if (o.cour || P2.Produit(o.Sens, m.Sens) < 0.999 || Math.Abs(P2.Croix(o.Sens, m.a - o.a)) > 0.03) continue; double t = P2.Produit(m.a - o.a, o.Sens);
                    foreach (var n in o.pans) { double s0 = Math.Max(0, n.s0 - t), s1 = Math.Min(m.Longueur, n.s1 - t); if (s1 - s0 > 0.3) { m.pans.Add(new PanMur { mur = i, s0 = s0, s1 = s1, genre = n.genre, voisin = n.voisin, vide = n.vide, rue = n.rue, distanceRue = n.distanceRue, mer = n.mer, place = n.place }); trouve = true; } }
                }
                if (!trouve) m.pans.Add(new PanMur { mur = i, s0 = 0, s1 = m.Longueur, genre = P2.Produit(m.Dehors, face) > 0.7 ? GenreMur.Principale : GenreMur.Arriere, vide = 12, distanceRue = 99 });
            }
            return l;
        }

        // ----- Ouvertures -----
        private void Ouvertures(FicheBatiment f, Parcelle p, Des d, Des g)
        {
            bool porte = false;
            for (int e = 0; e < f.niveaux.Count; e++)
            {
                var murs = MursDuNiveau(f, p, e);
                foreach (var m in murs) foreach (var n in m.pans)
                    {
                        if (n.genre == GenreMur.Mitoyen) { Pignon(f, m, n, e, d); continue; }
                        if (n.vide < 0.75 || n.Longueur < 1.3) continue; string cle = $"m{m.index}p{(int)(n.s0 * 10)}e{e}";
                        if (e == 0 && n.genre == GenreMur.Principale && p.principal != null && !porte && m.index == p.principal.mur && Math.Abs(n.s0 - p.principal.s0) < 0.01) { RezDeChaussee(f, p, m, n, d, g, true); porte = true; }
                        else if (e == 0 && n.genre is GenreMur.Principale or GenreMur.Secondaire && f.metier != "" && n.Longueur >= 4 && d.Chance("commerce/" + cle, 0.6)) RezDeChaussee(f, p, m, n, d, g, false);
                        else Etage(f, p, m, n, e, d, g, cle);
                    }
            }
            if (!porte) f.notes.Add("aucun mur ne donne dehors : pas de porte possible");
        }

        private void Pignon(FicheBatiment f, Mur m, PanMur n, int e, Des d)
        {
            if (!ville.parId.TryGetValue(n.voisin, out var v) || v.niveaux.Count == 0) return; // la hauteur du voisin n'est connue que s'il est déjà fait : on lit le nombre de niveaux
            double haut = 3.6 * ville.NombreDeNiveaux(v.id) + 1.6; if (f.niveaux[e].bas < haut || n.Longueur < 2.5 || !d.Chance($"jour/m{m.index}e{e}", 0.08)) return;
            Ajouter(f, m, e, (n.s0 + n.s1) * 0.5, "WS", "eau");
        }

        /// <summary>Pose une ouverture, seulement si elle tient dans son étage et dans son mur, sans en toucher une autre.</summary>
        private static Ouverture Ajouter(FicheBatiment f, Mur m, int e, double s, string taille, string piece, double appui = -1)
        {
            double l = Tailles.Largeur(taille), a = appui >= 0 ? appui : Tailles.Appui(taille); if (a + Tailles.Hauteur(taille) > f.niveaux[e].hauteur - 0.28) return null; if (s - l * 0.5 < 0.28 || s + l * 0.5 > m.Longueur - 0.28) return null;
            foreach (var x in f.ouvertures) if (x.mur == m.index && x.niveau == e && Math.Abs(x.s - s) < (x.Largeur + l) * 0.5 + 0.22) return null;
            var o = new Ouverture { mur = m.index, niveau = e, s = Math.Round(s, 3), taille = taille, piece = piece, appui = a }; f.ouvertures.Add(o); return o;
        }

        private void RezDeChaussee(FicheBatiment f, Parcelle p, Mur m, PanMur n, Des d, Des g, bool entree)
        {
            string porte = f.type is TypeBatiment.MaisonPatio or TypeBatiment.ImmeubleAncien or TypeBatiment.Hotel or TypeBatiment.Public || f.niveaux.Count >= 3 || f.type == TypeBatiment.MaisonItalienne && g.Chance("porte/taille", 0.45) ? "D2" : "D1";
            if (f.type is TypeBatiment.Abri or TypeBatiment.Annexe) { if (Ajouter(f, m, 0, (n.s0 + n.s1) * 0.5, "D1", "vide") == null) f.notes.Add("mur trop court pour une porte : local fermé"); return; }
            if (f.type == TypeBatiment.Atelier) { double milieu = (n.s0 + n.s1) * 0.5; if (n.Longueur > 7) { Ajouter(f, m, 0, milieu, "G1", "garage"); for (double s = 6; milieu + s < n.s1 - 2; s += 6) { Ajouter(f, m, 0, milieu + s, d.Chance($"atelier/{(int)s}", 0.4) ? "G1" : "WL", "garage", -1); Ajouter(f, m, 0, milieu - s, "WL", "garage"); } Ajouter(f, m, 0, milieu + 2.6, "D1", "bureau"); } else Ajouter(f, m, 0, milieu, n.Longueur > 3.4 ? "G1" : "D1", "garage"); return; }
            bool boutique = f.metier != "" && f.metier != "hôtel"; int nb = Travees(n.Longueur, boutique ? 3.6 : Cible(f.style), out double w, out double marge, boutique ? 3.15 : LargeurMin); if (boutique && nb == 0) nb = Travees(n.Longueur, Cible(f.style), out w, out marge);
            if (nb == 0) { if (entree) Ajouter(f, m, 0, (n.s0 + n.s1) * 0.5, n.Longueur < 2.2 ? "D1" : porte, "hall"); return; }
            double Milieu(int i) => n.s0 + marge + (i + 0.5) * w;

            if (nb == 1)
            {
                double l = n.Longueur; bool logis = entree && f.niveaux.Count > 1;
                if (boutique && l >= 4.75 && logis) { bool aGauche = g.Chance("porte/cote", 0.5); double sh = aGauche ? n.s0 + 0.4 + 1.4 : n.s1 - 0.4 - 1.4, po = aGauche ? n.s1 - 0.35 - 0.5 : n.s0 + 0.35 + 0.5; Ajouter(f, m, 0, sh, "SH", "commerce"); Ajouter(f, m, 0, po, "D1", "hall"); }
                else if (boutique && l >= 3.4) Ajouter(f, m, 0, (n.s0 + n.s1) * 0.5, "SH", "commerce");
                else { double lp = Tailles.Largeur(porte); if (l >= lp + 0.8 + 1.4) { bool c = g.Chance("porte/cote", 0.5); Ajouter(f, m, 0, c ? n.s0 + 0.5 + lp * 0.5 : n.s1 - 0.5 - lp * 0.5, porte, "hall"); Ajouter(f, m, 0, c ? n.s1 - 0.55 - 0.4 : n.s0 + 0.55 + 0.4, f.type == TypeBatiment.MaisonPatio ? "WS" : "WN", "chambre"); } else Ajouter(f, m, 0, (n.s0 + n.s1) * 0.5, porte, "hall"); }
                return;
            }
            // Où est la porte ? Au milieu quand le style est symétrique, décalée ailleurs
            bool symetrique = f.style is StyleArchi.Italien or StyleArchi.ArtDeco && f.type != TypeBatiment.MaisonPatio || f.type == TypeBatiment.Public; int k = !entree ? -1 : symetrique && nb % 2 == 1 ? nb / 2 : f.type == TypeBatiment.MaisonPatio ? g.Entier("porte/travee", 0, nb - 1) : g.Chance("porte/bout", 0.6) ? (g.Chance("porte/cote", 0.5) ? 0 : nb - 1) : g.Entier("porte/travee", 0, nb - 1);
            int garage = -1; if (!boutique && entree && n.rue != null && n.rue.voie.classe != ClasseVoie.Pietonne && n.rue.espace > 5 && f.type is TypeBatiment.Villa or TypeBatiment.MaisonEtapes or TypeBatiment.ImmeubleRecent or TypeBatiment.ImmeubleModerne && w >= 3.1 && g.Chance("garage", f.type == TypeBatiment.ImmeubleRecent ? 0.6 : 0.34)) garage = k == 0 ? nb - 1 : 0;
            for (int i = 0; i < nb; i++)
            {
                double s = Milieu(i);
                if (i == k) Ajouter(f, m, 0, s, porte, "hall");
                else if (i == garage) { if (Ajouter(f, m, 0, s, "G1", "garage") == null) Ajouter(f, m, 0, s, "WM", "chambre"); }
                else if (boutique) { if (w < 3.05 || Ajouter(f, m, 0, s, "SH", "commerce") == null) Ajouter(f, m, 0, s, w >= 2.5 ? "WL" : "WM", "commerce"); }
                else if (f.metier == "hôtel") Ajouter(f, m, 0, s, w >= 3 ? "WXL" : "WL", "hall");
                else if (f.type == TypeBatiment.MaisonPatio) { if (g.Chance("patio/bas" + i, 0.45)) Ajouter(f, m, 0, s, "WS", "vide", 1.9); }
                else Ajouter(f, m, 0, s, f.type == TypeBatiment.Public ? "WL" : Petite(TailleDeBase(f, g, 0), w), "chambre");
            }
        }

        private static readonly string[] Ordre = { "WS", "WN", "WM", "WL", "WXL" };
        private static string Petite(string t, double w) { while (Tailles.Largeur(t) + 0.7 > w && t != "WS") t = t == "PF" ? "WN" : Ordre[Math.Max(0, Array.IndexOf(Ordre, t) - 1)]; return t; }
        private static string TailleDeBase(FicheBatiment f, Des g, int e)
        {
            string cle = f.style == StyleArchi.Etapes ? "fenetre/e" + e : "fenetre";
            switch (f.style)
            {
                case StyleArchi.Italien: case StyleArchi.Ruine: return g.Chance(cle, 0.6) ? "WN" : "WM";
                case StyleArchi.ArtDeco: return g.Chance(cle, 0.65) ? "WM" : "WL";
                case StyleArchi.Moderne: return g.Parmi(cle, "WM", "WL", "WL", "WXL");
                case StyleArchi.Etapes: return g.Parmi(cle, "WN", "WM", "WM", "WL");
                default: return g.Parmi(cle, "WL", "WL", "WXL", "WM");
            }
        }

        private void Etage(FicheBatiment f, Parcelle p, Mur m, PanMur n, int e, Des d, Des g, string cle)
        {
            double cible = f.style == StyleArchi.Etapes ? 3.2 + 0.5 * d.Cloche("rythme/e" + e) : Cible(f.style); int nb = Travees(n.Longueur, cible, out double w, out double marge); bool serre = n.vide < 1.5;
            if (f.type is TypeBatiment.Abri or TypeBatiment.Annexe) return;
            if (f.type == TypeBatiment.Atelier) { for (double s = n.s0 + 4; s < n.s1 - 3; s += 8) if (!serre && d.Chance("atelier/" + cle + (int)s, 0.45)) Ajouter(f, m, e, s, "WXL", "garage", 2.6); return; }
            if (nb == 0) { if (n.Longueur >= 1.5 && n.genre != GenreMur.Principale && d.Chance("petite/" + cle, 0.4)) Ajouter(f, m, e, (n.s0 + n.s1) * 0.5, "WS", "eau"); else if (n.Longueur >= 2.2 && n.genre is GenreMur.Principale or GenreMur.Secondaire && e > 0) Ajouter(f, m, e, (n.s0 + n.s1) * 0.5, "WN", "chambre"); return; }
            // Les étages ajoutés un par un ne sont jamais tout à fait alignés
            double glisse = f.style == StyleArchi.Etapes ? 0.3 * d.Cloche("glisse/e" + e) : 0; string baseT = TailleDeBase(f, g, e);
            for (int i = 0; i < nb; i++)
            {
                double s = n.s0 + marge + (i + 0.5) * w + glisse; string c = cle + "t" + i, t, piece;
                if (serre || n.genre == GenreMur.Ruelle) { if (d.Chance("ruelle/" + c, serre ? 0.3 : 0.5)) Ajouter(f, m, e, s, serre || d.Chance("ruelle/haute" + c, 0.6) ? "WS" : "WN", d.Chance("ruelle/piece" + c, 0.5) ? "eau" : "cuisine"); continue; }
                if (n.genre is GenreMur.Cour or GenreMur.Arriere)
                {
                    double x = d.T("arriere/" + c); if (x > (f.type == TypeBatiment.MaisonPatio && m.cour ? 0.95 : 0.78)) continue;
                    if (e == 0 && i == nb / 2 && Reculable(p, m, n, s) && x < 0.5) { Ajouter(f, m, 0, s, m.cour ? "PF" : "D1", "cuisine"); continue; }
                    t = x < 0.22 ? "WS" : x < 0.55 ? "WN" : "WM"; Ajouter(f, m, e, s, Petite(t, w), t == "WS" ? "eau" : t == "WN" ? "cuisine" : "chambre"); continue;
                }
                bool face = n.genre == GenreMur.Principale, centre = nb % 2 == 1 && i == nb / 2; t = baseT; piece = i % 2 == 0 ? "chambre" : "sejour";
                if (e == 0) { Ajouter(f, m, 0, s, f.type == TypeBatiment.MaisonPatio ? "WS" : f.type == TypeBatiment.Atelier ? "WL" : Petite(t, w), "chambre", f.type == TypeBatiment.MaisonPatio ? 1.9 : -1); continue; }
                if (face) switch (f.style)
                    {
                        case StyleArchi.Italien: case StyleArchi.Ruine: if (centre || nb == 2 && e == 1 && g.Chance("balcon/deux", 0.5) || e == 1 && g.Chance("balcon/noble", 0.35)) t = "PF"; break;
                        case StyleArchi.ArtDeco: if (centre || nb == 2 && i == 0 || nb >= 4 && (i == 0 || i == nb - 1)) t = "PF"; break;
                        case StyleArchi.Moderne: { int pas = g.Entier("rythme/pas", 2, 3); if ((i + g.Entier("rythme/phase", 0, pas - 1)) % pas == 0) t = "PF"; break; }
                        case StyleArchi.Etapes: if (d.Chance("balcon/" + c, i == nb / 2 ? 0.6 : 0.18)) t = "PF"; break;
                        case StyleArchi.Recent: if ((i + (g.Chance("rythme/quinconce", 0.5) ? e : 0)) % 2 == 0) t = "PF"; break;
                    }
                else if (n.genre == GenreMur.Secondaire && (n.mer || n.place) && i % 2 == 0) t = "PF";
                if (f.type == TypeBatiment.MaisonPatio && t != "PF" && !d.Chance("patio/haut" + c, 0.6)) continue; if (f.type == TypeBatiment.MaisonPatio && t != "PF") t = "WN";
                if (t == "PF") piece = "sejour"; t = Petite(t, w); if (Ajouter(f, m, e, s, t, piece) == null && t != "WN") Ajouter(f, m, e, s, "WN", piece);
            }
        }
        private bool Reculable(Parcelle p, Mur m, PanMur n, double s) => m.cour || ville.analyse.Atteint(m.En(s) + m.Dehors * 0.8);

        // ----- Balcons -----
        private void Balcons(FicheBatiment f, Parcelle p, Des d, Des g)
        {
            if (f.type is TypeBatiment.Ruine or TypeBatiment.Abri or TypeBatiment.Annexe or TypeBatiment.Atelier) return;
            double voulu = f.style == StyleArchi.Italien ? g.Entre("balcon/profondeur", 0.8, 1) : f.style == StyleArchi.Recent ? g.Entre("balcon/profondeur", 1.2, 1.5) : g.Entre("balcon/profondeur", 0.9, 1.25); voulu = Math.Round(voulu * 10) / 10;
            for (int e = 1; e < f.niveaux.Count; e++)
            {
                var murs = MursDuNiveau(f, p, e); bool retrait = f.niveaux[e].contour != null;
                foreach (var m in murs) foreach (var n in m.pans)
                    {
                        var pf = f.ouvertures.Where(o => o.niveau == e && o.mur == m.index && o.taille == "PF" && o.s > n.s0 && o.s < n.s1).OrderBy(o => o.s).ToList(); if (pf.Count == 0) continue;
                        if (retrait && n.distanceRue > 90) continue; // la porte-fenêtre donne sur la terrasse du retrait
                        double prof = Math.Min(voulu, n.vide - 1.2); if (n.mer || n.place) prof = Math.Min(prof + 0.2, 1.5);
                        // 2,5 m au-dessus d'un trottoir, 4,5 m au-dessus d'une route
                        double bas = f.niveaux[e].bas - 0.25; if (bas < 2.5) prof = 0; if (n.rue != null && bas < 4.5) prof = Math.Min(prof, n.distanceRue - 0.05); prof = Math.Floor(prof * 10 + 0.001) / 10;
                        if (prof < 0.8 || n.genre is GenreMur.Ruelle) { foreach (var o in pf) f.balcons.Add(new Balcon { mur = m.index, niveau = e, s0 = o.s - 0.7, s1 = o.s + 0.7, profondeur = 0, forme = "garde-corps" }); continue; }
                        double jeu0 = Voisin(m, n.s0, p, true) ? 0.5 : 0.3, jeu1 = Voisin(m, n.s1, p, false) ? 0.5 : 0.3;
                        bool filant = f.style == StyleArchi.Recent && pf.Count >= 2 && g.Chance("balcon/filant", 0.55) || f.style == StyleArchi.Moderne && pf.Count >= 2 && g.Chance("balcon/filant", 0.25);
                        if (filant) { Poser(f, m, n, e, pf[0].s - 1.2, pf[pf.Count - 1].s + 1.2, prof, jeu0, jeu1, g); continue; }
                        double large = f.style switch { StyleArchi.Italien => 2.2, StyleArchi.ArtDeco => 2.8, StyleArchi.Moderne => 3, StyleArchi.Recent => 3.2, _ => 2.6 };
                        double fin = -9; foreach (var o in pf) { double a = Math.Max(o.s - large * 0.5, fin + 0.4), b = o.s + large * 0.5; if (o.s - 0.75 < a) { continue; } if (Poser(f, m, n, e, a, b, prof, jeu0, jeu1, g)) fin = f.balcons[f.balcons.Count - 1].s1; }
                    }
            }
            foreach (var o in f.ouvertures.Where(o => o.taille == "PF" && o.niveau > 0 && f.niveaux[o.niveau].contour == null && !f.balcons.Any(b => b.niveau == o.niveau && b.mur == o.mur && b.s0 <= o.s - 0.65 && b.s1 >= o.s + 0.65)).ToList()) f.balcons.Add(new Balcon { mur = o.mur, niveau = o.niveau, s0 = o.s - 0.7, s1 = o.s + 0.7, profondeur = 0, forme = "garde-corps" });
        }
        private static bool Voisin(Mur m, double s, Parcelle p, bool debut) => debut ? s > 0.01 || p.murs.Any(x => !x.cour && x != m && P2.Distance(x.b, m.a) < 0.02 && x.pans.Count > 0 && x.pans[x.pans.Count - 1].genre == GenreMur.Mitoyen) : s < m.Longueur - 0.01 || p.murs.Any(x => !x.cour && x != m && P2.Distance(x.a, m.b) < 0.02 && x.pans.Count > 0 && x.pans[0].genre == GenreMur.Mitoyen);
        private bool Poser(FicheBatiment f, Mur m, PanMur n, int e, double a, double b, double prof, double jeu0, double jeu1, Des g)
        {
            a = Math.Max(a, n.s0 + jeu0); b = Math.Min(b, n.s1 - jeu1); if (b - a < 1.5) return false; double l = Math.Floor((b - a) * 2 + 0.001) / 2, c = (a + b) * 0.5; // par demi-mètres, comme les garde-corps
            f.balcons.Add(new Balcon { mur = m.index, niveau = e, s0 = Math.Round(c - l * 0.5, 3), s1 = Math.Round(c + l * 0.5, 3), profondeur = prof, forme = f.style is StyleArchi.Italien or StyleArchi.ArtDeco ? "consoles" : f.style == StyleArchi.Moderne && g.Chance("balcon/joues", 0.35) ? "joues" : "dalle" }); return true;
        }

        // ----- Les familles : un seul modèle principal par bâtiment -----
        private void Familles(FicheBatiment f, Parcelle p, Des d, Des g)
        {
            P2 c = p.bat.Centre; var v = ville.voisins[f.id].Where(x => ville.parId[x].groupe != f.groupe || f.groupe == f.id && x == f.id).ToList();
            string C(string cat, string dec, string[] t, Func<RegleArchi, double> plus = null) => pieces.Famille(f, g, dec, cat, t, c, v, plus);
            var fen = f.ouvertures.Where(o => o.Fenetre).ToList(); string dominante = fen.GroupBy(o => o.taille).OrderByDescending(x => x.Count()).ThenBy(x => x.Key).Select(x => x.Key).FirstOrDefault();
            var cadre = new Dictionary<string, string>();
            if (dominante != null) { f.familleFenetre = C("cadre", "cadre", new[] { dominante }); cadre[dominante] = f.familleFenetre; foreach (var t in fen.Select(o => o.taille).Distinct().Where(t => t != dominante).OrderBy(t => t)) cadre[t] = pieces.Existe("cadre", f.familleFenetre, t) ? f.familleFenetre : Secours(f, C("cadre", "cadre/" + t, new[] { t }), t); if (f.familleFenetre == "") cadre[dominante] = Secours(f, "", dominante); }
            if (f.ouvertures.Any(o => o.PorteFenetre)) cadre["PF"] = f.style == StyleArchi.Recent || f.style == StyleArchi.Moderne && f.familleFenetre.StartsWith("Sliding") ? "FrenchSliding" : "FrenchCasement";
            foreach (var t in f.ouvertures.Where(o => o.Porte).Select(o => o.taille).Distinct().OrderBy(t => t).ToList()) { string pf = C("porte", "porte" + (t == "D1" ? "" : "/D2"), new[] { t }, r => f.type is TypeBatiment.Abri or TypeBatiment.Annexe ? (r.famille is "SheetMetal" or "PanelWood" ? 1 : 0) : r.famille == "StuddedKhoukha" && f.type is not (TypeBatiment.MaisonPatio or TypeBatiment.Villa) ? 0.1 : 1); cadre[t] = pf == "" ? (t == "D1" ? "PanelWood" : "MetalDouble") : pf; if (f.famillePorte == "" || t == "D2") f.famillePorte = cadre[t]; }
            if (f.ouvertures.Any(o => o.Vehicule)) cadre["G1"] = Ou(C("garage", "garage/modele", new[] { "G1" }), "RollUp"); if (f.ouvertures.Any(o => o.Commerce)) cadre["SH"] = Ou(C("vitrine", "vitrine", new[] { "SH" }), "ShopShutter");
            f.familleVolet = dominante == null ? "" : g.Chance("volet/present", f.style switch { StyleArchi.Italien => 0.92, StyleArchi.ArtDeco => 0.85, StyleArchi.Moderne => 0.6, StyleArchi.Recent => 0.75, StyleArchi.Ruine => 0.5, _ => 0.6 }) ? C("volet", "volet", new[] { dominante }, r => r.famille == "Mashrabiya" && f.type is not (TypeBatiment.MaisonPatio or TypeBatiment.Villa) ? 0 : 1) : "";
            f.familleGrille = dominante == null ? "" : Ou(C("grille", "grille", new[] { dominante == "WS" || dominante == "WXL" ? "WN" : dominante }), "Flat"); bool entour = f.type is not (TypeBatiment.Atelier or TypeBatiment.Annexe or TypeBatiment.Abri) && g.Chance("entour", f.style switch { StyleArchi.Italien => 0.9, StyleArchi.ArtDeco => 0.85, StyleArchi.Moderne => 0.45, StyleArchi.Recent => 0.3, _ => 0.4 }); string familleEntour = entour && dominante != null ? C("entour", "entour/modele", new[] { dominante }) : "";
            string porteEntour = g.Chance("porte/entour", 0.55) ? C("entour", "porte/entour/modele", new[] { f.ouvertures.FirstOrDefault(o => o.Porte)?.taille ?? "D1" }) : ""; if (f.balcons.Count > 0) f.familleGarde = Ou(C("garde", "garde", new string[0]), "VerticalBars");
            bool haut = f.type is not (TypeBatiment.Abri or TypeBatiment.Annexe or TypeBatiment.Atelier or TypeBatiment.Reserve); if (haut) { f.muret = f.style == StyleArchi.Etapes && g.Chance("muret/fini", 0.25) ? "Unfinished" : Ou(C("muret", "muret", new string[0]), "Low"); f.bandeau = f.niveaux.Count > 1 && g.Chance("bandeau/present", f.style is StyleArchi.Italien or StyleArchi.ArtDeco ? 0.9 : f.style == StyleArchi.Etapes ? 0.25 : 0.5) ? C("bandeau", "bandeau", new string[0]) : ""; f.corniche = f.style is StyleArchi.Italien or StyleArchi.ArtDeco or StyleArchi.Ruine || g.Chance("corniche/present", 0.4) ? C("corniche", "corniche", new string[0]) : ""; f.angle = C("angle", "angle", new string[0]); if (f.angle == "aucun") f.angle = ""; }
            f.soubassement = f.type is TypeBatiment.Abri or TypeBatiment.Annexe ? 0 : d.Chance("soubassement/present", 0.75) ? Math.Round(d.Entre("soubassement", 0.4, 0.9), 2) : 0; f.soubassementGenre = f.style is StyleArchi.Italien && g.Chance("soubassement/pierre", 0.35) ? "pierre" : d.Chance("soubassement/carreaux", f.metier != "" ? 0.4 : 0.15) ? "carreaux" : d.Chance("soubassement/ciment", 0.45) ? "ciment" : "peint";
            var sombres = Palette.De(Palette.Murs, d.Parmi("soubassement/famille", "gris", "sable", "ciment", "ocre", "bleu")); f.teinteSoubassement = sombres[d.Entier("soubassement/teinte", 0, sombres.Count - 1)]; f.toit = d.Parmi("toit/etancheite", "gris", "rouge", "argent", "gris", "carreaux");

            foreach (var o in f.ouvertures)
            {
                string cle = $"m{o.mur}e{o.niveau}s{(int)(o.s * 10)}"; o.cadre = cadre.TryGetValue(o.taille, out var x) ? x : ""; o.teinte = f.menuiserie; o.angle = f.style is StyleArchi.Italien or StyleArchi.Etapes or StyleArchi.Ruine ? Math.Round(0.5 * d.Cloche("pose/" + cle), 2) : 0;
                if (o.Porte) { if (o.niveau == 0 && o.piece == "hall" && porteEntour != "" && pieces.Existe("entour", porteEntour, o.taille)) o.entour = porteEntour; continue; }
                if (o.Vehicule || o.Commerce) { o.volet = o.Commerce ? (f.rideauBaisse ? "Closed" : "jour") : "Closed"; continue; }
                bool rue = f.niveaux[o.niveau].contour != null || MurVuDeLaRue(p, o.mur); if (familleEntour != "" && rue && pieces.Existe("entour", familleEntour, o.taille)) o.entour = familleEntour;
                if (o.niveau <= 1 && !o.PorteFenetre && d.Chance("grille/" + cle, o.niveau == 0 ? 0.85 : f.type == TypeBatiment.ImmeubleRecent ? 0.1 : 0.4)) o.grille = pieces.Existe("grille", f.familleGrille, o.taille) ? f.familleGrille : pieces.Existe("grille", "Flat", o.taille) ? "Flat" : "";
                if (f.familleVolet == "" || !pieces.Existe("volet", f.familleVolet, o.taille)) continue; bool roulant = f.familleVolet.StartsWith("Roller"); if (o.grille != "" && !roulant) continue;
                double t = d.T("volet/etat" + cle); string etat = o.niveau == 0 ? (t < 0.45 ? "Closed" : t < 0.65 ? "HalfOpen" : "Open") : t < 0.26 ? "Closed" : t < 0.42 ? "HalfOpen" : "Open";
                // Un volet battant ouvert a besoin de place de chaque côté
                if (!roulant && etat != "Closed" && f.ouvertures.Any(y => y != o && y.mur == o.mur && y.niveau == o.niveau && Math.Abs(y.s - o.s) < (y.Largeur + o.Largeur) * 0.5 + o.Largeur * 0.5 + 0.1)) etat = "Closed";
                o.volet = f.familleVolet + "/" + etat;
            }
            foreach (var b in f.balcons) b.garde = b.profondeur > 0 ? f.familleGarde : f.familleGarde is "Masonry" or "Claustra" or "LowWallBars" or "Balusters" or "Glass" ? "VerticalBars" : f.familleGarde;
        }
        private static string Ou(string a, string b) => a == "" ? b : a;
        private static string Secours(FicheBatiment f, string x, string t) => x != "" ? x : t == "WXL" ? (f.style == StyleArchi.Recent ? "Sliding3" : "Transom") : t is "WS" or "WN" ? (f.style == StyleArchi.Recent ? t == "WN" ? "PVCTiltTurn" : "Jalousie" : "CasementSingle") : f.style == StyleArchi.Recent ? "Sliding2" : "CasementDouble";
        private static bool MurVuDeLaRue(Parcelle p, int mur) => mur < p.murs.Count && p.murs[mur].pans.Any(n => n.genre is GenreMur.Principale or GenreMur.Secondaire);

        // ----- Qui habite là -----
        private void Logements(FicheBatiment f, Parcelle p, Des d)
        {
            double aire = plan(f); bool maison = f.type is TypeBatiment.Villa or TypeBatiment.MaisonPatio || f.type is TypeBatiment.MaisonItalienne or TypeBatiment.MaisonEtapes && f.niveaux.Count <= 2 && aire < 140; if (f.type is TypeBatiment.Abri or TypeBatiment.Annexe or TypeBatiment.Atelier or TypeBatiment.Reserve or TypeBatiment.Ruine or TypeBatiment.Public) { foreach (var o in f.ouvertures) o.logement = -1; return; }
            int parNiveau = maison ? 1 : (int)Geo.Borne(Math.Round(aire / 95), 1, 6), numero = 0;
            for (int e = 0; e < f.niveaux.Count; e++)
            {
                var l = f.ouvertures.Where(o => o.niveau == e).OrderBy(o => o.mur).ThenBy(o => o.s).ToList(); bool commerce = e == 0 && f.metier != ""; int debut = numero;
                for (int i = 0; i < l.Count; i++) { if (l[i].piece is "commerce" or "hall" or "garage" or "escalier" || commerce) { l[i].logement = -1; continue; } l[i].logement = maison ? 0 : debut + i * parNiveau / Math.Max(1, l.Count); }
                int fait = maison ? (e == 0 ? 1 : 0) : commerce ? 0 : parNiveau;
                for (int i = 0; i < fait; i++) { int k = debut + i; f.foyers.Add(new Foyer { logement = k, niveau = e, genre = d.Choix("foyer/" + k, new[] { 2.0, 4.5, 2, 1, 1.2 }) switch { 0 => "couple", 1 => "famille", 2 => "personne agee", 3 => "etudiant", _ => "vide" }, television = d.Chance("foyer/tele" + k, 0.6) ? "oui" : "non" }); }
                numero += fait;
            }
        }
    }
}
