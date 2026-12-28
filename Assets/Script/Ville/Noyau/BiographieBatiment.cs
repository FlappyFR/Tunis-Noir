using System;
using System.Collections.Generic;
using System.Linq;

namespace TunisNoir.Ville
{
    /// <summary>
    /// Ce qui est arrivé au bâtiment depuis sa construction (docs/BATIMENTS.md, partie 10). Chaque événement change la fiche, dans l'ordre,
    /// et laisse une phrase que quelqu'un pourra un jour raconter. Aucun détail abîmé sans raison.
    /// </summary>
    public class BiographieBatiment
    {
        private readonly CoherenceVille ville; private readonly ChoixPieces pieces;
        public const int Aujourdhui = 2024;
        public BiographieBatiment(CoherenceVille ville, ChoixPieces pieces) { this.ville = ville; this.pieces = pieces; }

        /// <summary>usure = âge × 0,5 + (100 − état) × 0,5 + 15 × sel, entre 0 et 100.</summary>
        public static double Usure(double age, double etat, double distanceMer, out double sel) { sel = 1 - Geo.Passage(50, 400, distanceMer); return Geo.Borne(age * 0.5 + (100 - etat) * 0.5 + 15 * sel, 0, 100); }

        public void Raconter(FicheBatiment f)
        {
            var d = ville.De(f); if (f.type == TypeBatiment.Reserve) { f.usure = 0; return; }
            int n = f.niveaux.Count; f.histoire.Add(new Evenement { annee = f.annee, quoi = "Construit", texte = Naissance(f, d) });
            if (f.type is TypeBatiment.Abri or TypeBatiment.Annexe) { f.usure = Usure(Math.Min(100, Aujourdhui - f.annee), f.etat, f.distanceMer, out f.sel); return; }
            int annee = f.annee, fois = 0; double fraicheur = 0; bool bizarre = false;
            int Plus(string cle, int min, int max) { annee = Math.Min(Aujourdhui - 1, Math.Max(annee + 1, annee + d.Entier("histoire/" + cle, min, max))); return annee; }
            bool Temps(int min) => annee + min <= Aujourdhui - 2; // un événement n'arrive que s'il a eu le temps d'arriver
            void Dire(string quoi, string texte) { f.histoire.Add(new Evenement { annee = annee, quoi = quoi, texte = texte }); fois++; }
            bool vieux = f.annee < 1985, etapes = f.style == StyleArchi.Etapes; var principal = f.murPrincipal;

            // Étage ajouté : un autre enduit, d'autres fenêtres, un raccord visible
            if (n >= 2 && Temps(12) && f.niveaux[n - 1].epoque != "retrait" && d.Chance("histoire/etage", etapes ? 0.8 : f.style is StyleArchi.Italien or StyleArchi.ArtDeco && !f.niveauxReels ? 0.22 : 0.05))
            {
                var haut = f.niveaux[n - 1]; Plus("etage/an", 12, 30); haut.epoque = haut.epoque == "partiel" ? "ajoute partiel" : "ajoute"; bool brut = etapes && d.Chance("histoire/brut", 0.3);
                haut.enduit = brut ? "brique" : d.Parmi("histoire/enduit", "taloche", "projete", "ciment"); haut.teinte = brut ? Un("brique", d) : haut.enduit == "ciment" ? Un("ciment", d) : d.Chance("histoire/etage/teinte", 0.5) ? haut.teinte : Un("blanc", d);
                if (f.style != StyleArchi.Recent) foreach (var o in f.ouvertures.Where(o => o.niveau == n - 1)) { o.entour = ""; if (o.Fenetre && pieces.Existe("cadre", "Sliding2", o.taille)) { o.cadre = "Sliding2"; o.teinte = Alu(d); if (!o.volet.StartsWith("Roller")) o.volet = ""; } else if (o.PorteFenetre) { o.cadre = "FrenchSliding"; o.teinte = Alu(d); o.volet = ""; } }
                Dire("Etage ajoute", brut ? "Étage ajouté par le plus jeune des enfants, en briques jamais enduites." : "Un étage de plus quand la famille a grandi. Le raccord se voit encore.");
            }
            // Partagé entre héritiers : deux couleurs, une limite tracée au millimètre
            if (Temps(8) && !f.niveauxReels && f.type is TypeBatiment.MaisonItalienne or TypeBatiment.MaisonEtapes or TypeBatiment.MaisonPatio or TypeBatiment.ImmeubleAncien && principal >= 0 && ville.parcelles[f.id].principal.Longueur > 9 && d.Chance("histoire/heritiers", 0.12) && fois < 5)
            {
                Plus("heritiers/an", 8, 25); var pan = ville.parcelles[f.id].principal; var deux = f.ouvertures.Where(o => o.mur == principal && o.niveau == 0).Select(o => o.s).ToList(); double milieu = (pan.s0 + pan.s1) * 0.5;
                for (int k = 0; k < 20; k++) { double s = milieu + (k % 2 == 0 ? 1 : -1) * k * 0.15; if (f.ouvertures.Where(o => o.mur == principal).All(o => Math.Abs(o.s - s) > o.Largeur * 0.5 + 0.15)) { milieu = s; break; } }
                f.partage = Math.Round(milieu, 2); int t = f.niveaux[0].teinte; f.teintePartage = d.Chance("histoire/heritiers/blanc", 0.4) && Palette.Murs[t].famille != "blanc" ? Un("blanc", d) : Un(Palette.Murs[t].famille == "ocre" ? "creme" : "ocre", d);
                Dire("Partage", "Partagée entre deux frères. Chacun a repeint sa moitié, au millimètre.");
            }
            // Balcon fermé
            if (f.balcons.Any(b => b.profondeur >= 0.9) && vieux && Temps(5) && d.Chance("histoire/balcon", f.type == TypeBatiment.LogementCollectif ? 0.95 : f.style == StyleArchi.Moderne ? 0.45 : 0.2) && fois < 5)
            {
                Plus("balcon/an", 5, 20); double part = f.type == TypeBatiment.LogementCollectif ? 0.55 : 0.25; int faits = 0; foreach (var b in f.balcons.Where(b => b.profondeur >= 0.9 && b.s1 - b.s0 < 4.6)) if (d.Chance($"histoire/balcon/m{b.mur}e{b.niveau}s{(int)b.s0}", part)) { b.ferme = true; b.contenu = d.Parmi($"histoire/balcon/genre{b.mur}{b.niveau}{(int)b.s0}", "aluminium", "vitres", "canisses"); faits++; }
                if (faits > 0) Dire("Balcon ferme", faits == 1 ? "Un balcon fermé pour gagner une chambre." : "Les balcons ont été fermés l'un après l'autre, chacun à sa façon.");
            }
            // Fenêtres remplacées : une seule, un étage ou toutes
            if (vieux && Temps(6) && f.type != TypeBatiment.Ruine && d.Chance("histoire/fenetres", 0.42) && fois < 5)
            {
                double x = d.T("histoire/fenetres/combien"); Plus("fenetres/an", 6, 25); var l = f.ouvertures.Where(o => o.Fenetre && o.niveau < n && !(o.cadre.StartsWith("Sliding") || o.cadre.StartsWith("PVC")) && (pieces.Existe("cadre", "Sliding2", o.taille) || pieces.Existe("cadre", "PVCTiltTurn", o.taille))).ToList();
                if (l.Count > 0)
                {
                    int un = d.Entier("histoire/fenetres/laquelle", 0, l.Count - 1), etage = l[un].niveau; if (x < 0.45) l = new List<Ouverture> { l[un] }; else if (x < 0.8) l = l.Where(o => o.niveau == etage).ToList();
                    foreach (var o in l) { o.cadre = pieces.Existe("cadre", "Sliding2", o.taille) ? "Sliding2" : "PVCTiltTurn"; o.teinte = d.Chance("histoire/fenetres/blanc", 0.4) ? Un2("blanc", d) : Alu(d); }
                    Dire("Fenetres remplacees", x < 0.45 ? "Une seule fenêtre changée, celle qui ne fermait plus." : x < 0.8 ? $"Le {(etage == 0 ? "rez-de-chaussée" : etage + (etage == 1 ? "er" : "e") + " étage")} est passé à l'aluminium." : "Toutes les fenêtres sont passées à l'aluminium la même semaine.");
                }
            }
            // Rez-de-chaussée transformé
            if (f.metier != "" && f.metier != "hôtel" && f.annee < 1995 && Temps(5) && d.Chance("histoire/boutique", 0.6) && fois < 5) { Plus("boutique/an", 5, 20); Dire("Rez-de-chaussee transforme", $"Le bas de la maison est devenu un commerce : {f.metier}. Le linteau en béton n'a jamais été peint."); f.notes.Add("linteau en béton visible au-dessus de la vitrine"); }
            // Inondé
            double bas = ville.DistanceTgm(ville.plan.Batiment(f.id).Centre); if (f.annee < 2003 && f.distanceMer < 700 && d.Chance("histoire/inonde", bas < 120 || f.quartier.StartsWith("Le Bac") ? 0.35 : 0.14) && fois < 5) { annee = Math.Max(annee, 2003); f.marqueEau = Math.Round(d.Entre("histoire/inonde/hauteur", 0.25, 0.7), 2); Dire("Inonde", $"L'eau est montée à {(int)(f.marqueEau * 100)} cm. La marque est restée sous la peinture."); }
            // Laissé vide
            if (f.type == TypeBatiment.Ruine || f.style != StyleArchi.Recent && f.lieu == "" && f.metier == "" && d.Chance("histoire/vide", 0.05)) { Plus("vide/an", 5, 20); f.etatJeu = f.type == TypeBatiment.Ruine ? "vide" : "a vendre"; foreach (var o in f.ouvertures) if (o.volet.Contains("/") && !o.Commerce) o.volet = o.volet.Split('/')[0] + "/Closed"; foreach (var y in f.foyers) y.genre = "vide"; f.etat = Math.Min(f.etat, 30); Dire("Laisse vide", f.type == TypeBatiment.Ruine ? "Le toit est tombé un hiver. Depuis, plus personne." : "Les volets sont fermés depuis des années. Une plante pousse dans la fissure."); }
            // Repeint : tout, un seul étage, ou jusqu'où montait l'échelle
            else if (d.Chance("histoire/repeint", 0.25 + f.etat * 0.006) && fois < 6)
            {
                annee = Math.Max(annee, Aujourdhui - d.Entier("histoire/repeint/il y a", 1, 18)); double x = d.T("histoire/repeint/combien");
                if (x < 0.6 || n < 2 || f.style == StyleArchi.Recent) { Dire("Repeint", "Façade repeinte en entier."); fraicheur = 14; }
                else { var ici = f.niveaux[x < 0.85 ? 0 : d.Entier("histoire/repeint/etage", 0, n - 1)]; if (ici.enduit != "brique") { ici.teinte = Voisine(ici.teinte, d); Dire("Repeint", x < 0.85 ? "Repeinte jusqu'où montait l'échelle." : "Un seul étage a été repeint : celui de la tante."); fraicheur = 5; } }
            }
            // Réparé
            if (vieux && Temps(1) && d.Chance("histoire/repare", 0.45) && fois < 6) { Plus("repare/an", 1, 12); Dire("Repare", d.Parmi("histoire/repare/quoi", "Une plaque d'enduit neuve, d'un gris différent.", "Un tuyau passe dehors depuis la fuite.", "Le bas du mur a été refait au ciment.", "Un câble de plus, tiré par la fenêtre.")); }
            if (fois == 0) { annee = Math.Max(annee, Math.Min(Aujourdhui - 1, f.annee + 15)); Dire("Repare", "Entretenue doucement, sans jamais rien changer."); }
            foreach (var e in f.histoire.OrderBy(e => e.annee).Select((e, i) => (e, i)).ToList()) f.histoire[e.i] = e.e;

            f.usure = Geo.Borne(Usure(Math.Min(100, Aujourdhui - f.annee), f.etat, f.distanceMer, out f.sel) - fraicheur, 0, 100);
            Bizarrerie(f, d, ref bizarre);
        }

        /// <summary>1 ouverture sur 15 est murée, réduite, remplacée ou décalée. Une seule bizarrerie par bâtiment : deux, c'est un bug.</summary>
        private void Bizarrerie(FicheBatiment f, Des d, ref bool bizarre)
        {
            if (f.style == StyleArchi.Recent || f.bizarreries.Count > 0) return; var l = f.ouvertures.Where(o => o.Fenetre && o.piece != "commerce").ToList(); if (l.Count < 3 || !d.Chance("bizarrerie", 1 - Math.Pow(14.0 / 15, Math.Min(l.Count, 14)))) return;
            var o = l[d.Entier("bizarrerie/laquelle", 0, l.Count - 1)]; double x = d.T("bizarrerie/quoi");
            if (x < 0.45) { o.etat = "muree"; o.volet = o.grille = ""; f.bizarreries.Add("fenêtre murée : la chambre a été coupée en deux"); }
            else if (x < 0.7 && o.taille is "WM" or "WL") { o.etat = "reduite"; o.taille = "WN"; o.cadre = pieces.Existe("cadre", "PVCTiltTurn", "WN") ? "PVCTiltTurn" : "CasementSingle"; o.volet = o.grille = o.entour = ""; f.bizarreries.Add("fenêtre réduite pour garder la fraîcheur"); }
            else { o.etat = "decalee"; double s = o.s + (d.Chance("bizarrerie/sens", 0.5) ? 0.35 : -0.35); if (f.ouvertures.All(y => y == o || y.mur != o.mur || y.niveau != o.niveau || Math.Abs(y.s - s) > (y.Largeur + o.Largeur) * 0.5 + 0.25) && s - o.Largeur * 0.5 > 0.3 && !f.balcons.Any(b => b.mur == o.mur && b.niveau == o.niveau && Math.Abs(b.s0 - s) < 1) && Dedans(f, o, s)) o.s = Math.Round(s, 3); f.bizarreries.Add("fenêtre percée après coup, jamais tout à fait dans l'axe"); }
        }
        private bool Dedans(FicheBatiment f, Ouverture o, double s) { var m = GrammaireFacade.MursDuNiveau(f, ville.parcelles[f.id], o.niveau)[o.mur]; return s + o.Largeur * 0.5 < m.Longueur - 0.3 && m.pans.Any(p => p.genre != GenreMur.Mitoyen && s - o.Largeur * 0.5 > p.s0 + 0.25 && s + o.Largeur * 0.5 < p.s1 - 0.25); }

        private static int Un(string famille, Des d) { var l = Palette.De(Palette.Murs, famille); return l[d.Entier("histoire/teinte/" + famille, 0, l.Count - 1)]; }
        private static int Un2(string famille, Des d) { var l = Palette.De(Palette.Menuiseries, famille); return l[d.Entier("histoire/menuiserie/" + famille, 0, l.Count - 1)]; }
        private static int Alu(Des d) => Un2("alu", d);
        private static int Voisine(int t, Des d) { var l = Palette.De(Palette.Murs, Palette.Murs[t].famille); int i = l.IndexOf(t); return l[(i + d.Entier("histoire/voisine", 1, l.Count - 1)) % l.Count]; }
        private static string Naissance(FicheBatiment f, Des d) => f.type switch
        {
            TypeBatiment.MaisonPatio => $"Construite vers {f.annee} autour d'une cour, une belle porte et presque pas de fenêtres sur la rue.", TypeBatiment.MaisonItalienne => $"Construite vers {f.annee}, un balcon, des volets, et le nom du maçon sous la corniche.",
            TypeBatiment.Villa => $"Villa de bord de mer, bâtie vers {f.annee}.", TypeBatiment.ImmeubleAncien => $"Immeuble de rapport élevé vers {f.annee}, boutiques en bas, beaux étages au-dessus.", TypeBatiment.ImmeubleModerne => $"Immeuble de {f.annee}, lignes droites et loggias.",
            TypeBatiment.MaisonEtapes => $"Commencée en {f.annee} avec une seule pièce. Les fers dépassent encore du toit, au cas où.", TypeBatiment.LogementCollectif => $"Logements livrés en {f.annee}, tous pareils le premier jour.", TypeBatiment.ImmeubleRecent => $"Résidence livrée en {f.annee}.", TypeBatiment.Hotel => $"Hôtel ouvert en {f.annee}.",
            TypeBatiment.Atelier => $"Atelier monté vers {f.annee}.", TypeBatiment.Ruine => $"Bâtie vers {f.annee}, abandonnée depuis.", _ => $"Construit vers {f.annee}."
        };
    }
}
