using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Clipper2Lib;

namespace TunisNoir.Ville
{
    /// <summary>Un point de hauteur posé par l'équipe (Docs/Cartes/points_hauteur.csv). bas : un creux où l'eau s'arrête.</summary>
    public class PointHauteur { public double x, z, h; public bool bas; public string remarque = ""; }

    /// <summary>
    /// hauteur = base + points de l'équipe + profil de la rue + tassement (docs/TERRAIN.md, partie 2). La mer est à 0.
    /// Tout est une fonction de la position : deux carrés de 100 m qui se touchent calculent donc exactement la même hauteur au même point.
    /// </summary>
    public class SolVille
    {
        public const double Caniveau = 0.04, LargeurCaniveau = 0.25, Bombe = 0.02, Maille1 = 2.5, Maille2 = 5, Carre = 100;
        public enum Genre { Route, Pietonne, Trottoir, Rail, Plage, Parc, Parking, Place, Marais, Digue, Cour, Terrain }
        public readonly PlanVille plan; private readonly List<PointHauteur> points; private readonly List<P2> garages;
        public readonly Dictionary<Genre, Paths64> zones = new Dictionary<Genre, Paths64>(); public Paths64 bati, terre, routeCoeur;
        /// <summary>Tout ce qui n'est pas de l'eau.</summary>
        public Paths64 solide;
        /// <summary>La terre ferme hors de La Goulette : une plaine grise et vide, en attendant.</summary>
        public Paths64 dehors;
        /// <summary>Ce qui est peint ou posé sur les rues.</summary>
        public readonly Marquages marquages; private readonly Grille<Marque> marques = new Grille<Marque>(4); private readonly Grille<DosDane> dos = new Grille<DosDane>(8); private readonly Grille<(P2 a, P2 b)> traversees = new Grille<(P2 a, P2 b)>(8);
        private class Milieu { public P2 a, b; public double demi, s0, total; } private readonly Grille<Milieu> milieux = new Grille<Milieu>(8); private Paths64 milieuDroite = new Paths64(), milieuGauche = new Paths64(), pierres = new Paths64(); private readonly List<Paths64> tranches = new List<Paths64>();
        private readonly Bords bordRoute, bordMer, bordPlage, bordTrottoir; private readonly Grille<P2> garage = new Grille<P2>(4);

        public SolVille(PlanVille plan, IEnumerable<PointHauteur> points, IEnumerable<P2> entreesDeGarage = null)
        {
            this.plan = plan; this.points = points.ToList(); garages = (entreesDeGarage ?? new P2[0]).ToList(); foreach (var g in garages) garage.Poser(g, g, g);
            marquages = new Marquages(plan); foreach (var g in marquages.abaisses) garage.Poser(g, g, g); foreach (var m in marquages.marques) { Geo.Boite(new[] { m.a, m.b, m.c, m.d }, out var m0, out var m1); marques.Poser(m0, m1, m); } foreach (var d in marquages.dos) { double e = d.demi + d.longueur; dos.Poser(new P2(d.c.x - e, d.c.z - e), new P2(d.c.x + e, d.c.z + e), d); } foreach (var x in marquages.traversees) traversees.Poser(new P2(Math.Min(x.a.x, x.b.x) - 6, Math.Min(x.a.z, x.b.z) - 6), new P2(Math.Max(x.a.x, x.b.x) + 6, Math.Max(x.a.z, x.b.z) + 6), x);
            terre = Decoupe.Vers(plan.terre); var murs = new Paths64(); foreach (var b in plan.batiments) { murs.Add(Decoupe.Vers(b.contour)); foreach (var c in b.cours) { var q = Decoupe.Vers(c); q.Reverse(); murs.Add(q); } } bati = Decoupe.Union(murs);
            var route = new Paths64(); var pieton = new Paths64(); var bande = new Paths64();
            foreach (var t in plan.troncons)
            {
                if (t.voie.classe == ClasseVoie.Pietonne) { pieton.AddRange(Decoupe.Ruban(new[] { t.ligne }, t.chaussee * 0.5)); continue; }
                route.AddRange(Decoupe.Ruban(new[] { t.ligne }, t.chaussee * 0.5)); if (t.trottoirGauche + t.trottoirDroite > 0) { bande.AddRange(DeCote(t.ligne, t.chaussee * 0.5 + t.trottoirDroite, true)); bande.AddRange(DeCote(t.ligne, t.chaussee * 0.5 + t.trottoirGauche, false)); }
            }
            Paths64 Zone(params string[] g) { var l = new Paths64(); foreach (var z in plan.zones.Where(z => g.Contains(z.genre) && z.contour.Count > 2)) { l.Add(Decoupe.Vers(z.contour)); foreach (var t in z.trous) { var q = Decoupe.Vers(t); if (Clipper.Area(q) > 0) q.Reverse(); l.Add(q); } } return Decoupe.Union(l); }
            var eau = Zone("eau"); var sol = Decoupe.Moins(Decoupe.Union(terre, Zone("digue")), eau); solide = Decoupe.Union(sol); ponts = Tabliers(); var libre = Decoupe.Moins(Decoupe.Union(sol, ponts), bati);
            // Les coins de rue sont arrondis comme les fait un vrai trottoir : on ferme les angles rentrants
            var r = Decoupe.Et(Decoupe.Union(route), libre); r = Arrondir(r, Coin, 22); r = SansLambeaux(Decoupe.Et(r, libre), 0.4); zones[Genre.Route] = Propre(Decoupe.Et(r, libre)); libre = Decoupe.Moins(libre, zones[Genre.Route]);
            var rails = Decoupe.Ruban(plan.rails.Select(x => (IList<P2>)x.ligne), 1.9, EndType.Butt); zones[Genre.Rail] = Propre(Decoupe.Et(Decoupe.Union(rails), libre)); libre = Decoupe.Moins(libre, zones[Genre.Rail]);
            // Même opération pour les trottoirs, avec la rue qu'ils longent : ils tournent au coin au lieu de s'arrêter net
            foreach (var t in plan.troncons) if (t.voie.classe != ClasseVoie.Pietonne && t.trottoirGauche + t.trottoirDroite > 0) bande.AddRange(Decoupe.Ruban(new[] { t.ligne }, t.chaussee * 0.5));
            var bord = Decoupe.Moins(Decoupe.Et(Arrondir(Decoupe.Union(bande), Coin, 30), libre), zones[Genre.Route]);
            // Entre le trottoir et une façade à moins de 1,2 m, il n'y a pas de terre : le trottoir va jusqu'au mur
            var comble = Decoupe.Gonfler(Decoupe.Gonfler(Decoupe.Union(bord, bati), 0.6), -0.6); bord = Decoupe.Et(Decoupe.Union(bord, Decoupe.Et(comble, Decoupe.Gonfler(bord, 1.3))), libre); bord = SansLambeaux(bord, 0.15); zones[Genre.Trottoir] = Propre(Decoupe.Et(bord, libre)); libre = Decoupe.Et(Decoupe.Moins(libre, zones[Genre.Trottoir]), sol);
            void Prendre(Genre g, Paths64 z) { zones[g] = Propre(Decoupe.Et(z, libre)); libre = Decoupe.Moins(libre, zones[g]); }
            Prendre(Genre.Pietonne, Decoupe.Union(pieton)); Prendre(Genre.Plage, Zone("plage")); Prendre(Genre.Digue, Zone("digue")); Prendre(Genre.Parking, Zone("parking")); Prendre(Genre.Place, Zone("place", "quai de gare")); Prendre(Genre.Parc, Zone("parc", "herbe")); Prendre(Genre.Marais, Zone("marais"));
            Prendre(Genre.Cour, Decoupe.Gonfler(bati, 5, JoinType.Round)); zones[Genre.Terrain] = Propre(libre);
            routeCoeur = Decoupe.Gonfler(zones[Genre.Route], -LargeurCaniveau, JoinType.Round);
            bordRoute = new Bords(zones[Genre.Route], 8); bordMer = new Bords(Decoupe.Union(terre), 25); bordPlage = new Bords(zones[Genre.Plage], 25); bordTrottoir = new Bords(zones[Genre.Trottoir], 8);
            Revetir(); Milieux(); Trancher();
            // On ne garde que La Goulette. Coupé en dernier : hauteurs et caniveaux sont ceux de la vraie rue, pas de la coupe
            var ville = ponts.Count == 0 ? plan.Ville : Decoupe.Union(plan.Ville, ponts); dehors = Propre(Decoupe.Moins(solide, ville)); foreach (var g in zones.Keys.ToList()) zones[g] = Propre(Decoupe.Et(zones[g], ville)); routeCoeur = Decoupe.Et(routeCoeur, ville); Culees(); Trouer();
        }

        // ----- Les ponts du canal de Khereddine -----
        /// <summary>Les tabliers, posés d'une rive à l'autre. À part de « solide » : dessous, le canal reste ouvert. Le tracé est réel ; l'épaisseur et les parapets sont provisoires.</summary>
        public readonly Paths64 ponts; /// <summary>L'épaisseur du tablier, moins grande quand le pont est bas : il ne trempe pas.</summary>
        private double Tablier(P2 p) => Math.Max(0.3, Math.Min(0.75, Base(p) - 0.25)); private const double Parapet = 0.95, LargeurParapet = 0.3; private readonly List<(P2 a, P2 b, P2 n)> culees = new List<(P2 a, P2 b, P2 n)>(), parapets = new List<(P2 a, P2 b, P2 n)>(); private readonly List<(P2 p, P2 n, P2 vers)> bouts = new List<(P2 p, P2 n, P2 vers)>();
        private static List<P2> Allonger(List<P2> l, double m) { var r = new List<P2>(l); int n = r.Count - 1; r[0] = l[0] - (l[1] - l[0]).Unite * m; r[n] = l[n] + (l[n] - l[n - 1]).Unite * m; return r; }
        private Paths64 Tabliers()
        {
            var z = new Paths64(); foreach (var t in plan.troncons.Where(t => t.voie.pont && t.voie.classe != ClasseVoie.Pietonne)) { var l = Allonger(t.ligne, 3); z.AddRange(DeCote(l, t.chaussee * 0.5 + t.trottoirDroite + LargeurParapet, true)); z.AddRange(DeCote(l, t.chaussee * 0.5 + t.trottoirGauche + LargeurParapet, false)); }
            z.AddRange(Decoupe.Ruban(plan.rails.Where(x => x.pont).Select(x => (IList<P2>)Allonger(x.ligne, 3)), 1.9 + LargeurParapet, EndType.Butt)); return Decoupe.Union(z);
        }
        /// <summary>Le mur de la rive sous chaque pont, et les parapets au-dessus de l'eau.</summary>
        private void Culees()
        {
            if (ponts.Count == 0) return; var b = Clipper.GetBounds(ponts); bool Dessus(P2 p) { var q = new Point64(L(p.x), L(p.z)); return ponts.Count(c => Clipper.PointInPolygon(q, c) == PointInPolygonResult.IsInside) % 2 == 1; }
            List<P2> Pas(Path64 c) { var r = new List<P2>(); for (int i = 0; i < c.Count; i++) { P2 p = P(c[i]), q = P(c[(i + 1) % c.Count]); int n = Math.Max(1, (int)Math.Ceiling(P2.Distance(p, q))); for (int k = 0; k < n; k++) r.Add(p + (q - p) * ((double)k / n)); } return r; }
            foreach (var c in solide) { for (int i = 0; i < c.Count; i++) { var p0 = c[i]; var q0 = c[(i + 1) % c.Count]; if (Math.Max(p0.X, q0.X) < b.left || Math.Min(p0.X, q0.X) > b.right || Math.Max(p0.Y, q0.Y) < b.top || Math.Min(p0.Y, q0.Y) > b.bottom) continue; P2 p = P(p0), q = P(q0), u = (q - p).Unite; int n = Math.Max(1, (int)Math.Ceiling(P2.Distance(p, q))); for (int k = 0; k < n; k++) { P2 x = p + (q - p) * ((double)k / n), y = p + (q - p) * ((k + 1.0) / n); if (Dessus((x + y) * 0.5)) culees.Add((x, y, u.Droite)); } } }
            foreach (var c in ponts) { var l = Pas(c); int n = l.Count; var eau = new bool[n]; for (int i = 0; i < n; i++) { P2 m = (l[i] + l[(i + 1) % n]) * 0.5; eau[i] = !Solide(m); } for (int i = 0; i < n; i++) { if (!eau[i]) continue; P2 x = l[i], y = l[(i + 1) % n], u = (y - x).Unite; parapets.Add((x, y, u.Droite)); if (!eau[(i + n - 1) % n]) bouts.Add((x, u.Droite, u * -1)); if (!eau[(i + 1) % n]) bouts.Add((y, u.Droite, u)); } }
        }
        private void Ponter(CarreSol c, double x0, double z0)
        {
            bool Ici(P2 p) => p.x >= x0 && p.x < x0 + Carre && p.z >= z0 && p.z < z0 + Carre; if (ponts.Count == 0) return; var boite = new Rect64(L(x0), L(z0), L(x0 + Carre), L(z0 + Carre)); var sous = Clipper.RectClip(boite, ponts); if (sous.Count == 0) return;
            if (!c.mailles.TryGetValue(Genre.Trottoir, out var m)) m = new Maille(); const int mat = Matieres.Bordure; int S(P2 p, double h, P2 n, double y, double u) => m.S(p.x - x0, h, p.z - z0, n.x, y, n.z, u, h, mat, 255); P2 nul = new P2(0, 0);
            void Mur(P2 p, P2 q, double hp, double hq, double bp, double bq, P2 n) { double l = P2.Distance(p, q); int a = S(p, hp, n, 0, 0), b = S(q, hq, n, 0, l), d = S(q, bq, n, 0, l), e = S(p, bp, n, 0, 0); m.TVers(a, b, d, n.x, 0, n.z); m.TVers(a, d, e, n.x, 0, n.z); }
            sous = Decoupe.Moins(sous, solide); for (double x = x0; x < x0 + Carre - 0.01; x += Maille2) for (double z = z0; z < z0 + Carre - 0.01; z += Maille2) { var k = sous.Count == 0 ? sous : Clipper.RectClip(new Rect64(L(x), L(z), L(x + Maille2), L(z + Maille2)), sous); if (k.Count == 0) continue; foreach (var t in Triangles(k)) { int V(Point64 q) { P2 p = P(q); return m.S(p.x - x0, Base(p) - Tablier(p), p.z - z0, 0, -1, 0, p.x, p.z, mat, 255); } m.TVers(V(t[0]), V(t[1]), V(t[2]), 0, -1, 0); } }
            foreach (var (a, b, n) in culees) if (Ici((a + b) * 0.5)) Mur(a, b, Base(a) - 0.1, Base(b) - 0.1, Base(a) - 3.2, Base(b) - 3.2, n);
            foreach (var (a, b, n) in parapets)
            {
                if (!Ici((a + b) * 0.5)) continue; P2 a1 = a - n * LargeurParapet, b1 = b - n * LargeurParapet; double ha = Base(a), hb = Base(b); Mur(a, b, ha + Parapet, hb + Parapet, ha - Tablier(a), hb - Tablier(b), n); Mur(a1, b1, ha + Parapet, hb + Parapet, ha - 0.2, hb - 0.2, n * -1);
                int s0 = S(a, ha + Parapet, nul, 1, 0), s1 = S(b, hb + Parapet, nul, 1, 1), s2 = S(b1, hb + Parapet, nul, 1, 1), s3 = S(a1, ha + Parapet, nul, 1, 0); m.TVers(s0, s1, s2, 0, 1, 0); m.TVers(s0, s2, s3, 0, 1, 0);
            }
            foreach (var (p, n, vers) in bouts) if (Ici(p)) Mur(p, p - n * LargeurParapet, Base(p) + Parapet, Base(p) + Parapet, Base(p) - 0.2, Base(p) - 0.2, vers);
            if (m.Triangles > 0) c.mailles[Genre.Trottoir] = m;
        }

        // ----- Les carrefours, les ruelles et les ralentisseurs (LA_GOULETTE_ROUTES.md, parties 4, 5 et 9) -----
        /// <summary>Rayon des coins de rue, en ville (m).</summary>
        public const double Coin = 4, DemiCaniveau = 0.25;
        /// <summary>Arrondit les angles rentrants. Un îlot, un terre-plein ou une cour qui serait bouché garde le petit arrondi : plus : l'aire qu'un coin peut gagner au plus, en m².</summary>
        private static Paths64 Arrondir(Paths64 a, double rayon, double plus)
        {
            Paths64 Fermer(double q) => Decoupe.Gonfler(Decoupe.Gonfler(a, q, JoinType.Round), -q, JoinType.Round); var petit = Decoupe.Union(a, Fermer(2.2)); var grand = Decoupe.Union(petit, Fermer(rayon)); const double e2 = Decoupe.Echelle * Decoupe.Echelle; var gagnes = Decoupe.Moins(grand, petit).Where(p => Clipper.Area(p) > 0.002 * e2).ToList();
            var trous = petit.Where(p => Clipper.Area(p) < 0).Select(p => (p, b: Clipper.GetBounds(p), aire: -Clipper.Area(p))).ToList(); var chez = new int[gagnes.Count]; var pris = new double[trous.Count];
            for (int i = 0; i < gagnes.Count; i++) { chez[i] = -1; var g = Clipper.GetBounds(gagnes[i]); long x = 0, y = 0; foreach (var q in gagnes[i]) { x += q.X; y += q.Y; } var m = new Point64(x / gagnes[i].Count, y / gagnes[i].Count); double mieux = double.MaxValue; for (int k = 0; k < trous.Count; k++) { var (p, b, s) = trous[k]; if (s >= mieux || g.left < b.left - 9 || g.right > b.right + 9 || g.top < b.top - 9 || g.bottom > b.bottom + 9 || Clipper.PointInPolygon(m, p) == PointInPolygonResult.IsOutside) continue; mieux = s; chez[i] = k; } if (chez[i] >= 0) pris[chez[i]] += Clipper.Area(gagnes[i]); }
            // On retire ce qui est en trop au lieu d'ajouter ce qui manque : recollés au centimètre, les morceaux laissaient des pointes dans les bordures
            var trop = new Paths64(); for (int i = 0; i < gagnes.Count; i++) if (Clipper.Area(gagnes[i]) >= plus * e2 || chez[i] >= 0 && pris[chez[i]] >= trous[chez[i]].aire * 0.5) trop.Add(gagnes[i]); return trop.Count == 0 ? grand : Decoupe.Union(Decoupe.Moins(grand, Decoupe.Gonfler(trop, 0.02)), a);
        }
        /// <summary>Enlève les bouts plus étroits que 2 × m, sans toucher au reste du contour.</summary>
        private static Paths64 SansLambeaux(Paths64 a, double m)
        {
            var bouts = Decoupe.Moins(a, Decoupe.Gonfler(Decoupe.Ouvrir(a, m), 0.06)).Where(p => Clipper.Area(p) > 0.01 * Decoupe.Echelle * Decoupe.Echelle); var l = new Paths64(bouts); return l.Count == 0 ? a : Decoupe.Moins(a, l);
        }
        /// <summary>Le caniveau au milieu des ruelles sans trottoir : une bande de béton en deux moitiés, pour que le fond soit bien au centre.</summary>
        private void Milieux()
        {
            foreach (var t in plan.troncons.Where(t => t.centre))
            {
                var l = new List<P2>(t.ligne); if (t.decale != 0) for (int i = 0; i < l.Count; i++) l[i] = t.ligne[i] + (t.ligne[Math.Min(l.Count - 1, i + 1)] - t.ligne[Math.Max(0, i - 1)]).Unite.Droite * t.decale; milieuDroite.AddRange(DeCote(l, DemiCaniveau, true)); milieuGauche.AddRange(DeCote(l, DemiCaniveau, false));
                double total = 0, s = 0; for (int i = 1; i < l.Count; i++) total += P2.Distance(l[i - 1], l[i]); for (int i = 1; i < l.Count; i++) { P2 a = l[i - 1], b = l[i]; double e = t.chaussee * 0.5 + 1; milieux.Poser(new P2(Math.Min(a.x, b.x) - e, Math.Min(a.z, b.z) - e), new P2(Math.Max(a.x, b.x) + e, Math.Max(a.z, b.z) + e), new Milieu { a = a, b = b, demi = t.chaussee * 0.5 + Math.Abs(t.decale), s0 = s, total = total }); s += P2.Distance(a, b); }
            }
            if (milieuDroite.Count == 0) return; var autres = Decoupe.Union(plan.troncons.Where(t => !t.voie.pont && !t.centre && t.voie.classe != ClasseVoie.Pietonne).Select(t => Decoupe.Ruban(new[] { t.ligne }, t.chaussee * 0.5)).Aggregate(new Paths64(), (a, x) => { a.AddRange(x); return a; })); milieuDroite = Decoupe.Moins(Decoupe.Union(milieuDroite), autres); milieuGauche = Decoupe.Moins(Decoupe.Moins(Decoupe.Union(milieuGauche), autres), milieuDroite);
        }
        /// <summary>Un ralentisseur a besoin de sommets rapprochés : la chaussée y est coupée en tranches, et le long de son axe, un mètre avant et après compris. Sans l'axe, le bombé de la rue s'affaissait autour de la bosse. Deux morceaux voisins ne sont jamais dans le même groupe.</summary>
        private void Trancher()
        {
            const int n = 8; for (int groupe = 0; groupe < 4; groupe++) { var z = new Paths64(); foreach (var d in marquages.dos) for (int k = groupe / 2 - 2; k < n + 2; k += 2) { double S(int i) => (Math.Min(n, Math.Max(0, i)) / (double)n - 0.5) * d.longueur + (i < 0 ? i * 0.5 : i > n ? (i - n) * 0.5 : 0); double s0 = S(k), s1 = S(k + 1); P2 w = d.u.Droite * ((d.demi + 0.5) * (groupe % 2 == 0 ? 1 : -1)); z.Add(Oriente(Decoupe.Vers(new List<P2> { d.c + d.u * s0, d.c + d.u * s1, d.c + d.u * s1 + w, d.c + d.u * s0 + w }))); } if (z.Count > 0) tranches.Add(z); }
        }
        private double Dos(P2 p) { double h = 0; foreach (var d in dos.Autour(p, 0.01)) { P2 q = p - d.c; double s = P2.Produit(q, d.u) / d.longueur + 0.5; if (s <= 0 || s >= 1 || Math.Abs(P2.Produit(q, d.u.Droite)) > d.demi + 0.5) continue; double k = Math.Sin(Math.PI * s); h = Math.Max(h, d.hauteur * k * k); } return h; }

        // ----- Ce que les documents disent des rues : pavés, béton, bordures peintes, bitume usé, nids-de-poule -----
        /// <summary>Un nid-de-poule : un vrai creux, tenu dans une seule maille de la chaussée. fond en mètres.</summary>
        public class Trou { public P2 c; public double r, fond, a, b; public string rue; }
        public readonly List<Trou> trous = new List<Trou>(); private readonly Grille<Trou> trou = new Grille<Trou>(4); private readonly Dictionary<(int, int), Trou> percees = new Dictionary<(int, int), Trou>();
        private class Etat { public P2 a, b; public double demi, s0; public MesureDeRue m; }
        private readonly Grille<Etat> etats = new Grille<Etat>(10); private Paths64 paves = new Paths64(), betons = new Paths64(), bitumes = new Paths64(), peintes = new Paths64();

        private void Revetir()
        {
            var fin = new Dictionary<long, double>(); var coulees = new HashSet<Troncon>(); Paths64 Bandes(Troncon t, double plus) { var l = new Paths64(); l.AddRange(DeCote(t.ligne, t.chaussee * 0.5 + t.trottoirDroite + plus, true)); l.AddRange(DeCote(t.ligne, t.chaussee * 0.5 + t.trottoirGauche + plus, false)); return l; }
            foreach (var t in plan.troncons.Where(t => !t.voie.pont))
            {
                var m = t.voie.mesure; string sol = m != null && m.sol != "" ? m.sol : t.voie.revetement switch { "asphalt" => "bitume", "concrete" => "béton", _ => "" };
                if (t.voie.classe == ClasseVoie.Pietonne) { if (sol == "béton") betons.AddRange(Decoupe.Ruban(new[] { t.ligne }, t.chaussee * 0.5 + 0.1)); else if (sol == "bitume") bitumes.AddRange(Decoupe.Ruban(new[] { t.ligne }, t.chaussee * 0.5 + 0.1)); }
                else if (sol == "béton") coulees.Add(t);
                if (m == null) continue;
                if (m.trottoirEn == "autobloquant") paves.AddRange(Bandes(t, 1.4)); if (m.bordurePeinte) peintes.AddRange(Decoupe.Ruban(new[] { t.ligne }, t.chaussee * 0.5 + 0.9, EndType.Butt));
                fin.TryGetValue(t.voie.id, out double s); for (int i = 1; i < t.ligne.Count; i++) { P2 a = t.ligne[i - 1], b = t.ligne[i]; double e = t.chaussee * 0.5 + 4; etats.Poser(new P2(Math.Min(a.x, b.x) - e, Math.Min(a.z, b.z) - e), new P2(Math.Max(a.x, b.x) + e, Math.Max(a.z, b.z) + e), new Etat { a = a, b = b, demi = t.chaussee * 0.5, s0 = s, m = m }); s += P2.Distance(a, b); } fin[t.voie.id] = s;
            }
            // Une rue en béton s'arrête au bord des rues en bitume qu'elle croise
            if (coulees.Count > 0) { var autres = plan.troncons.Where(t => !t.voie.pont && t.voie.classe != ClasseVoie.Pietonne && !coulees.Contains(t) && coulees.Any(c => c.ligne.Any(p => t.ligne.Any(q => P2.Distance(p, q) < 12)))).Select(t => Decoupe.Ruban(new[] { t.ligne }, t.chaussee * 0.5)).ToList(); var b = Decoupe.Union(coulees.Select(t => Decoupe.Ruban(new[] { t.ligne }, t.chaussee * 0.5 + 0.1)).Aggregate(new Paths64(), (a, x) => { a.AddRange(x); return a; })); foreach (var a in autres) b = Decoupe.Moins(b, a); betons.AddRange(b); }
            paves = Decoupe.Union(paves); betons = Decoupe.Union(betons); bitumes = Decoupe.Moins(Decoupe.Union(bitumes), betons);
            // La pierre de la bordure, large de 16 cm, seulement là où elle est peinte
            pierres = Decoupe.Et(zones[Genre.Trottoir], Decoupe.Gonfler(zones[Genre.Route], 0.15, JoinType.Round)); peintes = Decoupe.Et(Decoupe.Union(peintes), pierres);
        }
        /// <summary>De 0, bitume neuf, à 1, fissuré partout.</summary>
        public double Usure(P2 p)
        {
            double s = 0, w = 0, k = 0; foreach (var e in etats.Autour(p, 0.01)) { double u = 1 - Geo.Passage(e.demi, e.demi + 4, Geo.Ecart(e.a, e.b, p)); if (u <= 0) continue; double v = e.m.Usure; if (e.m.vers is P2 q) v = Geo.Entre(v, MesureDeRue.Ordinaire, Geo.Passage(30, 60, P2.Distance(p, q))); s += u * v; w += u; k = Math.Max(k, u); }
            return w > 0 ? Geo.Entre(MesureDeRue.Ordinaire, s / w, k) : MesureDeRue.Ordinaire;
        }
        /// <summary>Le chemin le long de la rue à la bordure peinte la plus proche : les bandes rouges et blanches se suivent d'un bout à l'autre.</summary>
        private bool Peinte(P2 p, out double chemin) { double m = double.MaxValue; chemin = 0; foreach (var e in etats.Autour(p, 0.01)) { if (!e.m.bordurePeinte) continue; P2 q = Geo.PlusProche(e.a, e.b, p, out _); double d = P2.Distance(p, q); if (d < e.demi + 0.95 && d < m) { m = d; chemin = e.s0 + P2.Distance(e.a, q); } } return m < double.MaxValue; }

        /// <summary>Les nids-de-poule des rues abîmées : sous le passage des roues, à 7 m au moins l'un de l'autre, toujours les mêmes.</summary>
        private void Trouer()
        {
            foreach (var g in plan.troncons.Where(t => !t.voie.pont && t.voie.classe != ClasseVoie.Pietonne && t.voie.mesure is { trous: > 0 }).GroupBy(t => t.voie.mesure))
            {
                var choix = new List<(double rang, P2 p, long id)>(); foreach (var t in g) { double s = 0; int k = 0; for (int i = 1; i < t.ligne.Count; i++) { P2 a = t.ligne[i - 1], d = t.ligne[i] - a; double l = d.Longueur; P2 u = d.Unite; for (; s < l; s += 0.6, k++) { double cote = HasardStable.Entre(t.Id, "trou/cote/" + k, t.chaussee < 4.5 ? 0 : 0.14, 0.34) * t.chaussee * (HasardStable.Chance(t.Id, "trou/gauche/" + k, 0.5) ? -1 : 1); P2 p = a + u * s + u.Droite * cote; if (g.Key.vers is P2 v && P2.Distance(p, v) > 60) continue; choix.Add((HasardStable.Tirage(t.Id, "trou/" + k), p, t.Id * 1000 + k)); } s -= l; } }
                int reste = g.Key.trous; foreach (var (_, p, id) in choix.OrderBy(c => c.rang).ThenBy(c => c.id))
                {
                    if (reste == 0) break; if (trou.Autour(p, 8).Any(o => P2.Distance(o.c, p) < 7)) continue; int i = (int)Math.Floor(p.x / Maille1), j = (int)Math.Floor(p.z / Maille1); if (percees.ContainsKey((i, j))) continue;
                    var carre = new Rect64(L(i * Maille1), L(j * Maille1), L((i + 1) * Maille1), L((j + 1) * Maille1)); if (Decoupe.Aire(Clipper.RectClip(carre, routeCoeur)) < Maille1 * Maille1 - 1e-4) continue;
                    double r = HasardStable.Entre(id, "rayon", 0.36, 0.72), jeu = Maille1 * 0.5 - 0.22 - r * 1.32; P2 c = new P2((i + 0.5) * Maille1 + Geo.Borne(p.x - (i + 0.5) * Maille1, -jeu, jeu), (j + 0.5) * Maille1 + Geo.Borne(p.z - (j + 0.5) * Maille1, -jeu, jeu));
                    var n = new Trou { c = c, r = r, fond = HasardStable.Entre(id, "fond", 0.035, 0.06), a = HasardStable.Entre(id, "a", 0, 6.28), b = HasardStable.Entre(id, "b", 0, 6.28), rue = g.Key.rue }; trous.Add(n); percees[(i, j)] = n; trou.Poser(new P2(c.x - r * 1.4, c.z - r * 1.4), new P2(c.x + r * 1.4, c.z + r * 1.4), n); reste--;
                }
            }
        }
        /// <summary>De combien le bitume est enfoncé ici, en mètres. dedans : de 0 au bord à 1 au fond.</summary>
        public double Enfonce(P2 p, out double dedans)
        {
            double h = 0; dedans = 0; foreach (var t in trou.Autour(p, 0.01)) { P2 d = p - t.c; double l = d.Longueur; if (l > t.r * 1.32) continue; double a = Math.Atan2(d.z, d.x), r = t.r * (1 + 0.15 * Math.Sin(2 * a + t.a) + 0.1 * Math.Sin(3 * a + t.b) + 0.06 * Math.Sin(5 * a + t.a + t.b)), k = 1 - Geo.Passage(0.5, 1, l / r); if (k > dedans) { dedans = k; h = t.fond * k; } } return h;
        }
        /// <summary>Une zone, coupée selon ce qui la recouvre. loin : sans la pierre des bordures.</summary>
        private IEnumerable<(Paths64 zone, int mat, bool peint)> Morceaux(Genre g, Paths64 z, bool loin)
        {
            // Seulement ce qui est tout près : la ville entière ne passe pas dans chaque découpe
            var boite = Clipper.GetBounds(z); boite = new Rect64(boite.left - 100, boite.top - 100, boite.right + 100, boite.bottom + 100); Paths64 Pres(Paths64 q) => q.Count == 0 ? q : Clipper.RectClip(boite, q); bool Prendre(Paths64 q, out Paths64 b) { b = null; if (z.Count == 0) return false; q = Pres(q); if (q.Count == 0) return false; b = Decoupe.Et(z, q); if (b.Count == 0) return false; z = Decoupe.Moins(z, q); return true; }
            if (g == Genre.Trottoir) { if (!loin) { if (Prendre(peintes, out var b)) yield return (b, Matieres.Bordure, true); if (Prendre(pierres, out b)) yield return (b, Matieres.Bordure, false); } if (Prendre(paves, out var c)) yield return (c, Matieres.Pave, false); }
            else if (g == Genre.Route)
            {
                if (!loin) { if (Prendre(milieuDroite, out var b)) yield return (b, Matieres.CimentSol, false); if (Prendre(milieuGauche, out b)) yield return (b, Matieres.CimentSol, false); foreach (var q in tranches) if (Prendre(q, out b)) { var dur = Decoupe.Et(b, Pres(betons)); if (dur.Count > 0) { yield return (dur, Matieres.CimentSol, false); b = Decoupe.Moins(b, dur); } if (b.Count > 0) yield return (b, Matieres.Bitume, false); } }
                if (Prendre(betons, out var c)) yield return (c, Matieres.CimentSol, false);
            }
            else if (g == Genre.Pietonne) { foreach (var (sol, mat) in new[] { (betons, Matieres.CimentSol), (bitumes, Matieres.BitumeVieux) }) { if (sol.Count == 0) continue; var b = Decoupe.Et(z, sol); if (b.Count == 0) continue; yield return (b, mat, false); z = Decoupe.Moins(z, sol); } }
            if (z.Count > 0) yield return (z, Matiere(g), false);
        }
        private static Paths64 Propre(Paths64 a) { var r = new Paths64(); foreach (var p in Clipper.SimplifyPaths(a, 0.004 * Decoupe.Echelle, true)) if (Math.Abs(Clipper.Area(p)) > 0.05 * Decoupe.Echelle * Decoupe.Echelle) r.Add(p); return r; }
        /// <summary>Une bande d'un seul côté de la ligne.</summary>
        private static Paths64 DeCote(List<P2> l, double large, bool droite)
        {
            var c = new List<P2>(l); for (int i = l.Count - 1; i >= 0; i--) { P2 u = (l[Math.Min(l.Count - 1, i + 1)] - l[Math.Max(0, i - 1)]).Unite; c.Add(l[i] + u.Droite * (droite ? large : -large)); }
            return Decoupe.Union(new Paths64 { Oriente(Decoupe.Vers(c)) });
        }
        private static Path64 Oriente(Path64 p) { if (Clipper.Area(p) < 0) p.Reverse(); return p; }

        /// <summary>Distance au bord d'une zone.</summary>
        public class Bords
        {
            private readonly Grille<(P2 a, P2 b)> g; private readonly double pas; public readonly bool vide;
            public Bords(Paths64 z, double pas) { this.pas = pas; g = new Grille<(P2 a, P2 b)>(pas); vide = z.Count == 0; foreach (var p in z) for (int i = 0; i < p.Count; i++) { P2 a = P(p[i]), b = P(p[(i + 1) % p.Count]); g.Poser(new P2(Math.Min(a.x, b.x), Math.Min(a.z, b.z)), new P2(Math.Max(a.x, b.x), Math.Max(a.z, b.z)), (a, b)); } }
            public double A(P2 p, double max) { if (vide) return max; double m = max; for (double r = pas * 0.5; ; r *= 2) { foreach (var (a, b) in g.Autour(p, Math.Min(r, max))) m = Math.Min(m, Geo.Ecart(a, b, p)); if (m <= r || r >= max) return m; } }
        }
        public static P2 P(Point64 q) => new P2(q.X / Decoupe.Echelle, q.Y / Decoupe.Echelle);

        private List<(Path64 c, Rect64 b, bool plein)> solides; public bool Solide(P2 p) { if (solides == null) solides = solide.Select(c => (c, Clipper.GetBounds(c), Clipper.Area(c) > 0)).ToList(); var q = new Point64(L(p.x), L(p.z)); int n = 0; foreach (var (c, b, plein) in solides) { if (q.X < b.left || q.X > b.right || q.Y < b.top || q.Y > b.bottom) continue; if (Clipper.PointInPolygon(q, c) != PointInPolygonResult.IsOutside) n += plein ? 1 : -1; } return n > 0; }

        // ----- Les hauteurs -----
        /// <summary>Le sol passe doucement d'un point de l'équipe à l'autre.</summary>
        public double Base(P2 p)
        {
            double s = 0, w = 0; foreach (var q in points) { double d2 = (q.x - p.x) * (q.x - p.x) + (q.z - p.z) * (q.z - p.z); if (q.bas) continue; double k = 1 / ((d2 + 4900) * (d2 + 4900)); s += k * q.h; w += k; }
            double h = w > 0 ? s / w : 1; foreach (var q in points) if (q.bas) { double d = Math.Sqrt((q.x - p.x) * (q.x - p.x) + (q.z - p.z) * (q.z - p.z)); if (d < 22) h -= q.h * (1 - Geo.Passage(2, 22, d)); }
            return h;
        }
        /// <summary>±3 cm, à grandes ondes de 5 à 15 m.</summary>
        public static double Tassement(P2 p) => 0.018 * Bruit(p.x / 11, p.z / 11, 1) + 0.012 * Bruit(p.x / 5.5, p.z / 5.5, 2);
        public static double Bruit(double x, double z, int graine)
        {
            int i = (int)Math.Floor(x), j = (int)Math.Floor(z); double u = x - i, v = z - j; u = u * u * u * (u * (u * 6 - 15) + 10); v = v * v * v * (v * (v * 6 - 15) + 10);
            return Geo.Entre(Geo.Entre(Val(i, j, graine), Val(i + 1, j, graine), u), Geo.Entre(Val(i, j + 1, graine), Val(i + 1, j + 1, graine), u), v);
        }
        private static double Val(int i, int j, int g) { unchecked { ulong h = (ulong)(i * 73856093L ^ j * 19349663L ^ g * 83492791L) * 0x9E3779B97F4A7C15UL; h ^= h >> 31; h *= 0xBF58476D1CE4E5B9UL; h ^= h >> 29; return (h & 0xFFFFFF) / (double)0xFFFFFF * 2 - 1; } }

        public double Hauteur(Genre g, P2 p)
        {
            double b = Base(p), t = Tassement(p);
            switch (g)
            {
                case Genre.Route: return Chaussee(p, b, t);
                case Genre.Trottoir: return Trottoir(p, b, t);
                case Genre.Pietonne: return b + t + 0.08;
                case Genre.Rail: return b + 0.05;
                case Genre.Plage: { double d = bordMer.A(p, 200), sec = b + t + 0.1; return Math.Min(sec, 0.04 * d - 0.05 + 0.12 * Geo.Passage(9, 14, d)); }
                case Genre.Digue: return 1.6 + 0.25 * Bruit(p.x / 1.7, p.z / 1.7, 5);
                case Genre.Marais: { double d = bordMer.A(p, 60); return Math.Min(b, 0.35) + 0.12 * Bruit(p.x / 9, p.z / 9, 6) + 0 * d; }
                case Genre.Parc: return b + t + 0.14;
                case Genre.Place: return b + t * 0.5 + 0.15;
                case Genre.Parking: return b + t + 0.02;
                case Genre.Cour: return b + t + 0.1;
                default: { double d = bordMer.A(p, 30); return b + t * 1.6 + 0.08 - 0.5 * (1 - Geo.Passage(0, 6, d)) * (b < 1.8 ? 1 : 0); }
            }
        }
        private double Chaussee(P2 p, double b, double t)
        {
            double d = bordRoute.A(p, 7), h = b + t - Caniveau * (1 - Geo.Passage(0, LargeurCaniveau, d)) + Bombe * Math.Min(d, 6);
            // Une ruelle sans trottoir est en V : l'eau va au milieu
            double k = 0, e = 99; foreach (var m in milieux.Autour(p, 0.01)) { P2 q = Geo.PlusProche(m.a, m.b, p, out _); double x = P2.Distance(p, q); if (x > m.demi + 1) continue; double s = m.s0 + P2.Distance(m.a, q), u = (1 - Geo.Passage(m.demi, m.demi + 1, x)) * Geo.Passage(0, 4, Math.Min(s, m.total - s)); if (u > k + 1e-9 || u > k - 1e-9 && x < e) { k = u; e = x; } }
            if (k > 0) h = Geo.Entre(h, b + t + Bombe * Math.Min(e, 3) - 0.03 * (1 - Geo.Passage(0, DemiCaniveau, e)), k);
            // Au passage du TGM, la route prend la hauteur des rails : la même référence pour le train et la voiture
            double r = 99; foreach (var x in traversees.Autour(p, 0.01)) r = Math.Min(r, Geo.Ecart(x.a, x.b, p)); if (r < 6) h = Geo.Entre(b + 0.05, h, Geo.Passage(1.8, 6, r));
            return h + Dos(p) * Geo.Passage(0.05, 0.6, d) - Enfonce(p, out _);
        }
        private double Trottoir(P2 p, double b, double t)
        {
            // Une bordure T2 : 12 à 15 cm au-dessus du caniveau, qui est lui-même 4 cm plus bas ; jamais tout à fait régulière ; abaissée devant les garages et les passages piétons
            double h = 0.1 + 0.018 * Bruit(p.x / 7.3, p.z / 7.3, 3), k = 0; foreach (var g in garage.Autour(p, 4.2)) k = Math.Max(k, 1 - Geo.Passage(1.7, 3.2, P2.Distance(g, p))); h = Geo.Entre(h, 0.03, k);
            return b + t * 0.6 + h + 0.012 * Math.Min(bordRoute.A(p, 4), 4);
        }
        public double Hauteur(P2 p) => Hauteur(GenreEn(p) ?? Genre.Cour, p);
        /// <summary>Le sol fini du rez-de-chaussée : 4 cm au-dessus du trottoir devant l'entrée, jamais sous le terrain.</summary>
        public double Seuil(FicheBatiment f)
        {
            var murs = f.Murs(); var portes = f.ouvertures.Where(o => o.niveau == 0 && (o.Porte || o.Commerce || o.Vehicule) && o.mur < murs.Count).ToList(); double h = double.MinValue;
            foreach (var o in portes.OrderBy(o => o.piece == "hall" ? 0 : 1).ThenBy(o => o.mur).ThenBy(o => o.s).Take(6)) { var m = murs[o.mur]; P2 u = (m.b - m.a).Unite; h = Math.Max(h, Hauteur(m.a + u * o.s + u.Droite * 0.5)); }
            if (portes.Count == 0) for (int i = 0; i < f.contour.Count; i++) { P2 a = f.contour[i], b = f.contour[(i + 1) % f.contour.Count]; h = Math.Max(h, Hauteur((a + b) * 0.5 + (b - a).Unite.Droite * 0.5)); }
            return h + 0.04;
        }
        /// <summary>La hauteur de la chaussée la plus proche, au bord : sert à savoir jusqu'où descend une bordure.</summary>
        public Genre? GenreEn(P2 p) { var q = new Point64((long)(p.x * Decoupe.Echelle), (long)(p.z * Decoupe.Echelle)); foreach (var z in zones) { int n = 0; foreach (var c in z.Value) { var r = Clipper.PointInPolygon(q, c); if (r == PointInPolygonResult.IsOn) return z.Key; if (r == PointInPolygonResult.IsInside) n += Clipper.Area(c) > 0 ? 1 : -1; } if (n > 0) return z.Key; } return null; }

        // ----- Les maillages, par carrés de 100 m -----
        public class CarreSol
        {
            public int i, j; public Dictionary<Genre, Maille> mailles = new Dictionary<Genre, Maille>();
            /// <summary>marques : peinture et rails, seulement pour l'œil. rampes : un petit chanfrein contre les bordures, seulement pour les collisions.</summary>
            public Maille marques = new Maille(), rampes = new Maille();
        }
        public static int Matiere(Genre g) => g switch { Genre.Route => Matieres.Bitume, Genre.Pietonne => Matieres.Pave, Genre.Trottoir => Matieres.Trottoir, Genre.Rail => Matieres.Rail, Genre.Plage => Matieres.Sable, Genre.Parc => Matieres.Herbe, Genre.Parking => Matieres.BitumeVieux, Genre.Place => Matieres.Dalle, Genre.Marais => Matieres.Marais, Genre.Digue => Matieres.Roche, Genre.Cour => Matieres.CimentSol, _ => Matieres.Terre };

        /// <summary>gros : taille des mailles pour la version vue de loin, sans caniveaux ni bordures. 0 : la vraie.</summary>
        public CarreSol Mailler(int ci, int cj, double gros = 0)
        {
            var c = new CarreSol { i = ci, j = cj }; double x0 = ci * Carre, z0 = cj * Carre; var boite = new Rect64(L(x0), L(z0), L(x0 + Carre), L(z0 + Carre));
            foreach (var kv in zones)
            {
                var m = new Maille(); double pas = gros > 0 ? gros : kv.Key is Genre.Route or Genre.Trottoir or Genre.Pietonne ? Maille1 : Maille2;
                if (kv.Key == Genre.Route && gros <= 0) { var dedans = Clipper.RectClip(boite, routeCoeur); var tout = Clipper.RectClip(boite, kv.Value); foreach (var zone in new[] { dedans, Decoupe.Moins(tout, dedans) }) foreach (var (part, mat, _) in Morceaux(kv.Key, zone, false)) Remplir(m, kv.Key, part, pas, x0, z0, mat); }
                else { var z = Clipper.RectClip(boite, kv.Value); if (z.Count > 0) foreach (var (part, mat, peint) in Morceaux(kv.Key, z, gros > 0)) Remplir(m, kv.Key, part, pas, x0, z0, mat, peint); }
                if (gros <= 0) Coudre(m); if (gros <= 0) Jupe(m, kv.Key, kv.Value, x0, z0, c.rampes);
                if (m.Triangles > 0) c.mailles[kv.Key] = m;
            }
            if (gros <= 0) Ponter(c, x0, z0); if (gros <= 0 && c.mailles.TryGetValue(Genre.Route, out var chaussee)) c.marques = Peindre(chaussee, x0, z0);
            return c;
        }
        /// <summary>Les marques, découpées sur les triangles de la chaussée : elles en suivent chaque pli, 4 mm au-dessus. Ni collision, ni flaque, ni texture qui clignote.</summary>
        private Maille Peindre(Maille r, double x0, double z0)
        {
            var m = new Maille(); const double haut = 0.004; var vus = new HashSet<Marque>(); var u = new List<P2>(); var v = new List<P2>();
            for (int t = 0; t < r.tri.Count; t += 3)
            {
                int i = r.tri[t], j = r.tri[t + 1], k = r.tri[t + 2]; P2 A = new P2(r.p[i * 3] + x0, r.p[i * 3 + 2] + z0), B = new P2(r.p[j * 3] + x0, r.p[j * 3 + 2] + z0), C = new P2(r.p[k * 3] + x0, r.p[k * 3 + 2] + z0); double aire = P2.Croix(B - A, C - A); if (Math.Abs(aire) < 1e-9) continue; vus.Clear();
                foreach (var q in marques.Autour(new P2(Math.Min(A.x, Math.Min(B.x, C.x)), Math.Min(A.z, Math.Min(B.z, C.z))), new P2(Math.Max(A.x, Math.Max(B.x, C.x)), Math.Max(A.z, Math.Max(B.z, C.z)))))
                {
                    if (!vus.Add(q)) continue; u.Clear(); u.Add(A); u.Add(B); u.Add(C); double sens = P2.Croix(q.b - q.a, q.d - q.a) >= 0 ? 1 : -1; for (int c = 0; c < 4 && u.Count > 2; c++) { P2 a = c == 0 ? q.a : c == 1 ? q.b : c == 2 ? q.c : q.d, b = c == 0 ? q.b : c == 1 ? q.c : c == 2 ? q.d : q.a, w = b - a; v.Clear(); for (int n = 0; n < u.Count; n++) { P2 f = u[n], g = u[(n + 1) % u.Count]; double df = P2.Croix(w, f - a) * sens, dg = P2.Croix(w, g - a) * sens; if (df >= 0) v.Add(f); if (df > 0 && dg < 0 || df < 0 && dg > 0) v.Add(f + (g - f) * (df / (df - dg))); } (u, v) = (v, u); }
                    if (u.Count < 3 || Math.Abs(Geo.AireSignee(u)) < 1e-6) continue; int s0 = m.Sommets; foreach (var p in u) { double kb = P2.Croix(p - A, C - A) / aire, kc = P2.Croix(B - A, p - A) / aire, ka = 1 - kb - kc; double N(int o) => ka * r.n[i * 3 + o] + kb * r.n[j * 3 + o] + kc * r.n[k * 3 + o]; double H(int o) => (ka * r.couleur[i * 4 + o] + kb * r.couleur[j * 4 + o] + kc * r.couleur[k * 4 + o]) / 255; m.S(p.x - x0, ka * r.p[i * 3 + 1] + kb * r.p[j * 3 + 1] + kc * r.p[k * 3 + 1] + haut, p.z - z0, N(0), N(1), N(2), p.x, p.z, Matieres.Bitume, (int)q.genre, H(0), H(1), H(2), q.usure); }
                    for (int n = 2; n < u.Count; n++) m.TVers(s0, s0 + n - 1, s0 + n, 0, 1, 0);
                }
            }
            return m;
        }
        /// <summary>La plaine vide autour de la ville, d'un seul tenant, en grandes mailles.</summary>
        public Maille MaillerDehors()
        {
            var tout = new Maille(); if (dehors.Count == 0) return tout; var b = Clipper.GetBounds(dehors); double c = Carre * Decoupe.Echelle; for (int i = (int)Math.Floor(b.left / c); i * c < b.right; i++) for (int j = (int)Math.Floor(b.top / c); j * c < b.bottom; j++)
                {
                    double x0 = i * Carre, z0 = j * Carre; var m = new Maille(); Remplir(m, Genre.Terrain, Clipper.RectClip(new Rect64(L(x0), L(z0), L(x0 + Carre), L(z0 + Carre)), dehors), 50, x0, z0); for (int k = 0; k < m.p.Count; k += 3) { m.p[k] += (float)x0; m.p[k + 2] += (float)z0; } tout.Ajouter(m);
                }
            return tout;
        }
        private static long L(double v) => (long)Math.Round(v * Decoupe.Echelle);

        /// <summary>Un sommet posé au milieu du bord d'un voisin ouvre une fente dès que le sol y plie : on coupe le voisin à cet endroit, à la même hauteur.</summary>
        private static void Coudre(Maille m)
        {
            const double pas = 0.5, pres = 0.003, ecart = 0.004; var g = new Dictionary<(int, int), List<int>>(); (int, int) Case(double x, double z) => ((int)Math.Floor(x / pas), (int)Math.Floor(z / pas)); for (int i = 0; i < m.Sommets; i++) { var k = Case(m.p[i * 3], m.p[i * 3 + 2]); if (!g.TryGetValue(k, out var l)) g[k] = l = new List<int>(); l.Add(i); }
            var sur = new List<(double s, int k)>(); var avant = m.tri.ToArray(); m.tri.Clear();
            // Les sommets posés sur le bord ab, dans l'ordre. Seuls les trois bords d'origine sont regardés, une fois chacun : le travail a une fin
            void Chercher(int a, int b)
            {
                sur.Clear(); double ax = m.p[a * 3], az = m.p[a * 3 + 2], ux = m.p[b * 3] - ax, uz = m.p[b * 3 + 2] - az, l2 = ux * ux + uz * uz, l = Math.Sqrt(l2); if (l < 0.02) return; var (i0, j0) = Case(Math.Min(ax, ax + ux) - pres, Math.Min(az, az + uz) - pres); var (i1, j1) = Case(Math.Max(ax, ax + ux) + pres, Math.Max(az, az + uz) + pres);
                for (int i = i0; i <= i1; i++) for (int j = j0; j <= j1; j++)
                    {
                        if (Math.Abs(((i + 0.5) * pas - ax) * uz - ((j + 0.5) * pas - az) * ux) > (pas * 0.71 + pres) * l || !g.TryGetValue((i, j), out var ici)) continue;
                        foreach (int q in ici) { double x = m.p[q * 3] - ax, z = m.p[q * 3 + 2] - az, s = (x * ux + z * uz) / l2; if (s * l < ecart || (1 - s) * l < ecart || Math.Abs(x * uz - z * ux) > pres * l || Math.Abs(m.p[q * 3 + 1] - (m.p[a * 3 + 1] * (1 - s) + m.p[b * 3 + 1] * s)) is < 0.0003 or > 0.06) continue; sur.Add((s, q)); }
                    }
                if (sur.Count < 2) return; sur.Sort((x, y) => x.s != y.s ? x.s.CompareTo(y.s) : x.k.CompareTo(y.k)); double der = -1; sur.RemoveAll(x => { if (der >= 0 && (x.s - der) * l < ecart) return true; der = x.s; return false; });
            }
            // reste : les bords encore à regarder, 1 pour ab, 2 pour bc, 4 pour ca
            void Couper(int a, int b, int c, int reste)
            {
                if ((reste & 1) == 0) { if (reste == 0) { m.tri.Add(a); m.tri.Add(b); m.tri.Add(c); } else Couper(b, c, a, reste >> 1); return; }
                Chercher(a, b); if (sur.Count == 0) { Couper(a, b, c, reste & 6); return; }
                var points = sur.ToArray(); int p = a; for (int i = 0; i <= points.Length; i++) { bool fin = i == points.Length; int n = fin ? b : m.Entre(a, b, points[i].s, points[i].k); Couper(p, n, c, (i == 0 ? reste & 4 : 0) | (fin ? reste & 2 : 0)); p = n; }
            }
            int plafond = m.Sommets * 8 + 5000; for (int t = 0; t < avant.Length; t += 3) { Couper(avant[t], avant[t + 1], avant[t + 2], 7); if (m.Sommets > plafond) throw new InvalidOperationException("La couture du sol ajoute trop de sommets."); }
        }
        private void Remplir(Maille m, Genre g, Paths64 zone, double pas, double x0, double z0, int sol = -1, bool peint = false)
        {
            if (zone.Count == 0) return; int n = (int)Math.Round(Carre / pas); var sommets = new Dictionary<(long, long), int>(); int mat = sol < 0 ? Matiere(g) : sol; bool bitume = g == Genre.Route || mat == Matieres.BitumeVieux && g == Genre.Pietonne || mat == Matieres.CimentSol && g == Genre.Pietonne;
            int Sommet(Point64 q)
            {
                if (sommets.TryGetValue((q.X, q.Y), out int k)) return k; P2 p = P(q); double h = Hauteur(g, p); const double e = 0.12;
                double dx = (Hauteur(g, new P2(p.x + e, p.z)) - Hauteur(g, new P2(p.x - e, p.z))) / (2 * e), dz = (Hauteur(g, new P2(p.x, p.z + e)) - Hauteur(g, new P2(p.x, p.z - e))) / (2 * e); if (g is Genre.Route or Genre.Trottoir) { dx = Geo.Borne(dx, -0.12, 0.12); dz = Geo.Borne(dz, -0.12, 0.12); }
                double bord = g == Genre.Route ? Math.Min(1, bordRoute.A(p, 4) / 4) : g == Genre.Trottoir ? Math.Min(1, bordTrottoir.A(p, 2) / 2) : g == Genre.Plage ? Math.Min(1, bordMer.A(p, 20) / 20) : 1;
                double creux = 0; if (g == Genre.Route && trous.Count > 0) Enfonce(p, out creux); double u = p.x, v = p.z; if (peint) { Peinte(p, out u); v = bordRoute.A(p, 1); }
                k = m.S(p.x - x0, h, p.z - z0, -dx, 1, -dz, u, v, mat, 255, peint ? 1 : bitume ? Usure(p) : 0, creux, bord, 0); sommets[(q.X, q.Y)] = k; return k;
            }
            for (int i = 0; i < n; i++)
            {
                var colonne = Clipper.RectClip(new Rect64(L(x0 + i * pas), L(z0), L(x0 + (i + 1) * pas), L(z0 + Carre)), zone); if (colonne.Count == 0) continue;
                for (int j = 0; j < n; j++)
                {
                    var cellule = Clipper.RectClip(new Rect64(L(x0 + i * pas), L(z0 + j * pas), L(x0 + (i + 1) * pas), L(z0 + (j + 1) * pas)), colonne); if (cellule.Count == 0) continue;
                    if (g == Genre.Route && pas == Maille1 && percees.Count > 0 && percees.ContainsKey(((int)Math.Round(x0 / pas) + i, (int)Math.Round(z0 / pas) + j)) && Decoupe.Aire(cellule) > pas * pas - 1e-4) { Percer(m, Sommet, x0 + i * pas, z0 + j * pas, pas); continue; }
                    foreach (var t in Triangles(cellule)) m.TVers(Sommet(t[0]), Sommet(t[1]), Sommet(t[2]), 0, 1, 0);
                }
            }
        }
        /// <summary>La maille d'un nid-de-poule : une grille fine au milieu, et seulement les quatre coins au bord. Les voisines ne voient donc aucune différence, et rien ne s'ouvre entre elles.</summary>
        private static void Percer(Maille m, Func<Point64, int> sommet, double x, double z, double pas)
        {
            const int n = 11; const double marge = 0.2; int S(double a, double b) => sommet(new Point64(L(a), L(b))); double p = (pas - 2 * marge) / n; var q = new int[n + 1, n + 1]; for (int i = 0; i <= n; i++) for (int j = 0; j <= n; j++) q[i, j] = S(x + marge + i * p, z + marge + j * p);
            void Vers(int a, int b, int c) => m.TVers(a, b, c, 0, 1, 0); for (int i = 0; i < n; i++) for (int j = 0; j < n; j++) { Vers(q[i, j], q[i + 1, j], q[i + 1, j + 1]); Vers(q[i, j], q[i + 1, j + 1], q[i, j + 1]); }
            int[] coin = { S(x, z), S(x + pas, z), S(x + pas, z + pas), S(x, z + pas) }; const int h = (n + 1) / 2;
            for (int c = 0; c < 4; c++) { int V(int k) => c switch { 0 => q[k, 0], 1 => q[n, k], 2 => q[n - k, n], _ => q[0, n - k] }; int a = coin[c], b = coin[(c + 1) % 4]; for (int k = 0; k < n; k++) Vers(k < h ? a : b, V(k), V(k + 1)); Vers(a, b, V(h)); }
        }
        /// <summary>Un seul contour convexe : en éventail. Sinon, triangulation de Delaunay sous contraintes.</summary>
        public static IEnumerable<Path64> Triangles(Paths64 c)
        {
            if (c.Count == 1 && Convexe(c[0])) { var p = c[0]; for (int i = 2; i < p.Count; i++) if (Aire2(p[0], p[i - 1], p[i]) != 0) yield return new Path64 { p[0], p[i - 1], p[i] }; yield break; }
            var u = Decoupe.Union(c); if (u.Count == 0) yield break; if (u.Count == 1 && Convexe(u[0])) { var p = u[0]; for (int i = 2; i < p.Count; i++) if (Aire2(p[0], p[i - 1], p[i]) != 0) yield return new Path64 { p[0], p[i - 1], p[i] }; yield break; }
            var r = Clipper.Triangulate(u, out var sortie); if (r != TriangulateResult.success) { if (u.Count == 1) foreach (var p in u) foreach (var t in Oreilles(p)) yield return t; yield break; }
            foreach (var t in sortie) if (t.Count == 3) yield return t;
        }
        private static double Aire2(Point64 a, Point64 b, Point64 c) => (double)(b.X - a.X) * (c.Y - a.Y) - (double)(c.X - a.X) * (b.Y - a.Y);
        private static bool Convexe(Path64 p) { int s = 0; for (int i = 0; i < p.Count; i++) { double k = Aire2(p[i], p[(i + 1) % p.Count], p[(i + 2) % p.Count]); if (k == 0) continue; int t = k > 0 ? 1 : -1; if (s == 0) s = t; else if (s != t) return false; } return true; }
        private static IEnumerable<Path64> Oreilles(Path64 q)
        {
            var p = new Path64(q); if (Clipper.Area(p) < 0) p.Reverse();
            for (int garde = 0; p.Count > 3 && garde < 5000; garde++) { bool fait = false; for (int i = 0; i < p.Count && !fait; i++) { Point64 a = p[(i + p.Count - 1) % p.Count], b = p[i], c = p[(i + 1) % p.Count]; if (Aire2(a, b, c) <= 0) { if (Aire2(a, b, c) == 0) { p.RemoveAt(i); fait = true; } continue; } bool ok = true; foreach (var x in p) if (x != a && x != b && x != c && Aire2(a, b, x) >= 0 && Aire2(b, c, x) >= 0 && Aire2(c, a, x) >= 0) { ok = false; break; } if (!ok) continue; yield return new Path64 { a, b, c }; p.RemoveAt(i); fait = true; } if (!fait) yield break; }
            if (p.Count == 3) yield return p;
        }

        /// <summary>Le côté vertical d'une zone plus haute que sa voisine : bordure de trottoir, bord de quai.</summary>
        private void Jupe(Maille m, Genre g, Paths64 zone, double x0, double z0, Maille rampes)
        {
            double fond = g is Genre.Trottoir or Genre.Place or Genre.Parc ? 0.32 : 0.25; int mat = g == Genre.Trottoir || g == Genre.Place || g == Genre.Parc ? Matieres.Bordure : Matiere(g); double pas = g is Genre.Route or Genre.Trottoir or Genre.Pietonne ? Maille1 : Maille2; bool peut = g == Genre.Trottoir && peintes.Count > 0;
            foreach (var c in zone) for (int i = 0; i < c.Count; i++)
                {
                    P2 a = P(c[i]), b = P(c[(i + 1) % c.Count]); if (Math.Max(a.x, b.x) < x0 || Math.Min(a.x, b.x) > x0 + Carre || Math.Max(a.z, b.z) < z0 || Math.Min(a.z, b.z) > z0 + Carre) continue;
                    double l = P2.Distance(a, b); if (l < 1e-6) continue; var ts = new SortedSet<double> { 0, 1 }; Couper(ts, a.x, b.x, pas); Couper(ts, a.z, b.z, pas); var t = ts.ToList(); P2 u = (b - a) * (1 / l), n = u.Droite; double avant = 0;
                    for (int k = 1; k < t.Count; k++)
                    {
                        if (t[k] - t[k - 1] < 1e-7) continue; P2 p = a + (b - a) * t[k - 1], q = a + (b - a) * t[k], w = (p + q) * 0.5; if (w.x < x0 || w.x >= x0 + Carre || w.z < z0 || w.z >= z0 + Carre) continue; double hp = Hauteur(g, p), hq = Hauteur(g, q), bas = fond;
                        double rive = bordMer.A(w, 7); if (g == Genre.Route && rive >= 6.5) continue; if (rive < 6.5) bas = 0.95; if (rive < 0.05) bas = Math.Max(fond, 3.2 + Math.Max(hp, hq)); // la terre descend vers l'eau : sans ce bord plus haut, on voyait la mer au travers
                        avant = t[k - 1] * l; double apres = t[k] * l, rouge = 0; if (peut && bordRoute.A(w, 0.5) < 0.05 && Peinte(p, out double c0) && Peinte(q, out double c1)) { rouge = 1; avant = c0; apres = c1; }
                        int s0 = m.S(p.x - x0, hp, p.z - z0, n.x, 0, n.z, avant, 0, mat, 255, rouge), s1 = m.S(q.x - x0, hq, q.z - z0, n.x, 0, n.z, apres, 0, mat, 255, rouge), s2 = m.S(q.x - x0, hq - bas, q.z - z0, n.x, 0, n.z, apres, -bas, mat, 255, rouge), s3 = m.S(p.x - x0, hp - bas, p.z - z0, n.x, 0, n.z, avant, -bas, mat, 255, rouge);
                        m.TVers(s0, s1, s2, n.x, 0, n.z); m.TVers(s0, s2, s3, n.x, 0, n.z);
                        if (g == Genre.Trottoir && bordRoute.A(w, 0.5) < 0.05) { P2 p2 = p + n * 0.05, q2 = q + n * 0.05; int r0 = rampes.S(p.x - x0, hp, p.z - z0, n.x, 1, n.z, 0, 0, 0, 255), r1 = rampes.S(q.x - x0, hq, q.z - z0, n.x, 1, n.z, 0, 0, 0, 255), r2 = rampes.S(q2.x - x0, Math.Min(hq, Hauteur(Genre.Route, q2)), q2.z - z0, n.x, 1, n.z, 0, 0, 0, 255), r3 = rampes.S(p2.x - x0, Math.Min(hp, Hauteur(Genre.Route, p2)), p2.z - z0, n.x, 1, n.z, 0, 0, 0, 255); rampes.TVers(r0, r1, r2, n.x, 1, n.z); rampes.TVers(r0, r2, r3, n.x, 1, n.z); }
                    }
                }
        }
        private static void Couper(SortedSet<double> t, double a, double b, double pas) { if (Math.Abs(b - a) < 1e-9) return; int i0 = (int)Math.Ceiling(Math.Min(a, b) / pas), i1 = (int)Math.Floor(Math.Max(a, b) / pas); for (int i = i0; i <= i1; i++) { double k = (i * pas - a) / (b - a); if (k > 1e-6 && k < 1 - 1e-6) t.Add(k); } }

        public static List<PointHauteur> LirePoints(IEnumerable<string> lignes) { var I = CultureInfo.InvariantCulture; var l = new List<PointHauteur>(); foreach (var s in lignes.Skip(1)) { var c = s.Trim().Split(','); if (c.Length < 4 || c[0].StartsWith("#")) continue; l.Add(new PointHauteur { x = double.Parse(c[0], I), z = double.Parse(c[1], I), h = double.Parse(c[2], I), bas = c[3] == "creux", remarque = c.Length > 4 ? c[4] : "" }); } return l; }
        public static string EcrirePoints(IEnumerable<PointHauteur> l) { var I = CultureInfo.InvariantCulture; return "x,z,hauteur,genre,remarque\n" + string.Concat(l.Select(p => $"{p.x.ToString("0.0", I)},{p.z.ToString("0.0", I)},{p.h.ToString("0.00", I)},{(p.bas ? "creux" : "sol")},{p.remarque}\n")); }
    }
}
