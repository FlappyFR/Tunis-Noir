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
        for (int i = 0; i < 11; i++) l.Add(Voiture("Lada/Lada", new Vector3(-60f + (i % 4) * 4f, 0.05f, -52f + i / 4 * 8f)));
        l.Add(Voiture("Lada/Lada", new Vector3(-60f, 0.05f, 30f)));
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
}
