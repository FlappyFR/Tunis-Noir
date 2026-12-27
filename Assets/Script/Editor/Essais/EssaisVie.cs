using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Essais de docs/VIE_DE_LA_VOITURE.md. Les sons sont mesurés à la sortie du mixeur, tels que le joueur les reçoit.</summary>
public static class EssaisVie
{
    private const string G = "Vie";
    private static readonly float[] gauche = new float[2048], droite = new float[2048];

    /// <summary>Force du son qui sort, crête et plus grand saut entre deux échantillons.</summary>
    internal static (float force, float crete, float saut) Ecouter()
    {
        AudioListener.GetOutputData(gauche, 0); AudioListener.GetOutputData(droite, 1);
        double s = 0; float c = 0f, d = 0f;
        for (int i = 0; i < gauche.Length; i++)
        {
            s += gauche[i] * gauche[i] + droite[i] * droite[i];
            c = Mathf.Max(c, Mathf.Abs(gauche[i]), Mathf.Abs(droite[i]));
            if (i > 0) d = Mathf.Max(d, Mathf.Abs(gauche[i] - gauche[i - 1]), Mathf.Abs(droite[i] - droite[i - 1]));
        }
        return (Mathf.Sqrt((float)(s / (gauche.Length * 2))), c, d);
    }
    internal static float Db(float x) => 20f * Mathf.Log10(Mathf.Max(1e-6f, x));

    /// <summary>Force moyenne pendant tant de secondes.</summary>
    internal static async Awaitable<float> Moyenne(Banc b, float secondes)
    {
        double s = 0; int n = 0;
        for (float t = 0f; t < secondes; t += Time.deltaTime) { await b.Image(); float f = Ecouter().force; s += f * f; n++; }
        return Mathf.Sqrt((float)(s / n));
    }

    internal static GameObject Voiture(string modele, Vector3 ou)
    {
        var o = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Vehicles/" + modele + ".prefab"), ou, Quaternion.identity);
        o.name = "Voiture voisine";
        return o;
    }

    [Essai(G, 1000)]
    public static async Awaitable MoteurQuiMonte(Banc b)
    {
        var h = await EssaisVitesse.AuVolant(b, 0f);
        var m = h.GetComponent<SonMoteur>();
        h.GetComponent<EmetteurRadio>().Regler(null, 0, false);
        await b.Attendre(2.5f);
        float bruit = Db(await Moyenne(b, 0.5f));
        b.Vrai("à l'arrêt, le moteur tourne au ralenti et s'entend", m.Complet && m.Regime > 750f && m.Regime < 950f && bruit > -60f, $"{m.Regime:0} tr/min, {bruit:0.0} dB, {m.NombreDeBoucles} boucles");
        b.Vrai("l'ancien son de moteur s'est effacé", !h.GetComponentsInChildren<AudioSource>().Any(s => s.name == "Moteur" && s.isPlaying));
        // De 800 à 6 000 tours en 8 s : la force du son ne doit jamais creuser, ni claquer
        foreach (float gaz in new[] { 1f, 0f })
        {
            m.Impose = (800f, gaz);
            await b.Attendre(0.6f);
            var forces = new List<float>(); var sauts = new List<float>();
            for (float t = 0f; t < 8f; t += Time.deltaTime)
            {
                m.Impose = (Mathf.Lerp(800f, 6000f, t / 8f), gaz);
                await b.Image();
                var e = Ecouter();
                forces.Add(Db(e.force)); sauts.Add(e.saut);
            }
            // Le creux : un quart de seconde nettement plus bas que ce qui l'entoure
            float creux = 0f; int n = forces.Count, w = Mathf.Max(4, n / 32);
            float Moy(int i) => forces.Skip(Mathf.Max(0, i)).Take(w).Average();
            for (int i = w * 2; i < n - w * 3; i++) creux = Mathf.Max(creux, Mathf.Min(Moy(i - w * 2), Moy(i + w * 2)) - Moy(i));
            string quoi = gaz > 0f ? "en charge" : "pied levé";
            b.Vrai($"de 800 à 6 000 tours, {quoi} : aucun creux", creux < 3f, $"{creux:0.0} dB au plus, de {forces.Take(w).Average():0} à {forces.Skip(n - w).Average():0} dB");
            var tri = sauts.OrderBy(x => x).ToArray();
            b.Vrai($"{quoi} : aucun clic", tri[tri.Length - 1] < tri[tri.Length * 9 / 10] * 2f, $"plus grand saut {tri[tri.Length - 1]:0.000}, d'habitude {tri[tri.Length * 9 / 10]:0.000}");
        }
        // À mi-chemin entre deux boucles, chacune à 71 %
        m.Impose = ((1800f + 2460f) * 0.5f, 1f);
        await b.Attendre(0.5f);
        var deux = m.Boucles().Where(x => x.nom.EndsWith("_charge")).ToArray();
        b.Vrai("à mi-chemin, deux boucles à force égale, accordées", deux.Length == 2 && Mathf.Abs(deux[0].volume / deux[1].volume - 1f) < 0.03f && deux[0].hauteur > 1f && deux[1].hauteur < 1f, string.Join(", ", deux.Select(x => $"{x.nom} {x.volume:0.00} × {x.hauteur:0.00}")));
        // Lever le pied, au même régime
        m.Impose = (3500f, 1f); await b.Attendre(0.5f);
        float plein = Db(await Moyenne(b, 0.8f));
        m.Impose = (3500f, 0f);
        await b.Attendre(0.15f);
        b.Vrai("le passage se fait en 0,1 s", m.Charge == 0f);
        float leve = Db(await Moyenne(b, 0.8f));
        b.Vrai("au même régime, lever le pied s'entend", plein - leve > 3f, $"{plein:0.0} dB puis {leve:0.0}");
        m.Impose = null;
        SonMoteur.Actif = false; await b.Attendre(0.6f);
        b.Vrai("coupé : l'ancien son reprend", m.NombreDeBoucles == 0 && h.GetComponentsInChildren<AudioSource>().Any(s => s.name == "Moteur" && s.isPlaying));
        SonMoteur.Actif = true;
        EssaisVoiture.Ranger(b, h);
    }

    [Essai(G, 1001)]
    public static async Awaitable MoteurEnRoute(Banc b)
    {
        var h = await EssaisVitesse.AuVolant(b, -170f);
        var m = h.GetComponent<SonMoteur>();
        var c = h.Conduite;
        h.GetComponent<EmetteurRadio>().Regler(null, 0, false);
        await b.Attendre(1.5f);
        int rapports = 0; bool enLevant = false; float retard = 0f, pire = 0f;
        void Change(int a, int n) { if (a > 0 && n > a) rapports++; }
        c.RapportChange += Change;
        b.Appuyer(Key.W);
        for (float t = 0f; t < 7f; t += Time.deltaTime)
        {
            await b.Image();
            if (rapports > 0 && m.Charge < 0.05f && c.Accelerateur > 0.5f) enLevant = true;
            if (t < 0.2f || c.Regime < 1000f) continue;
            retard = Mathf.Abs(m.Regime - c.Regime) > 60f ? retard + Time.deltaTime : 0f;
            pire = Mathf.Max(pire, retard);
        }
        b.Vrai("le son suit le régime avec moins de 0,1 s de retard", pire < 0.1f, $"{pire:0.000} s");
        b.Vrai("à chaque rapport, le pied se lève un instant", rapports > 0 && enLevant, $"{rapports} rapports montés");
        b.ToutRelacher();
        c.RapportChange -= Change;
        c.Corps.linearVelocity = Vector3.zero;
        h.transform.position = new Vector3(-110f, h.transform.position.y, 0f); Physics.SyncTransforms();
        await b.Attendre(1f);
        b.Appuyer(Key.S);
        float siffle = 0f;
        for (float t = 0f; t < 2.5f; t += Time.deltaTime) { await b.Image(); foreach (var x in m.Boucles()) if (x.nom == "sifflement") siffle = Mathf.Max(siffle, x.volume); }
        b.ToutRelacher();
        b.Vrai("en marche arrière, un léger sifflement", siffle > 0.02f && siffle < 0.15f, siffle);
        // Vitres
        c.Corps.linearVelocity = Vector3.zero;
        await b.Attendre(1.2f);
        b.Egal("depuis l'habitacle fermé : rien au-dessus de 2 500 Hz", SonHabitacle.Etouffe, 2500f, 30f);
        float ferme = Db(await Moyenne(b, 0.6f));
        for (float t = 0f; t < 4f; t += Time.deltaTime) { h.GetComponent<EquipementVoiture>().BougerLaVitre(-1, 1); await b.Image(); }
        b.Vrai("vitre ouverte : plus clair", SonHabitacle.Etouffe > 6000f, $"{SonHabitacle.Etouffe:0} Hz");
        // Couper le contact après une vraie conduite
        m.TempsDeMarche = 200f;
        c.PrendreLeContact(false);
        await b.Image(2);
        float baisse = m.Regime;
        await b.Attendre(0.35f);
        b.Vrai("contact coupé : quelques tours de plus en plus lents", m.Entendu && m.Regime < 650f, $"de {baisse:0} à {m.Regime:0} tr/min");
        await b.Attendre(0.8f);
        b.Vrai("puis le silence", !m.Entendu && m.NombreDeBoucles == (m.VentilateurTourne ? 1 : 0));
        // Les tics, en accéléré
        float debut = Time.time - 1.17f, dernier = 0f; int vus = m.Tics; var heures = new List<float>();
        Time.timeScale = 15f;
        while (m.Tics >= 0 && Time.time - debut < 200f) { int avant = m.Tics; await b.Image(); if (m.Tics != avant) { dernier = Time.time - debut; heures.Add(dernier); } }
        Time.timeScale = 1f;
        b.Vrai("25 tics, de plus en plus espacés, en 1 min 45 environ", vus + heures.Count == 25 && dernier > 95f && dernier < 115f, $"{vus + heures.Count} tics, {dernier:0} s");
        m.TempsDeMarche = 20f; c.PrendreLeContact(null);
        await b.Attendre(0.5f); c.PrendreLeContact(false); await b.Attendre(0.3f);
        b.Vrai("après un court trajet : aucun tic", m.Tics < 0);
        EssaisVoiture.Ranger(b, h);
    }

    [Essai(G, 1002)]
    public static async Awaitable PlusieursMoteurs(Banc b)
    {
        await b.Placer(new Vector3(-60f, 0f, -60f));
        var l = new List<GameObject>();
        for (int i = 0; i < 11; i++) l.Add(Voiture("Carthago406/Carthago406", new Vector3(-60f + (i % 4) * 4f, 0.05f, -52f + i / 4 * 8f)));
        l.Add(Voiture("Carthago406/Carthago406", new Vector3(-60f, 0.05f, 30f)));
        foreach (var o in l) o.GetComponent<CarController>().AIControlled = true;
        await b.Attendre(1.5f);
        var m = l.Select(o => o.GetComponent<SonMoteur>()).ToArray();
        b.Egal("trois moteurs complets", m.Count(x => x.Complet && x.Entendu), 3);
        b.Egal("six moteurs simples", m.Count(x => !x.Complet && x.Entendu), 6);
        b.Vrai("les simples : deux boucles au plus", m.Where(x => !x.Complet).All(x => x.NombreDeBoucles <= 2));
        b.Vrai("rien au-delà de 60 m", !m[11].Entendu);
        int total = Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Exclude).Count(s => s.isPlaying);
        b.Vrai("jamais plus de 32 sons", total <= 32, total);
        // Une voiture qui passe à 60 km/h : plus aiguë en arrivant, plus grave en partant
        var p = l[0]; foreach (var o in l.Skip(1)) Object.Destroy(o);
        Object.Destroy(p.GetComponent<CarController>().GetComponent<PedestrianAI>());
        p.transform.position = new Vector3(-56f, 0.05f, -100f); Physics.SyncTransforms();
        p.AddComponent<EssaisVitesse.Rouler>().kmh = 60f;
        await b.Attendre(0.6f);
        float vient = m[0].Doppler;
        await b.Jusqua(() => p.transform.position.z > -30f, 6f);
        await b.Attendre(0.2f);
        b.Vrai("une voiture qui passe change de hauteur", vient > 1.035f && m[0].Doppler < 0.965f, $"× {vient:0.000} puis × {m[0].Doppler:0.000}");
        Object.Destroy(p);
        await b.Image(2);
    }

    [Essai(G, 1003)]
    public static async Awaitable RuesQuiResonnent(Banc b)
    {
        var (h, rue) = await EssaisPhotosVitesse.DansLaRue(b, 20f);
        var m = h.GetComponent<SonMoteur>();
        async Awaitable Aller(string nom, float z, float attendu)
        {
            h.Conduite.Corps.linearVelocity = Vector3.zero;
            h.transform.position = new Vector3(h.transform.position.x, h.transform.position.y, EssaisPhotosVitesse.OrigineRue.z + z); Physics.SyncTransforms();
            await b.Attendre(0.7f);
            b.Egal(nom, ResonanceRue.Valeur, attendu, 0.03f);
        }
        await Aller("route ouverte : aucune résonance", SceneEssai.Poteaux + 20f, 0f);
        float ouvert = Mixage.Mixeur.GetFloat("Resonance", out float r0) ? r0 : 1f;
        await Aller("entre deux façades : 0,12", SceneEssai.Facades + 30f, 0.12f);
        await Aller("dans le tunnel : 0,35", SceneEssai.Souterrain + 30f, 0.35f);
        Mixage.Mixeur.GetFloat("Resonance", out float r1);
        b.Vrai("le mixeur reçoit la résonance", ouvert <= -9999f && Mathf.Abs(r1 + 912f) < 60f, $"{ouvert:0} puis {r1:0}");
        await Aller("ruelle étroite : 0,22", SceneEssai.Etroite + 20f, 0.22f);
        ResonanceRue.Actif = false; await b.Attendre(0.5f);
        b.Vrai("coupée : aucune", ResonanceRue.Valeur == 0f);
        ResonanceRue.Actif = true;
        Object.Destroy(rue);
        EssaisVoiture.Ranger(b, h);
    }

    [Essai(G, 1004)]
    public static async Awaitable Melange(Banc b)
    {
        var h = await EssaisVitesse.AuVolant(b, 0f);
        var e = h.GetComponent<EquipementVoiture>();
        var radio = h.GetComponent<EmetteurRadio>();
        await b.Attendre(1f);
        b.Egal("au repos : tout à son niveau", Mixage.Niveau(RangSon.Moteur) + Mixage.Niveau(RangSon.Radio) + Mixage.Niveau(RangSon.Vent), 0f, 0.01f);
        Mixage.Choc();
        await b.Attendre(0.25f);
        b.Egal("un choc : le moteur baisse de 4 dB", Mixage.Niveau(RangSon.Moteur), -4f, 0.1f);
        await b.Attendre(1f);
        b.Egal("puis il revient", Mixage.Niveau(RangSon.Moteur), 0f, 0.1f);
        for (int i = 0; i < 20; i++) { Mixage.Crisser(1f); await b.Image(); }
        b.Egal("des pneus crissent : la radio baisse de 3 dB", Mixage.Niveau(RangSon.Radio), -3f, 0.1f);
        // Tout à la fois : radio à fond, klaxon, moteur à fond, choc et appel
        radio.Regler(null, 10, true);
        h.GetComponent<SonMoteur>().Impose = (5800f, 1f);
        EmetteurRadio.Paroles++;
        float crete = 0f;
        for (float t = 0f; t < 4f; t += Time.deltaTime) { e.Klaxonner(); Mixage.Choc(); if (t > 1f && t < 1.05f) SonsDuJeu.Jouer(SonsDuCorps.ParDefaut.corpsTombe, h.transform.position, 5f, 60f, 1f, null, 1f, RangSon.Chocs); await b.Image(); crete = Mathf.Max(crete, Ecouter().crete); }
        b.Vrai("accident, klaxon, radio à fond et appel : aucune saturation", crete > 0.05f && crete < 0.99f, crete);
        b.Egal("pendant l'appel, le moteur baisse", Mixage.Niveau(RangSon.Moteur), -10f, 0.2f);
        EmetteurRadio.Paroles--;
        // Bien pire que le jeu : seize klaxons collés à l'oreille, la radio et le moteur à fond
        var klaxons = new List<AudioSource>();
        var avertisseur = h.GetComponentsInChildren<AudioSource>().First(s => s.name == "Klaxon").clip;
        await b.Attendre(1.2f);
        for (int i = 0; i < 16; i++) { var s = SonsDuJeu.Boucle(Object.FindAnyObjectByType<AudioListener>().transform, Vector3.forward * 0.5f, avertisseur, 4f, 60f, "Klaxon d'essai", RangSon.Chocs); s.volume = 1f; s.pitch = 1f + i * 0.013f; s.Play(); klaxons.Add(s); }
        float pire = 0f; int hors = 0, images = 0;
        await b.Attendre(0.3f);
        for (float t = 0f; t < 2f; t += Time.deltaTime) { await b.Image(); float x = Ecouter().crete; pire = Mathf.Max(pire, x); images++; if (x > 1f) hors++; }
        b.Vrai("seize klaxons à l'oreille : toujours aucune saturation", pire > 0.3f && hors == 0, $"crête {pire:0.00}, {hors} image sur {images} au-dessus de 1");
        foreach (var s in klaxons) Object.Destroy(s.gameObject);
        h.GetComponent<SonMoteur>().Impose = null;
        radio.Regler(null, 0, false);
        OptionsDuJoueur.Actuelles.moteur = 5;
        await b.Attendre(1.2f);
        b.Egal("volume du moteur à 5 : -12 dB", Mixage.Niveau(RangSon.Moteur), -12f, 0.2f);
        OptionsDuJoueur.Actuelles.moteur = 10;
        EssaisVoiture.Ranger(b, h);
    }

    [Essai(G, 1010)]
    public static async Awaitable PneusQuiPreviennent(Banc b)
    {
        var h = await EssaisVitesse.AuVolant(b, -170f);
        var c = h.Conduite;
        var p = h.GetComponent<SonPneus>();
        h.GetComponent<EmetteurRadio>().Regler(null, 0, false);
        TracesPneus.Effacer();
        float Glisse() => Enumerable.Range(0, c.NombreDeRoues).Max(i => c.Roue(i).glissement);
        float Fort() => Enumerable.Range(0, c.NombreDeRoues).Max(i => p.Volume(i));
        async Awaitable Lancer(float kmh, float z = -170f)
        {
            b.ToutRelacher();
            h.transform.SetPositionAndRotation(new Vector3(-110f, h.transform.position.y, z), Quaternion.identity); Physics.SyncTransforms();
            c.Corps.angularVelocity = Vector3.zero; c.Corps.linearVelocity = Vector3.forward * (kmh / 3.6f);
            c.Remettre();
            await b.Image(3);
        }
        // Conduite tranquille : rien
        await Lancer(50f);
        float g = 0f, v = 0f;
        for (float t = 0f; t < 2f; t += Time.deltaTime) { b.Appuyer(Key.W); await b.Image(); if (t > 0.3f) { g = Mathf.Max(g, Glisse()); v = Mathf.Max(v, Fort()); } }
        b.Vrai("accélérer tout droit : les pneus se taisent", v < 0.05f, $"glissement {g:0.00}, volume {v:0.00}");
        // Virage de plus en plus serré : le murmure vient avant toute trace
        await Lancer(75f);
        float murmure = -1f, trace = -1f; float debut = Time.time, gMurmure = 0f;
        var droiteGauche = Vector2.zero;
        for (float t = 0f; t < 3.5f; t += Time.deltaTime)
        {
            b.Appuyer(Key.W, Key.A);
            await b.Image();
            if (murmure < 0f && Fort() > 0.01f) { murmure = Time.time - debut; gMurmure = Glisse(); }
            if (trace < 0f && TracesPneus.Nombre > 0) trace = Time.time - debut;
            for (int i = 0; i < c.NombreDeRoues; i++) if (c.Voiture.GetWheelCollider(i).transform.localPosition.x + c.Voiture.GetWheelCollider(i).center.x > 0f) droiteGauche.y += p.Force(i); else droiteGauche.x += p.Force(i);
        }
        b.Vrai("en virage, le pneu murmure avant la première trace", murmure >= 0f && gMurmure < 0.95f && (trace < 0f || trace > murmure), $"murmure à {murmure:0.00} s (glissement {gMurmure:0.00}), trace {(trace < 0f ? "aucune" : $"à {trace:0.00} s")}");
        b.Vrai("virage à gauche : on l'entend surtout à droite", droiteGauche.y > droiteGauche.x * 1.5f, $"{droiteGauche.y / Mathf.Max(0.01f, droiteGauche.x):0.0} fois plus");
        // Frein à main : l'arrière bloqué, il hurle, il marque et il fume
        await Lancer(60f); TracesPneus.Effacer();
        b.Appuyer(Key.Space);
        int bouffees = 0;
        for (float t = 0f; t < 1.4f; t += Time.deltaTime) { await b.Image(); bouffees = Mathf.Max(bouffees, VehicleFx.TyrePuffs); }
        b.Vrai("frein à main : les pneus arrière crissent, marquent et fument", p.Volume(2) > 0.5f && p.Volume(3) > 0.5f && TracesPneus.Nombre > 8 && bouffees > 4 && bouffees <= 22, $"volume {p.Volume(2):0.00}, {TracesPneus.Nombre} morceaux, {bouffees} bouffées");
        b.ToutRelacher();
        // Freinage à fond : quatre traces, à la largeur du pneu, qui s'arrêtent avec les roues
        await Lancer(95f); TracesPneus.Effacer();
        b.Appuyer(Key.S);
        for (float t = 0f; t < 8f && c.VitesseKmh > 2f; t += Time.deltaTime) await b.Image();
        b.ToutRelacher();
        await b.Attendre(0.5f);
        var lignes = new HashSet<int>(); float loin = -999f, large = 0f, etroit = 9f;
        for (int i = 0; i < TracesPneus.Maximum; i++)
            if (TracesPneus.Lire(i, out float l, out float n, out var m)) { Vector3 q = h.transform.InverseTransformPoint(m); lignes.Add(q.x > 0f ? 1 : 0); loin = Mathf.Max(loin, q.z); large = Mathf.Max(large, l); etroit = Mathf.Min(etroit, l); }
        int nombre = TracesPneus.Nombre;
        var roue = c.Voiture.GetWheelMesh(0).GetComponentsInChildren<Renderer>().Select(x => x.bounds.size.x).Max();
        b.Vrai("freiner roues bloquées : des traces de chaque côté, à la largeur du pneu", lignes.Count == 2 && nombre > 8 && large < 0.31f && etroit > 0.11f, $"{nombre} morceaux, {etroit * 100f:0} à {large * 100f:0} cm, pneu de {roue * 100f:0} cm");
        b.Vrai("elles s'arrêtent avec les roues", loin < 1.9f && loin > 0.6f, $"la dernière à {loin:0.0} m du milieu, essieu avant à {c.Voiture.GetWheelCollider(0).transform.localPosition.z:0.0} m");
        await b.Attendre(0.3f);
        b.Vrai("voiture arrêtée : aucun nouveau morceau", TracesPneus.Nombre == nombre);
        TracesPneus.Vieillir(290f);
        b.Vrai("après 4 min 50 : elles sont toujours là", TracesPneus.Nombre == nombre);
        TracesPneus.Vieillir(40f);
        TracesPneus.Lire(0, out _, out float moitie, out _);
        TracesPneus.Vieillir(40f); await b.Image();
        b.Vrai("après 6 minutes : effacées", TracesPneus.Nombre == 0 && moitie > 0f);
        b.ToutRelacher();
        // Contre un mur, pleins gaz : la roue motrice crisse à l'arrêt
        await Lancer(0f, 0f);
        var mur = GameObject.CreatePrimitive(PrimitiveType.Cube);
        mur.transform.position = new Vector3(-110f, 1f, 2.75f); mur.transform.localScale = new Vector3(6f, 3f, 0.5f);
        await b.Attendre(0.3f);
        b.Appuyer(Key.W); await b.Attendre(1.6f);
        b.Vrai("contre un mur, pleins gaz : la roue patine et crisse même à l'arrêt", c.VitesseKmh < 4f && Fort() > 0.5f, $"{c.VitesseKmh:0.0} km/h, volume {Fort():0.00}");
        b.ToutRelacher(); Object.Destroy(mur);
        SonPneus.Actif = TracesPneus.Actif = false; TracesPneus.Effacer();
        await Lancer(60f); b.Appuyer(Key.Space); await b.Attendre(0.6f);
        b.Vrai("coupés : ni son, ni trace", Fort() == 0f && TracesPneus.Nombre == 0);
        SonPneus.Actif = TracesPneus.Actif = true;
        c.Corps.linearVelocity = Vector3.zero;
        EssaisVoiture.Ranger(b, h);
    }

    [Essai(G, 1011)]
    public static async Awaitable LongDerapage(Banc b)
    {
        // Dix minutes de dérapage en accéléré : la voiture tourne en rond, frein à main serré
        var h = await EssaisVitesse.AuVolant(b, 0f);
        TracesPneus.Effacer();
        b.Appuyer(Key.Space);
        await b.Image(3);
        var corps = h.Conduite.Corps;
        int plus = 0; float debut = Time.time;
        Time.timeScale = 14f;
        while (Time.time - debut < 600f)
        {
            float a = (Time.time - debut) * 0.8f;
            corps.linearVelocity = new Vector3(Mathf.Cos(a), 0f, -Mathf.Sin(a)) * 11f + Vector3.up * corps.linearVelocity.y;
            await b.Image();
            plus = Mathf.Max(plus, TracesPneus.Nombre);
        }
        Time.timeScale = 1f;
        b.Vrai("10 minutes de dérapage : jamais plus de 600 morceaux", plus > 400 && plus <= 600, plus);
        corps.linearVelocity = Vector3.zero;
        TracesPneus.Effacer();
        EssaisVoiture.Ranger(b, h);
    }

    [Essai(G, 1020)]
    public static async Awaitable Feux(Banc b)
    {
        var h = await EssaisVitesse.AuVolant(b, -150f);
        var c = h.Conduite; var f = h.GetComponent<FeuxVehicule>(); var e = h.GetComponent<EquipementVoiture>();
        async Awaitable Lancer(float kmh)
        {
            b.ToutRelacher();
            h.transform.SetPositionAndRotation(new Vector3(-110f, h.transform.position.y, -150f), Quaternion.identity); Physics.SyncTransforms();
            c.Corps.angularVelocity = Vector3.zero; c.Corps.linearVelocity = Vector3.forward * (kmh / 3.6f); c.Remettre();
            await b.Attendre(0.4f);
        }
        // Stop : allumé en moins de 0,1 s, éteint en 0,2 s. Le chrono part de la lecture du frein
        await Lancer(70f);
        b.Vrai("sans freiner : feux stop éteints", f.Niveau(Feu.Stop, -1, false) == 0f);
        async Awaitable<float> Chrono(System.Func<bool> depart, System.Func<bool> fin) { float t = Time.time; while (!depart()) { t = Time.time; await b.FinImage(); } while (!fin()) await b.FinImage(); return Time.time - t; }
        b.Appuyer(Key.S);
        float monte = await Chrono(() => c.Frein > 0.05f, () => f.Niveau(Feu.Stop, -1, false) > 0.99f);
        await b.Attendre(0.3f);
        b.Relacher(Key.S);
        float descend = await Chrono(() => c.Frein < 0.05f, () => f.Niveau(Feu.Stop, -1, false) <= 0f);
        b.Vrai("feux stop : allumés en moins de 0,1 s, éteints en 0,2 s", monte < 0.1f && descend > 0.16f && descend < 0.25f, $"{monte * 1000f:0} ms, {descend * 1000f:0} ms");
        // Marche arrière
        await Lancer(0f);
        b.Appuyer(Key.S); await b.Attendre(0.8f);
        b.Vrai("marche arrière : feux blancs, stop éteints", f.Niveau(Feu.Recul, -1, false) > 0.9f && f.Niveau(Feu.Recul, 1, false) > 0.9f && f.Niveau(Feu.Stop, 1, false) == 0f);
        b.ToutRelacher();
        // Clignotants : 85 par minute ; grillé : deux fois plus vite, de ce côté seulement
        async Awaitable<float> Battements(System.Func<bool> allume)
        {
            int n = 0; bool avant = allume(); float t0 = -1f, t1 = 0f;
            for (float t = 0f; t < 5f; t += Time.deltaTime) { await b.Image(); bool m = allume(); if (m && !avant) { if (t0 < 0f) t0 = Time.time; else n++; t1 = Time.time; } avant = m; }
            return n == 0 ? 0f : n * 60f / (t1 - t0);
        }
        await Lancer(0f);
        e.MettreUnClignotant(1);
        float normal = await Battements(() => e.LampesOranges);
        b.Vrai("clignotant : 85 battements par minute", Mathf.Abs(normal - 85f) < 3f, normal);
        f.Grillee = (Feu.Clignotant, 1, false);
        float vite = await Battements(() => e.LampesOranges);
        bool avantBat = false, arriereMort = true;
        for (float t = 0f; t < 0.8f; t += Time.deltaTime) { await b.Image(); avantBat |= f.Niveau(Feu.Clignotant, 1, true) > 0.8f; arriereMort &= f.Niveau(Feu.Clignotant, 1, false) <= 0f; }
        e.MettreUnClignotant(-1);
        float autre = await Battements(() => e.LampesOranges);
        b.Vrai("clignotant grillé : deux fois plus vite, de ce côté seulement", Mathf.Abs(vite - 170f) < 6f && Mathf.Abs(autre - 85f) < 3f && avantBat && arriereMort, $"{vite:0} à droite, {autre:0} à gauche");
        e.MettreUnClignotant(-1); f.Grillee = null;
        // Croisement, route, éteints
        e.BasculerLesPhares(); await b.Attendre(0.4f);
        var droit = f.Faisceau(1); var gauche = f.Faisceau(-1);
        b.Vrai("phares : deux faisceaux, un seul avec des ombres", gauche.enabled && droit.enabled && (gauche.shadows != LightShadows.None) != (droit.shadows != LightShadows.None));
        float basse = gauche.intensity, angle = Angle(gauche);
        e.BasculerLesPhares(); await b.Attendre(0.2f);
        b.Vrai("feux de route : plus fort et plus haut", e.PharesAllumes && e.PleinsPhares && gauche.intensity > basse * 1.4f && Angle(gauche) < angle - 1f, $"{angle:0.0}° puis {Angle(gauche):0.0}°");
        e.BasculerLesPhares(); await b.Attendre(0.4f);
        b.Vrai("puis éteints", !e.PharesAllumes && !gauche.enabled);
        // Le faisceau plonge au freinage
        e.Commander(true, 0, false);
        await Lancer(80f);
        float repos = Angle(gauche), plonge = 0f;
        b.Appuyer(Key.S);
        for (float t = 0f; t < 1.2f; t += Time.deltaTime) { await b.FinImage(); plonge = Mathf.Max(plonge, Angle(gauche) - repos); }
        b.Vrai("le faisceau plonge au freinage", plonge > 0.3f, $"{plonge:0.00}°");
        // Démarreur : 15 % de moins pendant 0,6 s
        await Lancer(0f); await b.Attendre(0.4f);
        e.Demarrer(true);
        float bas = 1f, debut = Time.time, fini = 0f;
        for (float t = 0f; t < 1.2f; t += Time.deltaTime) { await b.Image(); float n = f.Niveau(Feu.Croisement, -1, true); bas = Mathf.Min(bas, n); if (n < 0.99f) fini = Time.time - debut; }
        b.Vrai("au démarrage, les phares baissent de 15 % pendant 0,6 s", Mathf.Abs(bas - 0.85f) < 0.01f && fini > 0.55f && fini < 0.72f, $"{bas:0.00} pendant {fini:0.00} s");
        // Phare qui hésite : 2 ou 3 éclats sur une bosse, jamais plus de 3 par seconde
        f.Hesite = -1;
        await Lancer(30f);
        c.Corps.AddForce(Vector3.up * 3.2f, ForceMode.VelocityChange);
        var instants = new List<float>(); bool noir = false, autreOk = true;
        for (float t = 0f; t < 2.5f; t += Time.deltaTime) { await b.Image(); float n = f.Niveau(Feu.Croisement, -1, true); if (n < 0.6f && !noir) instants.Add(Time.time); noir = n < 0.6f; autreOk &= f.Niveau(Feu.Croisement, 1, true) > 0.95f; }
        float ecart = 9f; for (int i = 1; i < instants.Count; i++) ecart = Mathf.Min(ecart, instants[i] - instants[i - 1]);
        b.Vrai("phare qui hésite : 2 ou 3 éclats, moins de 3 par seconde, puis il se reprend", instants.Count is 2 or 3 && ecart > 0.334f && !noir && autreOk, $"{instants.Count} éclats, écart {ecart:0.00} s");
        f.Hesite = 0;
        // Phare cassé
        h.GetComponent<VehicleGlassDamage>().BriserLaVitre("Glass_Headlight_L", h.transform.TransformPoint(-0.55f, 0.62f, 2.1f), Vector3.back);
        await b.Attendre(0.5f);
        b.Vrai("phare cassé : il n'éclaire plus, l'autre oui", !f.Faisceau(-1).enabled && f.Faisceau(1).enabled);
        // Un choc fort : détresse
        h.GetComponent<ChocsVehicule>().Simuler(new Vector3(0f, 0f, -9f), new Vector3(0f, 0.5f, 2f));
        await b.Attendre(0.5f);
        b.Vrai("choc fort : feux de détresse", e.Detresse);
        FeuxVehicule.Actif = false; await b.Attendre(0.4f);
        b.Vrai("coupés : plus aucune lampe", f.Niveau(Feu.Croisement, 1, true) == 0f && !f.Faisceau(1).enabled && HalosFeux.LumieresAllumees == 0);
        FeuxVehicule.Actif = true;
        b.ToutRelacher();
        EssaisVoiture.Ranger(b, h);
    }
    private static float Angle(Light l) => -Mathf.Asin(l.transform.forward.y) * Mathf.Rad2Deg;

    [Essai(G, 1021)]
    public static async Awaitable FeuxDesPNJ(Banc b)
    {
        await b.Placer(new Vector3(-120f, 0f, -196f));
        var autre = Voiture("Carthago406/Carthago406", new Vector3(-120f, 0.1f, -180f));
        var car = autre.GetComponent<CarController>(); var corps = autre.GetComponent<Rigidbody>();
        await b.Image(5);
        var f = autre.GetComponent<FeuxVehicule>(); var c = autre.GetComponent<LectureConduite>();
        car.AIControlled = true;
        corps.linearVelocity = Vector3.forward * 14f;
        car.SetAIInput(0.3f, 0f); await b.Attendre(0.5f);
        b.Vrai("PNJ qui roule : feux stop éteints", f.Niveau(Feu.Stop, 1, false) == 0f);
        car.SetAIInput(-0.5f, 0f);
        float t0 = Time.time;
        while (c.Frein <= 0.05f) { t0 = Time.time; await b.FinImage(); }
        while (f.Niveau(Feu.Stop, 1, false) < 0.99f) await b.FinImage();
        b.Vrai("PNJ qui freine : feux stop en moins de 0,1 s", Time.time - t0 < 0.1f, $"{(Time.time - t0) * 1000f:0} ms");
        for (float t = 0f; t < 6f && c.Vitesse > 0.55f; t += Time.deltaTime) await b.Image();
        car.SetAIInput(0f, 0f); await b.Attendre(0.8f);
        b.Vrai("PNJ arrêté : il garde le pied sur le frein", f.Niveau(Feu.Stop, 1, false) > 0.99f, $"{c.Vitesse:0.0} m/s");
        // Nuit : ses phares s'allument seuls ; quatre vraies lumières au plus, même avec dix voitures
        var autres = new List<GameObject>();
        for (int i = 0; i < 9; i++) { var o = Voiture("Carthago406/Carthago406", new Vector3(-112f + i % 3 * 5f, 0.1f, -185f + i / 3 * 8f)); autres.Add(o); }
        await b.Image(3);
        foreach (var o in autres) { o.GetComponent<CarController>().AIControlled = true; o.GetComponent<CarController>().SetAIInput(0f, 0f); }
        bool cycle = JourEtNuit.Actif; float heure = HeureJeu.Heure; int jour = HeureJeu.Jour;
        JourEtNuit.Actif = true; HeureJeu.Regler(jour, 22f);
        Time.timeScale = 6f;
        await b.Jusqua(() => f.Phares && autres.All(o => o.GetComponent<FeuxVehicule>().Phares), 60f);
        Time.timeScale = 1f; await b.Attendre(0.5f);
        int plus = 0; for (int i = 0; i < 60; i++) { await b.Image(); plus = Mathf.Max(plus, HalosFeux.LumieresAllumees); }
        b.Vrai("la nuit, chacun allume ses phares ; quatre vraies lumières au plus", f.Phares && f.Niveau(Feu.Croisement, 1, true) > 0.9f && plus == 4, $"{plus} lumières, {HalosFeux.Nombre} halos");
        JourEtNuit.Actif = cycle; HeureJeu.Regler(jour, heure);
        // Une ampoule grillée sur quarante
        int grillees = 0; for (int i = 1; i <= 4000; i++) if (Hasard.De("ampoule", i * 7919 | 1) < ReglagesVieVoiture.ParDefaut.partAmpouleGrillee) grillees++;
        b.Vrai("une voiture sur quarante a une ampoule grillée", grillees > 70 && grillees < 130, $"{grillees} sur 4000");
        // Le feu stop se voit à 150 m, en plein jour : la même image, frein puis pas frein
        foreach (var o in autres) Object.Destroy(o);
        autre.transform.position = new Vector3(-120f, autre.transform.position.y, -41.4f); Physics.SyncTransforms();
        corps.linearVelocity = Vector3.zero;
        await b.Attendre(0.6f);
        var cam = new GameObject("Œil").AddComponent<Camera>(); cam.enabled = false; cam.fieldOfView = 60f; cam.farClipPlane = 1000f;
        cam.transform.SetPositionAndRotation(new Vector3(-119.3f, 1.4f, -193.5f), Quaternion.identity);
        var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); cam.targetTexture = rt;
        cam.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>().renderPostProcessing = true;
        (int rouges, float force) Rouge()
        {
            cam.Render(); var t = new Texture2D(200, 100, TextureFormat.RGB24, false); var av = RenderTexture.active; RenderTexture.active = rt;
            t.ReadPixels(new Rect(860, 490, 200, 100), 0, 0); RenderTexture.active = av; int n = 0; float plusRouge = 0f;
            foreach (var p in t.GetPixels()) { float r = p.r - Mathf.Max(p.g, p.b); if (r > 0.25f) n++; plusRouge = Mathf.Max(plusRouge, r); }
            Object.Destroy(t); return (n, plusRouge);
        }
        await b.FinImage(); var avec = Rouge();
        { RenderTexture.active = rt; var g = new Texture2D(480, 270, TextureFormat.RGB24, false); g.ReadPixels(new Rect(720, 405, 480, 270), 0, 0); RenderTexture.active = null; System.IO.File.WriteAllBytes("Logs/Photos/feu_stop_150m.png", g.EncodeToPNG()); Object.Destroy(g); }
        car.SetAIInput(0.05f, 0f); await b.Attendre(0.4f); await b.FinImage(); var sans = Rouge();
        b.Vrai("feu stop visible à 150 m en plein jour", avec.rouges >= 8 && avec.rouges > sans.rouges * 3, $"{avec.rouges} points rouges au lieu de {sans.rouges}, force {avec.force:0.00}");
        Object.Destroy(cam.gameObject); rt.Release();
        Object.Destroy(autre);
    }
}
