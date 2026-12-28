using System;
using System.Collections.Generic;
using System.Linq;

namespace TunisNoir.Ville
{
    /// <summary>Un point utile de la carte : passage piéton, passage à niveau, arrêt de bus…</summary>
    public class PointCarte { public string genre; public P2 p; public Dictionary<string, string> tags; }

    /// <summary>Le numéro est lu par SolTunis.shader : on ajoute à la fin, on ne change jamais un numéro.</summary>
    public enum GenreMarque { Peinture = 1, Rail = 2, Plancher = 3, Dos = 4 }
    /// <summary>Un quadrilatère convexe posé sur la chaussée. usure : 0, tout neuf ; 1, disparu.</summary>
    public class Marque { public P2 a, b, c, d; public GenreMarque genre; public double usure; }
    /// <summary>Un ralentisseur : un dos lisse en travers de la rue.</summary>
    public class DosDane { public P2 c, u; public double demi, longueur, hauteur; }
    /// <summary>Où il faudra un panneau, un feu ou un marquage. vers : le sens de celui qui le lit. statut : réel, déduit ou inventé.</summary>
    public class Signalisation { public string genre, rue, statut, remarque = ""; public P2 p, vers; }

    /// <summary>
    /// Ce qui est peint ou posé sur les rues (LA_GOULETTE_ROUTES.md, parties 6, 8 et 9) : axes, stops, passages piétons, rails des passages à niveau, ralentisseurs.
    /// Dimensions françaises T1, T2 et T3 : les rapports du décret tunisien 2000-150 sont les mêmes. Un marquage neuf partout ferait faux : chaque rue a son usure.
    /// </summary>
    public class Marquages
    {
        public const double Ecartement = 1.435, Trait = 3;
        public readonly List<Marque> marques = new List<Marque>(); public readonly List<Signalisation> signaux = new List<Signalisation>(); public readonly List<DosDane> dos = new List<DosDane>();
        /// <summary>Le trottoir descend presque au ras de la chaussée devant les passages piétons.</summary>
        public readonly List<P2> abaisses = new List<P2>();
        /// <summary>Les rails qui traversent une rue : la route y prend leur hauteur.</summary>
        public readonly List<(P2 a, P2 b)> traversees = new List<(P2 a, P2 b)>();
        private readonly PlanVille plan; private readonly List<Troncon> rues; private readonly Dictionary<long, List<(Troncon t, bool debut)>> carrefours = new Dictionary<long, List<(Troncon, bool)>>();
        private readonly Grille<Troncon> pres = new Grille<Troncon>(12); private readonly Dictionary<Troncon, List<(double s, double demi)>> passages = new Dictionary<Troncon, List<(double, double)>>();

        public Marquages(PlanVille plan)
        {
            this.plan = plan; rues = plan.troncons.Where(t => !t.voie.pont && t.voie.classe != ClasseVoie.Pietonne && t.ligne.Count > 1).ToList();
            foreach (var t in rues) { Ajouter(t.debut, t, true); Ajouter(t.fin, t, false); Geo.Boite(t.ligne, out var a, out var b); double e = t.chaussee * 0.5 + 1; pres.Poser(new P2(a.x - e, a.z - e), new P2(b.x + e, b.z + e), t); }
            PassagesPietons(); Lignes(); Arrets(); PassagesANiveau(); Ralentisseurs(); foreach (var p in plan.points.Where(p => p.genre == "arrêt de bus" && plan.DansLaCommune(p.p))) signaux.Add(new Signalisation { genre = p.genre, rue = p.tags.TryGetValue("name:fr", out var n) || p.tags.TryGetValue("name", out n) ? n : "", p = p.p, vers = new P2(0, 1), statut = "réel" });
        }
        private void Ajouter(long n, Troncon t, bool debut) { if (!carrefours.TryGetValue(n, out var l)) carrefours[n] = l = new List<(Troncon, bool)>(); l.Add((t, debut)); }

        // ----- Se repérer le long d'une rue -----
        private static P2 Sur(Troncon t, double s, out P2 u)
        {
            for (int i = 1; i < t.ligne.Count; i++) { P2 a = t.ligne[i - 1], d = t.ligne[i] - a; double l = d.Longueur; if (l < 1e-6) continue; if (s <= l || i == t.ligne.Count - 1) { u = d.Unite; return a + u * s; } s -= l; } u = new P2(0, 1); return t.ligne[0];
        }
        private static P2 Depart(Troncon t, bool debut) { P2 o = debut ? t.ligne[0] : t.ligne[t.ligne.Count - 1], q = Sur(t, debut ? Math.Min(8, t.Longueur) : Math.Max(0, t.Longueur - 8), out _); return (q - o).Unite; }
        /// <summary>La même rue continue tout droit après le carrefour.</summary>
        private static bool Continue(Troncon t, bool d, Troncon o, bool d2) => P2.Produit(Depart(t, d), Depart(o, d2)) < -0.9 && (o.voie.id == t.voie.id || o.voie.nom != null && o.voie.nom == t.voie.nom || o.voie.classe == t.voie.classe);
        private static bool Petite(Troncon t) => t.voie.classe == ClasseVoie.Ruelle;
        private IEnumerable<(Troncon t, bool debut)> Autres(Troncon t, bool debut) => carrefours.TryGetValue(debut ? t.debut : t.fin, out var l) ? l.Where(x => !(x.t == t && x.debut == debut)) : Enumerable.Empty<(Troncon t, bool debut)>();
        /// <summary>De combien reculer du milieu du carrefour pour être hors de la rue qui coupe. 0 : rien ne coupe.</summary>
        private double Recul(Troncon t, bool debut)
        {
            double r = 0; P2 u = Depart(t, debut); foreach (var (o, d) in Autres(t, debut)) { if (Petite(o) && !Petite(t) || Continue(t, debut, o, d)) continue; double sin = Math.Abs(P2.Croix(u, Depart(o, d))); r = Math.Max(r, o.chaussee * 0.5 / Math.Max(0.5, sin)); } return r;
        }
        /// <summary>Ce point est sur une autre rue : jamais deux marquages l'un sur l'autre.</summary>
        private bool SurUneAutre(Troncon t, P2 p) { foreach (var o in pres.Autour(p, 0.01)) if (o != t && !Petite(o) && !(o.voie.nom != null && o.voie.nom == t.voie.nom && P2.Produit(Depart(o, true), Depart(t, true)) is > 0.95 or < -0.95) && Geo.ALigne(o.ligne, p) < o.chaussee * 0.5 + 0.3) return true; return false; }
        /// <summary>L'usure du marquage, de très net à presque disparu : une par rue, à peine différente d'une marque à l'autre.</summary>
        private static double Usure(Troncon t, string quoi)
        {
            long rue = t.voie.nom == null ? t.voie.id : (long)(HasardStable.Graine(0, t.voie.nom) & 0x7FFFFFFF); double b = HasardStable.Entre(rue, "marquage/usure", 0.3, 0.92); if (t.voie.mesure != null) b = t.voie.mesure.etat switch { "bon" => HasardStable.Entre(rue, "marquage/bon", 0.12, 0.35), "mauvais" => Math.Max(b, 0.85), _ => b };
            return Geo.Borne(b + HasardStable.Entre(t.Id, "marquage/" + quoi, -0.14, 0.14), 0.05, 1);
        }
        /// <summary>Un rectangle le long de la rue, de s0 à s1, entre deux distances à droite de l'axe.</summary>
        private void Bande(Troncon t, double s0, double s1, double g, double d, string quoi)
        {
            double usure = Usure(t, quoi); if (usure > 0.97) return; P2 a = Sur(t, s0, out var u), b = Sur(t, s1, out var v); marques.Add(new Marque { a = a + u.Droite * g, b = b + v.Droite * g, c = b + v.Droite * d, d = a + u.Droite * d, genre = GenreMarque.Peinture, usure = usure });
        }

        // ----- Passages piétons -----
        private void PassagesPietons()
        {
            foreach (var p in plan.points.Where(p => p.genre == "passage piéton" && plan.DansLaCommune(p.p)))
            {
                Troncon t = null; double m = 3.5; foreach (var o in pres.Autour(p.p, 3)) { if (Petite(o)) continue; double d = Geo.ALigne(o.ligne, p.p); if (d < m) { m = d; t = o; } } if (t == null) continue;
                bool peint = !(p.tags.TryGetValue("crossing:markings", out var k) && k == "no") && !(p.tags.TryGetValue("crossing", out k) && k == "unmarked"); double fait = 0, s = 0, e = double.MaxValue; for (int i = 1; i < t.ligne.Count; i++) { P2 q = Geo.PlusProche(t.ligne[i - 1], t.ligne[i], p.p, out _); double d = P2.Distance(q, p.p); if (d < e) { e = d; s = fait + P2.Distance(t.ligne[i - 1], q); } fait += P2.Distance(t.ligne[i - 1], t.ligne[i]); }
                Passage(t, s, peint, "réel", peint ? "" : "la carte le dit sans marquage");
            }
            // Là où deux vraies rues se croisent, une branche sur trois ou presque n'en a pas
            foreach (var n in carrefours.OrderBy(x => x.Key).Where(x => x.Value.Count > 2 && x.Value.Count(y => y.t.voie.classe <= ClasseVoie.Importante) > 1 && x.Value.Any(y => y.t.voie.classe == ClasseVoie.Habitation || y.t.voie.classe == ClasseVoie.Importante)))
                foreach (var (t, debut) in n.Value.Where(y => y.t.voie.classe <= ClasseVoie.Importante))
                {
                    double l = t.Longueur, r = Recul(t, debut), s = r + 3; if (r <= 0 || l < r + 14 || t.voie.rondPoint || t.trottoirDroite <= 0 || t.trottoirGauche <= 0 || !HasardStable.Chance(t.Id, "passage/" + debut, 0.65)) continue; if (!debut) s = l - s;
                    P2 c = Sur(t, s, out _); if (!plan.DansLaCommune(c) || passages.Any(x => x.Value.Any(y => P2.Distance(Sur(x.Key, y.s, out _), c) < 45))) continue; Passage(t, s, true, "déduit", "carrefour de deux grandes rues");
                }
        }
        private void Passage(Troncon t, double s, bool peint, string statut, string remarque)
        {
            const double bande = 0.5, vide = 0.6; double large = t.voie.classe == ClasseVoie.Avenue ? 3 : 2.5; if (!passages.TryGetValue(t, out var l)) passages[t] = l = new List<(double, double)>(); if (l.Any(x => Math.Abs(x.s - s) < 6)) return; l.Add((s, large * 0.5)); P2 c = Sur(t, s, out var u);
            signaux.Add(new Signalisation { genre = "passage piéton", rue = t.voie.RueOuDesservie, p = c, vers = u, statut = statut, remarque = remarque }); for (int k = -1; k <= 1; k += 2) abaisses.Add(c + u.Droite * (k * t.chaussee * 0.5)); if (!peint) return;
            int n = (int)Math.Floor((t.chaussee - 0.5 + vide) / (bande + vide)); double g = -(n * (bande + vide) - vide) * 0.5; for (int i = 0; i < n; i++, g += bande + vide) { double w = Geo.Borne(Usure(t, "passage/" + (int)s) + HasardStable.Entre(t.Id, "bande/" + (int)s + "/" + i, -0.1, 0.12), 0.05, 1); if (w > 0.97) continue; P2 o = c + u.Droite * g, v = u * (large * 0.5), e = u.Droite * bande; marques.Add(new Marque { a = o - v, b = o + v, c = o + v + e, d = o - v + e, genre = GenreMarque.Peinture, usure = w }); }
        }

        // ----- Axes, voies et rives -----
        private void Lignes()
        {
            foreach (var t in rues.Concat(plan.troncons.Where(t => t.voie.pont)).Where(t => t.voie.classe <= ClasseVoie.Importante && !t.voie.sansMarquage && !t.voie.rondPoint && t.chaussee >= 5.5))
            {
                double l = t.Longueur, r0 = Recul(t, true), r1 = Recul(t, false), a = r0 > 0 ? r0 + 1.5 : 0, b = l - (r1 > 0 ? r1 + 1.5 : 0); if (b - a < 8) continue; passages.TryGetValue(t, out var pp); bool Libre(double s0, double s1) => (pp == null || !pp.Any(x => s1 > x.s - x.demi - 1 && s0 < x.s + x.demi + 1)) && (t.voie.pont || plan.DansLaCommune(Sur(t, s0, out _))) && !SurUneAutre(t, Sur(t, (s0 + s1) * 0.5, out _)) && !SurUneAutre(t, Sur(t, s0, out _)) && !SurUneAutre(t, Sur(t, s1, out _));
                void Pointilles(double cote, double demi, double trait, double vide, double de, double vers, string quoi) { int k = 0; for (double s = de; s + trait <= vers + 0.01; s += trait + vide, k++) if (Libre(s, s + trait)) Bande(t, s, s + trait, cote - demi, cote + demi, quoi + "/" + k); }
                // L'axe d'une rue à double sens, ou la limite des deux voies d'un sens unique. Il se resserre avant un carrefour
                bool double4 = !t.voie.sensUnique && t.chaussee >= 12; double annonce = Math.Min(20, (b - a) * 0.3), c0 = a + (r0 > 0 && !t.voie.sensUnique ? annonce : 0), c1 = b - (r1 > 0 ? annonce : 0);
                if (!t.voie.sensUnique || t.chaussee >= 6.5)
                {
                    if (double4) Pointilles(0, 0.06, Trait, 0, a, b, "axe"); else { Pointilles(0, 0.06, Trait, 1.33, a, c0, "annonce0"); Pointilles(0, 0.06, Trait, 10, c0, c1, "axe"); Pointilles(0, 0.06, Trait, 1.33, c1, b, "annonce1"); }
                    if (double4) { Pointilles(t.chaussee * 0.25, 0.05, Trait, 10, a, b, "voie1"); Pointilles(-t.chaussee * 0.25, 0.05, Trait, 10, a, b, "voie2"); }
                }
                // Une route sans trottoir a ses deux rives
                if (t.voie.classe == ClasseVoie.Avenue && t.trottoirGauche + t.trottoirDroite <= 0) { double e = t.chaussee * 0.5 - 0.35; Pointilles(e, 0.075, Trait, 3.5, a, b, "rive1"); Pointilles(-e, 0.075, Trait, 3.5, a, b, "rive2"); }
            }
        }

        // ----- Stop et cédez le passage -----
        /// <summary>Les bouts de rue qui doivent s'arrêter (vrai) ou céder le passage (faux), pour la circulation.</summary>
        public readonly Dictionary<(Troncon t, bool debut), bool> arrets = new Dictionary<(Troncon t, bool debut), bool>();
        private void Arrets()
        {
            foreach (var n in carrefours.OrderBy(x => x.Key).Where(x => x.Value.Count > 1)) foreach (var (t, debut) in n.Value)
                {
                    if (Petite(t) || t.voie.rondPoint || t.Longueur < 14 || t.voie.sensUnique && debut) continue; var autres = Autres(t, debut).Where(x => !Petite(x.t) && !Continue(t, debut, x.t, x.debut)).ToList(); if (autres.Count == 0) continue;
                    bool rond = autres.Any(x => x.t.voie.rondPoint); var forte = autres.Min(x => x.t.voie.classe); if (!rond && forte >= t.voie.classe) continue; bool stop = !rond && forte == ClasseVoie.Avenue; double l = t.Longueur, r = Recul(t, debut) + 1; if (r + 1 > l * 0.6) continue;
                    if (passages.TryGetValue(t, out var pp)) foreach (var x in pp) { double s = debut ? x.s : l - x.s; if (Math.Abs(s - r) < 6) r = Math.Max(r, s + x.demi + 1); } P2 c = Sur(t, debut ? r : l - r, out var u); if (debut) u = u * -1; if (!plan.DansLaCommune(c)) continue;
                    signaux.Add(new Signalisation { genre = stop ? "stop" : "cédez le passage", rue = t.voie.RueOuDesservie, p = c + u.Droite * (t.chaussee * 0.5 + 0.4), vers = u, statut = "déduit", remarque = rond ? "entrée de rond-point" : "débouche sur " + (autres.OrderBy(x => x.t.voie.classe).First().t.voie.nom ?? "une rue plus importante") }); arrets[(t, debut)] = stop;
                    if (t.chaussee < 4.5 || t.voie.mesure?.sol == "béton" || !HasardStable.Chance(t.Id, "arret/peint/" + debut, t.voie.classe == ClasseVoie.Habitation ? 0.45 : 0.85)) continue;
                    double g = t.voie.sensUnique ? -t.chaussee * 0.5 + 0.4 : 0.15, d = t.chaussee * 0.5 - 0.4, w = Usure(t, "arret/" + debut); void Un(double x0, double x1) => marques.Add(new Marque { a = c + u.Droite * x0, b = c + u.Droite * x1, c = c + u.Droite * x1 - u * 0.5, d = c + u.Droite * x0 - u * 0.5, genre = GenreMarque.Peinture, usure = w });
                    if (stop) Un(g, d); else for (double x = g; x + 0.5 <= d + 0.01; x += 1) Un(x, x + 0.5);
                }
        }

        // ----- Le TGM à niveau -----
        private void PassagesANiveau()
        {
            var faits = new List<P2>(); foreach (var rail in plan.rails.Where(r => !r.pont).OrderBy(r => r.id)) foreach (var t in rues) for (int i = 1; i < rail.ligne.Count; i++) for (int k = 1; k < t.ligne.Count; k++)
                        {
                            if (!Geo.Croise(rail.ligne[i - 1], rail.ligne[i], t.ligne[k - 1], t.ligne[k], out double q, out _)) continue; P2 c = rail.ligne[i - 1] + (rail.ligne[i] - rail.ligne[i - 1]) * q, rue = (t.ligne[k] - t.ligne[k - 1]).Unite, voie = (rail.ligne[i] - rail.ligne[i - 1]).Unite; double demi = t.chaussee * 0.5 / Math.Max(0.35, Math.Abs(P2.Croix(rue, voie))) + 2.5;
                            // Le rail, bout par bout : il peut tourner dans le passage
                            for (int j = 1; j < rail.ligne.Count; j++)
                            {
                                P2 a = rail.ligne[j - 1], b = rail.ligne[j], v = (b - a).Unite; double l = P2.Distance(a, b); if (l < 0.01 || Geo.Ecart(a, b, c) > demi) continue; double m = P2.Produit(c - a, v), s0 = Math.Max(0, m - demi), s1 = Math.Min(l, m + demi); if (s1 - s0 < 0.05) continue; P2 p0 = a + v * s0, p1 = a + v * s1, n = v.Droite; traversees.Add((p0, p1));
                                void Lame(double g, double d, GenreMarque genre) => marques.Add(new Marque { a = p0 + n * g, b = p1 + n * g, c = p1 + n * d, d = p0 + n * d, genre = genre, usure = 0.4 }); const double e = Ecartement * 0.5; Lame(-e + 0.1, e - 0.1, GenreMarque.Plancher); Lame(-e - 0.62, -e - 0.075, GenreMarque.Plancher); Lame(e + 0.075, e + 0.62, GenreMarque.Plancher); Lame(-e - 0.07, -e, GenreMarque.Rail); Lame(e, e + 0.07, GenreMarque.Rail);
                            }
                            if (!plan.DansLaCommune(c) || faits.Any(p => P2.Distance(p, c) < 14)) continue; faits.Add(c); bool carte = plan.points.Any(p => p.genre == "passage à niveau" && P2.Distance(p.p, c) < 12);
                            signaux.Add(new Signalisation { genre = "passage à niveau", rue = t.voie.RueOuDesservie, p = c, vers = rue, statut = carte ? "réel" : "déduit", remarque = "deux feux rouges qui clignotent en alternance, de chaque côté" });
                        }
        }

        // ----- Ralentisseurs -----
        /// <summary>Aucun n'est sur la carte. On en met peu, dans les longues rues d'habitation, et la liste dit qu'ils sont inventés.</summary>
        private void Ralentisseurs()
        {
            foreach (var t in rues.Where(t => t.voie.classe == ClasseVoie.Habitation && t.voie.nom != null && t.voie.mesure == null && !t.centre && t.chaussee >= 4 && t.Longueur > 70).OrderBy(t => t.Id))
            {
                if (dos.Count >= 24 || !HasardStable.Chance(t.Id, "ralentisseur", 0.4)) continue; double l = t.Longueur; P2 c = Sur(t, l * HasardStable.Entre(t.Id, "ralentisseur/ou", 0.4, 0.6), out var u); if (!plan.DansLaCommune(c) || dos.Any(d => P2.Distance(d.c, c) < 110) || traversees.Any(r => Geo.Ecart(r.a, r.b, c) < 15)) continue;
                bool maison = HasardStable.Chance(t.Id, "ralentisseur/maison", 0.65); var x = new DosDane { c = c, u = u, demi = t.chaussee * 0.5 + 0.2, longueur = maison ? HasardStable.Entre(t.Id, "ralentisseur/long", 1.3, 1.9) : 4, hauteur = maison ? HasardStable.Entre(t.Id, "ralentisseur/haut", 0.045, 0.07) : 0.1 }; dos.Add(x);
                signaux.Add(new Signalisation { genre = "ralentisseur", rue = t.voie.nom, p = c, vers = u, statut = "inventé", remarque = maison ? "fait maison, sans panneau" : "10 cm de haut, 4 m de long" });
                if (maison) { P2 w = u.Droite * (x.demi + 0.3), h = u * (x.longueur * 0.5); marques.Add(new Marque { a = c - h - w, b = c + h - w, c = c + h + w, d = c - h + w, genre = GenreMarque.Dos, usure = HasardStable.Entre(t.Id, "ralentisseur/usure", 0.1, 0.8) }); }
                else for (int k = 0; k < 3; k++) { double w = (k - 1) * t.chaussee * 0.3; marques.Add(new Marque { a = c - u * 1.7 + u.Droite * (w - 0.35), b = c - u * 0.5 + u.Droite * w, c = c - u * 0.5 + u.Droite * (w + 0.01), d = c - u * 1.7 + u.Droite * (w + 0.35), genre = GenreMarque.Peinture, usure = Usure(t, "dos") }); }
            }
        }

        // ----- Écrire la liste -----
        public string Csv()
        {
            var I = System.Globalization.CultureInfo.InvariantCulture; var s = new System.Text.StringBuilder("genre,rue,x,z,angle,latitude,longitude,statut,remarque\n");
            foreach (var x in signaux.OrderBy(x => x.genre, StringComparer.Ordinal).ThenBy(x => x.rue, StringComparer.Ordinal).ThenBy(x => x.p.x)) { CarteOsm.EnDegres(x.p, out double lon, out double lat); s.Append(string.Join(",", x.genre, LieuxSpeciaux.Champ(x.rue), x.p.x.ToString("0.0", I), x.p.z.ToString("0.0", I), (Math.Atan2(x.vers.x, x.vers.z) * 180 / Math.PI).ToString("0", I), lat.ToString("0.000000", I), lon.ToString("0.000000", I), x.statut, LieuxSpeciaux.Champ(x.remarque))).Append('\n'); }
            return s.ToString();
        }
    }
}
