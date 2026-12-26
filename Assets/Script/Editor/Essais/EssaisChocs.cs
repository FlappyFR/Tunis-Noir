using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Les chocs en voiture : force mesurée, corps projeté, blessures, éjection, portière tordue, passants.</summary>
public static class EssaisChocs
{
    private static async Awaitable<(Habitacle h, CorpsConducteur c, ReactionChocs r, ChocsVehicule v)> AuVolant(Banc b, Vector3? ou = null)
    {
        var (h, c) = await EssaisVoiture.AuVolant(b, ou);
        b.Sante.RemettreANeuf();
        await b.Attendre(0.4f);
        return (h, c, b.Joueur.GetComponent<ReactionChocs>(), h.GetComponent<ChocsVehicule>());
    }

    private static void Ceinture(Banc b, bool mise) => b.Joueur.GetComponent<PoidsConducteur>().Ceinture = mise;
    private static readonly Vector3 Avant = new Vector3(0f, 0.55f, 2.1f);

    // Lance la voiture à cette vitesse, contre un mur posé devant elle
    private static void Contre(Habitacle h, float vitesse, float distance)
    {
        Transform v = h.transform;
        EssaisVoiture.Bloc(v.position + v.forward * (distance + 2.3f) + Vector3.up, new Vector3(6f, 2.4f, 0.6f), v.rotation);
        h.Conduite.Corps.linearVelocity = v.forward * vitesse;
    }

    [Essai("Chocs", 170)]
    public static async Awaitable Mesure(Banc b)
    {
        // Même vitesse contre un mur : la force est le changement de vitesse de la voiture
        foreach (float vitesse in new[] { 3f, 7f, 10f })
        {
            var (h, c, r, v) = await AuVolant(b);
            Ceinture(b, true);
            Vector3 avant = default, apres = default; int recu = 0;
            v.Touchee += x => { if (x.nouveau) { recu++; avant = x.vitesseAvant; } };
            Contre(h, vitesse, vitesse < 5f ? 0.5f : vitesse * 0.45f);
            await b.Jusqua(() => recu > 0, 3f);
            await b.Attendre(0.12f);
            apres = h.Conduite.Corps.linearVelocity;
            float perdu = (avant - apres).magnitude;
            b.Vrai($"mur à {vitesse:0} m/s : force égale au changement de vitesse", recu >= 1 && Mathf.Abs(v.Dernier.force - perdu) < 0.18f * perdu + 0.3f, $"{v.Dernier.force:0.0} pour {perdu:0.0} m/s perdus");
            b.Vrai($"mur à {vitesse:0} m/s : choc de face", v.Dernier.Frontal && v.Dernier.point.z > 1.5f, $"{v.Dernier.elan}");
            b.Vrai($"mur à {vitesse:0} m/s : il s'était crispé avant", r.Crispe > 0.1f || r.Sonne, r.Crispe);
            EssaisVoiture.Ranger(b, h);
        }
        // Frôler un trottoir, rouler : rien
        {
            var (h, c, r, v) = await AuVolant(b);
            int recu = 0;
            v.Touchee += x => { if (x.force > 1.5f) recu++; };
            b.Appuyer(Key.W); await b.Attendre(3f); b.Appuyer(Key.D); await b.Attendre(1.5f); b.ToutRelacher(); b.Appuyer(Key.S); await b.Attendre(2f); b.ToutRelacher();
            b.Vrai("rouler, tourner, freiner : aucun choc", recu == 0, recu);
            EssaisVoiture.Ranger(b, h);
        }
    }

    [Essai("Chocs", 171)]
    public static async Awaitable Blessures(Banc b)
    {
        var (h, c, r, v) = await AuVolant(b);
        foreach (var (force, sans, avec) in new[] { (4f, 0f, 0f), (8f, 10.8f, 4.3f), (10f, 30f, 12f), (12f, 58.8f, 23.5f), (14f, 97.2f, 38.9f) })
            b.Vrai($"force {force:0} : {sans} points sans ceinture, {avec} avec", Mathf.Abs(r.Blessure(force, false) - sans) < 0.06f && Mathf.Abs(r.Blessure(force, true) - avec) < 0.06f, $"{r.Blessure(force, false):0.0} et {r.Blessure(force, true):0.0}");
        for (int i = 0; i < 2; i++)
        {
            Ceinture(b, i == 1);
            b.Sante.RemettreANeuf();
            float vie = b.Sante.PointsDeVie;
            v.Simuler(new Vector3(0f, 0f, -10f), Avant);
            await b.FinImage();
            float perdu = vie - b.Sante.PointsDeVie;
            b.Egal($"choc de 10 m/s {(i == 0 ? "sans" : "avec")} ceinture", perdu, i == 0 ? 30f : 12f, 0.2f);
            b.Vrai("il reste assis", c.Assis && !b.Joueur.GetComponent<PlayerRagdoll>().IsDown);
            await b.Attendre(3f);
        }
        // Deux chocs en 0,2 s : le plus fort seulement
        Ceinture(b, false);
        b.Sante.RemettreANeuf();
        float v0 = b.Sante.PointsDeVie;
        v.Simuler(new Vector3(0f, 0f, -8f), Avant);
        await b.Attendre(0.2f);
        v.Simuler(new Vector3(0f, 0f, -10f), Avant);
        await b.Image(2);
        b.Egal("deux chocs en 0,2 s (8 puis 10) : un seul de 10", v0 - b.Sante.PointsDeVie, 30f, 0.2f);
        await b.Attendre(3f);
        b.Sante.RemettreANeuf();
        v.Simuler(new Vector3(0f, 0f, -10f), Avant);
        await b.Attendre(0.2f);
        v.Simuler(new Vector3(0f, 0f, -8f), Avant);
        await b.Image(2);
        b.Egal("10 puis 8 : toujours un seul de 10", v0 - b.Sante.PointsDeVie, 30f, 0.2f);
        await b.Attendre(3f);
        EssaisVoiture.Ranger(b, h);
    }

    [Essai("Chocs", 172)]
    public static async Awaitable Projete(Banc b)
    {
        var (h, c, r, v) = await AuVolant(b);
        var mains = b.Joueur.GetComponent<MainsVolant>(); var poids = b.Joueur.GetComponent<PoidsConducteur>();
        foreach (var (nom, sens, signe) in new[] { ("de face", new Vector3(0f, 0f, -1f), 1f), ("par l'arrière", new Vector3(0f, 0f, 1f), -1f), ("par la gauche", new Vector3(1f, 0f, 0f), -1f), ("par la droite", new Vector3(-1f, 0f, 0f), 1f) })
            foreach (float force in new[] { 1f, 3f, 6f, 10f })
            {
                Ceinture(b, false);
                b.Sante.RemettreANeuf();
                await b.Attendre(0.2f); await b.FinImage();
                bool cote = sens.x != 0f;
                float max = 0f, saut = 0f, image = -1f, loin = 0f; bool lache = false, sonne = false; Vector3 tete = c.Local(c.Corps.Tete.position), elan = Vector3.zero;
                v.Simuler(sens * force, new Vector3(-sens.x * 0.85f, 0.6f, -sens.z * 2f));
                float t0 = Time.time, finSonne = 0f;
                for (int i = 0; i < 200; i++)
                {
                    await b.FinImage();
                    float p = (cote ? poids.Penchement.z : poids.Penchement.x) * signe;
                    if (p > max) { max = p; image = Time.time - t0; }
                    lache |= r.MainsLachees; if (r.Sonne) { sonne = true; finSonne = Time.time - t0; }
                    Vector3 t2 = c.Local(c.Corps.Tete.position);
                    saut = Mathf.Max(saut, (t2 - tete).magnitude);
                    tete = t2;
                    loin = Mathf.Max(loin, Mathf.Max(Mathf.Abs(t2.x), t2.z));
                    if (Time.time - t0 > 0.6f && !r.Sonne && !lache) break;
                    if (lache && !r.MainsLachees && c.Mains[0].Posee && c.Mains[1].Posee) break;
                }
                string q = $"{nom}, {force:0} m/s";
                bool dossier = sens.z > 0f;
                b.Vrai($"{q} : le corps part à l'opposé du choc (degrés)", dossier ? max is > 0f and < 4f : force switch { 1f => max is > 0.3f and < 4f, 3f => max is > 2f and < 12f, 6f => max > 5f, _ => max > 11f }, $"{max:0.0}° à {image:0.00} s");
                b.Vrai($"{q} : la tête reste dans la voiture et ne saute pas (cm par image)", saut < 0.14f && loin < 0.80f, $"{saut * 100f:0.0} cm, {loin:0.00} m");
                b.Vrai($"{q} : mains {(force > 8f ? "lâchées" : "au volant")}, sonné {(force < 4f ? "non" : force < 8f ? "0,5 s" : "1,5 s")}", lache == force > 8f && sonne == force >= 4f && (force < 4f || Mathf.Abs(finSonne - (force < 8f ? 0.5f : 1.5f)) < 0.12f), $"{finSonne:0.00} s");
                await b.Jusqua(() => r.Suite == "" && !r.Sonne, 9f);
            }
        await b.Attendre(0.8f);
        b.Vrai("à la fin, les deux mains au volant", mains.Etat(0) == MainsVolant.EtatMain.Tient && Equals(c.Mains[0].Cible, MainsVolant.Cercle));
        EssaisVoiture.Ranger(b, h);
    }

    [Essai("Chocs", 173)]
    public static async Awaitable Ejection(Banc b)
    {
        var mou = b.Joueur.GetComponent<PlayerRagdoll>();
        for (int i = 0; i < 2; i++)
        {
            bool attache = i == 1;
            var (h, c, r, v) = await AuVolant(b);
            var lien = b.Joueur.GetComponent<PlayerVehicleInteraction>();
            Ceinture(b, attache);
            Contre(h, 15.5f, 5f);
            await b.Jusqua(() => v.HeureDuDernier > Time.time - 0.2f && v.Dernier.force > 12f, 3f);
            await b.Image(3);
            b.Note($"force mesurée : {v.Dernier.force:0.0} m/s");
            if (!attache)
            {
                b.Vrai("sans ceinture : éjecté", r.Ejecte && mou.Effondre && !lien.IsInVehicle);
                float devant = 0f, vite = mou.Corps.HipsSpeed, dedans = 99f;
                for (int k = 0; k < 150; k++) { await b.FinImage(); if (!mou.Effondre) break; devant = Mathf.Max(devant, h.transform.InverseTransformPoint(mou.Corps.Hips.position).z); }
                dedans = h.transform.InverseTransformPoint(mou.Corps.Hips.position).z;
                b.Vrai("à la vitesse de la voiture (m/s)", vite > 9f, vite);
                b.Vrai("il passe par le pare-brise, sur le capot ou devant (m)", devant > 0.9f, devant);
                b.Vrai("le pare-brise est brisé", h.GetComponent<VehicleDamageManager>().Glass.GetState("Glass_Windshield") == VehicleGlassState.Broken);
                b.Vrai("blessé", b.Sante.PointsDeVie < 60f, b.Sante.PointsDeVie);
                await b.Jusqua(() => !mou.IsDown, 16f);
                await b.Attendre(0.5f);
                Vector3 l = h.transform.InverseTransformPoint(b.Pos);
                b.Vrai("il se relève hors de la voiture", !mou.IsDown && b.Joueur.enabled && (Mathf.Abs(l.x) > 0.85f || Mathf.Abs(l.z) > 1.9f || l.y > 0.6f), $"{l}");
            }
            else
            {
                b.Vrai("avec ceinture : il reste assis", c.Assis && lien.IsInVehicle && !mou.IsDown && !r.Ejecte);
                b.Vrai("inconscient : plus personne ne conduit", r.Inconscient && !h.Conduite.Voiture.HasDriver);
                b.Appuyer(Key.W);
                await b.Attendre(1f);
                b.Vrai("accélérer ne fait rien", !h.Conduite.Voiture.HasDriver);
                b.ToutRelacher();
                await b.Jusqua(() => !r.Inconscient, 5f);
                await b.Attendre(0.3f);
                b.Vrai("puis il revient à lui et conduit de nouveau", h.Conduite.Voiture.HasDriver && c.Assis);
                await b.Attendre(2.5f);
            }
            EssaisVoiture.Ranger(b, h);
        }
        // Hors de combat au volant : il se réveille avec toute sa vie, sans sortir d'un coup
        {
            var (h, c, r, v) = await AuVolant(b);
            b.Sante.RecevoirDegats(500f);
            await b.Image(3);
            b.Vrai("0 point au volant : affaissé sur son siège", c.Assis && r.Inconscient && b.Sante.EstHorsDeCombat);
            await b.Jusqua(() => !r.Inconscient, 8f);
            b.Vrai("puis il se réveille, toute sa vie revenue", c.Assis && !b.Sante.EstHorsDeCombat && b.Sante.Proportion > 0.99f, b.Sante.Proportion);
            await b.Attendre(1f);
            EssaisVoiture.Ranger(b, h);
        }
    }

    [Essai("Chocs", 174)]
    public static async Awaitable Apres(Banc b)
    {
        var (h, c, r, v) = await AuVolant(b);
        var g = b.Joueur.GetComponent<GestesHabitacle>(); var vue = b.Joueur.GetComponent<VisionTrouble>();
        Random.InitState(3);
        v.Simuler(new Vector3(0f, 0f, -9f), Avant);
        var vu = new System.Collections.Generic.List<string>(); float front = 9f, flou = 0f; int coups = g.Coups;
        for (float t0 = Time.time; Time.time - t0 < 9f;)
        {
            await b.FinImage();
            vue = b.Joueur.GetComponent<VisionTrouble>();
            if (vue != null) flou = Mathf.Max(flou, vue.Force);
            if (r.Suite != "" && !vu.Contains(r.Suite)) vu.Add(r.Suite);
            if (g.EnCours(0) == "front" && g.Touche(0)) front = Mathf.Min(front, Vector3.Distance(c.Corps.Doigts[0].Bout(1).position, c.Corps.Tete.position));
        }
        b.Vrai("sonné, puis : secoue la tête, touche son front, regarde les dégâts, s'énerve ou souffle", vu.Count == 4 && vu[0] == "secoue la tête" && vu[1] == "touche son front" && vu[2] == "regarde les dégâts", string.Join(", ", vu));
        b.Vrai("les doigts touchent le front (cm du centre de la tête)", front is > 0.08f and < 0.26f, front * 100f);
        b.Vrai("vision trouble, puis nette", flou > 0.4f && vue.Force < 0.01f, flou);
        g.SEnerver();
        await b.Attendre(1.5f);
        b.Egal("énervé : deux coups sur le volant", g.Coups - coups, vu.Contains("s'énerve") ? 4 : 2);
        await b.Attendre(0.6f);
        b.Vrai("mains revenues au volant", Equals(c.Mains[1].Cible, MainsVolant.Cercle) && Equals(c.Mains[0].Cible, MainsVolant.Cercle));
        EssaisVoiture.Ranger(b, h);
    }

    [Essai("Chocs", 175)]
    public static async Awaitable PortiereTordue(Banc b)
    {
        var (h, c, r, v) = await AuVolant(b, new Vector3(-60f, 0.05f, -60f));
        var g = b.Joueur.GetComponent<GestesHabitacle>(); var p = Portiere.De(h, -1);
        int recu = 0; ChocsVehicule.Degats degats = default;
        v.DegatsVoiture += d => { recu++; degats = d; };
        p.Tordre(5f);
        b.Vrai("tordue, elle bâille", p.Tordue && p.Angle > 0.5f, p.Angle);
        await EssaisVoiture.Lancer(b, h, 45f);
        b.Appuyer(Key.W, Key.D);
        float ouverte = 0f; bool tient = false;
        for (int i = 0; i < 240; i++)
        {
            await b.FinImage();
            ouverte = Mathf.Max(ouverte, p.Angle);
            if (g.EnCours(0) == "retenir la portière" && g.Touche(0)) { tient = true; if (p.Angle < 1.5f) break; }
        }
        b.Vrai("en virage à droite, elle s'ouvre, mais il la rattrape vite (degrés)", ouverte is > 1.8f and < 32f, ouverte);
        b.Vrai("il l'attrape de la main gauche et la ramène", tient && p.Angle < 3f, p.Angle);
        b.ToutRelacher();
        await b.Attendre(2f);
        b.Appuyer(Key.Space); await b.Jusqua(() => h.Conduite.VitesseKmh < 0.5f, 6f); b.ToutRelacher();
        await b.Attendre(1f);
        // Coincée : deux coups d'épaule
        p.Remettre(); p.Tordre(7f);
        b.Egal("choc plus fort : coincée", p.CoupsDEpaule, 2);
        await b.Taper(Key.E);
        float t0 = Time.time;
        await b.Attendre(0.8f);
        b.Note($"main gauche {c.Mains[0].Cible}, geste {g.EnCours(0)} / {g.EnCours(1)}, {b.Joueur.GetComponent<EntreeSortie>().EnCours}, {h.Conduite.VitesseKmh:0.0} km/h");
        await b.Jusqua(() => p.CoupsDEpaule == 0, 4f);
        b.Vrai("deux coups d'épaule la débloquent", p.CoupsDEpaule == 0 && Time.time - t0 > 0.6f, Time.time - t0);
        await b.Jusqua(() => !c.Assis, 5f);
        b.Vrai("puis il sort", !c.Assis);
        v.Simuler(new Vector3(0f, 0f, -5f), Avant);
        await b.Attendre(0.5f);
        b.Vrai("l'événement DegatsVoiture est envoyé", recu == 1 && Mathf.Abs(degats.force - 5f) < 0.01f, $"{recu} fois, {degats.force:0.0}");
        EssaisVoiture.Ranger(b, h);
    }

    private static float debutDuChoc;

    [Essai("Chocs", 176)]
    public static async Awaitable Passants(Banc b)
    {
        var modele = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Characters/Pedestrian.prefab");
        foreach (float kmh in new[] { 8f, 20f, 45f })
        {
            var (h, c, r, v) = await AuVolant(b);
            var o = Object.Instantiate(modele, h.transform.TransformPoint(0.2f, 0f, kmh < 10f ? 3.3f : 6f), h.transform.rotation * Quaternion.Euler(0f, 180f, 0f));
            var p = o.GetComponent<PedestrianAI>();
            await b.Image(5);
            int recu = 0;
            void Vu(PedestrianAI q, EnterableVehicle e, float k) { if (q == p) recu++; }
            PedestrianAI.Percute += Vu;
            string perdu = "";
            p.GetComponent<Sante>().SanteChangee += (avant, apres, _) => { if (apres < avant - 0.5f) perdu += $" -{avant - apres:0} à {Time.time - debutDuChoc:0.0} s ({(h.Conduite.Corps.linearVelocity.magnitude * 3.6f):0} km/h)"; };
            debutDuChoc = Time.time;
            float plusVite = 0f, plusHaut = 0f, hauteur = h.transform.position.y;
            float t0 = Time.time, manque = 1f, crispe = 0f, freine = kmh / 3.6f; bool mains = false, tombe = false; int appuye = 0; string trace = "";
            while (Time.time - t0 < 5f)
            {
                if (recu == 0) h.Conduite.Corps.linearVelocity = h.transform.forward * (kmh / 3.6f);
                else if (kmh < 10f) h.Conduite.Corps.linearVelocity = h.transform.forward * (freine = Mathf.MoveTowards(freine, 0f, 5f * Time.deltaTime));
                await b.FinImage();
                crispe = Mathf.Max(crispe, r.Crispe);
                plusVite = Mathf.Max(plusVite, h.Conduite.Corps.linearVelocity.magnitude * 3.6f);
                plusHaut = Mathf.Max(plusHaut, h.transform.position.y - hauteur);
                if (p.TryGetComponent(out MainsSurLeCapot m) && m.EnCours) { mains = true; if (m.Appuye) { appuye++; manque = Mathf.Min(manque, m.Manque); trace += $"{m.Manque * 100f:0} "; } }
                tombe |= p.CurrentState is PedestrianAI.State.Ragdoll or PedestrianAI.State.GettingUp or PedestrianAI.State.Dead;
                if (recu > 0 && kmh < 10f && Time.time - t0 > 3.5f) break;
            }
            PedestrianAI.Percute -= Vu;
            b.Vrai($"{kmh:0} km/h : touché", recu > 0);
            if (kmh < 10f) b.Vrai("au pas : mains sur le capot, il ne tombe pas (cm)", mains && appuye > 5 && manque < 0.05f && !tombe, $"{appuye} images : {trace}");
            else b.Vrai($"{kmh:0} km/h : il tombe", tombe, $"{p.CurrentState}");
            b.Vrai("le conducteur sursaute", crispe > 0.5f, crispe);
            b.Note($"{kmh:0} km/h : points perdus{perdu}");
            b.Vrai("la voiture ne saute pas en roulant sur lui", plusVite < kmh + 12f && plusHaut < 0.6f, $"{plusVite:0} km/h, {plusHaut:0.00} m");
            Object.Destroy(o);
            EssaisVoiture.Ranger(b, h);
            await b.Image(3);
        }
    }

    [Essai("PhotosPassant", 524)]
    public static async Awaitable PhotosDuPassant(Banc b)
    {
        for (int fois = 0; fois < 3; fois++) // de face, de côté, de dos
        {
            var h = await EssaisPhotosVoiture.AuVolant(b);
            var o = Object.Instantiate(UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Characters/Pedestrian.prefab"), h.transform.TransformPoint(0.2f, 0f, 3.3f), h.transform.rotation * Quaternion.Euler(0f, 180f + 90f * fois, 0f));
            await b.Image(5);
            b.OuvrirPlanche(420, 360, 5, 2);
            float v = 2.2f;
            MainsSurLeCapot m = null;
            for (float t0 = Time.time; m == null && Time.time - t0 < 3f;) { h.Conduite.Corps.linearVelocity = h.transform.forward * v; await b.FinImage(); o.TryGetComponent(out m); }
            for (int i = 0; i < 10; i++)
            {
                for (float t0 = Time.time; Time.time - t0 < (i < 6 ? 0.09f : 0.35f);) { h.Conduite.Corps.linearVelocity = h.transform.forward * (v = Mathf.MoveTowards(v, 0f, 5f * Time.deltaTime)); await b.FinImage(); }
                b.PhotoMonde(h.transform.TransformPoint(i % 2 == 0 ? 2.8f : 1.6f, i % 2 == 0 ? 1.0f : 1.7f, i % 2 == 0 ? 2.35f : 3.8f), h.transform.TransformPoint(0.1f, 0.95f, 2.4f), 42f);
            }
            b.FermerPlanche("choc_passant" + fois);
            Object.Destroy(o);
            EssaisVoiture.Ranger(b, h);
        }
    }

    [Essai("PhotosChocs", 521)]
    public static async Awaitable Photos(Banc b)
    {
        foreach (var (nom, elan, attache) in new[] { ("face8", new Vector3(0f, 0f, -7.5f), false), ("face11", new Vector3(0f, 0f, -11f), false), ("face13_ceinture", new Vector3(0f, 0f, -13f), true), ("gauche9", new Vector3(9f, 0f, 0f), false), ("arriere9", new Vector3(0f, 0f, 9f), false) })
        {
            var h = await EssaisPhotosVoiture.AuVolant(b);
            b.Sante.RemettreANeuf();
            Ceinture(b, attache);
            await b.Attendre(0.3f);
            b.OuvrirPlanche(420, 420, 2, 1); EssaisPhotosVoiture.Cabine(b, h, 0); await b.FinImage(); EssaisPhotosVoiture.Cabine(b, h, 0); b.FermerPlanche("choc_avant"); // les peaux sont à jour avant le film
            h.GetComponent<ChocsVehicule>().Simuler(elan, new Vector3(-elan.x * 0.1f, 0.6f, -elan.z * 0.2f));
            await EssaisPhotosVoiture.Film(b, h, "choc_" + nom, 18, 0.08f, 0);
            EssaisVoiture.Ranger(b, h);
        }
        {
            var h = await EssaisPhotosVoiture.AuVolant(b);
            var g = b.Joueur.GetComponent<GestesHabitacle>();
            g.ToucherLeFront(); await EssaisPhotosVoiture.Film(b, h, "choc_front", 8, 0.14f, 0, 4);
            await b.Attendre(0.8f);
            g.SEnerver(); await EssaisPhotosVoiture.Film(b, h, "choc_enerve", 8, 0.09f, 0, 4);
            await b.Attendre(0.8f);
            g.ProtegerLesYeux(); await EssaisPhotosVoiture.Film(b, h, "choc_yeux", 6, 0.12f, 0, 3);
            EssaisVoiture.Ranger(b, h);
        }
        {
            var h = await EssaisPhotosVoiture.AuVolant(b);
            b.Sante.RemettreANeuf();
            Contre(h, 14.5f, 5f);
            await b.Jusqua(() => b.Joueur.GetComponent<ReactionChocs>().Ejecte, 3f);
            b.OuvrirPlanche(420, 300, 4, 3);
            Vector3 ou = h.transform.position, d = h.transform.right, a = h.transform.forward;
            for (int i = 0; i < 12; i++) { await b.FinImage(); b.PhotoMonde(ou + d * 6f + a * 1.5f + Vector3.up * 1.6f, ou + a * 1.2f + Vector3.up * 0.8f, 45f); await b.Attendre(i < 6 ? 0.03f : 0.15f); }
            b.FermerPlanche("choc_ejecte");
            EssaisVoiture.Ranger(b, h);
        }
    }
}
