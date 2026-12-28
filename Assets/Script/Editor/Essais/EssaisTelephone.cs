using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

/// <summary>Le téléphone (docs/TELEPHONE.md) : l'objet en main, les touches, les interruptions.</summary>
public static class EssaisTelephone
{
    private const string G = "Telephone";
    private static readonly Vector3 B = new Vector3(-140f, 0f, -140f);

    private static Telephone T(Banc b) => b.Joueur.GetComponent<Telephone>();

    private static async Awaitable Neuf(Banc b, Vector3 ou = default)
    {
        b.ToutRelacher();
        await b.Placer(ou == default ? B : ou);
        GensDEssai.Vider();
        Affrontement.Oublier();
        if (b.Inventaire.CaseVoulue != 0) b.Inventaire.Choisir(0);
        T(b).Ranger(true);
        await b.Jusqua(() => T(b).Main.Actuelle == TelephoneEnMain.Etape.Range && b.Inventaire.CaseEnMain == 0, 2f);
        await b.Attendre(0.3f);
    }

    // Photos du geste et de la main, à regarder
    [Essai(G, 420)]
    public static async Awaitable PhotosDeLaMain(Banc b)
    {
        await Neuf(b);
        var tel = T(b);
        b.OuvrirPlanche(560, 560, 4, 3);
        void Vue(float azimut, float distance, float hauteur, float vise, float champ)
        {
            Vector3 p = b.Pos, d = Quaternion.Euler(0f, b.Yaw + azimut, 0f) * Vector3.forward;
            b.PhotoMonde(p + d * distance + Vector3.up * hauteur, p + Vector3.up * vise, champ);
        }
        tel.Sortir();
        for (int i = 0; i < 4; i++)
        {
            float voulu = new[] { 0.12f, 0.26f, 0.36f, 0.5f }[i];
            float t0 = Time.time;
            while (tel.Main.Actuelle != TelephoneEnMain.Etape.Range && Time.time - debut(tel, b) < voulu && Time.time - t0 < 1f) await b.Image();
            await b.FinImage();
            Vue(-40f, 2.6f, 1.4f, 1.1f, 40f);
        }
        await b.Attendre(1f);
        await b.FinImage();
        Vector3 o = tel.Main.Objet.transform.position, avant = b.Joueur.transform.forward, droite = b.Joueur.transform.right;
        b.PhotoMonde(o + droite * 0.9f + Vector3.up * 0.1f, o + Vector3.up * 0.05f, 40f);       // profil droit
        b.PhotoMonde(o - droite * 0.7f + avant * 0.45f + Vector3.up * 0.05f, o, 32f);            // dos de la main
        b.PhotoMonde(o + tel.Main.Objet.transform.forward * -0.3f + Vector3.up * 0.0f, o, 48f);  // ce qu'il voit
        b.PhotoMonde(o + tel.Main.Objet.transform.forward * 0.4f, o, 40f);                        // de derrière le téléphone
        tel.Main.Toucher(new Vector2(0.15f, 0.12f), true);
        await b.Attendre(0.4f); await b.FinImage();
        o = tel.Main.Objet.transform.position;
        b.PhotoMonde(o + tel.Main.Objet.transform.forward * -0.3f, o, 40f);
        b.Note($"pouce en bas à gauche : {tel.Main.EcartDuPouce * 1000f:0} mm");
        tel.Main.Toucher(new Vector2(0.85f, 0.7f), true);
        await b.Attendre(0.4f); await b.FinImage();
        o = tel.Main.Objet.transform.position;
        b.PhotoMonde(o + tel.Main.Objet.transform.forward * -0.3f, o, 40f);
        b.Note($"pouce en haut à droite : {tel.Main.EcartDuPouce * 1000f:0} mm");
        Vue(-150f, 1.3f, 1.75f, 1.4f, 45f); // par-dessus l'épaule
        Vue(20f, 1.1f, 1.5f, 1.45f, 45f);
        b.FermerPlanche("telephone_main");
        var tete = b.Joueur.GetComponent<Squelette>().Tete.position;
        b.Note($"téléphone à {Vector3.Distance(o, tete + b.Joueur.transform.rotation * ReglagesTelephone.ParDefaut.yeux) * 100f:0} cm des yeux, main à {b.Joueur.GetComponent<MainsIK>().Mains[0].Manque * 100f:0.0} cm de sa place");
        b.Vrai("les doigts entourent le téléphone sans y entrer", tel.Main.DoigtsDedans < 0.002f, $"{tel.Main.DoigtsDedans * 1000f:0.0} mm");
        b.Vrai("la main atteint sa place", b.Joueur.GetComponent<MainsIK>().Mains[0].Manque < 0.02f);
    }

    // Cent fois : le sortir, le ranger, avec n'importe quoi au milieu
    [Essai(G, 421)]
    public static async Awaitable CentFoisLeTelephone(Banc b)
    {
        await Neuf(b);
        var tel = T(b);
        var hasard = new System.Random(7);
        int sorties = 0, coupes = 0, refus = 0;
        float mauvais = 0f;
        for (int i = 0; i < 100; i++)
        {
            await b.Taper(Key.F);
            if (tel.Ouvert) sorties++; else refus++;
            await b.Attendre((float)hasard.NextDouble() * 0.9f);
            switch (hasard.Next(8))
            {
                case 0: await b.Taper(Key.F); await b.Taper(Key.F); break;
                case 1: await b.Taper(Key.Space); await b.Attendre(0.5f); break;
                case 2: b.Appuyer(Key.W, Key.LeftShift); await b.Attendre(0.4f); b.Relacher(Key.W, Key.LeftShift); break;
                case 3: await b.Taper(Key.LeftCtrl); break;
                case 4: b.Etats.Demander(new Etat("Essai", Priorites.Choc) { PrendLeHaut = true, Duree = 0.3f, FinAutomatique = true }); coupes++; break;
                case 5: await b.Taper(Key.Backspace); break;
                case 6: b.Sante.RecevoirDegats(3f); b.Sante.RemettreANeuf(); Affrontement.Oublier(); break;
                default: break;
            }
            await b.Attendre((float)hasard.NextDouble() * 0.3f);
            tel.Ranger(hasard.Next(2) == 0);
            mauvais = Mathf.Max(mauvais, await b.Jusqua(() => tel.Main.Actuelle == TelephoneEnMain.Etape.Range, 2f));
            if (tel.Main.Visible || b.Etats.Haut != null) { b.Vrai($"tour {i} : le téléphone est rangé", false); return; }
            Affrontement.Oublier();
        }
        b.Note($"{sorties} sorties, {refus} refus, {coupes} gestes coupés");
        b.Vrai("100 fois : aucun blocage, aucun téléphone resté dans la main", mauvais < 0.6f && sorties > 80, $"rangé en {mauvais:0.00} s au plus");
        await b.Attendre(0.8f);
        b.Vrai("la main gauche est libre", b.Joueur.GetComponent<MainsIK>().Mains[0].Poids < 0.01f, b.Joueur.GetComponent<MainsIK>().Mains[0].Poids);
        b.Vrai("la vitesse n'est plus limitée", b.Moteur.VitesseMaximale == 0f);
    }

    [Essai(G, 422)]
    public static async Awaitable LesTouches(Banc b)
    {
        await Neuf(b);
        var tel = T(b);
        var recus = new System.Collections.Generic.List<(ActionTelephone a, float t)>();
        float depart = 0f;
        bool Noter(ActionTelephone a) { recus.Add((a, Time.time - depart)); return true; }
        tel.Intercepter = Noter;
        try
        {
            // Appuis pendant la sortie : gardés, exécutés à 0,6 s
            depart = Time.time;
            b.Appuyer(Key.F); await b.Image(); b.Relacher(Key.F);
            await b.Attendre(0.15f);
            await b.Taper(Key.DownArrow); await b.Taper(Key.Enter);
            await b.Jusqua(() => recus.Count >= 2, 2f);
            b.Vrai("un appui pendant la sortie est exécuté à 0,6 s, dans l'ordre", recus.Count == 2 && recus[0].a == ActionTelephone.Bas && recus[1].a == ActionTelephone.Valider && Mathf.Abs(recus[0].t - 0.6f) < 0.06f, recus.Count > 0 ? recus[0].t : -1f);
            // La flèche ne fait pas marcher
            Vector3 avant = b.Pos;
            b.Appuyer(Key.UpArrow); await b.Attendre(0.8f); b.Relacher(Key.UpArrow);
            b.Vrai("les flèches ne le font pas marcher", Vector3.Distance(avant, b.Pos) < 0.05f, Vector3.Distance(avant, b.Pos));
            b.Vrai("une flèche tenue se répète", recus.Count >= 5, recus.Count);
            // Il marche lentement avec ZQSD
            b.Appuyer(Key.W); await b.Attendre(1.5f);
            b.Egal("en marchant : 1,2 m/s", b.Moteur.VitesseSol, 1.2f, 0.08f);
            b.Vrai("téléphone toujours en main", tel.Ouvert);
            float mieux = 0f; bool leve = false;
            for (float t = 0f; t < 6f; t += Time.deltaTime) { leve |= tel.Main.LeveLesYeux; mieux += tel.Main.LeveLesYeux ? Time.deltaTime : 0f; await b.Image(); }
            b.Vrai("en marchant, il lève les yeux de temps en temps", leve && mieux < 2.5f, $"{mieux:0.0} s sur 6");
            b.Appuyer(Key.LeftShift); await b.Attendre(0.6f);
            b.Vrai("sprinter le range", !tel.Ouvert && b.Moteur.Allure == Allure.Sprint, b.Moteur.VitesseSol);
            b.ToutRelacher();
            await b.Attendre(1.2f);

            // Sans arme : clic droit = retour, clic gauche = valider
            recus.Clear();
            await b.Taper(Key.F); await b.Attendre(0.8f);
            b.ClicGauche(true); await b.Image(2); b.ClicGauche(false); await b.Image(2);
            b.ClicDroit(true); await b.Image(3); b.ClicDroit(false); await b.Image(2);
            b.Vrai("clic droit court : retour", recus.Exists(r => r.a == ActionTelephone.Retour));
            tel.Ranger(); await b.Attendre(0.6f);

            // Avec une arme
            await b.Armer();
            await b.Jusqua(() => b.Inventaire.CaseEnMain == 1 && b.Inventaire.Etape == InventaireArmes.EtapeChangement.Aucune, 3f);
            int balles = b.Arme.Etat.balles;
            // Le temps normal pour lever l'arme
            b.ClicDroit(true);
            float normal = await b.Jusqua(() => b.Posture.EstLevee && b.Posture.ViseeActive, 2f);
            b.ClicDroit(false); await b.Attendre(0.8f);
            await b.Taper(Key.F); await b.Jusqua(() => tel.Main.Pret, 2f);
            recus.Clear();
            bool levee = false;
            for (int k = 0; k < 6; k++)
            {
                b.ClicDroit(true); await b.Attendre(0.07f); levee |= b.Posture.Niveau > 0f; b.ClicDroit(false);
                for (int j = 0; j < 6; j++) { await b.Image(); levee |= b.Posture.Niveau > 0f; }
                b.ClicGauche(true); await b.Image(3); b.ClicGauche(false); await b.Image(3);
            }
            b.Vrai("six clics droits courts : six retours, l'arme ne bouge pas", recus.FindAll(r => r.a == ActionTelephone.Retour).Count == 6 && !levee, recus.FindAll(r => r.a == ActionTelephone.Retour).Count);
            b.Egal("six clics gauches : aucun tir", b.Arme.Etat.balles, balles);
            b.Vrai("le téléphone est toujours là", tel.Ouvert);
            b.OuvrirPlanche(560, 560, 3, 1);
            await b.FinImage();
            Vector3 o = b.Pos + Vector3.up * 1.2f, av = b.Joueur.transform.forward, dr = b.Joueur.transform.right;
            b.PhotoMonde(o + av * 2.2f - dr * 1.2f + Vector3.up * 0.2f, o, 40f);
            b.ClicDroit(true);
            float avecTelephone = await b.Jusqua(() => b.Posture.EstLevee && b.Posture.ViseeActive, 2f);
            await b.FinImage();
            b.PhotoMonde(o + av * 2.2f - dr * 1.2f + Vector3.up * 0.2f, o, 40f);
            await b.Attendre(0.3f); await b.FinImage();
            b.PhotoMonde(o + av * 2.2f - dr * 1.2f + Vector3.up * 0.2f, o, 40f);
            b.FermerPlanche("telephone_viser");
            b.Vrai("viser range le téléphone et lève l'arme, moins de 0,2 s de plus que d'habitude", !tel.Ouvert && avecTelephone - normal < 0.2f, $"{avecTelephone:0.00} s contre {normal:0.00} s");
            b.ClicDroit(false);
            await b.Attendre(0.6f);
            b.Vrai("puis il est rangé", tel.Main.Actuelle == TelephoneEnMain.Etape.Range && !tel.Main.Visible);
        }
        finally { tel.Intercepter = null; b.ToutRelacher(); if (b.Inventaire.CaseVoulue != 0) b.Inventaire.Choisir(0); }
        await b.Attendre(0.8f);
    }

    [Essai(G, 423)]
    public static async Awaitable TelephoneALaManette(Banc b)
    {
        await Neuf(b);
        var tel = T(b);
        var recus = new System.Collections.Generic.List<ActionTelephone>();
        tel.Intercepter = a => { recus.Add(a); return true; };
        try
        {
            bool epaule = b.Vue.EpauleDroite;
            await b.TaperBouton(GamepadButton.DpadRight);
            b.Vrai("flèche droite : il le sort", tel.Ouvert);
            await b.Jusqua(() => tel.Main.Pret, 2f);
            b.Vrai("la touche qui le sort ne bouge rien dans l'écran", recus.Count == 0, recus.Count);
            float vie = b.Sante.PointsDeVie;
            foreach (var (bouton, a) in new[] { (GamepadButton.DpadUp, ActionTelephone.Haut), (GamepadButton.DpadDown, ActionTelephone.Bas), (GamepadButton.DpadLeft, ActionTelephone.Gauche),
                                                (GamepadButton.DpadRight, ActionTelephone.Droite), (GamepadButton.South, ActionTelephone.Valider), (GamepadButton.East, ActionTelephone.Retour) })
            {
                recus.Clear();
                await b.TaperBouton(bouton);
                await b.Image(3);
                b.Vrai($"{bouton} : {a}, et rien d'autre", recus.Count == 1 && recus[0] == a && tel.Ouvert && b.Moteur.AuSol && b.Etats.Corps == null && b.Vue.EpauleDroite == epaule && !b.Sante.PoseUnBandage && !b.Vue.RegardLibre, string.Join(",", recus));
            }
            // Le stick droit tourne toujours la caméra, le gauche fait marcher
            float yaw = b.Vue.Yaw;
            b.Sticks(new Vector2(0f, 1f), new Vector2(0.8f, 0f)); await b.Attendre(0.7f); b.Sticks(default);
            b.Vrai("stick droit : la caméra tourne ; stick gauche : il marche", Mathf.Abs(Mathf.DeltaAngle(yaw, b.Vue.Yaw)) > 15f && tel.Ouvert);
            b.Bouton(GamepadButton.East, true); await b.Attendre(0.55f);
            b.Vrai("B maintenu : il le range", !tel.Ouvert);
            b.Bouton(GamepadButton.East, false);
            await b.Attendre(0.6f);
            b.Vrai("rangé, les boutons reprennent leur rôle", !CommandesTelephone.Actif);
            // Depuis LA_RUE_REAGIT, la flèche salue quand il a les mains vides ; une arme sortie, elle change d'épaule
            await b.TaperBouton(GamepadButton.DpadLeft); await b.Image(2);
            b.Vrai("flèche gauche, mains vides : il salue, l'épaule ne bouge pas", b.Vue.EpauleDroite == epaule);
            await b.Attendre(1f); await b.Armer(); await b.Attendre(0.3f); await b.TaperBouton(GamepadButton.DpadLeft); await b.Image(2);
            b.Vrai("flèche gauche, arme sortie : l'épaule change", b.Vue.EpauleDroite != epaule);
            await b.TaperBouton(GamepadButton.DpadLeft); await b.Image(2); b.Inventaire.Choisir(0); await b.Attendre(0.8f);
        }
        finally { tel.Intercepter = null; b.ToutRelacher(); }
    }

    // Ce qui le range, ce qui le refuse
    [Essai(G, 424)]
    public static async Awaitable LesInterruptions(Banc b)
    {
        await Neuf(b);
        var tel = T(b);
        async Awaitable Ouvrir() { await b.Jusqua(() => tel.Main.Actuelle == TelephoneEnMain.Etape.Range, 1f); Affrontement.Oublier(); tel.Sortir(); await b.Jusqua(() => tel.Main.Pret, 2f); }
        await Ouvrir();
        await b.Taper(Key.LeftCtrl); await b.Attendre(0.6f);
        b.Vrai("accroupi : il le garde", tel.Ouvert && b.Moteur.EstAccroupi);
        await b.Taper(Key.LeftCtrl); await b.Attendre(0.4f);
        b.Sante.RecevoirDegats(5f); await b.Image(2);
        b.Vrai("touché : il le range", !tel.Ouvert);
        await b.Attendre(0.4f);
        b.Vrai("et refuse de le sortir en se battant", !tel.Sortir() && tel.Refus.Contains("combat"), tel.Refus);
        b.Sante.RemettreANeuf();
        await Ouvrir();
        await b.Taper(Key.Space); await b.Image(3);
        b.Vrai("sauter le range", !tel.Ouvert);
        await b.Jusqua(() => !b.Moteur.AuSol, 0.6f);
        b.Vrai("refusé en l'air", !tel.Sortir(), tel.Refus);
        await b.Jusqua(() => b.Moteur.AuSol && b.Etats.Corps == null, 2f);
        await b.Attendre(0.3f);
        await b.Armer();
        b.Inventaire.Choisir(0); await b.Attendre(1.2f);
        await Ouvrir();
        b.Inventaire.Choisir(1); await b.Attendre(1.2f);
        b.Vrai("prendre une arme dans la main droite : il garde le téléphone", tel.Ouvert);
        b.Appuyer(Key.Tab); await b.Jusqua(() => b.Joueur.GetComponent<RoueDesArmes>().Ouverte, 3f); await b.Image(2);
        b.Vrai("ouvrir la roue des armes le range", !tel.Ouvert);
        b.Relacher(Key.Tab);
        b.Inventaire.Choisir(0); await b.Attendre(0.8f);
        // La nuit, l'écran éclaire son visage
        var soleil = RenderSettings.sun;
        var (ambiance, mode, ciel, fond, force) = (RenderSettings.ambientLight, RenderSettings.ambientMode, RenderSettings.ambientIntensity, b.Oeil.clearFlags, RenderSettings.reflectionIntensity);
        try
        {
            if (soleil != null) soleil.enabled = false;
            (RenderSettings.ambientMode, RenderSettings.ambientLight, RenderSettings.reflectionIntensity) = (UnityEngine.Rendering.AmbientMode.Flat, new Color(0.012f, 0.014f, 0.02f), 0.05f);
            await Ouvrir(); await b.Attendre(0.5f); await b.FinImage();
            b.OuvrirPlanche(700, 700, 2, 1);
            Vector3 o = b.Joueur.GetComponent<Squelette>().Tete.position, av = b.Joueur.transform.forward, dr = b.Joueur.transform.right;
            b.PhotoMonde(o + av * 1.1f - dr * 0.7f, o + av * 0.15f - Vector3.up * 0.1f, 40f);
            b.PhotoMonde(o - av * 0.75f + dr * 0.45f + Vector3.up * 0.3f, o + av * 0.3f - Vector3.up * 0.12f, 45f);
            b.FermerPlanche("telephone_nuit");
        }
        finally
        {
            if (soleil != null) soleil.enabled = true;
            (RenderSettings.ambientLight, RenderSettings.ambientMode, RenderSettings.ambientIntensity, RenderSettings.reflectionIntensity) = (ambiance, mode, ciel, force);
        }
        tel.Ranger(); await b.Attendre(0.6f);
        b.Vrai("rangé : aucune lumière, aucun objet", !tel.Main.Visible);
    }

    // Le regard : quelqu'un qui vient vers lui passe avant l'écran. Et n'importe qui peut tenir un téléphone.
    [Essai(G, 425)]
    public static async Awaitable LesAutres(Banc b)
    {
        await Neuf(b);
        var tel = T(b);
        var passant = GensDEssai.Blessable(B + new Vector3(0f, 0f, 7f), 180f, "Vient vers lui", 0.6f);
        passant.TryGetComponent<PedestrianAI>(out var ia);
        if (ia != null) ia.enabled = false;
        await b.Attendre(0.5f);
        tel.Sortir(); await b.Attendre(1.2f);
        b.Vrai("personne ne bouge : il regarde l'écran", !tel.Main.LeveLesYeux);
        var m = passant.GetComponent<MoteurDeplacement>();
        float t0 = Time.time, vu = -1f, distance = 0f;
        while (Time.time - t0 < 5f && Vector3.Distance(passant.transform.position, b.Pos) > 1.4f)
        {
            m.Ordonner((b.Pos - passant.transform.position).normalized, Allure.Marche);
            if (vu < 0f && tel.Main.LeveLesYeux) { vu = Time.time - t0; distance = Vector3.Distance(passant.transform.position, b.Pos); }
            await b.Image();
        }
        m.Arreter();
        b.Vrai("quelqu'un marche vers lui : il lève les yeux", vu >= 0f, $"à {distance:0.0} m");
        await b.Attendre(1.5f);
        b.Vrai("puis il revient à l'écran", !tel.Main.LeveLesYeux);
        tel.Ranger();
        var sien = passant.gameObject.AddComponent<TelephoneEnMain>();
        b.Vrai("un passant sort son téléphone", sien.Sortir());
        await b.Attendre(1.2f); await b.FinImage();
        b.OuvrirPlanche(700, 700, 2, 1);
        Vector3 o = passant.transform.position + Vector3.up * 1.35f, av = passant.transform.forward, dr = passant.transform.right;
        b.PhotoMonde(o + av * 1.5f - dr * 0.9f, o, 42f);
        b.PhotoMonde(sien.Objet.transform.position - sien.Objet.transform.forward * 0.3f, sien.Objet.transform.position, 45f);
        b.FermerPlanche("telephone_passant");
        b.Vrai("ses doigts l'entourent aussi", sien.DoigtsDedans < 0.002f && passant.GetComponent<MainsIK>().Mains[0].Manque < 0.02f);
        sien.Ranger(); await b.Attendre(0.6f);
        b.Vrai("et il le range", sien.Actuelle == TelephoneEnMain.Etape.Range);
        GensDEssai.Vider();
    }

    private static float departDuTest;
    private static float debut(Telephone t, Banc b) { if (t.Main.Actuelle == TelephoneEnMain.Etape.Range) departDuTest = Time.time; return b.Joueur.GetComponent<GestionnaireEtats>().Haut is { } e ? e.Commence : Time.time; }
}
