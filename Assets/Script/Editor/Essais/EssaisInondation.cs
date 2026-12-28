using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Les inondations (docs/METEO.md, partie 5).</summary>
public static class EssaisInondation
{
    private const string G = "Inondation";
    private const string Q = Quartier.Ailleurs;
    private static Vector3 Ici(float x, float y, float z) => EssaisPluie.Ici(x, y, z);
    private static Vector3 Bas(float x, float z) => Ici(x, -1.2f, SceneEssai.PointBas + z);
    private static void Eau(float cm) => Inondation.De(Q).eau = cm;

    // De l'eau sur 120 m de rue plate, pour rouler dedans. Le temps est couvert : le niveau baisserait, on le tient
    private static ZoneInondable Longue(float z) { var o = new GameObject("Crue d'essai"); o.transform.position = Ici(0f, 0f, z); var zone = o.AddComponent<ZoneInondable>(); o.GetComponent<ZoneEau>().taille = new Vector2(16f, 110f); return zone; }
    private class Tenir : MonoBehaviour { public float cm; private void Update() => Eau(cm); }
    private static async Awaitable Montee(Banc b, float cm) { var t = Object.FindAnyObjectByType<Tenir>(); if (t == null) t = new GameObject("Niveau tenu").AddComponent<Tenir>(); t.cm = cm; await b.Attendre(0.3f); for (int i = 0; i < 40 && ZoneInondable.Toutes.Any(z => Mathf.Abs(z.Hauteur - cm * 0.01f) > 0.01f); i++) await b.Attendre(0.2f); }
    private static void Finir(params Object[] aussi)
    {
        foreach (var t in Object.FindObjectsByType<Tenir>(FindObjectsInactive.Include)) Object.DestroyImmediate(t.gameObject);
        foreach (var o in aussi) if (o != null) Object.DestroyImmediate(o is Component c ? c.gameObject : o);
        GensDEssai.Vider(); EssaisPluie.Rendre();
    }

    [Essai(G, 580)]
    public static async Awaitable LeTableauDesEaux(Banc b)
    {
        try
        {
            float A(float drainage, float mm, float depart, float minutes) { float e = depart; int n = Mathf.RoundToInt(minutes * 40f); for (int i = 0; i < n; i++) e = Inondation.Suivante(e, mm, drainage, 1f / 40f); return e; }
            b.Egal("5 min de déluge, drainage 25 : 75 cm", A(25f, 80f, 0f, 5f), 75f, 0.1f);
            b.Egal("drainage 80 : 20 cm", A(80f, 80f, 0f, 5f), 20f, 0.1f);
            b.Egal("75 cm s'évacuent en 17 min", 75f / Inondation.Descente(25f), 17f, 0.5f);
            b.Egal("20 cm en 2 min", 20f / Inondation.Descente(80f), 2f, 0.05f);
            b.Vrai("jamais plus de 80 cm, rien sous 30 mm/h", A(0f, 80f, 0f, 30f) == 80f && A(0f, 29f, 0f, 30f) == 0f);
            // La même eau, qu'on attende ou qu'on laisse passer le temps
            await b.Placer(Ici(2f, 0.05f, 150f), 0f);
            async Awaitable<float> Passer(bool bond)
            {
                EssaisCiel.Mettre(Ciel.Deluge, 12f); Meteo.LibererMeteo(); Climat.Imposer(1, Ciel.Deluge, 11f, 4f); SolMouille.Secher(); Inondation.Vider(); Inondation.De(Q).drainage = 25f;
                HeureJeu.Regler(1, 12f); await b.Image(2);
                if (bond) HeureJeu.Avancer(1d); else for (int i = 0; i < 40; i++) { HeureJeu.Avancer(0.025d); await b.Image(); }
                HeureJeu.Regler(1, 13f); await b.Image(2);
                return Inondation.Eau(Q);
            }
            float parBonds = await Passer(true), parPas = await Passer(false);
            b.Egal("attendre donne la même eau", parBonds, parPas, 0.6f);
            b.Vrai("et il y en a", parPas > 20f, parPas);
            // Les bouches
            Inondation.Vider(); var e = Inondation.De(Q); e.drainage = 60f; Inondation.Boucher(Q, 1, true); Inondation.Boucher(Q, 4, true);
            b.Egal("deux bouches bouchées : 16 de moins", Inondation.Drainage(Q), 44f);
            Inondation.Vider(); EssaisCiel.Mettre(Ciel.VentDeSable, 12f); await b.Image(3); HeureJeu.Avancer(0.2d); await b.Image(3);
            int bouchees = Inondation.NombreDeBouchees(Inondation.De(Q).bouchees);
            b.Vrai("une tempête de sable en bouche deux ou trois", bouchees is 2 or 3, bouchees);
        }
        finally { Finir(); }
    }

    [Essai(G, 581)]
    public static async Awaitable LaVoitureDansLEau(Banc b)
    {
        ZoneInondable zone = null; Habitacle h = null;
        try
        {
            await b.Placer(Ici(-6f, 0.2f, 20f)); await EssaisPluie.Temps(b, Ciel.Couvert);
            zone = Longue(75f);
            h = await EssaisVoiture.Auto(b, Ici(2f, 0.06f, 24f));
            b.Joueur.GetComponent<PlayerVehicleInteraction>().MonterToutDeSuite(h.GetComponent<EnterableVehicle>()); await b.Image(15);
            var c = h.Conduite; var m = h.GetComponent<EffetsMeteoConduite>();
            async Awaitable<float> VitesseMax(float cm, float elan)
            {
                await Montee(b, cm); b.ToutRelacher();
                Vector3 ou = Ici(2f, 0.06f, 24f); h.transform.SetPositionAndRotation(ou, Quaternion.identity); c.Corps.position = ou; c.Corps.rotation = Quaternion.identity; c.Corps.angularVelocity = Vector3.zero; c.Corps.linearVelocity = Vector3.forward * (elan / 3.6f); Physics.SyncTransforms(); c.Remettre();
                b.Appuyer(Key.W); float v = 0f;
                for (float t = 0f; t < 7f && h.transform.position.z < Ici(0f, 0f, 118f).z; t += Time.deltaTime) { await b.Image(); if (t > 3f || h.transform.position.z > Ici(0f, 0f, 95f).z) v = Mathf.Max(v, c.VitesseKmh); }
                b.ToutRelacher(); return v;
            }
            float v8 = await VitesseMax(8f, 60f), v20 = await VitesseMax(20f, 40f), v32 = await VitesseMax(32f, 10f);
            b.Vrai("8 cm : de grandes gerbes, elle passe", v8 > 50f && !m.TryGetComponent<VoitureCalee>(out _), v8);
            b.Vrai("20 cm : nettement ralentie", v20 < v8 * 0.8f && v20 > 25f, v20);
            b.Vrai("32 cm : 15 km/h au maximum", v32 is <= 15.8f and > 5f, v32);
            b.Vrai("et le moteur tourne encore", c.MoteurAllume);
            // Plus de 40 cm
            await Montee(b, 50f);
            float debut = Time.time; await b.Jusqua(() => h.GetComponent<CarController>().EngineStalled, 8f);
            float cale = Time.time - debut;
            b.Vrai("50 cm : le moteur se coupe en 5 s", h.GetComponent<CarController>().EngineStalled && !c.MoteurAllume && cale < 5.6f, cale);
            Vector3 ici = h.transform.position; b.Appuyer(Key.W); await b.Attendre(1.5f); b.ToutRelacher();
            b.Vrai("l'accélérateur ne fait plus rien, elle ne flotte ni ne coule", Vector3.Distance(ici, h.transform.position) < 0.25f, Vector3.Distance(ici, h.transform.position));
            await Montee(b, 0f); debut = Time.time; Time.timeScale = 6f;
            await b.Jusqua(() => !h.GetComponent<CarController>().EngineStalled, 90f); Time.timeScale = 1f;
            b.Egal("il redémarre 60 s après la sortie de l'eau", Time.time - debut, 60f, 4f);
            b.Appuyer(Key.W); await b.Attendre(2f); b.ToutRelacher();
            b.Vrai("et elle repart", c.VitesseKmh > 15f, c.VitesseKmh);
        }
        finally { Time.timeScale = 1f; b.ToutRelacher(); if (h != null) EssaisVoiture.Ranger(b, h); Finir(zone); }
    }

    [Essai(G, 582)]
    public static async Awaitable PousserUneVoiture(Banc b)
    {
        GameObject v = null;
        try
        {
            await b.Placer(Ici(-6f, 0.2f, 170f), 0f); await EssaisPluie.Temps(b, Ciel.Couvert); await Montee(b, 50f);
            v = EssaisVie.Voiture("Carthago406/Carthago406", Bas(1.6f, -5f) + Vector3.up * 0.1f); var c = v.GetComponent<CarController>();
            await b.Jusqua(() => c.EngineStalled, 9f);
            b.Vrai("une voiture calée sous le pont", c.EngineStalled, v.GetComponent<EffetsMeteoConduite>().EauAuxRoues);
            GensDEssai.Passant(Ici(-5.5f, 0.2f, 184f), 0f, 34f); GensDEssai.Passant(Ici(5.5f, 0.2f, 183f), 0f, 34f);
            var calee = v.GetComponent<VoitureCalee>(); float eau0 = v.GetComponent<EffetsMeteoConduite>().EauAuxRoues; Vector3 ici = v.transform.position;
            int max = 0; string trace = ""; float tr = 0f; await b.Jusqua(() => { if (Time.time > tr) { tr = Time.time + 3f; trace += calee.Qui + "\n"; } return (max = Mathf.Max(max, calee.Pousseurs)) == 2; }, 40f); if (max < 2) b.Note(trace);
            b.Egal("deux voisins viennent la pousser", max, 2);
            await b.Attendre(0.8f);
            b.OuvrirPlanche(620, 480, 2, 1); Vector3 p = v.transform.position; b.PhotoMonde(p + new Vector3(-4.5f, 1.8f, 5f * calee.Sens), p + Vector3.up * 0.7f, 50f); b.PhotoMonde(p + new Vector3(-6f, 2f, -14f), p + Vector3.up * 0.4f, 50f); b.FermerPlanche("inondation_pousser");
            Time.timeScale = 2f; await b.Jusqua(() => calee == null || v.GetComponent<EffetsMeteoConduite>().EauAuxRoues < 0.1f, 70f); Time.timeScale = 1f;
            b.Vrai("ils la sortent de l'eau", v.GetComponent<EffetsMeteoConduite>().EauAuxRoues < 0.1f, $"{eau0:0.00} m puis {v.GetComponent<EffetsMeteoConduite>().EauAuxRoues:0.00}, {Vector3.Distance(ici, v.transform.position):0.0} m, sens {(calee != null ? calee.Sens : 0)}");
            await b.Attendre(6f); b.Egal("puis ils s'en vont", calee != null ? calee.Pousseurs : 0, 0);
            // Le joueur aussi, sur le plat
            GensDEssai.Vider(); ici = v.transform.position = Ici(2f, 0.1f, 120f); v.transform.rotation = Quaternion.identity; v.GetComponent<Rigidbody>().linearVelocity = Vector3.zero; Physics.SyncTransforms();
            await b.Placer(Ici(2f, 0.05f, 116.6f), 0f); await b.Attendre(0.5f); ici = v.transform.position;
            b.Appuyer(Key.W); await b.Attendre(5f); bool pousse = calee != null && calee.LeJoueurPousse; b.ToutRelacher();
            float fait = v.transform.position.z - ici.z; await b.Attendre(1f);
            b.Vrai("le joueur la pousse en marchant contre elle", pousse && fait > 1.5f, fait);
            b.Vrai("elle s'arrête quand il lâche", v.GetComponent<Rigidbody>().linearVelocity.magnitude < 0.1f, v.GetComponent<Rigidbody>().linearVelocity.magnitude);
        }
        finally { Time.timeScale = 1f; b.ToutRelacher(); Finir(v); }
    }

    [Essai(G, 583)]
    public static async Awaitable PersonneNYEntre(Banc b)
    {
        GameObject v = null, reseau = null; ZoneInondable zone = null;
        try
        {
            await b.Placer(Ici(-6f, 0.2f, 150f), 0f); await EssaisPluie.Temps(b, Ciel.Couvert); await Montee(b, 50f);
            // Un passant qui veut traverser
            var p = GensDEssai.Passant(Ici(0f, 0.1f, 180f), 0f, 60f); float plus = 0f;
            for (float t = 0f; t < 14f; t += Time.deltaTime) { await b.Image(); p.Aller(Bas(0f, 25f), 2f, 0.5f); plus = Mathf.Max(plus, Inondation.Profondeur(p.transform.position)); }
            b.Vrai("un passant n'entre pas dans plus de 20 cm", plus <= 0.26f && plus > 0.02f, plus);
            await Montee(b, 12f); bool passe = false;
            for (float t = 0f; t < 30f && !passe; t += Time.deltaTime) { await b.Image(); passe = p.Aller(Bas(0f, 25f), 2f, 1f); }
            b.Vrai("à 12 cm il traverse", passe);
            GensDEssai.Vider();
            // Un conducteur, sur une petite route de deux voies
            await Montee(b, 50f);
            reseau = new GameObject("Réseau d'essai"); reseau.SetActive(false); var r = reseau.AddComponent<RoadNetwork>();
            RoadNetwork.Node na = new RoadNetwork.Node { id = 0, position = Ici(0f, 0f, 60f) }, nb = new RoadNetwork.Node { id = 1, position = Ici(0f, 0f, 250f) }; var e = new RoadNetwork.Edge { a = na, b = nb, length = 190f };
            na.edges.Add(e); nb.edges.Add(e);
            RoadNetwork.Lane Voie(bool avant) { var l = new RoadNetwork.Lane { edge = e, forward = avant }; for (int i = 0; i <= 95; i++) { float z = avant ? 60f + i * 2f : 250f - i * 2f; Physics.Raycast(Ici(avant ? 2f : -2f, 2.4f, z), Vector3.down, out var h, 6f); l.points.Add(h.point); l.distances.Add(i == 0 ? 0f : l.distances[i - 1] + Vector3.Distance(l.points[i], l.points[i - 1])); } return l; }
            e.forwardLane = Voie(true); e.backwardLane = Voie(false); ((List<RoadNetwork.Node>)r.Nodes).AddRange(new[] { na, nb }); ((List<RoadNetwork.Edge>)r.Edges).Add(e);
            v = EssaisVie.Voiture("Carthago406/Carthago406", Ici(2f, 0.1f, 140f)); var t2 = v.AddComponent<TrafficCar>(); t2.Init(r, e.forwardLane, 80f);
            float fond = 0f; bool arret = false; var meteo = v.GetComponent<EffetsMeteoConduite>();
            for (float t = 0f; t < 60f && t2.DemiTours == 0; t += Time.deltaTime) { await b.Image(); arret |= t2.DevantLEau; if (meteo == null) v.TryGetComponent(out meteo); fond = Mathf.Max(fond, meteo != null ? meteo.EauAuxRoues : 0f); }
            b.Vrai("un conducteur s'arrête devant l'eau et regarde", arret && fond < 0.2f, $"{fond:0.00} m, z {v.transform.position.z - SceneEssai.RueMeteo.z:0}");
            b.Egal("puis fait demi-tour", t2.DemiTours, 1);
            float loin = v.transform.position.z; Time.timeScale = 2f; await b.Jusqua(() => v.transform.position.z < loin - 25f, 60f); Time.timeScale = 1f;
            b.Vrai("et repart dans l'autre sens", v.transform.position.z < loin - 20f && Vector3.Dot(v.transform.forward, Vector3.forward) < -0.7f, $"{v.transform.position.z - loin:0.0} m, cap {Vector3.Dot(v.transform.forward, Vector3.forward):0.0}");
        }
        finally { Time.timeScale = 1f; Finir(v, reseau, zone); }
    }

    [Essai(G, 584)]
    public static async Awaitable LesEgouts(Banc b)
    {
        float respect = LaRue.Reputation(Q).x; int annonce = -1; void Dit(BoucheEgout x, int voisins) => annonce = voisins;
        Inondation.Debouchee += Dit;
        try
        {
            await b.Placer(Ici(2.7f, 0.05f, 81.6f), 60f); await EssaisPluie.Temps(b, Ciel.Couvert);
            LaRue.Ajouter(Q, -respect, 0f);
            var egout = BoucheEgout.Toutes.First(x => x.numero == 4); egout.Bouchee = true; await b.Attendre(0.6f);
            var d = b.Joueur.GetComponent<DeboucherEgout>();
            b.Vrai("bouchée, elle se voit et le jeu le propose", egout.dechets.activeSelf && d.Message == "E : déboucher l'égout", d.Message);
            b.Taper(Key.E); await b.Attendre(0.3f); float debut = Time.time - 0.3f; b.Vrai("il s'agenouille", d.EnCours);
            await b.Attendre(2.5f); b.OuvrirPlanche(560, 480, 2, 1); b.PhotoMonde(Ici(1.6f, 1.4f, 84f), Ici(3.3f, 0.5f, 81.8f), 45f);
            await b.Jusqua(() => !d.EnCours, 6f);
            b.Egal("débouchée en 5 s", Time.time - debut, 5.5f, 0.6f);
            b.Vrai("elle est propre, le quartier le respecte (+5), personne n'est venu", !egout.Bouchee && annonce == 0 && Mathf.Abs(LaRue.Reputation(Q).x - 5f) < 0.01f, LaRue.Reputation(Q).x);
            // Un quartier qui le respecte vient aider
            LaRue.Ajouter(Q, 20f, 0f); GensDEssai.Passant(Ici(5.5f, 0.2f, 86f), 180f, 20f); GensDEssai.Passant(Ici(5.2f, 0.2f, 77f), 0f, 20f);
            egout.Bouchee = true; await b.Attendre(1.2f); annonce = -1; b.Taper(Key.E); await b.Attendre(3.2f); b.PhotoMonde(Ici(0.6f, 1.7f, 85f), Ici(3.6f, 0.4f, 82f), 50f); b.FermerPlanche("inondation_egout");
            await b.Jusqua(() => !d.EnCours, 6f);
            b.Vrai("deux voisins aident", annonce == 2, annonce);
            GensDEssai.Vider();
            // Le trou caché
            await Montee(b, 50f); var trou = BoucheEgout.Toutes.First(x => x.sansPlaque); await b.Placer(trou.transform.position + new Vector3(0f, 0.05f, -2f), 0f); await b.Attendre(0.5f);
            b.Vrai("sous 50 cm d'eau, une chaise signale le trou", trou.Dangereuse && trou.chaise.activeSelf);
            float vie = b.Joueur.GetComponent<Sante>().PointsDeVie; int fois = b.Joueur.GetComponent<Desequilibre>().Nombre;
            b.PhotoVue_("inondation_trou"); b.Appuyer(Key.W); await b.Jusqua(() => b.Joueur.GetComponent<Desequilibre>().Nombre > fois, 4f); b.ToutRelacher();
            b.Vrai("y mettre le pied fait tomber en avant et mal, sans plus", b.Joueur.GetComponent<Desequilibre>().Nombre > fois && vie - b.Joueur.GetComponent<Sante>().PointsDeVie is > 1f and < 12f, vie - b.Joueur.GetComponent<Sante>().PointsDeVie);
        }
        finally { Inondation.Debouchee -= Dit; b.ToutRelacher(); LaRue.Ajouter(Q, respect - LaRue.Reputation(Q).x, 0f); Finir(); }
    }
    private static void PhotoVue_(this Banc b, string nom) { b.OuvrirPlanche(900, 520, 1, 1); b.PhotoVue(); b.FermerPlanche(nom); }

    [Essai(G, 585)]
    public static async Awaitable APiedDansLEau(Banc b)
    {
        try
        {
            await b.Placer(Bas(-2f, -5f) + Vector3.up * 0.05f, 0f); await EssaisPluie.Temps(b, Ciel.Couvert);
            var m = b.Joueur.GetComponent<MoteurDeplacement>(); var nage = b.Joueur.GetComponent<Nage>();
            async Awaitable<float> Allure(bool sprint) { await b.Placer(Bas(-2f, -5f) + Vector3.up * 0.05f, 0f); b.Appuyer(Key.W); if (sprint) b.Appuyer(Key.LeftShift); await b.Attendre(1.3f); float v = m.VitesseSol; b.ToutRelacher(); await b.Attendre(0.4f); return v; }
            float sec = await Allure(false); await Montee(b, 50f); float eau = await Allure(false), sprint = await Allure(true);
            b.Egal("à 50 cm, vitesse × 0,75", eau / sec, 0.75f, 0.03f);
            await Montee(b, 60f); sprint = await Allure(true);
            b.Vrai("au-delà, pas de sprint", sprint < sec, $"{sprint:0.0} contre {sec:0.0}");
            await Montee(b, 80f); await b.Placer(Bas(0f, 0f) + Vector3.up * 0.05f, 0f); await b.Attendre(1f);
            b.Vrai("au plus haut, on marche encore : personne ne se noie", !nage.EnCours && nage.Profondeur > 0.7f, nage.Profondeur);
            await EssaisPluie.Temps(b, Ciel.Deluge); await Montee(b, 60f);
            b.OuvrirPlanche(620, 460, 3, 1); b.PhotoMonde(Ici(-2f, 1.6f, 178f), Ici(0f, -0.6f, 200f), 60f); b.PhotoMonde(Bas(-3f, -9f) + Vector3.up * 1.8f, Bas(1f, 2f) + Vector3.up * 0.4f, 60f); await EssaisPluie.Temps(b, Ciel.Couvert, 22f); await Montee(b, 60f); b.PhotoMonde(Ici(-2f, 1.6f, 178f), Ici(0f, -0.6f, 200f), 60f); b.FermerPlanche("inondation");
        }
        finally { b.ToutRelacher(); Finir(); }
    }
}
