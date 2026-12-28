using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using TunisNoir.Ville;
using UnityEditor;
using UnityEngine;

/// <summary>Le registre des lieux (docs/BATIMENTS.md, partie 5) : l'objet lu par le jeu, deux tableaux à relire et une carte en couleur. Tout vient des fiches et de la carte.</summary>
public static class RegistreLieux
{
    public const string Objet = "Assets/Ville/LieuxVille.asset", Speciaux = VilleCalculee.Carte + "LIEUX_SPECIAUX.csv", Batiments = VilleCalculee.Carte + "LIEUX_PAR_BATIMENT.csv", Dessin = VilleCalculee.Carte + "LIEUX.svg";
    private static readonly CultureInfo I = CultureInfo.InvariantCulture;
    private static Vector2 V(P2 p) => new Vector2((float)Math.Round(p.x, 2), (float)Math.Round(p.z, 2));
    private static Vector3 V(P2 p, double y) => new Vector3((float)Math.Round(p.x, 2), (float)Math.Round(y, 2), (float)Math.Round(p.z, 2));

    [MenuItem("Tunis Noir/Ville/Registre des lieux")]
    public static void Ecrire()
    {
        var r = Remplir(); var plan = VilleCalculee.Plan(); GenerateurVille.Ecrire(Speciaux, LieuxSpeciaux.Csv(plan)); GenerateurVille.Ecrire(Batiments, Csv(r)); GenerateurVille.Ecrire(Dessin, Svg(r, plan));
        Debug.Log($"Registre des lieux : {r.blocs.Length} bâtiments, {r.lieux.Length} lieux dont {r.lieux.Count(l => l.origine == OrigineLieu.Suppose)} supposés. Carte : {Dessin}");
    }

    /// <summary>Remplit l'objet lu par le jeu, à partir des fiches sauvegardées.</summary>
    public static LieuxVille Remplir()
    {
        var plan = VilleCalculee.Plan(); var ville = VilleCalculee.Ville(); var sol = VilleCalculee.Sol(); var parSource = plan.lieux.Where(l => !l.ecarte).GroupBy(l => l.source).ToDictionary(g => g.Key, g => g.First()); var blocs = new List<BlocVille>(); var lieux = new List<LieuVille>();
        foreach (var f in VilleCalculee.Sauvees().Values.OrderBy(f => f.id))
        {
            P2 c = Geo.Centre(f.contour); double y = sol.Seuil(f); string adresse = ImportCarre.Adresse(f), genre = Usages.Principal(f); int premier = lieux.Count;
            foreach (var u in f.usages) { P2 p = u.origine is OrigineLieu.Carte && parSource.TryGetValue(u.source, out var l) && Geo.Dedans(f.contour, l.p) ? l.p : c; lieux.Add(new LieuVille { genre = u.genre, famille = Usages.Famille(u.genre), origine = u.origine, batiment = f.id, adresse = adresse, quartier = f.quartier, place = V(p, y), contour = new Vector2[0] }); }
            blocs.Add(new BlocVille { id = f.id, genre = genre, forme = f.forme, famille = Usages.Famille(genre), origine = Usages.Origine(f), adresse = adresse, quartier = f.quartier, centre = V(c, y), hauteur = (float)Math.Round(f.Haut, 2), niveaux = ville.NombreDeNiveaux(f.id), contour = f.contour.Select(p => V(p)).ToArray(), premierLieu = premier, lieux = f.usages.Count });
        }
        // Ce qui n'est pas dans un bâtiment : plages, parcs, gares, digues…
        foreach (var l in plan.lieux.Where(l => !l.ecarte && l.batiment == 0)) lieux.Add(new LieuVille { genre = l.genre, famille = Usages.Famille(l.genre), origine = OrigineLieu.Carte, adresse = "", quartier = "", place = V(l.p, sol.Hauteur(l.p)), contour = l.contour == null ? new Vector2[0] : l.contour.Select(p => V(p)).ToArray() });
        var a = GenerateurVille.Asset<LieuxVille>(Objet); a.blocs = blocs.ToArray(); a.lieux = lieux.ToArray(); EditorUtility.SetDirty(a); return a;
    }

    private static string Csv(LieuxVille r)
    {
        var s = new StringBuilder("batiment,c_est,forme,niveaux,lieux,certitude,adresse,quartier,x,z,latitude,longitude\n"); string N(double v, string f) => v.ToString(f, I);
        foreach (var b in r.blocs) { CarteOsm.EnDegres(new P2(b.centre.x, b.centre.z), out double lon, out double lat); s.Append(string.Join(",", b.id.ToString(I), b.genre, b.forme, b.niveaux.ToString(I), LieuxSpeciaux.Champ(string.Join(" + ", Enumerable.Range(b.premierLieu, b.lieux).Select(i => r.lieux[i].genre))), LieuxSpeciaux.Champ(Usages.Dire(b.origine)), LieuxSpeciaux.Champ(b.adresse), LieuxSpeciaux.Champ(b.quartier), N(b.centre.x, "0.0"), N(b.centre.z, "0.0"), N(lat, "0.000000"), N(lon, "0.000000"))).Append('\n'); }
        return s.ToString();
    }

    /// <summary>La carte à ouvrir dans un navigateur : chaque bloc à sa couleur, son nom au passage de la souris, la légende à côté.</summary>
    private static string Svg(LieuxVille r, PlanVille plan)
    {
        double x0 = r.blocs.Min(b => b.contour.Min(p => p.x)) - 120, x1 = r.blocs.Max(b => b.contour.Max(p => p.x)) + 120, z0 = r.blocs.Min(b => b.contour.Min(p => p.y)) - 120, z1 = r.blocs.Max(b => b.contour.Max(p => p.y)) + 120, marge = 620; var boite = QuartiersLaGoulette.Reglages(); x0 = Math.Max(x0, boite.min.x); x1 = Math.Min(x1, boite.max.x); z0 = Math.Max(z0, boite.min.z); z1 = Math.Min(z1, boite.max.z); string N(double v) => Math.Round(v, 1).ToString("0.#", I);
        string C(FamilleLieu f) { var c = LieuxVille.Couleur(f); return $"#{c.r:X2}{c.g:X2}{c.b:X2}"; } string T(string t) => t.Replace("&", "&amp;").Replace("<", "&lt;"); string Tour(IEnumerable<(double x, double z)> l) => "M" + string.Join("L", l.Select(p => N(p.x - x0) + " " + N(z1 - p.z))) + "Z"; string Ici(P2 p) => N(p.x - x0) + " " + N(z1 - p.z);
        var s = new StringBuilder(); s.Append($"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 {N(x1 - x0 + marge)} {N(z1 - z0)}\" font-family=\"Arial, sans-serif\">\n<title>Les lieux de La Goulette</title>\n<!-- Contours : © les contributeurs d'OpenStreetMap, licence ODbL. Écrit par « Tunis Noir → Ville → Registre des lieux ». -->\n<rect width=\"100%\" height=\"100%\" fill=\"#fff\"/><rect width=\"{N(x1 - x0)}\" height=\"100%\" fill=\"#cfe3ee\"/>\n<clipPath id=\"c\"><rect width=\"{N(x1 - x0)}\" height=\"{N(z1 - z0)}\"/></clipPath><g clip-path=\"url(#c)\">\n");
        s.Append("<path fill=\"#f6f3ec\" fill-rule=\"evenodd\" d=\"").Append(string.Concat(plan.terre.Select(t => Tour(t.Select(p => (p.x, p.z)))))).Append("\"/>\n");
        foreach (var l in r.lieux.Where(l => l.batiment == 0 && l.contour.Length > 2).OrderByDescending(l => Geo.Aire(l.contour.Select(p => new P2(p.x, p.y)).ToList()))) s.Append($"<path fill=\"{C(l.famille)}\" fill-opacity=\".18\" d=\"{Tour(l.contour.Select(p => ((double)p.x, (double)p.y)))}\"><title>{T(l.genre)}</title></path>\n");
        s.Append("<g fill=\"none\" stroke=\"#ddd8cd\" stroke-linecap=\"round\" stroke-linejoin=\"round\">\n"); foreach (var v in plan.voies) s.Append($"<path stroke-width=\"{N(Math.Max(3, v.chaussee))}\" d=\"M{string.Join("L", v.ligne.Select(Ici))}\"/>\n"); s.Append("</g>\n<g stroke=\"#6b665c\" stroke-width=\".6\">\n");
        foreach (var b in r.blocs) { string autres = string.Join(" + ", Enumerable.Range(b.premierLieu, b.lieux).Select(i => r.lieux[i].genre)); s.Append($"<path fill=\"{C(b.famille)}\"{(b.origine == OrigineLieu.Suppose && b.lieux > 0 ? " fill-opacity=\".45\"" : "")} d=\"{Tour(b.contour.Select(p => ((double)p.x, (double)p.y)))}\"><title>{T((autres == "" ? b.genre : autres + " (" + b.forme + ")") + $", {b.niveaux} niveau{(b.niveaux > 1 ? "x" : "")}\n{b.adresse}, {b.quartier}\n{Usages.Dire(b.origine)}, n° {b.id}")}</title></path>\n"); }
        s.Append("</g>\n<g font-size=\"5\" text-anchor=\"middle\" stroke=\"#fff\" stroke-width=\"1.2\" paint-order=\"stroke\" fill=\"#222\">\n"); foreach (var l in r.lieux.Where(l => l.origine != OrigineLieu.Suppose && l.origine != OrigineLieu.Terrain && l.genre is not ("passage à niveau" or "digue" or "ponton"))) s.Append($"<text x=\"{N(l.place.x - x0)}\" y=\"{N(z1 - l.place.z + 2)}\">{T(l.genre)}</text>\n"); s.Append("</g></g>\n");
        double y = 60, g = x1 - x0 + 40; s.Append($"<g font-size=\"26\" fill=\"#222\"><text x=\"{N(g)}\" y=\"{N(y)}\" font-size=\"38\" font-weight=\"bold\">Les lieux de La Goulette</text>\n"); y += 44; s.Append($"<text x=\"{N(g)}\" y=\"{N(y)}\">Couleur pleine : la carte le dit</text><text x=\"{N(g)}\" y=\"{N(y + 34)}\">Couleur pâle : supposé, à vérifier</text>\n"); y += 90;
        foreach (FamilleLieu f in Enum.GetValues(typeof(FamilleLieu))) { int bat = r.blocs.Count(b => b.famille == f), li = r.lieux.Count(l => l.famille == f), sup = r.lieux.Count(l => l.famille == f && l.origine == OrigineLieu.Suppose); if (bat + li == 0) continue; string dit = f is FamilleLieu.Logement or FamilleLieu.Annexe ? $"{bat} blocs" : $"{li} lieux" + (sup > 0 ? $", dont {sup} supposés" : ""); s.Append($"<rect x=\"{N(g)}\" y=\"{N(y - 24)}\" width=\"32\" height=\"32\" fill=\"{C(f)}\" stroke=\"#6b665c\"/><text x=\"{N(g + 46)}\" y=\"{N(y)}\" font-weight=\"bold\">{T(Usages.Nom(f))}</text><text x=\"{N(g + 46)}\" y=\"{N(y + 28)}\" font-size=\"22\" fill=\"#555\">{T(dit)}</text>\n"); y += 72; }
        s.Append($"<text x=\"{N(g)}\" y=\"{N(y + 20)}\" font-size=\"20\" fill=\"#555\">© les contributeurs d'OpenStreetMap (ODbL)</text></g>\n</svg>\n"); return s.ToString();
    }

    /// <summary>L'équipe note ce qu'est un bâtiment : « banque », « banque + café », « maison ». Vide : on revient à la carte. Rend le problème, ou "".</summary>
    public static string Noter(long id, string texte)
    {
        texte = (texte ?? "").Trim(); string faux = Usages.Imposer(new FicheBatiment(), texte); if (faux != "") return "Genre inconnu : " + faux; if (!VilleCalculee.Sauvees().TryGetValue(id, out var avant)) return $"Le bâtiment {id} n'existe pas."; if (avant.verrou) return "Ce bâtiment est verrouillé.";
        var l = File.Exists(VilleCalculee.Corrections) ? File.ReadAllLines(VilleCalculee.Corrections).Where(x => x.Trim() != "").ToList() : new List<string>(); const string entete = "identifiant,niveaux,type,epoque,couleur,remarque,usage"; if (l.Count == 0) l.Add(entete); else l[0] = entete;
        string cle = id.ToString(I); int k = l.FindIndex(1, x => x.Split(',')[0].Trim() == cle); var c = (k > 0 ? l[k] : cle).Split(',').ToList(); while (c.Count < 7) c.Add(""); c[6] = texte; bool vide = c.Skip(1).All(x => x.Trim() == ""); if (k > 0) { if (vide) l.RemoveAt(k); else l[k] = string.Join(",", c); } else if (!vide) l.Add(string.Join(",", c));
        GenerateurVille.Ecrire(VilleCalculee.Corrections, string.Join("\n", l) + "\n"); VilleCalculee.OublierLesDecisions(); var neuf = VilleCalculee.Ville().fiches.First(f => f.id == id); return GenerateurVille.Modifier(id, f => { f.forme = neuf.forme; f.formeOrigine = neuf.formeOrigine; f.usages = neuf.usages; });
    }
}
