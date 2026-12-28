using System;
using System.Collections.Generic;
using System.Linq;
using Clipper2Lib;

namespace TunisNoir.Ville
{
    /// <summary>Une pièce de la bibliothèque à poser. L'avant de la pièce regarde vers la rue ; angle est l'azimut, en degrés.</summary>
    public class PieceAPoser { public string modele, role; public double x, y, z, angle; public double longueur = 1; public uint valeur; public bool vitre; public int ouverture = -1; }

    /// <summary>
    /// De la fiche aux formes (docs/BATIMENTS.md, parties 7 à 9 et 17), en chiffres : murs vraiment percés, embrasures, corniches, balcons, toits,
    /// et les trois versions allégées. Refaire deux fois la même fiche donne exactement les mêmes sommets.
    /// </summary>
    public class ConstructeurNoyau
    {
        public class Resultat { public Maille murs = new Maille(), simple = new Maille(), simpleVitres = new Maille(), volume = new Maille(), collision = new Maille(), vitres = new Maille(), loin = new Maille(); public List<PieceAPoser> pieces = new List<PieceAPoser>(); public double y0; }
        private readonly FicheBatiment f; private readonly P2 o; private readonly double y0; private readonly Resultat r = new Resultat(); private readonly List<(P2 a, P2 b, bool cour)> mursBase; private readonly int hachage;
        private readonly Func<P2, double> sol; private int dernierCommun;

        /// <summary>origine : le coin du carré de 100 m. sol : la hauteur du trottoir ou de la cour en un point.</summary>
        public ConstructeurNoyau(FicheBatiment f, P2 origine, double y0, Func<P2, double> sol) { this.f = f; o = origine; this.y0 = r.y0 = y0; this.sol = sol; mursBase = f.Murs(); hachage = (int)(HasardStable.Graine(f.id, "decalage") & 0xFF); }

        // ----- Les 32 bits donnés à chaque objet -----
        /// <summary>teinte 8, usure 6, saleté 6, variante 4, décalage 8.</summary>
        public static uint Valeur(int teinte, double usure, double salete, int variante, int decalage) => (uint)(teinte & 0xFF) | (uint)Geo.Borne(Math.Round(usure * 0.63), 0, 63) << 8 | (uint)Geo.Borne(Math.Round(salete * 0.63), 0, 63) << 14 | (uint)(variante & 15) << 20 | (uint)(decalage & 0xFF) << 24;
        public static readonly string[] PiecesInterieures = { "vide", "sejour", "chambre", "cuisine", "eau", "escalier", "hall", "commerce", "garage", "bureau" };
        /// <summary>Pour une vitre : menuiserie 8, foyer 8, pièce 4, rideau 4, décalage 8.</summary>
        public uint ValeurVitre(Ouverture v) { int p = Math.Max(0, Array.IndexOf(PiecesInterieures, v.piece)); int foyer = v.logement >= 0 ? (int)(HasardStable.Graine(f.id, "foyer/graine" + v.logement) & 0xFF) : (int)(HasardStable.Graine(f.id, "foyer/commun" + p) & 0xFF); bool vide = v.logement >= 0 && f.foyers.Any(x => x.logement == v.logement && x.genre == "vide"); int rideau = vide ? 15 : (int)(HasardStable.Tirage(f.id, $"rideau/m{v.mur}e{v.niveau}s{(int)(v.s * 10)}") * 15); return (uint)(v.teinte & 0xFF) | (uint)foyer << 8 | (uint)p << 16 | (uint)rideau << 20 | (uint)(HasardStable.Graine(f.id, $"vitre/m{v.mur}e{v.niveau}s{(int)(v.s * 10)}") & 0xFF) << 24; }
        private uint Teinte(int t, int variante = 0) => Valeur(t, f.usure, 100 - f.etat, variante, hachage);

        public Resultat Construire()
        {
            int n = f.niveaux.Count; dernierCommun = f.niveaux[n - 1].contour != null ? n - 2 : n - 1;
            var chaine = new List<Pan>(); for (int i = 0; i < mursBase.Count; i++) chaine.Add(new Pan { index = i, a = mursBase[i].a, b = mursBase[i].b, cour = mursBase[i].cour }); Murs(chaine, 0, dernierCommun, true);
            List<P2> haut = f.niveaux[n - 1].contour; if (haut != null) { var l = new List<Pan>(); for (int i = 0; i < haut.Count; i++) l.Add(new Pan { index = i, a = haut[i], b = haut[(i + 1) % haut.Count] }); Murs(l, n - 1, n - 1, false); }
            Toits(haut); Loin(); Moulures(); foreach (var b in f.balcons) Balcon(b); if (f.type != TypeBatiment.Reserve) { Ouvertures(); foreach (var p in f.poses) Pose(p); }
            return r;
        }

        private class Pan { public int index; public P2 a, b; public bool cour; public double L => P2.Distance(a, b); public P2 U => (b - a).Unite; public P2 N => (b - a).Unite.Droite; }
        private Pan Le(int mur, int niveau) { var c = f.niveaux[niveau].contour; if (c != null) return new Pan { index = mur, a = c[mur], b = c[(mur + 1) % c.Count] }; var m = mursBase[mur]; return new Pan { index = mur, a = m.a, b = m.b, cour = m.cour }; }
        private bool Principal(int mur) => mur >= 0 && mur == f.murPrincipal || f.murPrincipal >= 0 && mur < mursBase.Count && !mursBase[mur].cour && P2.Produit((mursBase[mur].b - mursBase[mur].a).Unite, (mursBase[f.murPrincipal].b - mursBase[f.murPrincipal].a).Unite) > 0.94 && Math.Abs(P2.Croix((mursBase[f.murPrincipal].b - mursBase[f.murPrincipal].a).Unite, mursBase[mur].a - mursBase[f.murPrincipal].a)) < 3;

        /// <summary>Un point d'un mur : s le long, d vers l'extérieur, y au-dessus du rez-de-chaussée.</summary>
        private int V(Maille m, Pan p, double s, double d, double y, double nu, double nd, double ny, int mat, int teinte, double u, double v, double R = 0, double G = 0, double B = 0, double A = 0)
        { P2 q = p.a + p.U * s + p.N * d - o, k = p.U * nu + p.N * nd; return m.S(q.x, y0 + y, q.z, k.x, ny, k.z, u, v, mat, teinte, R, G, B, A); }
        /// <summary>Un rectangle dans le plan d'un mur. L'extérieur est à droite du sens : de dehors, on voit s de droite à gauche.</summary>
        private void Face(Maille m, Pan p, double s0, double s1, double y0_, double y1, double d, int mat, int teinte, double G0 = 0, double G1 = 0)
        { int a = V(m, p, s0, d, y0_, 0, 1, 0, mat, teinte, s0, y0_, 0, G0), b = V(m, p, s0, d, y1, 0, 1, 0, mat, teinte, s0, y1, 0, G1), c = V(m, p, s1, d, y1, 0, 1, 0, mat, teinte, s1, y1, 0, G1), e = V(m, p, s1, d, y0_, 0, 1, 0, mat, teinte, s1, y0_, 0, G0); P2 n = p.N; m.TVers(a, b, c, n.x, 0, n.z); m.TVers(a, c, e, n.x, 0, n.z); }
        /// <summary>Une boîte accrochée à un mur, de d0 à d1 vers l'extérieur. sans : faces à ne pas faire (a arrière, g, d, h, b).</summary>
        private void Boite(Maille m, Pan p, double s0, double s1, double y0_, double y1, double d0, double d1, int mat, int teinte, string sans = "a", double B = 0.4)
        {
            P2 n = p.N, u = p.U; void F(double[][] c, double nu, double nd, double ny, bool hor) { var k = new int[4]; for (int i = 0; i < 4; i++) k[i] = V(m, p, c[i][0], c[i][1], c[i][2], nu, nd, ny, mat, teinte, hor ? c[i][0] : Math.Abs(nu) > 0.5 ? c[i][1] : c[i][0], hor ? c[i][1] : c[i][2], 0, 0, B); double x = u.x * nu + n.x * nd, z = u.z * nu + n.z * nd; m.TVers(k[0], k[1], k[2], x, ny, z); m.TVers(k[0], k[2], k[3], x, ny, z); }
            F(new[] { new[] { s0, d1, y0_ }, new[] { s0, d1, y1 }, new[] { s1, d1, y1 }, new[] { s1, d1, y0_ } }, 0, 1, 0, false); if (!sans.Contains("a")) F(new[] { new[] { s0, d0, y0_ }, new[] { s0, d0, y1 }, new[] { s1, d0, y1 }, new[] { s1, d0, y0_ } }, 0, -1, 0, false);
            if (!sans.Contains("g")) F(new[] { new[] { s0, d0, y0_ }, new[] { s0, d0, y1 }, new[] { s0, d1, y1 }, new[] { s0, d1, y0_ } }, -1, 0, 0, false); if (!sans.Contains("d")) F(new[] { new[] { s1, d0, y0_ }, new[] { s1, d0, y1 }, new[] { s1, d1, y1 }, new[] { s1, d1, y0_ } }, 1, 0, 0, false);
            if (!sans.Contains("h")) F(new[] { new[] { s0, d0, y1 }, new[] { s0, d1, y1 }, new[] { s1, d1, y1 }, new[] { s1, d0, y1 } }, 0, 0, 1, true); if (!sans.Contains("b")) F(new[] { new[] { s0, d0, y0_ }, new[] { s0, d1, y0_ }, new[] { s1, d1, y0_ }, new[] { s1, d0, y0_ } }, 0, 0, -1, true);
        }

        // ----- Murs percés -----
        private const double Sous = 1.2;
        private double Embrasure => f.epaisseur > 0.3 ? 0.22 : 0.14;
        private bool Coin(List<Pan> l, Pan p, bool debut) { var v = l.FirstOrDefault(x => x != p && x.cour == p.cour && P2.Distance(debut ? x.b : x.a, debut ? p.a : p.b) < 0.01); return v != null && (debut ? P2.Croix(v.U, p.U) : P2.Croix(p.U, v.U)) > 0.3; }

        private void Murs(List<Pan> chaine, int e0, int e1, bool bas)
        {
            double pied = bas ? -Sous : f.niveaux[e0].bas, sommet = f.niveaux[e1].bas + f.niveaux[e1].hauteur;
            foreach (var p in chaine)
            {
                double L = p.L; if (L < 0.02) continue; var ouv = f.ouvertures.Where(x => x.mur == p.index && x.niveau >= e0 && x.niveau <= e1).ToList(); bool partage = bas && f.partage > 0 && p.index == f.murPrincipal; bool coinA = Coin(chaine, p, true), coinB = Coin(chaine, p, false);
                foreach (bool fin in new[] { true, false })
                {
                    var m = fin ? r.murs : r.simple; var xs = new SortedSet<double> { 0, L }; var ys = new SortedSet<double> { pied, sommet }; void X(double x) { x = Math.Round(x, 4); if (x > 0.02 && x < L - 0.02 && !xs.Any(q => Math.Abs(q - x) < 0.015)) xs.Add(x); } void Y(double y) { y = Math.Round(y, 4); if (y > pied + 0.02 && y < sommet - 0.02 && !ys.Any(q => Math.Abs(q - y) < 0.015)) ys.Add(y); }
                    foreach (var v in ouv) { X(v.s - v.Largeur * 0.5); X(v.s + v.Largeur * 0.5); double b = f.niveaux[v.niveau].bas + v.appui; Y(b); Y(b + v.Hauteur); } for (int e = e0; e <= e1; e++) Y(f.niveaux[e].bas); if (partage) X(f.partage); if (bas) { Y(0); if (f.soubassement > 0) Y(f.soubassement); }
                    if (fin) { foreach (var v in ouv) if (v.appui > 0.2) { X(v.s - v.Largeur * 0.5 - 0.14); X(v.s + v.Largeur * 0.5 + 0.14); } if (coinA) X(0.22); if (coinB) X(L - 0.22); if (bas) { Y(0.9); if (f.marqueEau > 0) Y(f.marqueEau); } Y(sommet - 0.9); for (int e = e0; e <= e1; e++) if (f.niveaux[e].epoque.StartsWith("ajoute")) { Y(f.niveaux[e].bas - 0.12); Y(f.niveaux[e].bas + 0.12); } }
                    var x = xs.ToList(); var y = ys.ToList(); P2 n = p.N;
                    // Une grille complète : aucun sommet au milieu d'une arête voisine, donc aucune fente d'un pixel
                    for (int i = 1; i < x.Count; i++) for (int j = 1; j < y.Count; j++)
                        {
                            double cx = (x[i - 1] + x[i]) * 0.5, cy = (y[j - 1] + y[j]) * 0.5; int e = e0; while (e < e1 && cy >= f.niveaux[e + 1].bas) e++; var niv = f.niveaux[e];
                            if (ouv.Any(v => v.niveau == e && Math.Abs(v.s - cx) < v.Largeur * 0.5 && cy > niv.bas + v.appui && cy < niv.bas + v.appui + v.Hauteur)) continue;
                            bool socle = bas && f.soubassement > 0 && cy < f.soubassement; int mat = socle ? Socle() : Matieres.Enduit(niv.enduit), teinte = socle ? f.teinteSoubassement : partage && cx > f.partage ? f.teintePartage : niv.teinte; if (mat == Matieres.Brique) teinte = Matieres.SansTeinte; if (mat is Matieres.Pierre or Matieres.Carreaux) teinte = Matieres.SansTeinte;
                            int S(double s, double h) { double R = 0, G = 0, B = 0, A = 0; if (fin) { foreach (var v in ouv) { double app = f.niveaux[v.niveau].bas + v.appui; if (v.appui > 0.2 && Math.Abs(h - app) < 0.01 && cy < app && Math.Abs(s - v.s) < v.Largeur * 0.5 + 0.02) R = 1; } if (h > sommet - 0.01) R = Math.Max(R, 0.7); if (bas) G = h <= 0.01 ? 1 : h < 0.95 ? 0.55 * (1 - h / 0.95) + 0.05 : 0; if (coinA && s < 0.01 || coinB && s > L - 0.01) B = 1; if (niv.epoque.StartsWith("ajoute") && Math.Abs(h - niv.bas) < 0.01) A = 1; else if (e < e1 && f.niveaux[e + 1].epoque.StartsWith("ajoute") && Math.Abs(h - f.niveaux[e + 1].bas) < 0.01) A = 1; } return V(m, p, s, 0, h, 0, 1, 0, mat, teinte, s, h, R, G, B, A); }
                            int a = S(x[i - 1], y[j - 1]), b2 = S(x[i - 1], y[j]), c = S(x[i], y[j]), d = S(x[i], y[j - 1]); m.TVers(a, b2, c, n.x, 0, n.z); m.TVers(a, c, d, n.x, 0, n.z);
                        }
                    foreach (var v in ouv) Trou(m, p, v, fin);
                }
                // Loin : un rectangle par étage. Collisions : un seul grand rectangle.
                for (int e = e0; e <= e1; e++) { var niv = f.niveaux[e]; int t = niv.enduit == "brique" ? Matieres.SansTeinte : niv.teinte, mat = Matieres.Enduit(niv.enduit); double b = e == e0 ? pied : niv.bas, h = niv.bas + niv.hauteur; if (partage) { Face(r.volume, p, 0, f.partage, b, h, 0, mat, t); Face(r.volume, p, f.partage, L, b, h, 0, mat, f.teintePartage); } else Face(r.volume, p, 0, L, b, h, 0, mat, t); }
                foreach (var v in ouv) { double b = f.niveaux[v.niveau].bas + v.appui; bool clair = v.volet.EndsWith("Closed"); if (v.etat == "muree") continue; Face(r.volume, p, v.s - v.Largeur * 0.5, v.s + v.Largeur * 0.5, b, b + v.Hauteur, 0.03, clair || v.Porte || v.Vehicule ? Matieres.Bois : Matieres.Metal, clair || v.Porte || v.Vehicule ? 128 + v.teinte : 250); }
                Face(r.collision, p, 0, L, pied, sommet, 0, 0, 0);
            }
        }
        private int Socle() => f.soubassementGenre switch { "pierre" => Matieres.Pierre, "carreaux" => Matieres.Carreaux, "ciment" => Matieres.Ciment, _ => Matieres.Enduit(f.niveaux[0].enduit) };

        /// <summary>L'embrasure : l'ombre de ses côtés fait la moitié du réalisme.</summary>
        private void Trou(Maille m, Pan p, Ouverture v, bool fin)
        {
            var niv = f.niveaux[v.niveau]; double s0 = v.s - v.Largeur * 0.5, s1 = v.s + v.Largeur * 0.5, b = niv.bas + v.appui, h = b + v.Hauteur, d = Embrasure; int mat = Matieres.Enduit(niv.enduit), t = mat == Matieres.Brique ? 255 : niv.teinte; if (v.Commerce || v.Vehicule) d = 0.2;
            if (v.etat == "muree") { double k = 0.05; Face(m, p, s0, s1, b, h, -k, HasardStable.Chance(f.id, "murage", 0.5) ? Matieres.Brique : Matieres.Ciment, HasardStable.Chance(f.id, "murage", 0.5) ? 255 : Palette.De(Palette.Murs, "ciment")[0]); d = k; }
            void Q(double a0, double d0, double y0_, double a1, double d1, double y1, double a2, double d2, double y2, double a3, double d3, double y3, double nu, double nd, double ny) { int A = V(m, p, a0, d0, y0_, nu, nd, ny, mat, t, nu != 0 ? d0 : a0, ny != 0 ? d0 : y0_), B = V(m, p, a1, d1, y1, nu, nd, ny, mat, t, nu != 0 ? d1 : a1, ny != 0 ? d1 : y1), C = V(m, p, a2, d2, y2, nu, nd, ny, mat, t, nu != 0 ? d2 : a2, ny != 0 ? d2 : y2), D = V(m, p, a3, d3, y3, nu, nd, ny, mat, t, nu != 0 ? d3 : a3, ny != 0 ? d3 : y3); P2 k = p.U * nu + p.N * nd; m.TVers(A, B, C, k.x, ny, k.z); m.TVers(A, C, D, k.x, ny, k.z); }
            Q(s0, 0, b, s0, 0, h, s0, -d, h, s0, -d, b, 1, 0, 0); Q(s1, 0, b, s1, 0, h, s1, -d, h, s1, -d, b, -1, 0, 0); Q(s0, 0, h, s1, 0, h, s1, -d, h, s0, -d, h, 0, 0, -1); Q(s0, 0, b, s1, 0, b, s1, -d, b, s0, -d, b, 0, 0, 1);
            if (v.etat == "muree") return;
            // À mi-distance, une fenêtre est un seul rectangle : le shader y dessine le cadre, les reflets et la pièce
            if (!fin) { bool ferme = v.volet.EndsWith("Closed") || v.Vehicule || v.Porte && !v.cadre.Contains("Glaz"); if (ferme) Face(r.simple, p, s0, s1, b, h, -0.06, v.Porte ? Matieres.Bois : Matieres.Volet, 128 + v.teinte); else Vitre(r.simpleVitres, p, v, s0, s1, b, h, -0.1); if (v.volet.EndsWith("HalfOpen")) Face(r.simple, p, s0, s1, b + v.Hauteur * 0.5, h, -0.04, Matieres.Volet, 128 + v.teinte); else if (v.volet.EndsWith("/Open") && !v.volet.StartsWith("Roller")) { double q = v.Largeur * 0.5; Face(r.simple, p, s0 - q, s0 - 0.02, b, h, 0.04, Matieres.Volet, 128 + v.teinte); Face(r.simple, p, s1 + 0.02, s1 + q, b, h, 0.04, Matieres.Volet, 128 + v.teinte); } }
            else if (f.notes.Any(x => x.StartsWith("linteau")) && v.Commerce) Boite(m, p, s0 - 0.2, Math.Min(s1 + 0.2, p.L), h + 0.01, h + 0.31, 0, 0.015, Matieres.Beton, 255, "a");
        }
        private void Vitre(Maille m, Pan p, Ouverture v, double s0, double s1, double b, double h, double d)
        {
            uint q = ValeurVitre(v); double c0 = (q & 255) / 255.0, c1 = (q >> 8 & 255) / 255.0, c2 = (q >> 16 & 255) / 255.0, c3 = (q >> 24 & 255) / 255.0; int genre = v.taille switch { "WS" => 1, "WN" => 2, "WM" => 3, "WL" => 3, "WXL" => 4, "PF" => 5, "SH" => 6, _ => 1 }; P2 n = p.N; double l = s1 - s0, k = h - b;
            int A = V(m, p, s0, d, b, 0, 1, 0, genre, 1, l, 0, c0, c1, c2, c3), B = V(m, p, s0, d, h, 0, 1, 0, genre, 1, l, k, c0, c1, c2, c3), C = V(m, p, s1, d, h, 0, 1, 0, genre, 1, 0, k, c0, c1, c2, c3), D = V(m, p, s1, d, b, 0, 1, 0, genre, 1, 0, 0, c0, c1, c2, c3); m.TVers(A, B, C, n.x, 0, n.z); m.TVers(A, C, D, n.x, 0, n.z);
        }

        /// <summary>À plus de 400 m : la silhouette seule. Le shader y dessine les rangées de fenêtres, éclairées ou non.</summary>
        private void Loin()
        {
            var c = Clipper.SimplifyPath(Decoupe.Vers(f.contour), 0.5 * Decoupe.Echelle, true).Select(q => new P2(q.X / Decoupe.Echelle, q.Y / Decoupe.Echelle)).ToList(); if (c.Count < 3) c = f.contour; int n = f.niveaux.Count; double coupe = f.niveaux[n - 1].contour != null ? f.niveaux[n - 1].bas : f.Haut + f.muretHauteur * 0.6; void Tour(List<P2> l, double bas, double haut, int niveau) { int t = f.niveaux[niveau].enduit == "brique" ? Palette.De(Palette.Murs, "brique")[0] : f.niveaux[niveau].teinte, code = f.bloc || f.type is TypeBatiment.Reserve or TypeBatiment.Abri or TypeBatiment.Annexe or TypeBatiment.Atelier or TypeBatiment.Ruine ? t : CodesTeinte.FacadeLoin; double u = 0; for (int i = 0; i < l.Count; i++) { var p = new Pan { a = l[i], b = l[(i + 1) % l.Count] }; double L = p.L; if (L < 0.05) continue; P2 k = p.N; int A = V(r.loin, p, 0, 0, bas, 0, 1, 0, Matieres.Lisse, code, u, bas, t / 255.0), B = V(r.loin, p, 0, 0, haut, 0, 1, 0, Matieres.Lisse, code, u, haut, t / 255.0), C = V(r.loin, p, L, 0, haut, 0, 1, 0, Matieres.Lisse, code, u + L, haut, t / 255.0), D = V(r.loin, p, L, 0, bas, 0, 1, 0, Matieres.Lisse, code, u + L, bas, t / 255.0); r.loin.TVers(A, B, C, k.x, 0, k.z); r.loin.TVers(A, C, D, k.x, 0, k.z); u += L; } Dalle(r.loin, new Paths64 { Decoupe.Vers(l) }, haut, Matieres.Toit(f.toit), 255); }
            Tour(c, -Sous, coupe, 0); if (f.niveaux[n - 1].contour != null) Tour(f.niveaux[n - 1].contour, coupe, f.Haut + 0.3, n - 1);
        }

        // ----- Toits, murets -----
        private static List<P2> Inverse(List<P2> c) { var l = new List<P2>(c); l.Reverse(); return l; }
        private void Dalle(Maille m, Paths64 zone, double y, int mat, int teinte, double sens = 1)
        {
            var vus = new Dictionary<(long, long), int>(); int S(Point64 q) { if (!vus.TryGetValue((q.X, q.Y), out int k)) { double x = q.X / Decoupe.Echelle, z = q.Y / Decoupe.Echelle; vus[(q.X, q.Y)] = k = m.S(x - o.x, y0 + y, z - o.z, 0, sens, 0, x - o.x, z - o.z, mat, teinte); } return k; }
            foreach (var t in SolVille.Triangles(zone)) m.TVers(S(t[0]), S(t[1]), S(t[2]), 0, sens, 0);
        }
        private Paths64 AvecCours(List<P2> c, bool cours) { var l = new Paths64 { Decoupe.Vers(c) }; if (cours) foreach (var k in f.cours) l.Add(Decoupe.Vers(Inverse(k))); return l; }

        private void Toits(List<P2> haut)
        {
            int mat = Matieres.Toit(f.toit); double yh = f.Haut; var baseZ = AvecCours(f.contour, true);
            if (haut == null) { foreach (var m in new[] { r.murs, r.simple, r.volume, r.collision }) Dalle(m, baseZ, yh, mat, 255); }
            else { double yb = f.niveaux[f.niveaux.Count - 1].bas; var hz = new Paths64 { Decoupe.Vers(haut) }; var terrasse = Decoupe.Ouvrir(Decoupe.Moins(baseZ, hz), 0.02); foreach (var m in new[] { r.murs, r.simple, r.volume, r.collision }) { Dalle(m, hz, yh, mat, 255); Dalle(m, terrasse, yb, mat, 255); } }
            if (f.type == TypeBatiment.Reserve || f.muretHauteur < 0.02) return;
            var pans = new List<Pan>(); for (int i = 0; i < mursBase.Count; i++) pans.Add(new Pan { index = i, a = mursBase[i].a, b = mursBase[i].b, cour = mursBase[i].cour });
            if (haut == null) Muret(pans, yh, f.muretHauteur, null); else { Muret(pans, f.niveaux[f.niveaux.Count - 1].bas, f.muretHauteur, haut); var l = new List<Pan>(); for (int i = 0; i < haut.Count; i++) l.Add(new Pan { index = -1, a = haut[i], b = haut[(i + 1) % haut.Count] }); Muret(l, yh, Math.Min(f.muretHauteur, 0.6), null); }
        }

        /// <summary>Le muret du toit, 20 cm d'épaisseur, avec son dessus. Interrompu là où l'étage du dessus monte contre le bord.</summary>
        private void Muret(List<Pan> l, double y, double h, List<P2> contre)
        {
            const double ep = 0.2; bool brut = f.muret == "Unfinished"; var niv = f.niveaux[y >= f.Haut - 0.01 ? f.niveaux.Count - 1 : Math.Max(0, f.niveaux.Count - 2)]; int mat = brut ? Matieres.Brique : Matieres.Enduit(niv.enduit), t = mat == Matieres.Brique ? 255 : niv.teinte;
            foreach (var p in l)
            {
                double L = p.L; if (L < 0.05) continue; var libres = new List<(double a, double b)> { (0, L) };
                if (contre != null) for (int i = 0; i < contre.Count; i++) { P2 a = contre[i], b = contre[(i + 1) % contre.Count]; if (Math.Abs(P2.Croix(p.U, a - p.a)) > 0.04 || Math.Abs(P2.Croix(p.U, b - p.a)) > 0.04) continue; double u = P2.Produit(a - p.a, p.U), v = P2.Produit(b - p.a, p.U); if (v < u) { var w = u; u = v; v = w; } libres = libres.SelectMany(q => new[] { (q.a, Math.Min(q.b, u)), (Math.Max(q.a, v), q.b) }).Where(q => q.Item2 - q.Item1 > 0.05).ToList(); }
                foreach (var (s0, s1) in libres)
                {
                    bool decor = !p.cour && p.index >= 0 && Principal(p.index) && f.muret is "Claustra" or "Balustrade" or "Rail" or "Stepped" && s1 - s0 > 2.9 && h > 0.8; double hm = decor ? 0.0 : h;
                    if (decor) { int k = Math.Max(1, (int)Math.Round((s1 - s0) / 0.5)); Rang("ROOF_Parapet_" + f.muret, p, s0, s1, 0, y, k, "muret", niv.teinte); Boite(r.collision, p, s0, s1, y, y + 1, -ep, 0, 0, 0, "b"); Boite(r.simple, p, s0, s1, y, y + 1, -ep, 0, mat, t, "b"); Boite(r.volume, p, s0, s1, y, y + 1, -ep, 0, mat, t, "b"); continue; }
                    // Les coins se recouvrent sans se voir : chaque muret va jusqu'au bout de son mur, l'intérieur s'arrête à l'épaisseur
                    foreach (var m in new[] { r.murs, r.simple, r.volume, r.collision }) Boite(m, p, s0, s1, y, y + hm, -ep, 0, mat, t, "b", 0.7); if (!brut) Boite(r.murs, p, s0 - (s0 < 0.01 ? 0.03 : 0), s1 + (s1 > L - 0.01 ? 0.03 : 0), y + hm, y + hm + 0.05, -ep - 0.03, 0.03, Matieres.Ciment, Palette.De(Palette.Murs, "gris")[1], "", 0.9);
                }
            }
        }
        /// <summary>Longueurs partagées des garde-corps et murets, en segments de 50 cm.</summary>
        public static readonly int[] Longueurs = { 1, 2, 3, 4, 6, 12 };
        private static int Morceau(int reste) { int k = 1; foreach (int l in Longueurs) if (l <= reste) k = l; return k; }
        /// <summary>Une suite de segments de 50 cm d'une même famille, en morceaux partagés de 6 m au plus.</summary>
        private void Rang(string famille, Pan p, double s0, double s1, double d, double y, int segments, string role, int teinte, double tourne = 0)
        {
            double pas = (s1 - s0) / segments; for (int fait = 0; fait < segments;) { int k = Morceau(segments - fait); double c = s0 + (fait + k * 0.5) * pas; P2 q = p.a + p.U * c + p.N * d; r.pieces.Add(new PieceAPoser { modele = famille + "*" + k, role = role, x = q.x - o.x, z = q.z - o.z, y = y0 + y, angle = Azimut(p.N) + tourne, longueur = pas / 0.5, valeur = Teinte(teinte) }); fait += k; }
        }
        private static double Azimut(P2 d) => (Math.Atan2(d.x, d.z) * 180 / Math.PI + 360) % 360;

        // ----- Bandeaux et corniches -----
        private static double[][] Profil(string g) => g switch
        {
            "Flush10" => new[] { new[] { 0, 0.0 }, new[] { 0.025, 0.0 }, new[] { 0.025, 0.1 }, new[] { 0, 0.1 } }, "Flat20" => new[] { new[] { 0, 0.0 }, new[] { 0.05, 0.0 }, new[] { 0.05, 0.2 }, new[] { 0, 0.215 } },
            "Tiled20" => new[] { new[] { 0, 0.0 }, new[] { 0.03, 0.0 }, new[] { 0.03, 0.2 }, new[] { 0, 0.2 } }, "Double25" => new[] { new[] { 0, 0.0 }, new[] { 0.04, 0.0 }, new[] { 0.04, 0.12 }, new[] { 0.09, 0.14 }, new[] { 0.09, 0.25 }, new[] { 0, 0.265 } },
            "Moulded35" => new[] { new[] { 0, 0.0 }, new[] { 0.03, 0.0 }, new[] { 0.05, 0.07 }, new[] { 0.1, 0.13 }, new[] { 0.12, 0.2 }, new[] { 0.17, 0.24 }, new[] { 0.17, 0.33 }, new[] { 0, 0.36 } }, _ => new[] { new[] { 0, 0.0 }, new[] { 0.05, 0.02 }, new[] { 0.09, 0.09 }, new[] { 0.2, 0.15 }, new[] { 0.24, 0.17 }, new[] { 0.24, 0.27 }, new[] { 0, 0.3 } }
        };
        private void Moulures()
        {
            if (f.type is TypeBatiment.Reserve or TypeBatiment.Abri or TypeBatiment.Annexe) return; int n = f.niveaux.Count; double coupe = f.Haut; if (f.niveaux[n - 1].contour != null) coupe = f.niveaux[n - 1].bas; int blanc = Palette.De(Palette.Murs, "blanc")[hachage % 3], t = f.style is StyleArchi.Italien or StyleArchi.ArtDeco ? blanc : f.niveaux[0].teinte;
            var vus = new List<List<Pan>>(); List<Pan> suite = null; int nb = f.contour.Count; bool Vu(int i) => Principal(i) || f.ouvertures.Any(x => x.mur == i && x.niveau == 0 && x.entour != "" );
            for (int i = 0; i < nb; i++) { if (!Vu(i)) { suite = null; continue; } var p = new Pan { index = i, a = f.contour[i], b = f.contour[(i + 1) % nb] }; if (suite == null) vus.Add(suite = new List<Pan>()); suite.Add(p); } if (vus.Count > 1 && Vu(0) && Vu(nb - 1)) { vus[vus.Count - 1].AddRange(vus[0]); vus.RemoveAt(0); }
            foreach (var l in vus)
            {
                if (f.corniche != "") Balayer(l, coupe - 0.12, Profil(f.corniche), Matieres.Moulure, t, null, true);
                if (f.bandeau != "" && n > 1) for (int e = 1; e <= dernierCommun; e++) if (e == 1 || f.style is StyleArchi.Italien or StyleArchi.ArtDeco) Balayer(l, f.niveaux[e].bas - 0.22, Profil(f.bandeau), f.bandeau == "Tiled20" ? Matieres.Carreaux : Matieres.Moulure, f.bandeau == "Tiled20" ? 255 : t, null, false);
            }
            // Le soubassement dépasse de 3 cm, sauf devant les portes
            if (f.soubassement > 0) for (int i = 0; i < nb; i++) { var p = new Pan { index = i, a = f.contour[i], b = f.contour[(i + 1) % nb] }; if (p.L < 0.5 || !Vu(i)) continue; double s = 0; int mat = Socle(), ts = mat is Matieres.Pierre or Matieres.Carreaux ? 255 : f.teinteSoubassement; foreach (var v in f.ouvertures.Where(v => v.mur == i && v.niveau == 0 && v.appui < f.soubassement).OrderBy(v => v.s)) { double a = v.s - v.Largeur * 0.5 - (v.entour != "" ? 0.35 : 0.02); if (a - s > 0.1) Boite(r.murs, p, s, a, -Sous, f.soubassement, 0, 0.03, mat, ts, "ab", 0.8); s = v.s + v.Largeur * 0.5 + (v.entour != "" ? 0.35 : 0.02); } if (p.L - s > 0.1) Boite(r.murs, p, s, p.L, -Sous, f.soubassement, 0, 0.03, mat, ts, "ab", 0.8); }
            if (f.angle != "") for (int i = 0; i < nb; i++) { var p = new Pan { index = i, a = f.contour[i], b = f.contour[(i + 1) % nb] }; var q = new Pan { index = (i + nb - 1) % nb, a = f.contour[(i + nb - 1) % nb], b = f.contour[i] }; if (!(Vu(i) || Vu(q.index)) || !f.coins.Contains(i)) continue; for (double y = 0; y + 1.5 < coupe; y += 3) r.pieces.Add(new PieceAPoser { modele = "FACADE_Corner_" + f.angle, role = "angle", x = p.a.x - o.x, z = p.a.z - o.z, y = y0 + y, angle = Azimut(q.N), longueur = Math.Min(3, coupe - 0.15 - y) / 3, valeur = Teinte(t) }); }
        }

        private void Balayer(List<Pan> l, double y, double[][] profil, int mat, int teinte, object _, bool corniche)
        {
            foreach (var m in new[] { r.murs, r.simple })
            {
                var pr = m == r.murs ? profil : new[] { profil[0], new[] { profil.Max(q => q[0]), profil[0][1] }, new[] { profil.Max(q => q[0]), profil[profil.Length - 1][1] }, profil[profil.Length - 1] }; double fait = 0;
                for (int k = 0; k < l.Count; k++)
                {
                    var p = l[k]; double L = p.L; double T(Pan v, bool debut, double d) { if (v == null) return 0; double c = P2.Croix(debut ? v.U : p.U, debut ? p.U : v.U), q = P2.Produit(v.U, p.U); if (Math.Abs(c) < 0.02 || q < -0.7) return 0; return d * Math.Tan(Math.Atan2(c, q) * 0.5); }
                    Pan avant = k > 0 ? l[k - 1] : null, apres = k < l.Count - 1 ? l[k + 1] : null;
                    for (int i = 1; i < pr.Length; i++)
                    {
                        double[] a = pr[i - 1], b = pr[i]; double nd = b[1] - a[1], ny = -(b[0] - a[0]), v0 = i * 0.07, v1 = v0 + Math.Sqrt(nd * nd + ny * ny); P2 n = p.N;
                        int A = V(m, p, -T(avant, true, a[0]), a[0], y + a[1], 0, nd, ny, mat, teinte, fait, v0, 0, 0, 0.6), B = V(m, p, -T(avant, true, b[0]), b[0], y + b[1], 0, nd, ny, mat, teinte, fait, v1, 0, 0, 0.6), C = V(m, p, L + T(apres, false, b[0]), b[0], y + b[1], 0, nd, ny, mat, teinte, fait + L, v1, 0, 0, 0.6), D = V(m, p, L + T(apres, false, a[0]), a[0], y + a[1], 0, nd, ny, mat, teinte, fait + L, v0, 0, 0, 0.6);
                        m.TVers(A, B, C, n.x * nd, ny, n.z * nd); m.TVers(A, C, D, n.x * nd, ny, n.z * nd);
                    }
                    // Les bouts sont fermés
                    foreach (bool debut in new[] { true, false }) if ((debut ? avant : apres) == null) { double s = debut ? 0 : L, nu = debut ? -1 : 1; int c0 = V(m, p, s, pr[0][0], y + pr[0][1], nu, 0, 0, mat, teinte, 0, 0); int prec = -1; for (int i = 1; i < pr.Length; i++) { int q = V(m, p, s, pr[i][0], y + pr[i][1], nu, 0, 0, mat, teinte, pr[i][0], pr[i][1]); if (prec >= 0) { P2 u = p.U * nu; m.TVers(c0, prec, q, u.x, 0, u.z); } prec = q; } }
                    fait += L;
                }
            }
        }

        // ----- Balcons -----
        private void Balcon(Balcon b)
        {
            var p = Le(b.mur, b.niveau); double y = f.niveaux[b.niveau].bas, l = b.s1 - b.s0; int garde = f.ferronnerie; bool plein = b.garde is "Masonry" or "Claustra" or "LowWallBars" or "Balusters"; int teinteGarde = plein ? f.niveaux[b.niveau].teinte : garde;
            if (b.profondeur <= 0) { int k0 = Math.Max(1, (int)Math.Round(l / 0.5)); Rang("RAIL_" + b.garde, p, b.s0, b.s1, 0.05, y, k0, "garde-corps", garde); Face(r.simple, p, b.s0, b.s1, y, y + 1, 0.05, Matieres.Metal, 128 + garde); return; }
            double d = b.profondeur; int beton = f.niveaux[Math.Min(b.niveau, f.niveaux.Count - 1)].teinte; const double ep = 0.16; foreach (var m in new[] { r.murs, r.simple, r.collision }) Boite(m, p, b.s0, b.s1, y - 0.02 - ep, y - 0.02, 0, d, Matieres.Beton, m == r.collision ? 0 : beton, "a", 0.9);
            Boite(r.volume, p, b.s0, b.s1, y - 0.2, y + 0.85, 0, d, plein ? Matieres.Enduit(f.niveaux[0].enduit) : Matieres.Metal, plein ? beton : 251, "a"); double h = f.niveaux[b.niveau].hauteur;
            if (b.ferme) { Fermer(b, p, y, h, d); Boite(r.collision, p, b.s0, b.s1, y, y + h - 0.3, 0, d, 0, 0, "ab"); return; }
            foreach (var (s0, s1, d0, d1) in new[] { (b.s0, b.s1, d - 0.08, d), (b.s0, b.s0 + 0.08, 0.0, d), (b.s1 - 0.08, b.s1, 0.0, d) }) Boite(r.collision, p, s0, s1, y - 0.02, y + 1, d0, d1, 0, 0, "b");
            int k = Math.Max(1, (int)Math.Round(l / 0.5)); double retrait = plein ? 0.1 : 0.05; Rang("RAIL_" + b.garde, p, b.s0 + (plein ? 0 : 0.03), b.s1 - (plein ? 0 : 0.03), d - retrait, y - 0.02, k, "garde-corps", teinteGarde);
            // Les deux côtés : le même garde-corps, tourné d'un quart de tour
            int kc = Math.Max(1, (int)Math.Round((d - retrait) / 0.5)); foreach (bool debut in new[] { true, false }) { double s = debut ? b.s0 + retrait : b.s1 - retrait, pas = (d - retrait) / kc; for (int fait = 0; fait < kc;) { int m = Morceau(kc - fait); P2 q = p.a + p.U * s + p.N * ((fait + m * 0.5) * pas); r.pieces.Add(new PieceAPoser { modele = "RAIL_" + b.garde + "*" + m, role = "garde-corps", x = q.x - o.x, z = q.z - o.z, y = y0 + y - 0.02, angle = Azimut(debut ? p.U * -1 : p.U), longueur = pas / 0.5, valeur = Teinte(teinteGarde) }); fait += m; } }
            int mg = plein ? Matieres.Enduit(f.niveaux[0].enduit) : Matieres.Metal, tg = plein ? beton : 128 + garde; if (plein) Boite(r.simple, p, b.s0, b.s1, y, y + 0.95, d - 0.12, d, mg, tg, "b"); else { Face(r.simple, p, b.s0, b.s1, y, y + 1, d - 0.05, mg, tg); }
            if (b.forme == "consoles") { int nc = Math.Max(2, (int)Math.Round(l / 1.6) + 1); for (int i = 0; i < nc; i++) { double s = b.s0 + 0.2 + (l - 0.4) * i / (nc - 1); P2 q = p.a + p.U * s; r.pieces.Add(new PieceAPoser { modele = d > 0.95 ? "FACADE_Console_Carved_L" : "FACADE_Console_Carved_S", role = "console", x = q.x - o.x, z = q.z - o.z, y = y0 + y - 0.02 - ep, angle = Azimut(p.N), valeur = Teinte(f.style is StyleArchi.Italien or StyleArchi.ArtDeco ? Palette.De(Palette.Murs, "blanc")[hachage % 3] : beton) }); } }
            else if (b.forme == "joues") foreach (var m in new[] { r.murs, r.simple, r.collision }) { Boite(m, p, b.s0 - 0.1, b.s0, y - 0.2, y + h - 0.25, 0, d + 0.03, Matieres.Enduit(f.niveaux[0].enduit), m == r.collision ? 0 : beton, "a"); Boite(m, p, b.s1, b.s1 + 0.1, y - 0.2, y + h - 0.25, 0, d + 0.03, Matieres.Enduit(f.niveaux[0].enduit), m == r.collision ? 0 : beton, "a"); }
            // Ce qu'on y a posé
            string quoi = b.contenu; double sv = b.s0 + 0.45; if (quoi == "") return; P2 v = p.a + p.U * (quoi is "linge" or "tapis" ? (b.s0 + b.s1) * 0.5 : sv) + p.N * (quoi is "linge" or "tapis" or "plantes" ? d - 0.02 : d * 0.5); r.pieces.Add(new PieceAPoser { modele = quoi == "gaz" ? "DET_GasBottle" : quoi == "plantes" ? "DET_Planter_Box" : "vie:" + quoi, role = "balcon", x = v.x - o.x, z = v.z - o.z, y = y0 + y + (quoi == "plantes" ? 0.55 : quoi is "linge" or "tapis" ? 1 : 0), angle = Azimut(p.N), valeur = Teinte(garde, hachage & 15) });
        }
        /// <summary>Un balcon fermé après coup : une allège, des montants, et des vitres, des panneaux ou des canisses.</summary>
        private void Fermer(Balcon b, Pan p, double y, double h, double d)
        {
            double bas = y - 0.02, allege = y + 0.95, haut = y + h - 0.32; int mat = b.contenu == "canisses" ? Matieres.Canisse : b.contenu == "aluminium" ? Matieres.Alu : Matieres.Enduit(f.niveaux[0].enduit), t = b.contenu == "vitres" ? f.niveaux[b.niveau].teinte : 255, montant = Palette.De(Palette.Menuiseries, "alu")[hachage % 2];
            foreach (var m in new[] { r.murs, r.simple }) { Boite(m, p, b.s0, b.s1, bas, allege, 0, d, mat, t, "ab"); Boite(m, p, b.s0 - 0.03, b.s1 + 0.03, haut, haut + 0.09, 0, d + 0.06, Matieres.Tole, 255, "a"); if (b.contenu == "canisses") Boite(m, p, b.s0, b.s1, allege, haut, 0, d, mat, 255, "abh"); }
            if (b.contenu == "canisses") return; int n = Math.Max(2, (int)Math.Round((b.s1 - b.s0) / 0.9)); double pas = (b.s1 - b.s0) / n; for (int i = 0; i <= n; i++) { double s = Geo.Borne(b.s0 + i * pas, b.s0 + 0.025, b.s1 - 0.025); Boite(r.murs, p, s - 0.025, s + 0.025, allege, haut, d - 0.05, d + 0.005, Matieres.Alu, 128 + montant, "b"); }
            var v = new Ouverture { mur = b.mur, niveau = b.niveau, s = (b.s0 + b.s1) * 0.5, taille = "WXL", piece = "sejour", teinte = montant, logement = f.ouvertures.Where(x => x.mur == b.mur && x.niveau == b.niveau && x.s > b.s0 && x.s < b.s1).Select(x => x.logement).DefaultIfEmpty(-1).First() }; foreach (var m in new[] { r.vitres, r.simpleVitres }) { Vitre(m, p, v, b.s0 + 0.02, b.s1 - 0.02, allege, haut, d - 0.02); foreach (bool debut in new[] { true, false }) { var q = new Pan { a = p.a + p.U * (debut ? b.s0 : b.s1) + p.N * (debut ? d : 0), b = p.a + p.U * (debut ? b.s0 : b.s1) + p.N * (debut ? 0 : d) }; if (debut) q = new Pan { a = p.a + p.U * b.s0, b = p.a + p.U * b.s0 + p.N * d }; else q = new Pan { a = p.a + p.U * b.s1 + p.N * d, b = p.a + p.U * b.s1 }; Vitre(m, q, v, 0.02, d - 0.03, allege, haut, -0.02); } }
        }

        // ----- Les pièces des ouvertures -----
        private void Ouvertures()
        {
            for (int i = 0; i < f.ouvertures.Count; i++)
            {
                var v = f.ouvertures[i]; if (v.etat == "muree") continue; var p = Le(v.mur, v.niveau); P2 q = p.a + p.U * v.s; double y = f.niveaux[v.niveau].bas + v.appui, az = Azimut(p.N); void Mettre(string modele, string role, int teinte, bool vitre = false, double dehors = 0, double monte = 0) => r.pieces.Add(new PieceAPoser { modele = modele, role = role, x = q.x + p.N.x * dehors - o.x, z = q.z + p.N.z * dehors - o.z, y = y0 + y + monte, angle = az + (role == "cadre" ? v.angle : 0), valeur = vitre ? ValeurVitre(v) : Teinte(teinte), vitre = vitre, ouverture = i }); string t = v.taille;
                if (v.Vehicule) Mettre(CatalogueDeBase.Modele("garage", v.cadre, t, "Closed"), "garage", v.teinte); else if (v.Commerce) { Vitrine(p, v); Mettre(CatalogueDeBase.Modele("vitrine", v.cadre, t, v.volet == "Closed" ? "Closed" : "Open"), "rideau", v.teinte); }
                else if (v.Porte) Mettre(CatalogueDeBase.Modele("porte", v.cadre, t), "porte", v.teinte); else Mettre(CatalogueDeBase.Modele("cadre", v.cadre, t), "cadre", v.teinte);
                if (v.entour != "") Mettre(CatalogueDeBase.Modele("entour", v.entour, t), "entour", f.style is StyleArchi.Italien or StyleArchi.ArtDeco ? Palette.De(Palette.Murs, "blanc")[hachage % 3] : f.niveaux[v.niveau].teinte, false, 0, v.PorteFenetre || v.Porte ? 0 : 0); if (v.grille != "") Mettre(CatalogueDeBase.Modele("grille", v.grille, t), "grille", f.ferronnerie); if (v.volet.Contains("/")) { var k = v.volet.Split('/'); Mettre(CatalogueDeBase.Modele("volet", k[0], t, k[1]), "volet", v.teinte); }
                // Une à trois marches si le trottoir est plus bas que le seuil
                if (v.niveau == 0 && (v.Porte || v.Commerce) && sol != null) { double bas = sol(q + p.N * 0.5) - y0; int n = (int)Math.Ceiling((-bas - 0.05) / 0.18); if (n > 0 && n <= 4) for (int k = 0; k < n; k++) { double h = bas + (-bas) * (k + 1) / (n + 1.0), prof = 0.3 * (n - k); foreach (var m in new[] { r.murs, r.collision }) Boite(m, p, v.s - v.Largeur * 0.5 - 0.1, v.s + v.Largeur * 0.5 + 0.1, bas - 0.15, h, 0, prof, Matieres.Beton, 255, "ab", 0.9); } }
            }
        }
        /// <summary>Une vitrine : soubassement, montants, une porte vitrée d'un côté. La bibliothèque n'en a pas.</summary>
        private void Vitrine(Pan p, Ouverture v)
        {
            double y = f.niveaux[v.niveau].bas, s0 = v.s - v.Largeur * 0.5, s1 = v.s + v.Largeur * 0.5, h = v.Hauteur, d = -0.17; bool droite = HasardStable.Chance(f.id, "vitrine/porte" + (int)(v.s * 10), 0.5); double porte = 0.95, a = droite ? s1 - porte : s0 + porte; int t = 128 + v.teinte; var m = r.murs;
            void B(double x0, double x1, double y0_, double y1) => Boite(m, p, x0, x1, y + y0_, y + y1, d - 0.05, d + 0.03, Matieres.Alu, t, "a"); double g0 = droite ? s0 : a, g1 = droite ? a : s1;
            B(s0, s1, h - 0.08, h); B(s0, s0 + 0.05, 0, h - 0.08); B(s1 - 0.05, s1, 0, h - 0.08); B(a - 0.03, a + 0.03, 0, h - 0.08); B(s0, s1, 2.14, 2.2); Boite(m, p, g0, g1, y, y + 0.35, d - 0.1, d + 0.05, Matieres.Beton, 255, "ab", 0.8); B(g0, g1, 0.35, 0.4); double p0 = droite ? a : s0, p1 = droite ? s1 : a; B(p0 + 0.04, p1 - 0.04, 0.02, 0.16); Boite(m, p, droite ? p0 + 0.09 : p1 - 0.12, droite ? p0 + 0.12 : p1 - 0.09, y + 0.85, y + 1.35, d + 0.03, d + 0.08, Matieres.MetalSombre, 255, "");
            Vitre(r.vitres, p, v, g0, g1, y + 0.4, y + h - 0.08, d - 0.01); Vitre(r.vitres, p, v, p0, p1, y + 0.16, y + h - 0.08, d - 0.01);
        }
        private void Pose(Pose p) { double az = p.angle; bool mur = p.role is "climatiseur" or "numero" or "sonnettes" or "compteur" or "boite aux lettres" or "lampe" or "auvent"; r.pieces.Add(new PieceAPoser { modele = p.piece, role = p.role, x = p.x - o.x, z = p.z - o.z, y = y0 + p.y, angle = az, valeur = Teinte(p.role == "piece ajoutee" || p.role == "cage" ? f.niveaux[0].teinte : p.role == "lampe" ? f.ferronnerie : f.menuiserie) });
            if (!mur && p.piece.StartsWith("ROOF_StairRoom") || p.piece.StartsWith("ROOF_Extension")) { double l = p.piece.EndsWith("Room") ? 2.25 : 1.55, q = p.piece == "ROOF_StairRoom_B" ? 1.8 : 1.55; P2 d = new P2(Math.Sin(az * Math.PI / 180), Math.Cos(az * Math.PI / 180)), u = new P2(d.z, -d.x) * -1, c = new P2(p.x, p.z); if (p.piece == "ROOF_Extension_Unfinished") l = 2.2; var pan = new Pan { a = c - u * l - d * q, b = c + u * l - d * q }; Boite(r.volume, pan, 0, l * 2, p.y, p.y + 2.6, -q * 2, 0, Matieres.Enduit(f.niveaux[0].enduit), f.niveaux[0].teinte, "b"); Boite(r.simple, pan, 0, l * 2, p.y, p.y + 2.6, -q * 2, 0, Matieres.Enduit(f.niveaux[0].enduit), f.niveaux[0].teinte, "b"); } }
    }
}
