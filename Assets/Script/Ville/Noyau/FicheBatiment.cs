using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace TunisNoir.Ville
{
    /// <summary>Une ouverture dans un mur. s : milieu de l'ouverture, en mètres depuis le début du mur.</summary>
    public class Ouverture
    {
        public int mur, niveau, logement, teinte; public double s, appui, angle;
        /// <summary>Taille de la bibliothèque : WS, WN, WM, WL, WXL, PF, D1, D2, G1, SH.</summary>
        public string taille;
        /// <summary>La pièce derrière : sejour, chambre, cuisine, eau, escalier, hall, commerce, garage, bureau, vide.</summary>
        public string piece;
        public string cadre = "", volet = "", grille = "", entour = "";
        /// <summary>"" normale, muree, reduite, remplacee, decalee.</summary>
        public string etat = "";
        public double Largeur => Tailles.Largeur(taille); public double Hauteur => Tailles.Hauteur(taille);
        public bool Porte => taille is "D1" or "D2"; public bool Vehicule => taille == "G1"; public bool Commerce => taille == "SH"; public bool PorteFenetre => taille == "PF"; public bool Fenetre => taille[0] == 'W';
    }
    public static class Tailles
    {
        private static readonly Dictionary<string, (double l, double h, double a)> T = new Dictionary<string, (double, double, double)> { ["WS"] = (0.6, 0.6, 1.6), ["WN"] = (0.8, 1.2, 0.9), ["WM"] = (1.2, 1.3, 0.9), ["WL"] = (1.6, 1.3, 0.9), ["WXL"] = (2.4, 1.3, 0.9), ["PF"] = (1.4, 2.2, 0), ["D1"] = (1, 2.2, 0), ["D2"] = (1.5, 2.4, 0), ["G1"] = (2.6, 2.4, 0), ["SH"] = (2.8, 2.7, 0) };
        public static double Largeur(string t) => T[t].l; public static double Hauteur(string t) => T[t].h; public static double Appui(string t) => T[t].a;
    }

    public class Balcon { public int mur, niveau; public double s0, s1, profondeur; public string garde = "", forme = "dalle", contenu = ""; public bool ferme; }
    /// <summary>Un objet posé : sur un toit, contre une façade ou devant une porte. y : hauteur au-dessus du sol du rez-de-chaussée.</summary>
    public class Pose { public string piece; public double x, y, z, angle; public string role = ""; }
    public class NiveauBati { public double bas, hauteur; public int teinte; public string enduit = "lisse"; public string epoque = ""; public List<P2> contour; }
    public class Evenement { public int annee; public string quoi, texte; }
    public class Foyer { public int logement, niveau; public string genre, television; }

    /// <summary>Tout ce qui a été décidé pour un bâtiment : c'est la vérité, les maillages n'en sont qu'une copie (docs/BATIMENTS.md, partie 16).</summary>
    public class FicheBatiment
    {
        public long id; public string rue = "", quartier = ""; public int numero; public TypeBatiment type; public StyleArchi style; public string destination = "logement";
        public int annee; public bool niveauxReels; public double hauteurReelle;
        /// <summary>D'où viennent le contour et la hauteur quand ce n'est ni la carte ni l'équipe. Vides sinon.</summary>
        public string contourSource = "", hauteurSource = "";
        /// <summary>réel : le contour et la hauteur viennent d'une donnée. déduit : la hauteur suit la règle du quartier. Aucun contour n'est inventé.</summary>
        public string Statut => niveauxReels ? "réel" : "déduit";
        public double standing, etat, usure, sel, distanceMer; public long groupe; public string lieu = "";
        /// <summary>Ce que c'est : maison, immeuble… puis ce qu'on y trouve : banque, café… (Usages.Genres).</summary>
        public string forme = "maison"; public OrigineLieu formeOrigine = OrigineLieu.Suppose; public List<UsageLieu> usages = new List<UsageLieu>();
        public List<P2> contour = new List<P2>(); public List<List<P2>> cours = new List<List<P2>>();
        public List<NiveauBati> niveaux = new List<NiveauBati>();
        public string muret = "Low"; public double muretHauteur = 0.9, epaisseur = 0.25; public string corniche = "", bandeau = "", angle = "", toit = "gris";
        public double soubassement; public int teinteSoubassement; public string soubassementGenre = "peint";
        public int menuiserie, ferronnerie; public string familleFenetre = "", famillePorte = "", familleGarde = "", familleVolet = "", familleGrille = "";
        /// <summary>Partage entre héritiers : la seconde teinte commence ici, sur la façade principale. Négatif : pas de partage.</summary>
        public double partage = -1; public int teintePartage, murPrincipal = -1;
        public double marqueEau; public string enseigne = "", metier = ""; public bool rideauBaisse;
        public List<Ouverture> ouvertures = new List<Ouverture>(); public List<Balcon> balcons = new List<Balcon>(); public List<Pose> poses = new List<Pose>(); public List<Evenement> histoire = new List<Evenement>(); public List<Foyer> foyers = new List<Foyer>();
        public List<string> bizarreries = new List<string>(), notes = new List<string>(), lieuxProches = new List<string>();
        /// <summary>Ce que l'équipe a changé à la main. Passe toujours après la génération.</summary>
        public List<string> retouches = new List<string>(); public SortedDictionary<string, int> relances = new SortedDictionary<string, int>(StringComparer.Ordinal);
        /// <summary>Les coins du contour qui portent un chaînage ou un pilastre : jamais contre un voisin.</summary>
        public List<int> coins = new List<int>();
        /// <summary>Un bloc gris : la place et la hauteur seulement, en attendant la validation de l'équipe.</summary>
        public bool bloc;
        public bool verrou, faitMain; public string modele = "", ouvertureJeu = "ferme", etatJeu = "habite";

        public double Haut => niveaux.Count == 0 ? 0 : niveaux[niveaux.Count - 1].bas + niveaux[niveaux.Count - 1].hauteur;
        public double HautTotal => Haut + muretHauteur;
        /// <summary>Les murs, dans le même ordre que l'analyse : contour, puis cours.</summary>
        public List<(P2 a, P2 b, bool cour)> Murs()
        {
            var l = new List<(P2, P2, bool)>(); for (int i = 0; i < contour.Count; i++) l.Add((contour[i], contour[(i + 1) % contour.Count], false));
            foreach (var c in cours) for (int i = c.Count - 1; i >= 0; i--) l.Add((c[i], c[(i + c.Count - 1) % c.Count], true)); // à l'envers : le dehors d'une cour est dedans
            return l;
        }

        // ----- Texte lisible, une ligne par chose, pour que Git montre ce qui a changé -----
        private static readonly CultureInfo I = CultureInfo.InvariantCulture;
        private static string N(double v) { string s = Math.Round(v, 3).ToString("0.###", I); return s == "-0" ? "0" : s; }
        private static string T(string s) => string.IsNullOrEmpty(s) ? "-" : s.Replace('\n', ' ').Replace('|', '/');
        private static string U(string s) => s == "-" ? "" : s;
        private static string Points(IEnumerable<P2> l) => string.Join(" ", l.Select(p => N(p.x) + "," + N(p.z)));
        private static List<P2> Points(string s) => s.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(q => { int k = q.IndexOf(','); return new P2(D(q.Substring(0, k)), D(q.Substring(k + 1))); }).ToList();
        private static double D(string s) => double.Parse(s, NumberStyles.Float, I); private static int E(string s) => int.Parse(s, I);

        public void Ecrire(StringBuilder s)
        {
            void L(string cle, params object[] v) { s.Append(cle).Append(" : ").Append(string.Join(" | ", v.Select(x => x is double d ? N(d) : x is bool b ? b ? "oui" : "non" : x is string t ? T(t) : Convert.ToString(x, I)))).Append('\n'); }
            s.Append("== ").Append(id.ToString(I)).Append('\n');
            L("adresse", numero, rue, quartier); L("nature", type, style, destination, annee, lieu); L("forme", forme, formeOrigine); foreach (var u in usages) L("lieu", u.genre, u.origine, u.source); L("etat", standing, etat, usure, sel, distanceMer, groupe); L("reel", niveauxReels, hauteurReelle); if (contourSource != "" || hauteurSource != "") L("source", contourSource, hauteurSource);
            L("jeu", verrou, faitMain, modele, ouvertureJeu, etatJeu); if (bloc) s.Append("bloc : oui\n"); if (coins.Count > 0) s.Append("coins : ").Append(string.Join(" ", coins)).Append('\n');
            s.Append("contour : ").Append(Points(contour)).Append('\n'); foreach (var c in cours) s.Append("cour : ").Append(Points(c)).Append('\n');
            foreach (var n in niveaux) { L("niveau", n.bas, n.hauteur, n.teinte, n.enduit, n.epoque); if (n.contour != null) s.Append("retrait : ").Append(Points(n.contour)).Append('\n'); }
            L("toit", muret, muretHauteur, epaisseur, corniche, bandeau, angle, toit); L("bas", soubassement, teinteSoubassement, soubassementGenre, marqueEau); L("familles", menuiserie, ferronnerie, familleFenetre, famillePorte, familleGarde, familleVolet, familleGrille);
            L("partage", partage, teintePartage, murPrincipal); L("commerce", metier, enseigne, rideauBaisse);
            foreach (var h in histoire) L("histoire", h.annee, h.quoi, h.texte);
            foreach (var f in foyers) L("foyer", f.logement, f.niveau, f.genre, f.television);
            foreach (var o in ouvertures) L("ouverture", o.mur, o.niveau, o.s, o.taille, o.appui, o.piece, o.cadre, o.volet, o.grille, o.entour, o.teinte, o.logement, o.etat, o.angle);
            foreach (var b in balcons) L("balcon", b.mur, b.niveau, b.s0, b.s1, b.profondeur, b.forme, b.garde, b.ferme, b.contenu);
            foreach (var p in poses) L("pose", p.piece, p.x, p.y, p.z, p.angle, p.role);
            foreach (var b in bizarreries) L("bizarrerie", b); foreach (var b in notes) L("note", b); foreach (var b in lieuxProches) L("proche", b);
            foreach (var r in relances) L("relance", r.Key, r.Value); foreach (var r in retouches) s.Append("retouche : ").Append(r).Append('\n');
        }

        public static List<FicheBatiment> Lire(IEnumerable<string> lignes)
        {
            var l = new List<FicheBatiment>(); FicheBatiment f = null;
            foreach (var brute in lignes)
            {
                string ligne = brute.TrimEnd('\r'); if (ligne.Length == 0 || ligne[0] == '#') continue;
                if (ligne.StartsWith("== ")) { l.Add(f = new FicheBatiment { id = long.Parse(ligne.Substring(3), I) }); continue; }
                int k = ligne.IndexOf(" : ", StringComparison.Ordinal); if (k < 0 || f == null) continue;
                string cle = ligne.Substring(0, k), reste = ligne.Substring(k + 3); var v = reste.Split(new[] { " | " }, StringSplitOptions.None); bool B(int i) => v[i] == "oui";
                switch (cle)
                {
                    case "adresse": f.numero = E(v[0]); f.rue = U(v[1]); f.quartier = U(v[2]); break;
                    case "nature": f.type = (TypeBatiment)Enum.Parse(typeof(TypeBatiment), v[0]); f.style = (StyleArchi)Enum.Parse(typeof(StyleArchi), v[1]); f.destination = U(v[2]); f.annee = E(v[3]); f.lieu = U(v[4]); break;
                    case "forme": f.forme = U(v[0]); f.formeOrigine = (OrigineLieu)Enum.Parse(typeof(OrigineLieu), v[1]); break;
                    case "lieu": f.usages.Add(new UsageLieu { genre = U(v[0]), origine = (OrigineLieu)Enum.Parse(typeof(OrigineLieu), v[1]), source = U(v[2]) }); break;
                    case "etat": f.standing = D(v[0]); f.etat = D(v[1]); f.usure = D(v[2]); f.sel = D(v[3]); f.distanceMer = D(v[4]); f.groupe = long.Parse(v[5], I); break;
                    case "reel": f.niveauxReels = B(0); f.hauteurReelle = D(v[1]); break;
                    case "source": f.contourSource = U(v[0]); f.hauteurSource = U(v[1]); break;
                    case "jeu": f.verrou = B(0); f.faitMain = B(1); f.modele = U(v[2]); f.ouvertureJeu = U(v[3]); f.etatJeu = U(v[4]); break;
                    case "bloc": f.bloc = true; break;
                    case "coins": f.coins = reste.Split(' ').Select(E).ToList(); break;
                    case "contour": f.contour = Points(reste); break;
                    case "cour": f.cours.Add(Points(reste)); break;
                    case "niveau": f.niveaux.Add(new NiveauBati { bas = D(v[0]), hauteur = D(v[1]), teinte = E(v[2]), enduit = U(v[3]), epoque = U(v[4]) }); break;
                    case "retrait": f.niveaux[f.niveaux.Count - 1].contour = Points(reste); break;
                    case "toit": f.muret = U(v[0]); f.muretHauteur = D(v[1]); f.epaisseur = D(v[2]); f.corniche = U(v[3]); f.bandeau = U(v[4]); f.angle = U(v[5]); f.toit = U(v[6]); break;
                    case "bas": f.soubassement = D(v[0]); f.teinteSoubassement = E(v[1]); f.soubassementGenre = U(v[2]); f.marqueEau = D(v[3]); break;
                    case "familles": f.menuiserie = E(v[0]); f.ferronnerie = E(v[1]); f.familleFenetre = U(v[2]); f.famillePorte = U(v[3]); f.familleGarde = U(v[4]); f.familleVolet = U(v[5]); f.familleGrille = U(v[6]); break;
                    case "partage": f.partage = D(v[0]); f.teintePartage = E(v[1]); f.murPrincipal = E(v[2]); break;
                    case "commerce": f.metier = U(v[0]); f.enseigne = U(v[1]); f.rideauBaisse = B(2); break;
                    case "histoire": f.histoire.Add(new Evenement { annee = E(v[0]), quoi = U(v[1]), texte = U(v[2]) }); break;
                    case "foyer": f.foyers.Add(new Foyer { logement = E(v[0]), niveau = E(v[1]), genre = U(v[2]), television = U(v[3]) }); break;
                    case "ouverture": f.ouvertures.Add(new Ouverture { mur = E(v[0]), niveau = E(v[1]), s = D(v[2]), taille = v[3], appui = D(v[4]), piece = U(v[5]), cadre = U(v[6]), volet = U(v[7]), grille = U(v[8]), entour = U(v[9]), teinte = E(v[10]), logement = E(v[11]), etat = U(v[12]), angle = D(v[13]) }); break;
                    case "balcon": f.balcons.Add(new Balcon { mur = E(v[0]), niveau = E(v[1]), s0 = D(v[2]), s1 = D(v[3]), profondeur = D(v[4]), forme = U(v[5]), garde = U(v[6]), ferme = B(7), contenu = U(v[8]) }); break;
                    case "pose": f.poses.Add(new Pose { piece = U(v[0]), x = D(v[1]), y = D(v[2]), z = D(v[3]), angle = D(v[4]), role = U(v[5]) }); break;
                    case "bizarrerie": f.bizarreries.Add(U(v[0])); break;
                    case "note": f.notes.Add(U(v[0])); break;
                    case "proche": f.lieuxProches.Add(U(v[0])); break;
                    case "relance": f.relances[v[0]] = E(v[1]); break;
                    case "retouche": f.retouches.Add(reste); break;
                }
            }
            return l;
        }
        public string Texte() { var s = new StringBuilder(); Ecrire(s); return s.ToString(); }
    }

    /// <summary>Les tirages d'un bâtiment : chaque décision a son nom, et une relance ne change que la sienne.</summary>
    public struct Des
    {
        public long id; public SortedDictionary<string, int> relances;
        public Des(long id, SortedDictionary<string, int> relances = null) { this.id = id; this.relances = relances; }
        private string Nom(string d) { if (relances != null && relances.Count > 0) { int k = d.IndexOf('/'); if (relances.TryGetValue(k < 0 ? d : d.Substring(0, k), out int n) && n > 0) return d + "#" + n.ToString(CultureInfo.InvariantCulture); } return d; }
        public double T(string d) => HasardStable.Tirage(id, Nom(d));
        public double Entre(string d, double a, double b) => a + (b - a) * T(d);
        public int Entier(string d, int a, int b) => a + (int)(T(d) * (b - a + 1));
        public bool Chance(string d, double p) => T(d) < p;
        public double Cloche(string d) => T(d + "/a") + T(d + "/b") - 1;
        public int Choix(string d, IList<double> p) => HasardStable.Choix(id, Nom(d), p);
        public V Parmi<V>(string d, params V[] l) => l[Entier(d, 0, l.Length - 1)];
    }
}
