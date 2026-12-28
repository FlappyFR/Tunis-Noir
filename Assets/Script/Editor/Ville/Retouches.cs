using System;
using System.Globalization;
using System.Linq;
using TunisNoir.Ville;

/// <summary>
/// Les changements faits à la main par l'équipe, rejoués après chaque génération (docs/BATIMENTS.md, partie 16). Une ligne de texte par retouche :
/// « retirer DET_AC_Split_Small 12.3 4.1 », « deplacer DET_AC_Split_Small 12.3 4.1 13 3 4.1 », « ouverture 2 1 4.55 volet Italian/Closed », « famille cadre Sliding2 », « teinte 0 14 ».
/// </summary>
public static class Retouches
{
    public static readonly string[] Familles = { "cadre", "volet", "grille", "garde", "porte" };

    public static void Appliquer(FicheBatiment f)
    {
        var I = CultureInfo.InvariantCulture; double D(string s) => double.Parse(s, I);
        Pose Trouver(string piece, double x, double z) { var p = f.poses.Where(q => q.piece == piece).OrderBy(q => (q.x - x) * (q.x - x) + (q.z - z) * (q.z - z)).FirstOrDefault(); return p != null && (p.x - x) * (p.x - x) + (p.z - z) * (p.z - z) < 1 ? p : null; }
        f.notes.RemoveAll(n => n.StartsWith("retouche ")); foreach (var r in f.retouches)
        {
            var c = r.Split(' '); bool fait = true; try
            {
                switch (c[0])
                {
                    case "retirer": { var p = Trouver(c[1], D(c[2]), D(c[3])); fait = p != null; if (fait) f.poses.Remove(p); break; }
                    case "deplacer": { var p = Trouver(c[1], D(c[2]), D(c[3])); fait = p != null; if (fait) { p.x = D(c[4]); p.y = D(c[5]); p.z = D(c[6]); } break; }
                    case "poser": f.poses.Add(new Pose { piece = c[1], x = D(c[2]), y = D(c[3]), z = D(c[4]), angle = D(c[5]), role = "retouche" }); break;
                    case "ouverture":
                        {
                            int mur = int.Parse(c[1], I), niveau = int.Parse(c[2], I); double s = D(c[3]); var o = f.ouvertures.Where(q => q.mur == mur && q.niveau == niveau).OrderBy(q => Math.Abs(q.s - s)).FirstOrDefault(); if (o == null || Math.Abs(o.s - s) > 0.5) { fait = false; break; }
                            string v = c.Length > 5 ? c[5] : ""; switch (c[4]) { case "volet": o.volet = v; break; case "cadre": o.cadre = v; break; case "grille": o.grille = v; break; case "entour": o.entour = v; break; case "teinte": o.teinte = int.Parse(v, I); break; case "muree": o.etat = "muree"; break; default: fait = false; break; }
                            break;
                        }
                    case "famille": Famille(f, c[1], c.Length > 2 ? c[2] : ""); break;
                    case "teinte": { int n = int.Parse(c[1], I); fait = n < f.niveaux.Count; if (fait) f.niveaux[n].teinte = int.Parse(c[2], I); break; }
                    case "menuiserie": { int avant = f.menuiserie, t = int.Parse(c[1], I); foreach (var o in f.ouvertures) if (o.teinte == avant) o.teinte = t; f.menuiserie = t; break; }
                    default: fait = false; break;
                }
            }
            catch (Exception) { fait = false; }
            if (!fait) f.notes.Add("retouche sans effet : " + r);
        }
    }

    /// <summary>Remplace une famille partout où la nouvelle existe dans la bonne taille. Les autres ouvertures gardent la leur.</summary>
    private static void Famille(FicheBatiment f, string quoi, string nom)
    {
        var regles = FichesQuartiers.Regles(); bool Existe(string categorie, string taille) => nom == "" || regles.Any(r => r.categorie == categorie && r.famille == nom && (r.taille == "" || r.taille == taille));
        string Suite(string s) { int k = s.IndexOf('/'); return k < 0 ? "" : s.Substring(k); }
        switch (quoi)
        {
            case "cadre": foreach (var o in f.ouvertures) if (o.cadre == f.familleFenetre && Existe("cadre", o.taille)) o.cadre = nom; f.familleFenetre = nom; break;
            case "volet": foreach (var o in f.ouvertures) if (o.volet.Split('/')[0] == f.familleVolet && Existe("volet", o.taille)) o.volet = nom == "" ? "" : nom + Suite(o.volet); f.familleVolet = nom; break;
            case "grille": foreach (var o in f.ouvertures) if (o.grille == f.familleGrille && Existe("grille", o.taille)) o.grille = nom; f.familleGrille = nom; break;
            case "garde": foreach (var b in f.balcons) if (b.garde == f.familleGarde) b.garde = nom; f.familleGarde = nom; break;
            case "porte": foreach (var o in f.ouvertures) if (o.cadre == f.famillePorte && Existe("porte", o.taille)) o.cadre = nom; f.famillePorte = nom; break;
        }
    }

    /// <summary>Les lignes qui donnent à un bâtiment l'air d'un autre : mêmes familles, mêmes couleurs.</summary>
    public static string[] StyleDe(FicheBatiment f) => new[] { "famille cadre " + f.familleFenetre, "famille volet " + f.familleVolet, "famille grille " + f.familleGrille, "famille garde " + f.familleGarde, "famille porte " + f.famillePorte, "menuiserie " + f.menuiserie }.Concat(f.niveaux.Select((n, i) => $"teinte {i} {n.teinte}")).Where(s => !s.EndsWith(" ")).ToArray();
}
