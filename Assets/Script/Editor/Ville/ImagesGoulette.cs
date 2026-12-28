using System.Collections.Generic;
using System.IO;
using System.Linq;
using TunisNoir.Ville;
using UnityEngine;

/// <summary>Les dix images de la zone de test, prises dans le jeu : la vraie lumière, la vraie météo, la vraie heure (docs/BATIMENTS.md, étape 11).</summary>
public static class ImagesGoulette
{
    public const string Dossier = "docs/Cartes/Validation/"; // les mêmes vues en détaillé, prises avant le passage en blocs gris : docs/Cartes/Detail
    private struct Vue { public string nom; public float heure; public Ciel ciel; public Vector3 oeil, cible; public float champ; }

    [Essai("GouletteImages", 930)]
    public static async Awaitable GouletteDixImages(Banc b) => b.Egal("dix images prises dans le jeu", await Photographier(b, Vues), 10);
    /// <summary>Ce que le document PGES a changé dans les rues.</summary>
    [Essai("GouletteImagesRues", 931)]
    public static async Awaitable GouletteImagesDesRues(Banc b) => b.Egal("six images des rues", await Photographier(b, Rues), 6);
    /// <summary>Les plaques de rue provisoires, sur un mur et sur un poteau.</summary>
    [Essai("GouletteImagesPlaques", 932)]
    public static async Awaitable GouletteImagesDesPlaques(Banc b) => b.Egal("quatre images des plaques", await Photographier(b, Plaques), 4);
    /// <summary>Les îlots pilotes du dossier d'urbanisme.</summary>
    [Essai("GouletteImagesIlots", 933)]
    public static async Awaitable GouletteImagesDesIlots(Banc b) => b.Egal("sept images des îlots pilotes", await Photographier(b, Ilots), 7);

    private static async Awaitable<int> Photographier(Banc b, System.Func<IEnumerable<Vue>> vues)
    {
        await EssaisGoulette.Ouvrir(b); Directory.CreateDirectory(Dossier); int jour = HeureJeu.Jour, prises = 0; var libre = b.Vue.enabled; var cam = OeilDuJoueur.Camera; float champ = cam.fieldOfView; b.Vue.enabled = false; var corps = b.Joueur.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToArray();
        try
        {
            foreach (var v in vues())
            {
                EssaisCiel.Mettre(v.ciel == Ciel.Canicule ? Ciel.GrandSoleil : v.ciel, v.heure, jour); if (v.ciel != Ciel.Canicule) { SolMouille.D.humidite = 1f; SolMouille.D.plein = 25f; } else SolMouille.Secher(); await b.Placer(new Vector3(v.oeil.x, v.oeil.y + 0.2f, v.oeil.z)); foreach (var r in corps) r.enabled = false; cam.transform.SetPositionAndRotation(v.oeil, Quaternion.LookRotation(v.cible - v.oeil)); cam.fieldOfView = v.champ; await EssaisGoulette.Prete(b);
                for (float t = 0f; t < 2.5f; t += Time.unscaledDeltaTime) { cam.transform.SetPositionAndRotation(v.oeil, Quaternion.LookRotation(v.cible - v.oeil)); await b.Image(); } Prendre(cam, Dossier + v.nom + ".jpg"); prises++;
            }
        }
        finally { EssaisCiel.Rendre(); SolMouille.Secher(); JourEtNuit.Actif = true; foreach (var r in corps) if (r != null) r.enabled = true; cam.fieldOfView = champ; b.Vue.enabled = libre; }
        return prises;
    }

    /// <summary>Les deux îlots pilotes, d'en haut et depuis la rue. Avant et après : le nom de l'image dit lequel.</summary>
    private static IEnumerable<Vue> Ilots()
    {
        string quand = VilleCalculee.Plan().complements.zones.Count > 0 ? "apres" : "avant"; Vue Haut(string nom, float x, float z, float dx, float dz, float y) => new Vue { nom = $"ilot_{nom}_{quand}", heure = 10f, oeil = new Vector3(x + dx, y, z + dz), cible = new Vector3(x, 4f, z), champ = 50f };
        Vue Rue(string nom, string rue, P2 pres, float devant, float cote) { SceneGoulette.Trottoir(rue, pres, 1.0, out var p, out var s); return new Vue { nom = $"ilot_{nom}_{quand}", heure = 10f, oeil = p + Vector3.up * 1.65f, cible = p + s * new Vector3(cote, 0f, devant) + Vector3.up * 4f, champ = 62f }; }
        yield return Haut("roosevelt_1_ciel", 217f, 301f, 85f, -75f, 80f); yield return Rue("roosevelt_2_avenue", "Avenue Franklin Roosevelt", new P2(215, 265), 30f, 4f); yield return Rue("roosevelt_3_ibn_rochd", "Rue Ibn Rochd", new P2(245, 325), 25f, 0f);
        yield return Haut("sicile_1_ciel", -357f, -265f, -100f, -85f, 95f); if (quand == "apres") yield return Haut("sicile_4_cours", -375f, -340f, -55f, -50f, 70f); yield return Rue("sicile_2_hannibal", "Rue Hannibal", new P2(-357, -265), 30f, 4f); yield return Rue("sicile_3_scipion", "Rue Scipion", new P2(-357, -265), 25f, 4f);
    }
    /// <summary>Les rues de LA_GOULETTE_ROUTES.md : rond-point, avenue, ruelle en V, passage du TGM, ralentisseur, carrefours. Les endroits sortent des données.</summary>
    [Essai("GouletteImagesRoutes", 943)]
    public static async Awaitable GouletteImagesDesRoutes(Banc b) => b.Egal("dix images des rues", await Photographier(b, Routes), 10);
    private static IEnumerable<Vue> Routes()
    {
        var plan = VilleCalculee.Plan(); var sol = VilleCalculee.Sol(); var m = sol.marquages; Vector3 V(P2 p, double h) => new Vector3((float)p.x, (float)(sol.Hauteur(p) + h), (float)p.z); Vue De(string nom, P2 oeil, double h, P2 cible, double hc, float champ = 60f) => new Vue { nom = "routes_" + nom, heure = 10f, oeil = V(oeil, h), cible = V(cible, hc), champ = champ };
        var rond = plan.troncons.Where(t => t.voie.rondPoint && t.ligne.All(plan.DansLaCommune)).GroupBy(t => t.voie.nom).OrderByDescending(g => g.Key.Contains("Karraka") ? 1e6 : g.Sum(t => t.Longueur)).First().SelectMany(t => t.ligne).ToList(); P2 c = new P2(rond.Average(p => p.x), rond.Average(p => p.z)); yield return De("1_rond_point_ciel", c + new P2(38, -42), 46, c, 0, 55f); yield return De("2_rond_point", c + new P2(24, -24), 1.65, c, 0.5);
        SceneGoulette.Trottoir("Avenue Franklin Roosevelt", new P2(215, 265), 0.8, out var a, out var sa); yield return new Vue { nom = "routes_3_roosevelt", heure = 10f, oeil = a + Vector3.up * 1.65f, cible = a + sa * new Vector3(-5f, 0f, 18f), champ = 62f };
        var v = plan.troncons.Where(t => t.centre && t.decale == 0 && t.ligne.All(plan.DansLaCommune)).OrderByDescending(t => t.Longueur).First(); int i = v.ligne.Count / 2; P2 u = (v.ligne[i] - v.ligne[i - 1]).Unite; yield return De("4_ruelle_caniveau", v.ligne[i] - u * 4 + u.Droite * 0.7, 1.65, v.ligne[i] + u * 5, 0);
        var tgm = m.signaux.Where(x => x.genre == "passage à niveau").OrderByDescending(x => x.p.z).First(); yield return De("5_passage_tgm", tgm.p - tgm.vers * 11 + tgm.vers.Droite * 2.5, 1.65, tgm.p, 0);
        var d = m.dos.OrderBy(x => P2.Distance(x.c, new P2(0, 0))).First(); yield return De("6_ralentisseur", d.c - d.u * 5 + d.u.Droite * 1.2, 1.3, d.c, 0);
        var pieton = m.signaux.Where(x => x.genre == "passage piéton" && x.statut == "réel").OrderBy(x => P2.Distance(x.p, new P2(200, 200))).First(); yield return De("7_passage_pieton", pieton.p + new P2(10, -10), 6, pieton.p, 0); var stop = m.signaux.Where(x => x.genre == "stop").OrderBy(x => P2.Distance(x.p, new P2(100, 100))).First(); yield return De("8_carrefour_stop", stop.p + new P2(16, -16), 18, stop.p, 0);
        var pont = plan.troncons.Where(t => t.voie.pont && t.voie.nom == "Avenue Franklin Roosevelt").First(); P2 pa = pont.ligne[0], pb = pont.ligne[pont.ligne.Count - 1], pu = (pb - pa).Unite, pm = (pa + pb) * 0.5; yield return De("9_pont_roosevelt", pa - pu * 9 + pu.Droite * 1.5, 1.65, pb, 0); yield return new Vue { nom = "routes_10_canal_et_ponts", heure = 10f, oeil = V(pm, 0) + new Vector3((float)(pu.Droite.x * 70 - pu.x * 30), 22f, (float)(pu.Droite.z * 70 - pu.z * 30)), cible = V(pm, 0), champ = 60f };
    }
    private static IEnumerable<Vue> Plaques()
    {
        var r = LieuxVille.Actif; Vue De(string nom, string rue, SupportPanneau s, float recul, float cote) { var p = r.panneaux.Where(q => q.support == s).OrderBy(q => r.rues[q.rue].nom == rue ? 0 : 1).First(); Vector3 f = Quaternion.Euler(0f, p.angle, 0f) * Vector3.forward, d = Vector3.Cross(Vector3.up, f), c = p.place + (s == SupportPanneau.Mur ? Vector3.zero : Vector3.up * 2.4f); return new Vue { nom = nom, heure = 11f, oeil = new Vector3(c.x, c.y - 1.05f, c.z) + f * recul + d * cote, cible = c - Vector3.up * 0.15f, champ = 55f }; }
        yield return De("plaques_1_mur_de_pres", "Avenue Habib Bourguiba", SupportPanneau.Mur, 2.2f, 0.6f); yield return De("plaques_2_mur_depuis_la_rue", "Rue Abderrahman Mami", SupportPanneau.Mur, 6.5f, 3f); yield return De("plaques_3_poteau", "Avenue de la République", SupportPanneau.Poteau, 3.5f, 1.2f); yield return De("plaques_4_deux_sur_un_poteau", "Avenue des Croisières", SupportPanneau.PoteauPartage, 3.5f, 1.8f);
    }
    private static IEnumerable<Vue> Rues()
    {
        var sol = VilleCalculee.Sol(); Vector3 H(Vector3 p, float h) => p + Vector3.up * h; SceneGoulette.Trottoir("Avenue de la République", new P2(330, 200), 0.6, out var a, out var sa); yield return new Vue { nom = "rues_1_republique_bordures", heure = 10f, oeil = H(a, 1.65f), cible = H(a + sa * new Vector3(-6f, 0f, 16f), 0.2f), champ = 60f };
        SceneGoulette.Trottoir("Rue Mohamed Ali", new P2(100, 100), 0.6, out var m, out var sm); yield return new Vue { nom = "rues_2_mohamed_ali_paves", heure = 10f, oeil = H(m, 1.65f), cible = H(m + sm * new Vector3(-1f, 0f, 9f), 0f), champ = 60f };
        var x = sol.trous.Where(t => t.rue == "Rue du Travail").OrderByDescending(t => t.r).First(); Vector3 c = new Vector3((float)x.c.x, (float)sol.Hauteur(x.c), (float)x.c.z); SceneGoulette.Trottoir("Rue du Travail", x.c, 1.0, out var tr, out var st); Vector3 long_ = st * Vector3.forward; yield return new Vue { nom = "rues_3_travail_ecailles", heure = 15f, oeil = H(c - long_ * 11f, 1.65f), cible = H(c + long_ * 6f, 0.3f), champ = 60f };
        yield return new Vue { nom = "rues_4_nid_de_poule", heure = 15f, oeil = H(c - long_ * 3f, 1.4f), cible = c, champ = 55f }; yield return new Vue { nom = "rues_5_nid_de_poule_pluie", heure = 15f, ciel = Ciel.Pluie, oeil = H(c - long_ * 3f, 1.4f), cible = c, champ = 55f };
        SceneGoulette.Trottoir("Rue de Soliman", new P2(-23, -161), -1.7, out var s, out var ss); yield return new Vue { nom = "rues_6_soliman_beton", heure = 12f, oeil = H(s, 1.65f), cible = H(s + ss * Vector3.forward * 9f, 0.4f), champ = 65f };
    }

    private static IEnumerable<Vue> Vues()
    {
        var plan = VilleCalculee.Plan(); var sol = VilleCalculee.Sol(); var zone = VilleCalculee.Ville().fiches.Where(f => GenerateurVille.DansLaZone(plan, f)).ToList(); bool detail = VilleCalculee.Sauvees().Values.Any(f => !f.bloc); const string avenue = "Avenue Franklin Roosevelt"; Vector3 H(Vector3 p, float h) => p + Vector3.up * h;
        SceneGoulette.Trottoir(avenue, new P2(0, 20), 1.0, out var a, out var sa); yield return new Vue { nom = "01_avenue_Roosevelt_matin", heure = 10f, oeil = H(a, 1.65f), cible = H(a + sa * Vector3.forward * 30f, 3.2f), champ = 60f };
        SceneGoulette.Trottoir(avenue, new P2(0, -60), 1.0, out var d, out var sd); yield return new Vue { nom = "02_avenue_Roosevelt_soir", heure = 17f, oeil = H(d, 1.65f), cible = H(d - sd * Vector3.forward * 30f, 3f), champ = 60f };
        SceneGoulette.Trottoir(avenue, new P2(60, 90), -2.0, out var m, out var sm); yield return new Vue { nom = "03_facades_de_l_avenue", heure = 11f, oeil = H(m, 1.7f), cible = H(m + sm * new Vector3(-14f, 3.6f, 9f), 1.7f), champ = 65f };
        if (!detail)
        {
            yield return new Vue { nom = "04_la_ville_d_en_haut", heure = 10f, oeil = new Vector3(-420f, 260f, -520f), cible = new Vector3(60f, 0f, 60f), champ = 55f };
            yield return new Vue { nom = "05_l_avenue_d_en_haut", heure = 15f, oeil = H(a, 60f) + sa * Vector3.back * 90f, cible = H(a + sa * Vector3.forward * 80f, 0f), champ = 60f };
        }
        else
        {
        // Une porte et ses fenêtres, de près : la façade la mieux dotée
        var riche = zone.Where(f => GenerateurVille.Porte(f, out _, out _) && f.niveaux.Count is 2 or 3 && f.balcons.Count > 0).OrderByDescending(f => f.balcons.Count + f.ouvertures.Count * 0.1).ThenBy(f => f.id).FirstOrDefault() ?? zone.First(f => GenerateurVille.Porte(f, out _, out _)); GenerateurVille.Porte(riche, out var seuil, out var dehors); Vector3 cote = Vector3.Cross(Vector3.up, dehors);
        yield return new Vue { nom = "04_porte_et_balcons", heure = 12f, oeil = seuil + dehors * 5.5f + cote * 2.5f + Vector3.up * 1.65f, cible = seuil + Vector3.up * 2.8f, champ = 62f };
        var ancienne = zone.Where(f => GenerateurVille.Porte(f, out _, out _) && f.id != riche.id).OrderBy(f => f.etat).ThenBy(f => f.id).First(); GenerateurVille.Porte(ancienne, out var s2, out var d2); Vector3 c2 = Vector3.Cross(Vector3.up, d2); yield return new Vue { nom = "05_maison_la_plus_usee", heure = 15f, oeil = s2 + d2 * 5f - c2 * 2.5f + Vector3.up * 1.65f, cible = s2 + Vector3.up * 2.4f, champ = 62f };
        }
        var haut = zone.OrderByDescending(f => f.HautTotal).ThenBy(f => f.id).First(); P2 h = Geo.Centre(haut.contour); Vector3 toit = new Vector3((float)h.x, (float)(sol.Seuil(haut) + (detail ? haut.HautTotal : haut.Haut)) + 1.7f, (float)h.z); P2 bou = Alentours.Boukornine;
        yield return new Vue { nom = "06_toit_vers_le_Boukornine", heure = 9f, oeil = toit, cible = new Vector3((float)bou.x, 180f, (float)bou.z), champ = 45f }; yield return new Vue { nom = "07_toits_et_mer", heure = 16f, oeil = toit, cible = toit + new Vector3(60f, -9f, 25f), champ = 60f };
        yield return new Vue { nom = "08_avenue_la_nuit", heure = 21f, oeil = H(a, 1.65f), cible = H(a + sa * Vector3.forward * 30f, 3.2f), champ = 60f };
        double bord = 0; for (double x = 0; x < 2500; x += 5) if (sol.Solide(new P2(x, 0))) bord = x; yield return new Vue { nom = "09_depuis_la_mer", heure = 9f, oeil = new Vector3((float)bord + 200f, 2.5f, 0f), cible = new Vector3((float)bord, 7f, 0f), champ = 50f };
        yield return new Vue { nom = "10_avenue_sous_la_pluie", heure = 14f, ciel = Ciel.Pluie, oeil = H(d, 1.65f), cible = H(d + sd * Vector3.forward * 30f, 2.6f), champ = 60f };
    }

    internal static void Prendre(Camera c, string chemin)
    {
        var rt = RenderTexture.GetTemporary(1920, 1080, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); var avant = c.targetTexture; c.targetTexture = rt; c.Render(); c.targetTexture = avant; var active = RenderTexture.active; RenderTexture.active = rt; var t = new Texture2D(1920, 1080, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); RenderTexture.active = active; RenderTexture.ReleaseTemporary(rt);
        File.WriteAllBytes(chemin, t.EncodeToJPG(88)); Object.DestroyImmediate(t);
    }
}
