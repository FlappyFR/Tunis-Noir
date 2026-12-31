using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Planches de photos des gestes en jeu (Logs/Photos). Lancées seulement si on demande le groupe « Photos ».</summary>
public static class EssaisPhotos
{
    private const string G = "Photos";

    [Essai(G, 900)]
    public static async Awaitable PhotosAllures(Banc b)
    {
        await b.Placer(Vector3.zero);
        b.Appuyer(Key.W);
        await b.Film("depart_trot", 16, 0.06f);
        await b.Attendre(1f);
        b.Relacher(Key.W);
        await b.Film("arret_trot", 16, 0.08f);
        await b.Placer(Vector3.zero);
        await b.Taper(Key.LeftAlt);
        b.Appuyer(Key.W);
        await b.Film("depart_marche", 16, 0.08f);
        await b.Attendre(1f);
        b.Relacher(Key.W);
        await b.Film("arret_marche", 16, 0.09f);
        await b.Taper(Key.LeftAlt);
        await b.Placer(Vector3.zero);
        b.Appuyer(Key.LeftShift, Key.W);
        await b.Attendre(2f);
        b.Relacher(Key.W, Key.LeftShift);
        await b.Film("arret_sprint", 16, 0.09f);
    }

    [Essai(G, 901)]
    public static async Awaitable PhotosAccroupi(Banc b)
    {
        await b.Placer(Vector3.zero);
        await b.Taper(Key.C);
        await b.Film("accroupir", 8, 0.06f);
        b.Appuyer(Key.W);
        await b.Film("accroupi_marche", 16, 0.11f);
        b.Appuyer(Key.LeftShift);
        await b.Attendre(0.4f);
        await b.Film("accroupi_rapide", 8, 0.11f);
        b.ToutRelacher();
        await b.Taper(Key.C);
    }

    [Essai(G, 902)]
    public static async Awaitable PhotosVisee(Banc b)
    {
        await b.Armer();
        b.ClicDroit(true); await b.Attendre(0.8f);
        int i = 0;
        foreach (var t in new[] { new[] { Key.W }, new[] { Key.W, Key.D }, new[] { Key.D }, new[] { Key.S, Key.D }, new[] { Key.S }, new[] { Key.S, Key.A }, new[] { Key.A }, new[] { Key.W, Key.A } })
        {
            b.ToutRelacher(); b.ClicDroit(true); b.Appuyer(t); await b.Attendre(0.8f);
            await b.Film("visee_" + i++, 8, 0.15f, 35f);
        }
        b.ToutRelacher();
        await b.Placer(Vector3.zero);
        await b.Film("visee_repos", 1, 0f, 30f, 3f, 1, 500);
        b.Appuyer(Key.W); await b.Attendre(1f);
        await b.Film("arme_trot", 8, 0.09f);
        b.ToutRelacher();
    }

    // ------------------------------------------------------------------
    // Sauts et chutes
    // ------------------------------------------------------------------

    private static async Awaitable Sauts(Banc b, string nom, Vector3 depart, float elan, bool sprint, float doublet, int images, float pas, Key touche = Key.Space, float distance = 4.6f)
    {
        await b.Placer(depart);
        if (b.Inventaire.CaseEnMain != 0) { b.Inventaire.Choisir(0); await b.Attendre(1f); }
        if (elan > 0f) { b.Appuyer(Key.W); if (sprint) b.Appuyer(Key.LeftShift); await b.Attendre(elan); }
        if (touche == Key.Space) b.Appuyer(Key.Space); else await b.Jusqua(() => !b.Moteur.AuSol, 3f);
        var film = b.Film(nom, images, pas, 90f, distance, 8, 230, 0.9f, 34f);
        if (doublet > 0f) { await b.Image(2); b.Relacher(Key.Space); await b.Attendre(doublet - 0.034f); b.Appuyer(Key.Space); await b.Image(2); b.Relacher(Key.Space); }
        await film;
        b.ToutRelacher();
    }

    [Essai("PhotosSaut", 400)] public static async Awaitable SautSurPlace(Banc b) => await Sauts(b, "saut_place", Vector3.zero, 0f, false, 0f, 16, 0.07f);
    [Essai("PhotosSaut", 401)] public static async Awaitable SautEnSprint(Banc b) => await Sauts(b, "saut_sprint", Vector3.zero, 1f, true, 0f, 16, 0.06f);
    [Essai("PhotosSaut", 402)] public static async Awaitable SautAgressifPhotos(Banc b) => await Sauts(b, "saut_agressif", Vector3.zero, 1f, true, 0.12f, 24, 0.06f);
    [Essai("PhotosSaut", 403)] public static async Awaitable Chute2m(Banc b) => await Sauts(b, "chute_2m", new Vector3(108f, 2.02f, 6.2f), 0.3f, false, 0f, 16, 0.08f, Key.None);
    [Essai("PhotosSaut", 404)] public static async Awaitable Chute2mTrot(Banc b) => await Sauts(b, "chute_2m_trot", new Vector3(108f, 2.02f, 2f), 0.5f, false, 0f, 16, 0.07f, Key.None);
    [Essai("PhotosSaut", 405)] public static async Awaitable Chute4mRoulade(Banc b) => await Sauts(b, "chute_4m_roulade", new Vector3(116f, 4.02f, -4f), 0.8f, true, 0f, 24, 0.08f, Key.None);
    [Essai("PhotosElan", 411)]
    public static async Awaitable ElanApresRoulade(Banc b)
    {
        await b.Placer(new Vector3(116f, 4.02f, 6.4f));
        if (b.Inventaire.CaseEnMain != 0) { b.Inventaire.Choisir(0); await b.Attendre(1f); }
        b.Appuyer(Key.W); await b.Jusqua(() => !b.Moteur.AuSol, 3f); b.Relacher(Key.W);
        await b.Film("elan_sans_course", 32, 0.075f, 90f, 4.6f, 8, 230, 0.9f, 34f);
        await b.Placer(Vector3.zero);
        b.Appuyer(Key.W); b.Appuyer(Key.LeftShift); await b.Attendre(1f);
        await b.Taper(Key.Space); await b.Attendre(0.08f); await b.Taper(Key.Space);
        await b.Jusqua(() => b.Joueur.GetComponent<SautAgressif>().EnRoulade, 2f);
        b.ToutRelacher();
        await b.Film("elan_course", 24, 0.075f, 90f, 4.6f, 8, 230, 0.9f, 34f);
    }

    [Essai("PhotosSaut", 407)]
    public static async Awaitable Chute4mPres(Banc b)
    {
        await b.Placer(new Vector3(116f, 4.02f, 6.4f));
        if (b.Inventaire.CaseEnMain != 0) { b.Inventaire.Choisir(0); await b.Attendre(1f); }
        b.Appuyer(Key.W); await b.Jusqua(() => !b.Moteur.AuSol, 3f); b.Relacher(Key.W);
        await b.Attendre(0.52f);
        await b.Film("chute_4m_pres", 12, 0.05f, 60f, 3.4f, 6, 300, 0.7f, 34f);
    }

    [Essai("PhotosSaut", 408)]
    public static async Awaitable Muret(Banc b)
    {
        await b.Placer(new Vector3(90f, 0f, 7.2f));
        if (b.Inventaire.CaseEnMain != 0) { b.Inventaire.Choisir(0); await b.Attendre(1f); }
        b.Appuyer(Key.W); b.Appuyer(Key.LeftShift);
        await b.Jusqua(() => b.Pos.z > 15f, 3f);
        b.Appuyer(Key.Space); await b.Image(2); b.Relacher(Key.Space); await b.Attendre(0.07f); b.Appuyer(Key.Space); await b.Image(2); b.Relacher(Key.Space);
        await b.Jusqua(() => b.Etats.Nom == "Appui sur l'obstacle", 1.5f);
        await b.Film("muret_pres", 12, 0.08f, 115f, 3.2f, 6, 300, 0.9f, 34f);
        b.ToutRelacher();
    }

    [Essai("PhotosSaut", 409)]
    public static async Awaitable MurHaut(Banc b)
    {
        await b.Placer(new Vector3(82f, 0f, 7.2f));
        if (b.Inventaire.CaseEnMain != 0) { b.Inventaire.Choisir(0); await b.Attendre(1f); }
        b.Appuyer(Key.W); b.Appuyer(Key.LeftShift);
        await b.Jusqua(() => b.Pos.z > 15.5f, 3f);
        b.Appuyer(Key.Space); await b.Image(2); b.Relacher(Key.Space); await b.Attendre(0.07f); b.Appuyer(Key.Space); await b.Image(2); b.Relacher(Key.Space);
        await b.Jusqua(() => b.Etats.Nom == "Trébuchement", 1.5f);
        await b.Film("mur_pres", 12, 0.08f, 150f, 4f, 6, 300, 0.9f, 34f);
        b.ToutRelacher();
    }

    [Essai("PhotosSaut", 406)]
    public static async Awaitable Chute4m(Banc b)
    {
        await b.Placer(new Vector3(116f, 4.02f, 6.4f));
        b.Appuyer(Key.W); await b.Jusqua(() => !b.Moteur.AuSol, 3f); b.Relacher(Key.W);
        await b.Attendre(0.3f);
        await b.Film("chute_4m", 16, 0.12f, 60f, 4.4f, 8, 230, 0.9f, 34f);
    }
}
