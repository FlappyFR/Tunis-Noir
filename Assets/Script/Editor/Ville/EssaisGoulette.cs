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
        await Ouvrir(b); var a = AffichageVille.Active; long cases = 0; int carres = 0; foreach (var c in a.Reglages.carres) { var d = UnityEditor.AssetDatabase.LoadAssetAtPath<CarreVille>(VilleCalculee.Fiches + CarreVille.Nom(c) + ".carre"); if (d.creux.Length == 0) continue; int n = d.creux.Count(x => x >= 12); cases += n; if (n > 0) carres++; } b.Note($"creux de 3 mm ou plus : {cases / 4} m² dans {carres} carrés sur {a.Reglages.carres.Length}");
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
            foreach (var (nom, x, z, tourne) in new[] { ("avenue vers le nord", 0.0, 20.0, 0f), ("avenue vers le sud", 0.0, 20.0, 180f), ("façades de près", 60.0, 90.0, -70f) })
            {
                SceneGoulette.Trottoir("Avenue Franklin Roosevelt", new P2(x, z), 1.0, out var p, out var s); await Poser(b, p, s.eulerAngles.y + tourne); b.Vue.Orienter(s.eulerAngles.y + tourne, 0f); await b.Attendre(0.5f); var m = await Mesurer(); b.Note($"{nom} : {Dire(m)}, {tri.LastValue / 1000} 000 triangles, {appels.LastValue} appels"); if (m.total > pireVue) { pireVue = m.total; laquelle = nom; }
            }
            async Awaitable Sans(string quoi, System.Action<bool> regler) { regler(false); try { b.Note($"sans {quoi} : {Dire(await Mesurer())}"); } finally { regler(true); } }
            await Sans("la ville", v => { foreach (var r in a.GetComponentsInChildren<MeshRenderer>(true)) r.forceRenderingOff = !v; }); var rendus = a.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.enabled).ToArray(); var ombres = rendus.Select(r => r.shadowCastingMode).ToArray(); await Sans("ombres des bâtiments", v => { for (int i = 0; i < rendus.Length; i++) if (rendus[i] != null) rendus[i].shadowCastingMode = v ? ombres[i] : UnityEngine.Rendering.ShadowCastingMode.Off; });
            await Sans("triangles fins (niveau le plus léger partout)", v => { foreach (var r in rendus) if (r != null) r.forceMeshLod = (short)(v ? -1 : 2); }); var urp = (UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset)UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline; float echelle = urp.renderScale; await Sans("trois pixels sur quatre", v => urp.renderScale = v ? echelle : 0.5f);
            await Sans("pièces ni vitres (murs seuls)", v => { foreach (var r in rendus) if (r != null && r.GetComponent<MeshFilter>().sharedMesh is Mesh q && q.lodCount > 1) r.forceRenderingOff = !v; });
            var parModele = rendus.Where(r => r != null && r.isVisible && r.GetComponent<MeshFilter>().sharedMesh != null).GroupBy(r => r.GetComponent<MeshFilter>().sharedMesh).Select(g => (nom: g.Key.name, n: g.Count(), tri: g.Count() * (long)(g.Key.lodCount > 1 ? g.Key.GetLod(0, 0).indexCount : g.Key.GetIndexCount(0)) / 3)).OrderByDescending(x => x.tri).ToList(); b.Note($"{parModele.Sum(x => x.tri) / 1000} 000 triangles au plus fin, {parModele.Sum(x => x.n)} objets vus ; " + string.Join(", ", parModele.Take(12).Select(x => $"{x.nom} ×{x.n} = {x.tri / 1000}k")));
        }
        finally { Application.targetFrameRate = cadence; QualitySettings.vSyncCount = vsync; }
        b.Vrai("l'avenue tient 60 images par seconde", pireVue < 16.7f, $"{pireVue:0.0} ms, {laquelle}");
    }
}
