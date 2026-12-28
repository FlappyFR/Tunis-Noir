using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>La route sous la pluie : adhérence, flaques, aquaplaning, gerbes, essuie-glaces (docs/METEO.md, partie 4).</summary>
public static class EssaisRouteMouillee
{
    private const string G = "RouteMouillee";
    private static Vector3 Ici(float x, float y, float z) => SceneEssai.RueMeteo + new Vector3(x, y, z);

    [Essai(G, 550)]
    public static async Awaitable TableauxDeLaRoute(Banc b)
    {
        float A(float h, float s = 0f, bool savon = false, float g = 0f) => EffetsMeteoConduite.Adherence(h, s, savon, g);
        b.Vrai("sec : exactement 1", A(0f) == 1f && EffetsMeteoConduite.AvecFlottement(1f, 0f) == 1f);
        b.Vrai("humide 0,85, mouillé 0,7, sable 0,75, première pluie 0,6, grêle 0,5", Mathf.Approximately(A(0.5f), 0.85f) && Mathf.Approximately(A(1f), 0.7f) && Mathf.Approximately(A(0f, 1f), 0.75f) && A(1f, 1f, true) == 0.6f && A(1f, 1f, true, 1f) == 0.5f);
        string faux = "";
        foreach (var (mm, debut) in new[] { (3f, 95f), (5f, 85f), (8f, 70f), (11f, 55f), (40f, 55f) })
            if (EffetsMeteoConduite.Flottement(mm, debut) != 0f || EffetsMeteoConduite.Flottement(mm, debut + 15f) != 1f || EffetsMeteoConduite.Flottement(mm, debut + 3f) <= 0f) faux += mm + " mm ; ";
        b.Vrai("l'eau soulève le pneu aux vitesses du tableau", faux == "" && EffetsMeteoConduite.Flottement(2.9f, 200f) == 0f, faux);
        b.Egal("vent de 70 km/h, plein travers, à 120 km/h : 0,4 m/s²", EffetsMeteoConduite.Poussee(70f, 120f, 90f), 0.4f, 0.001f);
        b.Vrai("rien sous 60 km/h, ni sous 50 km/h de vent, ni de face", EffetsMeteoConduite.Poussee(70f, 60f, 90f) == 0f && EffetsMeteoConduite.Poussee(49f, 120f, 90f) == 0f && EffetsMeteoConduite.Poussee(70f, 120f, 0f) == 0f);
        float Al(Ciel c) => EffetsMeteoConduite.Allure(FicheMeteo.De(c).Etat(0f));
        b.Vrai("les autres : normal au soleil, × 0,85 sous la pluie, × 0,65 sous l'orage, × 0,5 dans le sable", Al(Ciel.GrandSoleil) == 1f && Mathf.Abs(Al(Ciel.Pluie) - 0.85f) < 0.02f && Mathf.Abs(Al(Ciel.Orage) - 0.65f) < 0.02f && Mathf.Abs(Al(Ciel.VentDeSable) - 0.5f) < 0.03f, $"{Al(Ciel.Pluie):0.00} {Al(Ciel.Orage):0.00} {Al(Ciel.VentDeSable):0.00}");
        b.Vrai("trois vitesses de balais, selon la pluie", EquipementVoiture.VitesseDesBalais(0f) == 0 && EquipementVoiture.VitesseDesBalais(5f) == 1 && EquipementVoiture.VitesseDesBalais(30f) == 2 && EquipementVoiture.VitesseDesBalais(40f) == 3);
        await b.Image();
    }

    // De 0 à 80 km/h puis un freinage à fond : temps, distance d'arrêt, écart de côté
    internal static async Awaitable<(float temps, float arret, float cote)> Mesurer(Banc b, Habitacle h, bool elan)
    {
        var c = h.Conduite; var corps = c.Corps;
        b.ToutRelacher();
        h.transform.SetPositionAndRotation(new Vector3(-110f, 0.05f, -170f), Quaternion.identity); corps.position = h.transform.position; corps.rotation = Quaternion.identity;
        corps.linearVelocity = corps.angularVelocity = Vector3.zero; Physics.SyncTransforms(); c.Remettre();
        await b.Attendre(1f);
        float t = 0f;
        b.Appuyer(Key.W);
        if (elan) while (c.VitesseKmh < 80f && t < 20f) { await b.Image(); t += Time.deltaTime; }
        corps.linearVelocity = new Vector3(0f, corps.linearVelocity.y, 80f / 3.6f); b.Relacher(Key.W);
        await b.Image(3);
        corps.linearVelocity = new Vector3(0f, corps.linearVelocity.y, 80f / 3.6f);
        Vector3 depart = corps.position;
        b.Appuyer(Key.S);
        for (float x = 0f; x < 12f && corps.linearVelocity.z > 0.3f; x += Time.deltaTime) await b.Image();
        b.ToutRelacher();
        return (t, corps.position.z - depart.z, corps.position.x - depart.x);
    }

    [Essai(G, 551)]
    public static async Awaitable FreinerSurLeMouille(Banc b)
    {
        var h = await EssaisVitesse.AuVolant(b, -170f);
        var m = h.GetComponent<EffetsMeteoConduite>();
        Meteo.Actif = false;
        var avant = await Mesurer(b, h, true);
        await EssaisPluie.Temps(b, Ciel.Couvert);
        var sec = await Mesurer(b, h, true);
        b.Vrai("par temps sec, la météo ne change rien : même élan, même freinage, à 1 % près", Mathf.Abs(sec.temps / avant.temps - 1f) < 0.01f && Mathf.Abs(sec.arret / avant.arret - 1f) < 0.01f && !m.Agit, $"0 à 80 en {avant.temps:0.00} puis {sec.temps:0.00} s, arrêt en {avant.arret:0.00} puis {sec.arret:0.00} m");
        sec = await Mesurer(b, h, false); // la même mesure, sans l'élan, pour comparer ce qui est comparable
        SolMouille.D.humidite = 1f; await b.Image(10);
        SolMouille.D.humidite = 1f;
        var mouille = await Mesurer(b, h, false);
        b.Egal("sol mouillé : on s'arrête 1,43 fois plus loin", mouille.arret / sec.arret, 1.43f, 1.43f * 0.05f);
        SolMouille.D.humidite = 0.5f; await b.Image(10);
        SolMouille.D.humidite = 0.55f; var humide = await Mesurer(b, h, false);
        b.Egal("sol humide : 1,18 fois", humide.arret / sec.arret, 1.18f, 1.18f * 0.05f);
        SolMouille.Secher(); await b.Image(20);
        var fin = await Mesurer(b, h, false);
        b.Vrai("le sol sec de nouveau : exactement 1 sous chaque roue", Enumerable.Range(0, 4).All(i => m.AdherenceDe(i) == 1f) && Mathf.Abs(fin.arret / sec.arret - 1f) < 0.01f, $"{fin.arret:0.00} m");
        EssaisVoiture.Ranger(b, h);
        EssaisPluie.Rendre(); await b.Image(2);
    }

    // La voiture lancée dans la rue de la météo
    private static async Awaitable<Habitacle> Auto(Banc b, float z)
    {
        await b.Placer(Ici(-6f, 0.2f, z));
        var h = await EssaisVoiture.Auto(b, Ici(2f, 0.06f, z));
        b.Joueur.GetComponent<PlayerVehicleInteraction>().MonterToutDeSuite(h.GetComponent<EnterableVehicle>());
        await b.Image(15);
        return h;
    }
    private static void Lancer(Habitacle h, Vector3 ou, float kmh)
    {
        var c = h.Conduite;
        h.transform.SetPositionAndRotation(ou, Quaternion.identity); c.Corps.position = ou; c.Corps.rotation = Quaternion.identity;
        c.Corps.angularVelocity = Vector3.zero; c.Corps.linearVelocity = Vector3.forward * (kmh / 3.6f); Physics.SyncTransforms(); c.Remettre();
    }

    [Essai(G, 552)]
    public static async Awaitable Aquaplaning(Banc b)
    {
        await b.Placer(Ici(-6f, 0.2f, 20f)); await EssaisPluie.Temps(b, Ciel.Couvert);
        var h = await Auto(b, 20f); var m = h.GetComponent<EffetsMeteoConduite>(); var c = h.Conduite;
        SolMouille.D.plein = 40f; SolMouille.D.evapore = 0f; await b.Image(3);
        var roule = h.gameObject.AddComponent<EssaisVitesse.Rouler>();
        async Awaitable<(float flotte, float eau, float bruit)> Traverser(float kmh)
        {
            Lancer(h, Ici(0f, 0.06f, SceneEssai.Flaques[0] - 22f), kmh); roule.kmh = kmh;
            float f = 0f, e = 0f, bruit = 1f;
            while (h.transform.position.z < Ici(0f, 0f, SceneEssai.Flaques[0] + 6f).z)
            {
                await b.Image();
                if (Mathf.Abs(h.transform.position.z - Ici(0f, 0f, SceneEssai.Flaques[0]).z) > 5f) continue;
                f = Mathf.Max(f, m.Flotte); e = Mathf.Max(e, m.ProfondeurDe(0)); bruit = Mathf.Min(bruit, h.GetComponent<EauDesRoues>().Chuintement);
            }
            return (f, e, bruit);
        }
        var lent = await Traverser(65f); var vite = await Traverser(85f);
        b.Egal("l'eau sous la roue est celle de la carte", lent.eau, 8f, 0.4f);
        b.Vrai("flaque de 8 mm : aucun flottement à 65 km/h, complet à 85", lent.flotte == 0f && vite.flotte > 0.99f, $"{lent.flotte:0.00} et {vite.flotte:0.00}");
        b.Vrai("quand elle flotte, le bruit des pneus s'arrête", vite.bruit < 0.01f && lent.bruit > 0.1f, $"{lent.bruit:0.00} et {vite.bruit:0.00}");
        Object.Destroy(roule); await b.Image(2);

        // Roues droites dans la flaque de droite
        string trace = "";
        async Awaitable<(float cote, float cap)> Lacher(float plein)
        {
            SolMouille.D.plein = plein; SolMouille.D.evapore = 0f; await b.Image(3);
            Lancer(h, Ici(2.1f, 0.06f, SceneEssai.Flaques[1] - 16f), 80f);
            float x0 = h.transform.position.x;
            float marque = 0f; trace = "";
            while (h.transform.position.z < Ici(0f, 0f, SceneEssai.Flaques[1] + 16f).z)
            {
                await b.Image(); float z = h.transform.position.z - Ici(0f, 0f, SceneEssai.Flaques[1]).z; if (z < marque - 16f) continue; marque += 4f;
                trace += $"{z:0}m {Mathf.DeltaAngle(0f, h.transform.eulerAngles.y):0.0}° [" + string.Join(" ", Enumerable.Range(0, 4).Select(i => $"{m.AdherenceDe(i):0.0}/{m.ProfondeurDe(i):0}/{c.Voiture.GetWheelCollider(i).brakeTorque:0}/{c.Voiture.GetWheelCollider(i).rpm:0}")) + "] ; ";
            }
            return (h.transform.position.x - x0, Mathf.DeltaAngle(0f, h.transform.eulerAngles.y));
        }
        var sec = await Lacher(0f); var eau = await Lacher(40f);
        b.Vrai("deux roues dans l'eau à 80 km/h : la voiture tire du côté de la flaque", eau.cap > sec.cap + 0.3f && eau.cote > sec.cote + 0.03f, $"{eau.cap - sec.cap:0.0}°, {(eau.cote - sec.cote) * 100f:0} cm vers la droite"); if (eau.cap < sec.cap + 0.3f) b.Note(trace);

        b.Appuyer(Key.W); var gaz = await Lacher(40f); b.ToutRelacher();
        b.Vrai("en accélérant aussi, sans partir en toupie", gaz.cap > 0.3f && gaz.cap < 35f, $"{gaz.cap:0.0}°, {gaz.cote * 100f:0} cm");
        // En flottant, le volant ne sert plus à rien
        async Awaitable<float> Braquer(float plein)
        {
            SolMouille.D.plein = plein; SolMouille.D.evapore = 0f; b.ToutRelacher(); await b.Image(3);
            Lancer(h, Ici(0f, 0.06f, SceneEssai.Flaques[0] - 8f), 90f); b.Appuyer(Key.D);
            while (h.transform.position.z < Ici(0f, 0f, SceneEssai.Flaques[0] + 8f).z) await b.Image();
            b.ToutRelacher(); return Mathf.DeltaAngle(0f, Mathf.Atan2(c.Corps.linearVelocity.x, c.Corps.linearVelocity.z) * Mathf.Rad2Deg);
        }
        float tourne = await Braquer(0f), glisse = await Braquer(40f);
        b.Vrai("elle continue tout droit, quoi qu'on fasse", Mathf.Abs(glisse) < Mathf.Abs(tourne) * 0.4f, $"{glisse:0.0}° contre {tourne:0.0}° à sec");
        EssaisVoiture.Ranger(b, h); EssaisPluie.Rendre(); await b.Image(2);
    }

    [Essai(G, 553)]
    public static async Awaitable ChaqueFlaqueSeVoit(Banc b)
    {
        await b.Placer(Ici(-6f, 0.2f, 100f)); await EssaisPluie.Temps(b, Ciel.Couvert); CarteAbri.Refaire();
        SolMouille.D.plein = 40f; await b.Image(5);
        var carte = CarteFlaques.Toutes[0];
        // Un papier ou un sac posé sur l'eau cache la flaque : ce n'est pas ce qu'on mesure
        var papiers = Object.FindObjectsByType<ReagitAuSillage>(FindObjectsInactive.Exclude).SelectMany(r => r.GetComponentsInChildren<Renderer>()).Where(r => r.enabled).ToArray(); foreach (var r in papiers) r.enabled = false;
        var cam = new GameObject("Œil d'essai").AddComponent<Camera>(); cam.enabled = false; cam.fieldOfView = 60f; cam.farClipPlane = 80f;
        const int L = 960, H = 540; var rt = new RenderTexture(L, H, 24); cam.aspect = L / (float)H; cam.targetTexture = rt;
        string ou = ""; int vues = 0, cachees = 0, fausses = 0, seches = 0;
        foreach (float z in SceneEssai.Flaques)
        {
            await b.Placer(Ici(-6f, 0.2f, z)); await b.Image(4);
            cam.transform.SetPositionAndRotation(Ici(0f, 1.5f, z - 20f), Quaternion.Euler(4f, 0f, 0f)); // l'œil d'un conducteur, 10 m avant
            await b.FinImage();
            Color32[] Voir(float mm) { Shader.SetGlobalVector("_NiveauFlaques", new Vector4(mm, 0f, 0f, 0f)); cam.Render(); RenderTexture.active = rt; var t = new Texture2D(L, H, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, L, H), 0, 0); RenderTexture.active = null; var c = t.GetPixels32(); Object.Destroy(t); return c; }
            var avec = Voir(40f); var sans = Voir(0f);
            for (float dz = -12f; dz <= 12f; dz += 0.5f)
                for (float x = -3.6f; x <= 3.6f; x += 0.3f)
                {
                    var p = Ici(x, 0f, z + dz); float mm = carte.Creux(p); p.y -= mm * 0.001f;
                    var s = cam.WorldToViewportPoint(p); int i = Mathf.FloorToInt(s.x * L), j = Mathf.FloorToInt(s.y * H);
                    if (s.z < 1f || i < 0 || j < 0 || i >= L || j >= H || CarteAbri.Abrite(p + Vector3.up * 0.3f)) continue;
                    var q = avec[j * L + i]; var r = sans[j * L + i];
                    bool vu = Mathf.Abs(q.r - r.r) + Mathf.Abs(q.g - r.g) + Mathf.Abs(q.b - r.b) > 6;
                    if (mm >= 3f) { if (vu) vues++; else { cachees++; if (cachees % 40 == 1) ou += $"({p.x - SceneEssai.RueMeteo.x:0.0}, {p.z - SceneEssai.RueMeteo.z:0.0}) {mm:0} mm {q.r}/{r.r}, devant : {(Physics.Linecast(cam.transform.position, p + Vector3.up * 0.03f, out var devant) ? devant.collider.transform.root.name + "/" + devant.collider.name : "rien")} ; "; } } else if (mm <= 0.05f) { if (vu) fausses++; else seches++; }
                }
        }
        b.Vrai("chaque creux de 3 mm ou plus se voit, et rien d'autre ne brille", vues > 200 && cachees == 0 && fausses == 0 && seches > 100, $"{vues} vues, {cachees} cachées, {fausses} fausses, {seches} sèches {ou}");
        rt.Release(); Object.Destroy(cam.gameObject); foreach (var r in papiers) if (r != null) r.enabled = true;
        EssaisPluie.Rendre(); await b.Image(2);
    }

    [Essai(G, 554)]
    public static async Awaitable BalaisEtPareBrise(Banc b)
    {
        await b.Placer(Ici(-6f, 0.2f, 20f)); await EssaisPluie.Temps(b, Ciel.Pluie);
        var h = await Auto(b, 150f); var e = h.GetComponent<EquipementVoiture>(); var v = h.GetComponent<PareBriseMouille>();
        float t = await b.Jusqua(() => e.EssuieGlaces > 0, 8f);
        b.Vrai("le conducteur les met tout seul après trois secondes de pluie, à la bonne vitesse", e.EssuieGlaces == 2 && t < 7f, $"vitesse {e.EssuieGlaces} après {t:0.0} s");
        await b.Attendre(9f);
        b.Vrai("les gouttes disparaissent dans l'arc, et restent autour", v.Eau > 0.5f && v.DansLArc(0) < 0.2f && v.DansLArc(1) < 0.2f, $"{v.Eau:0.00} autour, {v.DansLArc(0):0.00} et {v.DansLArc(1):0.00} dedans");
        await b.Taper(Key.O); await b.Attendre(1.2f); int un = e.EssuieGlaces; await b.Attendre(5f);
        b.Vrai("un appui : la vitesse suivante, et son choix tient", un == 3 && e.EssuieGlaces == 3, $"{un} puis {e.EssuieGlaces}");
        await b.Taper(Key.O); await b.Attendre(5f);
        b.Vrai("encore un : arrêt, malgré la pluie", e.EssuieGlaces == 0);
        await b.Attendre(8f); b.Vrai("sans eux, on n'y voit plus", v.DansLArc(0) > 0.4f, v.DansLArc(0));
        EssaisCiel.Mettre(Ciel.GrandSoleil, 14f); await b.Attendre(7f); EssaisCiel.Mettre(Ciel.Pluie, 14f); await b.Jusqua(() => e.EssuieGlaces > 0, 8f); int remis = e.EssuieGlaces;
        EssaisCiel.Mettre(Ciel.GrandSoleil, 14f); t = await b.Jusqua(() => e.EssuieGlaces == 0, 12f);
        b.Vrai("la pluie suivante : de nouveau tout seul, puis coupés cinq secondes après la fin", remis == 2 && t > 4.5f && t < 9f, $"{remis}, {t:0.0} s");
        EssaisVoiture.Ranger(b, h); EssaisPluie.Rendre(); await b.Image(2);
    }

    [Essai(G, 555)]
    public static async Awaitable GerbeSurUnPassant(Banc b)
    {
        await b.Placer(Ici(-6f, 0.2f, 100f)); await EssaisPluie.Temps(b, Ciel.Couvert); SolMouille.D.plein = 40f;
        var h = await Auto(b, 70f);
        var qui = GensDEssai.Creer(Ici(4.9f, 0.16f, SceneEssai.Flaques[1]), 270f, "Trempé");
        await b.Image(10);
        string q = Quartier.De(qui.transform.position); var avant = LaRue.Reputation(q); int fois = 0;
        System.Action<CorpsPNJ> compter = p => { if (p == qui) fois++; }; EffetsMeteoConduite.Eclabousse += compter;
        var roule = h.gameObject.AddComponent<EssaisVitesse.Rouler>(); float gerbe = 0f; int gouttes = 0; bool reagit = false;
        async Awaitable Passer(float kmh, bool photo = false)
        {
            Lancer(h, Ici(2.1f, 0.06f, SceneEssai.Flaques[1] - 20f), kmh); roule.kmh = kmh; gerbe = 0f; gouttes = 0; bool prise = !photo;
            while (h.transform.position.z < Ici(0f, 0f, SceneEssai.Flaques[1] + 14f).z)
            {
                await b.Image(); gerbe = Mathf.Max(gerbe, h.GetComponent<EauDesRoues>().Gerbe); gouttes = Mathf.Max(gouttes, VehicleFx.WaterDrops);
                if (!prise && h.transform.position.z > Ici(0f, 0f, SceneEssai.Flaques[1] + 2f).z) { prise = true; await b.FinImage(); b.PhotoMonde(Ici(6.5f, 1.6f, SceneEssai.Flaques[1] + 9f), Ici(2.5f, 0.6f, SceneEssai.Flaques[1]), 50f); }
                reagit |= qui.TryGetComponent<PassantFrole>(out var r) && r.EnCours && r.Actuelle != FaceALaVoiture.Rien;
            }
        }
        await Passer(20f); b.Vrai("à 20 km/h, aucune gerbe", gerbe == 0f && fois == 0);
        b.OuvrirPlanche(960, 540, 1, 1); await Passer(60f, true); b.FermerPlanche("gerbe");
        b.Vrai("à 60 km/h, une gerbe jusqu'au trottoir", gerbe > 0.7f && gouttes > 20, $"{gerbe:0.0} m, {gouttes} paquets d'eau");
        b.Vrai("il est trempé, il réagit, et le respect baisse de 2", fois == 1 && reagit && Mathf.Abs(LaRue.Reputation(q).x - avant.x + 2f) < 0.01f, $"{fois} fois, réagit {reagit}, respect {LaRue.Reputation(q).x - avant.x}");
        await Passer(60f); b.Vrai("une seule fois par jour", fois == 1);
        EffetsMeteoConduite.Eclabousse -= compter; LaRue.Ajouter(q, avant.x - LaRue.Reputation(q).x, 0f);
        GensDEssai.Vider(); EssaisVoiture.Ranger(b, h); EssaisPluie.Rendre(); await b.Image(2);
    }

    [Essai(G, 556)]
    public static async Awaitable PhotosDeLaRoute(Banc b)
    {
        await b.Placer(Ici(-6f, 0.2f, 20f)); await EssaisPluie.Temps(b, Ciel.Pluie);
        var h = await Auto(b, 20f); var v = h.GetComponent<PareBriseMouille>(); var e = h.GetComponent<EquipementVoiture>();
        b.OuvrirPlanche(960, 540, 2, 2);
        SolMouille.D.humidite = 1f; SolMouille.D.plein = 15f;
        await b.Attendre(5.5f); b.PhotoVue();
        // De la place du conducteur : balais en marche, puis coupés
        void Dedans() => b.PhotoMonde(h.transform.TransformPoint(-0.37f, 1.14f, 0.12f), h.transform.TransformPoint(-0.1f, 1.02f, 6f), 62f);
        await b.FinImage(); Dedans();
        await b.Taper(Key.O); await b.Attendre(1f); await b.Taper(Key.O); await b.Attendre(8f); await b.FinImage(); Dedans();
        EssaisCiel.Mettre(Ciel.Orage, 22f); SolMouille.D.humidite = 1f; SolMouille.D.plein = 40f; e.Commander(true, 0, false); await b.Attendre(3f); await b.FinImage(); b.PhotoVue();
        b.FermerPlanche("route_mouillee");
        b.Vrai("photos prises", true);
        EssaisVoiture.Ranger(b, h); EssaisPluie.Rendre(); await b.Image(2);
    }
}
