using Math = System.Math;
using System.Collections.Generic;
using System.Linq;
using TunisNoir.Ville;
using UnityEditor.SceneManagement;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>La Goulette dans le jeu (docs/BATIMENTS.md et docs/TERRAIN.md) : marcher, entrer dans l'eau, en ressortir, traverser à 130 km/h, compter les images. Dans sa propre scène.</summary>
public static class EssaisGoulette
{
    private const string G = "Goulette", Gm = "GouletteMer", Gv = "GouletteVitesse";

    /// <summary>La scène de La Goulette, joueur compris. Le banc suit le nouveau joueur.</summary>
    internal static async Awaitable Ouvrir(Banc b)
    {
        if (SceneManager.GetActiveScene().path == SceneGoulette.Chemin && AffichageVille.Active != null) { b.ToutRelacher(); return; }
        b.Debrancher(); EditorSceneManager.LoadSceneInPlayMode(SceneGoulette.Chemin, new LoadSceneParameters(LoadSceneMode.Single)); for (int i = 0; i < 8; i++) await Awaitable.NextFrameAsync();
        b.Joueur = Object.FindAnyObjectByType<ThirdPersonController>(); LanceurEssais.Relier(b); b.Brancher(); JourEtNuit.Actif = true; await Prete(b);
    }
    internal static async Awaitable Prete(Banc b) { float t = Time.realtimeSinceStartup; while ((AffichageVille.Active == null || !AffichageVille.Active.Complet) && Time.realtimeSinceStartup - t < 60f) await b.Image(); await b.Image(3); }
    internal static async Awaitable Poser(Banc b, Vector3 pieds, float yaw) { await b.Placer(pieds + Vector3.up * 0.05f, yaw); await Prete(b); await b.Placer(pieds + Vector3.up * 0.05f, yaw); }
    private static bool Sol(Vector3 p, out RaycastHit h) => Physics.Raycast(p + Vector3.up * 1.2f, Vector3.down, out h, 6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

    [Essai(G, 900)]
    public static async Awaitable GouletteCarte(Banc b)
    {
        await Ouvrir(b); var plan = VilleCalculee.Plan(); var ville = VilleCalculee.Ville(); var a = AffichageVille.Active;
        b.Vrai("la ville est chargée autour du joueur", a.Complet && a.CarresCharges > 0, $"{a.CarresCharges} carrés, {a.BatimentsCharges} bâtiments, {a.PiecesPosees} pièces");
        b.Egal("un bâtiment du jeu pour chaque bâtiment gardé de la carte", ville.fiches.Count, plan.batiments.Count);
        var manques = new List<string>(); foreach (var f in ville.fiches.Where(f => GenerateurVille.DansLaZone(plan, f))) if (Batiment.De(f.id) == null) manques.Add(f.id.ToString()); b.Vrai("chaque bâtiment de la zone a sa collision et son adresse", manques.Count == 0, manques.Count + " absents " + string.Join(" ", manques.Take(5)));
        // Une rue mesurée dans le jeu : sa longueur, à 1 % près
        var rue = plan.troncons.Where(t => t.voie.nom == "Avenue Franklin Roosevelt").OrderByDescending(t => { double l = 0; for (int i = 1; i < t.ligne.Count; i++) l += P2.Distance(t.ligne[i - 1], t.ligne[i]); return l; }).First(); double carte = 0, jeu = 0; for (int i = 1; i < rue.ligne.Count; i++) { P2 p = rue.ligne[i - 1], q = rue.ligne[i]; carte += P2.Distance(p, q); bool ok = Sol(new Vector3((float)p.x, 2f, (float)p.z), out var u) & Sol(new Vector3((float)q.x, 2f, (float)q.z), out var v); if (ok) jeu += Vector3.Distance(u.point, v.point); }
        b.Vrai("une rue a la bonne longueur, à 1 % près", Mathf.Abs((float)(jeu / carte - 1)) < 0.01f, $"{jeu:0.0} m dans le jeu, {carte:0.0} m sur la carte");
    }

    [Essai(G, 901)]
    public static async Awaitable GouletteMarcher(Banc b)
    {
        await Ouvrir(b); SceneGoulette.Trottoir("Avenue Franklin Roosevelt", new P2(0, 0), 1.0, out var p, out var sens); float yaw = sens.eulerAngles.y; await Poser(b, p, yaw);
        float bas = 0f, haut = 0f, y0 = b.Pos.y; Vector3 depart = b.Pos; b.Appuyer(Key.W); for (float t = 0f; t < 8f; t += Time.deltaTime) { await b.Image(); bas = Mathf.Min(bas, b.Pos.y - y0); haut = Mathf.Max(haut, b.Pos.y - y0); } b.ToutRelacher();
        float fait = Vector3.ProjectOnPlane(b.Pos - depart, Vector3.up).magnitude; b.Vrai("8 s de course sur le trottoir : il avance et reste sur le sol", fait > 15f && bas > -0.6f && haut < 0.6f, $"{fait:0.0} m, de {bas:0.00} à {haut:0.00} m");
        // Descendre du trottoir et y remonter, sans sauter
        await Poser(b, p, yaw); float trottoir = b.Pos.y; b.Vue.Orienter(yaw - 90f, 10f); b.Appuyer(Key.W); await b.Attendre(1.3f); float chaussee = b.Pos.y; b.Relacher(Key.W); await b.Attendre(0.5f); b.Vue.Orienter(yaw + 90f, 10f); b.Appuyer(Key.W); await b.Attendre(1.8f); b.ToutRelacher(); await b.Attendre(0.4f);
        b.Vrai("la chaussée est plus basse que le trottoir", trottoir - chaussee is > 0.04f and < 0.3f, $"{(trottoir - chaussee) * 100f:0} cm"); b.Vrai("il remonte sur le trottoir en marchant", Mathf.Abs(b.Pos.y - trottoir) < 0.1f, $"{(b.Pos.y - trottoir) * 100f:0} cm");
    }

    [Essai(G, 902)]
    public static async Awaitable GoulettePortes(Banc b)
    {
        await Ouvrir(b); var plan = VilleCalculee.Plan(); int vues = 0; var mal = new List<string>(); var rayon = b.Moteur.Corps.radius;
        foreach (var f in VilleCalculee.Ville().fiches.Where(f => GenerateurVille.DansLaZone(plan, f)))
        {
            if (!GenerateurVille.Porte(f, out Vector3 seuil, out Vector3 dehors)) continue; vues++; if (Vector3.Distance(seuil, OeilDuJoueur.Camera.transform.position) > 90f) { await b.Placer(seuil + dehors * 1.2f + Vector3.up * 0.4f); await Prete(b); }
            Vector3 p = seuil + dehors * (rayon + 0.25f); if (!Sol(p + Vector3.up * 0.4f, out var h)) { mal.Add(f.id + " sans sol"); continue; } if (Mathf.Abs(h.point.y - seuil.y) > 0.62f) mal.Add($"{f.id} marche de {h.point.y - seuil.y:0.00}"); else if (Physics.CheckCapsule(h.point + Vector3.up * (rayon + 0.08f), h.point + Vector3.up * 1.7f, rayon * 0.9f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) mal.Add(f.id + " bouchée");
        }
        b.Vrai("le personnage tient devant chaque porte de la zone", mal.Count <= vues / 50, $"{vues} portes, {mal.Count} à revoir : {string.Join(", ", mal.Take(8))}");
    }

    /// <summary>Chaque bloc sait ce qu'il est, et le registre dit la même chose que le jeu et que la carte.</summary>
    [Essai("GouletteLieux", 903)]
    public static async Awaitable GouletteCeQueCest(Banc b)
    {
        await Ouvrir(b); var plan = VilleCalculee.Plan(); var r = LieuxVille.Actif; b.Vrai("le registre des lieux est relié à la ville", r != null); if (r == null) return;
        b.Egal("un bloc dans le registre pour chaque bâtiment de la carte", r.blocs.Length, plan.batiments.Count); var sans = r.blocs.Where(x => !Usages.Existe(x.genre) || !Usages.Existe(x.forme)).ToList(); b.Vrai("chaque bloc dit ce qu'il est", sans.Count == 0, string.Join(", ", r.blocs.GroupBy(x => x.famille).OrderByDescending(g => g.Count()).Select(g => $"{Usages.Nom(g.Key)} {g.Count()}")));
        var corriges = new HashSet<long>(VilleCalculee.LireCorrections().Where(c => c.usage != "").Select(c => c.id)); var perdus = plan.lieux.Where(l => !l.ecarte && !corriges.Contains(l.batiment) && !r.lieux.Any(x => x.batiment == l.batiment && x.genre == l.genre && (l.batiment != 0 || Vector2.Distance(new Vector2(x.place.x, x.place.z), new Vector2((float)l.p.x, (float)l.p.z)) < 0.1f))).ToList();
        b.Vrai("aucun lieu de la carte n'est perdu", perdus.Count == 0, $"{plan.lieux.Count(l => !l.ecarte)} lieux, {perdus.Count} perdus {string.Join(" ", perdus.Take(4).Select(l => l.genre + " " + l.source))}");
        var reels = VilleCalculee.LireCommerces().Where(c => c.sur && !corriges.Contains(c.batiment) && plan.Batiment(c.batiment) != null).ToList(); var oublies = reels.Where(c => !r.lieux.Any(x => x.batiment == c.batiment && x.genre == c.genre)).ToList();
        b.Vrai("les vrais commerces sont dans leur bâtiment", reels.Count > 0 && oublies.Count == 0, $"{reels.Count} commerces sûrs, {oublies.Count} oubliés {string.Join(" ", oublies.Take(4).Select(c => c.genre + " " + c.batiment))}");
        // Dans le jeu : le bloc qu'on touche depuis le ciel est celui du registre
        int touches = 0; var faux = new List<string>(); foreach (var x in r.blocs) { var q = Batiment.De(x.id); if (q == null) continue; if (q.Genre != x.genre || q.Forme != x.forme || q.Origine != x.origine || q.Lieux.Count != x.lieux) faux.Add($"{x.id} {q.Genre} au lieu de {x.genre}"); P2 c = new P2(x.centre.x, x.centre.z); var carte = plan.Batiment(x.id); if (!Geo.Dedans(carte.contour, c) || carte.cours.Any(k => Geo.Dedans(k, c))) continue; touches++; if (!Physics.Raycast(new Vector3(x.centre.x, 120f, x.centre.z), Vector3.down, out var t, 130f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || !t.collider.TryGetComponent(out Batiment vu) || vu.Id != x.id) faux.Add(x.id + " pas trouvé depuis le ciel"); }
        b.Vrai("le bloc touché dans le jeu est celui du registre", touches > 100 && faux.Count == 0, $"{touches} blocs, {faux.Count} faux {string.Join(" ; ", faux.Take(4))}");
        // Comme le fera la carte du téléphone : où est la banque la plus proche ?
        foreach (var genre in new[] { "banque", "pharmacie", "café", "station-service", "gare", "plage" }) { bool ok = r.PlusProche(genre, b.Pos, out var l, true); b.Vrai($"« {genre} » : le plus proche est trouvé", ok && (l.batiment == 0 || r.Bloc(l.batiment, out _)), ok ? $"à {Vector3.Distance(b.Pos, l.place):0} m, {(l.adresse == "" ? "hors bâtiment" : l.adresse)}" : "aucun"); }
    }

    /// <summary>Le joueur part à 1,5 km et revient : sa voiture n'a pas bougé, même si le sol sous elle a été retiré entre-temps.</summary>
    [Essai("GouletteVoiture", 904)]
    public static async Awaitable GouletteVoitureLaissee(Banc b)
    {
        await Ouvrir(b); var auto = Object.FindObjectsByType<Rigidbody>(FindObjectsInactive.Exclude).Where(r => r.mass > 500f).OrderBy(r => (r.position - b.Pos).sqrMagnitude).FirstOrDefault(); b.Vrai("la voiture est là", auto != null); if (auto == null) return;
        SceneGoulette.Trottoir("Avenue Franklin Roosevelt", new P2(0, 0), 1.0, out var ici, out var s); await Poser(b, ici, s.eulerAngles.y); await b.Attendre(1.5f); Vector3 avant = auto.position; Quaternion sens = auto.rotation; b.Vrai("elle est posée sur la chaussée", Sol(avant + Vector3.up, out var h) && Mathf.Abs(avant.y - h.point.y) < 1.5f, $"{avant:0.0}");
        var a = AffichageVille.Active; var loin = a.Reglages.carres.Select(c => new Vector3(c.x * 100f + 50f, 0f, c.y * 100f + 50f)).Where(p => Vector3.Distance(p, avant) > 1300f).OrderBy(p => Vector3.Distance(p, avant)).First(); await b.Placer(new Vector3(loin.x, (float)VilleCalculee.Sol().Hauteur(new P2(loin.x, loin.z)) + 0.3f, loin.z)); await b.Attendre(6f); float chute = avant.y - auto.position.y; b.Note($"joueur à {Vector3.Distance(b.Pos, avant):0} m, voiture descendue de {chute:0.00} m");
        await Poser(b, ici, s.eulerAngles.y); await b.Attendre(1.5f); b.Vrai("au retour, la voiture n'a pas bougé", Vector3.Distance(auto.position, avant) < 0.15f && Quaternion.Angle(auto.rotation, sens) < 3f, $"{Vector3.Distance(auto.position, avant):0.00} m"); b.Vrai("elle n'est pas restée figée", !auto.isKinematic);
    }

    /// <summary>Après la pluie : les flaques sont dans les vrais creux des rues, autour du joueur.</summary>
    [Essai("GouletteFlaques", 905)]
    public static async Awaitable GouletteApresLaPluie(Banc b)
    {
        await Ouvrir(b); var a = AffichageVille.Active; long cases = 0; int carres = 0, lus = 0; foreach (var c in a.Reglages.carres) { var d = UnityEditor.AssetDatabase.LoadAssetAtPath<CarreVille>(VilleCalculee.Fiches + CarreVille.Nom(c) + ".carre"); if (d.creux.Length == 0) continue; int n = d.creux.Count(x => x >= 12); cases += n; if (n > 0) carres++; if (++lus % 60 == 0) await Resources.UnloadUnusedAssets(); } await Resources.UnloadUnusedAssets(); b.Note($"creux de 3 mm ou plus : {cases / 4} m² dans {carres} carrés sur {a.Reglages.carres.Length}");
        try
        {
            SceneGoulette.Trottoir("Avenue Franklin Roosevelt", new P2(0, 0), 1.0, out var ici, out var s); await Poser(b, ici, s.eulerAngles.y); EssaisCiel.Mettre(Ciel.Pluie, 14f, HeureJeu.Jour); await b.Attendre(0.6f); var carte = CarteFlaques.Toutes.FirstOrDefault(); b.Vrai("la carte des flaques suit le joueur", carte != null && carte.cases.x == 600); if (carte == null) return;
            // Le plus grand creux de la rue, à découvert
            SolMouille.D.plein = 40f; Vector3 ou = default; float mieux = 0f; for (int k = 0; k < carte.creux.Length; k++) { float mm = carte.creux[k]; if (mm <= mieux) continue; var p = carte.transform.position + new Vector3((k % 600 + 0.5f) * 0.5f, 0f, (k / 600 + 0.5f) * 0.5f); if (!Sol(p + Vector3.up * 2f, out var h) || !h.collider.TryGetComponent(out SolDeVille _)) continue; mieux = mm; ou = h.point; }
            b.Vrai("il y a des creux autour du joueur", mieux > 3f, $"{mieux:0} mm au plus, {carte.creux.Count(x => x >= 3f) / 4} m² de flaques à moins de 150 m"); if (mieux <= 0f) return;
            await Poser(b, ou + Vector3.right * 0.1f, 0f); await b.Attendre(0.6f); SolMouille.D.plein = 40f; b.Vrai("l'eau est bien là, à la bonne profondeur", CarteFlaques.Profondeur(ou) > 2f, $"{CarteFlaques.Profondeur(ou):0.0} mm"); await b.Attendre(1.5f); var cam = OeilDuJoueur.Camera; bool libre = b.Vue.enabled; b.Vue.enabled = false; var corps = b.Joueur.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToArray(); foreach (var r in corps) r.enabled = false;
            for (int i = 0; i < 6; i++) { SolMouille.D.plein = 40f; cam.transform.SetPositionAndRotation(ou + new Vector3(-7f, 2.2f, -5f), Quaternion.LookRotation(new Vector3(7f, -2.2f, 5f))); await b.Image(); } ImagesGoulette.Prendre(cam, "Logs/Ville/flaques.jpg"); foreach (var r in corps) r.enabled = true; b.Vue.enabled = libre;
        }
        finally { EssaisCiel.Rendre(); SolMouille.Secher(); JourEtNuit.Actif = true; }
    }

    /// <summary>La plus longue ligne droite de l'avenue, en voiture : aucun raccord du sol ne l'accroche.</summary>
    [Essai("GouletteRouler", 906)]
    public static async Awaitable GouletteEnVoiture(Banc b)
    {
        await Ouvrir(b); var plan = VilleCalculee.Plan(); var sol = VilleCalculee.Sol(); P2 p0 = default, p1 = default; double mieux = 0, large = 7; foreach (var t in plan.troncons.Where(t => t.voie.classe <= ClasseVoie.Importante && !t.voie.pont && t.chaussee >= 6 && t.ligne.All(plan.DansLaCommune))) for (int i = 0; i < t.ligne.Count; i++) for (int j = i + 1; j < t.ligne.Count; j++) { double l = P2.Distance(t.ligne[i], t.ligne[j]); if (l <= mieux) continue; bool droit = true; for (int k = i + 1; k < j; k++) droit &= Geo.Ecart(t.ligne[i], t.ligne[j], t.ligne[k]) < 0.5; if (droit) (p0, p1, mieux, large) = (t.ligne[i], t.ligne[j], l, t.chaussee); }
        P2 u = (p1 - p0).Unite, d = p0 + u * 8 + u.Droite * (large * 0.25); float yaw = Mathf.Atan2((float)u.x, (float)u.z) * Mathf.Rad2Deg; Vector3 V(P2 p) => new Vector3((float)p.x, (float)sol.Hauteur(p), (float)p.z); await Poser(b, V(d + u.Droite * 2.5), yaw); var h = await EssaisVoiture.Auto(b, V(d) + Vector3.up * 0.1f, yaw); b.Joueur.GetComponent<PlayerVehicleInteraction>().MonterToutDeSuite(h.GetComponent<EnterableVehicle>()); await b.Image(20); var corps = h.GetComponent<Rigidbody>(); var auto = h.GetComponent<CarController>();
        float pointe = 0f, bond = 0f, perte = 0f, avant = 0f, ecart = 0f; float fin = (float)mieux - 60f; b.Appuyer(Key.W); float fait = 0f; bool aGauche = false, aDroite = false;
        // La rue est bombée : comme tout conducteur, on tient sa voie
        for (float t = 0f; t < 14f && fait < fin; t += Time.fixedDeltaTime) { await Awaitable.FixedUpdateAsync(); Vector3 r = corps.position - V(d); fait = (float)(r.x * u.x + r.z * u.z); float cote = (float)(r.x * u.Droite.x + r.z * u.Droite.z), vers = cote + 1.2f * Vector3.Dot(corps.linearVelocity, new Vector3((float)u.Droite.x, 0f, (float)u.Droite.z)); ecart = Mathf.Max(ecart, Mathf.Abs(cote)); bool g = vers > 0.5f, dr = vers < -0.5f; if (g != aGauche) { if (g) b.Appuyer(Key.A); else b.Relacher(Key.A); aGauche = g; } if (dr != aDroite) { if (dr) b.Appuyer(Key.D); else b.Relacher(Key.D); aDroite = dr; } float v = auto.SpeedKmh; pointe = Mathf.Max(pointe, v); if (t > 1f) { perte = Mathf.Max(perte, avant - v); bond = Mathf.Max(bond, Mathf.Abs(corps.linearVelocity.y)); } avant = v; } b.ToutRelacher();
        b.Vrai("la voiture roule dans la ville sans rien accrocher", pointe > 45f && perte < 4f && bond < 0.8f && ecart < 2.5f, $"ligne droite de {mieux:0} m, {fait:0} m faits, pointe {pointe:0} km/h, plus gros à-coup {perte:0.0} km/h, plus gros bond {bond:0.00} m/s, dérive {ecart:0.0} m"); b.Joueur.GetComponent<PlayerVehicleInteraction>().DescendreToutDeSuite(V(d + u.Droite * 3)); Object.Destroy(h.gameObject); await b.Image(3);
    }

    /// <summary>Chaque rue a son nom dans les deux langues, et ce que les documents disent des rues se retrouve sous les pieds : largeurs, nids-de-poule.</summary>
    [Essai("GouletteRues", 907)]
    public static async Awaitable GouletteNomsDesRues(Banc b)
    {
        await Ouvrir(b); var plan = VilleCalculee.Plan(); var sol = VilleCalculee.Sol(); var r = LieuxVille.Actif; var muettes = plan.voies.Where(v => v.RueOuDesservie == "").ToList(); b.Vrai("chaque voie de la carte a un nom, ou dit quelle rue elle dessert", muettes.Count == 0 && plan.rues.fautes.Count == 0, $"{plan.voies.Count} voies, {muettes.Count} sans nom {string.Join(" ", muettes.Take(5).Select(v => v.id))} {string.Join(" ; ", plan.rues.fautes.Take(3))}");
        var sans = r.rues.Where(x => x.nom == "" || !RuesConnues.Arabe(x.nomArabe)).ToList(); var doubles = r.rues.GroupBy(x => x.nomArabe).Where(g => g.Select(x => x.nom.Substring(x.nom.IndexOf(' ') + 1)).Distinct().Count() > 1).ToList(); b.Vrai("chaque rue a son nom en français et en arabe", r.rues.Length > 150 && sans.Count == 0 && doubles.Count == 0 && r.rues.Select(x => x.nom).Distinct().Count() == r.rues.Length, $"{r.rues.Length} rues, {r.rues.Count(x => x.origine == OrigineNom.Invente)} noms inventés, {sans.Count} incomplètes, {doubles.Count} en double {string.Join(" ; ", doubles.Take(3).Select(g => string.Join(" = ", g.Select(x => x.nom))))}");
        int justes = 0, coins = 0; foreach (var c in r.coins) { coins++; if (r.RueEn(c.place + new Vector3(c.vers.x, 0f, c.vers.y) * 2f, out var x, 6f) && x.nom == r.rues[c.rue].nom) justes++; } b.Vrai("à chaque coin, le jeu retrouve la bonne rue", coins > 300 && justes >= coins * 0.97f, $"{justes} sur {coins}");
        // Les largeurs du document, mesurées dans le jeu d'une bordure à l'autre
        foreach (var m in plan.rues.mesures.Values.Where(m => m.chaussee > 0 && m.trottoir > 0))
        {
            var t = plan.troncons.Where(x => x.voie.mesure == m && !x.voie.pont && x.ligne.All(plan.DansLaCommune)).OrderByDescending(x => x.Longueur).First(); (P2 c, P2 u) A(double s) { for (int i = 1; i < t.ligne.Count; i++) { double l = P2.Distance(t.ligne[i - 1], t.ligne[i]); if (s <= l || i == t.ligne.Count - 1) { P2 w = (t.ligne[i] - t.ligne[i - 1]).Unite; return (t.ligne[i - 1] + w * s, w); } s -= l; } return (t.ligne[0], default); } var (c, _) = A(t.Longueur * 0.5);
            await b.Placer(new Vector3((float)c.x, (float)sol.Hauteur(c) + 0.3f, (float)c.z)); await Prete(b); var larges = new List<float>(); for (double s = Math.Max(4, t.Longueur * 0.5 - 60); s < Math.Min(t.Longueur - 4, t.Longueur * 0.5 + 60); s += 4) { var (o, u) = A(s); float large = 0f; bool vu = true; foreach (int cote in new[] { -1, 1 }) { float y = float.NaN; bool bord = false; for (float d = 0f; d < 8f; d += 0.04f) { P2 p = o + u.Droite * (cote * d); if (!Sol(new Vector3((float)p.x, (float)sol.Hauteur(p), (float)p.z), out var h)) break; if (h.point.y - y > 0.045f) { large += d; bord = true; break; } y = h.point.y; } vu &= bord; } if (vu) larges.Add(large); }
            larges.Sort(); float dit = (float)m.chaussee, fait = larges.Count == 0 ? 0f : larges[larges.Count / 2]; b.Vrai($"{m.rue} : {dit:0.0} m entre les bordures", Mathf.Abs(fait - dit) < 0.25f, $"{fait:0.00} m mesurés, en {larges.Count} endroits ; morceau de {t.Longueur:0} m, voulu {t.chaussee:0.0}");
        }
        // Un nid-de-poule par rue abîmée : un vrai creux dans le sol
        foreach (var g in sol.trous.GroupBy(x => x.rue))
        {
            var x = g.First(); await b.Placer(new Vector3((float)x.c.x, (float)sol.Hauteur(x.c) + 0.3f, (float)x.c.z)); await Prete(b); await b.Placer(b.Pos + Vector3.right * 3f); await b.Image(2); float Y(P2 p) => Sol(new Vector3((float)p.x, (float)sol.Hauteur(p), (float)p.z), out var h) ? h.point.y : float.NaN; float autour = 0f; for (int k = 0; k < 8; k++) autour += Y(x.c + new P2(System.Math.Cos(k * 0.785), System.Math.Sin(k * 0.785)) * (x.r * 1.38)) / 8f; float creux = autour - Y(x.c);
            b.Vrai($"{x.rue} : le nid-de-poule est creusé", creux > x.fond * 0.6f && creux < 0.09f, $"{creux * 100f:0.0} cm pour {x.fond * 100:0.0} voulus, {g.Count()} dans la rue");
        }
    }

    /// <summary>Une roue passe dans un nid-de-poule : la voiture le sent, sans être jetée ni accrochée.</summary>
    [Essai("GouletteRues", 908)]
    public static async Awaitable GouletteNidDePoule(Banc b)
    {
        await Ouvrir(b); var plan = VilleCalculee.Plan(); var sol = VilleCalculee.Sol(); SolVille.Trou trou = null; P2 u = default; double mieux = 0;
        foreach (var x in sol.trous) foreach (var t in plan.troncons.Where(t => t.voie.nom == x.rue && t.chaussee >= 5.5)) for (int i = 0; i < t.ligne.Count; i++) for (int j = i + 1; j < t.ligne.Count; j++) { P2 a = t.ligne[i], c = t.ligne[j], v = (c - a).Unite; if (P2.Distance(a, c) < 47 || Geo.Ecart(a, c, x.c) > t.chaussee * 0.5) continue; bool droit = true; for (int k = i + 1; k < j; k++) droit &= Geo.Ecart(a, c, t.ligne[k]) < 0.5; if (!droit) continue; foreach (var (de, w) in new[] { (a, v), (c, v * -1) }) { double avant = (x.c - de).x * w.x + (x.c - de).z * w.z, apres = P2.Distance(a, c) - avant; if (Math.Min(avant, 70) + Math.Min(apres, 25) > mieux && avant > 35 && apres > 12) (trou, u, mieux) = (x, w, Math.Min(avant, 70) + Math.Min(apres, 25)); } }
        b.Vrai("une ligne droite mène à un nid-de-poule", trou != null); if (trou == null) return; P2 vise = trou.c - u.Droite * 0.75, d = vise - u * 34; float yaw = Mathf.Atan2((float)u.x, (float)u.z) * Mathf.Rad2Deg; Vector3 V(P2 p) => new Vector3((float)p.x, (float)sol.Hauteur(p), (float)p.z); await Poser(b, V(d + u.Droite * 2.5), yaw); var h = await EssaisVoiture.Auto(b, V(d) + Vector3.up * 0.1f, yaw);
        try
        {
            b.Joueur.GetComponent<PlayerVehicleInteraction>().MonterToutDeSuite(h.GetComponent<EnterableVehicle>()); await b.Image(20); var corps = h.GetComponent<Rigidbody>(); var auto = h.GetComponent<CarController>(); var roues = h.GetComponentsInChildren<WheelCollider>(); float fait = 0f, pres = 9f, perte = 0f, bond = 0f, avant = 0f, vitesse = 0f, penche = 0f, bas = 0f; bool aGauche = false, aDroite = false; b.Appuyer(Key.W);
            for (float t = 0f; t < 9f && fait < 42f; t += Time.fixedDeltaTime) { await Awaitable.FixedUpdateAsync(); Vector3 q = corps.position - V(d); fait = (float)(q.x * u.x + q.z * u.z); float cote = (float)(q.x * u.Droite.x + q.z * u.Droite.z), vers = cote + 1.2f * Vector3.Dot(corps.linearVelocity, new Vector3((float)u.Droite.x, 0f, (float)u.Droite.z)); bool g = vers > 0.15f, dr = vers < -0.15f; if (g != aGauche) { if (g) b.Appuyer(Key.A); else b.Relacher(Key.A); aGauche = g; } if (dr != aDroite) { if (dr) b.Appuyer(Key.D); else b.Relacher(Key.D); aDroite = dr; } float v = auto.SpeedKmh; if (fait > 27f) { perte = Mathf.Max(perte, avant - v); bond = Mathf.Max(bond, Mathf.Abs(corps.linearVelocity.y)); penche = Mathf.Max(penche, Vector3.Angle(corps.transform.up, Vector3.up)); foreach (var w in roues) if (w.GetGroundHit(out var s)) { float e = Vector2.Distance(new Vector2(s.point.x, s.point.z), new Vector2((float)trou.c.x, (float)trou.c.z)); if (e < pres) { pres = e; vitesse = v; bas = s.point.y - (float)sol.Hauteur(trou.c); } } } avant = v; } b.ToutRelacher();
            b.Vrai("une roue passe dans le trou", pres < trou.r, $"{trou.rue}, à {pres:0.00} m du milieu, trou de {trou.r:0.00} m de rayon, {vitesse:0} km/h, roue à {bas * 100f:0.0} cm du fond"); b.Vrai("la voiture le franchit sans être jetée ni accrochée", fait >= 42f && perte < 5f && bond < 1.2f && penche < 12f, $"{fait:0} m faits, à-coup {perte:0.0} km/h, bond {bond:0.00} m/s, penchée de {penche:0.0}° au plus");
        }
        finally { b.ToutRelacher(); b.Joueur.GetComponent<PlayerVehicleInteraction>().DescendreToutDeSuite(V(d + u.Droite * 3)); Object.Destroy(h.gameObject); }
        await b.Image(3);
    }

    /// <summary>Les plaques de rue : une au moins par rue, le bon nom écrit dessus, posées contre un vrai mur ou sur un poteau hors de la chaussée, et lisibles.</summary>
    [Essai("GoulettePanneaux", 909)]
    public static async Awaitable GoulettePlaques(Banc b)
    {
        await Ouvrir(b); var r = LieuxVille.Actif; var v = PanneauxVille.Actif; b.Vrai("les plaques sont dans la ville", v != null && r.panneaux.Length > 200, $"{r.panneaux.Length} plaques, {r.panneaux.Count(p => p.support == SupportPanneau.Mur)} sur des murs, {r.panneaux.Count(p => p.support == SupportPanneau.Poteau)} poteaux"); if (v == null) return;
        var plan = VilleCalculee.Plan(); double Dedans(string nom) => plan.voies.Where(x => x.nom == nom).Sum(x => { double l = 0; for (int k = 1; k < x.ligne.Count; k++) if (plan.DansLaCommune(x.ligne[k - 1]) && plan.DansLaCommune(x.ligne[k])) l += P2.Distance(x.ligne[k - 1], x.ligne[k]); return l; }); // une rue qui sort tout de suite de la ville n'en a pas besoin
        var sans = Enumerable.Range(0, r.rues.Length).Except(r.panneaux.Select(p => p.rue)).Select(k => r.rues[k].nom).Where(n => Dedans(n) > 10).ToList(); b.Vrai("chaque rue a au moins une plaque", sans.Count == 0, $"{r.rues.Length} rues, sans plaque : {string.Join(", ", sans)}");
        var loin = r.panneaux.Where(p => !r.rues[p.rue].traits.Any(t => { for (int k = 1; k < t.points.Length; k++) { Vector2 a = t.points[k - 1], d = t.points[k] - a, q = new Vector2(p.place.x, p.place.z); if ((a + d * Mathf.Clamp01(Vector2.Dot(q - a, d) / Mathf.Max(1e-4f, d.sqrMagnitude)) - q).magnitude < 22f) return true; } return false; })).ToList(); b.Vrai("chaque plaque est au bord de sa rue", loin.Count == 0, $"{loin.Count} trop loin {string.Join(" ; ", loin.Take(3).Select(p => r.rues[p.rue].nom))}");
        // Dans le jeu, à cinq endroits de la ville : le mur est bien derrière, la vue est libre devant, le poteau est hors de la chaussée
        int murs = 0, poteaux = 0, vues = 0; var mal = new List<string>(); var faites = new HashSet<int>();
        int poteau = Enumerable.Range(0, r.panneaux.Length).Where(i => r.panneaux[i].support != SupportPanneau.Mur).OrderByDescending(i => r.panneaux.Count(q => q.support != SupportPanneau.Mur && Vector3.Distance(q.place, r.panneaux[i].place) < 50f)).First();
        foreach (var nom in new[] { "Rue Abderrahman Mami", "Rue du Bahreïn", "Rue Mohamed Ali", "Avenue des Croisières", "" })
        {
            int premier = nom == "" ? poteau : System.Array.FindIndex(r.panneaux, p => r.rues[p.rue].nom == nom); if (premier < 0) { mal.Add("pas de plaque " + nom); continue; } var ici = r.panneaux[premier]; Vector3 devant = Quaternion.Euler(0f, ici.angle, 0f) * Vector3.forward; await b.Placer(new Vector3(ici.place.x, (float)VilleCalculee.Sol().Hauteur(new P2(ici.place.x + devant.x, ici.place.z + devant.z)) + 0.3f, ici.place.z) + devant); await Prete(b); await b.Attendre(0.5f);
            for (int i = 0; i < r.panneaux.Length; i++)
            {
                var p = r.panneaux[i]; if (Vector3.Distance(p.place, b.Pos) > 70f || !faites.Add(i)) continue; var o = v.Posee(i); string qui = r.rues[p.rue].nom + $" ({p.place.x:0}, {p.place.z:0})"; if (o == null || !o.gameObject.activeInHierarchy || o.Rue != p.rue || o.Noms.Any(n => n.sharedMesh == null || n.sharedMesh.name != "Nom de rue " + p.rue)) { mal.Add("pas affichée ou mauvais nom : " + qui); continue; } vues++; Vector3 face = Quaternion.Euler(0f, p.angle, 0f) * Vector3.forward;
                if (p.support == SupportPanneau.Mur) { murs++; if (!Physics.Raycast(p.place + face * 0.6f, -face, out var h, 0.75f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || !h.collider.TryGetComponent(out Batiment _)) mal.Add("pas de mur derrière : " + qui); if (Physics.Raycast(p.place + face * 0.05f, face, 1.5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) mal.Add("bouchée : " + qui); }
                else { poteaux++; Vector3 pied = p.place + (p.support == SupportPanneau.PoteauPartage ? Vector3.up * 0.36f : Vector3.zero); if (Physics.RaycastAll(pied + Vector3.up * 1f, Vector3.down, 3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore).Any(h => h.collider.TryGetComponent(out SolDeVille s) && s.genre == nameof(SolVille.Genre.Route))) mal.Add("poteau sur la chaussée : " + qui); if (!Sol(pied + face * 0.3f, out var bas) || Mathf.Abs(bas.point.y - pied.y) > 0.25f) mal.Add($"poteau en l'air ou enterré : {qui} {bas.point.y - pied.y:0.00}"); }
            }
        }
        b.Vrai("les plaques sont bien posées", vues > 20 && murs > 5 && poteaux > 3 && mal.Count == 0, $"{vues} vues de près, {murs} murs, {poteaux} poteaux, {mal.Count} mal posées : {string.Join(" ; ", mal.Take(6))}");
        await b.Placer(b.Pos + new Vector3(0f, 0.5f, -400f)); await b.Attendre(0.6f); b.Vrai("loin du joueur, elles sont rangées", v.Affichees < 80, $"{v.Affichees} affichées");
    }

    /// <summary>Les îlots complétés par les données satellite : chaque bâtiment est là, à la bonne hauteur, hors des rues. Et les cours se voient de l'intérieur.</summary>
    [Essai("GouletteIlots", 934)]
    public static async Awaitable GouletteIlotsCompletes(Banc b)
    {
        await Ouvrir(b); var plan = VilleCalculee.Plan(); var sol = VilleCalculee.Sol(); var r = LieuxVille.Actif; var fiches = VilleCalculee.Sauvees(); var ici = plan.batiments.Where(x => plan.complements.Dans(x.Centre)).ToList(); var valides = plan.complements.Valides.ToList();
        b.Vrai("des zones sont validées", plan.complements.zones.Count > 0 && plan.complements.fautes.Count == 0, $"{plan.complements.zones.Count} zones, {ici.Count} bâtiments, {string.Join(" ; ", plan.complements.fautes)}");
        var absents = valides.Where(m => plan.Batiment(m.id) == null || r.blocs.All(x => x.id != m.id)).Select(m => m.id).ToList(); var ecartes = absents.Where(id => plan.rapport.Contains($"bâtiment {id} : surtout sur une rue, laissé de côté")).ToList(); absents = absents.Except(ecartes).ToList(); b.Vrai("chaque bâtiment manquant est dans la ville", absents.Count == 0 && ecartes.Count <= valides.Count / 100, $"{valides.Count} à ajouter, absents : {string.Join(", ", absents)}, écartés car surtout sur une rue : {string.Join(", ", ecartes)}");
        var faux = ici.Where(x => plan.complements.Niveaux(x.id, x.Centre) is int n && n > 0 && fiches[x.id].hauteurSource == "satellite" && r.blocs.First(y => y.id == x.id).niveaux != n).Select(x => x.id).ToList(); int mesures = ici.Count(x => fiches[x.id].hauteurSource == "satellite"); b.Vrai("les hauteurs mesurées sont appliquées", faux.Count == 0 && mesures > 0, $"{mesures} mesurées sur {ici.Count}, fausses : {string.Join(", ", faux)}");
        var rue = ici.Where(x => x.source != "" && plan.troncons.Any(t => !t.voie.pont && x.contour.Any(p => Geo.ALigne(t.ligne, p) < t.chaussee * 0.5 - 0.05))).Select(x => x.id).ToList(); b.Vrai("aucun bâtiment ajouté ne mord sur une chaussée", rue.Count == 0, string.Join(", ", rue));
        // Dans le jeu : un rayon tombe sur chaque toit, à la hauteur de la fiche
        int vus = 0; var mal = new List<string>(); foreach (var z in ici.GroupBy(x => (System.Math.Floor(x.Centre.x / 300), System.Math.Floor(x.Centre.z / 300))).OrderBy(z => z.Key.Item1).ThenBy(z => z.Key.Item1 % 2 == 0 ? z.Key.Item2 : -z.Key.Item2))
        {
            P2 c = Geo.Centre(z.OrderBy(x => P2.Distance(x.Centre, new P2(z.Key.Item1 * 300 + 150, z.Key.Item2 * 300 + 150))).First().contour); await b.Placer(new Vector3((float)c.x, (float)sol.Hauteur(c) + 25f, (float)c.z)); await Prete(b);
            foreach (var x in z) { var f = fiches[x.id]; P2 q = x.contour.SelectMany(p => new[] { 0.15, 0.3, 0.5 }.Select(k => p + (x.Centre - p) * k)).Append(x.Centre).First(p => Geo.Dedans(x.contour, p) && Geo.AuContour(x.contour, p) > 0.2 && !x.cours.Any(k => Geo.Dedans(k, p))); float toit = (float)(sol.Seuil(f) + f.Haut); if (!Physics.RaycastAll(new Vector3((float)q.x, 60f, (float)q.z), Vector3.down, 80f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore).Any(h => h.collider.TryGetComponent(out Batiment t) && t.Id == x.id && Mathf.Abs(h.point.y - toit) < 0.4f)) mal.Add(x.id.ToString()); else vus++; }
        }
        b.Vrai("chaque toit est à sa place dans le jeu", mal.Count == 0 && vus == ici.Count, $"{vus} toits sur {ici.Count}, ratés : {string.Join(", ", mal.Take(8))}");
        int murs = 0, percees = 0; foreach (var x in plan.batiments.Where(x => x.cours.Count > 0 && x.cours.Any(k => Geo.Aire(k) > 100)))
        {
            foreach (var k in x.cours.Where(k => Geo.Aire(k) > 100)) { P2 c = Geo.Centre(k); if (!Geo.Dedans(k, c) || sol.GenreEn(c) == null) continue; var p = new Vector3((float)c.x, (float)sol.Hauteur(c) + 1.6f, (float)c.z); await b.Placer(p); await Prete(b); for (int a = 0; a < 16; a++) if (Physics.RaycastAll(p, Quaternion.Euler(0f, a * 22.5f, 0f) * Vector3.forward, 90f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore).Any(h => h.collider.TryGetComponent(out Batiment t) && t.Id == x.id)) murs++; else percees++; }
        }
        b.Vrai("les murs des cours sont pleins, vus de la cour", murs > 40 && percees == 0, $"{murs} regards arrêtés, {percees} qui traversent");
    }

    [Essai(Gm, 910)]
    public static async Awaitable GouletteEau(Banc b)
    {
        await Ouvrir(b); var n = b.Joueur.GetComponent<Nage>(); var h = Object.FindAnyObjectByType<Horizon>(); b.Vrai("la mer, l'horizon et les échelles sont là", h != null && h.Alentours != null && h.Alentours.echelles.Length > 50, h?.Alentours == null ? "rien" : h.Alentours.echelles.Length + " échelles");
        // Au bas de quelques échelles : on nage, puis on ressort par l'échelle
        var toutes = h.GetComponentsInChildren<Echelle>().OrderBy(e => e.transform.position.sqrMagnitude).ToArray(); int nages = 0, sorties = 0; var details = new List<string>();
        for (int k = 0; k < 5; k++)
        {
            var e = toutes[k * 3]; Vector3 large = e.transform.position + e.transform.forward * 2.5f; b.Joueur.GetComponent<Apnee>().Remettre(); await b.Placer(new Vector3(large.x, -1.45f, large.z), e.transform.eulerAngles.y + 180f); await Prete(b); if (await b.Jusqua(() => n.Phase == PhaseNage.Surface, 5f) >= 0f) nages++; // -1 : temps dépassé
             else { details.Add($"{e.transform.position:0} pas de nage, y {b.Pos.y:0.0} phase {n.Phase}"); continue; }
            await b.Attendre(0.5f); b.Vue.Orienter(e.transform.eulerAngles.y + 180f, 0f); b.Appuyer(Key.W); await b.Jusqua(() => Vector3.ProjectOnPlane(b.Pos - e.transform.position, Vector3.up).magnitude < 0.9f, 4f); b.Relacher(Key.W); await b.Taper(Key.Space); var monte = b.Joueur.GetComponent<MonterEchelle>(); bool prise = await b.Jusqua(() => monte.EnCours, 1.5f) >= 0f; b.Appuyer(Key.W); float t = prise ? await b.Jusqua(() => !monte.EnCours && b.Moteur.AuSol && b.Pos.y > e.Haut - 0.35f, 14f) : -1f; b.ToutRelacher(); b.Note($"échelle {k} en {e.transform.position:0}, haute de {e.hauteur:0.0} : prise {prise}, {t:0.0} s, y {b.Pos.y:0.0}, phase {n.Phase}"); if (t >= 0f) sorties++; else details.Add($"{e.transform.position:0} ne ressort pas, y {b.Pos.y:0.0} phase {n.Phase}"); await b.Attendre(0.8f);
        }
        b.Egal("on nage au pied des quais", nages, 5); b.Vrai("on ressort par les échelles", sorties == 5, $"{sorties} sur 5 {string.Join(" ; ", details)}");
    }

    [Essai(Gm, 911)]
    public static async Awaitable GouletteNuage(Banc b)
    {
        await Ouvrir(b); Climat.Imposer(HeureJeu.Jour, Ciel.GrandSoleil); Climat.Imposer(HeureJeu.Jour + 1, Ciel.Pluie, 14f, 3f); HeureJeu.Regler(HeureJeu.Jour, 12f); double t = HeureJeu.Total, pluie = -1; for (double h = 0; h < 48; h += 0.25) if (Meteo.A(t + h).pluie > 0.1f) { pluie = t + h; break; }
        b.Vrai("la pluie est prévue demain vers 14 h", pluie > t + 20 && pluie < t + 30, $"dans {pluie - t:0.0} h"); b.Egal("cinq heures avant la pluie, le nuage est sur la montagne", Horizon.Avant(pluie - 5), 1f, 0.01f); b.Egal("huit heures avant, il n'y est pas", Horizon.Avant(pluie - 8), 0f, 0.01f);
        await b.Image(1);
    }

    /// <summary>À 130 km/h dans l'avenue : aucun bâtiment ne doit manquer près de la voiture.</summary>
    [Essai(Gv, 920)]
    public static async Awaitable GouletteA130(Banc b)
    {
        await Ouvrir(b); var a = AffichageVille.Active; var plan = VilleCalculee.Plan(); var lignes = plan.troncons.Where(t => t.voie.nom == "Avenue Franklin Roosevelt").Select(t => t.ligne).OrderBy(l => l[0].z).ToList(); P2 bas = lignes.SelectMany(l => l).OrderBy(p => p.z).First(), haut = lignes.SelectMany(l => l).OrderBy(p => p.z).Last();
        await b.Placer(new Vector3((float)bas.x, 1f, (float)bas.z)); await Prete(b); var vue = b.Vue; bool libre = vue.enabled; vue.enabled = false; var oeil = vue.transform; Vector3 p0 = new Vector3((float)bas.x, 1.4f, (float)bas.z), p1 = new Vector3((float)haut.x, 1.4f, (float)haut.z); float total = Vector3.Distance(p0, p1), pire = 0f, somme = 0f; int images = 0, vides = 0, lentes = 0; Time.captureDeltaTime = 0f; string pourquoi = ""; string[] noms = { "Ville.Carres", "Ville.Arriver", "Ville.Niveaux", "Ville.Poser", "Ville.Heurter" }; string[] moteur = { "GC.Collect", "Shader.CreateGPUProgram", "Gfx.WaitForPresentOnGfxThread", "RenderLoop.Draw", "Physics.Simulate", "Loading.AwakeFromLoad", "AssetDatabase.LoadAssetAtPath", "Mesh.CreateMesh", "PlayerLoop", "Render Thread", "Main Thread" }; var autres = moteur.Select(x => new ProfilerRecorder(x, 1, ProfilerRecorderOptions.Default | ProfilerRecorderOptions.SumAllSamplesInFrame)).ToArray(); foreach (var x in autres) if (x.Valid) x.Start(); var lourdes = new List<(float dt, string t)>(); var mesures = noms.Select(x => ProfilerRecorder.StartNew(ProfilerCategory.Scripts, x, 1)).ToArray(); var maxi = new float[noms.Length];
        var carres = new HashSet<Vector2Int>(a.Reglages.carres); var montre = new System.Diagnostics.Stopwatch(); for (float d = 0f; d < total;) { montre.Restart(); oeil.SetPositionAndRotation(Vector3.Lerp(p0, p1, d / total), Quaternion.LookRotation(p1 - p0)); await b.Image(); float dt = (float)montre.Elapsed.TotalSeconds; d += 130f / 3.6f * Mathf.Min(dt, 0.1f); somme += dt; images++; if (dt > 0.034f) { lentes++; lourdes.Add((dt, $"{dt * 1000f:0} ms à {d:0} m : " + string.Join(", ", moteur.Select((x, i) => (x, v: autres[i].Valid ? autres[i].LastValue * 1e-6f : -1f)).Where(x => x.v > 1.5f).Select(x => $"{x.x} {x.v:0}")))); } var ms = mesures.Select(x => x.LastValue * 1e-6f).ToArray(); for (int i = 0; i < ms.Length; i++) maxi[i] = Mathf.Max(maxi[i], ms[i]); if (dt > pire) { pire = dt; pourquoi = $"à {d:0} m, " + string.Join(", ", noms.Select((x, i) => $"{x.Substring(6)} {ms[i]:0.0}")); } if (!a.PresDe(oeil.position, 120f)) vides++; }
        vue.enabled = libre; b.Vrai("à 130 km/h, tout est en place à moins de 120 m", vides == 0, $"{vides} images sur {images} ; {total:0} m ; moyenne {somme / images * 1000f:0.0} ms, pire {pire * 1000f:0} ms, {lentes} images de plus de 34 ms"); b.Note($"image la plus lente {pourquoi}"); b.Note("au plus, en ms : " + string.Join(", ", noms.Select((x, i) => $"{x.Substring(6)} {maxi[i]:0.0}"))); foreach (var x in mesures.Concat(autres)) x.Dispose(); foreach (var x in lourdes.OrderByDescending(x => x.dt).Take(6)) b.Note(x.t);
    }

    /// <summary>Ce que coûte la ville, à l'arrêt : le processeur, la carte graphique, et ce que chaque partie y prend.</summary>
    [Essai("GouletteCout", 921)]
    public static async Awaitable GouletteCoutArret(Banc b)
    {
        await Ouvrir(b); var a = AffichageVille.Active; var h = Object.FindAnyObjectByType<Horizon>(); float pireVue = 0f; string laquelle = ""; int cadence = Application.targetFrameRate, vsync = QualitySettings.vSyncCount; QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1;
        async Awaitable<(float total, float proc, float rendu, float carte)> Mesurer(float s = 1.6f) { var t = new FrameTiming[1]; for (int i = 0; i < 12; i++) await b.Image(); double p = 0, r = 0, g = 0; int n = 0, k = 0; float d0 = Time.realtimeSinceStartup; while (Time.realtimeSinceStartup - d0 < s) { await b.Image(); k++; FrameTimingManager.CaptureFrameTimings(); if (FrameTimingManager.GetLatestTimings(1, t) == 0) continue; p += t[0].cpuMainThreadFrameTime; r += t[0].cpuRenderThreadFrameTime; g += t[0].gpuFrameTime; n++; } n = Mathf.Max(1, n); return ((Time.realtimeSinceStartup - d0) / k * 1000f, (float)(p / n), (float)(r / n), (float)(g / n)); }
        using var tri = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count"); using var appels = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
        string Dire((float total, float proc, float rendu, float carte) m) => $"{m.total:0.0} ms (processeur {m.proc:0.0}, envoi {m.rendu:0.0}, carte graphique {m.carte:0.0})";
        try
        {
            foreach (var (nom, rue, x, z, tourne) in new[] { ("avenue vers le nord", "Avenue Franklin Roosevelt", 0.0, 20.0, 0f), ("avenue vers le sud", "Avenue Franklin Roosevelt", 0.0, 20.0, 180f), ("façades de près", "Avenue Franklin Roosevelt", 60.0, 90.0, -70f), ("bitume en écailles et nids-de-poule", "Rue du Bahreïn", 133.0, 687.0, -20f) })
            {
                SceneGoulette.Trottoir(rue, new P2(x, z), 1.0, out var p, out var s); await Poser(b, p, s.eulerAngles.y + tourne); b.Vue.Orienter(s.eulerAngles.y + tourne, rue == "Rue du Bahreïn" ? 25f : 0f); await b.Attendre(0.5f); var m = await Mesurer(); b.Note($"{nom} : {Dire(m)}, {tri.LastValue / 1000} 000 triangles, {appels.LastValue} appels"); if (m.total > pireVue) { pireVue = m.total; laquelle = nom; }
            }
            async Awaitable Sans(string quoi, System.Action<bool> regler) { regler(false); try { b.Note($"sans {quoi} : {Dire(await Mesurer())}"); } finally { regler(true); } }
            await Sans("la ville", v => { foreach (var r in a.GetComponentsInChildren<MeshRenderer>(true)) r.forceRenderingOff = !v; }); var rendus = a.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.enabled).ToArray(); var ombres = rendus.Select(r => r.shadowCastingMode).ToArray(); await Sans("ombres des bâtiments", v => { for (int i = 0; i < rendus.Length; i++) if (rendus[i] != null) rendus[i].shadowCastingMode = v ? ombres[i] : UnityEngine.Rendering.ShadowCastingMode.Off; });
            await Sans("plaques de rue", v => { foreach (var r in PanneauxVille.Actif.GetComponentsInChildren<MeshRenderer>(true)) r.forceRenderingOff = !v; });
            await Sans("triangles fins (niveau le plus léger partout)", v => { foreach (var r in rendus) if (r != null) r.forceMeshLod = (short)(v ? -1 : 2); }); var urp = (UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset)UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline; float echelle = urp.renderScale; await Sans("trois pixels sur quatre", v => urp.renderScale = v ? echelle : 0.5f);
            await Sans("pièces ni vitres (murs seuls)", v => { foreach (var r in rendus) if (r != null && r.GetComponent<MeshFilter>().sharedMesh is Mesh q && q.lodCount > 1) r.forceRenderingOff = !v; });
            var parModele = rendus.Where(r => r != null && r.isVisible && r.GetComponent<MeshFilter>().sharedMesh != null).GroupBy(r => r.GetComponent<MeshFilter>().sharedMesh).Select(g => (nom: g.Key.name, n: g.Count(), tri: g.Count() * (long)(g.Key.lodCount > 1 ? g.Key.GetLod(0, 0).indexCount : g.Key.GetIndexCount(0)) / 3)).OrderByDescending(x => x.tri).ToList(); b.Note($"{parModele.Sum(x => x.tri) / 1000} 000 triangles au plus fin, {parModele.Sum(x => x.n)} objets vus ; " + string.Join(", ", parModele.Take(12).Select(x => $"{x.nom} ×{x.n} = {x.tri / 1000}k")));
        }
        finally { Application.targetFrameRate = cadence; QualitySettings.vSyncCount = vsync; }
        b.Vrai("l'avenue tient 60 images par seconde", pireVue < 16.7f, $"{pireVue:0.0} ms, {laquelle}");
    }
}
