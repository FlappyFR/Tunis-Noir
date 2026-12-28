using System.Collections.Generic;
using System.Linq;
using Clipper2Lib;
using TunisNoir.Ville;
using UnityEngine;
using UnityEngine.InputSystem;
using Plans = TunisNoir.Ville.Decoupe;

/// <summary>Les rues de LA_GOULETTE_ROUTES.md : une seule surface par carrefour, bordures, ruelles en V, passages du TGM, ralentisseurs et marquages.</summary>
public static class EssaisRoutes
{
    private static float Y(P2 p, float defaut) { var o = new Vector3((float)p.x, defaut + 1.2f, (float)p.z); return Physics.Raycast(o, Vector3.down, out var h, 4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && h.collider.TryGetComponent(out SolDeVille _) ? h.point.y : float.NaN; }
    private static Vector3 V(P2 p, double y) => new Vector3((float)p.x, (float)y, (float)p.z);
    private static double Commun(Paths64 a, Paths64 b) => Mathf.Abs((float)Plans.Aire(Plans.Et(a, b)));
    /// <summary>Ce qui se recouvre sur plus de 2 cm : en dessous, c'est l'arrondi des contours.</summary>
    private static double Recouvre(Paths64 a, Paths64 b) => Mathf.Abs((float)Plans.Aire(Plans.Gonfler(Plans.Et(a, b), -0.01)));

    /// <summary>Ce qui se vérifie sans jouer : rien ne se superpose, aucun îlot bouché.</summary>
    [Essai("GouletteRoutes", 940)]
    public static async Awaitable RoutesSurface(Banc b)
    {
        await EssaisGoulette.Ouvrir(b); var plan = VilleCalculee.Plan(); var sol = VilleCalculee.Sol(); var m = sol.marquages; var route = sol.zones[SolVille.Genre.Route];
        double t = Recouvre(route, sol.zones[SolVille.Genre.Trottoir]), h = Recouvre(route, sol.bati), k = Recouvre(sol.zones[SolVille.Genre.Trottoir], sol.bati); b.Vrai("aucun trottoir sur la chaussée, aucune rue ni trottoir dans un mur", t < 0.05 && h < 0.05 && k < 0.05, $"en m² : {t:0.00}, {h:0.00}, {k:0.00}");
        var ronds = plan.troncons.Where(x => x.voie.rondPoint && x.ligne.All(plan.DansLaCommune)).GroupBy(x => x.voie.id).ToList(); int bouches = 0; foreach (var g in Anneaux(ronds.SelectMany(x => x).ToList())) if (sol.GenreEn(Geo.Centre(g)) == SolVille.Genre.Route) bouches++; b.Vrai("aucun îlot de rond-point n'est bouché", bouches == 0, $"{ronds.Count} morceaux de rond-point, {bouches} bouchés");
        var peints = m.marques.Where(x => x.genre == GenreMarque.Peinture).ToList(); var grille = new Grille<Marque>(6); int croisees = 0; foreach (var x in peints) { Geo.Boite(new[] { x.a, x.b, x.c, x.d }, out var p, out var q); var a = Quad(x); foreach (var y in grille.Autour(p, q).Distinct()) if (Commun(a, Quad(y)) > 0.02) { croisees++; break; } grille.Poser(p, q, x); } b.Vrai("aucun marquage n'en croise un autre", croisees <= peints.Count / 200, $"{peints.Count} marques peintes, {croisees} se touchent");
        b.Vrai("chaque marquage a son usure, de très net à presque disparu", peints.Min(x => x.usure) < 0.3 && peints.Max(x => x.usure) > 0.85, $"de {peints.Min(x => x.usure):0.00} à {peints.Max(x => x.usure):0.00}"); b.Note(string.Join(", ", m.signaux.GroupBy(x => x.genre + " " + x.statut).Select(g => g.Key + " " + g.Count())));
    }
    private static Paths64 Quad(Marque x) { var c = new List<P2> { x.a, x.b, x.c, x.d }; if (Geo.AireSignee(c) < 0) c.Reverse(); return new Paths64 { Plans.Vers(c) }; }
    /// <summary>Les anneaux fermés formés par des morceaux de rond-point mis bout à bout.</summary>
    private static IEnumerable<List<P2>> Anneaux(List<Troncon> l)
    {
        while (l.Count > 0) { var t = l[0]; l.RemoveAt(0); var a = new List<P2>(t.ligne); long fin = t.fin, debut = t.debut; for (bool encore = true; encore && fin != debut;) { encore = false; for (int i = 0; i < l.Count; i++) if (l[i].debut == fin) { a.AddRange(l[i].ligne.Skip(1)); fin = l[i].fin; l.RemoveAt(i); encore = true; break; } } if (fin == debut && a.Count > 5) yield return a; }
    }

    /// <summary>Les hauteurs, mesurées dans le jeu d'un bord à l'autre.</summary>
    [Essai("GouletteRoutes", 941)]
    public static async Awaitable RoutesProfils(Banc b)
    {
        await EssaisGoulette.Ouvrir(b); var plan = VilleCalculee.Plan(); var sol = VilleCalculee.Sol(); var m = sol.marquages;
        // Les bordures, loin des garages et des passages piétons
        var hauts = new List<float>(); foreach (var t in plan.troncons.Where(t => t.trottoirDroite > 1 && t.Longueur > 60 && t.ligne.All(plan.DansLaCommune)).OrderBy(t => t.Id).Where((t, i) => i % 9 == 0).Take(10)) { P2 c = t.ligne[t.ligne.Count / 2], u = (t.ligne[t.ligne.Count / 2 + 1 < t.ligne.Count ? t.ligne.Count / 2 + 1 : t.ligne.Count / 2] - t.ligne[t.ligne.Count / 2 - 1]).Unite; float y0 = (float)sol.Hauteur(c); await b.Placer(V(c, y0 + 0.3f)); await EssaisGoulette.Prete(b); await b.Placer(b.Pos + V(u * 4, 0)); await b.Image(2); for (int s = -8; s <= 8; s += 2) { P2 o = c + u * s; float bas = float.NaN; for (double d = t.chaussee * 0.5 - 0.5; d < t.chaussee * 0.5 + 0.7; d += 0.03) { float y = Y(o + u.Droite * d, y0); if (y - bas > 0.05f) { float haut = Y(o + u.Droite * (d + 0.12), y0); hauts.Add(haut - Y(o + u.Droite * (d - 0.07), y0)); break; } bas = y; } } }
        hauts.Sort(); float milieu = hauts.Count == 0 ? 0f : hauts[hauts.Count / 2]; b.Vrai("les bordures dépassent de 12 à 15 cm", hauts.Count > 25 && milieu is > 0.115f and < 0.16f, $"{hauts.Count} mesures, médiane {milieu * 100f:0.0} cm, de {(hauts.Count == 0 ? 0f : hauts[hauts.Count / 10]) * 100f:0.0} à {(hauts.Count == 0 ? 0f : hauts[hauts.Count * 9 / 10]) * 100f:0.0}");
        // Les ruelles en V
        int vus = 0; var mal = new List<string>(); foreach (var t in plan.troncons.Where(t => t.centre && t.Longueur > 30 && t.decale == 0 && t.ligne.All(plan.DansLaCommune)).OrderBy(t => t.Id).Where((t, i) => i % 5 == 0).Take(8)) { int i0 = t.ligne.Count / 2; P2 c = t.ligne[i0], u = (t.ligne[i0] - t.ligne[i0 - 1]).Unite; float y0 = (float)sol.Hauteur(c); await b.Placer(V(c, y0 + 0.3f)); await EssaisGoulette.Prete(b); await b.Placer(b.Pos + V(u * 4, 0)); await b.Image(2); double w = t.chaussee * 0.5 - 0.35; float creux = (Y(c + u.Droite * w, y0) + Y(c - u.Droite * w, y0)) * 0.5f - Y(c, y0); vus++; if (!(creux is > 0.03f and < 0.1f)) mal.Add($"{t.voie.RueOuDesservie} {creux * 100f:0.0} cm"); } b.Vrai("les ruelles sans trottoir descendent vers leur milieu", vus >= 4 && mal.Count <= vus / 4, $"{vus} ruelles, {mal.Count} à revoir {string.Join(", ", mal)}");
        // Le TGM à niveau : la route et les rails à la même hauteur, sans marche
        int passages = 0; var marches = new List<string>(); foreach (var x in m.signaux.Where(x => x.genre == "passage à niveau")) { float y0 = (float)sol.Hauteur(x.p); await b.Placer(V(x.p + x.vers * 9, sol.Hauteur(x.p + x.vers * 9) + 0.3f)); await EssaisGoulette.Prete(b); passages++; float avant = float.NaN, pire = 0f; for (double s = -7; s <= 7; s += 0.1) { P2 p = x.p + x.vers * s; if (P2.Distance(p, x.p + x.vers * 9) < 1) continue; float y = Y(p, y0); if (!float.IsNaN(y) && !float.IsNaN(avant)) pire = Mathf.Max(pire, Mathf.Abs(y - avant)); avant = y; } float ecart = Mathf.Abs(Y(x.p, y0) - (float)(sol.Base(x.p) + 0.05)); if (pire > 0.02f || !(ecart < 0.02f)) marches.Add($"{x.rue} {pire * 100f:0.0} cm, écart {ecart * 100f:0.0}"); } b.Vrai("aux passages du TGM, la route et les rails sont au même niveau", passages > 0 && marches.Count == 0, $"{passages} passages, {marches.Count} avec une marche {string.Join(" ; ", marches)}");
    }

    /// <summary>Les ponts du canal : d'une rive à l'autre sans trou ni marche, des parapets des deux côtés, et le canal ouvert dessous.</summary>
    [Essai("GouletteRoutesPonts", 944)]
    public static async Awaitable RoutesPonts(Banc b)
    {
        await EssaisGoulette.Ouvrir(b); var plan = VilleCalculee.Plan(); var sol = VilleCalculee.Sol(); int ponts = 0; var defauts = new List<string>();
        foreach (var t in plan.troncons.Where(t => t.voie.pont && t.voie.classe != ClasseVoie.Pietonne).OrderBy(t => t.Id))
        {
            ponts++; P2 a = t.ligne[0], z = t.ligne[t.ligne.Count - 1], u = (z - a).Unite; double l = P2.Distance(a, z); await b.Placer(V(a - u * 4, sol.Base(a) + 0.4)); await EssaisGoulette.Prete(b); int trous = 0; float marche = 0f, avant = float.NaN; string nom = t.voie.RueOuDesservie;
            for (double s = -2; s <= l + 2; s += 0.2) { P2 p = Sur(t, s) + u.Droite * 1.2; float y = Y(p, (float)sol.Base(p)); if (float.IsNaN(y)) trous++; else if (!float.IsNaN(avant)) marche = Mathf.Max(marche, Mathf.Abs(y - avant)); avant = y; } if (trous > 0 || marche > 0.04f) defauts.Add($"{nom} : {trous} trous, marche de {marche * 100f:0.0} cm");
            P2 m = Sur(t, l * 0.5); float h = (float)sol.Base(m); int bords = 0; foreach (int cote in new[] { 1, -1 }) if (Physics.Raycast(V(m, h + 0.6), V(u.Droite * cote, 0), out _, 14f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) bords++; if (bords < 2) defauts.Add($"{nom} : {bords} parapet");
            // Sous le tablier, dans le sens du canal
            float sous = Mathf.Max(0.12f, (h - 0.75f) * 0.5f); if (Physics.Raycast(V(m - u.Droite * 12, sous), V(u.Droite, 0), out var x, 24f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) defauts.Add($"{nom} : fermé dessous par {x.collider.name}");
        }
        b.Vrai("on traverse le canal par chaque pont", ponts >= 5 && defauts.Count == 0, $"{ponts} ponts ; {string.Join(" ; ", defauts)}");
    }
    private static P2 Sur(Troncon t, double s) { var l = t.ligne; if (s <= 0) return l[0] + (l[1] - l[0]).Unite * s; for (int i = 1; i < l.Count; i++) { double d = P2.Distance(l[i - 1], l[i]); if (s <= d || i == l.Count - 1) return l[i - 1] + (l[i] - l[i - 1]).Unite * s; s -= d; } return l[0]; }

    /// <summary>Les ralentisseurs un par un, et les fentes entre les triangles de la chaussée.</summary>
    [Essai("GouletteRoutesDos", 942)]
    public static async Awaitable RoutesRalentisseurs(Banc b)
    {
        await EssaisGoulette.Ouvrir(b); var sol = VilleCalculee.Sol(); var m = sol.marquages; var bord = new SolVille.Bords(sol.zones[SolVille.Genre.Route], 8); int fentes = 0, bords = 0; float pireFente = 0f;
        // De proche en proche : la ville se charge moins souvent
        var reste = m.dos.ToList(); var suite = new List<DosDane>(); for (P2 p = new P2(0, 0); reste.Count > 0;) { var d = reste.OrderBy(x => P2.Distance(x.c, p)).First(); reste.Remove(d); suite.Add(d); p = d.c; }
        var faux = new List<string>(); foreach (var d in suite) { float y0 = (float)sol.Hauteur(d.c); await b.Placer(V(d.c + d.u * 6, y0 + 0.3f)); await EssaisGoulette.Prete(b); float haut = Y(d.c, y0) - (Y(d.c + d.u * (d.longueur * 0.5 + 0.1), y0) + Y(d.c - d.u * (d.longueur * 0.5 + 0.1), y0)) * 0.5f; if (Mathf.Abs(haut - (float)d.hauteur) > 0.02f) faux.Add($"{d.c} {haut * 100f:0.0} au lieu de {d.hauteur * 100:0.0} cm"); Fentes(d.c, bord, ref bords, ref fentes, ref pireFente); } b.Vrai("chaque ralentisseur a sa hauteur", m.dos.Count > 0 && faux.Count == 0, $"{m.dos.Count} ralentisseurs, faux : {string.Join(", ", faux.Take(4))}"); b.Vrai("la chaussée n'a aucune fente", bords > 0 && fentes == 0, $"{fentes} fentes, la pire de {pireFente * 1000f:0.0} mm");
    }
    /// <summary>Un sommet posé sur le bord d'un triangle voisin, mais à une autre hauteur : on verrait la mer au travers.</summary>
    private static void Fentes(P2 c, SolVille.Bords bord, ref int bords, ref int fentes, ref float pire)
    {
        float C = CarreVille.Cote; int cx = (int)System.Math.Floor(c.x / C), cz = (int)System.Math.Floor(c.z / C); var r = UnityEditor.AssetDatabase.LoadAllAssetsAtPath($"Assets/Ville/Fiches/carre_{cx}_{cz}.carre").OfType<Mesh>().FirstOrDefault(x => x.name == "Route"); if (r == null) return; var v = r.vertices; var t = r.triangles;
        var id = new Dictionary<(int, int, int), int>(); var w = new int[v.Length]; for (int i = 0; i < v.Length; i++) { var k = (Mathf.RoundToInt(v[i].x * 500f), Mathf.RoundToInt(v[i].y * 5000f), Mathf.RoundToInt(v[i].z * 500f)); if (!id.TryGetValue(k, out w[i])) id[k] = w[i] = i; }
        var ar = new Dictionary<(int, int), int>(); for (int i = 0; i < t.Length; i += 3) for (int j = 0; j < 3; j++) { int a = w[t[i + j]], b = w[t[i + (j + 1) % 3]]; if (a == b) continue; var k = a < b ? (a, b) : (b, a); ar.TryGetValue(k, out int n); ar[k] = n + 1; }
        foreach (var kv in ar)
        {
            if (kv.Value != 1) continue; Vector3 a = v[kv.Key.Item1], u = v[kv.Key.Item2] - a, m = a + u * 0.5f; bords++; if (m.x < 0.02f || m.z < 0.02f || m.x > C - 0.02f || m.z > C - 0.02f || bord.A(new P2(cx * C + m.x, cz * C + m.z), 1) < 0.05) continue; float l2 = u.x * u.x + u.z * u.z; if (l2 < 1e-6f) continue;
            foreach (int i in id.Values) { Vector3 q = v[i] - a; float s = (q.x * u.x + q.z * u.z) / l2; if (s * s * l2 < 2.5e-5f || (1f - s) * (1f - s) * l2 < 2.5e-5f || s < 0f || s > 1f) continue; float ex = q.x - u.x * s, ez = q.z - u.z * s, dy = Mathf.Abs(q.y - u.y * s); if (ex * ex + ez * ez > 4e-6f || dy < 0.001f || dy > 0.06f) continue; fentes++; pire = Mathf.Max(pire, dy); }
        }
    }

    /// <summary>En voiture sur un passage du TGM puis sur un ralentisseur : on le sent, rien n'accroche.</summary>
    [Essai("GouletteRoutesAuto", 943)]
    public static async Awaitable RoutesEnVoiture(Banc b)
    {
        await EssaisGoulette.Ouvrir(b); var plan = VilleCalculee.Plan(); var sol = VilleCalculee.Sol(); var m = sol.marquages;
        // Il faut une ligne droite : 28 m avant, 14 m après
        bool Droit(P2 c, P2 u, double avant, double apres) { for (double s = -avant; s <= apres; s += 1) { P2 p = c + u * s; if (sol.GenreEn(p) != SolVille.Genre.Route || sol.GenreEn(p + u.Droite * 1.4) != SolVille.Genre.Route || sol.GenreEn(p - u.Droite * 1.4) != SolVille.Genre.Route) return false; } return true; }
        (P2 c, P2 u, bool ok) Choisir(IEnumerable<(P2 c, P2 u)> l) { foreach (var (avant, apres) in new[] { (30.0, 14.0), (20.0, 10.0) }) foreach (var (c, u) in l) foreach (var w in new[] { u, u * -1 }) if (Droit(c, w, avant, apres)) return (c - w * (avant - 3), w, true); return (default, default, false); }
        foreach (var (nom, lieux, bondMax) in new[] { ("le passage du TGM", m.signaux.Where(x => x.genre == "passage à niveau").Select(x => (x.p, x.vers)).ToList(), 0.9f), ("un ralentisseur", m.dos.Select(d => (d.c, d.u)).ToList(), 2.2f) })
        {
            var (d, u, ok) = Choisir(lieux); b.Vrai("une ligne droite mène vers " + nom, ok); if (!ok) continue; float yaw = Mathf.Atan2((float)u.x, (float)u.z) * Mathf.Rad2Deg; await EssaisGoulette.Poser(b, V(d + u.Droite * 2, sol.Hauteur(d + u.Droite * 2)), yaw); var h = await EssaisVoiture.Auto(b, V(d, sol.Hauteur(d)) + Vector3.up * 0.1f, yaw);
            try
            {
                b.Joueur.GetComponent<PlayerVehicleInteraction>().MonterToutDeSuite(h.GetComponent<EnterableVehicle>()); await b.Image(20); var corps = h.GetComponent<Rigidbody>(); var auto = h.GetComponent<CarController>(); float fait = 0f, perte = 0f, bond = 0f, avant = 0f, pointe = 0f, penche = 0f; b.Appuyer(Key.W);
                for (float t = 0f; t < 9f && fait < 34f; t += Time.fixedDeltaTime) { await Awaitable.FixedUpdateAsync(); Vector3 q = corps.position - V(d, 0); fait = (float)(q.x * u.x + q.z * u.z); float v = auto.SpeedKmh; if (v > 32f) b.Relacher(Key.W); else if (v < 28f) b.Appuyer(Key.W); if (t > 0.8f) { perte = Mathf.Max(perte, avant - v); bond = Mathf.Max(bond, Mathf.Abs(corps.linearVelocity.y)); penche = Mathf.Max(penche, Vector3.Angle(corps.transform.up, Vector3.up)); } avant = v; pointe = Mathf.Max(pointe, v); }
                b.Vrai($"la voiture franchit {nom} sans accrocher", fait >= 25f && perte < 4f && bond < bondMax && penche < 14f, $"{fait:0} m, pointe {pointe:0} km/h, à-coup {perte:0.0} km/h, bond {bond:0.00} m/s, penchée de {penche:0.0}°");
            }
            finally { b.ToutRelacher(); b.Joueur.GetComponent<PlayerVehicleInteraction>().DescendreToutDeSuite(V(d + u.Droite * 2.5, sol.Hauteur(d + u.Droite * 2.5))); Object.Destroy(h.gameObject); }
            await b.Image(3);
        }
    }
}
