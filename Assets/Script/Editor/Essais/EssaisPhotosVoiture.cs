using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Photos du conducteur dans la voiture, vues de l'habitacle (Logs/Photos). Lancées seulement si on demande « PhotosVoiture ».</summary>
public static partial class EssaisPhotosVoiture
{
    private const string G = "PhotosVoiture";

    /// <summary>Vues de l'habitacle, repère de la voiture : depuis, vers, champ.</summary>
    internal static readonly (Vector3 de, Vector3 vers, float champ)[] Vues =
    {
        (new Vector3(0.62f, 1.10f, -0.10f), new Vector3(-0.37f, 0.80f, 0.05f), 72f),   // siège passager
        (new Vector3(-0.30f, 1.16f, 0.50f), new Vector3(-0.37f, 0.80f, -0.25f), 78f),  // depuis le pare-brise
        (new Vector3(-0.37f, 1.22f, -0.12f), new Vector3(-0.37f, 0.78f, 0.35f), 78f),  // ses yeux
        (new Vector3(-1.75f, 1.05f, 0.05f), new Vector3(-0.37f, 0.80f, 0.0f), 50f),    // vitre conducteur
        (new Vector3(0.05f, 0.62f, 0.25f), new Vector3(-0.40f, 0.33f, 0.68f), 70f),    // pieds
        (new Vector3(-0.10f, 1.02f, 0.10f), new Vector3(-0.37f, 0.80f, 0.32f), 62f),   // mains
        (new Vector3(-0.66f, 0.98f, 0.12f), new Vector3(-0.56f, 0.80f, 0.30f), 55f),   // 6 : main gauche, de dessus
        (new Vector3(-0.38f, 0.95f, 0.36f), new Vector3(-0.56f, 0.80f, 0.29f), 55f),   // 7 : main gauche, du tableau de bord
        (new Vector3(0.02f, 0.98f, 0.14f), new Vector3(-0.18f, 0.80f, 0.30f), 55f),    // 8 : main droite, de dessus
        (new Vector3(-0.02f, 0.74f, 0.52f), new Vector3(-0.18f, 0.80f, 0.29f), 60f),   // 9 : main droite, de devant
        (new Vector3(-0.05f, 0.42f, 0.40f), new Vector3(-0.40f, 0.28f, 0.68f), 70f),   // 10 : pieds, de près
        (new Vector3(-0.62f, 0.50f, 0.35f), new Vector3(-0.38f, 0.27f, 0.70f), 75f),   // 11 : pieds, de l'autre côté
        (new Vector3(0.45f, 0.80f, -0.25f), new Vector3(-0.37f, 0.72f, -0.25f), 62f),  // 12 : dos contre le siège
        (new Vector3(-0.30f, 1.24f, -0.02f), new Vector3(-0.37f, 0.78f, 0.27f), 82f),  // 13 : le volant de dessus
        (new Vector3(0.36f, 0.98f, 0.02f), new Vector3(-0.03f, 0.68f, 0.18f), 55f),    // 14 : levier, du siège passager
        (new Vector3(-0.02f, 1.18f, -0.22f), new Vector3(-0.04f, 0.62f, 0.14f), 62f),  // 15 : levier et frein à main, de dessus
        (new Vector3(0.30f, 0.78f, 0.24f), new Vector3(0f, 0.69f, 0.20f), 50f),        // 16 : pommeau, de tout près
    };

    /// <summary>Lumière d'appoint dans l'habitacle, pour les photos seulement.</summary>
    internal static void Eclairer(Habitacle h)
    {
        foreach (var p in new[] { new Vector3(0.1f, 1.2f, -0.1f), new Vector3(-0.3f, 0.55f, 0.35f), new Vector3(-0.75f, 1.1f, 0.2f) })
        {
            var l = new GameObject("Lampe des photos").AddComponent<Light>();
            l.transform.SetParent(h.transform, false);
            l.transform.localPosition = p;
            (l.type, l.range, l.intensity, l.shadows) = (LightType.Point, 2.5f, 0.6f, LightShadows.None);
        }
    }

    internal static void Cabine(Banc b, Habitacle h, params int[] vues)
    {
        foreach (int i in vues)
            b.PhotoMonde(h.transform.TransformPoint(Vues[i].de), h.transform.TransformPoint(Vues[i].vers), Vues[i].champ);
    }

    internal static async Awaitable<Habitacle> AuVolant(Banc b)
    {
        await b.Placer(new Vector3(-20f, 0f, 0f));
        var h = await EssaisVoiture.Auto(b);
        b.Joueur.GetComponent<PlayerVehicleInteraction>().MonterToutDeSuite(h.GetComponent<EnterableVehicle>());
        await b.Image(20);
        Eclairer(h);
        return h;
    }

    /// <summary>Suite de photos de l'habitacle pendant que le jeu continue.</summary>
    internal static async Awaitable Film(Banc b, Habitacle h, string nom, int images, float pas, int vue, int parLigne = 6, int l = 330, int haut = 270)
    {
        b.OuvrirPlanche(l, haut, parLigne, (images + parLigne - 1) / parLigne);
        for (int i = 0; i < images; i++)
        {
            await b.FinImage();
            Cabine(b, h, vue);
            if (i < images - 1) await b.Attendre(pas);
        }
        b.FermerPlanche(nom);
    }

    [Essai(G, 503)]
    public static async Awaitable Penche(Banc b)
    {
        var h = await AuVolant(b);
        b.OuvrirPlanche(420, 380, 4, 2);
        Eclairer(h);
        async Awaitable Deux() { await b.FinImage(); Cabine(b, h, 1, 0); }
        b.Appuyer(Key.W); await b.Attendre(1.2f); await Deux();
        await b.Jusqua(() => h.Conduite.VitesseKmh > 50f, 10f); b.Relacher(Key.W);
        b.Appuyer(Key.D); await b.Attendre(0.9f); await Deux();
        b.Relacher(Key.D); b.Appuyer(Key.A); await b.Attendre(1.3f); await Deux();
        b.Relacher(Key.A); await b.Attendre(0.4f); b.Appuyer(Key.S); await b.Attendre(0.35f); await Deux();
        b.FermerPlanche("penche");
        EssaisVoiture.Ranger(b, h);
    }

    [Essai(G, 501)]
    public static async Awaitable Volant(Banc b)
    {
        var h = await AuVolant(b);
        b.Appuyer(Key.D);
        await Film(b, h, "volant_droite", 18, 0.05f, 13);
        await b.Attendre(0.3f);
        b.Relacher(Key.D); b.Appuyer(Key.A);
        await Film(b, h, "volant_gauche", 24, 0.066f, 13);
        b.ToutRelacher();
        await Film(b, h, "volant_retour", 12, 0.07f, 13);
        EssaisVoiture.Ranger(b, h);
    }

    [Essai(G, 500)]
    public static async Awaitable Assis(Banc b)
    {
        var h = await AuVolant(b);
        await b.FinImage();
        var corps = b.Joueur.GetComponent<CorpsConducteur>();
        for (int c = 0; c < 2; c++)
        {
            var br = corps.Corps.Bras[c]; var j = corps.Corps.Jambes[c];
            b.Note($"côté {c} : coude {Vector3.Angle(br.haut.position - br.milieu.position, br.bas.position - br.milieu.position):0}°, genou {Vector3.Angle(j.haut.position - j.milieu.position, j.bas.position - j.milieu.position):0}°, siège {corps.Siege:0.00} m, dossier {corps.Dossier:0}°, volant {h.ProfondeurVolant*100f:0} cm, manque {corps.Mains[c].Manque*100f:0.0} cm, doigts {string.Join(" ", System.Linq.Enumerable.Select(corps.Mains[c].Actuelle.doigts, x => x.ToString("0")))}");
        }
        b.OuvrirPlanche(560, 420, 3, 4);
        Cabine(b, h, 0, 1, 2, 3, 12, 5, 6, 7, 8, 9, 10, 11);
        b.FermerPlanche("assis");
        EssaisVoiture.Ranger(b, h);
    }
}
