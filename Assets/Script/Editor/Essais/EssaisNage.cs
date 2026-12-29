using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Patauger, nager, plonger, apnée (docs/DEPLACEMENT.md, partie 5), dans le bassin d'essai.</summary>
public static class EssaisNage
{
    private const string G = "Nage";
    public static readonly Vector3 Bassin = new Vector3(-40f, 0f, -130f);
    public const float Eau = 4f, Bord = 4.3f;
    private static T Le<T>(Banc b) where T : Component => b.Joueur.GetComponent<T>();
    public static Vector3 Point(float x, float y, float z) => Bassin + new Vector3(x, y, z);
    /// <summary>Sur la pente, là où l'eau a cette profondeur.</summary>
    public static Vector3 Pente(float profondeur, float x = 5f) => Point(x, Eau - profondeur + 0.02f, profondeur * 10f / 1.3f);

    /// <summary>Dans le grand bain, en surface, immobile.</summary>
    public static async Awaitable<Nage> EnSurface(Banc b, float x = 5f, float z = 14f, float yaw = 0f)
    {
        var n = Le<Nage>(b);
        Le<Apnee>(b).Remettre();
        await b.Placer(Point(x, Eau - 1.45f, z), yaw);
        await b.Jusqua(() => n.Phase == PhaseNage.Surface, 4f);
        await b.Attendre(0.5f);
        return n;
    }

    /// <summary>Sous l'eau, le bassin à cette hauteur au-dessus du fond.</summary>
    public static async Awaitable<Nage> Dessous(Banc b, float x, float bassin, float z, float yaw = 0f)
    {
        var n = await EnSurface(b, x, z, yaw);
        n.Plonger();
        await b.Jusqua(() => n.Phase == PhaseNage.Dessous, 3f);
        b.Vue.Orienter(yaw, 10f);
        // Le temps de se redresser après le plongeon, il est tenu à sa place
        for (int i = 0; i < 90; i++)
        {
            b.Joueur.transform.SetPositionAndRotation(Point(x, bassin - Nage.HauteurDuBassin, z), Quaternion.Euler(0f, yaw, 0f));
            Physics.SyncTransforms();
            await b.Image();
        }
        return n;
    }

    [Essai(G, 350)]
    public static async Awaitable Patauger(Banc b)
    {
        var n = Le<Nage>(b);
        foreach (var (p, attendu) in new[] { (0.5f, 0.75f), (1f, 0.5f) })
        {
            await b.Placer(Pente(p, 1.5f), 90f);
            b.Vue.Orienter(90f, 10f);
            b.Appuyer(Key.W);
            await b.Attendre(1.2f);
            b.Egal($"eau de {p} m : vitesse × {attendu}", b.Moteur.VitesseSol / b.Moteur.Reglages.trot.vitesse, attendu, 0.04f);
            b.Appuyer(Key.LeftShift);
            await b.Attendre(0.8f);
            b.Vrai($"eau de {p} m : le sprint est {(p > 0.5f ? "impossible" : "encore possible")}", b.Moteur.Allure == Allure.Sprint == p <= 0.5f, b.Moteur.Allure.ToString());
            b.ToutRelacher();
            await b.Attendre(1f);
        }
        // Le saut est deux fois moins haut au-delà de 0,5 m
        float[] h = new float[2];
        for (int i = 0; i < 2; i++)
        {
            await b.Placer(i == 0 ? Point(5f, Eau + 0.02f, -3f) : Pente(0.8f));
            float y0 = b.Pos.y, max = 0f;
            await b.Taper(Key.Space);
            await b.Jusqua(() => { max = Mathf.Max(max, b.Pos.y - y0); return false; }, 0.9f);
            h[i] = max;
        }
        b.Egal("dans 0,8 m d'eau : saut deux fois moins haut", h[1] / Mathf.Max(0.01f, h[0]), 0.5f, 0.07f);
        // Les bras au-dessus de l'eau
        await b.Placer(Pente(1.1f, 1.5f), 90f);
        b.Vue.Orienter(90f, 10f);
        b.Appuyer(Key.W);
        await b.Attendre(1.6f);
        await b.FinImage();
        var s = Le<Squelette>(b);
        b.Vrai("de l'eau au-dessus de la taille : les deux mains restent hors de l'eau", s.Bras[0].bas.position.y > Eau && s.Bras[1].bas.position.y > Eau, $"{s.Bras[0].bas.position.y - Eau:0.00} et {s.Bras[1].bas.position.y - Eau:0.00} m");
        b.Vrai("il a toujours pied", !n.EnCours && b.Moteur.AuSol);
        float fond = 0f;
        for (int c = 0; c < 2; c++) fond = Mathf.Max(fond, Eau - n.Fond - s.Jambes[c].bas.position.y);
        b.Vrai("ses pieds sont posés sur le vrai fond", fond < 0.02f, $"{fond * 100f:0.0} cm");
        b.ToutRelacher();
    }

    [Essai(G, 351)]
    public static async Awaitable PerdrePied(Banc b)
    {
        var n = Le<Nage>(b);
        await b.Placer(Pente(1f), 0f);
        b.Vue.Orienter(0f, 10f);
        b.Appuyer(Key.W);
        int changements = 0;
        bool avant = false;
        float zNage = -1f;
        await b.Jusqua(() => { if (n.EnCours != avant) { changements++; avant = n.EnCours; if (n.EnCours) zNage = b.Pos.z - Bassin.z; } return n.EnCours && b.Pos.z > Bassin.z + 13f; }, 12f);
        b.Vrai("il marche puis il nage, sans hésiter", changements == 1 && n.EnCours, $"{changements} changements, nage à partir de {zNage:0.0} m");
        b.ToutRelacher();
        await b.Attendre(2.5f);
        b.Egal("immobile : le menton hors de l'eau, les pieds à 1,45 m", Eau - b.Pos.y, 1.45f, 0.04f);
        var s = Le<Squelette>(b);
        await b.FinImage();
        b.Vrai("sa tête est hors de l'eau", s.Tete.position.y > Eau + 0.0f, $"{(s.Tete.position.y - Eau) * 100f:0} cm");
        b.Vrai("et il est droit", Le<PoseNage>(b).Assiette < 8f, Le<PoseNage>(b).Assiette);
        // Et retour
        b.Vue.Orienter(180f, 10f);
        b.Appuyer(Key.W);
        changements = 0;
        avant = true;
        float saut = 0f, y = b.Pos.y;
        await b.Jusqua(() => { if (n.EnCours != avant) { changements++; avant = n.EnCours; } saut = Mathf.Max(saut, Mathf.Abs(b.Pos.y - y)); y = b.Pos.y; return b.Pos.z < Bassin.z + 6f; }, 16f);
        b.Vrai("il reprend pied sans hésiter, et remonte la pente", changements == 1 && !n.EnCours && b.Moteur.AuSol, $"{changements} changements");
        b.Vrai("sans saut de hauteur", saut < 0.09f, $"{saut * 100f:0.0} cm par image");
        await b.Jusqua(() => b.Pos.z < Bassin.z - 1f, 14f);
        b.Vrai("il sort par la plage, à pied", !n.EnCours && b.Pos.y > Eau - 0.05f, b.Pos.y - Eau);
        b.ToutRelacher();
    }

    [Essai(G, 352)]
    public static async Awaitable Vitesses(Banc b)
    {
        var n = await EnSurface(b, 5f, 12f);
        b.Souffle.Remettre(100f);
        b.Appuyer(Key.W);
        float t0 = Time.time, z = 0f;
        await b.Jusqua(() => n.Vitesse.magnitude > 0.72f, 3f);
        b.Egal("il met du temps à partir : 0,72 m/s atteint", Time.time - t0, 0.29f, 0.12f);
        await b.Attendre(1.5f);
        z = b.Pos.z; t0 = Time.time;
        await b.Attendre(1f);
        b.Egal("nage lente en surface : 0,8 m/s", (b.Pos.z - z) / (Time.time - t0), 0.8f, 0.04f);
        b.Egal("en brasse", b.Joueur.Corps.GesteEnCours, Geste.Brasse);
        b.Appuyer(Key.LeftShift);
        await b.Attendre(1.2f);
        z = b.Pos.z; t0 = Time.time;
        await b.Attendre(1f);
        b.Egal("nage rapide en surface : 1,5 m/s", (b.Pos.z - z) / (Time.time - t0), 1.5f, 0.06f);
        b.Egal("en crawl", b.Joueur.Corps.GesteEnCours, Geste.Crawl);
        b.Vrai("et cela fatigue", b.Souffle.Valeur < 95f, b.Souffle.Valeur);
        b.ToutRelacher();
        float v0 = n.Vitesse.magnitude;
        await b.Attendre(0.5f);
        b.Egal("il s'arrête de nager et continue de glisser : v × exp(-1,2 × t)", n.Vitesse.magnitude / v0, Mathf.Exp(-0.6f), 0.05f);

        // Sous l'eau
        n = await Dessous(b, 5f, 2f, 11f);
        b.Souffle.Remettre(100f);
        b.Appuyer(Key.W);
        await b.Attendre(1.6f);
        z = b.Pos.z; float y = b.Pos.y; t0 = Time.time;
        await b.Attendre(1f);
        b.Egal("nage lente sous l'eau : 0,9 m/s", (b.Pos.z - z) / (Time.time - t0), 0.9f, 0.04f);
        b.Vrai("caméra droite devant : il reste à la même profondeur", Mathf.Abs(b.Pos.y - y) < 0.08f, b.Pos.y - y);
        b.Appuyer(Key.LeftShift);
        await b.Attendre(1.2f);
        z = b.Pos.z; t0 = Time.time;
        await b.Attendre(1f);
        b.Egal("nage rapide sous l'eau : 1,4 m/s", (b.Pos.z - z) / (Time.time - t0), 1.4f, 0.06f);
        b.Egal("en battements de jambes", b.Joueur.Corps.GesteEnCours, Geste.NageRapide);
        b.ToutRelacher();

        // Monter et descendre
        n = await Dessous(b, 5f, 1.1f, 16f);
        b.Appuyer(Key.Space);
        await b.Attendre(0.9f);
        y = b.Pos.y; t0 = Time.time;
        await b.Attendre(0.6f);
        b.Egal("montée : 0,8 m/s", (b.Pos.y - y) / (Time.time - t0), 0.8f, 0.06f);
        b.ToutRelacher();
        n = await Dessous(b, 5f, 3.2f, 16f);
        b.Appuyer(Key.LeftCtrl, Key.C);
        await b.Attendre(1f);
        y = b.Pos.y; t0 = Time.time;
        await b.Attendre(0.6f);
        b.Egal("descente : 0,8 m/s", (y - b.Pos.y) / (Time.time - t0), 0.8f, 0.06f);
        b.Vrai("la tête en bas", Le<PoseNage>(b).Assiette > 130f, Le<PoseNage>(b).Assiette);
        b.ToutRelacher();

        // La direction suit la caméra
        n = await Dessous(b, 5f, 3f, 12f);
        b.Vue.Orienter(0f, 50f);
        b.Appuyer(Key.W);
        await b.Attendre(1.1f);
        y = b.Pos.y; z = b.Pos.z;
        await b.Attendre(0.6f);
        b.Vrai("caméra vers le bas : il descend en avançant", b.Pos.y < y - 0.2f && b.Pos.z > z + 0.2f, $"{b.Pos.y - y:0.00}, {b.Pos.z - z:0.00}");
        b.Vue.Orienter(0f, -30f);
        await b.Attendre(1.1f);
        y = b.Pos.y;
        await b.Attendre(0.6f);
        b.Vrai("caméra vers le haut : il remonte", b.Pos.y > y + 0.15f, b.Pos.y - y);
        b.ToutRelacher();

        // Tourner
        n = await EnSurface(b, 5f, 16f);
        b.Appuyer(Key.W);
        await b.Attendre(1f);
        b.Vue.Orienter(180f, 10f);
        float pire = 0f, yaw = b.Yaw, roulis = 0f;
        await b.Jusqua(() => { pire = Mathf.Max(pire, Mathf.Abs(Mathf.DeltaAngle(yaw, b.Yaw)) / Time.deltaTime); yaw = b.Yaw; roulis = Mathf.Max(roulis, Mathf.Abs(Le<PoseNage>(b).Roulis)); return Mathf.Abs(Mathf.DeltaAngle(b.Yaw, 180f)) < 5f; }, 5f);
        b.Vrai("il tourne au maximum à 120° par seconde", pire < 121f && pire > 80f, pire);
        b.Vrai("et se penche dans le virage", roulis > 10f, roulis);
        b.ToutRelacher();
    }

    [Essai(G, 353)]
    public static async Awaitable Fond(Banc b)
    {
        var s = Le<Squelette>(b);
        // Plongeon canard
        var n = await EnSurface(b, 5f, 14f);
        bool jambes = false;
        await b.Taper(Key.C);
        await b.Jusqua(() => { return n.Phase == PhaseNage.Dessous; }, 3f);
        b.Vrai("plongeon canard : il passe sous l'eau", n.Phase == PhaseNage.Dessous && b.Pos.y < Eau - 1.7f, b.Pos.y - Eau);
        n = await EnSurface(b, 5f, 14f);
        await b.Taper(Key.C);
        for (int i = 0; i < 70; i++) { await b.FinImage(); jambes |= s.Jambes[0].bas.position.y > Eau + 0.05f && s.Tete.position.y < Eau - 0.2f; }
        b.Vrai("la tête sous l'eau, les jambes sortent de l'eau", jambes);

        // Le tunnel, sans rien toucher de travers
        n = await Dessous(b, 2f, 1f, 9.9f + 0.4f);
        b.Souffle.Remettre(100f);
        float dehors = 0f, traverse = 0f;
        string lequel = "";
        b.Appuyer(Key.W);
        await b.Attendre(0.1f);
        float t0 = Time.time;
        await b.Jusqua(() => b.Pos.z > Bassin.z + 16.6f, 14f);
        b.Vrai("il traverse le tunnel de 5 m", b.Pos.z > Bassin.z + 16.5f, $"z {b.Pos.z - Bassin.z:0.0} en {Time.time - t0:0.0} s");
        b.ToutRelacher();
        n = await Dessous(b, 2f, 1f, 10.3f);
        b.Appuyer(Key.W);
        for (int i = 0; i < 460 && b.Pos.z < Bassin.z + 17f; i++)
        {
            await b.FinImage();
            foreach (var os in new[] { s.Tete, s.Bassin, s.Bras[0].bas, s.Bras[1].bas, s.Jambes[0].bas, s.Jambes[1].bas, s.Bras[0].milieu, s.Bras[1].milieu })
            {
                Vector3 p = os.position - Point(2f, 1f, 0f);
                if (os.position.z < Bassin.z + 11f || os.position.z > Bassin.z + 16f) continue;
                float d = Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.y)) - 0.5f;
                if (d > dehors) { dehors = d; lequel = $"{os.name} à x {p.x:0.00}, y {p.y:0.00}, z {os.position.z - Bassin.z:0.0}"; }
            }
            traverse = Mathf.Max(traverse, dehors);
        }
        b.Vrai("dans le tunnel, le corps ne traverse pas les parois", traverse < 0.06f, $"{traverse * 100f:0.0} cm {lequel}");
        b.ToutRelacher();

        // Près du fond : une main vient le toucher
        n = await Dessous(b, 5f, 0.4f, 16f);
        b.Appuyer(Key.W);
        bool main = false;
        float manque = 1f;
        for (int i = 0; i < 160; i++)
        {
            await b.FinImage();
            int c = Le<PoseNage>(b).MainAuMur;
            if (c < 0 || Le<MainsIK>(b).Mains[c].Poids < 0.95f) continue;
            main = true;
            manque = Mathf.Min(manque, Le<MainsIK>(b).Mains[c].Manque);
        }
        b.Vrai("à moins de 50 cm du fond, une main le touche", main && manque < 0.03f, $"{manque * 100f:0.0} cm");
        b.ToutRelacher();

        // L'objet au fond
        var objet = Object.FindAnyObjectByType<ObjetARamasser>(FindObjectsInactive.Include);
        b.Vrai("il y a un objet au fond", objet != null);
        if (objet == null) return;
        n = await Dessous(b, 7.5f, 0.75f, 16.6f);
        b.Appuyer(Key.W);
        await b.Jusqua(() => Vector3.Distance(s.Bras[1].haut.position, objet.transform.position) < 1f, 4f);
        b.ToutRelacher();
        await b.Taper(Key.E);
        b.Vrai("il tend la main vers l'objet", Le<Ramasser>(b).EnCours);
        await b.Jusqua(() => Le<Ramasser>(b).Nombre > 0, 3f);
        b.Vrai("et il le ramasse", Le<Ramasser>(b).Nombre == 1 && !objet.gameObject.activeSelf);
        objet.gameObject.SetActive(true);
    }

    [Essai(G, 354)]
    public static async Awaitable Apnees(Banc b)
    {
        var a = Le<Apnee>(b);
        var bords = Le<EffetsSante>(b);
        foreach (var (souffle, duree) in new[] { (100f, 50f), (50f, 35f) })
        {
            var n = await EnSurface(b, 5f, 17f);
            b.Souffle.ParSeconde = 0f;
            await b.Placer(Point(5f, Eau - 1.45f, 17f));
            await b.Jusqua(() => n.Phase == PhaseNage.Surface, 3f);
            a.Remettre();
            b.Souffle.Remettre(souffle);
            await b.Taper(Key.C);
            await b.Jusqua(() => a.SousLEau, 2f);
            float depart = Time.time, y;
            b.Egal($"souffle de {souffle} : air au départ", a.Air, 40f + 0.6f * souffle, 1.5f);
            b.Appuyer(Key.W);
            float yaw = 0f, coeur = -1f, sombre = -1f, spasme = -1f;
            int bulles = Le<EffetsEau>(b).Bulles, bullesHaut = 0;
            await b.Jusqua(() =>
            {
                yaw += 26f * Time.deltaTime;
                // Il tourne en rond, à mi-hauteur
                y = b.Pos.y + Nage.HauteurDuBassin;
                b.Vue.Orienter(yaw, y > 2.3f ? 24f : y < 1.7f ? -4f : 10f);
                if (coeur < 0f && a.Coeur > 0f) { coeur = a.Air; bullesHaut = Le<EffetsEau>(b).Bulles - bulles; }
                if (sombre < 0f && bords.Manque > 0.02f) sombre = a.Air;
                if (spasme < 0f && n.Etouffe) spasme = a.Air;
                return a.Air <= 0f;
            }, duree + 12f);
            b.Egal($"nage lente avec un souffle de {souffle} : plus d'air au bout de", Time.time - depart, duree, 1.6f);
            b.Vrai($"souffle de {souffle} : signes dans l'ordre : cœur, bords sombres, spasmes", coeur > 47f && coeur < 50.1f && sombre > 26f && sombre < 30.1f && spasme > 14f && spasme < 15.1f, $"{coeur:0} {sombre:0} {spasme:0}");
            b.Vrai($"souffle de {souffle} : des bulles régulières", bullesHaut > (souffle > 60f ? 40 : 10), bullesHaut);
            if (souffle < 60f) { b.ToutRelacher(); break; }
            // Plus d'air : 10 points par seconde
            float vie = b.Sante.PointsDeVie;
            await b.Attendre(2f);
            b.Egal("sans air : 10 points de vie perdus par seconde", (vie - b.Sante.PointsDeVie) / 2f, 10f, 2.6f);
            // Il remonte : grande inspiration, toux, et il ne peut pas replonger
            b.Relacher(Key.W);
            b.Appuyer(Key.Space);
            await b.Jusqua(() => n.Phase == PhaseNage.Surface, 6f);
            b.ToutRelacher();
            await b.Image(2);
            b.Vrai("il remonte et tousse", n.Phase == PhaseNage.Surface && Le<PoseNage>(b).Tousse);
            await b.Taper(Key.C);
            await b.Attendre(0.3f);
            b.Vrai("en toussant, il ne peut pas replonger", n.Phase == PhaseNage.Surface);
            await b.Attendre(2f);
            b.Vrai("l'air revient vite", a.Air > 45f, a.Air);
            await b.Taper(Key.C);
            await b.Attendre(0.3f);
            b.Vrai("puis il peut replonger", n.Phase != PhaseNage.Surface);
            b.Sante.Soigner(100f);
        }
        a.Remettre();
    }

    [Essai(G, 355)]
    public static async Awaitable Plongeoirs(Banc b)
    {
        var n = Le<Nage>(b);
        var s = Le<Squelette>(b);
        // À 1, 3 et 5 m, au trot et en sprint : la tête la première
        foreach (var (h, i, sprint) in new[] { (1f, 0, false), (1f, 0, true), (3f, 1, false), (3f, 1, true), (5f, 2, true) })
        {
            string nom = $"plongeoir de {h} m, {(sprint ? "sprint" : "trot")}";
            Le<Apnee>(b).Remettre();
            await b.Placer(Point(1.4f + i * 2.4f, Eau + h + 0.02f, 29.4f), 180f);
            b.Vue.Orienter(180f, 10f);
            b.Appuyer(Key.W);
            if (sprint) b.Appuyer(Key.LeftShift);
            await b.Jusqua(() => b.Pos.z < Bassin.z + 25.1f, 4f);
            float vie = b.Sante.PointsDeVie;
            await b.Taper(Key.Space);
            b.Vrai($"{nom} : il plonge", n.EnPlongeon);
            float entree = -1f, tete = 9f, mains = 9f;
            for (int k = 0; k < 240 && !n.EnCours; k++)
            {
                await b.FinImage();
                tete = Mathf.Min(tete, s.Tete.position.y);
                mains = Mathf.Min(mains, Mathf.Min(s.Bras[0].pointe.position.y, s.Bras[1].pointe.position.y));
                if (entree < 0f && mains < Eau) entree = Le<PoseNage>(b).Assiette;
            }
            b.ToutRelacher();
            b.Vrai($"{nom} : il entre dans l'eau les mains d'abord", entree > 95f && mains < tete, $"assiette {entree:0}°");
            b.Vrai($"{nom} : aucun dégât", b.Sante.PointsDeVie >= vie - 0.01f);
            float bas = 9f;
            await b.Jusqua(() => { bas = Mathf.Min(bas, b.Pos.y + Nage.HauteurDuBassin); return n.Phase == PhaseNage.Surface; }, 9f);
            b.Vrai($"{nom} : il file sous l'eau sans toucher le fond, puis remonte", bas < Eau - 0.8f && bas > 0.3f && n.Phase == PhaseNage.Surface, $"bassin au plus bas à {bas:0.0} m du fond, {n.Phase}");
        }
        // Chute de 12 m : 16 points
        await b.Placer(Point(8.6f, Eau + 12.02f, 25.2f), 180f);
        b.Vue.Orienter(180f, 10f);
        b.Appuyer(Key.W); // au trot : en marchant, il se suspendrait au bord
        float v0 = b.Sante.PointsDeVie;
        bool gaine = false;
        await b.Jusqua(() => { gaine |= b.Joueur.Corps.GesteEnCours == Geste.SautPieds && !n.EnCours; return n.EnCours; }, 6f);
        b.ToutRelacher();
        await b.Image(2);
        b.Egal("chute de 12 m dans le grand bain : 16 points", v0 - b.Sante.PointsDeVie, 16f, 0.5f);
        b.Vrai("le corps se tend avant d'arriver", gaine);
        float profond = 9f;
        await b.Jusqua(() => { profond = Mathf.Min(profond, b.Pos.y); return n.Phase == PhaseNage.Surface; }, 9f);
        b.Vrai("il s'enfonce de presque 3 m, puis remonte tout seul", Eau - 1.45f - profond > 2f && n.Phase == PhaseNage.Surface, $"{Eau - 1.45f - profond:0.0} m");
        b.Sante.Soigner(100f);
        // Pas assez d'eau : il ne plonge pas
        await b.Placer(Point(-1f, Bord + 0.02f, 3f), 90f);
        b.Vue.Orienter(90f, 10f);
        b.Appuyer(Key.W);
        await b.Attendre(0.12f);
        await b.Jusqua(() => b.Pos.x > Bassin.x - 0.35f, 2f);
        await b.Taper(Key.Space);
        b.Vrai("0,4 m d'eau : il saute normalement au lieu de plonger", !n.EnPlongeon);
        b.ToutRelacher();
        await b.Attendre(1.5f);
        // Peu d'eau : dégâts normaux × 0,6
        await b.Placer(Pente(1.1f) + Vector3.up * 5.1f);
        float vie1 = b.Sante.PointsDeVie;
        await b.Jusqua(() => b.Moteur.AuSol || Le<PlayerRagdoll>(b).IsDown, 3f);
        await b.Image(3);
        float normal = b.Moteur.Reglages.DegatsDeChute(5.1f);
        b.Egal("moins de 1,5 m d'eau : dégâts de chute × 0,6", vie1 - b.Sante.PointsDeVie, normal * 0.6f, 2.5f);
        await b.Attendre(3f);
        b.Sante.Soigner(100f);
    }

    [Essai(G, 356)]
    public static async Awaitable SortirDeLEau(Banc b)
    {
        // Le bord, à 30 cm
        var n = await EnSurface(b, 0.45f, 16f, -90f);
        b.Vue.Orienter(-90f, 10f);
        await b.Attendre(0.3f);
        var g = Le<Grimper>(b);
        await b.Taper(Key.Space);
        b.Vrai("bord à 30 cm : il se hisse", g.EnCours && g.Actuel == Geste.SortieBord, g.EnCours ? g.Actuel.ToString() : n.Phase.ToString());
        float t0 = Time.time;
        int tenu = 0;
        await b.Jusqua(() => { EssaisGrimper.EcartDesMains(b, Bord, Bassin.x, out int k); if (k == 2) tenu++; return !g.EnCours; }, 3f);
        b.Egal("en 1,3 s", Time.time - t0, 1.3f, 0.2f);
        b.Vrai("les deux mains posées sur le bord", tenu > 10, tenu);
        await b.Attendre(0.3f);
        b.Vrai("il est debout sur le bord", !n.EnCours && b.Moteur.AuSol && Mathf.Abs(b.Pos.y - Bord) < 0.04f, b.Pos.y - Bord);
        b.Vrai("il est mouillé", Le<Mouille>(b).Valeur > 0.95f, Le<Mouille>(b).Valeur);
        // Il s'essuie le visage, et laisse des traces
        int traces = Le<EffetsEau>(b).Traces;
        bool essuie = false;
        await b.Jusqua(() => essuie |= Le<Mouille>(b).SEssuie, 4f);
        b.Vrai("il s'essuie le visage", essuie);
        await b.Attendre(1.8f);
        b.Vue.Orienter(0f, 10f);
        b.Appuyer(Key.W);
        await b.Attendre(1.5f);
        b.ToutRelacher();
        b.Vrai("ses pas laissent des traces mouillées", Le<EffetsEau>(b).Traces > traces + 2, Le<EffetsEau>(b).Traces - traces);
        // Un mur plus haut (les plongeoirs sont trop hauts, le pied du bord des plongeoirs est à 30 cm : on prend l'échelle)
        n = await EnSurface(b, 9.3f, 20f, 90f);
        b.Vue.Orienter(90f, 10f);
        await b.Taper(Key.Space);
        b.Vrai("à l'échelle : il la prend", Le<MonterEchelle>(b).EnCours);
        b.Appuyer(Key.W);
        await b.Jusqua(() => !Le<MonterEchelle>(b).EnCours && b.Moteur.AuSol, 8f);
        b.ToutRelacher();
        b.Vrai("et il arrive sur le bord", b.Pos.y > Bord - 0.05f && !n.EnCours, b.Pos.y - Bord);
        // Le séchage : 120 s
        var m = Le<Mouille>(b);
        float w = m.Valeur;
        await b.Attendre(3f);
        b.Egal("il sèche en 2 minutes", (w - m.Valeur) / 3f, 1f / 120f, 0.001f);
        // Au bord, en marchant : il s'assoit et se laisse glisser
        await b.Placer(Point(-0.75f, Bord + 0.02f, 16f), 90f);
        b.Vue.Orienter(90f, 10f);
        await b.Taper(Key.C);
        b.Appuyer(Key.W);
        bool assis = false;
        await b.Jusqua(() => { assis |= b.Joueur.Corps.GesteEnCours == Geste.DescendreAssis; return n.EnCours; }, 5f);
        b.ToutRelacher();
        b.Vrai("eau à moins d'un mètre sous le bord : il s'assoit et se laisse glisser dedans", assis && n.EnCours, $"assis {assis}, {n.Phase}, x {b.Pos.x - Bassin.x:0.00}");
        await b.Attendre(1.5f);
    }

    [Essai(G, 357)]
    public static async Awaitable CasDansLEau(Banc b)
    {
        // L'arme à la main : rangée
        await b.Armer();
        await b.Placer(Point(4.5f, Bord + 0.02f, 26.2f), 180f);
        b.Vue.Orienter(180f, 10f);
        var n = Le<Nage>(b);
        b.Appuyer(Key.W);
        await b.Jusqua(() => n.EnCours, 3f);
        b.ToutRelacher();
        b.Vrai("tomber dans l'eau l'arme à la main : elle est rangée", n.EnCours && b.Inventaire.CaseVoulue == 0, b.Inventaire.CaseVoulue);
        await b.Attendre(1.5f);
        b.Vrai("les mains sont libres pour nager", b.Inventaire.CaseEnMain == 0);
        b.ClicDroit(true); b.Inventaire.Choisir(1);
        await b.Attendre(0.6f);
        b.Vrai("impossible de sortir une arme en nageant", b.Inventaire.CaseEnMain == 0 && !b.Posture.EstLevee, $"case {b.Inventaire.CaseEnMain}");
        b.ClicDroit(false);
        // Souffle à zéro en nageant vite
        n = await EnSurface(b, 5f, 12f);
        b.Souffle.Remettre(3f);
        b.Appuyer(Key.W, Key.LeftShift);
        await b.Attendre(2f);
        b.Vrai("souffle à zéro : il repasse en nage lente", !n.Rapide && n.Avance && n.Vitesse.magnitude < 0.95f, n.Vitesse.magnitude);
        b.ToutRelacher();
        // Renversé dans l'eau, puis de nouveau la nage
        n = await EnSurface(b, 5f, 16f);
        Le<PlayerRagdoll>(b).KnockDown(Vector3.back * 2f, 0.4f, 1f);
        await b.Image(4);
        b.Vrai("assommé dans l'eau : il ne nage plus", !n.EnCours && Le<PlayerRagdoll>(b).IsDown);
        await b.Jusqua(() => n.EnCours, 9f);
        b.Vrai("puis il se remet à nager", n.EnCours, $"{Le<PlayerRagdoll>(b).IsDown} {b.Pos.y - Eau:0.00}");
        await b.Jusqua(() => n.Phase == PhaseNage.Surface, 8f);
        b.Vrai("et revient à la surface", n.Phase == PhaseNage.Surface, n.Phase.ToString());
        b.Sante.Soigner(100f);
        // Téléporté : plus rien ne reste de la nage
        await b.Placer(Vector3.zero);
        await b.Attendre(0.5f);
        await b.FinImage();
        b.Vrai("sorti de l'eau d'un coup : il est debout, normal", !n.EnCours && Mathf.Abs(Le<PoseNage>(b).Assiette) < 1f && Mathf.Abs(b.Joueur.CurrentHeight - b.Moteur.Reglages.hauteurDebout) < 0.01f && b.Vue.SituationImposee == null, $"{Le<PoseNage>(b).Assiette:0} {b.Joueur.CurrentHeight:0.00}");
    }

    [Essai(G, 358)]
    public static async Awaitable CameraEtSons(Banc b)
    {
        var e = Le<EffetsEau>(b);
        var n = await EnSurface(b, 5f, 14f);
        await b.Attendre(0.6f);
        float pres = 9f, saut = 0f;
        int coupee = 0;
        Vector3 avant = b.Vue.transform.position;
        void Voir()
        {
            float d = Mathf.Abs(b.Vue.transform.position.y - Eau);
            pres = Mathf.Min(pres, d);
            if (d < 0.05f) coupee++;
            saut = Mathf.Max(saut, Vector3.Distance(avant, b.Vue.transform.position));
            avant = b.Vue.transform.position;
        }
        float distanceHaut = b.Vue.Distance;
        b.Vrai("en surface : la caméra est au-dessus de l'eau", b.Vue.transform.position.y > Eau + 0.1f && !e.CameraSousLEau);
        // Elle regarde vers le haut, puis il plonge et remonte
        async Awaitable Tourner(float tangage)
        {
            b.Vue.Orienter(0f, tangage);
            await b.FinImage();
            avant = b.Vue.transform.position; // ce saut-là vient du banc d'essai
        }
        await Tourner(-20f);
        for (int i = 0; i < 40; i++) { await b.FinImage(); Voir(); }
        b.Vrai("en surface, caméra vers le haut : elle reste hors de l'eau", b.Vue.transform.position.y > Eau + 0.05f, b.Vue.transform.position.y - Eau);
        await Tourner(15f);
        await b.Taper(Key.C);
        for (int i = 0; i < 150; i++) { await b.FinImage(); Voir(); }
        b.Vrai("sous l'eau : la caméra aussi, plus proche", e.CameraSousLEau && b.Vue.Distance < distanceHaut - 0.2f, $"{b.Vue.Distance:0.0} m au lieu de {distanceHaut:0.0} m");
        b.Vrai("sous l'eau : les sons sont étouffés", e.Frequence < 700f, $"{e.Frequence:0} Hz");
        b.Appuyer(Key.Space);
        for (int i = 0; i < 260; i++) { await b.FinImage(); Voir(); }
        b.ToutRelacher();
        b.Vrai("la surface ne coupe jamais l'image en deux", coupee == 0, $"au plus près à {pres * 100f:0} cm");
        b.Vrai("elle passe d'un côté à l'autre sans grand saut", saut < 0.35f, $"{saut * 100f:0} cm en une image");
        b.Vrai("revenu à l'air : tout s'entend", !e.CameraSousLEau && e.Frequence > 5000f, $"{e.Frequence:0} Hz");
        b.Vrai("le brouillard de l'eau est parti", !RenderSettings.fog);
    }

    // ------------------------------------------------------------------
    /// <summary>L'eau disparaît pendant qu'il y entre : le jeu l'a déplacé, ou le quartier s'est rangé. Il ressort de la nage, rien ne se bloque.</summary>
    [Essai("NageSansEau", 359)]
    public static async Awaitable EauDisparue(Banc b)
    {
        var n = Le<Nage>(b); Le<Apnee>(b).Remettre();
        await b.Placer(Point(5f, Eau + 3f, 14f));
        bool entre = await b.Jusqua(() => n.EnCours && n.Phase == PhaseNage.Entree, 4f) >= 0f;
        b.Joueur.transform.position = Point(5f, Bord + 0.3f, -5f);
        Physics.SyncTransforms();
        await b.Attendre(1.5f);
        b.Vrai("déplacé en plein plongeon, il ne nage plus et tient debout", entre && !n.EnCours && !n.TeteSousLEau && b.Moteur.AuSol, $"entré {entre}, nage {n.EnCours}, au sol {b.Moteur.AuSol}, y {b.Pos.y - Bassin.y:0.00}");
    }

    [Essai("PhotosNage", 990)]
    public static async Awaitable Photos(Banc b)
    {
        await b.Placer(Pente(1.1f, 2.5f), 90f);
        b.Vue.Orienter(90f, 10f);
        b.Appuyer(Key.W);
        await b.Attendre(1.2f);
        await b.Film("nage_patauger", 8, 0.12f, 60f, 3.4f);
        b.ToutRelacher();
        await EnSurface(b, 5f, 14f);
        await b.Film("nage_surplace", 8, 0.15f, 90f, 3.6f, hauteurVisee: 1.3f);
        b.Appuyer(Key.W);
        await b.Attendre(1f);
        await b.Film("nage_brasse", 8, 0.14f, 90f, 4.2f, hauteurVisee: 1.2f);
        await EnSurface(b, 5f, 12f);
        b.Appuyer(Key.W, Key.LeftShift);
        await b.Attendre(1.2f);
        await b.Film("nage_crawl", 8, 0.14f, 90f, 4.2f, hauteurVisee: 1.3f);
        b.ToutRelacher();
        await EnSurface(b, 5f, 13f);
        await b.Taper(Key.C);
        await b.Film("nage_canard", 8, 0.13f, 90f, 4.4f, hauteurVisee: 1.1f);
        await Dessous(b, 5f, 2f, 12f);
        b.Appuyer(Key.W);
        await b.Attendre(0.8f);
        await b.Film("nage_dessous", 8, 0.16f, 90f, 4f);
        b.Appuyer(Key.LeftShift);
        await b.Attendre(0.6f);
        await b.Film("nage_dessous_vite", 8, 0.1f, 90f, 4f);
        b.ToutRelacher();
        await Dessous(b, 5f, 1.5f, 15f);
        await b.Attendre(0.8f);
        await b.Film("nage_dessous_immobile", 8, 0.2f, 90f, 4f);
        Le<Apnee>(b).Remettre(12f);
        await b.Attendre(0.5f);
        await b.Film("nage_etouffe", 6, 0.16f, 30f, 2.2f, 6, 300, 1.3f);
        Le<Apnee>(b).Remettre();
        await Dessous(b, 5f, 0.7f, 16f);
        b.Appuyer(Key.W);
        await b.Jusqua(() => Le<PoseNage>(b).MainAuMur >= 0, 3f);
        await b.Film("nage_main_fond", 4, 0.12f, 70f, 3.4f, hauteurVisee: 0.6f);
        b.ToutRelacher();
        await EnSurface(b, 0.45f, 16f, -90f);
        b.Vue.Orienter(-90f, 10f);
        await b.Attendre(0.3f);
        await b.Taper(Key.Space);
        await b.Film("nage_sortir", 8, 0.17f, 70f, 4f, hauteurVisee: 1.2f);
        await b.Attendre(1.1f);
        await b.Film("nage_essuyer", 6, 0.25f, 20f, 3f, hauteurVisee: 1.2f);
        foreach (var (h, i) in new[] { (3f, 1), (5f, 2) })
        {
            await b.Placer(Point(1.4f + i * 2.4f, Eau + h + 0.02f, 29.4f), 180f);
            b.Vue.Orienter(180f, 10f);
            b.Appuyer(Key.W);
            await b.Jusqua(() => b.Pos.z < Bassin.z + 25.2f, 4f);
            await b.Taper(Key.Space);
            await b.Film($"nage_plongeon_{h:0}", 12, 0.11f, 90f, 6f, 6, 260, 0.9f, 34f);
            b.ToutRelacher();
            await b.Attendre(0.5f);
        }
        await b.Placer(Point(8.6f, Eau + 12.02f, 25.2f), 180f);
        b.Vue.Orienter(180f, 10f);
        b.Appuyer(Key.W);
        await b.Jusqua(() => !b.Moteur.AuSol && b.Pos.y < Eau + 6f, 6f);
        await b.Film("nage_chute", 8, 0.08f, 90f, 6f, 8, 220, 0.9f, 34f);
        b.ToutRelacher();
        b.Sante.Soigner(100f);
    }

    [Essai("PhotosNage", 991)]
    public static async Awaitable Ecrans(Banc b)
    {
        await EnSurface(b, 5f, 13f);
        b.Appuyer(Key.W);
        await b.Attendre(1.5f);
        b.Ecran("nage_ecran_surface");
        await b.Attendre(0.2f);
        b.ToutRelacher();
        await Dessous(b, 5f, 2f, 12f);
        b.Appuyer(Key.W);
        await b.Attendre(1.2f);
        b.Ecran("nage_ecran_dessous");
        await b.Attendre(0.2f);
        Le<Apnee>(b).Remettre(12f);
        await b.Attendre(1.5f);
        b.Ecran("nage_ecran_etouffe");
        await b.Attendre(0.2f);
        b.ToutRelacher();
        Le<Apnee>(b).Remettre();
    }
}
