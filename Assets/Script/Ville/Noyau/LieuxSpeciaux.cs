using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace TunisNoir.Ville
{
    /// <summary>Ce qu'il y a à un endroit, d'après les étiquettes de la carte. Aucun vrai nom de commerce n'est gardé.</summary>
    public class LieuSpecial
    {
        /// <summary>n, w ou r suivi du numéro d'OpenStreetMap.</summary>
        public string source; public string type; /// <summary>Le genre précis : pharmacie, police, gare maritime… (Usages.Genres).</summary>
        public string genre; public P2 p; public double rayon; public bool sur; public string etiquettes;
        /// <summary>0 si le lieu n'est pas un bâtiment.</summary>
        public long batiment; public string remarque = ""; public List<P2> contour;
        /// <summary>Jamais généré : bloc gris réservé (docs/BATIMENTS.md, partie 5).</summary>
        public bool reserve;
        /// <summary>Trouvé dans la carte, mais ce n'est pas un lieu : la remarque dit pourquoi.</summary>
        public bool ecarte;
    }

    /// <summary>Lit les étiquettes des bâtiments, des terrains et des points.</summary>
    public static class LieuxSpeciaux
    {
        /// <summary>Tout ce que le tableau de la partie 5 demande de lire. L'ordre compte : le plus précis d'abord.</summary>
        private static (string type, double rayon) Type(CarteOsm.Objet o)
        {
            string a = o["amenity"], b = o["building"], r = o["railway"], m = o["man_made"], l = o["landuse"], h = o["historic"], g = o["government"], t = o["tourism"], n = o["natural"], s = o["shop"], le = o["leisure"], of = o["office"], p = o["power"], mi = o["military"];
            if (a == "place_of_worship" || b is "mosque" or "church" or "synagogue" or "cathedral" or "chapel") return ("lieu de culte", 80);
            if (h != null || b == "fort" || o["barrier"] == "city_wall") return ("historique", 100);
            if (r is "station" or "halt") return ("gare", 150);
            if (r is "level_crossing" or "crossing") return ("passage à niveau", 40);
            if (a == "customs" || g == "customs" || a == "police" && Dit(o, "douane", "جمارك", "ديوانة")) return ("douane", 80);
            if (a == "police" || l == "military" || mi != null) return ("zone fermée", 80);
            if (p is "plant" or "substation" or "generator" || Dit(o, "centrale électrique")) return ("centrale électrique", 200);
            if (o["industrial"] == "port" || l is "port" or "harbour" || o["harbour"] != null || a == "ferry_terminal") return ("port", 200);
            if (a is "school" or "college" or "kindergarten" or "university" || b is "school" or "college" or "kindergarten") return ("école", 100);
            if (a is "hospital" or "clinic" or "pharmacy" or "doctors" or "dentist" || o["healthcare"] != null || b == "hospital") return ("santé", 80);
            if (a is "recycling" or "waste_disposal" or "waste_transfer_station" || l == "landfill") return ("déchets", 60);
            if (a is "townhall" or "courthouse" or "public_building" or "community_centre" or "post_office" || of == "government" || b is "public" or "government" || g != null) return (a == "post_office" ? "poste" : "administration", 60);
            if (t is "hotel" or "guest_house" or "hostel" or "motel" || b == "hotel") return ("hôtel", 60);
            if (a is "cafe") return ("café", 40);
            if (a is "restaurant" or "fast_food" or "bar" or "pub" or "ice_cream" or "food_court") return ("restaurant", 40);
            if (a is "bank" or "atm" or "bureau_de_change") return ("banque", 40);
            if (a is "fuel" or "charging_station" or "car_wash") return ("station-service", 60);
            if (a == "marketplace") return ("marché", 80);
            if (a is "cinema" or "theatre" or "arts_centre" or "library" or "events_venue" or "nightclub" or "casino") return ("spectacle et culture", 60);
            if (s != null) return ("commerce", 30);
            if (o["craft"] != null || b is "industrial" or "warehouse" or "hangar" or "manufacture" || l == "industrial" || m == "works") return (b is "warehouse" or "hangar" ? "entrepôt" : o["craft"] != null ? "atelier" : "usine", 80);
            if (l is "construction" || b is "construction" || o["construction"] != null) return ("chantier", 60);
            if (b == "ruins" || o["ruins"] != null || o["abandoned"] != null || o.tags.Keys.Any(k => k.StartsWith("abandoned:") || k.StartsWith("disused:"))) return ("ruine", 60);
            if (l is "brownfield" or "greenfield") return ("terrain vide", 40);
            if (l == "cemetery" || a == "grave_yard") return ("cimetière", 60);
            if (n == "wetland") return ("marais", 100);
            if (n == "beach") return ("plage", 150);
            if (of != null) return ("bureau", 30);
            if (o["club"] != null) return ("club", 60);
            if (le is "sports_centre" or "stadium" or "pitch" or "swimming_pool" or "fitness_centre" or "track" or "sports_hall") return ("sport", 60);
            if (le is "marina" or "slipway") return ("port de plaisance", 100);
            if (le != null) return ("parc", 40);
            if (t != null) return (t is "information" ? "information" : "tourisme", 40);
            if (m != null) return (m is "breakwater" or "pier" or "groyne" or "quay" ? "digue ou ponton" : m is "lighthouse" or "beacon" ? "phare ou feu" : m is "storage_tank" or "silo" or "water_tower" ? "réservoir" : m is "chimney" ? "cheminée" : m is "mast" or "tower" or "antenna" or "communications_tower" ? "antenne" : m is "bridge" ? "pont" : "ouvrage", 60);
            if (o.tags.Keys.Any(k => k.StartsWith("seamark"))) return ("balise ou quai", 60);
            if (o["barrier"] != null) return ("clôture ou barrière", 10);
            if (p != null) return ("ligne électrique", 10);
            if (a != null) return (a is "parking" or "parking_entrance" or "taxi" or "bus_station" or "fountain" or "toilets" or "bench" or "waste_basket" ? "équipement" : "service", 30);
            return (null, 0);
        }
        private static bool Dit(CarteOsm.Objet o, params string[] mots) => o.tags.Any(t => t.Key.StartsWith("name") && mots.Any(m => t.Value.IndexOf(m, StringComparison.OrdinalIgnoreCase) >= 0));
        private static bool Interesse(string k) => k is "landuse" or "industrial" or "harbour" or "amenity" or "government" or "office" or "power" or "man_made" or "craft" or "railway" or "historic" or "military" or "barrier" or "shop" or "leisure" or "club" or "tourism" or "natural" or "building" or "ruins" or "construction" or "healthcare" || k.StartsWith("seamark:type") || k.StartsWith("abandoned") || k.StartsWith("disused");
        /// <summary>Les étiquettes utiles, sans aucun nom : un vrai commerce ne doit pas entrer dans le jeu.</summary>
        private static string Etiquettes(CarteOsm.Objet o) => string.Join(" ; ", o.tags.Where(t => Interesse(t.Key) && !(t.Key == "building" && t.Value == "yes")).OrderBy(t => t.Key, StringComparer.Ordinal).Select(t => t.Key + "=" + t.Value));

        public static void Lire(PlanVille plan, CarteOsm osm)
        {
            var parId = plan.batiments.ToDictionary(b => b.id);
            var grille = new Grille<BatimentCarte>(25); foreach (var b in plan.batiments) { Geo.Boite(b.contour, out var u, out var v); grille.Poser(u, v, b); }
            void Ajouter(LieuSpecial l) { l.reserve = l.type is "lieu de culte" or "historique" or "gare"; plan.lieux.Add(l); }

            string Genre(string type, CarteOsm.Objet o) => Usages.Preciser(type, k => o[k]);
            // Les bâtiments et les terrains
            foreach (var w in osm.Chemins.Values)
            {
                var (type, rayon) = Type(w); if (type == null) continue;
                var c = osm.Contour(w); if (c.Count == 0 || !c.Any(plan.DansLaCommune)) continue;
                var l = new LieuSpecial { source = "w" + w.id, type = type, genre = Genre(type, w), rayon = rayon, sur = true, etiquettes = Etiquettes(w), p = w.Ferme && c.Count > 2 ? Geo.Centre(c) : c[c.Count / 2], contour = w.Ferme ? c : null };
                if (w["building"] is string x && x != "no") { if (parId.ContainsKey(w.id)) l.batiment = w.id; else l.remarque = "bâtiment retiré au nettoyage, voir le rapport"; }
                Ecarter(l, w); Ajouter(l);
            }
            foreach (var r in osm.Relations.Values)
            {
                if (r["type"] is not ("multipolygon" or "site")) continue;
                var (type, rayon) = Type(r); if (type == null) continue;
                int i = 0;
                foreach (var c in osm.Anneaux(r, "outer"))
                {
                    if (!c.Any(plan.DansLaCommune)) { i++; continue; }
                    var l = new LieuSpecial { source = "r" + r.id + (i > 0 ? "/" + i : ""), type = type, genre = Genre(type, r), rayon = rayon, sur = true, etiquettes = Etiquettes(r), p = Geo.Centre(c), contour = c };
                    if (r["building"] is string x && x != "no" && parId.ContainsKey(-(r.id * 10 + i))) l.batiment = -(r.id * 10 + i);
                    Ajouter(l); i++;
                }
            }
            // Les points : le bâtiment qui les contient, sinon le plus proche à moins de 15 m
            foreach (var n in osm.Noeuds.Values.Where(n => n.tags.Count > 0 && plan.DansLaCommune(n.p)))
            {
                var (type, rayon) = Type(n); if (type == null) continue;
                var l = new LieuSpecial { source = "n" + n.id, type = type, genre = Genre(type, n), rayon = rayon, sur = true, etiquettes = Etiquettes(n), p = n.p };
                Ecarter(l, n);
                if (!l.ecarte && type is not ("gare" or "passage à niveau" or "phare ou feu" or "balise ou quai" or "équipement" or "digue ou ponton" or "antenne" or "ligne électrique"))
                {
                    var proche = grille.Autour(n.p, 15).Distinct().Select(b => (b, d: Geo.Dedans(b.contour, n.p) ? 0 : Geo.AuContour(b.contour, n.p))).Where(x => x.d <= 15).OrderBy(x => x.d).ThenBy(x => x.b.id).ToList();
                    if (proche.Count > 0) { l.batiment = proche[0].b.id; l.sur = proche[0].d == 0; if (!l.sur) l.remarque = $"deviné : bâtiment le plus proche, à {proche[0].d.ToString("0.0", CultureInfo.InvariantCulture)} m"; }
                    else l.remarque = "aucun bâtiment à moins de 15 m";
                }
                Ajouter(l);
            }
            plan.lieux.Sort((x, y) => { int c = x.ecarte.CompareTo(y.ecarte); if (c == 0) c = string.CompareOrdinal(x.type, y.type); return c != 0 ? c : string.CompareOrdinal(x.source, y.source); });

            // Un terrain s'applique à tous les bâtiments à l'intérieur ; en cas de doute, le plus petit, donc le plus précis, gagne
            var terrains = plan.lieux.Where(l => l.contour != null && l.batiment == 0 && !l.ecarte && l.type is not ("digue ou ponton" or "clôture ou barrière" or "parc" or "équipement")).OrderBy(l => Geo.Aire(l.contour)).ToList();
            foreach (var b in plan.batiments)
            {
                P2 c = b.Centre; var t = terrains.FirstOrDefault(l => Geo.Dedans(l.contour, c));
                if (t != null) dansUnTerrain[(plan, b.id)] = t;
            }
        }
        private static readonly Dictionary<(PlanVille, long), LieuSpecial> dansUnTerrain = new Dictionary<(PlanVille, long), LieuSpecial>();

        /// <summary>Tout ce que la carte place dans ce bâtiment, le plus important d'abord.</summary>
        public static IEnumerable<LieuSpecial> Dans(PlanVille plan, long batiment) => plan.lieux.Where(x => x.batiment == batiment && !x.ecarte).OrderByDescending(x => x.reserve).ThenByDescending(x => x.sur).ThenByDescending(x => x.rayon).ThenBy(x => x.source, StringComparer.Ordinal);
        /// <summary>Le terrain où ce bâtiment est posé : port, usine, école… ou null.</summary>
        public static LieuSpecial Autour(PlanVille plan, long batiment) => dansUnTerrain.TryGetValue((plan, batiment), out var t) ? t : null;
        /// <summary>Le lieu le plus précis qui concerne ce bâtiment, ou null.</summary>
        public static LieuSpecial De(PlanVille plan, long batiment)
        {
            var l = Dans(plan, batiment).FirstOrDefault();
            return l ?? Autour(plan, batiment);
        }

        private static void Ecarter(LieuSpecial l, CarteOsm.Objet o)
        {
            if (l.type == "clôture ou barrière") { l.ecarte = true; l.remarque = "clôture, mur ou borne isolée : tracé utile au sol, pas un lieu"; }
            else if (l.type == "ligne électrique") { l.ecarte = true; l.remarque = "poteau ou câble : décor, pas un lieu"; }
            else if (o["route"] != null || o.tags.Keys.Any(k => k is "disused:route" or "abandoned:route")) { l.ecarte = true; l.remarque = "ancienne ligne de transport : pas un lieu"; }
            else if (l.type == "équipement") { l.ecarte = true; l.remarque = "équipement de rue ou parking : pas un lieu avec un rôle"; }
        }

        public static string Csv(PlanVille plan)
        {
            var s = new StringBuilder("identifiant,type,genre,x,z,latitude,longitude,rayon,batiment,etiquettes,certitude,traitement,remarque\n");
            string D(double x, string f) => x.ToString(f, CultureInfo.InvariantCulture); foreach (var l in plan.lieux) { CarteOsm.EnDegres(l.p, out double lon, out double lat); s.Append(string.Join(",", l.source, l.type, l.genre, D(l.p.x, "0.0"), D(l.p.z, "0.0"), D(lat, "0.000000"), D(lon, "0.000000"), l.rayon.ToString("0", CultureInfo.InvariantCulture), l.batiment == 0 ? "" : l.batiment.ToString(CultureInfo.InvariantCulture), Champ(l.etiquettes), l.ecarte ? "" : l.sur ? "sûr" : "deviné", l.ecarte ? "écarté" : l.reserve ? "réservé (fait à la main)" : "lu", Champ(l.remarque))).Append('\n'); }
            return s.ToString();
        }
        public static string Champ(string s) => s.IndexOfAny(new[] { ',', '"', '\n' }) < 0 ? s : "\"" + s.Replace("\"", "\"\"") + "\"";
    }
}
