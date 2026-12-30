using System;
using System.Collections.Generic;
using System.Linq;

namespace TunisNoir.Ville
{
    /// <summary>Les grandes familles de lieux : une couleur chacune sur les cartes.</summary>
    public enum FamilleLieu { Logement, Commerce, Restauration, Argent, Hotel, Sante, Ecole, Administration, Securite, Transport, Port, Industrie, Culte, Histoire, Loisirs, Nature, Annexe, Divers }

    /// <summary>D'où vient l'information, du plus sûr au moins sûr. Equipe : noté à la main. Carte : écrit dans OpenStreetMap. Proche : un point de la carte à moins de 15 m. Terrain : le terrain autour. Suppose : inventé d'après la rue et la taille.</summary>
    public enum OrigineLieu { Equipe, Carte, Proche, Terrain, Suppose, /// <summary>Un document dit qu'il est dans cette rue, pas dans quel bâtiment.</summary>
        Document, /// <summary>Une liste de vrais commerces ouverts (docs/Cartes/commerces_ouverts.csv) : le genre est vrai, le bâtiment est le plus proche.</summary>
        Annuaire }

    /// <summary>Une chose qu'on trouve dans un bâtiment : une banque, un café, une école.</summary>
    public class UsageLieu { public string genre; public OrigineLieu origine; /// <summary>L'objet d'OpenStreetMap, ou rien.</summary>
        public string source = ""; }

    /// <summary>Un vrai lieu ouvert, sans son nom (docs/Cartes/commerces_ouverts.csv). bon : à moins de 8 m du bâtiment ; moyen : moins de 15 m ; faible : ignoré.</summary>
    public class CommerceReel
    {
        public long batiment; public string genre = ""; public bool sur;
        /// <summary>Seules les trois premières colonnes servent : bâtiment, genre, sûreté.</summary>
        public static List<CommerceReel> Lire(IEnumerable<string> lignes, List<string> fautes = null)
        {
            var l = new List<CommerceReel>();
            foreach (var s in lignes.Skip(1))
            {
                var c = s.Split(','); if (c.Length < 3 || c[0].Trim() == "" || c[0].StartsWith("#")) continue; string genre = c[1].Trim().ToLowerInvariant(), surete = c[2].Trim();
                if (!long.TryParse(c[0], out long id) || !Usages.Existe(genre) || surete is not ("bon" or "moyen" or "faible")) { fautes?.Add("ligne non comprise : " + s); continue; }
                if (surete != "faible") l.Add(new CommerceReel { batiment = id, genre = genre, sur = surete == "bon" });
            }
            return l;
        }
    }

    /// <summary>Ce qu'est chaque bâtiment : sa forme (maison, immeuble…) et ce qu'on y trouve. Aucun vrai nom, seulement le genre.</summary>
    public static class Usages
    {
        /// <summary>Tous les genres connus. En ajouter un ici suffit pour l'avoir dans l'outil et sur les cartes.</summary>
        public static readonly (string genre, FamilleLieu famille)[] Genres = Table(
            (FamilleLieu.Logement, "maison;villa;immeuble"), (FamilleLieu.Annexe, "annexe;abri;garage privé;bâtiment"),
            (FamilleLieu.Commerce, "magasin;épicerie;supermarché;centre commercial;marché;boulangerie;pâtisserie;boucherie;poissonnerie;marchand de légumes;vêtements;coiffeur;téléphonie;quincaillerie;tabac;laverie;garage automobile;vente de voitures;station-service;lavage auto;borne de recharge;agence de voyages;agence immobilière;bureau;atelier"),
            (FamilleLieu.Restauration, "café;restaurant;restauration rapide;bar;glacier"), (FamilleLieu.Argent, "banque;distributeur;bureau de change"), (FamilleLieu.Hotel, "hôtel;maison d'hôtes;auberge"),
            (FamilleLieu.Sante, "hôpital;clinique;pharmacie;médecin;dentiste"), (FamilleLieu.Ecole, "école;jardin d'enfants;collège;université"), (FamilleLieu.Administration, "mairie;administration;tribunal;poste;bâtiment public;maison de quartier"),
            (FamilleLieu.Securite, "police;douane;zone militaire"), (FamilleLieu.Transport, "gare;gare maritime;passage à niveau;pont"), (FamilleLieu.Port, "port;bâtiment du port;port de plaisance;digue;ponton;phare;feu;balise ou quai"),
            (FamilleLieu.Industrie, "usine;entrepôt;centrale électrique;transformateur;réservoir;cheminée;antenne;chantier;déchèterie;ouvrage"), (FamilleLieu.Culte, "mosquée;église;synagogue;lieu de culte;cimetière"), (FamilleLieu.Histoire, "fort;rempart;monument;lieu historique;site à voir;ruine"),
            (FamilleLieu.Loisirs, "cinéma;théâtre;bibliothèque;centre culturel;salle des fêtes;boîte de nuit;casino;salle de sport;stade;terrain de sport;piscine;centre sportif;club"), (FamilleLieu.Nature, "parc;jardin;espace public;plage;marais;terrain vide"), (FamilleLieu.Divers, "point d'information;service"));
        private static (string, FamilleLieu)[] Table(params (FamilleLieu f, string l)[] t) => t.SelectMany(x => x.l.Split(';').Select(g => (g, x.f))).ToArray();
        private static readonly Dictionary<string, FamilleLieu> familles = Genres.ToDictionary(g => g.genre, g => g.famille);
        public static bool Existe(string genre) => genre != null && familles.ContainsKey(genre);
        public static FamilleLieu Famille(string genre) => genre != null && familles.TryGetValue(genre, out var f) ? f : FamilleLieu.Divers;
        /// <summary>Une forme de bâtiment, pas un lieu où l'on va.</summary>
        public static bool EstUneForme(string genre) => Famille(genre) is FamilleLieu.Logement or FamilleLieu.Annexe || genre == "entrepôt";
        public static string Nom(FamilleLieu f) => f switch { FamilleLieu.Argent => "Banque et argent", FamilleLieu.Hotel => "Hôtel", FamilleLieu.Sante => "Santé", FamilleLieu.Ecole => "École", FamilleLieu.Securite => "Police et douane", FamilleLieu.Port => "Port et mer", FamilleLieu.Culte => "Lieu de culte", FamilleLieu.Histoire => "Histoire", FamilleLieu.Loisirs => "Sport et loisirs", FamilleLieu.Annexe => "Annexe et abri", _ => f.ToString() };
        public static string Dire(OrigineLieu o) => o switch { OrigineLieu.Equipe => "noté par l'équipe", OrigineLieu.Carte => "carte", OrigineLieu.Proche => "carte, bâtiment le plus proche", OrigineLieu.Terrain => "carte, terrain autour", OrigineLieu.Document => "document, bâtiment à confirmer", OrigineLieu.Annuaire => "commerce réel, bâtiment le plus proche", _ => "supposé" };

        /// <summary>Le genre précis d'un lieu de la carte, d'après ses étiquettes. type : la grande catégorie déjà trouvée par LieuxSpeciaux.</summary>
        public static string Preciser(string type, Func<string, string> o)
        {
            string a = o("amenity"), s = o("shop"), t = o("tourism"), le = o("leisure"), m = o("man_made"), h = o("historic"), r = o("religion"), b = o("building");
            switch (type)
            {
                case "lieu de culte": return r == "muslim" || b == "mosque" ? "mosquée" : r == "christian" || b is "church" or "cathedral" or "chapel" ? "église" : r == "jewish" || b == "synagogue" ? "synagogue" : "lieu de culte";
                case "historique": return h is "castle" or "fort" || b == "fort" ? "fort" : h is "monument" or "memorial" ? "monument" : o("barrier") == "city_wall" ? "rempart" : "lieu historique";
                case "santé": return a switch { "clinic" => "clinique", "pharmacy" => "pharmacie", "doctors" => "médecin", "dentist" => "dentiste", _ => o("healthcare") == "pharmacy" ? "pharmacie" : a == "hospital" || b == "hospital" ? "hôpital" : "médecin" };
                case "école": return a == "university" ? "université" : a == "college" || b == "college" ? "collège" : a == "kindergarten" || b == "kindergarten" ? "jardin d'enfants" : "école";
                case "administration": return a switch { "townhall" => "mairie", "courthouse" => "tribunal", "community_centre" => "maison de quartier", "public_building" => "bâtiment public", _ => b == "public" ? "bâtiment public" : "administration" };
                case "hôtel": return t == "guest_house" ? "maison d'hôtes" : t == "hostel" ? "auberge" : "hôtel";
                case "restaurant": return a is "fast_food" or "food_court" ? "restauration rapide" : a is "bar" or "pub" ? "bar" : a == "ice_cream" ? "glacier" : "restaurant";
                case "banque": return a == "atm" ? "distributeur" : a == "bureau_de_change" ? "bureau de change" : "banque";
                case "station-service": return a == "car_wash" ? "lavage auto" : a == "charging_station" ? "borne de recharge" : "station-service";
                case "spectacle et culture": return a switch { "cinema" => "cinéma", "theatre" => "théâtre", "library" => "bibliothèque", "events_venue" => "salle des fêtes", "nightclub" => "boîte de nuit", "casino" => "casino", _ => "centre culturel" };
                case "commerce": return s switch { "convenience" => "épicerie", "supermarket" => "supermarché", "mall" or "department_store" => "centre commercial", "bakery" => "boulangerie", "pastry" or "confectionery" => "pâtisserie", "butcher" => "boucherie", "seafood" => "poissonnerie", "greengrocer" => "marchand de légumes", "clothes" or "shoes" or "boutique" => "vêtements", "hairdresser" or "beauty" => "coiffeur", "mobile_phone" => "téléphonie", "hardware" or "doityourself" => "quincaillerie", "tobacco" => "tabac", "laundry" or "dry_cleaning" => "laverie", "car_repair" => "garage automobile", "car" => "vente de voitures", "travel_agency" => "agence de voyages", "estate_agent" => "agence immobilière", _ => "magasin" };
                case "zone fermée": return a == "police" ? "police" : "zone militaire";
                case "centrale électrique": return o("power") == "substation" ? "transformateur" : "centrale électrique";
                case "port": return a == "ferry_terminal" ? "gare maritime" : "port";
                case "sport": return le switch { "stadium" => "stade", "fitness_centre" => "salle de sport", "pitch" or "track" => "terrain de sport", "swimming_pool" => "piscine", _ => "centre sportif" };
                case "parc": return le == "garden" ? "jardin" : le == "common" ? "espace public" : le == "resort" ? "port de plaisance" : "parc";
                case "tourisme": return "site à voir";
                case "information": return "point d'information";
                case "service": return a == "prep_school" ? "école" : "service";
                case "digue ou ponton": return m == "pier" ? "ponton" : "digue";
                case "phare ou feu": return m == "lighthouse" ? "phare" : "feu";
                case "déchets": return "déchèterie";
                default: return Existe(type) ? type : "service";
            }
        }
        /// <summary>Ces terrains disent quelque chose des bâtiments posés dessus. Une plage ou un terrain vide, non.</summary>
        private static bool CompteDedans(LieuSpecial l) => Famille(l.genre) is not (FamilleLieu.Nature or FamilleLieu.Transport or FamilleLieu.Divers or FamilleLieu.Annexe or FamilleLieu.Logement) && l.genre is not ("chantier" or "ruine" or "rempart" or "digue" or "ponton" or "phare" or "feu" or "ouvrage" or "cimetière" or "antenne" or "réservoir" or "cheminée" or "port de plaisance");
        private static string Metier(string m) => m switch { "restaurant de poisson" => "restaurant", "casse-croûte" => "restauration rapide", "barbier" => "coiffeur", "légumes" => "marchand de légumes", "garage" => "garage automobile", "dépôt" => "entrepôt", _ => Existe(m) ? m : "magasin" };

        /// <summary>Le mot affiché : le premier lieu, sinon la forme.</summary>
        public static string Principal(FicheBatiment f) => f.usages.Count > 0 ? f.usages[0].genre : f.forme;
        public static OrigineLieu Origine(FicheBatiment f) => f.usages.Count > 0 ? f.usages[0].origine : f.formeOrigine;

        /// <summary>Tout dernier passage de la génération : ne tire rien au sort et ne change aucune autre décision.</summary>
        public static void Decider(CoherenceVille v)
        {
            foreach (var f in v.fiches)
            {
                var b = v.plan.Batiment(f.id); Forme(f, b); f.usages.Clear(); string x = b["building"]; bool petit = f.forme is "annexe" or "abri" or "garage privé"; var reels = v.commerces[f.id].Where(r => r.sur || !petit).ToList();
                foreach (var l in LieuxSpeciaux.Dans(v.plan, f.id)) f.usages.Add(new UsageLieu { genre = l.genre, origine = l.sur ? OrigineLieu.Carte : OrigineLieu.Proche, source = l.source });
                // Un café dans un grand hall du port : c'est d'abord un bâtiment du port
                if (f.usages.Count > 0 && b.Aire > 1000 && (Famille(f.usages[0].genre) is FamilleLieu.Restauration or FamilleLieu.Divers) && LieuxSpeciaux.Autour(v.plan, f.id) is LieuSpecial p && p.genre == "port") f.usages.Insert(0, new UsageLieu { genre = "bâtiment du port", origine = OrigineLieu.Terrain, source = p.source });
                if (f.usages.Count == 0 && reels.Count == 0) { string dit = x switch { "commercial" or "retail" or "supermarket" => "magasin", "office" => "bureau", "train_station" => "gare", _ => null }; if (dit != null) f.usages.Add(new UsageLieu { genre = dit, origine = OrigineLieu.Carte }); }
                if (f.usages.Count == 0 && LieuxSpeciaux.De(v.plan, f.id) is LieuSpecial t && CompteDedans(t)) f.usages.Add(new UsageLieu { genre = t.genre == "port" ? "bâtiment du port" : t.genre, origine = OrigineLieu.Terrain, source = t.source });
                // Les vrais commerces s'ajoutent à la carte et passent avant ce qui est supposé. La forme et la façade ne changent pas : le lieu est au rez-de-chaussée
                foreach (var r in reels.OrderByDescending(r => r.sur)) if (!f.usages.Any(u => u.genre == r.genre)) f.usages.Add(new UsageLieu { genre = r.genre, origine = OrigineLieu.Annuaire });
                if (f.usages.Count == 0 && f.metier != "" && f.forme is not ("annexe" or "abri" or "garage privé")) f.usages.Add(new UsageLieu { genre = Metier(f.metier), origine = OrigineLieu.Suppose });
                if (v.corrections.TryGetValue(f.id, out var c)) { if (c.type != "") f.formeOrigine = OrigineLieu.Equipe; Imposer(f, c.usage); }
            }
        }
        private static void Forme(FicheBatiment f, BatimentCarte b)
        {
            string dit = b["building"] switch { "apartments" => "immeuble", "house" or "detached" or "terrace" or "semidetached_house" or "bungalow" => "maison", "carport" or "roof" => "abri", "garage" or "garages" => "garage privé", "warehouse" or "hangar" => "entrepôt", _ => null };
            f.formeOrigine = dit != null ? OrigineLieu.Carte : OrigineLieu.Suppose;
            f.forme = dit ?? (f.type == TypeBatiment.Abri ? "abri" : f.type == TypeBatiment.Annexe ? "annexe" : f.type == TypeBatiment.Reserve ? "bâtiment" : f.type == TypeBatiment.Atelier ? "entrepôt" : Grand(f, b) ? "immeuble" : f.type == TypeBatiment.Villa ? "villa" : "maison");
            static bool Grand(FicheBatiment f, BatimentCarte b) => f.niveaux.Count >= 3 || b.Aire >= 260;
        }
        /// <summary>Ce que l'équipe a noté passe avant tout. « banque » ou « banque + café » ; « banque ? » : le lieu existe, le bâtiment est à confirmer ; une forme seule (« maison ») dit qu'il n'y a pas de lieu. Rend ce qui n'est pas compris, ou "".</summary>
        public static string Imposer(FicheBatiment f, string texte)
        {
            if (string.IsNullOrWhiteSpace(texte)) return ""; bool Doute(string m) => m.EndsWith("?"); var dits = texte.Split('+').Select(m => m.Trim().ToLowerInvariant()).Where(m => m.Trim('?', ' ') != "").ToList(); var mots = dits.Select(m => m.TrimEnd('?', ' ')).ToList(); var faux = mots.Where(m => !Existe(m)).ToList(); if (faux.Count > 0) return string.Join(", ", faux);
            foreach (var m in mots.Where(EstUneForme)) { f.forme = m; f.formeOrigine = OrigineLieu.Equipe; } f.usages = dits.Where(m => !EstUneForme(m.TrimEnd('?', ' '))).Select(m => new UsageLieu { genre = m.TrimEnd('?', ' '), origine = Doute(m) ? OrigineLieu.Document : OrigineLieu.Equipe }).ToList(); return "";
        }
    }
}
