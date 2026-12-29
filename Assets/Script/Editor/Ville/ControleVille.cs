using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using TunisNoir.Ville;
using UnityEditor;
using UnityEngine;

/// <summary>Contrôle la ville : le rapport, et des cartes en couleur par hauteur, époque, état, nature ou problème (docs/BATIMENTS.md, partie 16).</summary>
public static class ControleVille
{
    public enum Vue { Hauteur, Epoque, Etat, Nature, Quartier, Probleme, Lieu }
    public const string Images = "docs/Cartes/Vues/";
    private static readonly uint[] Rampe = { 0x3b4cc0, 0x6f9be8, 0xaac7e8, 0xdddcdc, 0xf0b79a, 0xe07a5f, 0xb40426 };
    private static readonly uint[] Couleurs = { 0x4e79a7, 0xf28e2b, 0xe15759, 0x76b7b2, 0x59a14f, 0xedc948, 0xb07aa1, 0xff9da7, 0x9c755f, 0xbab0ac, 0x2f4b7c, 0x8cd17d };

    /// <summary>Les défauts trouvés, par bâtiment.</summary>
    public static Dictionary<long, List<string>> Problemes()
    {
        var d = new Dictionary<long, List<string>>(); foreach (var s in ControlesVille.Verifier(VilleCalculee.Ville())) { int k = s.IndexOf(' '); if (k > 0 && long.TryParse(s.Substring(0, k), out long id)) { if (!d.TryGetValue(id, out var l)) d[id] = l = new List<string>(); l.Add(s.Substring(k + 1)); } } return d;
    }
    private static uint Degrade(double t) { t = Math.Max(0, Math.Min(1, t)) * (Rampe.Length - 1); int i = Math.Min(Rampe.Length - 2, (int)t); double f = t - i; uint r = 0; for (int k = 0; k < 24; k += 8) r |= (uint)Math.Round((Rampe[i] >> k & 255) * (1 - f) + (Rampe[i + 1] >> k & 255) * f) << k; return r; }
    public static uint Couleur(FicheBatiment f, Vue v, Dictionary<long, List<string>> problemes) => v switch
    {
        Vue.Hauteur => Degrade((f.niveaux.Count > 1 || !f.bloc ? f.niveaux.Count : Math.Round(f.Haut / 3.1)) / 8.0 - 0.1),
        Vue.Epoque => Degrade((f.annee - 1880) / 145.0),
        Vue.Etat => Degrade(1 - f.etat / 100),
        Vue.Nature => Couleurs[(int)f.type % Couleurs.Length],
        Vue.Quartier => Couleurs[(int)(HasardStable.Graine(0, f.quartier) % (ulong)Couleurs.Length)],
        Vue.Lieu => Rvb(LieuxVille.Couleur(Usages.Famille(Usages.Principal(f)))),
        _ => problemes != null && problemes.ContainsKey(f.id) ? 0xd00000u : f.notes.Count > 0 ? 0xf0a020u : 0x9fb89fu,
    };

    private static uint Rvb(Color32 c) => (uint)(c.r << 16 | c.g << 8 | c.b);

    [MenuItem("Tunis Noir/Ville/Vues de contrôle en couleur")]
    public static void ToutesLesVues() { foreach (Vue v in Enum.GetValues(typeof(Vue))) Dessiner(v); Debug.Log("Vues écrites dans " + Images); }

    /// <summary>La carte vue de dessus : 1 pixel par mètre. Calculée sur les décisions, donc aussi pour les blocs gris.</summary>
    public static string Dessiner(Vue v)
    {
        var plan = VilleCalculee.Plan(); var ville = VilleCalculee.Ville(); var problemes = v == Vue.Probleme ? Problemes() : null; double x0 = 1e9, z0 = 1e9, x1 = -1e9, z1 = -1e9; foreach (var b in plan.batiments) foreach (var p in b.contour) { x0 = Math.Min(x0, p.x - 60); z0 = Math.Min(z0, p.z - 60); x1 = Math.Max(x1, p.x + 60); z1 = Math.Max(z1, p.z + 60); }
        int l = (int)(x1 - x0), h = (int)(z1 - z0); var im = new Color32[l * h]; Remplir(im, l, h, new[] { new List<P2> { new P2(x0, z0), new P2(x1, z0), new P2(x1, z1), new P2(x0, z1) } }, x0, z0, 0xbcd6e6); Remplir(im, l, h, plan.terre, x0, z0, 0xf4f1ea);
        foreach (var t in plan.voies) for (int i = 1; i < t.ligne.Count; i++) Trait(im, l, h, t.ligne[i - 1], t.ligne[i], Math.Max(1.5, t.chaussee * 0.5), x0, z0, 0xd8d4cc);
        foreach (var f in ville.fiches) { var a = new List<List<P2>> { f.contour }; a.AddRange(f.cours); Remplir(im, l, h, a, x0, z0, Couleur(f, v, problemes)); }
        Directory.CreateDirectory(Images); string chemin = Images + v.ToString().ToLowerInvariant() + ".png"; var tex = new Texture2D(l, h, TextureFormat.RGB24, false); tex.SetPixels32(im); File.WriteAllBytes(chemin, tex.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(tex); return chemin;
    }
    private static Color32 C(uint c) => new Color32((byte)(c >> 16), (byte)(c >> 8), (byte)c, 255);
    private static void Remplir(Color32[] im, int l, int h, IEnumerable<IList<P2>> anneaux, double x0, double z0, uint couleur)
    {
        var e = new List<(double ax, double ay, double bx, double by)>(); double y0 = 1e9, y1 = -1e9; foreach (var a in anneaux) for (int i = 0, j = a.Count - 1; i < a.Count; j = i++) { e.Add((a[j].x - x0, a[j].z - z0, a[i].x - x0, a[i].z - z0)); y0 = Math.Min(y0, a[i].z - z0); y1 = Math.Max(y1, a[i].z - z0); }
        var xs = new List<double>(); var q = C(couleur); for (int y = Math.Max(0, (int)y0); y <= Math.Min(h - 1, (int)y1); y++) { double m = y + 0.5; xs.Clear(); foreach (var s in e) if (s.ay > m != s.by > m) xs.Add(s.ax + (m - s.ay) * (s.bx - s.ax) / (s.by - s.ay)); xs.Sort(); for (int i = 0; i + 1 < xs.Count; i += 2) for (int x = Math.Max(0, (int)Math.Ceiling(xs[i] - 0.5)); x < Math.Min(l, xs[i + 1] - 0.5); x++) im[y * l + x] = q; }
    }
    private static void Trait(Color32[] im, int l, int h, P2 a, P2 b, double demi, double x0, double z0, uint couleur) { P2 d = b - a; if (d.Longueur < 0.01) return; P2 n = d.Unite.Droite * demi; Remplir(im, l, h, new[] { new List<P2> { a - n, b - n, b + n, a + n } }, x0, z0, couleur); }

    /// <summary>Le rapport : ce qu'il y a, ce qui revient trop souvent, ce qui ne va pas.</summary>
    [MenuItem("Tunis Noir/Ville/Rapport de la ville")]
    public static void Rapport()
    {
        var plan = VilleCalculee.Plan(); var ville = VilleCalculee.Ville(); var sauvees = VilleCalculee.Sauvees(); var I = CultureInfo.InvariantCulture; var s = new StringBuilder("# Rapport de la ville\n\nÉcrit par « Tunis Noir → Ville → Rapport de la ville ». Contours : © les contributeurs d'OpenStreetMap (ODbL).\n\n");
        int detail = sauvees.Values.Count(f => !f.bloc && !f.faitMain); s.Append($"| Compte | Nombre |\n| --- | --- |\n| Bâtiments dans la carte (commune) | {plan.batimentsDansLaCarte} |\n| Bâtiments gardés | {plan.batiments.Count} |\n| Fiches sauvegardées | {sauvees.Count} |\n| Détaillés | {detail} |\n| Blocs gris | {sauvees.Values.Count(f => f.bloc)} |\n| Verrouillés | {sauvees.Values.Count(f => f.verrou)} |\n| Faits à la main | {sauvees.Values.Count(f => f.faitMain)} |\n");
        s.Append($"| Hauteurs connues par la carte ou l'équipe | {ville.fiches.Count(f => f.niveauxReels && f.hauteurSource == "")} |\n| Hauteurs mesurées par satellite | {ville.fiches.Count(f => f.hauteurSource != "")} |\n| Contours ajoutés, vus par satellite | {ville.fiches.Count(f => f.contourSource != "")} |\n| Lieux spéciaux | {plan.lieux.Count(l => !l.ecarte)} |\n\n## Par quartier\n\n| Quartier | Bâtiments | Niveaux en moyenne | État moyen |\n| --- | --- | --- | --- |\n"); foreach (var g in ville.fiches.GroupBy(f => f.quartier).OrderByDescending(g => g.Count())) s.Append($"| {g.Key} | {g.Count()} | {g.Average(f => f.niveaux.Count).ToString("0.0", I)} | {g.Average(f => f.etat).ToString("0", I)} |\n");
        var r = AssetDatabase.LoadAssetAtPath<ReglagesVille>(GenerateurVille.Reglages); var compte = new Dictionary<string, int>(); long murs = 0, simple = 0, volume = 0; int bat = 0, pires = 0; if (r != null) foreach (var c in r.carres)
            {
                var d = AssetDatabase.LoadAssetAtPath<CarreVille>(VilleCalculee.Fiches + CarreVille.Nom(c) + ".carre"); if (d == null) continue; foreach (var p in d.pieces) { string m = d.modeles[p.modele]; compte[m] = compte.TryGetValue(m, out int n) ? n + 1 : 1; }
                foreach (var b in d.batiments) if (!b.bloc && b.murs != null) { int t = Triangles(b.murs); for (int i = 0; i < b.pieces; i++) { var p = r.catalogue.De(d.modeles[d.pieces[b.premierePiece + i].modele]); if (p != null) t += p.triangles; } murs += t; pires = Math.Max(pires, t); simple += Triangles(b.simple) + Triangles(b.simpleVitres); volume += Triangles(b.volume); bat++; }
            }
        if (bat > 0) s.Append($"\n## Triangles par bâtiment détaillé\n\n| Distance | Moyenne | Objectif |\n| --- | --- | --- |\n| 0 à 40 m, toutes les pièces au plus fin | {murs / bat} (pire : {pires}) | 15 000, 40 000 au maximum |\n| 40 à 150 m | {simple / bat} | 2 500 |\n| 150 à 400 m | {volume / bat} | 200 |\n\nLa première ligne compte chaque pièce dans sa version la plus fine : Unity prend une version plus légère dès qu'elle est petite à l'écran.\n");
        s.Append("\n## Les pièces les plus vues\n\n| Pièce | Fois |\n| --- | --- |\n"); foreach (var x in compte.OrderByDescending(x => x.Value).ThenBy(x => x.Key, StringComparer.Ordinal).Take(20)) s.Append($"| {x.Key} | {x.Value} |\n");
        s.Append(RuesAVerifier(plan)); var mal = ControlesVille.Verifier(ville); s.Append($"\n## Défauts trouvés : {mal.Count}\n\n"); foreach (var m in mal.Take(200)) s.Append("- ").Append(m).Append('\n'); s.Append("\n## Notes de l'import de la carte\n\n"); foreach (var n in plan.rapport) s.Append("- ").Append(n).Append('\n'); s.Append("\n## Notes des bâtiments\n\n"); foreach (var g in ville.fiches.SelectMany(f => f.notes.Select(n => (n, f.id))).GroupBy(x => x.n).OrderByDescending(g => g.Count()).Take(40)) s.Append($"- {g.Key} : {g.Count()} ({string.Join(", ", g.Take(4).Select(x => x.id))}{(g.Count() > 4 ? "…" : "")})\n");
        GenerateurVille.Ecrire(GenerateurVille.Rapport, s.ToString()); Debug.Log("Rapport écrit : " + GenerateurVille.Rapport + $", {mal.Count} défauts");
    }
    /// <summary>Les conflits de LA_GOULETTE_ROUTES.md : une rue dans un bâtiment, un passage trop étroit. On les liste, on ne déplace pas la ville pour les cacher.</summary>
    private static string RuesAVerifier(PlanVille plan)
    {
        var I = CultureInfo.InvariantCulture; var s = new StringBuilder(); var bat = new Grille<BatimentCarte>(20); foreach (var b in plan.batiments) { Geo.Boite(b.contour, out var a, out var c); bat.Poser(a, c, b); } int n = 0; void Dire(Troncon t, P2 p, string quoi) { n++; if (n <= 150) s.Append($"- {(t.voie.RueOuDesservie == "" ? "sans nom" : t.voie.RueOuDesservie)} en {p.x.ToString("0", I)}, {p.z.ToString("0", I)} : {quoi}\n"); }
        foreach (var t in plan.troncons.Where(t => !t.voie.pont && t.voie.classe != ClasseVoie.Pietonne).OrderBy(t => t.Id))
        {
            var dans = t.ligne.Select(p => (p, b: bat.Autour(p, 0.01).FirstOrDefault(x => Geo.Dedans(x.contour, p) && !x.cours.Any(k => Geo.Dedans(k, p))))).Where(x => x.b != null).ToList(); if (dans.Count > 0) Dire(t, dans[0].p, $"passe dans le bâtiment {dans[0].b.id}{(dans[0].b.source == "" ? "" : ", contour vu par satellite")}"); else if (t.voie.classe <= ClasseVoie.Habitation && t.chaussee < 3) Dire(t, t.ligne[t.ligne.Count / 2], $"seulement {t.chaussee.ToString("0.0", I)} m entre les murs");
        }
        // Un coin de mur de la carte qui avance sur la chaussée : ni la rue ni le bâtiment n'est déplacé, l'équipe tranche
        var coins = new List<(double de, string quoi)>(); foreach (var b in plan.batiments) { double pire = 0.5; string quoi = null; Geo.Boite(b.contour, out var a, out var c); foreach (var t in plan.troncons.Where(t => !t.voie.pont && t.voie.classe != ClasseVoie.Pietonne)) { double demi = t.chaussee * 0.5; if (!t.ligne.Any(p => p.x > a.x - demi - 6 && p.x < c.x + demi + 6 && p.z > a.z - demi - 6 && p.z < c.z + demi + 6)) continue; foreach (var p in b.contour) { double d = demi - Geo.ALigne(t.ligne, p); if (d <= pire) continue; pire = d; quoi = $"- {(t.voie.RueOuDesservie == "" ? "sans nom" : t.voie.RueOuDesservie)} en {p.x.ToString("0", I)}, {p.z.ToString("0", I)} : le bâtiment {b.id} avance de {d.ToString("0.0", I)} m sur la chaussée\n"; } } if (quoi != null) coins.Add((pire, quoi)); }
        return $"\n## Rues à vérifier : {n}\n\n" + s + $"\n## Coins de murs qui avancent de plus de 50 cm sur une chaussée : {coins.Count}\n\n" + string.Concat(coins.OrderByDescending(x => x.de).Take(150).Select(x => x.quoi));
    }

    /// <summary>Les tests de la carte et du sol qui se mesurent sans jouer (docs/BATIMENTS.md et docs/TERRAIN.md, « Tests »).</summary>
    [MenuItem("Tunis Noir/Ville/Vérifier la carte et le sol")]
    public static void VerifierLaCarte() => Debug.Log(Carte());
    public static string Carte()
    {
        var plan = VilleCalculee.Plan(); var sol = VilleCalculee.Sol(); var s = new StringBuilder(); void Dire(string quoi, bool ok, string mesure) => s.Append(ok ? "OK    " : "ECHEC ").Append(quoi).Append("  (").Append(mesure).Append(")\n"); string N(double v, string f = "0.00") => v.ToString(f, CultureInfo.InvariantCulture);
        // Les coins : la carte brute contre le contour gardé. Deux bâtiments qui se chevauchent dans la carte sont forcément coupés
        double pire = 0; int loin = 0, coins = 0; foreach (var b in plan.batiments.Where(b => !b.coupe)) foreach (var p in b.brut) { double d = Geo.AuContour(b.contour, p); coins++; pire = Math.Max(pire, d); if (d > 0.3) loin++; } Dire("aucun coin à plus de 30 cm de la carte", loin == 0, $"{coins} coins, au pire {N(pire)} m, {loin} trop loin, {plan.batiments.Count(b => b.coupe)} bâtiments coupés mis à part");
        var reg = QuartiersLaGoulette.Reglages(); bool Chez(P2 p) => p.x > reg.min.x + 5 && p.x < reg.max.x - 5 && p.z > reg.min.z + 5 && p.z < reg.max.z - 5 && plan.DansLaCommune(p);
        // La côte : là où une digue ou un quai la recouvre, elle n'est plus le bord
        var bord = new SolVille.Bords(sol.terre, 20); double mer = 0; int points = 0, ecarts = 0; foreach (var c in plan.cote) for (int i = 1; i < c.Count; i++) { double l = P2.Distance(c[i - 1], c[i]); for (double t = 0; t < l; t += 10) { P2 p = c[i - 1] + (c[i] - c[i - 1]).Unite * t; if (!Chez(p)) continue; double d = bord.A(p, 20); points++; mer = Math.Max(mer, d); if (d > 2) ecarts++; } } Dire("la côte suit la carte à 2 m près", ecarts == 0, $"{points} points, au pire {N(mer)} m, {ecarts} trop loin");
        // Les pentes des rues, sur 10 m
        double pente = 0; int raides = 0, mesures = 0; string ou = ""; foreach (var t in plan.troncons.Where(t => !t.voie.pont)) { P2 avant = t.ligne[0]; double h0 = sol.Base(avant), fait = 0; for (int i = 1; i < t.ligne.Count; i++) { double l = P2.Distance(t.ligne[i - 1], t.ligne[i]); for (double q = 5; q <= l; q += 5) { P2 p = t.ligne[i - 1] + (t.ligne[i] - t.ligne[i - 1]).Unite * q; fait += 5; if (fait < 10) continue; double h = sol.Base(p), k = Math.Abs(h - h0) / Math.Max(5, P2.Distance(avant, p)); mesures++; if (k > pente) { pente = k; ou = $"{t.voie.nom} en {N(p.x, "0")}, {N(p.z, "0")}"; } if (k > 0.02) raides++; avant = p; h0 = h; fait = 0; } } } Dire("aucune rue à plus de 2 % de pente", raides == 0, $"{mesures} mesures, au plus {N(pente * 100, "0.0")} % {ou}, {raides} trop raides");
        // L'eau d'une rue va vers le caniveau : en descendant toujours, depuis le milieu
        int billes = 0, arrivees = 0; foreach (var t in plan.troncons.Where(t => !t.voie.pont && t.voie.classe != ClasseVoie.Pietonne && t.ligne.Count > 1 && t.Longueur > 20)) { P2 a = t.ligne[t.ligne.Count / 2 - (t.ligne.Count > 2 ? 0 : 1)], b = t.ligne[Math.Min(t.ligne.Count - 1, t.ligne.Count / 2 + (t.ligne.Count > 2 ? 1 : 0))]; if (P2.Distance(a, b) < 1) continue; P2 u = (b - a).Unite, p = (a + b) * 0.5 + u.Droite * 0.1; if (sol.GenreEn(p) != SolVille.Genre.Route) continue; billes++; for (int k = 0; k < 400; k++) { double h = sol.Hauteur(SolVille.Genre.Route, p), m = h; P2 v = p; for (int d = 0; d < 16; d++) { double g = d * Math.PI / 8; P2 q = p + new P2(Math.Cos(g), Math.Sin(g)) * 0.25; if (sol.GenreEn(q) != SolVille.Genre.Route) { m = -1; break; } double hq = sol.Hauteur(SolVille.Genre.Route, q); if (hq < m) { m = hq; v = q; } } if (m < 0) { arrivees++; break; } if (m >= h) { if (t.centre && Geo.ALigne(t.ligne, p) < Math.Abs(t.decale) + 0.4) arrivees++; break; } p = v; } } Dire("une bille posée au milieu d'une rue finit au caniveau", arrivees >= billes * 0.9, $"{arrivees} sur {billes}");
        // Les raccords, au-dessus de l'eau (le pied des quais est enterré dans la vase) : chaque point du bord d'un carré existe chez son voisin, à la même hauteur
        int raccords = 0, sauts = 0; double saut = 0; for (int x = -3; x <= 2; x++) for (int z = -3; z <= 2; z++) { var a = Bord(sol, x, z, true); var b = Bord(sol, x + 1, z, false); foreach (var p in a.Where(q => q.z > 0)) { raccords++; double d = b.Count == 0 ? 9 : b.Min(q => Math.Abs(q.x - p.x) + Math.Abs(q.z - p.z)); if (d > 0.004) { if (sauts < 4) s.Append($"      carré {x}, {z} : à {N(p.x)} m du bord, hauteur {N(p.z, "0.000")}, le plus proche en face {(b.Count == 0 ? "rien" : string.Join(" / ", b.OrderBy(q => Math.Abs(q.x - p.x) + Math.Abs(q.z - p.z)).Take(3).Select(q => N(q.x) + " : " + N(q.z, "0.000"))))}\n"); sauts++; saut = Math.Max(saut, d); } } } Dire("aucune marche ni trou entre deux carrés", sauts == 0, $"{raccords} points sur 36 raccords, {sauts} sans vis-à-vis, au pire {N(saut, "0.000")} m");
        var tour = new Alentours(sol, null, null, reg.min, reg.max); int echelles = tour.Echelles().Count; Dire("d'où qu'on touche le bord, une sortie de l'eau à moins de 80 m", tour.PlusLongQuai <= 160, $"{echelles} échelles, plus long bord sans sortie {N(tour.PlusLongQuai, "0")} m vers {N(tour.OuEstCe.x, "0")}, {N(tour.OuEstCe.z, "0")}");
        Dire("aucun défaut trouvé dans les fiches", ControlesVille.Verifier(VilleCalculee.Ville()).Count == 0, plan.batiments.Count + " bâtiments"); return s.ToString();
    }
    /// <summary>Les points du sol sur le bord est (ou ouest) d'un carré : place le long du bord, hauteur.</summary>
    private static List<P2> Bord(SolVille sol, int x, int z, bool est) { var l = new List<P2>(); foreach (var m in sol.Mailler(x, z).mailles.Values) for (int i = 0; i < m.p.Count; i += 3) if (Math.Abs(m.p[i] - (est ? 100 : 0)) < 0.002) l.Add(new P2(m.p[i + 2], m.p[i + 1])); return l; }
    private static int Triangles(Mesh m) { if (m == null) return 0; long n = 0; for (int i = 0; i < m.subMeshCount; i++) n += m.GetIndexCount(i); return (int)(n / 3); }
}
