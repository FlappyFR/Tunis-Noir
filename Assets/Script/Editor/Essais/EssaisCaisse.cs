using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>La caisse répond au corps : docs/VOITURE.md, étape 6.</summary>
public static class EssaisCaisse
{
    // Le bas de caisse gauche, là où on voit la voiture s'enfoncer, en centimètres
    private static float BasDeCaisse(Habitacle h, float x = -0.85f) =>
        h.Affichage.HasValue ? (h.Affichage.Value.MultiplyPoint3x4(new Vector3(x, 0.3f, -0.2f)).y - 0.3f) * 100f : 0f;

    [Essai("Caisse", 150)]
    public static async Awaitable SAssoit(Banc b)
    {
        await b.Placer(new Vector3(-93.2f, 0f, -122.5f), 20f);
        var h = await EssaisVoiture.Auto(b);
        var g = b.Joueur.GetComponent<EntreeSortie>();
        var r = ReponseCaisse.De(h);
        await b.Attendre(0.5f);
        b.Vrai("personne : la caisse ne bouge pas", r.Decalage == Vector3.zero && !h.Affichage.HasValue && r.Immobile);
        var corps = h.transform.Find("Body/Body_LOD0");
        var choc = h.transform.Find("Body/COL_Body_Cabin");
        var roue = h.Conduite.Voiture.GetWheelMesh(0);
        Vector3 roueAvant = h.transform.InverseTransformPoint(roue.position), chocAvant = choc.localPosition, posAvant = corps.localPosition;
        float assis = -1f, ferme = -1f, plusBas = 0f, calme = -1f, chocBouge = 0f, roueBouge = 0f, vuCorps = 0f, claque = 0f;
        System.Action<string> repere = n => { if (n == "Assis") assis = Time.time; else if (n == "PorteFermee") ferme = Time.time; };
        g.Repere += repere;
        await b.Taper(Key.E);
        await b.Jusqua(() => g.EnCours == EntreeSortie.Phase.Entrer, 5f);
        for (int i = 0; i < 320; i++)
        {
            await b.FinImage();
            plusBas = Mathf.Min(plusBas, BasDeCaisse(h));
            chocBouge = Mathf.Max(chocBouge, (choc.localPosition - chocAvant).magnitude);
            roueBouge = Mathf.Max(roueBouge, (h.transform.InverseTransformPoint(roue.position) - roueAvant).magnitude);
            vuCorps = Mathf.Max(vuCorps, (corps.localPosition - posAvant).magnitude);
            // Entre « assis » et la portière qui claque
            if (assis > 0f && ferme < 0f && calme < 0f && r.Immobile) calme = Time.time - assis;
            if (ferme > 0f && Time.time - ferme < 0.4f) claque = Mathf.Max(claque, r.Vibration);
        }
        g.Repere -= repere;
        b.Vrai("il s'assoit : la caisse s'enfonce d'environ 1 cm de son côté", plusBas is < -0.9f and > -2.2f, $"{plusBas:0.0} cm au plus, {BasDeCaisse(h):0.0} cm ensuite, {BasDeCaisse(h, 0.85f):0.0} cm de l'autre côté");
        b.Vrai("on le voit : la carrosserie dessinée bouge", vuCorps > 0.003f, vuCorps * 100f);
        b.Vrai("ses collisions ne bougent pas", chocBouge == 0f, chocBouge);
        b.Vrai("les roues restent au sol", roueBouge < 0.01f, roueBouge * 100f);
        b.Vrai("la portière claquée fait trembler la voiture", claque > 0.15f, claque);
        b.Vrai("puis tout est calme", r.Immobile);
        b.Vrai("caméras, mains : le volant est toujours dans ses mains", EssaisVoiture.MainAuVolant(h, b.Joueur.GetComponent<CorpsConducteur>(), 0) < 0.015f && EssaisVoiture.MainAuVolant(h, b.Joueur.GetComponent<CorpsConducteur>(), 1) < 0.015f);

        // Il ressort : elle remonte
        await b.Taper(Key.E);
        await b.Jusqua(() => g.EnCours == EntreeSortie.Phase.Aucune, 6f);
        await b.Attendre(1.6f); await b.FinImage();
        b.Vrai("il sort : la caisse remonte à sa place", r.Decalage.magnitude < 0.02f && Mathf.Abs(BasDeCaisse(h)) < 0.05f, $"{BasDeCaisse(h):0.00} cm");
        b.Vrai("chaque morceau est revenu exactement à sa place", (corps.localPosition - posAvant).magnitude < 0.0005f, (corps.localPosition - posAvant).magnitude * 100f);
        EssaisVoiture.Ranger(b, h);
    }

    [Essai("Caisse", 151)]
    public static async Awaitable Ressort(Banc b)
    {
        var (h, corps) = await EssaisVoiture.AuVolant(b);
        var r = ReponseCaisse.De(h);
        // Quelqu'un tombe d'un coup sur le siège passager : le cas le plus dur
        await b.Jusqua(() => r.Immobile, 3f);
        float t = 0f, calme = -1f, avant = r.Decalage.z; int rebonds = 0; float sens = 0f; var qui = new object();
        while (t < 1.5f)
        {
            r.Peser(qui, new Vector3(0.37f, 0.47f, -0.165f), 1f);
            await b.FinImage(); t += Time.deltaTime;
            float v = r.Decalage.z - avant; avant = r.Decalage.z;
            if (Mathf.Abs(r.Vitesse.z) > 0.12f && Mathf.Sign(v) != sens) { if (sens != 0f) rebonds++; sens = Mathf.Sign(v); }
            if (!r.Immobile) calme = -1f; else if (calme < 0f) calme = t;
        }
        b.Vrai("deux petits rebonds, puis plus rien", rebonds is >= 2 and <= 4, rebonds);
        b.Vrai("de nouveau immobile en moins d'une seconde", calme is > 0f and < 1f, calme);

        // Jamais plus de 3 cm ni de 1,5°, même secouée n'importe comment
        float haut = 0f, angle = 0f; var hasard = new System.Random(4);
        for (int i = 0; i < 300; i++)
        {
            if (i % 9 == 0) r.Cogner(new Vector3((float)hasard.NextDouble() - 0.5f, 30f * ((float)hasard.NextDouble() - 0.5f), 30f * ((float)hasard.NextDouble() - 0.5f)), 1f);
            await b.FinImage();
            haut = Mathf.Max(haut, Mathf.Abs(r.Decalage.x)); angle = Mathf.Max(angle, Mathf.Max(Mathf.Abs(r.Decalage.y), Mathf.Abs(r.Decalage.z)));
        }
        b.Vrai("jamais plus de 3 cm ni de 1,5°", haut <= 0.0301f && angle <= 1.501f && haut > 0.02f, $"{haut * 100f:0.0} cm, {angle:0.0}°");
        await b.Attendre(1.5f);

        // Braquer à l'arrêt
        float bouge = 0f, repos = r.Decalage.z;
        b.Appuyer(Key.D);
        for (int i = 0; i < 30; i++) { await b.FinImage(); bouge = Mathf.Max(bouge, Mathf.Abs(r.Decalage.z - repos)); }
        b.ToutRelacher();
        b.Vrai("tourner le volant à l'arrêt : la caisse bouge un peu", bouge is > 0.05f and < 0.4f, bouge);

        // Moteur
        h.Conduite.PrendreLeContact(false); await b.Attendre(1.5f);
        h.Conduite.PrendreLeContact(true); float secousse = 0f, vibre = 0f; repos = r.Decalage.z;
        for (int i = 0; i < 30; i++) { await b.FinImage(); secousse = Mathf.Max(secousse, Mathf.Abs(r.Decalage.z - repos)); vibre = Mathf.Max(vibre, r.Vibration); }
        b.Vrai("démarrage : une secousse, le volant et le levier vibrent", secousse > 0.1f && vibre > 0.8f, $"{secousse:0.00}°, {vibre:0.0}");
        h.Conduite.PrendreLeContact(null);
        EssaisVoiture.Ranger(b, h);
    }

    [Essai("Caisse", 152)]
    public static async Awaitable Glisse(Banc b)
    {
        await b.Placer(new Vector3(-87.8f, 0f, -121.5f), -40f);
        var h = await EssaisVoiture.Auto(b);
        EssaisVoiture.Bloc(new Vector3(-91.35f, 1f, -120f), new Vector3(0.3f, 2f, 5f), Quaternion.identity);
        var g = b.Joueur.GetComponent<EntreeSortie>();
        var c = b.Joueur.GetComponent<CorpsConducteur>();
        var r = ReponseCaisse.De(h);
        await b.Taper(Key.E);
        await b.Jusqua(() => g.EnCours == EntreeSortie.Phase.Entrer, 5f);
        float normal = 0f;
        Portiere.De(h, 1).Claquee += (_, v) => normal = v;
        await b.Jusqua(() => g.EnCours == EntreeSortie.Phase.Glisser, 4f);
        float droite = r.Decalage.z, crane = -9f;
        int n = 0;
        while (g.EnCours == EntreeSortie.Phase.Glisser && n < 140)
        {
            await b.FinImage();
            if (n++ % 4 == 0) crane = Mathf.Max(crane, c.Crane());
        }
        await b.Attendre(0.8f); await b.FinImage();
        float gauche = r.Decalage.z;
        b.Vrai("d'un siège à l'autre : elle penche d'un côté, puis de l'autre", droite < -0.2f && gauche > 0.2f, $"{droite:0.00}° puis {gauche:0.00}°");
        b.Vrai("son crâne ne traverse jamais le toit en glissant", crane < 1.335f, $"{crane:0.000} m");
        b.Vrai("la portière s'est fermée", normal > 20f, normal);
        EssaisVoiture.Ranger(b, h);
    }

    [Essai("Caisse", 153)]
    public static async Awaitable Pendent(Banc b)
    {
        var (h, corps) = await EssaisVoiture.AuVolant(b, new Vector3(-90f, 0.05f, -190f));
        var o = h.GetComponent<ObjetsSuspendus>(); var c = h.GetComponent<Ceintures>();
        await b.Attendre(2.5f); await b.FinImage();
        b.Vrai("à l'arrêt, le pendentif pend droit et tremble à peine", o.Pendentif.magnitude < 3f, o.Pendentif.magnitude);
        await EssaisVoiture.Lancer(b, h, 60f);
        await b.Attendre(1.5f);
        b.ToutRelacher(); b.Appuyer(Key.S);
        float avant = 0f, clefs = 0f, sangle = 0f;
        for (int i = 0; i < 45; i++) { await b.FinImage(); avant = Mathf.Max(avant, o.Pendentif.y); clefs = Mathf.Max(clefs, o.Clefs.y); sangle = Mathf.Max(sangle, c.Balancement(1).z); }
        b.Relacher(Key.S);
        b.Vrai("freinage : le pendentif part vers le pare-brise", avant is > 20f and < 66f, avant);
        b.Vrai("les clés aussi", clefs > 10f, clefs);
        b.Vrai("la ceinture du passager bouge", sangle > 0.006f, sangle * 100f);
        await EssaisVoiture.Lancer(b, h, 45f);
        b.Appuyer(Key.D);
        float gauche = 0f;
        for (int i = 0; i < 60; i++) { await b.FinImage(); gauche = Mathf.Min(gauche, o.Pendentif.x); }
        b.ToutRelacher();
        b.Vrai("virage à droite : il part à gauche", gauche < -15f, gauche);
        b.Appuyer(Key.S); await b.Jusqua(() => h.Conduite.VitesseKmh < 2f, 8f); b.Relacher(Key.S);
        await b.Attendre(5f); await b.FinImage();
        b.Vrai("puis il se calme", o.Pendentif.magnitude < 6f, o.Pendentif.magnitude);
        // Les aiguilles tremblent au ralenti
        float min = 999f, max = -999f;
        for (int i = 0; i < 40; i++) { await b.Image(); float a = h.Valeur(PieceVehicule.AiguilleRegime); min = Mathf.Min(min, a); max = Mathf.Max(max, a); }
        b.Vrai("l'aiguille du régime tremble au ralenti", max - min is > 0.3f and < 6f, max - min);
        EssaisVoiture.Ranger(b, h);
    }

    [Essai("Caisse", 154)]
    public static async Awaitable SurLeCapot(Banc b)
    {
        await b.Placer(new Vector3(-90f, 0f, -110f), 180f);
        var h = await EssaisVoiture.Auto(b);
        var r = ReponseCaisse.De(h);
        float capot = 1.2f;
        if (Physics.Raycast(h.transform.TransformPoint(new Vector3(0.1f, 3f, 1.25f)), Vector3.down, out var s, 4f)) capot = s.point.y;
        await b.Placer(new Vector3(-89.9f, capot + 1f, -118.75f), 180f);
        float bas = 0f;
        for (int i = 0; i < 90; i++) { await b.FinImage(); bas = Mathf.Min(bas, r.Decalage.x); }
        b.Note($"capot à {capot:0.00} m, joueur à {b.Pos.y:0.00} m, avant enfoncé de {r.Decalage.y:0.00}°");
        b.Vrai("il saute sur le capot : la suspension travaille", bas < -0.007f, bas * 100f);
        b.Vrai("debout dessus : l'avant s'enfonce", r.Decalage.y > 0.3f, r.Decalage.y);
        b.Vrai("la tôle garde une marque", h.GetComponent<VehicleDeformation>().Level != VehicleDamageLevel.Intact || h.GetComponentsInChildren<MeshFilter>().Any(f => f.name == "Hood_LOD0" && !UnityEditor.AssetDatabase.Contains(f.sharedMesh)));
        EssaisVoiture.Ranger(b, h);
    }

    [Essai("PhotosCaisse", 530)]
    public static async Awaitable Cabine(Banc b)
    {
        var (h, corps) = await EssaisVoiture.AuVolant(b, new Vector3(-90f, 0.05f, -190f));
        await b.Attendre(1.5f); await b.FinImage();
        EssaisPhotosVoiture.Eclairer(h);
        b.OuvrirPlanche(560, 420, 3, 2);
        void P(Vector3 de, Vector3 vers, float champ) => b.PhotoMonde(h.transform.TransformPoint(de), h.transform.TransformPoint(vers), champ);
        P(new Vector3(-0.15f, 1.12f, -0.25f), new Vector3(-0.04f, 1.1f, 0.3f), 45f);   // pendentif
        P(new Vector3(-0.1f, 0.85f, 0.05f), new Vector3(-0.28f, 0.72f, 0.4f), 45f);     // clés
        P(new Vector3(-0.1f, 0.95f, 0.3f), new Vector3(0.76f, 0.6f, -0.57f), 45f);      // ceinture du passager
        P(new Vector3(0.5f, 1.05f, 0.3f), new Vector3(-0.76f, 0.6f, -0.57f), 45f);      // celle du conducteur
        await EssaisVoiture.Lancer(b, h, 60f);
        b.ToutRelacher(); b.Appuyer(Key.S); await b.Attendre(0.35f); await b.FinImage();
        P(new Vector3(-0.15f, 1.12f, -0.25f), new Vector3(-0.04f, 1.1f, 0.3f), 45f);
        P(new Vector3(-0.1f, 0.95f, 0.3f), new Vector3(0.76f, 0.6f, -0.57f), 45f);
        b.ToutRelacher();
        b.FermerPlanche("cabine_suspendus");
        EssaisVoiture.Ranger(b, h);
    }
}
