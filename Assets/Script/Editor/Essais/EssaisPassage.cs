using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Le vent et les objets frôlés (docs/FLOU_DE_VITESSE.md, partie 6).</summary>
public static class EssaisPassage
{
    private const string G = "Passages";

    /// <summary>Note, à chaque pas de la physique, quand la voiture est vraiment à côté de chaque objet.</summary>
    private class Chronometre : MonoBehaviour
    {
        public readonly List<Transform> objets = new List<Transform>();
        public readonly Dictionary<Transform, double> moments = new Dictionary<Transform, double>();
        private Vector3 avant; private double tAvant;
        private void FixedUpdate()
        {
            Vector3 p = GetComponent<Rigidbody>().position; double t = Time.fixedTimeAsDouble;
            foreach (var o in objets)
                if (avant.z < o.position.z && p.z >= o.position.z && p.z - avant.z < 5f) moments[o] = tAvant + (t - tAvant) * Mathf.InverseLerp(avant.z, p.z, o.position.z);
            (avant, tAvant) = (p, t);
        }
    }

    private static Transform Poteau(Transform parent, float x, float z)
    {
        var o = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        o.name = "Poteau d'essai"; o.transform.SetParent(parent, false);
        o.transform.localPosition = new Vector3(x, 2f, z); o.transform.localScale = new Vector3(0.1f, 2f, 0.1f);
        return o.transform;
    }

    private static void Aller(Habitacle h, float z)
    {
        h.transform.position = new Vector3(-110f, h.transform.position.y, z); Physics.SyncTransforms();
        h.GetComponent<LectureConduite>().Remettre();
    }

    [Essai(G, 1030)]
    public static async Awaitable VingtPoteaux(Banc b)
    {
        var h = await EssaisVitesse.AuVolant(b);
        var s = h.GetComponent<SonPassage>();
        h.GetComponent<EmetteurRadio>().Regler(null, 0, false);
        AudioSettings.GetDSPBufferSize(out int taille, out int nombre);
        b.Note($"tampon du son : {taille} × {nombre} à {AudioSettings.outputSampleRate} Hz, soit {1000f * taille / AudioSettings.outputSampleRate:0} ms par tampon");
        var decor = new GameObject("Vingt poteaux").transform;
        decor.position = new Vector3(-110f, 0f, 0f);
        var chrono = h.gameObject.AddComponent<Chronometre>();
        // Un à droite, un à gauche, à un mètre du flanc de la voiture
        float flanc = Enumerable.Range(0, h.Conduite.Voiture.WheelCount).Max(i => Mathf.Abs(h.transform.InverseTransformPoint(h.Conduite.Voiture.GetWheelCollider(i).transform.position).x)) + 0.13f;
        for (int i = 0; i < 20; i++) chrono.objets.Add(Poteau(decor, (i % 2 == 0 ? 1f : -1f) * (flanc + 1.05f), -120f + i * 9f));
        var recus = new List<SonPassage.Passage>(); var departs = new List<double>(); var autres = 0;
        void Recu(SonPassage.Passage p) { if (p.quoi.transform.parent == decor) { recus.Add(p); departs.Add(Time.timeAsDouble); } else autres++; }
        s.Passe += Recu;
        var roule = h.gameObject.AddComponent<EssaisVitesse.Rouler>();
        roule.kmh = 80f;
        // Force du son à gauche et à droite, pendant chaque souffle
        float[] g = new float[1024], d = new float[1024]; int bonCote = 0, entendus = 0, vus = 0; double jusque = 0; double sg = 0, sd = 0; int cote = 0;
        for (float t = 0f; t < 11f && h.transform.position.z < 75f; t += Time.deltaTime)
        {
            await b.Image();
            if (recus.Count > vus) { vus = recus.Count; cote = recus[vus - 1].cote; jusque = Time.timeAsDouble + 0.13; sg = sd = 0; }
            if (cote == 0) continue;
            AudioListener.GetOutputData(g, 0); AudioListener.GetOutputData(d, 1);
            sg += g.Sum(x => x * x); sd += d.Sum(x => x * x);
            if (Time.timeAsDouble > jusque) { entendus++; if (sd > sg == cote > 0) bonCote++; cote = 0; }
        }
        double ecart = 0; bool cotes = true;
        foreach (var p in recus) { if (chrono.moments.TryGetValue(p.quoi.transform, out double vrai)) ecart = System.Math.Max(ecart, System.Math.Abs(p.moment - vrai)); else ecart = 9; cotes &= p.cote == (p.quoi.transform.localPosition.x > 0f ? 1 : -1); }
        b.Vrai("le long de 20 poteaux : 20 sons", recus.Count == 20 && recus.Select(p => p.quoi).Distinct().Count() == 20, $"{recus.Count} sons, et {autres} pour autre chose");
        b.Vrai("du bon côté", cotes && entendus >= 18 && bonCote >= entendus * 0.9f, $"{bonCote} sur {entendus} plus forts du bon côté dans les haut-parleurs");
        b.Vrai("au bon moment, à 0,05 s près", ecart < 0.05, $"{ecart * 1000:0} ms au pire");
        if (recus.Count > 0) b.Egal("à 80 km/h, un poteau à 1 m : volume de 0,48", recus.Average(p => p.volume), 0.476f, 0.02f);
        // Coupé, rien
        SonPassage.Actif = false; int avant = recus.Count;
        Aller(h, -150f); await b.Attendre(2f);
        b.Vrai("coupé : aucun son", recus.Count == avant && Enumerable.Range(0, 2).All(i => s.VolumeDuMur(i * 2 - 1) == 0f));
        SonPassage.Actif = true;
        // Trop de poteaux : six par seconde, les plus proches
        foreach (Transform t in decor) Object.Destroy(t.gameObject);
        chrono.objets.Clear();
        for (int i = 0; i < 60; i++) Poteau(decor, flanc + (i % 2 == 0 ? 1.05f : 3.05f), -120f + i * 2.2f);
        recus.Clear(); departs.Clear(); Aller(h, -160f);
        await b.Attendre(7f);
        int parSeconde = departs.Count == 0 ? 0 : departs.Max(x => departs.Count(y => y > x - 1.0 && y <= x));
        b.Vrai("trop de poteaux : six sons par seconde au plus, les plus proches", parSeconde <= 6 && recus.Count >= 25 && recus.Count(p => p.distance < 2f) >= recus.Count * 0.9f, $"{parSeconde} par seconde, {recus.Count(p => p.distance < 2f)} proches sur {recus.Count}");
        // Au pas
        recus.Clear(); roule.kmh = 25f; Aller(h, -128f); await b.Attendre(3f);
        b.Vrai("à 25 km/h : aucun son", recus.Count == 0, $"{recus.Count}");
        s.Passe -= Recu;
        Object.Destroy(roule); Object.Destroy(decor.gameObject);
        await b.Image();
        EssaisVoiture.Ranger(b, h);
    }

    [Essai(G, 1031)]
    public static async Awaitable VoituresFrolees(Banc b)
    {
        var h = await EssaisVitesse.AuVolant(b);
        var s = h.GetComponent<SonPassage>();
        h.GetComponent<EmetteurRadio>().Regler(null, 0, false);
        var recus = new List<SonPassage.Passage>();
        s.Passe += p => { if (p.voiture) recus.Add(p); };
        var autre = EssaisVie.Voiture("Carthago406/Carthago406", new Vector3(-107f, 0.05f, -169f));
        await b.Image(30);
        var roule = h.gameObject.AddComponent<EssaisVitesse.Rouler>(); var suit = autre.AddComponent<EssaisVitesse.Rouler>();
        roule.kmh = suit.kmh = 80f;
        await b.Attendre(8f);
        b.Vrai("une voiture à la même vitesse, à côté : aucun « vouf »", recus.Count == 0 && Mathf.Abs(autre.transform.position.z - h.transform.position.z) < 4f, $"{recus.Count} sons, écart {autre.transform.position.z - h.transform.position.z:0.0} m");
        // Garée, puis croisée
        async Awaitable<float> Passer(float kmh)
        {
            recus.Clear(); suit.kmh = kmh;
            autre.transform.SetPositionAndRotation(new Vector3(-113f, autre.transform.position.y, kmh > 0f ? -40f : -100f), Quaternion.Euler(0f, 180f, 0f));
            Aller(h, -165f);
            await b.Attendre(4f);
            return recus.Count == 1 && recus[0].cote == -1 ? recus[0].volume : -1f;
        }
        float garee = await Passer(0f), croisee = await Passer(50f);
        b.Vrai("garée : un son, à gauche ; croisée : un son plus fort", garee > 0.2f && croisee > garee * 1.3f, $"{garee:0.00} puis {croisee:0.00}");
        Object.Destroy(roule); Object.Destroy(autre);
        await b.Image();
        EssaisVoiture.Ranger(b, h);
    }

    [Essai(G, 1032)]
    public static async Awaitable MursEtTunnel(Banc b)
    {
        var (h, rue) = await EssaisPhotosVitesse.DansLaRue(b, SceneEssai.Souterrain - 60f);
        var s = h.GetComponent<SonPassage>();
        h.GetComponent<EmetteurRadio>().Regler(null, 0, false);
        var roule = h.gameObject.AddComponent<EssaisVitesse.Rouler>(); roule.kmh = 60f;
        float origine = h.transform.position.z - (SceneEssai.Souterrain - 60f), dehors = 0f, dedans = 0f, ruelle = 0f, ruelleG = 0f; bool couvertDehors = false, couvertDedans = true;
        for (float t = 0f; t < 13f; t += Time.deltaTime)
        {
            await b.Image();
            float z = h.transform.position.z - origine;
            if (z > SceneEssai.Souterrain - 15f && z < SceneEssai.Souterrain - 3f) { dehors = Mathf.Max(dehors, s.Clarte); couvertDehors |= s.Couvert; }
            if (z > SceneEssai.Souterrain + 8f && z < SceneEssai.Souterrain + 60f) { dedans = Mathf.Max(dedans, s.Clarte); couvertDedans &= s.Couvert; }
            if (z > SceneEssai.Souterrain + 75f) { roule.kmh = 45f; }
            if (z > SceneEssai.Etroite - 12f) break;
        }
        b.Vrai("dans un tunnel, le son se referme", !couvertDehors && couvertDedans && dedans < dehors * 0.6f, $"{dehors:0} Hz dehors, {dedans:0} Hz dedans");
        // La ruelle : 4,4 m entre les murs, au milieu
        h.transform.position = new Vector3(EssaisPhotosVitesse.OrigineRue.x, h.transform.position.y, origine + SceneEssai.Etroite + 6f); Physics.SyncTransforms();
        for (float t = 0f; t < 2.5f; t += Time.deltaTime) { await b.Image(); ruelle = Mathf.Max(ruelle, s.VolumeDuMur(1)); ruelleG = Mathf.Max(ruelleG, s.VolumeDuMur(-1)); }
        b.Vrai("entre deux murs : un souffle continu de chaque côté", ruelle > 0.05f && ruelleG > 0.05f, $"{ruelleG:0.00} à gauche, {ruelle:0.00} à droite");
        Object.Destroy(roule); await b.Image();
        EssaisVoiture.Ranger(b, h); Object.Destroy(rue);
    }

    [Essai(G, 1033)]
    public static async Awaitable Vent(Banc b)
    {
        var h = await EssaisVitesse.AuVolant(b);
        var s = h.GetComponent<SonPassage>(); var radio = h.GetComponent<EmetteurRadio>(); var e = h.GetComponent<EquipementVoiture>();
        radio.Regler(null, 0, false);
        var o = OptionsDuJoueur.Actuelles; int moteur = o.moteur, pneus = o.pneus;
        var roule = h.gameObject.AddComponent<EssaisVitesse.Rouler>();
        async Awaitable<float> Mesurer(float kmh, bool vent, bool avecMoteur)
        {
            SonPassage.Vent = vent; o.moteur = avecMoteur ? 10 : 0; o.pneus = 0; roule.kmh = kmh;
            Aller(h, -175f);
            await b.Attendre(1.8f);
            float f = await EssaisVie.Moyenne(b, 2.2f);
            return f * f;
        }
        foreach (var (kmh, voulu) in new[] { (50f, 0.148f), (80f, 0.379f), (130f, 1f) })
        {
            roule.kmh = kmh; SonPassage.Vent = true; Aller(h, -175f); await b.Attendre(1f);
            b.Egal($"vent à {kmh:0} km/h", s.VolumeDuVent, voulu, 0.03f);
        }
        b.Appuyer(Key.W); // moteur en charge
        async Awaitable Comparer(string quoi)
        {
            float fond = await Mesurer(130f, false, false), leVent = await Mesurer(130f, true, false), leMoteur = await Mesurer(130f, false, true);
            float dv = 0.5f * EssaisVie.Db(Mathf.Max(1e-12f, leVent - fond)) * 1f, dm = 0.5f * EssaisVie.Db(Mathf.Max(1e-12f, leMoteur - fond));
            var source = h.GetComponentsInChildren<AudioSource>().First(x => x.name == "Vent");
            async Awaitable<float> Niveau() { SonPassage.Vent = true; Aller(h, -175f); await b.Attendre(1.2f); float m = 0f; for (int i = 0; i < 90; i++) { await b.Image(); m += source.volume / 90f; } return m; }
            float seul = await Niveau();
            radio.Regler(CatalogueRadio.ParDefaut.Stations.First(), 5, true); await b.Attendre(1f);
            float avecRadio = dv + EssaisVie.Db(await Niveau() / seul);
            // Un morceau peut commencer par un silence : on écoute jusqu'à trois fois
            float laRadio = 0f; int ecoutes = 0;
            for (; ecoutes < 3 && laRadio < fond * 1.2f; ecoutes++) laRadio = Mathf.Max(laRadio, await Mesurer(130f, false, false));
            float dr = 0.5f * EssaisVie.Db(Mathf.Max(1e-12f, laRadio - fond));
            b.Vrai($"130 km/h, {quoi} : le vent s'entend, sous le moteur et sous la radio à 5", dv > -50f && dv < dm && avecRadio < dr, $"vent {dv:0.0} dB ({avecRadio:0.0} avec la radio), moteur {dm:0.0}, radio {dr:0.0} (écoutée {ecoutes} fois, {(radio.HautParleur != null ? radio.HautParleur.clip.name : "rien")}), le reste {0.5f * EssaisVie.Db(fond):0.0}");
            radio.Regler(null, 0, false);
        }
        await Comparer("vitres fermées");
        float ferme = s.Clarte;
        for (int i = 0; i < 600 && e.VitreOuverte(-1) < 0.99f; i++) { e.BougerLaVitre(-1, 1); await b.Image(); }
        await b.Attendre(0.5f);
        SonPassage.Vent = true; roule.kmh = 130f; Aller(h, -175f); await b.Attendre(1f);
        b.Vrai("vitre ouverte : 1,8 fois plus de vent, et plus clair", Mathf.Abs(s.VolumeDuVent - 1.8f) < 0.05f && s.Clarte > ferme * 3f, $"{s.VolumeDuVent:0.00}, {ferme:0} puis {s.Clarte:0} Hz");
        await Comparer("vitre ouverte");
        b.ToutRelacher();
        SonPassage.Vent = false; await b.Attendre(0.5f);
        b.Vrai("coupé : plus de vent", s.VolumeDuVent == 0f);
        SonPassage.Vent = true; (o.moteur, o.pneus) = (moteur, pneus);
        Object.Destroy(roule); await b.Image();
        EssaisVoiture.Ranger(b, h);
    }
}
