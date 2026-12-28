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

    /// <summary>Ce qui se vérifie sans jouer : rien ne se superpose, aucun îlot bouché.</summary>
    [Essai("GouletteRoutes", 940)]
    public static async Awaitable RoutesSurface(Banc b)
    {
        await EssaisGoulette.Ouvrir(b); var plan = VilleCalculee.Plan(); var sol = VilleCalculee.Sol(); var m = sol.marquages; var route = sol.zones[SolVille.Genre.Route];
        double t = Commun(route, sol.zones[SolVille.Genre.Trottoir]), h = Commun(route, sol.bati), k = Commun(sol.zones[SolVille.Genre.Trottoir], sol.bati); b.Vrai("aucun trottoir sur la chaussée, aucune rue ni trottoir dans un mur", t < 0.5 && h < 0.5 && k < 0.5, $"en m² : {t:0.00}, {h:0.00}, {k:0.00}");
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
        // Les ralentisseurs
        var faux = new List<string>(); foreach (var d in m.dos) { float y0 = (float)sol.Hauteur(d.c); await b.Placer(V(d.c + d.u * 6, y0 + 0.3f)); await EssaisGoulette.Prete(b); float haut = Y(d.c, y0) - (Y(d.c + d.u * (d.longueur * 0.5 + 0.1), y0) + Y(d.c - d.u * (d.longueur * 0.5 + 0.1), y0)) * 0.5f; if (Mathf.Abs(haut - (float)d.hauteur) > 0.02f) faux.Add($"{d.c} {haut * 100f:0.0} au lieu de {d.hauteur * 100:0.0} cm"); } b.Vrai("chaque ralentisseur a sa hauteur", m.dos.Count > 0 && faux.Count == 0, $"{m.dos.Count} ralentisseurs, faux : {string.Join(", ", faux.Take(4))}");
    }

    /// <summary>En voiture sur un passage du TGM puis sur un ralentisseur : on le sent, rien n'accroche.</summary>
    [Essai("GouletteRoutesAuto", 942)]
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
