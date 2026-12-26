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
}
