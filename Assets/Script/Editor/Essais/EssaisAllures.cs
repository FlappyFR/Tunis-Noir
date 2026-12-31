using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

/// <summary>DEPLACEMENT.md, étape 2 : vitesses, arrêts, pentes, souffle, accroupi.</summary>
public static class EssaisAllures
{
    private const string G = "Deplacement";

    [Essai(G, 20)]
    public static async Awaitable Vitesses(Banc b)
    {
        foreach (var (nom, k, attendue) in new[] { ("marche (Alt)", Key.LeftAlt, 1.4f), ("trot", Key.None, 4f), ("sprint (Maj)", Key.LeftShift, 6.5f) })
        {
            await b.Placer(Vector3.zero);
            if (k == Key.LeftAlt) await b.Taper(k); else if (k != Key.None) b.Appuyer(k);
            b.Appuyer(Key.W);
            await b.Attendre(1.5f);
            Vector3 a = b.Pos; float t = Time.time;
            await b.Attendre(1f);
            b.Egal(nom, Vector3.Distance(a, b.Pos) / (Time.time - t), attendue, 0.02f);
            if (k == Key.LeftAlt) await b.Taper(k);
        }
        // Manette : stick à moitié = marche, à fond = trot, appui = sprint
        await b.Placer(Vector3.zero);
        b.Sticks(new Vector2(0f, 0.55f)); await b.Attendre(1f);
        b.Egal("stick à moitié : marche", b.Moteur.VitesseSol, 1.4f, 0.02f);
        b.Sticks(new Vector2(0f, 1f)); await b.Attendre(1f);
        b.Egal("stick à fond : trot", b.Moteur.VitesseSol, 4f, 0.02f);
        await b.TaperBouton(GamepadButton.LeftStick); await b.Attendre(1f);
        b.Egal("appui sur le stick : sprint", b.Moteur.VitesseSol, 6.5f, 0.02f);
        b.Sticks(Vector2.zero);
    }

    [Essai(G, 21)]
    public static async Awaitable Arrets(Banc b)
    {
        foreach (int images in new[] { 60, 30, 144 })
        foreach (var (nom, k) in new[] { ("sprint", Key.LeftShift), ("trot", Key.None) })
        {
            await b.Placer(Vector3.zero);
            Time.captureDeltaTime = 1f / images;
            if (k != Key.None) b.Appuyer(k);
            b.Appuyer(Key.W);
            float vMax = b.Moteur.Reglages.Ligne(k == Key.None ? Allure.Trot : Allure.Sprint).vitesse;
            var r = b.Moteur.Reglages;
            float duree = CourbeAllure.Passage(vMax, r.acceleration, r.douceurDepart).temps, distance = CourbeAllure.Passage(vMax, r.freinage, r.douceurArret).distance;
            await b.Jusqua(() => b.Moteur.DirectionVoulue != Vector3.zero, 1f);
            float secousse = 0f, effort = 0f;
            float t = await b.Jusqua(() => { secousse = Mathf.Max(secousse, Mathf.Abs(b.Moteur.Effort - effort)); effort = b.Moteur.Effort; return b.Moteur.VitesseSol >= vMax - 0.001f; }, 3f);
            if (images == 144) b.Vrai($"{nom} : l'effort monte et se relâche en douceur", secousse < r.acceleration * 0.2f, $"{secousse:0.00} m/s² d'une image à l'autre");
            b.Egal($"{nom} atteint, à {images} images/s", t, duree, 0.05f);
            await b.Attendre(0.3f);
            b.ToutRelacher();
            await b.Jusqua(() => b.Moteur.DirectionVoulue == Vector3.zero, 1f);
            // La première image de freinage est déjà passée : on part de la vitesse et de la place d'avant
            Vector3 a = b.Pos - b.Joueur.transform.forward * ((vMax + b.Moteur.VitesseSol) * 0.5f * Time.deltaTime);
            await b.Jusqua(() => b.Moteur.VitesseSol <= 0f, 3f);
            b.Egal($"arrêt après un {nom}, à {images} images/s", Vector3.Distance(a, b.Pos), distance, 0.05f);
        }
    }

    [Essai("Passages2", 27)]
    public static async Awaitable DeLaCourseALaMarche(Banc b)
    {
        var r = b.Moteur.Reglages;
        foreach (var (nom, sprint, v) in new[] { ("sprint", true, r.sprint.vitesse), ("trot", false, r.trot.vitesse) })
        {
            await b.Placer(Vector3.zero);
            b.Appuyer(Key.W); if (sprint) b.Appuyer(Key.LeftShift);
            await b.Attendre(1.5f);
            b.Relacher(Key.LeftShift);
            await b.Taper(Key.LeftAlt);
            Vector3 depart = b.Pos;
            float t = await b.Jusqua(() => b.Moteur.VitesseSol <= r.marche.vitesse + 0.01f, 3f), d = Vector3.Distance(depart, b.Pos);
            // Chemin du même ralentissement avec le freinage normal
            float ecart = v - r.marche.vitesse, avant = CourbeAllure.Passage(ecart, r.freinage, r.douceurArret).distance + r.marche.vitesse * CourbeAllure.Passage(ecart, r.freinage, r.douceurArret).temps;
            b.Vrai($"{nom} puis marche : environ un pas de plus", d - avant > 0.4f && d - avant < 2.2f, $"{d - avant:0.00} m de plus, {t:0.00} s en tout");
            await b.Taper(Key.LeftAlt);
            b.ToutRelacher();
        }
        // Photos : arrêt, trot, sprint, marche, arrêt
        await b.Placer(Vector3.zero);
        b.Appuyer(Key.W);
        await b.Film("passages_depart", 16, 0.067f, 90f, 4.6f);
        b.Appuyer(Key.LeftShift); await b.Attendre(1f); b.Relacher(Key.LeftShift);
        await b.Taper(Key.LeftAlt);
        await b.Film("passages_course_marche", 16, 0.085f, 90f, 4.6f);
        b.ToutRelacher();
        await b.Film("passages_arret", 8, 0.085f, 90f, 4.6f);
    }

    [Essai(G, 22)]
    public static async Awaitable Virages(Banc b)
    {
        // Rotation en sprint : 220°/s, donc un rayon d'environ 1,7 m
        await b.Placer(Vector3.zero);
        b.Appuyer(Key.LeftShift, Key.W);
        await b.Attendre(1.2f);
        b.Relacher(Key.W); b.Appuyer(Key.D);
        float max = 0f, penche = 0f;
        for (int i = 0; i < 20; i++) { await b.Image(); max = Mathf.Max(max, Mathf.Abs(b.Moteur.Rotation)); penche = Mathf.Max(penche, b.Moteur.Inclinaison); }
        b.Egal("rotation en sprint", max, 220f, 12f);
        b.Vrai("penché vers l'intérieur, 12° au maximum", penche > 8f && penche <= 12f, penche.ToString("0.0"));
        b.Egal("inclinaison à 6,5 m/s et 90°/s", b.Moteur.Reglages.Inclinaison(6.5f, 90f), 11.5f, 0.1f);

        // Demi-tour en sprint : il freine, pivote et repart dans l'autre sens
        await b.Placer(Vector3.zero);
        b.Appuyer(Key.LeftShift, Key.W);
        await b.Attendre(1.2f);
        float z = b.Pos.z;
        b.Relacher(Key.W); b.Appuyer(Key.S);
        await b.Image(3);
        b.Vrai("demi-tour déclenché", b.Moteur.EnDemiTour);
        float loin = z, large = 0f;
        float duree = await b.Jusqua(() => { loin = Mathf.Max(loin, b.Pos.z); large = Mathf.Max(large, Mathf.Abs(b.Pos.x)); return Vector3.Dot(b.Moteur.Vitesse, Vector3.back) > 6f; }, 4f);
        b.Vrai("il repart dans l'autre sens", duree > 0f && duree < 2f, $"{duree:0.00} s");
        b.Vrai("il freine avant de pivoter, sans grand arc", loin - z < 1.8f && large < 0.6f, $"{loin - z:0.00} m tout droit, {large:0.00} m sur le côté");
    }

    [Essai(G, 23)]
    public static async Awaitable Pentes(Banc b)
    {
        await b.Placer(new Vector3(40f, 0f, -1.5f));
        b.Appuyer(Key.W);
        await b.Attendre(1.6f);
        Vector3 a = b.Pos; float t = Time.time;
        await b.Attendre(0.8f);
        b.Egal("trot sur une montée de 20°", Vector3.Distance(a, b.Pos) / (Time.time - t), 3.11f, 0.05f);
        b.Egal("pente mesurée", b.Moteur.Pente, 20f, 0.5f);
        await b.Attendre(3f); // jusqu'au palier
        b.ToutRelacher();
        await b.Attendre(0.5f);
        b.Vue.Orienter(180f, 10f);
        b.Appuyer(Key.W);
        await b.Attendre(1.5f);
        bool colle = true; float vmin = 99f;
        for (int i = 0; i < 40; i++) { await b.Image(); colle &= b.Moteur.AuSol; vmin = Mathf.Min(vmin, b.Moteur.VitesseSol); }
        b.Vrai("descente à vitesse normale, sans décoller", colle && vmin > 3.95f, $"{vmin:0.00} m/s");

        await b.Placer(new Vector3(45f, 0f, -1.5f));
        b.Appuyer(Key.W);
        await b.Attendre(1.6f);
        b.Egal("trot sur une montée de 30°", b.Moteur.VitesseSol, 2.67f, 0.05f);

        await b.Placer(new Vector3(50f, 0f, -1.5f));
        b.Appuyer(Key.W, Key.LeftShift);
        float haut = 0f;
        for (int i = 0; i < 240; i++) { await b.Image(); haut = Mathf.Max(haut, b.Pos.y); }
        b.Vrai("impossible de monter la pente de 50°", haut < 0.5f, $"{haut:0.00} m");

        // Posé au milieu de la pente de 50° : il glisse jusqu'en bas
        b.ToutRelacher();
        await b.Placer(new Vector3(50f, 3.7f, 3f));
        float d = await b.Jusqua(() => b.Pos.y < 0.3f, 4f);
        b.Vrai("il glisse jusqu'en bas", d > 0f, $"{d:0.0} s");
    }

    [Essai(G, 24)]
    public static async Awaitable Escaliers(Banc b)
    {
        await b.Placer(new Vector3(56f, 0f, -2f));
        b.Appuyer(Key.W);
        await b.Attendre(1.2f);
        float vmax = 0f; bool sol = true;
        for (int i = 0; i < 40; i++) { await b.Image(); vmax = Mathf.Max(vmax, b.Moteur.VitesseSol); sol &= b.Moteur.AuSol; }
        float permis = b.Moteur.Reglages.VitesseEscalier(Allure.Trot);
        b.Vrai("jamais plus de 3 m/s dans un escalier", permis <= 3f && b.Moteur.Reglages.VitesseEscalier(Allure.Sprint) <= 3f);
        b.Vrai("vitesse d'escalier en montant, au trot", vmax <= permis + 0.05f && vmax > permis - 0.2f && sol, $"{vmax:0.00} m/s pour {permis:0.0}");
        await b.Jusqua(() => b.Pos.z > 6f, 4f);
        b.ToutRelacher(); await b.Attendre(0.5f);
        b.Egal("arrivé en haut", b.Pos.y, 16 * 0.18f, 0.05f);
        b.Vue.Orienter(180f, 10f);
        b.Appuyer(Key.W);
        await b.Jusqua(() => b.Pos.z < 4.5f, 3f);
        sol = true; vmax = 0f;
        for (int i = 0; i < 60; i++) { await b.Image(); sol &= b.Moteur.AuSol; if (i > 15) vmax = Mathf.Max(vmax, b.Moteur.VitesseSol); }
        b.Vrai("descend sans décoller des marches", sol);
        b.Vrai("vitesse d'escalier en descendant, au trot", vmax <= permis + 0.05f && vmax > permis - 0.2f, $"{vmax:0.00} m/s pour {permis:0.0}");
        await b.Placer(new Vector3(62f, 0f, -1.5f));
        b.Appuyer(Key.W); await b.Attendre(0.9f);
        b.Egal("marche de 34 cm : simple pas", b.Pos.y, 0.34f, 0.03f);
        await b.Placer(new Vector3(67f, 0f, -1.5f));
        b.Appuyer(Key.W); await b.Attendre(1.2f);
        b.Vrai("marche de 50 cm : bloqué", b.Pos.y < 0.05f, $"{b.Pos.y:0.00} m");
    }

    [Essai(G, 25)]
    public static async Awaitable SouffleDuSprint(Banc b)
    {
        await b.Placer(new Vector3(-60f, 0f, -90f));
        b.Appuyer(Key.W, Key.LeftShift);
        await b.Jusqua(() => b.Souffle.ParSeconde < 0f, 1f);
        float t = await b.Jusqua(() => b.Moteur.Allure != Allure.Sprint, 20f);
        b.Egal("sprint avec un souffle de 100", t, 12.5f, 0.15f);
        float d = await b.Jusqua(() => b.Moteur.VitesseSol <= 4.01f, 3f);
        b.Egal("ralentit jusqu'au trot", d, 0.5f, 0.06f);
        bool jamais = true;
        while (b.Souffle.Valeur < 29.8f) { await b.Image(); jamais &= b.Moteur.Allure != Allure.Sprint; if (b.Souffle.ParSeconde <= 0f) break; }
        b.Vrai("bloqué jusqu'à 30", jamais && b.Souffle.Valeur > 29.7f, $"{b.Souffle.Valeur:0.0}");
        await b.Attendre(0.3f);
        b.Vrai("de nouveau possible à 30", b.Moteur.Allure == Allure.Sprint);
        b.ToutRelacher();
        await b.Placer(Vector3.zero);
        b.Souffle.Remettre(40f);
        await b.Attendre(1f);
        b.Egal("arrêt : +12 par seconde", b.Souffle.Valeur, 52f, 0.4f);
    }

    [Essai(G, 26)]
    public static async Awaitable Accroupi(Banc b)
    {
        await b.Placer(new Vector3(-60f, 0f, -90f));
        await b.Taper(Key.LeftCtrl);
        b.Appuyer(Key.W);
        await b.Attendre(1f);
        b.Egal("accroupi", b.Moteur.VitesseSol, 1.2f, 0.01f);
        b.Egal("hauteur", b.Moteur.Hauteur, 1.1f, 0.01f);
        b.Appuyer(Key.LeftShift);
        await b.Jusqua(() => b.Souffle.ParSeconde < 0f, 1f);
        float debut = Time.time;
        await b.Attendre(1f);
        b.Egal("accroupi rapide", b.Moteur.VitesseSol, 2.4f, 0.01f);
        b.Egal("hauteur en accroupi rapide", b.Moteur.Hauteur, 1.2f, 0.01f);
        b.Vrai("la touche de sprint ne relève pas", b.Moteur.EstAccroupi);
        await b.Jusqua(() => b.Moteur.Allure != Allure.AccroupiRapide, 40f);
        b.Egal("tient 25 s", Time.time - debut, 25f, 0.3f);
        await b.Attendre(0.6f);
        b.Egal("puis retour à 1,2 m/s", b.Moteur.VitesseSol, 1.2f, 0.01f);
        b.ToutRelacher();
        await b.Taper(Key.LeftCtrl); await b.Attendre(0.6f);
        b.Vrai("il se redresse", !b.Moteur.EstAccroupi && b.Moteur.Hauteur > 1.79f);

        // Plafond à 1,5 m : impossible de se redresser dessous
        await b.Placer(new Vector3(73f, 0f, -1f));
        await b.Taper(Key.LeftCtrl);
        b.Appuyer(Key.W); await b.Attendre(4f); b.ToutRelacher();
        b.Vrai("passe sous le plafond", b.Pos.z > 2f, $"z {b.Pos.z:0.0}");
        await b.Taper(Key.LeftCtrl); await b.Attendre(0.8f);
        b.Vrai("impossible de se redresser sous 1,5 m", b.Moteur.EstAccroupi && b.Moteur.Hauteur < 1.25f, $"{b.Moteur.Hauteur:0.00} m");
        b.Appuyer(Key.W); await b.Attendre(5f); b.ToutRelacher(); await b.Attendre(0.6f);
        b.Vrai("se redresse une fois dehors", !b.Moteur.EstAccroupi && b.Moteur.Hauteur > 1.79f, $"z {b.Pos.z:0.0}");
    }
}
