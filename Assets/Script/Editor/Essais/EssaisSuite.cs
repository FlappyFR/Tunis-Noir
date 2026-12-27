using System.Collections.Generic;
using UnityEngine;

/// <summary>La suite (docs/REACTIONS_AUX_BALLES.md, partie 6) : les six comportements, rester au sol, se relever à sa façon. Plusieurs personnes à la fois, chacune dans son couloir.</summary>
public static class EssaisSuite
{
    private const string G = "Suite";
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

    private static Transform Danger(Vector3 place)
    {
        var g = new GameObject("Danger");
        g.transform.position = place;
        decor.Add(g);
        return g.transform;
    }

    private static void Ranger()
    {
        foreach (var g in decor) if (g != null) Object.Destroy(g);
        decor.Clear();
        ReactionBalle.VariationImposee = -1f;
        ReactionBalle.ChuteImposee = null;
        ChoixChute.Oublier();
        GensDEssai.Vider();
    }

    // Une balle au ventre, de cette secousse, venue de ce danger
    private static void Toucher(EtatBlesse e, Transform danger, float secousse, ZoneDuCorps zone = ZoneDuCorps.Ventre)
    {
        var a = e.GetComponent<Adrenaline>();
        var c = CalculReaction.Calculer(ProfilCorps.De(FichePNJ.De(e.gameObject)), zone, 18.49f, a.Valeur, a.Douleur, ReglagesReactions.ParDefaut.table, 1f, a.DelaiPris);
        ReactionBalle.VariationImposee = secousse / c.secousse;
        Vector3 d = e.transform.position - danger.position;
        d.y = 0f;
        GensDEssai.Balle(e.Corps, zone, direction: d.normalized, tireur: danger.gameObject);
        ReactionBalle.VariationImposee = -1f;
    }

    private static bool Cache(Vector3 danger, Vector3 p)
    {
        foreach (var t in Physics.RaycastAll(danger + Vector3.up * 1.5f, p - danger - Vector3.up * 1.5f, Vector3.Distance(danger + Vector3.up * 1.5f, p), ~0, QueryTriggerInteraction.Ignore))
            if (decor.Contains(t.collider.gameObject)) return true;
        return false;
    }

    private static readonly (Suite suite, float courage, float temperament, float x)[] six =
    {
        (Suite.SAccroche, 0.55f, 0.8f, -20f), (Suite.SeFige, 0.35f, 0.2f, -12f), (Suite.SeProtege, 0.55f, 0.2f, -4f),
        (Suite.Panique, 0.35f, 0.8f, 4f), (Suite.SerreLesDents, 0.85f, 0.2f, 12f), (Suite.Rage, 0.85f, 0.8f, 20f),
    };

    [Essai(G, 370)]
    public static async Awaitable LesSixSuites(Banc b)
    {
        bool table = SuiteBlesse.Choisir(0.39f, 0.49f) == Suite.SeFige && SuiteBlesse.Choisir(0.39f, 0.5f) == Suite.Panique && SuiteBlesse.Choisir(0.4f, 0f) == Suite.SeProtege && SuiteBlesse.Choisir(0.7f, 1f) == Suite.SAccroche
            && SuiteBlesse.Choisir(0.71f, 0f) == Suite.SerreLesDents && SuiteBlesse.Choisir(1f, 1f) == Suite.Rage;
        b.Vrai("Le tableau courage et tempérament, limites comprises", table);
        await b.Placer(B + new Vector3(0f, 0f, -20f));
        Ranger();
        var gens = new List<(Suite suite, EtatBlesse e, SuiteBlesse s, CombattantPNJ c, ArmePNJ a, Transform danger)>();
        foreach (var (suite, courage, temperament, x) in six)
        {
            var danger = Danger(B + new Vector3(x, 0f, -12f));
            var c = EssaisBras.Combattant(B + new Vector3(x, 0f, 0f), 180f, courage, temperament, tire: true, nom: suite.ToString());
            gens.Add((suite, c.GetComponent<EtatBlesse>(), c.GetComponent<SuiteBlesse>(), c, c.GetComponent<ArmePNJ>(), danger));
            c.Attaquer(danger);
        }
        Bloc(B + new Vector3(-2.5f, 1.1f, 3.5f), new Vector3(2.4f, 2.2f, 0.5f)); // un muret derrière celui qui se protège
        await b.Attendre(2.2f);
        var depart = new Dictionary<Suite, Vector3>();
        var debut = new Dictionary<Suite, float>();
        var tirs = new Dictionary<Suite, int>();
        var vues = new Dictionary<Suite, Suite>();
        float arret = -1f, vitesseApres = 0f, loinPanique = 0f, bloom = 0f, minRage = 99f, avanceRage = 0f, assisA = -1f, changeDe = 0f;
        bool regardePanique = false, cache = false, presse = false, parleSerre = false;
        foreach (var g in gens)
        {
            depart[g.suite] = g.e.transform.position;
            tirs[g.suite] = g.c.Tirs;
            g.s.Commence += s => { vues[g.suite] = s; debut[g.suite] = Time.time; if (s == Suite.SeFige) tirs[s] = g.c.Tirs; };
            if (g.suite == Suite.Rage) g.s.SArreteNet += () => arret = Time.time;
            Toucher(g.e, g.danger, 12f);
        }
        float t0 = Time.time;
        while (Time.time - t0 < 9.5f)
        {
            await b.FinImage();
            float t = Time.time - t0;
            foreach (var g in gens)
            {
                Vector3 p = g.e.transform.position;
                float d = Vector3.Distance(p, g.danger.position);
                switch (g.suite)
                {
                    case Suite.SeFige: if (assisA < 0f && g.e.Corps.Allonge && g.e.Corps.PoseAuSol == Geste.SolAssis) assisA = t; break;
                    case Suite.Panique: loinPanique = Mathf.Max(loinPanique, d); if (g.s.Actuelle == Suite.Panique) regardePanique |= Vector3.Dot(g.e.transform.forward, g.danger.position - p) > 0f && t > 3f; break;
                    case Suite.SeProtege: cache |= g.s.Actuelle == Suite.SeProtege && Cache(g.danger.position, g.e.Corps.Squelette.Bassin.position); presse |= g.e.GetComponent<MainPlaie>().Presse; break;
                    case Suite.SAccroche: if (g.s.Actuelle == Suite.SAccroche) bloom = Mathf.Max(bloom, g.a.GeneDuBloom); break;
                    case Suite.SerreLesDents: changeDe = Mathf.Max(changeDe, Vector3.Distance(p, depart[g.suite])); parleSerre |= g.s.Actuelle == Suite.SerreLesDents; break;
                    case Suite.Rage: if (arret < 0f) minRage = Mathf.Min(minRage, d); else if (Time.time > arret + 0.45f && Time.time < arret + 0.7f) vitesseApres = Mathf.Max(vitesseApres, g.e.Corps.Moteur.VitesseSol); break;
                }
            }
        }
        foreach (var g in gens) b.Vrai($"{g.suite} : c'est bien sa suite", vues.TryGetValue(g.suite, out var v) && v == g.suite, vues.TryGetValue(g.suite, out v) ? v.ToString() : "aucune");
        float D(Suite s) => debut.TryGetValue(s, out float x) ? x - t0 : -1f;
        var parSuite = new Dictionary<Suite, (EtatBlesse e, SuiteBlesse s, CombattantPNJ c, Transform danger)>();
        foreach (var g in gens) parSuite[g.suite] = (g.e, g.s, g.c, g.danger);
        b.Vrai("Se fige : il s'assoit et ne tire plus", assisA > 0f && assisA < 7f && parSuite[Suite.SeFige].c.Tirs == tirs[Suite.SeFige], $"assis à {assisA:0.0} s, suite à {D(Suite.SeFige):0.0} s");
        b.Vrai("Panique : il fuit sans regarder", loinPanique > 24f && !regardePanique, $"{loinPanique:0.0} m du danger");
        b.Vrai("Se protège : il est caché et presse sa plaie", cache && presse, $"caché {cache}, presse {presse}, abri {parSuite[Suite.SeProtege].s.AbriChoisi}");
        var acc = parSuite[Suite.SAccroche];
        float recul = Vector3.Distance(acc.e.transform.position, acc.danger.position) - Vector3.Distance(depart[Suite.SAccroche], acc.danger.position);
        b.Vrai("S'accroche : il tire encore, mal, en reculant", acc.c.Tirs > tirs[Suite.SAccroche] && recul > 1.5f && bloom >= 1.8f, $"{acc.c.Tirs - tirs[Suite.SAccroche]} balles, recule de {recul:0.0} m, bloom ×{bloom:0.0}");
        b.Vrai("Serre les dents : il change de place puis reprend", changeDe > 3f && parleSerre && parSuite[Suite.SerreLesDents].s.Actuelle == Suite.Aucune, $"{changeDe:0.0} m");
        avanceRage = Vector3.Distance(depart[Suite.Rage], parSuite[Suite.Rage].danger.position) - minRage;
        float dureeRage = arret - t0 - D(Suite.Rage);
        b.Vrai("Rage : il avance encore 3 à 5 s, puis s'arrête net", arret > 0f && dureeRage is > 2.9f and < 5.2f && avanceRage > 3f && vitesseApres < 0.25f, $"{dureeRage:0.0} s, avance de {avanceRage:0.0} m, {parSuite[Suite.Rage].c.Tirs - tirs[Suite.Rage]} balles, puis {vitesseApres:0.00} m/s");
        Ranger();
    }

    [Essai(G, 371)]
    public static async Awaitable SeReleverASaFacon(Banc b)
    {
        await b.Placer(B + new Vector3(0f, 0f, -12f));
        Ranger();
        int Nombre(FichePNJ f, System.Func<float, bool> bon) { for (int n = 1; n < 500; n++) { f.NombrePersonnel = n; if (bon(f.Hasard(36))) return n; } return 1; }
        var gens = new List<(FaconDeSeRelever facon, EtatBlesse e, SuiteBlesse s)>();
        CorpsPNJ ami = null;
        foreach (var (facon, courage, x) in new[] { (FaconDeSeRelever.EnDeuxFois, 0.45f, -12f), (FaconDeSeRelever.DUnCoup, 0.6f, -4f), (FaconDeSeRelever.MainAuMur, 0.55f, 4f), (FaconDeSeRelever.RepousseLAide, 0.6f, 12f), (FaconDeSeRelever.Simple, 0.2f, 20f) })
        {
            var e = GensDEssai.Blessable(B + new Vector3(x, 0f, 0f), 180f, facon.ToString(), courage, 0.2f);
            var f = FichePNJ.De(e.gameObject);
            Nombre(f, facon == FaconDeSeRelever.EnDeuxFois ? h => h < 0.15f : facon == FaconDeSeRelever.DUnCoup ? h => h > 0.6f : h => h < 0.5f);
            f.Bande = facon == FaconDeSeRelever.RepousseLAide ? 7 : 0;
            gens.Add((facon, e, e.GetComponent<SuiteBlesse>()));
        }
        // Le peureux a un cerveau : c'est lui qui choisit de rester par terre
        gens[4].s.SansCerveau = true;
        await b.Attendre(0.3f);
        var danger = Danger(B + new Vector3(0f, 0f, -14f));
        ReactionBalle.ChuteImposee = Chute.Cote;
        foreach (var g in gens) Toucher(g.e, danger, 40f);
        float t0 = Time.time;
        var debut = new float[5];
        var duree = new float[5];
        var haut = new float[5];
        var retombe = new float[5];
        bool appuye = false, mur = false;
        string quoi = "";
        while (Time.time - t0 < 9f)
        {
            await b.FinImage();
            for (int i = 0; i < 5; i++)
            {
                var c = gens[i].e.Corps;
                Vector3 bassin = c.Squelette.Bassin.position;
                if (c.Actuelle == CorpsPNJ.Phase.Effondre && c.Allonge || c.Actuelle == CorpsPNJ.Phase.Effondre && Time.time - t0 > 2.2f)
                {
                    if (i == 2 && !mur) { mur = true; Vector3 long_ = c.Squelette.Tete.position - bassin; long_.y = 0f; Vector3 cote = Vector3.Cross(Vector3.up, long_.normalized); var m = Bloc(bassin + cote * 0.7f + Vector3.up * (1.5f - bassin.y), new Vector3(0.2f, 3f, 3f)); m.transform.rotation = Quaternion.LookRotation(long_.normalized); Physics.SyncTransforms(); }
                    if (i == 3 && ami == null)
                    {
                        ami = GensDEssai.Blessable(new Vector3(bassin.x + 0.95f, 0f, bassin.z), -90f, "Ami", 0.6f).Corps;
                        FichePNJ.De(ami.gameObject).Bande = 7;
                    }
                }
                if (c.Actuelle == CorpsPNJ.Phase.SeReleve)
                {
                    if (debut[i] == 0f) debut[i] = Time.time;
                    haut[i] = Mathf.Max(haut[i], bassin.y);
                    retombe[i] = Mathf.Max(retombe[i], haut[i] - bassin.y);
                    if (i == 2 && c.GetComponent<AppuiDecor>().Tient) { appuye = true; quoi = c.GetComponent<AppuiDecor>().Quoi.ToString(); }
                }
                else if (debut[i] > 0f && duree[i] == 0f && c.Debout) duree[i] = Time.time - debut[i];
            }
        }
        string Dit(int i) => $"{gens[i].s.Releve}, {duree[i]:0.0} s, retombe de {retombe[i] * 100f:0} cm";
        b.Vrai("En deux fois : il monte, retombe, recommence", gens[0].s.Releve == FaconDeSeRelever.EnDeuxFois && retombe[0] > 0.08f && duree[0] > 0f, Dit(0));
        b.Vrai("D'un seul coup : plus rapide, sans retomber", gens[1].s.Releve == FaconDeSeRelever.DUnCoup && duree[1] > 0f && duree[1] < duree[0] - 0.8f && retombe[1] < 0.08f, Dit(1));
        b.Vrai("Une main au mur", gens[2].s.Releve == FaconDeSeRelever.MainAuMur && appuye && duree[2] > 0f, Dit(2) + ", " + quoi);
        b.Vrai("Il repousse l'aide d'un ami", gens[3].s.Releve == FaconDeSeRelever.RepousseLAide && gens[3].s.Repousse && duree[3] > 0f, Dit(3));
        b.Vrai("Courage de 0,2 : il choisit de rester par terre", !gens[4].e.Corps.Debout && gens[4].e.ResteAuSol && gens[4].e.Actuel == EtatDuCorps.ATerre, $"{gens[4].e.Actuel}, reste {gens[4].e.ResteAuSol}");
        Ranger();
    }

    [Essai("Voix", 380)]
    public static async Awaitable LaVoix(Banc b)
    {
        await b.Placer(B + new Vector3(0f, 0f, -10f));
        Ranger();
        VoixBlesse.Oublier();
        var gens = new List<(Suite suite, EtatBlesse e, VoixBlesse v)>();
        foreach (var (suite, courage, temperament, x) in six)
        {
            var e = GensDEssai.Blessable(B + new Vector3(x * 0.6f, 0f, 0f), 180f, suite.ToString(), courage, temperament);
            e.GetComponent<SuiteBlesse>().SansCerveau = true;
            e.GetComponent<Adrenaline>().Valeur = 70f; // il s'y attend : la douleur vient plus tard
            gens.Add((suite, e, e.GetComponent<VoixBlesse>()));
        }
        await b.Attendre(0.3f);
        var danger = Danger(B + new Vector3(0f, 0f, -14f));
        var sons = new Dictionary<Suite, List<(VoixBlesse.Son son, float t)>>();
        var comprend = new Dictionary<Suite, float>();
        var debut = new Dictionary<Suite, float>();
        var vus = new Dictionary<Suite, int>();
        float t0 = Time.time;
        foreach (var g in gens)
        {
            (sons[g.suite], vus[g.suite]) = (new List<(VoixBlesse.Son, float)>(), 0);
            g.e.GetComponent<ReactionBalle>().Decouvre += () => comprend.TryAdd(g.suite, Time.time - t0);
            g.e.GetComponent<SuiteBlesse>().Commence += _ => debut.TryAdd(g.suite, Time.time - t0);
            Toucher(g.e, danger, 9f);
        }
        while (Time.time - t0 < 11f)
        {
            foreach (var g in gens) if (g.v.Nombre != vus[g.suite]) { vus[g.suite] = g.v.Nombre; sons[g.suite].Add((g.v.Dernier, g.v.DernierA - t0)); }
            await b.FinImage();
        }
        string Dit(Suite s) => string.Join(" ", sons[s].ConvertAll(x => $"{x.son}@{x.t:0.0}")) + (comprend.TryGetValue(s, out float c) ? $", comprend à {c:0.0}" : ", ne comprend pas") + (debut.TryGetValue(s, out float d) ? $", suite à {d:0.0}" : "");
        bool Apres(Suite s, System.Func<VoixBlesse.Son, bool> bon, int minimum, int maximum)
        {
            if (!debut.TryGetValue(s, out float d)) return false;
            int n = 0;
            foreach (var x in sons[s]) if (x.t > d) { if (!bon(x.son)) return false; n++; }
            return n >= minimum && n <= maximum;
        }
        bool souffle = true, silence = true, ah = true;
        foreach (var g in gens)
        {
            var l = sons[g.suite];
            souffle &= l.Count > 0 && l[0].son == VoixBlesse.Son.Souffle && l[0].t < 0.1f;
            float c = comprend.TryGetValue(g.suite, out float x) ? x : 99f;
            silence &= l.Count < 2 || l[1].t >= c - 0.02f;
            ah &= l.Exists(y => y.son == VoixBlesse.Son.Ah);
        }
        b.Vrai("À l'impact, le souffle coupé", souffle);
        b.Vrai("Rien pendant le flottement", silence);
        b.Vrai("Un « ah » quand il a mal", ah);
        b.Vrai("Se fige : silence", Apres(Suite.SeFige, s => s == VoixBlesse.Son.Ah, 0, 1), Dit(Suite.SeFige));
        b.Vrai("Panique : il crie", Apres(Suite.Panique, s => s is VoixBlesse.Son.Ah or VoixBlesse.Son.Fort, 2, 6), Dit(Suite.Panique));
        b.Vrai("Se protège : respiration serrée, un gémissement", Apres(Suite.SeProtege, s => s is VoixBlesse.Son.Serre or VoixBlesse.Son.Gemit or VoixBlesse.Son.Ah, 1, 6), Dit(Suite.SeProtege));
        b.Vrai("S'accroche : il jure", Apres(Suite.SAccroche, s => s is VoixBlesse.Son.Juron or VoixBlesse.Son.Ah, 1, 5), Dit(Suite.SAccroche));
        b.Vrai("Serre les dents : aucun cri", Apres(Suite.SerreLesDents, s => s is VoixBlesse.Son.Serre or VoixBlesse.Son.Ah, 1, 4) && sons[Suite.SerreLesDents].FindAll(x => x.son == VoixBlesse.Son.Ah).Count <= 1, Dit(Suite.SerreLesDents));
        b.Vrai("Rage : il jure", Apres(Suite.Rage, s => s is VoixBlesse.Son.Juron or VoixBlesse.Son.Fort or VoixBlesse.Son.Ah, 1, 5), Dit(Suite.Rage));
        b.Vrai("Un cri sur trois au maximum est fort", VoixBlesse.CrisForts * 3 <= VoixBlesse.Cris && VoixBlesse.CrisForts > 0, $"{VoixBlesse.CrisForts} forts sur {VoixBlesse.Cris}");
        // Un KO coupe la voix
        GensDEssai.Balle(gens[3].e.Corps, ZoneDuCorps.Crane, degats: 60f);
        int avant = gens[3].v.Nombre;
        await b.Attendre(2.5f);
        b.Vrai("Hors de combat, plus un mot", gens[3].v.Nombre == avant && !gens[3].e.EstVivant);
        Ranger();
    }

    [Essai("Voix", 381)]
    public static async Awaitable SixALaFois(Banc b)
    {
        await b.Placer(B + new Vector3(0f, 0f, -11f));
        Ranger();
        var gens = new List<ReactionBalle>();
        for (int i = 0; i < 6; i++)
        {
            var e = GensDEssai.Blessable(B + new Vector3(-7.5f + i * 3f, 0f, (i % 2) * 2.5f), 180f, "Six " + i, 0.3f + 0.1f * i, 0.4f);
            gens.Add(e.GetComponent<ReactionBalle>());
        }
        await b.Attendre(1f);
        var danger = Danger(B + new Vector3(0f, 0f, -14f));
        // Une première balle ailleurs : dans l'éditeur, elle paie la mise en route du code
        Toucher(GensDEssai.Blessable(B + new Vector3(0f, 0f, 14f), 180f, "Mise en route"), danger, 20f);
        await b.Attendre(3f);
        using var boucle = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Internal, "PlayerLoop", 1);
        using var update = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Scripts, "BehaviourUpdate", 1);
        using var late = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Scripts, "LateBehaviourUpdate", 1);
        using var memoire = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Memory, "GC Allocated In Frame", 1);
        float ms = 1e-6f;
        async Awaitable Detailler(string nom, float duree)
        {
            var s = new double[5];
            int n = 0;
            float t = Time.time;
            while (Time.time - t < duree)
            {
                await b.Image();
                n++;
                s[0] += boucle.LastValue * ms; s[1] += update.LastValue * ms; s[2] += late.LastValue * ms; s[3] += memoire.LastValue / 1024.0; s[4] = System.Math.Max(s[4], boucle.LastValue * ms);
            }
            b.Note($"{nom} : boucle {s[0] / n:0.00} ms (pire {s[4]:0.0}), Update {s[1] / n:0.00}, LateUpdate {s[2] / n:0.00}, mémoire {s[3] / n:0.0} Ko par image, {n} images");
        }
        await Detailler("Calme", 1.5f);
        async Awaitable<(float moyenne, float pire)> Mesurer(float duree)
        {
            var l = new List<float>();
            float t = Time.time;
            while (Time.time - t < duree) { await b.Image(); if (boucle.Valid && boucle.LastValue > 0) l.Add(boucle.LastValue * 1e-6f); }
            if (l.Count == 0) return (-1f, -1f);
            l.Sort();
            float somme = 0f;
            foreach (float x in l) somme += x;
            return (somme / l.Count, l[Mathf.Min(l.Count - 1, (int)(l.Count * 0.98f))]);
        }
        var calme = await Mesurer(2f);
        int complets = 0, simples = 0, maximum = 0;
        int reagi = 0;
        foreach (var r in gens) r.Reagit += _ => reagi++;
        var chrono = new System.Text.StringBuilder();
        foreach (var r in gens)
        {
            var w = System.Diagnostics.Stopwatch.StartNew();
            Toucher(r.GetComponent<EtatBlesse>(), danger, 20f);
            chrono.Append(w.Elapsed.TotalMilliseconds.ToString("0.0")).Append(' ');
        }
        b.Note("Une balle, en ms, l'une après l'autre : " + chrono);
        foreach (var r in gens) if (r.Niveau == Detail.Complet) complets++; else if (r.Niveau == Detail.Simple) simples++;
        b.Vrai("Six touchés de près : quatre réactions complètes, les deux plus anciennes finissent en simple", complets == 4 && simples == 2 && gens[0].Niveau == Detail.Simple && gens[1].Niveau == Detail.Simple, $"{complets} complètes, {simples} simples");
        _ = Detailler("Impact", 0.4f);
        _ = Detailler("Cinq secondes", 4.8f);
        var mesure = Mesurer(5f);
        float t0 = Time.time;
        while (Time.time - t0 < 4.9f) { await b.Image(); maximum = Mathf.Max(maximum, DetailReaction.Nombre); }
        var choc = await mesure;
        b.Vrai("Jamais plus de quatre réactions complètes", maximum is > 0 and <= 4, $"{maximum}");
        b.Vrai("Les six ont réagi", reagi == 6, $"{reagi}");
        b.Vrai("Six personnes touchées en même temps : le jeu reste fluide", choc.moyenne > 0f && choc.moyenne < calme.moyenne + 3f && choc.pire < Mathf.Max(16.6f, calme.pire * 1.5f), $"calme {calme.moyenne:0.0} ms (pire {calme.pire:0.0}), pendant {choc.moyenne:0.0} ms (pire {choc.pire:0.0})");
        Ranger();
    }

    [Essai("Voix", 382)]
    public static async Awaitable DeLoin(Banc b)
    {
        await b.Placer(B + new Vector3(0f, 0f, -20f));
        Ranger();
        // La caméra est vers z = -24 : l'un à 15 m, l'autre à 40, le dernier à 80
        var gens = new List<EtatBlesse>();
        foreach (float z in new[] { -8f, 18f, 58f }) gens.Add(GensDEssai.Blessable(B + new Vector3(0f, 0f, z), 180f, "À " + z, 0.6f, 0.4f));
        for (int i = 0; i < 3; i++) gens[i].transform.position += Vector3.right * (i * 1.5f);
        await b.Attendre(0.6f);
        var danger = Danger(B + new Vector3(0f, 0f, -30f));
        var presse = new bool[3];
        var delai = new float[3];
        float t0 = Time.time;
        for (int i = 0; i < 3; i++) { int k = i; gens[i].GetComponent<ReactionBalle>().Decouvre += () => delai[k] = Time.time - t0; gens[i].GetComponent<Adrenaline>().Valeur = 70f; }
        foreach (var e in gens) Toucher(e, danger, 12f);
        var niveaux = gens.ConvertAll(e => e.GetComponent<ReactionBalle>().Niveau);
        b.Vrai("Le détail baisse avec la distance", niveaux[0] == Detail.Complet && niveaux[1] == Detail.SansLesMains && niveaux[2] == Detail.Simple, string.Join(", ", niveaux));
        while (Time.time - t0 < 4.5f) { await b.FinImage(); for (int i = 0; i < 3; i++) presse[i] |= gens[i].GetComponent<MainPlaie>().Main >= 0; }
        b.Vrai("Main sur la plaie de près seulement", presse[0] && !presse[1] && !presse[2], string.Join(", ", presse));
        b.Vrai("La secousse et le délai restent les mêmes partout", delai[0] > 0.1f && Mathf.Abs(delai[0] - delai[1]) < 0.1f && Mathf.Abs(delai[0] - delai[2]) < 0.1f, $"{delai[0]:0.00} / {delai[1]:0.00} / {delai[2]:0.00} s");
        // Il s'approche : la main revient
        await b.Placer(B + new Vector3(0f, 0f, 8f));
        await b.Attendre(1.2f);
        b.Vrai("En s'approchant, la main revient sur la plaie", gens[1].GetComponent<MainPlaie>().Main >= 0);
        Ranger();
    }

    [Essai("Voix", 383)]
    public static async Awaitable RejouerLaBalle(Banc b)
    {
        await b.Placer(B + new Vector3(0f, 0f, -8f));
        Ranger();
        var gens = new List<EtatBlesse>();
        for (int i = 0; i < 3; i++) gens.Add(GensDEssai.Blessable(B + new Vector3(-3f + i * 3f, 0f, 0f), 180f - 40f * i, "Suivant " + i, 0.2f + 0.35f * i, 0.4f));
        await b.Attendre(0.3f);
        ReactionBalle.VariationImposee = 1f;
        GensDEssai.Balle(gens[0].Corps, ZoneDuCorps.Cuisse, cote: 1);
        float secousse = gens[0].GetComponent<ReactionBalle>().Derniere.secousse;
        await b.Attendre(2.5f);
        bool auSol = !gens[0].Corps.Debout;
        RejouerBalle.MemePersonne();
        for (int i = 0; i < 40; i++)
        {
            if (gens[0].Blessures.Plaies.Count > 0) break;
            await b.Image();
        }
        var p = gens[0].Blessures.Plaies;
        b.Vrai("Rejouer : la même personne, la même balle, une seule plaie", auSol && p.Count == 1 && p[0].zone == ZoneDuCorps.Cuisse && p[0].cote == 1 && Mathf.Abs(gens[0].GetComponent<ReactionBalle>().Derniere.secousse - secousse) < 0.01f, $"{p.Count} plaie(s), {secousse:0.0}");
        float haut = p.Count > 0 ? p[0].Point.y : 0f;
        b.Vrai("Il était debout quand la balle est repartie", haut is > 0.5f and < 0.95f, $"plaie à {haut:0.00} m");
        RejouerBalle.PersonneSuivante();
        await b.Image(4);
        RejouerBalle.PersonneSuivante();
        await b.Image(4);
        b.Vrai("Personne suivante : la même balle, du même côté, sur chacun", gens[1].Blessures.Plaies.Count == 1 && gens[2].Blessures.Plaies.Count == 1 && gens[2].Blessures.Plaies[0].cote == 1 && gens[2].Blessures.Plaies[0].zone == ZoneDuCorps.Cuisse);
        ReactionBalle.VariationImposee = -1f;
        Ranger();
    }

    [Essai("PhotosReactions", 384)]
    public static async Awaitable PhotosPanneau(Banc b)
    {
        await b.Placer(B + new Vector3(0f, 0f, -5f));
        Ranger();
        Bloc(B + new Vector3(0f, 1.2f, 1.1f), new Vector3(3f, 2.4f, 0.2f));
        var e = GensDEssai.Blessable(B + new Vector3(0f, 0f, 0.35f), 180f, "Montré", 0.6f, 0.4f);
        await b.Attendre(0.4f);
        DessinBlessures.Actif = true;
        await b.Taper(UnityEngine.InputSystem.Key.F4);
        Toucher(e, Danger(B + new Vector3(0f, 0f, -12f)), 24f);
        await b.Jusqua(() => e.GetComponent<AppuiDecor>().Main >= 0 || e.Corps.EnChute, 4f);
        await b.Attendre(0.25f);
        b.Ecran("reaction_panneau");
        await b.Image(4);
        await b.Taper(UnityEngine.InputSystem.Key.F4);
        await b.Taper(UnityEngine.InputSystem.Key.F4);
        DessinBlessures.Actif = false;
        // Blessés et morts mêlés : on doit les distinguer sans rien connaître des règles
        Ranger();
        var gens = new List<EtatBlesse>();
        for (int i = 0; i < 6; i++) gens.Add(GensDEssai.Blessable(B + new Vector3(-7.5f + i * 3f, 0f, 0f), 180f, "D" + i, i == 0 ? 0.2f : 0.5f, 0.2f));
        await b.Attendre(0.4f);
        GensDEssai.Balle(gens[0].Corps, ZoneDuCorps.Ventre); // peureux : assis
        gens[0].GetComponent<SuiteBlesse>().SansCerveau = true;
        GensDEssai.Balle(gens[1].Corps, ZoneDuCorps.Crane, degats: 60f);
        GensDEssai.Balle(gens[2].Corps, ZoneDuCorps.Cuisse, cote: 0);
        GensDEssai.Balle(gens[3].Corps, ZoneDuCorps.Coeur, degats: 60f);
        GensDEssai.Balle(gens[4].Corps, ZoneDuCorps.Genou, cote: 1);
        GensDEssai.Balle(gens[5].Corps, ZoneDuCorps.Crane, direction: Vector3.right, degats: 60f);
        await b.Attendre(5.5f);
        foreach (int k in new[] { 1, 3, 5 }) { var s = gens[k].Corps.Squelette; b.Note($"Mort {k} : genoux à {s.Jambes[0].milieu.position.y:0.00} et {s.Jambes[1].milieu.position.y:0.00} m du sol"); }
        b.OuvrirPlanche(520, 380, 3, 2);
        foreach (var x in gens) { Vector3 c = x.Corps.Squelette.Bassin.position; b.PhotoMonde(new Vector3(c.x - 1.4f, 1.7f, c.z - 2.4f), new Vector3(c.x, 0.3f, c.z), 42f); }
        b.FermerPlanche("reaction_blesse_ou_mort");
        Ranger();
    }

    [Essai("PhotosReactions", 373)]
    public static async Awaitable PhotosSuites(Banc b)
    {
        await b.Placer(B + new Vector3(0f, 0f, -20f));
        Ranger();
        var gens = new List<(EtatBlesse e, Transform danger)>();
        foreach (var (suite, courage, temperament, x) in six)
        {
            var danger = Danger(B + new Vector3(x, 0f, -12f));
            var c = EssaisBras.Combattant(B + new Vector3(x, 0f, 0f), 180f, courage, temperament, tire: true, nom: suite.ToString());
            gens.Add((c.GetComponent<EtatBlesse>(), danger));
            c.Attaquer(danger);
        }
        Bloc(B + new Vector3(-2.5f, 0.55f, 3.5f), new Vector3(2.4f, 1.1f, 0.5f));
        await b.Attendre(2.2f);
        b.OuvrirPlanche(290, 300, 6, 7);
        foreach (var g in gens) Toucher(g.e, g.danger, 12f);
        float t0 = Time.time;
        foreach (float quand in new[] { 1f, 2.2f, 3.2f, 4.2f, 5.4f, 6.4f, 8f })
        {
            while (Time.time - t0 < quand) await b.Image();
            await b.FinImage();
            foreach (var g in gens) { Vector3 c = g.e.Corps.Squelette.Bassin.position; b.PhotoMonde(new Vector3(c.x - 1.4f, 1.5f, c.z - 2.6f), new Vector3(c.x, Mathf.Lerp(c.y, 0.85f, 0.6f), c.z), 42f); }
        }
        b.FermerPlanche("reaction_suites");
        Ranger();
    }

    [Essai("PhotosReactions", 374)]
    public static async Awaitable PhotosReleves(Banc b)
    {
        await b.Placer(B + new Vector3(0f, 0f, -12f));
        Ranger();
        var gens = new List<EtatBlesse>();
        for (int i = 0; i < 4; i++)
        {
            var e = GensDEssai.Blessable(B + new Vector3(-12f + i * 8f, 0f, 0f), 180f, "R" + i, i == 0 ? 0.45f : 0.6f, 0.2f);
            var f = FichePNJ.De(e.gameObject);
            for (int n = 1; n < 500; n++) { f.NombrePersonnel = n; float h = f.Hasard(36); if (i == 0 ? h < 0.15f : i == 1 ? h > 0.6f : h < 0.5f) break; }
            f.Bande = i == 3 ? 7 : 0;
            gens.Add(e);
        }
        await b.Attendre(0.3f);
        var danger = Danger(B + new Vector3(0f, 0f, -14f));
        ReactionBalle.ChuteImposee = Chute.Cote;
        foreach (var e in gens) Toucher(e, danger, 40f);
        await b.Attendre(2.3f);
        Vector3 p = gens[2].Corps.Squelette.Bassin.position, l = gens[2].Corps.Squelette.Tete.position - p;
        l.y = 0f;
        Vector3 versMur = Vector3.Cross(Vector3.up, l.normalized);
        if (Vector3.Dot(versMur, new Vector3(-1.6f, 0f, -2.4f)) > 0f) versMur = -versMur; // pas entre la caméra et lui
        var mur = Bloc(p + versMur * 0.7f + Vector3.up * (1.5f - p.y), new Vector3(0.2f, 3f, 3f));
        mur.transform.rotation = Quaternion.LookRotation(l.normalized);
        p = gens[3].Corps.Squelette.Bassin.position;
        var ami = GensDEssai.Blessable(new Vector3(p.x + 0.95f, 0f, p.z), -90f, "Ami", 0.6f);
        FichePNJ.De(ami.gameObject).Bande = 7;
        await b.Jusqua(() => gens[1].Corps.Actuelle == CorpsPNJ.Phase.SeReleve, 6f);
        b.OuvrirPlanche(330, 300, 4, 9);
        float t0 = Time.time;
        for (int k = 0; k < 9; k++)
        {
            while (Time.time - t0 < 0.3f + k * 0.45f) await b.Image();
            await b.FinImage();
            foreach (var e in gens) { Vector3 c = e.Corps.Squelette.Bassin.position; b.PhotoMonde(new Vector3(c.x - 1.6f, 1.5f, c.z - 2.4f), new Vector3(c.x + 0.1f, Mathf.Lerp(c.y, 0.8f, 0.6f), c.z), 42f); }
        }
        b.FermerPlanche("reaction_releves");
        Ranger();
    }

    [Essai(G, 372)]
    public static async Awaitable PassantsEtDeuxiemeBalle(Banc b)
    {
        await b.Placer(B + new Vector3(0f, 0f, -16f));
        Ranger();
        var gens = new List<(string nom, PedestrianAI p, Transform danger)>();
        foreach (var (nom, courage, temperament, x) in new[] { ("se fige", 0.35f, 0.2f, -12f), ("panique", 0.35f, 0.8f, -4f), ("se protège", 0.55f, 0.2f, 4f) })
        {
            var p = GensDEssai.Passant(B + new Vector3(x, 0f, 0f));
            FichePNJ.De(p.gameObject).Definir(courage, temperament, 0.5f, 75f, 1234);
            gens.Add((nom, p, Danger(B + new Vector3(x, 0f, -9f))));
        }
        Bloc(B + new Vector3(6f, 0.55f, 3f), new Vector3(2.4f, 1.1f, 0.6f)); // bas : il doit s'accroupir
        var chef = GensDEssai.Blessable(B + new Vector3(12f, 0f, 0f), 180f, "Chef", 0.9f, 0.6f, 0.6f, 80f);
        await b.Attendre(0.5f);
        foreach (var g in gens) Toucher(g.p.Blesse, g.danger, 12f);
        var dangerDuChef = Danger(B + new Vector3(12f, 0f, -9f));
        Toucher(chef, dangerDuChef, 14f);
        float v1 = chef.Corps.VitesseMaximum;
        float t0 = Time.time, assis = -1f, loin = 0f;
        bool cache = false, accroupi = false, deux = false;
        float v2 = 0f, lourd = 0f;
        while (Time.time - t0 < 8f)
        {
            await b.FinImage();
            float t = Time.time - t0;
            if (assis < 0f && gens[0].p.Blesse.Corps.Allonge && gens[0].p.Blesse.Corps.PoseAuSol == Geste.SolAssis) assis = t;
            loin = Mathf.Max(loin, Vector3.Distance(gens[1].p.transform.position, gens[1].danger.position));
            var pr = gens[2].p.Blesse.Corps;
            bool ici = Cache(gens[2].danger.position, pr.Squelette.Bassin.position);
            cache |= ici;
            accroupi |= ici && pr.Moteur.EstAccroupi;
            if (!deux && t > 2f) { deux = true; Toucher(chef, dangerDuChef, 14f); }
            if (deux && t > 2.2f) { v2 = chef.Corps.VitesseMaximum; lourd = Mathf.Max(lourd, chef.GetComponent<Rattrapage>().Lourdeur); }
        }
        b.Vrai("Un passant peureux et calme s'assoit, sans fuir", assis > 0f && !gens[0].p.Blesse.Corps.Debout, $"assis à {assis:0.0} s");
        b.Vrai("Un passant peureux et nerveux s'enfuit", loin > 18f, $"{loin:0.0} m");
        b.Vrai("Un passant prudent se cache, accroupi derrière un muret bas", cache && accroupi, $"caché {cache}, accroupi {accroupi}");
        b.Vrai("La deuxième balle est plus lourde : pas et vitesse", v2 < v1 && lourd >= 0.5f, $"vitesse maximum {v1:0.0} puis {v2:0.0} m/s, lourdeur {lourd:0.0}");
        Ranger();
    }
}
