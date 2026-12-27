using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>La rue réagit au passage (docs/FLOU_DE_VITESSE.md, partie 7).</summary>
public static class EssaisSillage
{
    private const string G = "Sillage";
    private static GameObject Prefab(string nom) => AssetDatabase.LoadAssetAtPath<GameObject>(PreparerLeSillage.Dossier + nom + ".prefab");
    private static ReagitAuSillage Poser(Transform parent, string nom, Vector3 ou, float yaw = 0f) => Object.Instantiate(Prefab(nom), ou, Quaternion.Euler(0f, yaw, 0f), parent).GetComponent<ReagitAuSillage>();

    private static void Aller(Habitacle h, float z, float kmh = 0f)
    {
        h.transform.SetPositionAndRotation(new Vector3(-110f, h.transform.position.y, z), Quaternion.identity); Physics.SyncTransforms();
        h.Conduite.Corps.linearVelocity = Vector3.forward * (kmh / 3.6f); h.Conduite.Corps.angularVelocity = Vector3.zero;
        h.Conduite.Remettre();
    }

    [Essai(G, 1040)]
    public static async Awaitable CentPassages(Banc b)
    {
        var h = await EssaisVitesse.AuVolant(b);
        var s = h.GetComponent<SillageVehicule>();
        b.Egal("à 50 km/h, une voiture : force de 0,39", SillageVehicule.ForceA(50f, 1f), 0.39f, 0.005f);
        // En roue libre au milieu des objets, puis dans une rue vide : la même trajectoire
        async Awaitable<List<Vector3>> Lancer()
        {
            Aller(h, -160f, 90f);
            var l = new List<Vector3>();
            for (int i = 0; i < 120; i++) { await Awaitable.FixedUpdateAsync(); l.Add(h.Conduite.Corps.position); }
            return l;
        }
        await Lancer();
        var vide1 = await Lancer(); var vide2 = await Lancer();
        var tas = new GameObject("Tas").transform;
        string[] noms = { "Feuille 1", "Papier à plat", "Feuille 2", "Sachet noir", "Feuille 3", "Papier froissé", "Sachet blanc" };
        for (int i = 0; i < 42; i++) Poser(tas, noms[i % noms.Length], new Vector3(-110f + (i * 37 % 40) * 0.09f - 1.8f, 0.004f, -140f + (i * 53 % 42) * 0.32f), i * 71f);
        for (int i = 0; i < 4; i++) Poser(tas, "Linge blanc", new Vector3(-108f, 2f, -138f + i * 2.5f), 90f);
        await b.Image(3);
        var plein = await Lancer();
        float Ecart(List<Vector3> x, List<Vector3> y) => x.Zip(y, (p, q) => Vector3.Distance(p, q)).Max();
        float hasard = Ecart(vide1, vide2), ecart = Ecart(vide1, plein);
        b.Vrai("la trajectoire ne change pas", ecart <= hasard + 0.0005f, $"{ecart * 1000f:0.00} mm au pire, {hasard * 1000f:0.00} mm entre deux passages à vide");
        int plus = 0, bouges = 0, objets = Object.FindObjectsByType<Transform>().Length; float plusHaut = 0f;
        var tous = tas.GetComponentsInChildren<ReagitAuSillage>(); var departs = tous.Select(o => o.transform.position).ToArray();
        var roule = h.gameObject.AddComponent<EssaisVitesse.Rouler>(); roule.kmh = 110f;
        for (int n = 0; n < 100; n++)
        {
            Aller(h, -147f, 110f);
            for (float t = 0f; t < 0.62f; t += Time.deltaTime) { await b.Image(); plus = Mathf.Max(plus, ReagitAuSillage.EnMouvement); foreach (var o in tous) plusHaut = Mathf.Max(plusHaut, o.Quoi == ReagitAuSillage.Genre.Etoffe ? 0f : o.transform.position.y); }
        }
        for (int i = 0; i < tous.Length; i++) if ((tous[i].transform.position - departs[i]).magnitude > 0.3f) bouges++;
        b.Vrai("cent passages : jamais plus de 12 en mouvement", plus > 3 && plus <= 12, $"{plus} au plus, {bouges} objets déplacés, jusqu'à {plusHaut:0.0} m de haut");
        b.Vrai("rien n'est créé en roulant", Object.FindObjectsByType<Transform>().Length <= objets + 2);
        roule.kmh = 0f; Aller(h, -100f);
        await b.Attendre(9f);
        b.Vrai("puis tout retombe et s'arrête", ReagitAuSillage.EnMouvement == 0 && tous.All(o => o.Quoi == ReagitAuSillage.Genre.Etoffe || o.transform.position.y < 0.12f && o.transform.position.y > -0.05f), $"{ReagitAuSillage.EnMouvement} en mouvement, le plus haut à {tous.Where(o => o.Quoi != ReagitAuSillage.Genre.Etoffe).Max(o => o.transform.position.y):0.00} m");
        // Coupé
        SillageVehicule.Actif = false; roule.kmh = 110f; Aller(h, -147f, 110f); await b.Attendre(0.5f);
        b.Vrai("coupé : rien ne bouge", ReagitAuSillage.EnMouvement == 0);
        SillageVehicule.Actif = true;
        Object.Destroy(roule); Object.Destroy(tas.gameObject); await b.Image();
        EssaisVoiture.Ranger(b, h);
    }

    [Essai(G, 1041)]
    public static async Awaitable LingeEtPigeons(Banc b)
    {
        var h = await EssaisVitesse.AuVolant(b);
        var g = new GameObject("Rue vivante").transform;
        var linge = Poser(g, "Linge blanc", new Vector3(-107.6f, 2f, -120f), 90f);
        var papier = Poser(g, "Papier à plat", new Vector3(-108.6f, 0.004f, -118f));
        var pigeons = Enumerable.Range(0, 6).Select(i => Poser(g, "Pigeon", new Vector3(-110.6f + i * 0.35f, 0f, -80f + (i * 5 % 4) * 0.4f), i * 60f)).ToArray();
        var perchoirs = pigeons.Select(p => p.transform.position).ToArray();
        var roule = h.gameObject.AddComponent<EssaisVitesse.Rouler>();
        async Awaitable<(float linge, float papier)> Passer(float kmh, float jusque)
        {
            Aller(h, -140f, kmh); roule.kmh = kmh; float gonfle = 0f; Vector3 p = papier.transform.position; float loin = 0f;
            for (float t = 0f; t < 8f && h.transform.position.z < jusque; t += Time.deltaTime) { await b.Image(); gonfle = Mathf.Max(gonfle, Mathf.Abs(linge.Gonflement)); loin = Mathf.Max(loin, (papier.transform.position - p).magnitude); }
            return (gonfle, loin);
        }
        SillageVehicule.Poussiere = true;
        var lent = await Passer(28f, -112f); int sansPoussiere = VehicleFx.RoadPuffs;
        var doux = await Passer(40f, -108f);
        b.Vrai("à 40 km/h (force 0,25) : ni papier ni linge ne bouge", doux.linge == 0f && doux.papier < 0.001f, $"linge {doux.linge:0.00} m, papier {doux.papier:0.00} m");
        var fort = await Passer(60f, -104f); int poussiere = VehicleFx.RoadPuffs;
        b.Vrai("à 60 km/h : ils bougent", fort.linge > 0.08f && fort.papier > 0.2f, $"linge {fort.linge:0.00} m, papier {fort.papier:0.00} m");
        b.Vrai("poussière à partir de 30 km/h seulement", sansPoussiere == 0 && poussiere > 5, $"{sansPoussiere} à 28 km/h, {poussiere} bouffées à 60");
        roule.kmh = 0f; Aller(h, -140f); await b.Attendre(6f);
        b.Vrai("le linge s'est immobilisé", linge.Gonflement == 0f && !linge.Bouge);
        b.Vrai("les pigeons sont restés : aucune voiture à moins de 15 m", pigeons.All(p => !p.EnVol));
        Aller(h, -130f, 60f); roule.kmh = 60f;
        var a = new float[pigeons.Length]; float plusPres = 99f;
        for (float t = 0f; t < 6f && h.transform.position.z < -60f; t += Time.deltaTime)
        {
            await b.Image();
            for (int i = 0; i < a.Length; i++) { if (a[i] == 0f && pigeons[i].EnVol) a[i] = pigeons[i].transform.position.z - h.transform.position.z; plusPres = Mathf.Min(plusPres, (pigeons[i].transform.position - h.transform.position - Vector3.up * 0.7f).magnitude); }
        }
        b.Vrai("les pigeons décollent avant l'arrivée de la voiture", a.All(x => x > 4f && x <= 15.5f), string.Join(", ", a.Select(x => x.ToString("0.0"))) + $" m ; au plus près {plusPres:0.0} m");
        roule.kmh = 0f; Aller(h, -50f);
        float attendu = 0f; while (attendu < 25f && pigeons.Any(p => p.EnVol)) { attendu += Time.deltaTime; await b.Image(); }
        b.Vrai("puis ils reviennent se poser au même endroit", pigeons.All(p => !p.EnVol) && pigeons.Select((p, i) => (p.transform.position - perchoirs[i]).magnitude).Max() < 0.01f, $"{attendu:0} s");
        Object.Destroy(roule); Object.Destroy(g.gameObject); await b.Image();
        EssaisVoiture.Ranger(b, h);
    }

    [Essai(G, 1042)]
    public static async Awaitable PassantsFroles(Banc b)
    {
        var h = await EssaisVitesse.AuVolant(b);
        var roule = h.gameObject.AddComponent<EssaisVitesse.Rouler>();
        // À un mètre du flanc, tournés vers la rue ; le dernier a un mur dans le dos
        var gens = new[] { 0.1f, 0.5f, 0.9f, 0.5f }.Select((t, i) => GensDEssai.Blessable(new Vector3(-108.15f, 0f, -110f + i * 4f), i == 1 ? 180f : -90f, "Passant " + (i + 1), 0.5f, t).GetComponent<CorpsPNJ>()).ToArray();
        var mur = GameObject.CreatePrimitive(PrimitiveType.Cube); mur.transform.SetPositionAndRotation(new Vector3(-107.55f, 1f, -98f), Quaternion.identity); mur.transform.localScale = new Vector3(0.3f, 2f, 2f);
        await b.Attendre(1f);
        var recus = new List<(PassantFrole p, FaceALaVoiture f)>();
        System.Action<PassantFrole, FaceALaVoiture> note = (p, f) => recus.Add((p, f));
        PassantFrole.Reagit += note;
        async Awaitable Passer(float kmh, float secondes) { roule.kmh = kmh; Aller(h, -140f, kmh); await b.Attendre(secondes); roule.kmh = 0f; Aller(h, -40f); }
        await Passer(36f, 6f);
        b.Vrai("à 36 km/h : personne ne réagit", recus.Count == 0, $"{recus.Count}");
        var avant = gens.Select(x => x.transform.position).ToArray();
        await Passer(60f, 3.4f);
        float premier = Time.time;
        b.Vrai("à 60 km/h, à un mètre : chacun réagit une fois", recus.Count == 4 && recus.Select(x => x.p).Distinct().Count() == 4, $"{recus.Count}");
        b.Vrai("selon son tempérament : rien, un geste, de la colère", recus.Count == 4 && recus[0].f == FaceALaVoiture.Rien && recus[1].f == FaceALaVoiture.Geste && recus[2].f == FaceALaVoiture.Colere, string.Join(", ", recus.Select(x => x.f)));
        await b.Attendre(1.5f);
        var recul = gens.Select((x, i) => x.transform.position.x - avant[i].x).ToArray();
        b.Vrai("un pas en arrière, debout", recul.Take(3).All(x => x > 0.08f && x < 1f) && gens.All(x => x.Debout), string.Join(", ", recul.Select(x => (x * 100f).ToString("0"))) + " cm");
        b.Vrai("contre un mur : il ne recule pas et ne tombe pas", Mathf.Abs(recul[3]) < 0.25f && gens[3].Debout);
        await Passer(60f, 3.4f);
        b.Vrai("deuxième voiture, moins de 20 s après : aucune réaction", recus.Count == 4 && Time.time - premier < 20f, $"{recus.Count}, {Time.time - premier:0} s après");
        await b.Attendre(Mathf.Max(0f, 20f - (Time.time - premier)));
        for (int i = 0; i < 3; i++) { gens[i].GetComponent<CharacterController>().enabled = false; gens[i].transform.position = avant[i]; gens[i].GetComponent<CharacterController>().enabled = true; }
        await Passer(60f, 3.4f);
        b.Vrai("après 20 s : ils réagissent de nouveau", recus.Count >= 7, $"{recus.Count}");
        PassantFrole.Reagit -= note;
        Object.Destroy(roule); Object.Destroy(mur); GensDEssai.Vider(); await b.Image();
        EssaisVoiture.Ranger(b, h);
    }

    [Essai("PhotosSillage", 964)]
    public static async Awaitable Photos(Banc b)
    {
        var (h, rue) = await EssaisPhotosVitesse.DansLaRue(b, 6f);
        SceneEssai.Legers(rue.transform);
        var o = EssaisPhotosVitesse.OrigineRue;
        var gens = GensDEssai.Blessable(o + new Vector3(4.5f, 0.14f, 66f), -90f, "Passant", 0.5f, 0.9f);
        FlouVitesse.Actif = false;
        var e = new EssaisPhotosVitesse.Ecran();
        var vue = e.cam.gameObject.AddComponent<OeilPose>();
        var roule = h.gameObject.AddComponent<EssaisVitesse.Rouler>();
        async Awaitable Prendre(string nom, Vector3 oeil, Vector3 vers, float jusque, float kmh, float apres = 0f)
        {
            (vue.place, vue.vers) = (o + oeil, o + vers);
            roule.kmh = kmh;
            for (float t = 0f; t < 8f && kmh > 0f && h.transform.position.z - o.z < jusque; t += Time.deltaTime) await b.Image();
            await b.Attendre(apres); await b.FinImage(); await b.Image();
            e.Photo(nom);
        }
        await Prendre("sil_1", new Vector3(1.2f, 0.7f, 44f), new Vector3(3.6f, 0f, 47f), 0f, 0f, 1f);
        await Prendre("sil_2", new Vector3(-1.5f, 0.6f, 95.6f), new Vector3(1.4f, 0.1f, 99.5f), 0f, 0f, 0.3f);
        await Prendre("sil_3", new Vector3(-3.4f, 1.6f, 56f), new Vector3(4.6f, 1.1f, 64.5f), 0f, 0f, 0.3f);
        await Prendre("sil_4", new Vector3(-2.6f, 1.2f, 36f), new Vector3(3f, 0.9f, 48f), 48.5f, 80f);
        await Prendre("sil_5", new Vector3(-3.4f, 1.6f, 56f), new Vector3(4.6f, 1.1f, 64.5f), 67f, 80f);
        await Prendre("sil_6", new Vector3(-3f, 1.3f, 88f), new Vector3(1.4f, 1.9f, 99f), 93f, 80f);
        e.Fermer(); Object.Destroy(vue); Object.Destroy(roule); FlouVitesse.Actif = true;
        GensDEssai.Vider(); await b.Image();
        EssaisVoiture.Ranger(b, h); Object.Destroy(rue);
    }

    /// <summary>La caméra posée sur le trottoir.</summary>
    [DefaultExecutionOrder(295)]
    private class OeilPose : MonoBehaviour
    {
        public Vector3 place, vers;
        private void LateUpdate() { transform.SetPositionAndRotation(place, Quaternion.LookRotation(vers - place)); GetComponent<Camera>().fieldOfView = 48f; }
    }
}
