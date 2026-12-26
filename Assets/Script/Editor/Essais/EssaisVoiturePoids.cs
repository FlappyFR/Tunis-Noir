using UnityEngine;
using UnityEngine.InputSystem;

public static partial class EssaisVoiture
{
    // Direction du haut du dos dans la voiture : x = penché à droite, y = vers l'avant, en degrés par rapport à la posture de départ
    private static Vector2 Dos(Habitacle h, CorpsConducteur corps)
    {
        Vector3 d = h.transform.InverseTransformDirection(corps.Corps.Colonne[corps.Corps.Colonne.Length - 1].up);
        return new Vector2(Mathf.Atan2(d.x, d.y), Mathf.Atan2(d.z, d.y)) * Mathf.Rad2Deg;
    }

    private static Vector2 Tete(Habitacle h, CorpsConducteur corps)
    {
        Vector3 f = h.transform.InverseTransformDirection(corps.Corps.Tete.rotation * Quaternion.Inverse(corps.Corps.Repos(corps.Corps.Tete)) * Vector3.forward);
        return new Vector2(Mathf.Atan2(f.x, f.z), Mathf.Asin(f.y)) * Mathf.Rad2Deg;
    }

    private static readonly System.Collections.Generic.List<GameObject> blocs = new System.Collections.Generic.List<GameObject>();
    /// <summary>Ajoute un obstacle fixe, retiré par Ranger.</summary>
    internal static GameObject Bloc(Vector3 centre, Vector3 taille, Quaternion rotation)
    {
        var o = GameObject.CreatePrimitive(PrimitiveType.Cube);
        o.name = "Obstacle d'essai";
        o.transform.SetPositionAndRotation(centre, rotation);
        o.transform.localScale = taille;
        blocs.Add(o);
        Physics.SyncTransforms();
        return o;
    }

    internal static async Awaitable Lancer(Banc b, Habitacle h, float kmh)
    {
        b.Appuyer(Key.W);
        await b.Jusqua(() => h.Conduite.VitesseKmh > kmh, 14f);
        b.Relacher(Key.W);
    }

    [Essai("Poids", 130)]
    public static async Awaitable Poids(Banc b)
    {
        var (h, corps) = await AuVolant(b);
        var poids = b.Joueur.GetComponent<PoidsConducteur>();
        await b.Attendre(0.6f); await b.FinImage();
        Vector2 repos = Dos(h, corps);

        // Virage
        await Lancer(b, h, 45f);
        b.Appuyer(Key.D);
        float a = 0f, penche = 0f; int n = 0; float retard = -1f, t = 0f;
        for (int i = 0; i < 100; i++)
        {
            await b.FinImage(); t += Time.deltaTime;
            float lat = h.Conduite.AccelerationLaterale;
            if (retard < 0f && lat > 2.5f) retard = t;
            if (i > 60) { a += lat; penche += Dos(h, corps).x - repos.x; n++; }
        }
        a /= n; penche /= n;
        b.Note($"virage à droite, {a:0.0} m/s² : dos penché de {penche:0.0}°");
        b.Vrai("en virage, le corps part vers l'extérieur, 1,2° par m/s²", a > 2f && penche < 0f && Mathf.Abs(Mathf.Min(9f, a * 1.2f) + penche) < 1.6f, $"{a * 1.2f:0.0}° attendus");
        b.Relacher(Key.D);
        await b.Attendre(1.3f); await b.FinImage();
        b.Vrai("puis il se redresse", Mathf.Abs(Dos(h, corps).x - repos.x - corps.Allonge.z) < 1.5f, $"{Dos(h, corps).x - repos.x:0.0}°, dont {corps.Allonge.z:0.0}° pour atteindre le levier");

        // Freinage, sans puis avec ceinture
        float[] pire = new float[2];
        for (int c = 0; c < 2; c++)
        {
            poids.Ceinture = c == 1;
            await Lancer(b, h, 60f);
            await b.Attendre(0.5f);
            b.Appuyer(Key.S);
            float decel = 0f, mains = 0f;
            for (int i = 0; i < 40; i++)
            {
                await b.FinImage();
                decel = Mathf.Min(decel, h.Conduite.AccelerationAvant);
                pire[c] = Mathf.Max(pire[c], Dos(h, corps).y - repos.y - corps.Allonge.x); // sans l'allonge vers le levier : il rétrograde
                for (int m = 0; m < 2; m++) if (b.Joueur.GetComponent<MainsVolant>().Etat(m) == MainsVolant.EtatMain.Tient && corps.Mains[m].Posee) mains = Mathf.Max(mains, MainAuVolant(h, corps, m));
            }
            b.Note($"freinage à {-decel:0.0} m/s² {(c == 1 ? "avec" : "sans")} ceinture : {pire[c]:0.0}° vers l'avant, mains à {mains * 100f:0.0} cm");
            b.Vrai($"freinage {(c == 1 ? "avec" : "sans")} ceinture : les mains restent au volant", mains < 0.015f);
            await b.Jusqua(() => h.Conduite.VitesseKmh < 1f, 3f);
            b.Relacher(Key.S);
            await b.Attendre(0.9f);
        }
        b.Vrai("au freinage, il part vers l'avant", pire[0] is > 3f and < 14f, $"{pire[0]:0.0}°");
        b.Vrai("la ceinture divise ce mouvement par deux", pire[1] < pire[0] * 0.65f, $"{pire[1]:0.0}°");
        poids.Ceinture = false;

        // Accélération : le dossier l'arrête
        b.Appuyer(Key.W);
        float dossier = 0f;
        for (int i = 0; i < 60; i++) { await b.FinImage(); dossier = Mathf.Min(dossier, Dos(h, corps).y - repos.y); }
        b.ToutRelacher();
        b.Vrai("à l'accélération, il s'enfonce à peine dans le dossier", dossier is < -0.4f and > -3.5f, $"{dossier:0.0}°");
        Ranger(b, h);
    }

    [Essai("Poids", 131)]
    public static async Awaitable Bosses(Banc b)
    {
        var (h, corps) = await AuVolant(b);
        var poids = b.Joueur.GetComponent<PoidsConducteur>();
        Vector3 p = h.transform.position, av = h.transform.forward;
        Bloc(p + av * 22f + Vector3.up * 0.04f, new Vector3(5f, 0.08f, 0.6f), h.transform.rotation);
        await b.Attendre(0.5f);
        float crane = corps.Crane() - corps.Local(corps.Corps.Tete.position).y;
        float plafond = corps.Local(h.Point(ContactVehicule.AssiseConducteur)).y + h.Fiche.hauteurSousPlafond;
        b.Appuyer(Key.W);
        float haut = 0f, bas = 0f, tete = 0f, t = 0f;
        while (t < 5f && Vector3.Dot(h.transform.position - p, av) < 32f)
        {
            await b.FinImage(); t += Time.deltaTime;
            haut = Mathf.Max(haut, poids.Souleve); bas = Mathf.Min(bas, poids.Souleve);
            tete = Mathf.Max(tete, corps.Local(corps.Corps.Tete.position).y + crane);
        }
        b.ToutRelacher();
        b.Vrai("sur une bosse, le bassin quitte un peu le siège", haut is > 0.004f and < 0.046f && bas < -0.002f, $"+{haut * 100f:0.0} / {bas * 100f:0.0} cm");
        b.Vrai("sans que la tête traverse le plafond", tete < plafond, $"{(plafond - tete) * 100f:0.0} cm de marge");
        Ranger(b, h);
        await b.Image(2);

        // Roues de droite sur un trottoir
        Bloc(new Vector3(-88.9f, 0.075f, -120f), new Vector3(1.1f, 0.15f, 7f), Quaternion.identity);
        var h2 = await Auto(b, new Vector3(-90f, 0.25f, -120f));
        await b.Attendre(1f);
        b.Joueur.GetComponent<PlayerVehicleInteraction>().MonterToutDeSuite(h2.GetComponent<EnterableVehicle>());
        corps = b.Joueur.GetComponent<CorpsConducteur>();
        await b.Attendre(1.2f); await b.FinImage();
        float roulis = Mathf.DeltaAngle(0f, h2.transform.eulerAngles.z);
        b.Vrai("une roue sur un trottoir : le corps bascule vers le côté bas", roulis > 2f && poids.Penchement.z < -0.3f, $"voiture {roulis:0.0}°, corps {poids.Penchement.z:0.0}°");
        Ranger(b, h2);
    }

    [Essai("Poids", 135)]
    public static async Awaitable Regards(Banc b)
    {
        var (h, corps) = await AuVolant(b, new Vector3(-90f, 0.05f, -190f));
        var regard = b.Joueur.GetComponent<RegardConducteur>();
        await Lancer(b, h, 40f);

        // 26 s de ligne droite : il surveille le rétroviseur
        int retros = 0; var avant = RegardConducteur.Cible.Route; float t = 0f, dernier = -1f, min = 99f, max = 0f, plusLong = 0f, long_ = 0f, teteMax = 0f;
        while (t < 26f)
        {
            if (h.Conduite.VitesseKmh < 38f) b.Appuyer(Key.W); else b.Relacher(Key.W);
            await b.FinImage(); t += Time.deltaTime;
            if (regard.Vise == RegardConducteur.Cible.Retroviseur)
            {
                if (avant != regard.Vise) { retros++; if (dernier >= 0f) { min = Mathf.Min(min, t - dernier); max = Mathf.Max(max, t - dernier); } dernier = t; }
                teteMax = Mathf.Max(teteMax, Tete(h, corps).x);
            }
            long_ = Mathf.Abs(Tete(h, corps).x) > 14f ? long_ + Time.deltaTime : 0f;
            plusLong = Mathf.Max(plusLong, long_);
            avant = regard.Vise;
        }
        b.Vrai("rétroviseur toutes les 6 à 12 s", retros is >= 2 and <= 5 && min > 5.9f && max < 13.5f, $"{retros} fois, de {min:0.0} à {max:0.0} s");
        b.Vrai("la tête tourne un peu vers lui", teteMax is > 10f and < 45f, $"{teteMax:0}°");
        b.Vrai("jamais longtemps hors de la route", plusLong < 1.5f, $"{plusLong:0.0} s");
        Ranger(b, h);
    }

    [Essai("Poids", 136)]
    public static async Awaitable RegardsVers(Banc b)
    {
        var (h, corps) = await AuVolant(b);
        var regard = b.Joueur.GetComponent<RegardConducteur>();
        var mains = b.Joueur.GetComponent<MainsVolant>();
        await Lancer(b, h, 40f);

        // Le regard part avant le volant
        float t = 0f;
        b.Appuyer(Key.A);
        float tRegard = -1f, tVolant = -1f; t = 0f;
        for (int i = 0; i < 40; i++)
        {
            await b.FinImage(); t += Time.deltaTime;
            if (tRegard < 0f && Tete(h, corps).x < -8f) tRegard = t;
            if (tVolant < 0f && h.AngleVolant < -90f) tVolant = t;
        }
        b.Vrai("en virage, il regarde la sortie avant que la voiture ait tourné", tRegard > 0f && Tete(h, corps).x is < -10f and > -45f, $"tête {tRegard:0.00} s, volant {tVolant:0.00} s, {Tete(h, corps).x:0}°");
        b.ToutRelacher();

        // Un bruit derrière : pas plus de 1,5 s en roulant
        await Lancer(b, h, 45f);
        b.Appuyer(Key.W);
        regard.Attirer(h.transform.TransformPoint(new Vector3(6f, 1f, 1f)), 6f, h.transform);
        float loin = 0f; t = 0f; bool revenu = false;
        while (t < 3.2f) { await b.FinImage(); t += Time.deltaTime; if (Tete(h, corps).x > 30f) { if (!revenu) loin += Time.deltaTime; } else if (loin > 0f) revenu = true; }
        b.Vrai("bruit sur le côté : il regarde, puis revient à la route avant 1,5 s", loin is > 0.5f and < 1.5f && revenu, $"{loin:0.0} s");
        b.Relacher(Key.W);

        // Caméra du joueur
        b.Appuyer(Key.S); await b.Jusqua(() => h.Conduite.VitesseKmh < 2f, 6f); b.Relacher(Key.S);
        await b.Attendre(0.3f);
        b.Sticks(Vector2.zero, new Vector2(1f, 0f)); await b.Attendre(0.55f); b.Sticks(Vector2.zero);
        await b.Attendre(0.3f); await b.FinImage();
        var cam = Object.FindAnyObjectByType<CarCamera>(FindObjectsInactive.Include);
        b.Note($"caméra {cam.name} active {cam.isActiveAndEnabled}, écart {cam.EcartRegard}, il y a {Time.time - cam.DernierRegard:0.0} s, principale {(Camera.main != null ? Camera.main.name : "aucune")}, vise {regard.Vise}, {h.Conduite.VitesseKmh:0} km/h");
        b.Vrai("le joueur tourne la caméra : la tête suit, 70° au plus", regard.Vise == RegardConducteur.Cible.Camera && Tete(h, corps).x is > 50f and < 74f, $"{Tete(h, corps).x:0}°");
        await b.Attendre(2.5f);

        // Marche arrière
        b.Appuyer(Key.S);
        await b.Attendre(1.3f); await b.FinImage();
        b.Note($"recul : {h.Conduite.Vitesse:0.0} m/s, rapport {h.Conduite.Rapport}, vise {regard.Vise}, échelle {Time.timeScale}, pas {Time.deltaTime:0.000}, joueurs {Object.FindObjectsByType<RegardConducteur>().Length}, voitures {Object.FindObjectsByType<Habitacle>().Length}, commandes {h.Conduite.Voiture.HasDriver}");
        b.OuvrirPlanche(560, 420, 3, 1);
        EssaisPhotosVoiture.Eclairer(h);
        EssaisPhotosVoiture.Cabine(b, h, 0, 13, 1);
        b.FermerPlanche("marche_arriere");
        b.Vrai("marche arrière : il se retourne, main droite sur le siège passager", regard.SeRetourne && Tete(h, corps).x > 85f && corps.Mains[1].Manque < 0.03f && mains.Etat(1) == MainsVolant.EtatMain.Ailleurs, $"{Tete(h, corps).x:0}°, manque {corps.Mains[1].Manque * 100f:0} cm");
        b.Relacher(Key.S);
        await b.Jusqua(() => h.Conduite.VitesseKmh < 1f, 6f);
        await b.Attendre(1.3f); await b.FinImage();
        b.Vrai("puis il reprend le volant", !regard.SeRetourne && mains.Etat(1) == MainsVolant.EtatMain.Tient && MainAuVolant(h, corps, 1) < 0.015f);
        Ranger(b, h);
    }
}
