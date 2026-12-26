using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Saigner, agoniser, être soigné, se rendre, disparaître (docs/ZONES_DU_CORPS.md, partie 3). Plusieurs personnes à la fois, chacune à sa place.</summary>
public static class EssaisSaigner
{
    private const string G = "Saigner";
    private static readonly Vector3 B = new Vector3(-140f, 0f, -140f);
    private static readonly List<GameObject> decor = new List<GameObject>();

    private static GameObject Bloc(Vector3 centre, Vector3 taille)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.transform.position = centre;
        g.transform.localScale = taille;
        decor.Add(g);
        return g;
    }

    private static GameObject Danger(Vector3 place)
    {
        var g = new GameObject("Danger");
        g.transform.position = place;
        decor.Add(g);
        return g;
    }

    private static void Ranger()
    {
        Time.timeScale = 1f;
        foreach (var g in decor) if (g != null) Object.Destroy(g);
        decor.Clear();
        ChoixChute.Oublier();
        GensDEssai.Vider();
    }

    private static EtatBlesse Ami(Vector3 place, float yaw, string nom, int bande, float courage = 0.6f)
    {
        var e = GensDEssai.Blessable(place, yaw, nom, courage);
        FichePNJ.De(e.gameObject).Bande = bande;
        return e;
    }

    private static bool SeDefait(EtatBlesse e) { e.GetComponent<MainPlaie>().enabled = false; return true; }

    [Essai(G, 390)]
    public static async Awaitable LeTempsQuilReste(Banc b)
    {
        await b.Placer(B + new Vector3(0f, 0f, -20f));
        Ranger();
        // Sans presser et sans soin : le tableau du document
        (ZoneDuCorps zone, float attendu)[] cas = { (ZoneDuCorps.Cou, 13f), (ZoneDuCorps.Foie, 38f), (ZoneDuCorps.Poumons, 81f), (ZoneDuCorps.Ventre, 165f) };
        var gens = new List<EtatBlesse>();
        foreach (var c in cas) { var e = GensDEssai.Blessable(B + new Vector3(gens.Count * 6f - 12f, 0f, 0f), 180f, c.zone.ToString()); SeDefait(e); gens.Add(e); }
        var presse = GensDEssai.Blessable(B + new Vector3(12f, 0f, 0f), 180f, "Presse sa plaie");
        var bras = GensDEssai.Blessable(B + new Vector3(18f, 0f, 0f), 180f, "Bras");
        SeDefait(bras);
        var crible = GensDEssai.Blessable(B + new Vector3(24f, 0f, 0f), 180f, "Criblé");
        SeDefait(crible);
        await b.Attendre(0.5f);
        float debut = Time.time;
        for (int i = 0; i < cas.Length; i++) GensDEssai.Balle(gens[i].Corps, cas[i].zone);
        GensDEssai.Balle(presse.Corps, ZoneDuCorps.Ventre);
        GensDEssai.Balle(bras.Corps, ZoneDuCorps.AvantBras);
        for (int i = 0; i < 3; i++) GensDEssai.Balle(crible.Corps, ZoneDuCorps.Cou, degats: 1f);
        b.Vrai("Plusieurs plaies s'additionnent, sans dépasser 6 points par seconde", crible.Blessures.Saignement is > 5.9f and <= 6.01f, crible.Blessures.Saignement);
        float plein = 0f, moitie = 99f, vieBras = bras.Sante.PointsDeVie, brasArrete = -1f, basBras = 99f;
        foreach (var p in presse.Blessures.Plaies) plein += p.saignement;
        var fin = new float[cas.Length];
        float agonie = -1f, mort = -1f;
        float t0 = Time.time;
        while (Time.time - t0 < 6f) { await b.Image(); if (presse.GetComponent<MainPlaie>().Presse) moitie = Mathf.Min(moitie, presse.Blessures.Saignement); }
        b.Vrai("Presser sa plaie divise la perte par deux", Mathf.Abs(moitie - plein * 0.5f) < 0.02f, $"{plein:0.00} puis {moitie:0.00} par seconde");
        Time.timeScale = 6f;
        while (Time.time - debut < 172f && Time.realtimeSinceStartup > 0f)
        {
            await b.Image();
            float t = Time.time - debut;
            for (int i = 0; i < cas.Length; i++) if (fin[i] <= 0f && gens[i].Sante.Issue != Issue.Aucune) fin[i] = t;
            if (agonie < 0f && gens[1].Actuel == EtatDuCorps.Agonie) agonie = t;
            if (mort < 0f && gens[1].Actuel == EtatDuCorps.Mort) mort = t;
            basBras = Mathf.Min(basBras, bras.Sante.PointsDeVie);
            if (brasArrete < 0f && t > 1f && bras.Blessures.Saignement <= 0f) { brasArrete = t; b.Vrai("Tant qu'il saigne, sa vie ne remonte pas", bras.Sante.PointsDeVie <= vieBras, $"{vieBras:0.0} puis {bras.Sante.PointsDeVie:0.0}"); }
        }
        Time.timeScale = 1f;
        for (int i = 0; i < cas.Length; i++) b.Egal($"{cas[i].zone} : temps avant de tomber à 0 (s)", fin[i], cas[i].attendu, i == 0 ? 1.2f : 3f);
        b.Egal("puis l'agonie dure 60 s", mort - agonie, 60f, 1.5f);
        b.Egal("Un bras arrête de saigner après 20 s", brasArrete, 20f, 1.2f);
        b.Vrai("et sa vie remonte ensuite jusqu'au segment", bras.Sante.PointsDeVie > basBras + 1f && bras.Sante.PointsDeVie <= bras.Sante.Plafond + 0.01f, $"{basBras:0} puis {bras.Sante.PointsDeVie:0}");
        Ranger();
    }

    [Essai(G, 391)]
    public static async Awaitable LaPiste(Banc b)
    {
        await b.Placer(B + new Vector3(0f, 0f, -20f));
        Ranger();
        var e = GensDEssai.Blessable(B + new Vector3(-15f, 0f, 4f), 90f, "Fuyard", 0.6f);
        if (e.TryGetComponent<SuiteBlesse>(out var s)) s.SansCerveau = true;
        await b.Attendre(0.4f);
        GensDEssai.Balle(e.Corps, ZoneDuCorps.Poumons);
        Vector3 depart = e.transform.position;
        await b.Jusqua(() => e.Corps.Debout && e.PeutAgir, 14f);
        int avant = Sang.NombreAuSol;
        float t0 = Time.time;
        while (Time.time - t0 < 16f && e.transform.position.x < B.x + 16f && !e.HorsDeCombat) { e.Corps.Avancer(Vector3.right, 3f); await b.Image(); }
        float d = Vector3.Distance(depart, e.transform.position);
        var traces = e.GetComponent<TracesDeSang>();
        b.Vrai("Il laisse une trace tous les 2 à 4 mètres", traces.Nombre >= d / 4f - 1f && traces.Nombre <= d / 2f + 2f, $"{traces.Nombre} traces sur {d:0} m");
        b.Vrai("Elles se voient au sol", Sang.NombreAuSol - avant >= traces.Nombre - 2, $"{Sang.NombreAuSol - avant} taches");
        // Quelqu'un suit la piste depuis le début
        Vector3 ici = depart;
        float quand = -1f;
        int pas = 0;
        while (pas < 60 && TracesDeSang.Suivante(ici, quand, 6f, out var trace)) { (ici, quand) = (trace.place, trace.quand); pas++; }
        b.Vrai("On peut le suivre jusqu'à lui", Vector3.Distance(ici, e.transform.position) < 5f, $"{pas} pas, à {Vector3.Distance(ici, e.transform.position):0.0} m de lui");
        // En agonie : une flaque qui grandit
        int taches = Sang.NombreAuSol;
        e.Sante.RecevoirDegats(200f);
        await b.Jusqua(() => e.Corps.AuRepos, 8f);
        await b.Attendre(3f);
        b.Vrai("En agonie, une flaque se forme sous lui", e.Actuel == EtatDuCorps.Agonie && Sang.NombreAuSol > taches, $"{e.Actuel}, {Sang.NombreAuSol - taches} flaque(s)");
        Ranger();
    }

    [Essai(G, 392)]
    public static async Awaitable SousQuarantePoints(Banc b)
    {
        await b.Placer(B + new Vector3(0f, 0f, -20f));
        Ranger();
        (string nom, float courage, float temperament, Decision attendu)[] cas = { ("Calme", 0.55f, 0.2f, Decision.SeRend), ("Sanguin", 0.55f, 0.8f, Decision.Fuit), ("Courageux", 0.85f, 0.2f, Decision.Combat) };
        var gens = new List<CombattantPNJ>();
        var danger = Danger(B + new Vector3(0f, 0f, -12f));
        foreach (var c in cas)
        {
            var p = EssaisBras.Combattant(B + new Vector3(gens.Count * 7f - 7f, 0f, 0f), 180f, c.courage, c.temperament, nom: c.nom);
            p.GetComponent<SuiteBlesse>().SansCerveau = true;
            gens.Add(p);
            p.Attaquer(danger.transform);
        }
        await b.Attendre(2f);
        int coups = 0;
        foreach (var p in gens) p.GetComponent<ArmePNJ>().Tir.Tir += _ => coups++;
        b.Vrai("Les trois se battent", gens.TrueForAll(p => p.Choix == Decision.Combat && p.GetComponent<ArmePNJ>().EstSortie));
        foreach (var p in gens) { p.GetComponent<Sante>().RecevoirDegats(50f); GensDEssai.Balle(p.GetComponent<CorpsPNJ>(), ZoneDuCorps.Bras, 0, 62f, tireur: danger); }
        await b.Jusqua(() => gens[0].Choix != Decision.Combat && gens[1].Choix != Decision.Combat, 6f);
        await b.Attendre(1.5f);
        for (int i = 0; i < cas.Length; i++) b.Vrai($"{cas[i].nom}, sous 40 points : {cas[i].attendu}", gens[i].Choix == cas[i].attendu, $"{gens[i].Choix}, {gens[i].GetComponent<Sante>().PointsDeVie:0} points");
        var a = gens[0].GetComponent<ArmePNJ>();
        b.Vrai("Celui qui se rend a posé son arme, sans qu'un coup parte", !a.EstArme && a.Perdue != null && coups == 0, $"{coups} coup(s)");
        // La balle l'a peut-être fait tomber : il se rend une fois debout
        await b.Jusqua(() => gens[0].Debout && !gens[0].GetComponent<EtatBlesse>().EnDouleur, 12f);
        await b.Attendre(0.9f);
        await b.FinImage();
        var s = gens[0].GetComponent<Squelette>();
        // Un bras est blessé : au moins l'autre main est bien visible
        float haut = Mathf.Max(s.Bras[0].bas.position.y, s.Bras[1].bas.position.y) - s.Colonne[^1].position.y;
        b.Vrai("Sa main valide est levée, bien visible", haut > 0.1f, haut);
        Ranger();
    }

    [Essai(G, 393)]
    public static async Awaitable UnAllieLeRemetDebout(Banc b)
    {
        await b.Placer(B + new Vector3(0f, 0f, -22f));
        Ranger();
        // Les deux jambes touchées : il ne peut pas se relever seul. Un muret à 3 m
        var blesse = Ami(B, 180f, "Blessé", 7);
        var ami = Ami(B + new Vector3(4.5f, 0f, 2f), 200f, "Ami", 7, 0.75f);
        var inconnu = Ami(B + new Vector3(-4f, 0f, 1f), 170f, "Inconnu", 8, 0.75f);
        var danger = Danger(B + new Vector3(0f, 0f, -14f));
        Bloc(B + new Vector3(0.5f, 0.6f, 3f), new Vector3(3.5f, 1.2f, 0.4f));
        await b.Attendre(0.5f);
        GensDEssai.Balle(blesse.Corps, ZoneDuCorps.Cuisse, 0, tireur: danger);
        GensDEssai.Balle(blesse.Corps, ZoneDuCorps.Cuisse, 1, tireur: danger);
        var s = ami.GetComponent<Secouriste>();
        float vient = await b.Jusqua(() => s.EnCours, 14f);
        b.Vrai("Un ami à moins de 10 m vient l'aider, pas un inconnu", vient >= 0f && !inconnu.GetComponent<Secouriste>().EnCours, vient);
        float tire = await b.Jusqua(() => s.Etape == EtapeDeSecours.Tirer, 8f);
        float ecartPrise = 9f, soinA = -1f, ecartSoin = 9f;
        Vector3 ou = blesse.Corps.Squelette.Bassin.position;
        float t0 = Time.time;
        while (Time.time - t0 < 14f && s.Etape == EtapeDeSecours.Tirer) { await b.FinImage(); if (Time.time - t0 > 0.7f) ecartPrise = Mathf.Min(ecartPrise, ami.GetComponent<GesteDeSoin>().Ecart); }
        await b.Jusqua(() => s.Etape == EtapeDeSecours.Soigner || !s.EnCours, 8f);
        Vector3 la = blesse.Corps.Squelette.Bassin.position;
        bool cache = Physics.Linecast(danger.transform.position + Vector3.up * 1.5f, la + Vector3.up * 0.1f, out var mur) && decor.Contains(mur.collider.gameObject);
        b.Vrai("Il le tire à couvert, par les bras", tire >= 0f && Vector3.Distance(ou, la) > 1f && cache, $"{Vector3.Distance(ou, la):0.0} m, caché : {cache}, main à {ecartPrise * 100f:0} cm");
        b.Vrai("Ses mains le tiennent vraiment", ecartPrise < 0.08f, ecartPrise);
        soinA = Time.time;
        while (s.Etape == EtapeDeSecours.Soigner && Time.time - soinA < 9f) { await b.FinImage(); if (Time.time - soinA > 1.2f) ecartSoin = Mathf.Min(ecartSoin, ami.GetComponent<GesteDeSoin>().Ecart); }
        b.Egal("Le soin dure 5 s (plus le temps de s'accroupir)", Time.time - soinA, 5.5f, 0.4f);
        b.Vrai("Ses mains touchent la plaie", ecartSoin < 0.06f, ecartSoin);
        b.Vrai("Il ne saigne plus et retrouve au moins 25 points", blesse.Blessures.Saignement <= 0f && blesse.Sante.PointsDeVie >= 24.9f && blesse.DejaReleve, $"{blesse.Sante.PointsDeVie:0} points");
        float debout = await b.Jusqua(() => blesse.Corps.Debout && blesse.PeutAgir, 12f);
        b.Vrai("Il se relève", debout >= 0f, debout);
        // Une deuxième fois : personne ne peut plus le remettre debout
        blesse.Sante.Soigner(100f);
        GensDEssai.Balle(blesse.Corps, ZoneDuCorps.Cuisse, 0, 5f, tireur: danger);
        GensDEssai.Balle(blesse.Corps, ZoneDuCorps.Cuisse, 1, 5f, tireur: danger);
        await b.Jusqua(() => blesse.Corps.AuRepos, 8f);
        await b.Attendre(5f);
        b.Vrai("Retombé, il ne peut pas être relevé une deuxième fois", !Secouriste.ABesoin(blesse) && !s.EnCours && !blesse.Corps.Debout, $"{blesse.Actuel}");
        Ranger();
    }

    [Essai(G, 394)]
    public static async Awaitable SauveMaisPlusDeCombat(Banc b)
    {
        await b.Placer(B + new Vector3(0f, 0f, -22f));
        Ranger();
        var ko = EssaisBras.Combattant(B + new Vector3(-9f, 0f, 0f), 180f, 0.6f, nom: "KO").GetComponent<EtatBlesse>();
        var mourant = EssaisBras.Combattant(B + new Vector3(3f, 0f, 0f), 180f, 0.6f, nom: "Mourant").GetComponent<EtatBlesse>();
        var ami1 = Ami(B + new Vector3(-6f, 0f, 2f), 200f, "Ami du KO", 3, 0.75f);
        var ami2 = Ami(B + new Vector3(6f, 0f, 2f), 200f, "Ami du mourant", 4, 0.75f);
        FichePNJ.De(ko.gameObject).Bande = 3;
        FichePNJ.De(mourant.gameObject).Bande = 4;
        var vise = EssaisBras.Combattant(B + new Vector3(14f, 0f, 0f), 180f, 0.6f, nom: "Autre blessé").GetComponent<EtatBlesse>();
        var ami3 = Ami(B + new Vector3(17f, 0f, 2f), 200f, "Ami touché", 5, 0.75f);
        FichePNJ.De(vise.gameObject).Bande = 5;
        await b.Attendre(0.5f);
        GensDEssai.Balle(ko.Corps, ZoneDuCorps.Genou, 0);
        mourant.Sante.RecevoirDegats(95f);
        GensDEssai.Balle(mourant.Corps, ZoneDuCorps.Foie);
        GensDEssai.Balle(vise.Corps, ZoneDuCorps.Genou, 0);
        await b.Attendre(0.3f);
        b.Vrai("Un genou touché : KO ; à 0 point : agonie", ko.Actuel == EtatDuCorps.KO && mourant.Actuel == EtatDuCorps.Agonie, $"{ko.Actuel}, {mourant.Actuel}");
        var s3 = ami3.GetComponent<Secouriste>();
        await b.Jusqua(() => s3.Etape == EtapeDeSecours.Soigner, 20f);
        await b.Attendre(1f);
        bool soignait = s3.Etape == EtapeDeSecours.Soigner;
        GensDEssai.Balle(ami3.Corps, ZoneDuCorps.Bras, 0);
        await b.Image(2);
        b.Vrai("Touché pendant le soin, il s'arrête et l'autre n'est pas soigné", soignait && !s3.EnCours && !vise.Secouru);
        await b.Jusqua(() => ko.Secouru && mourant.Secouru, 25f);
        b.Vrai("Un allié soigne les deux", ko.Secouru && mourant.Secouru, $"KO : {ko.Secouru}, mourant : {mourant.Secouru}");
        Time.timeScale = 5f;
        await b.Attendre(75f);
        Time.timeScale = 1f;
        b.Vrai("75 s plus tard, le mourant est toujours en vie", mourant.EstVivant && mourant.Sante.PointsDeVie >= 24.9f, $"{mourant.Actuel}, {mourant.Sante.PointsDeVie:0} points");
        foreach (var e in new[] { ko, mourant })
        {
            var c = e.GetComponent<CombattantPNJ>();
            c.Attaquer(ami1.transform);
            await b.Attendre(1.5f);
            b.Vrai($"{e.name} : sauvé, il ne reprend jamais le combat", e.HorsDeCombat && !e.Corps.Debout && c.Choix == Decision.HorsCombat && c.Tirs == 0, $"{e.Actuel}, {c.Choix}");
        }
        Ranger();
    }

    [Essai(G, 395)]
    public static async Awaitable LeJoueurSoigne(Banc b)
    {
        await b.Placer(B + new Vector3(0f, 0f, -6f), 0f);
        Ranger();
        var e = GensDEssai.Blessable(B, 90f, "Mourant");
        await b.Attendre(0.4f);
        e.Sante.RecevoirDegats(95f);
        GensDEssai.Balle(e.Corps, ZoneDuCorps.Ventre);
        await b.Jusqua(() => e.Corps.AuRepos, 8f);
        var soin = b.Joueur.GetComponent<SoignerBlesse>();
        var soins = b.Joueur.GetComponent<SoinsJoueur>();
        b.Vrai("De loin, rien n'est proposé", soin.APortee == null && soin.Message == "");
        async Awaitable Approcher()
        {
            Vector3 p = GesteDeSoin.PointASoigner(e), d = Quaternion.Euler(0f, 180f, 0f) * Vector3.forward;
            await b.Placer(new Vector3(p.x, 0f, p.z) + d * 0.85f, 0f);
            await b.Attendre(0.4f);
        }
        await Approcher();
        b.Vrai("Tout près, E propose de le soigner", soin.APortee == e && soin.Message == "E : soigner", soin.Message);
        soins.Bandages = 0;
        await b.Taper(Key.E);
        await b.Attendre(0.3f);
        b.Vrai("Sans bandage, il ne commence pas et on dit pourquoi", !soin.EnCours && soin.Message.Contains("bandage"), soin.Message);
        soins.Bandages = 2;
        await b.Taper(Key.E);
        await b.Attendre(1.5f);
        bool commence = soin.EnCours;
        b.Appuyer(Key.W);
        await b.Attendre(0.3f);
        b.Relacher(Key.W);
        b.Vrai("Bouger arrête le soin, sans perdre le bandage", commence && !soin.EnCours && soins.Bandages == 2 && !e.Secouru, $"{soins.Bandages} bandages");
        await b.Attendre(0.6f);
        await Approcher();
        await b.Taper(Key.E);
        await b.Attendre(0.2f);
        float t0 = Time.time, ecart = 9f;
        var g = b.Joueur.GetComponent<GesteDeSoin>();
        while (soin.EnCours && Time.time - t0 < 9f) { await b.FinImage(); if (Time.time - t0 > 1.5f) ecart = Mathf.Min(ecart, g.Ecart); }
        b.Vrai("5 secondes plus tard, il est sauvé pour un bandage", e.Secouru && e.EstVivant && soins.Bandages == 1 && Time.time - t0 is > 4.8f and < 6f, $"{Time.time - t0:0.0} s, {soins.Bandages} bandage");
        b.Vrai("Ses mains touchent la plaie", ecart < 0.06f, ecart);
        await b.Attendre(1f);
        b.Vrai("Il se redresse et repart", !b.Moteur.AccroupiVoulu && b.Etats.Corps == null && soin.APortee == null);
        soins.Bandages = 3;
        Ranger();
    }

    [Essai(G, 396)]
    public static async Awaitable LesCorpsDisparaissent(Banc b)
    {
        Ranger();
        await b.Placer(B + new Vector3(0f, 0f, -30f), 0f);
        var pres = GensDEssai.Blessable(B + new Vector3(0f, 0f, -12f), 180f, "Près");
        var vu = GensDEssai.Blessable(B + new Vector3(3f, 0f, 22f), 180f, "Vu de loin");
        var vivant = GensDEssai.Blessable(B + new Vector3(-6f, 0f, 22f), 180f, "Vivant");
        await b.Attendre(0.4f);
        foreach (var e in new[] { pres, vu }) { e.GetComponent<DisparitionDesCorps>().Apres = 2f; GensDEssai.Balle(e.Corps, ZoneDuCorps.Genou, 0); }
        vivant.GetComponent<DisparitionDesCorps>().Apres = 2f;
        await b.Attendre(6f);
        b.Vrai("Sous les yeux du joueur, personne ne disparaît", pres != null && vu != null);
        b.Vue.Orienter(180f, 0f);
        await b.Attendre(3f);
        b.Vrai("À plus de 40 m et hors de vue : il a disparu", vu == null);
        b.Vrai("À moins de 40 m, il reste ; quelqu'un debout aussi", pres != null && vivant != null);
        Ranger();
    }

    [Essai(G, 397)]
    public static async Awaitable LeJoueurEstTouche(Banc b)
    {
        Ranger();
        await b.Placer(B, 0f);
        var c = EssaisBras.Combattant(B + new Vector3(0f, 0f, 5f), 180f, 0.9f, nom: "Tireur");
        var a = c.GetComponent<ArmePNJ>();
        c.enabled = false;
        await b.Attendre(0.3f);
        a.Sortir();
        await b.Jusqua(() => a.EstSortie, 4f);
        var corps = b.Joueur.GetComponent<Squelette>();
        (string nom, System.Func<Vector3> ou, float degats)[] cas =
        {
            ("Tête", () => corps.Tete.position + Vector3.up * 0.09f, 46.24f), ("Genou", () => Vector3.Lerp(corps.Jambes[1].milieu.position, corps.Jambes[1].bas.position, 0.06f), 18.49f),
            ("Bras", () => Vector3.Lerp(corps.Bras[1].haut.position, corps.Bras[1].milieu.position, 0.5f), 18.49f),
        };
        var chute = b.Joueur.GetComponent<PlayerRagdoll>();
        foreach (var k in cas)
        {
            b.Sante.RemettreANeuf();
            await b.Attendre(0.3f);
            float perdu = 0f;
            for (int essai = 0; essai < 6 && perdu <= 0f; essai++)
            {
                for (int i = 0; i < 70; i++) { a.Viser(k.ou()); await b.Image(); }
                await b.Jusqua(() => !a.Tir.Occupee && a.Posture.EstLevee, 2f);
                a.Tirer();
                await b.Image(3);
                perdu = b.Sante.Maximum - b.Sante.PointsDeVie;
            }
            await b.Attendre(0.8f);
            b.Egal($"{k.nom} : dégâts simples", perdu, k.degats, 0.3f);
            b.Vrai($"{k.nom} : ni chute, ni saignement, ni mort", !chute.Effondre && b.Sante.Issue == Issue.Aucune && b.Joueur.GetComponent<Blessures>() == null && b.Sante.PointsDeVie >= b.Sante.Maximum - perdu - 0.01f, $"{b.Sante.PointsDeVie:0.0} points");
        }
        b.Sante.RemettreANeuf();
        Ranger();
    }

    [Essai("Photos Saigner", 398)]
    public static async Awaitable PhotosSoigner(Banc b)
    {
        await b.Placer(B + new Vector3(0f, 0f, -22f));
        Ranger();
        b.OuvrirPlanche(480, 360, 4, 3);
        var blesse = Ami(B, 180f, "Blessé", 7);
        var ami = Ami(B + new Vector3(4.5f, 0f, 2f), 200f, "Ami", 7, 0.75f);
        var danger = Danger(B + new Vector3(0f, 0f, -14f));
        Bloc(B + new Vector3(0.5f, 0.6f, 3f), new Vector3(3.5f, 1.2f, 0.4f));
        await b.Attendre(0.5f);
        GensDEssai.Balle(blesse.Corps, ZoneDuCorps.Cuisse, 0, tireur: danger);
        GensDEssai.Balle(blesse.Corps, ZoneDuCorps.Cuisse, 1, tireur: danger);
        var s = ami.GetComponent<Secouriste>();
        async Awaitable Photo(EtatBlesse qui, Vector3 decalage, float fov = 42f)
        {
            await b.FinImage();
            Vector3 p = qui.Corps.Squelette.Bassin.position;
            b.PhotoMonde(p + decalage, p + Vector3.up * 0.35f, fov);
        }
        await b.Jusqua(() => s.Etape == EtapeDeSecours.Tirer, 20f);
        foreach (float t in new[] { 0.5f, 1f, 1.5f }) { await b.Attendre(t == 0.5f ? 0.5f : 0.6f); await Photo(blesse, new Vector3(2.6f, 1.3f, -1.6f)); }
        await Photo(blesse, new Vector3(-2.4f, 1.6f, -1f));
        await b.Jusqua(() => s.Etape == EtapeDeSecours.Soigner, 12f);
        await b.Attendre(1.4f);
        await Photo(blesse, new Vector3(1.9f, 1.3f, -1.8f));
        await b.Attendre(1.2f);
        await Photo(blesse, new Vector3(-1.9f, 1.3f, -1.8f));
        await Photo(blesse, new Vector3(0.3f, 2.6f, -0.9f));
        await b.Jusqua(() => blesse.Corps.Debout, 14f);
        await b.Attendre(0.8f);
        await Photo(blesse, new Vector3(1.6f, 1.2f, -2.8f), 50f);
        // Le joueur soigne
        Ranger();
        await b.Placer(B + new Vector3(10f, 0f, -6f), 0f);
        var e = GensDEssai.Blessable(B + new Vector3(10f, 0f, 0f), 90f, "Mourant");
        await b.Attendre(0.4f);
        e.Sante.RecevoirDegats(95f);
        GensDEssai.Balle(e.Corps, ZoneDuCorps.Ventre);
        await b.Jusqua(() => e.Corps.AuRepos, 8f);
        await b.Attendre(14f);
        Vector3 q = GesteDeSoin.PointASoigner(e);
        await b.Placer(new Vector3(q.x, 0f, q.z) + Vector3.back * 0.85f, 0f);
        await b.Attendre(0.4f);
        await b.Taper(Key.E);
        await b.Attendre(2.5f);
        await Photo(e, new Vector3(1.9f, 1.3f, 1.5f));
        await Photo(e, new Vector3(-1.6f, 1.1f, 1.8f));
        await Photo(e, new Vector3(0.6f, 2.8f, 0.3f));
        // Il se rend
        Ranger();
        danger = Danger(B + new Vector3(0f, 0f, -12f));
        var c = EssaisBras.Combattant(B, 180f, 0.55f, 0.2f, nom: "Se rend");
        c.Attaquer(danger.transform);
        await b.Attendre(2f);
        c.SeRendre();
        await b.Attendre(1.6f);
        await Photo(c.GetComponent<EtatBlesse>(), new Vector3(0.9f, 0.7f, -3f), 48f);
        b.FermerPlanche("zones_soins");
        Ranger();
    }
}
