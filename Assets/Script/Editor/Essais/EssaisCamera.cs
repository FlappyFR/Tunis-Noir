using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

/// <summary>DEPLACEMENT.md, étape 3 : la caméra à pied.</summary>
public static class EssaisCamera
{
    private const string G = "Camera";

    private static float Ecart(Banc b) => Vector3.Distance(b.Oeil.transform.position, b.Pos + Vector3.up * 1.5f);

    [Essai(G, 30)]
    public static async Awaitable Situations(Banc b)
    {
        await b.Placer(Vector3.zero);
        await b.Attendre(1f);
        b.Egal("immobile : distance", b.Vue.Distance, 2.2f, 0.03f); b.Egal("immobile : champ", b.Oeil.fieldOfView, 55f, 0.3f);
        b.Appuyer(Key.W); await b.Attendre(1.5f);
        b.Egal("trot : distance", b.Vue.Distance, 2.55f, 0.03f); b.Egal("trot : champ", b.Oeil.fieldOfView, 58f, 0.3f);
        b.Appuyer(Key.LeftShift);
        await b.Image(3);
        float d0 = b.Vue.Distance;
        float t = await b.Jusqua(() => b.Vue.Distance > Mathf.Lerp(d0, 3.05f, 0.95f), 3f);
        b.Egal("s'éloigner prend 0,4 s", t, 0.4f, 0.12f);
        await b.Attendre(1f);
        b.Egal("sprint : distance", b.Vue.Distance, 3.05f, 0.03f); b.Egal("sprint : champ", b.Oeil.fieldOfView, 64f, 0.3f);
        b.ToutRelacher(); await b.Attendre(0.8f);
        await b.Taper(Key.LeftCtrl); await b.Attendre(1f);
        b.Egal("accroupi : distance", b.Vue.Distance, 1.95f, 0.03f);
        b.Egal("accroupi : hauteur du point", b.Oeil.transform.position.y - Mathf.Sin(10f * Mathf.Deg2Rad) * 1.95f, 1.10f, 0.04f);
        await b.Taper(Key.LeftCtrl);
        float cote = b.Joueur.transform.InverseTransformPoint(b.Oeil.transform.position).x;
        b.Vrai("par-dessus l'épaule droite", cote > 0.3f, cote.ToString("0.00"));
        await b.Taper(Key.T); await b.Attendre(0.6f);
        cote = b.Joueur.transform.InverseTransformPoint(b.Oeil.transform.position).x;
        b.Vrai("T : épaule gauche", cote < -0.3f, cote.ToString("0.00"));
        await b.Taper(Key.T); await b.Attendre(0.6f);
        b.Vue.Orienter(0f, -90f); b.Egal("70° vers le haut", b.Vue.Pitch, -70f, 0.01f);
        b.Vue.Orienter(0f, 90f); b.Egal("60° vers le bas", b.Vue.Pitch, 60f, 0.01f);
    }

    [Essai(G, 31)]
    public static async Awaitable SourisEtManette(Banc b)
    {
        // La même distance de souris donne le même angle, quel que soit le nombre d'images
        foreach (int images in new[] { 30, 60, 120 })
        {
            await b.Placer(Vector3.zero);
            Time.captureDeltaTime = 1f / images;
            await b.Image(3);
            float avant = b.Vue.Yaw;
            int n = images / 2;
            for (int i = 0; i < n; i++) { b.Souris(new Vector2(600f / n, 0f)); await b.Image(); }
            b.Souris(); await b.Image(2);
            b.Egal($"600 pixels à {images} images/s", Mathf.DeltaAngle(avant, b.Vue.Yaw), 72f, 0.1f);
        }
        b.Egal("sensibilité en visée", ReglagesCamera.SensibiliteVisee(40f, 55f), 0.70f, 0.005f);
        await b.Placer(Vector3.zero);
        b.Vue.IsAiming = true; // sans arme, CommandesArmes la remet à faux : on lit donc la formule en jeu avec une arme
        foreach (var (stick, vitesse, nom) in new[] { (new Vector2(1f, 0f), 240f, "à l'horizontale"), (new Vector2(0f, 1f), 150f, "à la verticale") })
        {
            await b.Placer(Vector3.zero);
            b.Vue.Orienter(0f, 40f);
            b.Sticks(Vector2.zero, stick); await b.Image(3);
            float y = b.Vue.Yaw, p = b.Vue.Pitch, t = Time.time;
            await b.Attendre(0.3f);
            b.Egal("stick à fond, " + nom, (stick.x > 0f ? Mathf.Abs(b.Vue.Yaw - y) : Mathf.Abs(b.Vue.Pitch - p)) / (Time.time - t), vitesse, 4f);
        }
        b.Sticks(Vector2.zero, new Vector2(0.1f, 0f)); await b.Image(3);
        float morte = b.Vue.Yaw; await b.Attendre(0.3f);
        b.Egal("zone morte du stick", b.Vue.Yaw, morte, 0.01f);

        // À la manette, la caméra revient derrière après 1,5 s de course. À la souris, jamais.
        await b.Placer(Vector3.zero);
        b.Vue.Orienter(0f, 10f);
        b.Sticks(new Vector2(0.7f, 0.7f)); await b.Attendre(1.2f);
        b.Egal("avant 1,5 s : elle ne bouge pas", b.Vue.Yaw, 0f, 0.5f);
        float vmax = 0f, precedent = b.Vue.Yaw;
        for (int i = 0; i < 120; i++) { await b.Image(); vmax = Mathf.Max(vmax, Mathf.Abs(b.Vue.Yaw - precedent) / Time.deltaTime); precedent = b.Vue.Yaw; }
        b.Vrai("elle revient derrière, à 60°/s au maximum", b.Vue.Yaw > 10f && vmax <= 60.5f, $"{b.Vue.Yaw:0}°, {vmax:0}°/s");
        await b.Placer(Vector3.zero);
        b.Souris(new Vector2(5f, 0f)); await b.Image(2); b.Souris();
        float fixe = b.Vue.Yaw;
        b.Appuyer(Key.W, Key.D); await b.Attendre(3f);
        b.Egal("au clavier, jamais", b.Vue.Yaw, fixe, 0.7f);

        // Regarder autour sans tourner le corps
        await b.Placer(Vector3.zero);
        b.Appuyer(Key.W); await b.Attendre(0.5f);
        b.ClicMilieu(true); await b.Image(2);
        for (int i = 0; i < 30; i++) { b.Souris(new Vector2(50f, 0f)); await b.Image(); }
        b.Souris(); await b.Attendre(0.4f);
        b.Vrai("clic molette : la caméra tourne, le corps non", Mathf.Abs(Mathf.DeltaAngle(b.Vue.Yaw, 0f)) > 100f && Mathf.Abs(Mathf.DeltaAngle(b.Yaw, 0f)) < 1f, $"caméra {b.Vue.Yaw:0}°, corps {b.Yaw:0}°");
        b.ClicMilieu(false); await b.Attendre(0.6f);
        b.Egal("relâché : la caméra revient", Mathf.DeltaAngle(b.Vue.Yaw, 0f), 0f, 1f);
    }

    [Essai(G, 32)]
    public static async Awaitable MursEtPoteaux(Banc b)
    {
        // Dos à un mur : elle se rapproche tout de suite, puis recule à 2 m/s après 0,3 s
        await b.Placer(new Vector3(-20f, 0f, 41f), 90f);
        b.Vue.Orienter(0f, 5f);
        b.Appuyer(Key.LeftAlt); await b.Image(2); b.Relacher(Key.LeftAlt);
        b.Appuyer(Key.D);
        // Il longe la rangée de poteaux, qui passent entre lui et la caméra
        int allers = 0; float precedente = b.Vue.Distance, sens = 0f, extreme = precedente;
        for (int i = 0; i < 540; i++)
        {
            await b.Image();
            float d = b.Vue.Distance;
            if (Mathf.Abs(d - extreme) > 0.25f) { float s = Mathf.Sign(d - extreme); if (sens != 0f && s != sens) allers++; sens = s; extreme = d; }
            else if (sens != 0f && Mathf.Sign(d - extreme) == sens) extreme = d;
        }
        b.Vrai("devant 8 poteaux, pas d'accordéon", allers <= 2, $"{allers} changements de sens");
        await b.Taper(Key.LeftAlt);

        // Ruelle de 1,5 m : resserrée avant d'y entrer
        await b.Placer(new Vector3(-20f, 0f, 54f));
        b.Appuyer(Key.W);
        await b.Jusqua(() => b.Pos.z > 60f, 5f);
        float x = Mathf.Abs(b.Joueur.transform.InverseTransformPoint(b.Oeil.transform.position).x);
        b.Vrai("dans la ruelle : resserrée en y entrant", b.Vue.DansUneRuelle && b.Vue.Distance < 1.75f && x < 0.2f, $"distance {b.Vue.Distance:0.00}, décalage {x:0.00}");
        await b.Jusqua(() => b.Pos.z > 76f, 8f);
        b.Egal("sortie de la ruelle : distance normale", b.Vue.Distance, 2.55f, 0.1f);

        // Mur collé à l'épaule droite : elle passe à gauche, et ne revient qu'après une seconde de place libre
        await b.Placer(new Vector3(0.1f, 0f, 62f));
        await b.Attendre(0.6f);
        b.Vrai("mur à droite : épaule gauche", b.Vue.Epaule < -0.9f, b.Vue.Epaule.ToString("0.00"));
        b.Appuyer(Key.W); await b.Jusqua(() => b.Pos.z > 71.5f, 5f); await b.Attendre(0.35f);
        b.Vrai("pas de retour immédiat", b.Vue.Epaule < 0f, b.Vue.Epaule.ToString("0.00"));
        await b.Attendre(1.6f);
        b.Vrai("retour après une seconde", b.Vue.Epaule > 0.9f, b.Vue.Epaule.ToString("0.00"));
    }

    [Essai(G, 33)]
    public static async Awaitable RuellesAuHasard(Banc b)
    {
        // 10 minutes de jeu au hasard dans les ruelles : jamais de caméra dans un mur ni derrière un mur
        await b.Placer(new Vector3(-60f + 0.3f, 0f, 20f - 11f));
        Time.captureDeltaTime = 1f / 30f;
        var hasard = new System.Random(7);
        var touches = new[] { Key.W, Key.A, Key.S, Key.D };
        int dansUnMur = 0, derriere = 0, sorties = 0, n = 0;
        float yaw = 0f, vitesseYaw = 0f, pitch = 0f;
        float fin = Time.time + 600f;
        while (Time.time < fin)
        {
            if (n % 25 == 0)
            {
                b.ToutRelacher();
                b.Appuyer(touches[hasard.Next(4)]);
                if (hasard.Next(2) == 0) b.Appuyer(touches[hasard.Next(4)]);
                if (hasard.Next(3) == 0) b.Appuyer(Key.LeftShift);
                if (hasard.Next(6) == 0) b.Appuyer(Key.LeftCtrl);
                vitesseYaw = (float)(hasard.NextDouble() * 2 - 1) * 320f;
                pitch = (float)hasard.NextDouble() * 110f - 60f;
            }
            yaw += vitesseYaw * Time.deltaTime;
            b.Vue.Orienter(yaw, Mathf.MoveTowards(b.Vue.Pitch, pitch, 5f));
            await b.Image();
            n++;
            Vector3 oeil = b.Oeil.transform.position, tete = b.Pos + Vector3.up * Mathf.Min(1.5f, b.Moteur.Hauteur - 0.25f);
            if (Dedans(oeil, b)) dansUnMur++;
            if (Physics.Linecast(tete, oeil, out var h, ~0, QueryTriggerInteraction.Ignore) && !h.collider.transform.IsChildOf(b.Joueur.transform)) derriere++;
            if (Mathf.Abs(b.Pos.x + 60f) > 14f || Mathf.Abs(b.Pos.z - 20f) > 14f || b.Pos.y < -0.5f) { sorties++; await b.Placer(new Vector3(-59.7f, 0f, 9f)); Time.captureDeltaTime = 1f / 30f; }
        }
        b.Vrai("jamais dans un mur", dansUnMur == 0, $"{dansUnMur} images sur {n}");
        b.Vrai("jamais séparée du personnage par un mur", derriere <= n / 1000, $"{derriere} images sur {n}");
        b.Note($"{sorties} sorties par la porte des ruelles");
    }

    private static bool Dedans(Vector3 p, Banc b)
    {
        foreach (var c in Physics.OverlapSphere(p, 0.05f, ~0, QueryTriggerInteraction.Ignore))
            if (!c.transform.IsChildOf(b.Joueur.transform)) return true;
        return false;
    }
}
