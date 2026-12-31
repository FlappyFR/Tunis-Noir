using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>DEPLACEMENT.md, étape 8 : sauter, tomber, le saut agressif.</summary>
public static class EssaisSaut
{
    private const string G = "Saut", A = "SautAgressif";

    internal static Vector3 Bord(int plateforme, float recul) => new Vector3(100f + plateforme * 8f, new[] { 0.8f, 2f, 4f, 4.9f, 5.5f }[plateforme] + 0.02f, 7f - recul);

    // Un saut complet : renvoie la distance en l'air, la hauteur et la durée
    private static async Awaitable<(float distance, float hauteur, float duree)> Sauter(Banc b, bool filme = false, string nom = "")
    {
        float sol = b.Pos.y;
        b.Appuyer(Key.Space); await b.Image(2); b.Relacher(Key.Space);
        await b.Jusqua(() => !b.Moteur.AuSol, 0.5f);
        Vector3 depart = b.Pos; float debut = Time.time, haut = depart.y;
        depart.y = sol;
        while (!b.Moteur.AuSol && Time.time - debut < 3f) { haut = Mathf.Max(haut, b.Pos.y); await b.Image(); }
        return (Vector3.ProjectOnPlane(b.Pos - depart, Vector3.up).magnitude, haut - depart.y, Time.time - debut);
    }

    [Essai(G, 80)]
    public static async Awaitable Mesures(Banc b)
    {
        await b.Placer(Vector3.zero);
        float t0 = Time.time;
        b.Appuyer(Key.Space); float flexion = await b.Jusqua(() => !b.Moteur.AuSol, 0.5f); b.Relacher(Key.Space);
        b.Egal("flexion avant de décoller", flexion, 0.08f, 0.035f);
        await b.Jusqua(() => b.Moteur.AuSol, 2f);
        await b.Placer(Vector3.zero);
        var (d, h, t) = await Sauter(b);
        b.Egal("hauteur sur place", h, 0.6f, 0.03f);
        b.Egal("temps en l'air", t, 0.586f, 0.03f);
        b.Vrai("pas de déplacement sur place", d < 0.02f);
        foreach (var (nom, touche, attendu) in new[] { ("marche", Key.LeftAlt, 0.82f), ("trot", Key.None, 2.34f), ("sprint", Key.LeftShift, 3.81f) })
        {
            await b.Placer(Vector3.zero);
            if (touche == Key.LeftAlt) await b.Taper(Key.LeftAlt);
            b.Appuyer(Key.W); if (touche == Key.LeftShift) b.Appuyer(touche);
            await b.Attendre(1.2f);
            float souffle = b.Souffle.Valeur;
            (d, h, t) = await Sauter(b);
            b.Egal("distance, " + nom, d, attendu, attendu * 0.05f);
            if (touche == Key.LeftShift) b.Vrai("la course continue après la réception", b.Moteur.VitesseSol > b.Moteur.VitesseCible - 0.1f && b.Moteur.VitesseCible > 6f, $"{b.Moteur.VitesseSol:0.0} m/s");
            if (touche == Key.LeftAlt) { b.ToutRelacher(); await b.Taper(Key.LeftAlt); }
        }
        // Souffle
        await b.Placer(Vector3.zero);
        await Sauter(b);
        b.Egal("un saut coûte 6 de souffle", b.Souffle.Valeur, 94f, 0.5f);
    }

    [Essai(G, 81)]
    public static async Awaitable Tolerances(Banc b)
    {
        // Demandé 0,1 s avant de toucher le sol
        await b.Placer(Vector3.zero);
        await b.Taper(Key.Space);
        await b.Jusqua(() => !b.Moteur.AuSol, 0.5f);
        await b.Attendre(0.49f);
        await b.Taper(Key.Space);
        await b.Jusqua(() => b.Moteur.AuSol, 0.5f); await b.Attendre(0.15f);
        b.Vrai("demandé 0,1 s avant le sol : il ressaute", !b.Moteur.AuSol);
        await b.Placer(Vector3.zero);
        await b.Taper(Key.Space);
        await b.Attendre(0.4f); await b.Taper(Key.Space); // trop tôt
        await b.Jusqua(() => b.Moteur.AuSol, 0.8f); await b.Attendre(0.2f);
        b.Vrai("demandé 0,25 s avant : oublié", b.Moteur.AuSol);
        // Juste après avoir quitté un bord
        foreach (var (retard, accepte) in new[] { (0.08f, true), (0.2f, false) })
        {
            await b.Placer(Bord(1, 5f));
            b.Appuyer(Key.W);
            await b.Jusqua(() => !b.Moteur.AuSol, 4f);
            await b.Attendre(retard);
            float y = b.Pos.y; await b.Taper(Key.Space);
            b.Vrai($"saut {retard:0.00} s après avoir quitté le bord : {(accepte ? "accepté" : "refusé")}", b.Moteur.VitesseVerticale > 1f == accepte, $"{b.Moteur.VitesseVerticale:0.0} m/s");
            b.ToutRelacher();
            await b.Attendre(1f);
        }
        // Contrôle en l'air : un peu, pas un demi-tour
        await b.Placer(Vector3.zero);
        b.Appuyer(Key.W, Key.LeftShift); await b.Attendre(1.2f);
        b.Appuyer(Key.Space); await b.Jusqua(() => !b.Moteur.AuSol, 0.5f); b.Relacher(Key.Space, Key.W); b.Appuyer(Key.D);
        float x = b.Pos.x; await b.Jusqua(() => b.Moteur.AuSol, 1f);
        b.Vrai("en l'air, il corrige un peu sur le côté", b.Pos.x - x > 0.2f && b.Pos.x - x < 1f, $"{b.Pos.x - x:0.00} m");
        b.ToutRelacher();
    }

    [Essai(G, 82)]
    public static async Awaitable Accroupissement(Banc b)
    {
        await b.Placer(Vector3.zero);
        await b.Taper(Key.C); await b.Attendre(0.4f);
        await b.Taper(Key.Space);
        bool vole = false; for (int i = 0; i < 30; i++) { await b.Image(); vole |= !b.Moteur.AuSol; }
        b.Vrai("sauter en étant accroupi : il se redresse, sans sauter", !vole && !b.Moteur.EstAccroupi);
        await b.Taper(Key.Space); await b.Jusqua(() => !b.Moteur.AuSol, 0.4f); await b.Attendre(0.1f);
        await b.Taper(Key.C); await b.Jusqua(() => b.Moteur.AuSol, 1f); await b.Attendre(0.2f);
        b.Vrai("s'accroupir en l'air : il atterrit accroupi", b.Moteur.EstAccroupi && b.Moteur.Hauteur < 1.2f);
        await b.Taper(Key.C);
    }

    [Essai(G, 83)]
    public static async Awaitable AvecUneArme(Banc b)
    {
        await b.Armer();
        b.Arme.Etat.balles = 3;
        await b.Taper(Key.R); await b.Attendre(0.3f);
        bool rechargeait = b.Arme.EnRecharge;
        await b.Taper(Key.Space); await b.Attendre(0.12f);
        b.Vrai("sauter pendant une recharge : le saut part, la recharge est annulée", rechargeait && !b.Arme.EnRecharge && !b.Moteur.AuSol, $"rechargeait={rechargeait}");
        await b.Jusqua(() => b.Moteur.AuSol, 1f); await b.Attendre(0.4f);
        b.Vrai("aucune balle perdue", b.Arme.Etat.balles == 3);
        b.ClicDroit(true); await b.Attendre(0.6f);
        b.Vrai("après le saut, il peut viser", b.Posture.Actuelle == Posture.EnVisee);
        b.ToutRelacher();
    }

    // Après une roulade, sans toucher à rien : il avance encore de deux pas en ralentissant, puis s'arrête
    private static async Awaitable Elan(Banc b, string nom, float minimum)
    {
        var agressif = b.Joueur.GetComponent<SautAgressif>();
        await b.Jusqua(() => !agressif.EnRoulade, 2f);
        Vector3 depart = b.Pos;
        float v = b.Moteur.VitesseSol, t0 = Time.time, saccade = 0f, avant = v;
        await b.Jusqua(() => { if (b.Moteur.SurSaLancee) saccade = Mathf.Max(saccade, (avant - b.Moteur.VitesseSol) / Mathf.Max(Time.deltaTime, 0.001f)); avant = b.Moteur.VitesseSol; return b.Moteur.VitesseSol < 0.02f; }, 3f);
        float d = Vector3.Distance(depart, b.Pos);
        b.Vrai(nom + " : il garde son élan, puis s'arrête", d > minimum && d < 3f && b.Moteur.VitesseSol < 0.02f, $"{d:0.00} m en {Time.time - t0:0.00} s, sorti à {v:0.0} m/s, freinage {saccade:0.0} m/s²");
    }

    [Essai(G, 84)]
    public static async Awaitable Chutes(Banc b)
    {
        foreach (var (plateforme, sprint, attendu, nom) in new[] { (1, false, 0f, "2 m"), (2, false, 6f, "4 m, sans élan (roulade)"), (2, true, 6f, "4 m, en sprint (roulade)") })
        {
            await b.Placer(Bord(plateforme, sprint ? 9f : 1.2f));
            float vie = b.Sante.PointsDeVie;
            var agressif = b.Joueur.GetComponent<SautAgressif>();
            b.Appuyer(Key.W); if (sprint) b.Appuyer(Key.LeftShift);
            await b.Jusqua(() => !b.Moteur.AuSol, 3f);
            if (!sprint) b.Relacher(Key.W);
            bool avantLeSol = false;
            await b.Jusqua(() => { if (!b.Moteur.AuSol) avantLeSol |= b.Joueur.GetComponent<AnimationCorps>().GesteEnCours == Geste.Roulade; return b.Moteur.AuSol; }, 2f);
            b.Vrai(nom + " : la roulade ne commence pas en l'air", !avantLeSol);
            await b.Image(2);
            bool roule = agressif.EnRoulade;
            b.Egal("dégâts d'une chute de " + nom, vie - b.Sante.PointsDeVie, attendu, 0.4f);
            b.Egal("roulade automatique, " + nom, roule, plateforme == 2);
            if (plateforme == 2 && !sprint) await Elan(b, "chute sans élan", 0.7f);
            if (sprint) { await b.Attendre(1.1f); b.Vrai("il reprend sa course", b.Moteur.VitesseSol > 5.5f && !agressif.EnRoulade, $"{b.Moteur.VitesseSol:0.0} m/s"); }
            b.ToutRelacher();
        }
        // Roulade de reprise, puis plus aucune touche
        await b.Placer(new Vector3(-40f, 0f, 0f));
        b.Appuyer(Key.W); b.Appuyer(Key.LeftShift); await b.Attendre(1f);
        await b.Taper(Key.Space); await b.Attendre(0.08f); await b.Taper(Key.Space);
        await b.Jusqua(() => b.Joueur.GetComponent<SautAgressif>().EnRoulade, 2f);
        b.ToutRelacher();
        await Elan(b, "roulade en course", 1.5f);
        // Pas la place de rouler : sur ses pieds, une main au sol
        var mur = GameObject.CreatePrimitive(PrimitiveType.Cube);
        mur.transform.position = Bord(2, -2.8f);
        mur.transform.localScale = new Vector3(5f, 12f, 0.4f); // trop haut pour qu'il s'y rattrape
        Physics.SyncTransforms();
        await b.Placer(Bord(2, 0.6f)); b.Appuyer(Key.W); await b.Jusqua(() => !b.Moteur.AuSol, 2f); b.Relacher(Key.W);
        await b.Jusqua(() => b.Moteur.AuSol, 2f); await b.Attendre(0.5f); await b.FinImage();
        var main = b.Joueur.GetComponent<MainsIK>().Mains[1];
        var os = b.Joueur.GetComponent<Squelette>().Bras[1];
        b.Vrai("réception lourde : la main droite est posée au sol", main.Poids > 0.95f && main.Manque < 0.03f && os.pointe.position.y - b.Pos.y < 0.08f, $"poids {main.Poids:0.00}, manque {main.Manque * 100f:0.0} cm, doigts à {(os.pointe.position.y - b.Pos.y) * 100f:0.0} cm");
        await b.Attendre(1.2f);
        Object.Destroy(mur);
        b.Vrai("puis il se relève", b.Etats.Corps == null);
        // Plus de 5 m
        await b.Placer(Bord(4, 0.6f)); b.Appuyer(Key.W); await b.Jusqua(() => !b.Moteur.AuSol, 2f); b.ToutRelacher();
        float v = b.Sante.PointsDeVie;
        var mou = b.Joueur.GetComponent<PlayerRagdoll>();
        await b.Jusqua(() => mou.IsDown, 2f); await b.Image(2);
        b.Vrai("5,5 m : le corps s'effondre", mou.IsDown);
        b.Egal("dégâts complets", v - b.Sante.PointsDeVie, 75f, 1.5f);
        await b.Jusqua(() => !mou.IsDown && b.Joueur.enabled, 12f);
        b.Vrai("il se relève", !mou.IsDown && b.Joueur.enabled);
    }

    [Essai(G, 85)]
    public static async Awaitable SansGlisser(Banc b)
    {
        await b.Placer(Vector3.zero);
        var q = b.Joueur.GetComponent<Squelette>();
        await Sauter(b); await b.Attendre(0.1f); await b.FinImage();
        var p = b.Joueur.GetComponent<PiedsIK>();
        var place = new Vector3[2]; var depuis = new int[2]; float pire = 0f, bas = 1f;
        for (int i = 0; i < 60; i++)
        {
            await b.FinImage();
            for (int c = 0; c < 2; c++)
            {
                Vector3 x = q.Jambes[c].pointe.position;
                bas = Mathf.Min(bas, x.y);
                depuis[c] = p.Pieds[c].pose ? depuis[c] + 1 : 0;
                if (depuis[c] == 4) place[c] = x; // posé pour de bon
                if (depuis[c] > 4) pire = Mathf.Max(pire, Vector3.ProjectOnPlane(x - place[c], Vector3.up).magnitude);
            }
        }
        b.Vrai("réception sur place : un pied posé ne glisse pas", pire < 0.025f, $"{pire * 100f:0.0} cm");
        b.Vrai("les pieds ne s'enfoncent pas dans le sol", bas > -0.01f, $"{bas * 100f:0.0} cm");
    }

    // ------------------------------------------------------------------
    // Saut agressif
    // ------------------------------------------------------------------

    private static async Awaitable Double(Banc b, float ecart)
    {
        b.Appuyer(Key.Space); await b.Image(2); b.Relacher(Key.Space);
        await b.Attendre(ecart - 2f / 60f);
        b.Appuyer(Key.Space); await b.Image(2); b.Relacher(Key.Space);
    }

    private static async Awaitable Lancer(Banc b, Vector3 depart, float elan = 1.2f, float yaw = 0f)
    {
        await b.Placer(depart, yaw);
        b.Appuyer(Key.W, Key.LeftShift);
        await b.Attendre(elan);
    }

    [Essai(A, 86)]
    public static async Awaitable Agressif(Banc b)
    {
        var s = b.Joueur.GetComponent<SautAgressif>();
        foreach (float ecart in new[] { 0.05f, 0.12f, 0.28f })
        {
            await Lancer(b, Vector3.zero);
            float souffle = b.Souffle.Valeur;
            Vector3 depart = b.Pos;
            _ = Double(b, ecart);
            await b.Jusqua(() => !b.Moteur.AuSol, 0.5f); depart = b.Pos;
            bool agressif = false; float vmax = 0f;
            while (!b.Moteur.AuSol) { agressif |= s.EnVol; vmax = Mathf.Max(vmax, b.Moteur.VitesseSol); await b.Image(); }
            float enLair = Vector3.ProjectOnPlane(b.Pos - depart, Vector3.up).magnitude;
            b.Vrai($"deux appuis en {ecart:0.00} s : saut agressif, 4 m en l'air, 7 m/s", agressif && Mathf.Abs(enLair - 4f) < 0.25f && Mathf.Abs(vmax - 7f) < 0.05f, $"{enLair:0.00} m, {vmax:0.0} m/s");
            float debut = Time.time;
            await b.Jusqua(() => !s.EnRoulade, 2f);
            b.Vrai("roulade de 3,2 m en 0,55 s", Mathf.Abs(s.DistanceRoulee - 3.2f) < 0.12f && Mathf.Abs(Time.time - debut - 0.55f) < 0.05f, $"{s.DistanceRoulee:0.00} m en {Time.time - debut:0.00} s");
            b.Vrai("reprise à 5,5 m/s ou plus", b.Moteur.VitesseSol >= 5.45f, $"{b.Moteur.VitesseSol:0.00} m/s");
            await b.Attendre(0.13f);
            b.Vrai("sprint retrouvé en 0,1 s", b.Moteur.VitesseSol > b.Moteur.VitesseCible - 0.1f && b.Joueur.IsSprinting, $"{b.Moteur.VitesseSol:0.00} m/s");
            b.ToutRelacher();
        }
        // Coût en souffle, sans compter la course
        await Lancer(b, Vector3.zero);
        float avant = b.Souffle.Valeur; b.Souffle.Multiplicateur = 1f;
        await Double(b, 0.12f); await b.Image(2);
        b.Egal("coûte 18 de souffle en tout", avant - b.Souffle.Valeur, 18f, 2f);
        b.ToutRelacher();

        // Refus
        await Lancer(b, Vector3.zero);
        await Double(b, 0.35f); bool parti = false; for (int i = 0; i < 40; i++) { await b.Image(); parti |= s.EnVol; }
        b.Vrai("deux appuis en 0,35 s : saut normal", !parti);
        b.ToutRelacher();
        await b.Placer(Vector3.zero); b.Appuyer(Key.W); await b.Attendre(1f);
        await Double(b, 0.12f); parti = false; for (int i = 0; i < 40; i++) { await b.Image(); parti |= s.EnVol; }
        b.Vrai("au trot : saut normal", !parti);
        b.ToutRelacher();
        await Lancer(b, Vector3.zero); b.Souffle.Remettre(15f);
        await Double(b, 0.12f); parti = false; for (int i = 0; i < 40; i++) { await b.Image(); parti |= s.EnVol; }
        b.Vrai("souffle sous 20 : saut normal", !parti);
        b.ToutRelacher();
    }

    [Essai(A, 87)]
    public static async Awaitable Direction(Banc b)
    {
        var s = b.Joueur.GetComponent<SautAgressif>();
        await Lancer(b, Vector3.zero);
        await Double(b, 0.1f);
        b.Relacher(Key.W); b.Appuyer(Key.D); // tout à droite
        await b.Jusqua(() => s.EnRoulade, 1f);
        b.Vrai("en vol, 15° de correction au plus", Mathf.Abs(b.Yaw - 15f) < 2f, $"{b.Yaw:0}°");
        await b.Jusqua(() => !s.EnRoulade, 1f);
        b.Vrai("à la sortie, 30° de plus au maximum", b.Yaw > 38f && b.Yaw < 47f, $"{b.Yaw:0}°");
        b.ToutRelacher();
    }

    [Essai(A, 88)]
    public static async Awaitable Obstacles(Banc b)
    {
        var s = b.Joueur.GetComponent<SautAgressif>();
        var mains = b.Joueur.GetComponent<MainsIK>();
        // Muret juste après la réception (il est à x = 90, z = 19,75)
        await Lancer(b, new Vector3(90f, 0f, 7.2f), 1.1f);
        await b.Jusqua(() => b.Pos.z > 15.0f, 2f);
        _ = Double(b, 0.1f);
        await b.Jusqua(() => b.Etats.Nom == "Appui sur l'obstacle", 1.5f);
        b.Vrai("obstacle bas : il s'arrête en appui dessus", b.Etats.Nom == "Appui sur l'obstacle", b.Etats.Nom);
        await b.Attendre(0.35f); await b.FinImage();
        b.Vrai("les deux mains sont posées sur le muret", mains.Mains[0].Poids > 0.95f && mains.Mains[1].Poids > 0.95f && mains.Mains[0].Manque < 0.05f && mains.Mains[1].Manque < 0.05f, $"manque {mains.Mains[0].Manque * 100f:0} et {mains.Mains[1].Manque * 100f:0} cm");
        await b.Film("agressif_muret", 1, 0f, 60f, 4f, 1, 440);
        b.Vrai("il ne traverse pas", b.Pos.z < 19.5f, $"{b.Pos.z:0.00}");
        b.ToutRelacher();
        // Mur haut
        await Lancer(b, new Vector3(82f, 0f, 7.2f), 1.1f);
        await b.Jusqua(() => b.Pos.z > 15.5f, 2f);
        _ = Double(b, 0.1f);
        float t = await b.Jusqua(() => b.Etats.Nom == "Trébuchement", 1.5f);
        b.Vrai("mur : percuté, il trébuche", t >= 0f);
        await b.Attendre(0.12f); await b.Film("agressif_mur", 4, 0.12f, 70f, 4f, 4, 300);
        await b.Attendre(0.3f);
        b.Vrai("il reprend la main en 0,5 s", b.Etats.Nom != "Trébuchement");
        b.ToutRelacher();
        // Pas assez de place : muret à 2,5 m de la réception
        await Lancer(b, new Vector3(90f, 0f, 5.2f), 1.1f);
        await b.Jusqua(() => b.Pos.z > 12.6f, 2f);
        _ = Double(b, 0.1f);
        bool roule = false; for (int i = 0; i < 70; i++) { await b.Image(); roule |= s.EnRoulade; }
        b.Vrai("pas assez de place : réception sur les pieds, sans roulade", !roule);
        b.ToutRelacher();
    }

    [Essai(A, 89)]
    public static async Awaitable SurPenteEtArme(Banc b)
    {
        var s = b.Joueur.GetComponent<SautAgressif>();
        // Roulade dans une pente de 15 degrés
        await Lancer(b, new Vector3(144f, 24f * Mathf.Sin(15f * Mathf.Deg2Rad) + 0.02f, -9f), 1.1f);
        await Double(b, 0.1f);
        await b.Jusqua(() => s.EnRoulade, 1.5f);
        b.Vrai("roulade dans la pente", s.EnRoulade);
        await b.Film("agressif_pente", 6, 0.08f, 90f, 4f, 6, 300, 0.5f);
        b.ToutRelacher();
        // Arme : tir demandé pendant la roulade
        await b.Armer();
        b.Appuyer(Key.W, Key.LeftShift); await b.Attendre(1.3f);
        int balles = b.Arme.Etat.balles;
        await Double(b, 0.1f);
        await b.Jusqua(() => s.EnRoulade, 1.5f); await b.Attendre(0.3f);
        b.Vrai("pendant la roulade, l'arme est au repos", !b.Etats.HautLibre && b.Posture.Actuelle == Posture.AuRepos);
        b.Relacher(Key.LeftShift, Key.W);
        await b.Jusqua(() => !s.EnRoulade, 1f);
        b.ClicGauche(true); await b.Image(2); b.ClicGauche(false);
        await b.Attendre(0.05f);
        b.Vrai("aucun tir avant 0,15 s", b.Arme.Etat.balles == balles);
        await b.Attendre(0.5f);
        b.Vrai("le tir demandé part ensuite", b.Arme.Etat.balles == balles - 1, $"{balles - b.Arme.Etat.balles} tir");
        b.ToutRelacher();
    }
}
