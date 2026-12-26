using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Le changement de vitesse : levier, embrayage, main droite. La conduite n'en dépend jamais.</summary>
public static class EssaisBoite
{
    private static Vector2 Levier(Habitacle h) => h.GetComponent<LevierVitesse>().Position;

    // Paume droite au pommeau, en mètres
    private static float AuPommeau(CorpsConducteur c) => c.Mains[1].Manque;

    [Essai("Boite", 165)]
    public static async Awaitable Rapports(Banc b)
    {
        var (h, c) = await EssaisVoiture.AuVolant(b);
        var l = h.Conduite; var levier = h.GetComponent<LevierVitesse>(); var boite = b.Joueur.GetComponent<ChangementVitesse>();
        await b.Attendre(0.6f);
        b.Vrai("garé : point mort, levier au milieu", l.Rapport == 0 && levier.Affiche == 0 && Levier(h).magnitude < 0.01f);
        float diagonale = 0f, retardMax = 0f, mainLoin = 0f, sansPied = 0f, depuis = -1f, retourMin = 9f, saut = 0f;
        int changements = 0, avecMain = 0, attendu = 0; bool pousse = false; Vector2 avant = Vector2.zero;
        l.RapportChange += (a, n) => { changements++; depuis = Time.time; attendu = n; };
        async Awaitable Suivre(float duree, System.Func<bool> fin = null)
        {
            for (float t0 = Time.time; Time.time - t0 < duree && (fin == null || !fin());)
            {
                await b.FinImage();
                Vector2 p = Levier(h);
                // Entre deux colonnes, il doit être au point mort
                float colonne = Mathf.Min(Mathf.Abs(p.x + 8f), Mathf.Min(Mathf.Abs(p.x), Mathf.Abs(p.x - 8f)));
                diagonale = Mathf.Max(diagonale, Mathf.Min(colonne, Mathf.Abs(p.y)));
                saut = Mathf.Max(saut, (p - avant).magnitude);
                bool bouge = (p - avant).sqrMagnitude > 1e-6f;
                avant = p;
                if (depuis >= 0f && levier.EnPlace && levier.Affiche == attendu) { retardMax = Mathf.Max(retardMax, Time.time - depuis); depuis = -1f; pousse = true; }
                if (bouge && boite.AuLevier) { avecMain++; mainLoin = Mathf.Max(mainLoin, AuPommeau(c)); sansPied = Mathf.Max(sansPied, 1f - h.PedaleEmbrayage); }
                if (pousse && !boite.AuLevier && Equals(c.Mains[1].Cible, MainsVolant.Cercle) && c.Mains[1].Posee) { if (boite.Temps < 2f) retourMin = Mathf.Min(retourMin, boite.Temps); pousse = false; }
            }
        }
        b.Appuyer(Key.W);
        await Suivre(9f);
        int plusHaut = l.Rapport;
        b.Relacher(Key.W); b.Appuyer(Key.S);
        await Suivre(12f, () => l.Vitesse < -2f);
        b.Vrai("freiné, puis marche arrière au levier", l.Rapport == -1 && changements > 5, $"{changements} changements, plus haut rapport {plusHaut}");
        await Suivre(0.6f);
        b.Vrai("marche arrière : à droite, en bas", Vector2.Distance(Levier(h), new Vector2(8f, -9f)) < 0.05f, $"{Levier(h)}");
        b.ToutRelacher();
        b.Appuyer(Key.Space);
        await Suivre(4f, () => l.VitesseKmh < 0.5f);
        b.ToutRelacher();
        await Suivre(5f);
        b.Vrai("à l'arrêt : revenu au point mort", l.Rapport == 0 && levier.Affiche == 0 && Levier(h).magnitude < 0.01f, $"rapport {l.Rapport}, {l.VitesseKmh:0.0} km/h");
        b.Vrai("jamais en diagonale : toujours par le point mort (degrés)", diagonale < 0.35f, diagonale);
        b.Vrai("le levier rejoint le rapport réel en moins de 0,45 s", retardMax < 0.45f, retardMax);
        b.Vrai("aucun saut du levier (degrés par image)", saut < 9f, saut);
        b.Vrai("la main droite tient le pommeau quand il bouge (cm)", avecMain > 10 && mainLoin < 0.02f, $"{mainLoin * 100f:0.0} cm sur {avecMain} images");
        b.Vrai("embrayage enfoncé quand il bouge", sansPied < 0.1f, sansPied);
        b.Vrai("la main revient au volant vers 0,55 s", retourMin > 0.45f && retourMin < 0.80f, retourMin);
        EssaisVoiture.Ranger(b, h);
    }

    // Distance entre la peau de la main droite et la boule du levier, en mètres (négatif : elle s'enfonce dedans)
    private static float PeauAuPommeau(Banc b, Habitacle h)
    {
        h.Trouver(ContactVehicule.Pommeau, out var haut, out _, out _);
        var piece = h.Objet(PieceVehicule.Levier);
        var boule = new System.Collections.Generic.List<Vector3>();
        foreach (var f in piece.GetComponentsInChildren<MeshFilter>())
            foreach (var v in f.sharedMesh.vertices) { var p = f.transform.TransformPoint(v); if (Vector3.Distance(p, haut) < 0.045f) boule.Add(p); }
        if (boule.Count == 0) return 9f;
        Vector3 centre = Vector3.zero; foreach (var p in boule) centre += p / boule.Count;
        float rayon = 0f; foreach (var p in boule) rayon += Vector3.Distance(p, centre) / boule.Count;
        float pres = 9f;
        var bake = new Mesh();
        foreach (var peau in b.Joueur.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            peau.BakeMesh(bake, true);
            foreach (var v in bake.vertices) pres = Mathf.Min(pres, Vector3.Distance(peau.transform.TransformPoint(v), centre));
        }
        Object.Destroy(bake);
        return pres - rayon;
    }

    [Essai("Boite", 164)]
    public static async Awaitable Tenue(Banc b)
    {
        var h = await EssaisPhotosVoiture.AuVolant(b);
        var l = h.Conduite; var levier = h.GetComponent<LevierVitesse>(); var boite = b.Joueur.GetComponent<ChangementVitesse>();
        var vus = new System.Collections.Generic.SortedDictionary<int, float>();
        await b.Attendre(0.4f);
        b.OuvrirPlanche(420, 420, 4, 2);
        b.Appuyer(Key.W);
        for (float t0 = Time.time; Time.time - t0 < 26f && vus.Count < 6;)
        {
            await b.FinImage();
            if (Time.time - t0 > 16f) { b.Relacher(Key.W); b.Appuyer(Key.S); }
            if (!boite.AuLevier || boite.Temps < 0.31f || vus.ContainsKey(l.Rapport)) continue; // le levier finit sa course
            vus[l.Rapport] = PeauAuPommeau(b, h);
            EssaisPhotosVoiture.Cabine(b, h, 16);
        }
        b.FermerPlanche("boite_tenue");
        string t = ""; float loin = 0f, dedans = 0f;
        foreach (var kv in vus) { t += $"{kv.Key} : {kv.Value * 1000f:0} mm, "; loin = Mathf.Max(loin, kv.Value); dedans = Mathf.Min(dedans, kv.Value); }
        b.Vrai("la main touche le pommeau dans chaque rapport", vus.Count >= 4 && loin < 0.008f, t);
        b.Vrai("la main ne traverse pas le pommeau", dedans > -0.012f, dedans * 1000f);
        b.ToutRelacher();
        EssaisVoiture.Ranger(b, h);
    }

    [Essai("Boite", 166)]
    public static async Awaitable ArretEtDepart(Banc b)
    {
        var (h, c) = await EssaisVoiture.AuVolant(b);
        var l = h.Conduite; var levier = h.GetComponent<LevierVitesse>();
        await b.Attendre(0.5f);
        b.Appuyer(Key.W);
        float t = Time.time;
        await b.Jusqua(() => l.Rapport == 1, 0.5f);
        b.Vrai("première dès qu'il accélère (s)", l.Rapport == 1 && Time.time - t < 0.1f, $"{Time.time - t:0.00} s, moteur {l.MoteurAllume}");
        await b.Jusqua(() => l.VitesseKmh > 5f, 2f);
        b.Vrai("la voiture part sans attendre le levier (s)", Time.time - t < 0.8f, Time.time - t);
        await b.Attendre(1.2f);
        b.Relacher(Key.W); b.Appuyer(Key.S);
        await b.Jusqua(() => l.VitesseKmh < 5f, 6f); // plus lentement, le même bouton passerait la marche arrière
        b.ToutRelacher();
        b.Appuyer(Key.Space);
        await b.Jusqua(() => l.VitesseKmh < 0.5f, 6f);
        b.ToutRelacher();
        await b.Attendre(0.8f);
        await b.FinImage();
        b.Vrai("arrêté, un rapport engagé : pied gauche sur l'embrayage", l.Rapport > 0 && h.PedaleEmbrayage > 0.95f, $"rapport {l.Rapport}, pédale {h.PedaleEmbrayage:0.00}");
        await b.Attendre(3.4f);
        await b.FinImage();
        b.Vrai("après 3 s : point mort, embrayage relâché", l.Rapport == 0 && levier.Affiche == 0 && h.PedaleEmbrayage < 0.02f, h.PedaleEmbrayage);
        await b.Attendre(0.6f);
        b.Vrai("mains au volant", Equals(c.Mains[0].Cible, MainsVolant.Cercle));
        EssaisVoiture.Ranger(b, h);
    }

    [Essai("Boite", 167)]
    public static async Awaitable GrandVirage(Banc b)
    {
        var (h, c) = await EssaisVoiture.AuVolant(b, new Vector3(-60f, 0.05f, -60f));
        var l = h.Conduite; var boite = b.Joueur.GetComponent<ChangementVitesse>(); var levier = h.GetComponent<LevierVitesse>();
        b.Appuyer(Key.D);
        await b.Jusqua(() => Mathf.Abs(h.AngleVolant) > 90f, 2f);
        int avec = boite.AvecLaMain, sans = boite.SansLaMain, images = 0; float lache = 0f, faux = 0f;
        b.Appuyer(Key.W); // la première s'enclenche volant tourné
        for (float t0 = Time.time; Time.time - t0 < 5f;)
        {
            await b.FinImage();
            if (Mathf.Abs(h.AngleVolant) < 80f) continue;
            images++;
            if (boite.AuLevier) lache += Time.deltaTime;
            if (boite.Temps > 0.45f && levier.Affiche != l.Rapport) faux++;
        }
        b.Vrai("grand virage : la main ne va pas au levier (s)", images > 60 && lache < 0.05f && boite.AvecLaMain == avec, $"{lache:0.00} s, {boite.SansLaMain - sans} changements sans la main");
        b.Vrai("le levier suit quand même le rapport", boite.SansLaMain > sans && faux == 0f, faux);
        b.ToutRelacher();
        EssaisVoiture.Ranger(b, h);
    }

    [Essai("Boite", 168)]
    public static async Awaitable DemarrerEtSeGarer(Banc b)
    {
        var h = await EssaisVoiture.Auto(b);
        await b.Placer(h.transform.TransformPoint(-2.2f, 0f, -0.4f), h.transform.eulerAngles.y + 90f);
        var c = b.Joueur.GetComponent<CorpsConducteur>(); var e = h.GetComponent<EquipementVoiture>(); var l = h.Conduite;
        e.FreinDeParking = true;
        await b.Attendre(0.3f);
        b.Vrai("garée, frein à main serré", h.Valeur(PieceVehicule.FreinAMain) > 20f, h.Valeur(PieceVehicule.FreinAMain));
        await b.Taper(Key.E);
        await b.Jusqua(() => c.Assis && c.Conduit && !c.Libre.HasValue, 6f);
        float jeu = 0f, pied = 0f, clefAvant = 0f; bool contactAvant = false;
        for (float t0 = Time.time; Time.time - t0 < 2f && !l.MoteurAllume;)
        {
            await b.FinImage();
            float x = Mathf.Abs(h.Valeur(PieceVehicule.Levier));
            if (Equals(c.Mains[1].Cible, "pommeau")) { jeu = Mathf.Max(jeu, x); if (e.Contact) contactAvant = true; clefAvant = Mathf.Max(clefAvant, e.Clef); }
            pied = Mathf.Max(pied, h.PedaleEmbrayage);
        }
        b.Vrai("il fait jouer le levier au point mort, avant la clé (degrés)", jeu > 3f && !contactAvant, jeu);
        b.Vrai("pied sur l'embrayage", pied > 0.95f, pied);
        b.Vrai("moteur en route", l.MoteurAllume);
        await b.Jusqua(() => !e.FreinDeParking, 1.5f);
        await b.Attendre(0.5f);
        b.Vrai("puis il desserre le frein à main", !e.FreinDeParking && h.Valeur(PieceVehicule.FreinAMain) < 1f, h.Valeur(PieceVehicule.FreinAMain));
        // Il roule un peu, s'arrête et sort tout de suite : un rapport est encore engagé
        b.Appuyer(Key.W); await b.Attendre(1.2f); b.Relacher(Key.W);
        b.Appuyer(Key.Space); await b.Jusqua(() => l.VitesseKmh < 0.5f, 6f); b.ToutRelacher();
        await b.Attendre(0.4f);
        int rapport = l.Rapport;
        await b.Taper(Key.E);
        float mort = -1f, frein = -1f, clef = -1f, debut = Time.time;
        while (c.Assis && Time.time - debut < 5f)
        {
            await b.FinImage();
            if (mort < 0f && l.Rapport == 0) mort = Time.time - debut;
            if (frein < 0f && e.FreinDeParking) frein = Time.time - debut;
            if (clef < 0f && !l.MoteurAllume) clef = Time.time - debut;
        }
        b.Vrai("point mort, frein à main, puis contact coupé", rapport != 0 && mort > 0f && frein > mort && clef > frein, $"rapport {rapport} : {mort:0.00}, {frein:0.00}, {clef:0.00} s");
        b.Vrai("sorti sans attendre davantage (s)", Time.time - debut < 2.7f, Time.time - debut);
        await b.Attendre(0.3f);
        b.Vrai("garée : frein à main serré, levier au point mort", h.Valeur(PieceVehicule.FreinAMain) > 20f && Levier(h).magnitude < 0.05f, h.Valeur(PieceVehicule.FreinAMain));
        EssaisVoiture.Ranger(b, h);
    }

    [Essai("PhotosBoite", 520)]
    public static async Awaitable Geste(Banc b)
    {
        var h = await EssaisPhotosVoiture.AuVolant(b);
        await b.Attendre(0.4f);
        bool change = false;
        h.Conduite.RapportChange += (a, n) => { if (n == 2) change = true; };
        b.Appuyer(Key.W);
        await b.Attendre(0.05f);
        await EssaisPhotosVoiture.Film(b, h, "boite_premiere", 12, 0.05f, 0);
        await b.Jusqua(() => change, 6f);
        await EssaisPhotosVoiture.Film(b, h, "boite_seconde", 12, 0.05f, 14);
        b.OuvrirPlanche(560, 420, 3, 2);
        for (int i = 0; i < 2; i++)
        {
            change = false; int r = h.Conduite.Rapport;
            await b.Jusqua(() => h.Conduite.Rapport != r, 6f);
            await b.Attendre(0.22f);
            await b.FinImage();
            EssaisPhotosVoiture.Cabine(b, h, 0, 14, 15);
        }
        b.FermerPlanche("boite_main");
        b.ToutRelacher();
        EssaisVoiture.Ranger(b, h);
    }
}
