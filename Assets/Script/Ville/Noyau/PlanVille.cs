using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Clipper2Lib;

namespace TunisNoir.Ville
{
    /// <summary>Un bâtiment de la carte, contour nettoyé. L'identifiant est celui d'OpenStreetMap, négatif pour une relation.</summary>
    public class BatimentCarte
    {
        public long id;
        public Dictionary<string, string> tags;
        /// <summary>Le contour tel qu'il est dans la carte, puis simplifié, puis redressé et collé aux voisins.</summary>
        public List<P2> brut, carte, contour;
        public List<List<P2>> cours = new List<List<P2>>();
        public bool illisible, petit, coupe;
        /// <summary>0 si la carte ne le dit pas.</summary>
        public int niveauxReels; public double hauteurReelle;
        /// <summary>Vide pour un bâtiment d'OpenStreetMap, sinon la base d'où vient son contour.</summary>
        public string source = "";
        public readonly List<string> notes = new List<string>();
        public P2 Centre => Geo.Centre(contour);
        public double Aire => Geo.Aire(contour) - cours.Sum(Geo.Aire);
        public string this[string k] => tags.TryGetValue(k, out var v) ? v : null;
    }

    public enum ClasseVoie { Avenue, Importante, Habitation, Ruelle, Pietonne }

    /// <summary>Une rue de la carte. La largeur vient de l'espace entre les vraies façades (docs/TERRAIN.md, partie 2).</summary>
    public class VoieCarte
    {
        public long id; public string nom; public string genre; public ClasseVoie classe; public List<long> noeuds; public List<P2> ligne;
        public bool sensUnique, pont, rondPoint, sansMarquage;
        /// <summary>Le genre d'accès (« driveway », « parking_aisle »…), ou null. trottoirsCarte : ce que la carte dit des trottoirs, ou null.</summary>
        public string service, trottoirsCarte;
        /// <summary>D'où vient la largeur typique : « document », « carte », « voies » (leur nombre est sur la carte) ou « règle ».</summary>
        public string largeurDe = "règle";
        /// <summary>Le nom en arabe, pour les plaques. nom est en français, ou null : un accès, qui sert alors une rue.</summary>
        public string arabe, sert; public OrigineNom origine; public bool panneau;
        /// <summary>Le revêtement écrit sur la carte, ou null. mesure : ce qu'un document en dit, ou null.</summary>
        public string revetement; public MesureDeRue mesure;
        public string RueOuDesservie => nom ?? sert ?? "";
        /// <summary>Largeur typique de ce genre de rue. La vraie est dans ses tronçons.</summary>
        public double chaussee;
        public double Longueur { get { double l = 0; for (int i = 1; i < ligne.Count; i++) l += P2.Distance(ligne[i - 1], ligne[i]); return l; } }
    }

    public class RailCarte { public long id; public string genre; public List<P2> ligne; public bool pont; }
    /// <summary>Un terrain : plage, parc, marais, parking, eau, digue…</summary>
    public class ZoneCarte { public long id; public string genre; public List<P2> contour; public List<List<P2>> trous = new List<List<P2>>(); public Dictionary<string, string> tags; }

    /// <summary>Ce qu'il y a de particulier dans une ville, et rien d'autre : tout le reste du code sert à toutes les villes.</summary>
    public class ReglagesImport
    {
        /// <summary>Relation de la limite communale.</summary>
        public long limite;
        /// <summary>Boîte des morceaux téléchargés.</summary>
        public P2 min, max;
        /// <summary>Contours dessinés à la main de ce qu'on garde, dans la limite communale. Vide : toute la commune.</summary>
        public List<P2> garder;
    }

    /// <summary>Le vrai plan, nettoyé, en mètres (docs/BATIMENTS.md, partie 1). Ne connaît ni les maillages ni la scène.</summary>
    public class PlanVille
    {
        public readonly List<BatimentCarte> batiments = new List<BatimentCarte>();
        public readonly List<VoieCarte> voies = new List<VoieCarte>();
        public List<Troncon> troncons = new List<Troncon>();
        public readonly List<RailCarte> rails = new List<RailCarte>();
        public readonly List<ZoneCarte> zones = new List<ZoneCarte>();
        public readonly List<LieuSpecial> lieux = new List<LieuSpecial>();
        public readonly List<PointCarte> points = new List<PointCarte>();
        /// <summary>La terre ferme et l'eau, en contours fermés. Les trous sont dans l'autre sens.</summary>
        public List<List<P2>> terre = new List<List<P2>>(), commune = new List<List<P2>>(), cote = new List<List<P2>>();
        public readonly List<string> rapport = new List<string>();
        public RuesConnues rues = new RuesConnues(); public Complements complements = new Complements();
        public int batimentsDansLaCarte, colles, coupes, redresses, simplifies;
        private Dictionary<long, BatimentCarte> parId;
        public BatimentCarte Batiment(long id) { if (parId == null) parId = batiments.ToDictionary(b => b.id); return parId.TryGetValue(id, out var v) ? v : null; }

        private static readonly CultureInfo I = CultureInfo.InvariantCulture;
        public static double Metres(string s) { if (s == null) return 0; s = s.Replace("m", "").Replace(',', '.').Trim(); return double.TryParse(s, NumberStyles.Float, I, out var v) ? v : 0; }

        public static PlanVille Construire(CarteOsm osm, ReglagesImport r, RuesConnues rues = null, Complements complements = null)
        {
            var p = new PlanVille(); if (rues != null) p.rues = rues; if (complements != null) p.complements = complements;
            Paths64 garde = new Paths64();
            if (osm.Relations.TryGetValue(r.limite, out var limite)) garde = Decoupe.Vers(osm.Anneaux(limite, "outer"));
            if (garde.Count == 0) { p.rapport.Add("limite communale introuvable : toute la boîte est gardée"); garde.Add(Boite(r.min, r.max)); }
            garde = Decoupe.Et(Decoupe.Union(garde), new Paths64 { Boite(r.min, r.max) });
            if (r.garder != null) garde = Decoupe.Et(garde, new Paths64 { Decoupe.Vers(r.garder) });
            p.commune = Decoupe.De(garde);

            p.LireVoies(osm);
            p.LireBatiments(osm);
            p.LireZones(osm);
            p.LireCote(osm, r);
            LieuxSpeciaux.Lire(p, osm);
            foreach (var n in osm.Noeuds.Values) { string g = n["highway"] == "crossing" ? "passage piéton" : n["railway"] == "level_crossing" ? "passage à niveau" : n["highway"] == "bus_stop" ? "arrêt de bus" : null; if (g != null) p.points.Add(new PointCarte { genre = g, p = n.p, tags = n.tags }); }
            p.troncons = Rues.Decouper(p); p.Recouper();
            return p;
        }
        private static Path64 Boite(P2 a, P2 b) => Decoupe.Vers(new List<P2> { a, new P2(b.x, a.z), b, new P2(a.x, b.z) });
        /// <summary>Le sol va un peu plus loin que la limite communale : une rue posée sur la limite reste entière (m).</summary>
        public const double Marge = 12;
        private Paths64 ville; public Paths64 Ville => ville ??= Decoupe.Gonfler(Decoupe.Vers(commune), Marge);
        public bool DansLaCommune(P2 q) { bool d = false; foreach (var c in commune) if (Geo.Dedans(c, q)) d = !d; return d; }

        // ----- Bâtiments -----
        private void LireBatiments(CarteOsm osm)
        {
            var dejaDansUneRelation = new HashSet<long>();
            foreach (var r in osm.Relations.Values.Where(r => r["building"] is string b && b != "no"))
            {
                var dehors = osm.Anneaux(r, "outer"); var cours = osm.Anneaux(r, "inner");
                foreach (var m in r.membres) if (m.type == 'w') dejaDansUneRelation.Add(m.id);
                for (int i = 0; i < dehors.Count; i++) Ajouter(-(r.id * 10 + i), r.tags, dehors[i], cours.Where(c => Geo.Dedans(dehors[i], Geo.Centre(c))).ToList());
            }
            foreach (var w in osm.Chemins.Values.Where(w => w["building"] is string b && b != "no" && !dejaDansUneRelation.Contains(w.id)))
            {
                if (!w.Ferme) { if (osm.Points(w).Any(DansLaCommune)) rapport.Add($"bâtiment {w.id} : contour ouvert, laissé de côté"); continue; }
                Ajouter(w.id, w.tags, osm.Contour(w), new List<List<P2>>());
            }
            LireManquants();
            batiments.Sort((a, b) => a.id.CompareTo(b.id));
            batimentsDansLaCarte = batiments.Count;
            Chevauchements(true);
            colles = Contours.Coller(batiments);
            Chevauchements(false);
            foreach (var b in batiments) if (!b.coupe && !b.illisible && Contours.EcartALaCarte(b.contour, b.brut) > Contours.BougeMax) { b.contour = Contours.EcartALaCarte(b.carte, b.brut) <= Contours.BougeMax ? b.carte : b.brut; b.notes.Add("contour de la carte gardé tel quel : le nettoyage le déplaçait trop"); }
            foreach (var b in batiments) if (b.Aire < 8) { b.petit = true; b.notes.Add("moins de 8 m² : abri ou local technique"); }
        }

        /// <summary>Les bâtiments vus par satellite, dans les zones validées. Ce qui déborde sur une rue est recoupé : le tracé des rues est plus sûr.</summary>
        private void LireManquants()
        {
            var l = complements.Valides.ToList(); if (l.Count == 0) return; var rues = new Paths64();
            foreach (var v in voies.Where(v => !v.pont)) rues.AddRange(Decoupe.Ruban(new[] { v.ligne }, (v.mesure != null && v.mesure.chaussee > 0 ? v.mesure.chaussee : Math.Min(v.chaussee > 0 ? v.chaussee : 6, 7.5)) * 0.5 + (v.classe <= ClasseVoie.Habitation ? 1 : 0.3)));
            rues = Decoupe.Union(rues);
            foreach (var m in l)
            {
                var c = m.contour; double avant = Geo.Aire(c), dessus = Decoupe.Aire(Decoupe.Et(new Paths64 { Decoupe.Vers(c) }, rues));
                if (dessus > 0.5) { c = Decoupe.De(Decoupe.Moins(new Paths64 { Decoupe.Vers(c) }, rues)).OrderByDescending(Geo.Aire).FirstOrDefault(); if (c == null || Geo.Aire(c) < 8 || Geo.Aire(c) < avant * 0.4) { rapport.Add($"bâtiment {m.id} : surtout sur une rue, laissé de côté"); continue; } }
                int n = batiments.Count; Ajouter(m.id, new Dictionary<string, string> { ["building"] = "yes" }, c, new List<List<P2>>()); if (batiments.Count == n) continue; var b = batiments[n]; b.source = m.source; b.notes.Add("contour vu par satellite, absent d'OpenStreetMap"); if (dessus > 0.5) b.notes.Add($"débordait sur la rue de {dessus.ToString("0.0", I)} m², recoupé");
            }
        }

        /// <summary>Les rues se sont recentrées entre les murs : un contour vu par satellite, précis à deux mètres près, peut encore dépasser sur la chaussée. Il est recoupé, la rue garde sa largeur. Un contour de la carte n'est jamais touché.</summary>
        private void Recouper()
        {
            var g = new Grille<Troncon>(25); foreach (var t in troncons.Where(t => !t.voie.pont)) { Geo.Boite(t.ligne, out var a, out var b); P2 e = new P2(t.chaussee, t.chaussee); g.Poser(a - e, b + e, t); }
            foreach (var b in batiments.Where(b => b.source != "").ToList())
            {
                Geo.Boite(b.contour, out var a, out var z); var pres = g.Autour(a, z).Distinct().Where(t => b.contour.Any(p => Geo.ALigne(t.ligne, p) < t.chaussee * 0.5) || t.ligne.Any(p => Geo.Dedans(b.contour, p))).OrderBy(t => t.Id).ToList(); if (pres.Count == 0) continue;
                var rue = new Paths64(); foreach (var t in pres) rue.AddRange(Decoupe.Ruban(new[] { t.ligne }, t.chaussee * 0.5 + 0.15)); double avant = b.Aire;
                var c = Decoupe.De(Decoupe.Moins(new Paths64 { Decoupe.Vers(b.contour) }, Decoupe.Union(rue))).OrderByDescending(Geo.Aire).FirstOrDefault(); if (c != null) c = Contours.Simplifier(c);
                if (c == null || c.Count < 3 || Geo.SeCoupe(c) || Geo.Aire(c) < 8 || Geo.Aire(c) < avant * 0.4) { batiments.Remove(b); parId = null; rapport.Add($"bâtiment {b.id} : surtout sur une rue, laissé de côté"); continue; }
                if (Geo.AireSignee(c) < 0) c.Reverse(); b.contour = b.carte = c; b.coupe = true; b.notes.Add($"dépassait sur la chaussée, recoupé de {(avant - Geo.Aire(c)).ToString("0.0", I)} m²");
            }
        }

        private void Ajouter(long id, Dictionary<string, string> tags, List<P2> brut, List<List<P2>> cours)
        {
            if (brut.Count < 3 || !DansLaCommune(Geo.Centre(brut))) return;
            if (Geo.AireSignee(brut) < 0) brut.Reverse(); // toujours dans le même sens : l'extérieur est à droite
            var b = new BatimentCarte { id = id, tags = tags, brut = brut, niveauxReels = (int)Math.Round(Metres(tags.TryGetValue("building:levels", out var n) ? n : null)), hauteurReelle = Metres(tags.TryGetValue("height", out var h) ? h : null) };
            b.carte = Contours.Simplifier(brut); if (b.carte.Count < brut.Count) simplifies++;
            if (b.carte.Count < 3 || Geo.SeCoupe(b.carte) || Geo.Aire(b.carte) < 0.5) { b.illisible = true; b.contour = Enveloppe(brut); b.carte = b.contour; b.notes.Add("contour illisible : bloc gris signalé"); rapport.Add($"bâtiment {id} : contour illisible, bloc gris"); }
            else
            {
                b.contour = b.carte; var droit = Contours.Redresser(b.carte);
                if (droit != null) { b.contour = droit; redresses++; }
                foreach (var c in cours) { if (Geo.AireSignee(c) < 0) c.Reverse(); var s = Contours.Simplifier(c); if (s.Count > 2 && !Geo.SeCoupe(s)) b.cours.Add(s); }
            }
            batiments.Add(b);
        }

        private static List<P2> Enveloppe(List<P2> c)
        {
            var l = c.OrderBy(p => p.x).ThenBy(p => p.z).ToList(); var h = new List<P2>();
            for (int tour = 0; tour < 2; tour++) { int d = h.Count; foreach (var p in l) { while (h.Count >= d + 2 && P2.Croix(h[h.Count - 1] - h[h.Count - 2], p - h[h.Count - 2]) <= 0) h.RemoveAt(h.Count - 1); h.Add(p); } h.RemoveAt(h.Count - 1); l.Reverse(); }
            return h;
        }

        /// <summary>Deux contours l'un sur l'autre : on garde le plus précis, on coupe l'autre, et on le note.</summary>
        private void Chevauchements(bool noter)
        {
            var g = new Grille<int>(25);
            for (int i = 0; i < batiments.Count; i++) { Geo.Boite(batiments[i].contour, out var a, out var b); g.Poser(a, b, i); }
            var enlever = new HashSet<BatimentCarte>();
            for (int i = 0; i < batiments.Count; i++)
            {
                var A = batiments[i]; Geo.Boite(A.contour, out var a, out var b);
                foreach (int j in g.Autour(a, b).Where(j => j > i).Distinct().OrderBy(j => j).ToList())
                {
                    var B = batiments[j]; if (enlever.Contains(A) || enlever.Contains(B)) continue;
                    var pa = new Paths64 { Decoupe.Vers(A.contour) }; foreach (var c in A.cours) { var q = Decoupe.Vers(c); q.Reverse(); pa.Add(q); }
                    var pb = new Paths64 { Decoupe.Vers(B.contour) }; foreach (var c in B.cours) { var q = Decoupe.Vers(c); q.Reverse(); pb.Add(q); }
                    double commun = Decoupe.Aire(Decoupe.Et(pa, pb));
                    if (commun < 0.02) continue;
                    var garde = Precision(A) >= Precision(B) ? A : B; var coupe = garde == A ? B : A;
                    if (commun > 0.9 * coupe.Aire) { var petit = A.Aire < B.Aire ? A : B; enlever.Add(petit); rapport.Add($"bâtiment {petit.id} : déjà à l'intérieur de {(petit == A ? B : A).id}, compté une seule fois"); continue; }
                    var reste = Decoupe.De(Decoupe.Moins(garde == A ? pb : pa, garde == A ? pa : pb)).OrderByDescending(Geo.Aire).ToList();
                    var c2 = reste.Count > 0 ? Contours.Simplifier(reste[0]) : null;
                    if (c2 == null || c2.Count < 3 || Geo.Aire(c2) < 2) { enlever.Add(coupe); rapport.Add($"bâtiment {coupe.id} : recouvert par {garde.id}, retiré"); continue; }
                    if (Geo.AireSignee(c2) < 0) c2.Reverse();
                    coupe.contour = c2; coupe.carte = c2; coupes++;
                    coupe.coupe |= commun > 0.2; if (commun > 0.5) { coupe.notes.Add($"coupé : chevauchait {garde.id} de {commun.ToString("0.0", I)} m²"); rapport.Add($"bâtiment {coupe.id} : chevauchait {garde.id} de {commun.ToString("0.0", I)} m², coupé"); }
                }
            }
            batiments.RemoveAll(enlever.Contains);
        }
        private static double Precision(BatimentCarte b) => (b.source != "" ? -1000 : 0) + (b.niveauxReels > 0 ? 100 : 0) + (b.tags.Count > 2 ? 20 : 0) + b.carte.Count + b.Aire * 0.0001;

        // ----- Rues et rails -----
        private static readonly Dictionary<string, ClasseVoie> Classes = new Dictionary<string, ClasseVoie>
        {
            ["trunk"] = ClasseVoie.Avenue, ["primary"] = ClasseVoie.Avenue, ["secondary"] = ClasseVoie.Avenue, ["trunk_link"] = ClasseVoie.Importante, ["primary_link"] = ClasseVoie.Importante, ["secondary_link"] = ClasseVoie.Importante,
            ["tertiary"] = ClasseVoie.Importante, ["tertiary_link"] = ClasseVoie.Importante, ["unclassified"] = ClasseVoie.Habitation, ["residential"] = ClasseVoie.Habitation, ["living_street"] = ClasseVoie.Habitation, ["road"] = ClasseVoie.Habitation,
            ["service"] = ClasseVoie.Ruelle, ["track"] = ClasseVoie.Ruelle, ["pedestrian"] = ClasseVoie.Pietonne, ["footway"] = ClasseVoie.Pietonne, ["path"] = ClasseVoie.Pietonne, ["steps"] = ClasseVoie.Pietonne, ["cycleway"] = ClasseVoie.Pietonne, ["corridor"] = ClasseVoie.Pietonne
        };
        public static double LargeurTypique(ClasseVoie c, string genre, bool sensUnique, double voiesDites)
        {
            // LA_GOULETTE_ROUTES.md, partie 3 : voies de 3,50 m sur les grands axes, de 3 m ailleurs comme dans les rues mesurées
            if (voiesDites > 0) return Math.Max(3.5, voiesDites * (c == ClasseVoie.Avenue ? 3.5 : 3));
            switch (c) { case ClasseVoie.Avenue: return 7; case ClasseVoie.Importante: return sensUnique ? 6 : 6.5; case ClasseVoie.Habitation: return 6; case ClasseVoie.Ruelle: return 3.5; default: return 2.5; }
        }

        private void LireVoies(CarteOsm osm)
        {
            foreach (var w in osm.Chemins.Values)
            {
                bool rail = w["railway"] is "light_rail" or "rail" or "tram";
                if (w["highway"] == null && !rail) continue;
                var l = osm.Points(w); if (l.Count < 2) continue;
                if (!l.Any(q => DansLaCommune(q))) continue;
                bool pont = w["bridge"] != null && w["bridge"] != "no";
                if (rail) { rails.Add(new RailCarte { id = w.id, genre = w["railway"], ligne = l, pont = pont }); continue; }
                if (w["tunnel"] == "yes" || w["area"] == "yes" || !Classes.TryGetValue(w["highway"], out var c)) { if (w["highway"] is "construction" or "proposed") rapport.Add($"voie {w.id} : {w["highway"]}, laissée de côté"); continue; }
                rues.noms.TryGetValue(w.id, out var dit); string nom = dit == null ? w["name:fr"] ?? w["name"] : dit.nom == "" ? null : dit.nom; MesureDeRue mesure = null; if (nom != null) rues.mesures.TryGetValue(nom, out mesure);
                double vraie = Metres(w["width"]), voiesDites = Metres(w["lanes"]);
                voies.Add(new VoieCarte { id = w.id, nom = nom, rondPoint = w["junction"] == "roundabout", sansMarquage = w["lane_markings"] == "no", service = w["service"], trottoirsCarte = w["sidewalk"], largeurDe = mesure is { chaussee: > 0 } ? "document" : vraie >= 1 ? "carte" : voiesDites > 0 ? "voies" : "règle", arabe = dit != null ? dit.arabe : w["name:ar"] ?? w["name"], sert = dit?.sert, origine = dit?.origine ?? OrigineNom.Carte, panneau = dit?.panneau ?? nom != null, revetement = w["surface"], mesure = mesure, genre = w["highway"], classe = c, noeuds = w.noeuds.Where(osm.Noeuds.ContainsKey).ToList(), ligne = l, sensUnique = w["oneway"] == "yes" || w["junction"] == "roundabout", pont = pont, chaussee = vraie >= 1 ? vraie : LargeurTypique(c, w["highway"], w["oneway"] == "yes", voiesDites) });
            }
        }

        // ----- Terrains -----
        private static string Genre(CarteOsm.Objet w)
        {
            if (w["natural"] is "beach" or "sand") return "plage";
            if (w["natural"] == "wetland") return "marais";
            if (w["natural"] == "water" || w["waterway"] == "riverbank" || w["landuse"] == "reservoir") return "eau";
            if (w["man_made"] == "breakwater" || w["man_made"] == "groyne") return "digue";
            if (w["man_made"] == "pier") return "ponton";
            if (w["leisure"] is "park" or "garden" or "common" or "pitch" or "playground") return "parc";
            if (w["landuse"] is "grass" or "village_green" or "recreation_ground" or "meadow") return "herbe";
            if (w["landuse"] is "greenfield" or "brownfield" || w["natural"] is "heath" or "scrub") return "terrain vide";
            if (w["amenity"] == "parking") return "parking";
            if (w["railway"] == "platform" || w["public_transport"] == "platform") return "quai de gare";
            if (w["highway"] != null && (w["area"] == "yes")) return "place";
            if (w["landuse"] == "industrial" || w["landuse"] == "port" || w["landuse"] == "harbour") return "industrie";
            if (w["landuse"] == "construction") return "chantier";
            if (w["landuse"] == "military") return "zone fermée";
            if (w["place"] == "square") return "place";
            return null;
        }
        private void LireZones(CarteOsm osm)
        {
            foreach (var w in osm.Chemins.Values)
            {
                string g = Genre(w); if (g == null || w["building"] != null) continue;
                var l = w.Ferme ? osm.Contour(w) : osm.Points(w);
                if (!w.Ferme && g is not ("digue" or "ponton")) continue;
                if (l.Count < 2 || !(l.Any(DansLaCommune) || g is "digue" or "plage" or "eau")) continue;
                if (w.Ferme && Geo.AireSignee(l) < 0) l.Reverse();
                zones.Add(new ZoneCarte { id = w.id, genre = g, contour = l, tags = w.tags });
            }
            foreach (var r in osm.Relations.Values)
            {
                string g = Genre(r); if (g == null || r["building"] != null) continue;
                var dedans = osm.Anneaux(r, "inner");
                foreach (var c in osm.Anneaux(r, "outer"))
                {
                    if (!c.Any(DansLaCommune) && g != "eau") continue;
                    if (Geo.AireSignee(c) < 0) c.Reverse();
                    zones.Add(new ZoneCarte { id = -r.id, genre = g, contour = c, trous = dedans.Where(t => Geo.Dedans(c, t[0])).ToList(), tags = r.tags });
                }
            }
        }

        /// <summary>La côte d'OpenStreetMap a toujours la terre à sa gauche. On ferme ses bouts sur la boîte pour obtenir la terre ferme.</summary>
        private void LireCote(CarteOsm osm, ReglagesImport r)
        {
            var bouts = osm.Chemins.Values.Where(w => w["natural"] == "coastline").Select(w => new List<long>(w.noeuds.Where(osm.Noeuds.ContainsKey))).Where(l => l.Count > 1).ToList();
            var chaines = new List<List<long>>();
            while (bouts.Count > 0)
            {
                var a = bouts[0]; bouts.RemoveAt(0);
                for (bool encore = true; encore;)
                {
                    encore = false;
                    for (int i = 0; i < bouts.Count; i++)
                    {
                        if (bouts[i][0] == a[a.Count - 1] && a[0] != a[a.Count - 1]) a.AddRange(bouts[i].Skip(1)); else if (bouts[i][bouts[i].Count - 1] == a[0] && a[0] != a[a.Count - 1]) a.InsertRange(0, bouts[i].Take(bouts[i].Count - 1)); else continue;
                        bouts.RemoveAt(i); encore = true; break;
                    }
                }
                chaines.Add(a);
            }
            foreach (var c in chaines) cote.Add(c.Select(i => osm.Noeuds[i].p).ToList());
            terre = Terre.Fermer(cote, r.min, r.max, rapport);
        }
    }

    internal static class Terre
    {
        /// <summary>Coupe la côte à la boîte, puis referme en suivant le bord de la boîte, la terre à gauche.</summary>
        public static List<List<P2>> Fermer(List<List<P2>> cote, P2 min, P2 max, List<string> rapport)
        {
            var anneaux = new List<List<P2>>(); var morceaux = new List<List<P2>>();
            foreach (var c in cote)
            {
                if (P2.Distance(c[0], c[c.Count - 1]) < 1e-6 && c.All(q => Dans(q, min, max))) { anneaux.Add(c.Take(c.Count - 1).ToList()); continue; }
                List<P2> m = null;
                for (int i = 0; i < c.Count; i++)
                {
                    if (i > 0 && Couper(c[i - 1], c[i], min, max, out var e, out var s))
                    {
                        if (m == null) m = new List<P2> { e };
                        m.Add(s);
                        if (!Dans(c[i], min, max)) { morceaux.Add(m); m = null; }
                    }
                }
                if (m != null && m.Count > 1) morceaux.Add(m);
            }
            double L = max.x - min.x, H = max.z - min.z, tour = 2 * (L + H);
            double Place(P2 q) { double b = Math.Abs(q.z - min.z), d = Math.Abs(q.x - max.x), h = Math.Abs(q.z - max.z), g = Math.Abs(q.x - min.x), k = Math.Min(Math.Min(b, d), Math.Min(h, g)); if (k > 1) return -1; return k == b ? q.x - min.x : k == d ? L + q.z - min.z : k == h ? L + H + max.x - q.x : 2 * L + H + max.z - q.z; }
            P2 Coin(int i) { switch (i & 3) { case 0: return min; case 1: return new P2(max.x, min.z); case 2: return max; default: return new P2(min.x, max.z); } }
            double PlaceCoin(int i) { switch (i & 3) { case 0: return 0; case 1: return L; case 2: return L + H; default: return 2 * L + H; } }
            var reste = morceaux.Where(m => { bool ok = Place(m[0]) >= 0 && Place(m[m.Count - 1]) >= 0; if (!ok) rapport.Add($"côte : un morceau s'arrête en {m[0]} ou {m[m.Count - 1]}, laissé de côté"); return ok; }).ToList();
            while (reste.Count > 0)
            {
                var a = new List<P2>(reste[0]); var debut = reste[0]; reste.RemoveAt(0);
                for (int garde = 0; garde < 1000; garde++)
                {
                    // La terre est à gauche : en sortant de la boîte, on suit le bord dans le sens inverse des aiguilles jusqu'à la prochaine entrée
                    double p = Place(a[a.Count - 1]); double Avance(double q) { double d = q - p; return d < 0 ? d + tour : d; }
                    List<P2> suivant = debut; double m = Avance(Place(debut[0])); foreach (var x in reste) if (Avance(Place(x[0])) < m) { m = Avance(Place(x[0])); suivant = x; }
                    foreach (int i in Enumerable.Range(0, 4).Where(i => Avance(PlaceCoin(i)) < m).OrderBy(i => Avance(PlaceCoin(i)))) a.Add(Coin(i));
                    if (suivant == debut) break;
                    a.AddRange(suivant); reste.Remove(suivant);
                }
                anneaux.Add(a);
            }
            return Decoupe.De(Decoupe.Union(Decoupe.Vers(anneaux)));
        }
        private static bool Dans(P2 q, P2 a, P2 b) => q.x >= a.x && q.x <= b.x && q.z >= a.z && q.z <= b.z;
        private static bool Couper(P2 a, P2 b, P2 min, P2 max, out P2 e, out P2 s)
        {
            double t0 = 0, t1 = 1; P2 d = b - a; e = a; s = b;
            bool Bord(double p, double q) { if (Math.Abs(p) < 1e-12) return q >= 0; double r = q / p; if (p < 0) { if (r > t1) return false; if (r > t0) t0 = r; } else { if (r < t0) return false; if (r < t1) t1 = r; } return true; }
            if (!(Bord(-d.x, a.x - min.x) && Bord(d.x, max.x - a.x) && Bord(-d.z, a.z - min.z) && Bord(d.z, max.z - a.z))) return false;
            e = a + d * t0; s = a + d * t1; return true;
        }
    }
}
