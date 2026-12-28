using System.Collections.Generic;
using UnityEngine;

/// <summary>La pluie : le sol, les abris, le corps mouillé, le son et le coût (docs/METEO.md, parties 4, 6, 10 et 11).</summary>
public static class EssaisPluie
{
    private const string G = "Pluie";
    internal static Vector3 Ici(float x, float y, float z) => SceneEssai.RueMeteo + new Vector3(x, y, z);

    /// <summary>Ce temps, installé, sur un sol sec.</summary>
    internal static async Awaitable Temps(Banc b, Ciel c, float heure = 14f) { EssaisCiel.Mettre(c, heure); SolMouille.Secher(); await b.Image(3); }
    internal static void Rendre() { NuitDeNeige.Oublier(); SolMouille.Secher(); Inondation.Vider(); ConsequencesMeteo.Oublier(); EssaisCiel.Rendre(); }

    [Essai(G, 540)]
    public static async Awaitable LeSolSeMouilleEtSeche(Banc b)
    {
        var pluie = FicheMeteo.De(Ciel.Pluie).Etat(0f); pluie.pluie = 10f;
        var soleil = FicheMeteo.De(Ciel.GrandSoleil).Etat(0f); var gris = FicheMeteo.De(Ciel.Couvert).Etat(0f);
        float pas = (float)SolMouille.Pas;
        soleil.temperature = 30f; gris.temperature = pluie.temperature = 18f;
        void Un(SolMouille.Donnees d, EtatMeteo e) => SolMouille.Avancer(d, e, pas, SolMouille.Soleil(e, 14f));
        float Duree(SolMouille.Donnees d, EtatMeteo e, float but) { int n = 0; while (Mathf.Abs(d.humidite - but) > 0.0001f && n < 5000) { Un(d, e); n++; } return n * pas / SolMouille.Seconde; }
        var s = new SolMouille.Donnees();
        b.Egal("trempé en 60 s à 10 mm/h", Duree(s, pluie, 1f), 60f, 1.6f);
        b.Egal("sec en 4 min au soleil", Duree(s, soleil, 0f), 240f, 12f);
        Duree(s, pluie, 1f);
        b.Egal("sec en 10 min sous un ciel gris", Duree(s, gris, 0f), 600f, 12f);
        b.Egal("la nuit, aucun soleil", SolMouille.Soleil(soleil, 23f), 0f, 0f);
        // Les flaques : mm par minute, puis trois fois plus lentes à sécher
        s = new SolMouille.Donnees(); for (int i = 0; i < 40; i++) Un(s, pluie);
        b.Egal("10 mm/h : 5 mm de plus par minute dans un creux", Mathf.Min(40f, s.plein), 5f, 0.1f);
        for (int i = 0; i < 400; i++) Un(s, pluie);
        b.Egal("jamais plus haut que ce que cette pluie remplit", s.plein, 15f, 0.01f);
        int dure = 0; while (s.plein > 0f && dure < 5000) { Un(s, soleil); dure++; }
        b.Egal("le fond d'une flaque sèche en 12 min au soleil", dure * pas / SolMouille.Seconde, 720f, 20f);
        // Première pluie
        s = new SolMouille.Donnees { secDepuis = 119f }; Un(s, pluie); bool avant = s.savon > 0f;
        s = new SolMouille.Donnees { secDepuis = 121f }; Un(s, pluie); bool apres = s.savon > 0f; int tours = 0; while (s.savon > 0f && tours < 500) { Un(s, pluie); tours++; }
        b.Vrai("la route est savonneuse après cinq jours secs, pas avant", !avant && apres); b.Egal("pendant deux minutes", tours * 1.5f, 120f, 3f);
        // Cinquante averses
        s = new SolMouille.Donnees();
        for (int k = 0; k < 50; k++) { for (int i = 0; i < 30 + k; i++) Un(s, pluie); for (int i = 0; i < 700; i++) Un(s, soleil); }
        b.Vrai("après 50 averses, le sol sec est exactement sec", s.humidite == 0f && s.plein == 0f && s.evapore == 0f && s.savon == 0f, $"{s.humidite} {s.plein} {s.evapore}");

        // Attendre ou laisser passer
        string Lire() { var d = SolMouille.D; return $"{d.pas} {d.humidite:R} {d.plein:R} {d.evapore:R} {d.sable:R} {d.secDepuis:R}"; }
        EssaisCiel.Mettre(Ciel.Pluie, 6f);
        SolMouille.Secher(); HeureJeu.Avancer(10d); SolMouille.Rattraper(); string attendu = Lire();
        HeureJeu.Regler(40, 6f); SolMouille.Secher(); for (int i = 0; i < 1000; i++) { HeureJeu.Avancer(0.01d); SolMouille.Rattraper(); }
        b.Vrai("attendre dix heures laisse le même sol que les vivre", Lire() == attendu, $"{Lire()} | {attendu}");
        Rendre(); await b.Image();
    }

    [Essai(G, 541)]
    public static async Awaitable JamaisSousUnToit(Banc b)
    {
        await b.Placer(Ici(2f, 0.05f, 12f), 0f);
        await Temps(b, Ciel.Deluge);
        CarteAbri.Refaire(); await b.Image(3);
        (string nom, Vector3 p, bool abri)[] lieux = { ("l'arrêt de bus", Ici(5.8f, 1.7f, 20f), true), ("l'auvent en toile", Ici(-6.2f, 1.7f, 30f), true), ("l'appentis en tôle", Ici(-6.2f, 1.7f, 46f), true), ("la maison", Ici(11f, 1.7f, 11.5f), true), ("la rue", Ici(0f, 1.7f, 20f), false), ("la ruelle", Ici(-11f, 1.7f, 41.5f), false) };
        string faux = "";
        foreach (var l in lieux) if (CarteAbri.Abrite(l.p) != l.abri) faux += l.nom + " ; ";
        b.Vrai("la carte connaît chaque abri de la rue", faux == "", faux);
        b.Vrai("un passant cherche le bon abri", CarteAbri.PlusProche(Ici(3f, 0.14f, 20f), 12f, out var abri) && Vector3.Distance(abri, Ici(5.5f, 0.14f, 20f)) < 3f && CarteAbri.Abrite(abri + Vector3.up * 1.7f), (abri - SceneEssai.RueMeteo).ToString());
        bool pont = CarteAbri.Abrite(Ici(0f, 0.5f, SceneEssai.PointBas));
        await b.Placer(Ici(0f, -1.1f, SceneEssai.PointBas), 0f); await b.Image(5);
        b.Vrai("sous le pont aussi, de loin comme de près", pont && CarteAbri.Abrite(Ici(0f, 0.5f, SceneEssai.PointBas)) && !CarteAbri.Abrite(Ici(0f, 1f, SceneEssai.PointBas - 12f)));
        int m = CarteAbri.Mesures; await b.Placer(Ici(0f, 0.05f, 170f)); await b.Image(5); int loin = CarteAbri.Mesures - m; m = CarteAbri.Mesures; await b.Image(20);
        b.Vrai("la carte ne se refait que si on bouge de 10 m", loin >= 1 && CarteAbri.Mesures == m, $"{loin}, {CarteAbri.Mesures - m}");

        // Dans la maison, dos à la rue : pas un pixel de pluie
        await b.Placer(Ici(9f, 0.2f, 11.5f), 90f); await b.Image(10);
        var cam = new GameObject("Œil d'essai").AddComponent<Camera>(); cam.enabled = false; cam.nearClipPlane = 0.05f; cam.transform.SetPositionAndRotation(Ici(9.2f, 1.6f, 11.5f), Quaternion.Euler(0f, 90f, 0f));
        var rt = new RenderTexture(480, 270, 24);
        async Awaitable<int> Differents()
        {
            await b.FinImage();
            Color32[] Voir(bool oui) { foreach (var r in Precipitations.Instance.GetComponentsInChildren<MeshRenderer>()) r.forceRenderingOff = !oui; cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt; var t = new Texture2D(480, 270, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, 480, 270), 0, 0); RenderTexture.active = null; var c = t.GetPixels32(); Object.Destroy(t); return c; }
            var a = Voir(true); var s = Voir(false); Voir(true); int n = 0;
            for (int i = 0; i < a.Length; i++) if (Mathf.Abs(a[i].g - s[i].g) > 3) n++;
            return n;
        }
        int dedans = await Differents();
        cam.transform.SetPositionAndRotation(Ici(0f, 1.6f, 12f), Quaternion.identity); await b.Placer(Ici(0f, 0.05f, 12f), 0f); await b.Image(5);
        int dehors = await Differents();
        b.Vrai("aucune goutte dans la maison, des gouttes dehors", dedans == 0 && dehors > 1500, $"{dedans} et {dehors} pixels");
        rt.Release(); Object.Destroy(cam.gameObject);
        Rendre(); await b.Image(2);
        b.Vrai("beau temps : rien n'est dessiné", Precipitations.Instance.Gouttes == 0f && !SolAffiche.Visible);
    }

    [Essai(G, 542)]
    public static async Awaitable Trempe(Banc b)
    {
        await b.Placer(Ici(0f, 0.05f, 12f), 0f);
        await Temps(b, Ciel.Pluie);
        var m = b.Joueur.GetComponent<Mouille>(); m.Remettre();
        float mm = Meteo.Etat.pluie;

        async Awaitable<float> Duree(System.Func<bool> fini, float max) { Time.captureDeltaTime = 0.25f; float t = 0f; while (!fini() && t < max) { await b.Image(); t += Time.deltaTime; } Time.captureDeltaTime = 1f / 60f; return t; }
        b.Egal("trempé en une minute sous la pluie", await Duree(() => m.Valeur >= 1f, 200f), 60f * 10f / mm, 4f);
        await b.Placer(Ici(5.6f, 0.2f, 20f), 180f);
        b.Egal("sec en deux minutes sous un abri", await Duree(() => m.Valeur <= 0f, 200f), 120f, 4f);
        await b.Placer(Ici(0f, 0.05f, 12f), 0f); await Temps(b, Ciel.Orage); m.Remettre(); mm = Meteo.Etat.pluie;
        b.Egal("en un quart de minute sous l'orage", await Duree(() => m.Valeur >= 1f, 100f), 60f * 10f / mm, 2f);
        await Temps(b, Ciel.GrandSoleil);
        b.Egal("sec en une minute au soleil", await Duree(() => m.Valeur <= 0f, 200f), 60f, 4f);
        Time.captureDeltaTime = 1f / 60f;
        Rendre(); await b.Image(2);
    }

    [Essai(G, 543)]
    public static async Awaitable LeSilenceSousLePont(Banc b)
    {
        await b.Placer(Ici(0f, 0.05f, 12f), 0f);
        await Temps(b, Ciel.Orage);
        await b.Attendre(1.2f);
        var s = SonMeteo.Instance;
        float V(SonMeteo.Couche c) => s.Volume(c);
        float sol = V(SonMeteo.Couche.Sol), air = V(SonMeteo.Couche.Air);
        await b.Placer(Ici(5.6f, 0.2f, 20f), 180f); await b.Attendre(1.5f);
        b.Vrai("sous l'arrêt : la tôle tape, le sol s'éloigne, la pluie reste autour", V(SonMeteo.Couche.Tole) > 0.3f && V(SonMeteo.Couche.Sol) < sol * 0.5f && V(SonMeteo.Couche.Air) > air * 0.6f, $"tôle {V(SonMeteo.Couche.Tole):0.00}, sol {V(SonMeteo.Couche.Sol):0.00} contre {sol:0.00}, air {V(SonMeteo.Couche.Air):0.00}");
        await b.Placer(Ici(-5.9f, 0.2f, 30f), 90f); await b.Attendre(1.5f);
        b.Vrai("sous la toile, la bâche", V(SonMeteo.Couche.Bache) > 0.3f && V(SonMeteo.Couche.Bache) > V(SonMeteo.Couche.Sol));
        await b.Placer(Ici(11f, 0.2f, 11.5f), 90f); await b.Attendre(1.5f);
        b.Vrai("dans la maison, la pluie sur les vitres", SonMeteo.Interieur && V(SonMeteo.Couche.Vitre) > 0.3f && V(SonMeteo.Couche.Sol) < 0.1f, $"{SonMeteo.Interieur} {V(SonMeteo.Couche.Vitre):0.00} {V(SonMeteo.Couche.Sol):0.00}");
        var h = await EssaisVoiture.Auto(b, Ici(2f, 0.06f, 180f));
        b.Joueur.GetComponent<PlayerVehicleInteraction>().MonterToutDeSuite(h.GetComponent<EnterableVehicle>());
        await b.Attendre(1f);
        float toit = V(SonMeteo.Couche.Toit);
        var corps = h.GetComponent<Rigidbody>();
        h.transform.position = Ici(2f, -1.14f, SceneEssai.PointBas); corps.position = h.transform.position; Physics.SyncTransforms();
        await b.Attendre(0.2f);
        float dessous = V(SonMeteo.Couche.Toit); await b.Attendre(0.5f);
        h.transform.position = Ici(2f, 0.06f, 180f); corps.position = h.transform.position; Physics.SyncTransforms(); await b.Attendre(0.3f);
        b.Vrai("en voiture, les gouttes sur le toit ; sous le pont, le silence d'un coup, puis elles reviennent", toit > 0.5f && dessous == 0f && V(SonMeteo.Couche.Toit) > 0.5f, $"{toit:0.00} {dessous:0.00} {V(SonMeteo.Couche.Toit):0.00}");
        EssaisVoiture.Ranger(b, h);
        Rendre(); await b.Attendre(1f);
        float reste = 0f; foreach (SonMeteo.Couche c in System.Enum.GetValues(typeof(SonMeteo.Couche))) reste += V(c);
        b.Vrai("beau temps : plus aucun son de pluie", reste == 0f, reste.ToString("0.00"));
    }

    [Essai(G, 544)]
    public static async Awaitable PhotosDeLaPluie(Banc b)
    {
        await b.Placer(Ici(-2f, 0.05f, 48f), 0f);
        b.OuvrirPlanche(960, 540, 2, 4);
        async Awaitable Prendre(Ciel c, float heure, float humide, float mm) { await Temps(b, c, heure); SolMouille.D.humidite = humide; SolMouille.D.plein = mm; await b.Attendre(0.6f); b.PhotoVue(); }
        await Prendre(Ciel.GrandSoleil, 14f, 0f, 0f);
        await Prendre(Ciel.GrandSoleil, 14f, 0.45f, 15f);
        await Prendre(Ciel.PluieFine, 14f, 0.5f, 5f);
        await Prendre(Ciel.Pluie, 14f, 1f, 15f);
        await Prendre(Ciel.Deluge, 14f, 1f, 40f);
        await Prendre(Ciel.Pluie, 22f, 1f, 15f);
        await b.Placer(Ici(2f, 0.05f, 120f), 0f); await Prendre(Ciel.Orage, 22f, 1f, 40f);
        await b.Placer(Ici(5.6f, 0.2f, 20f), 300f); await Prendre(Ciel.Deluge, 17f, 1f, 40f);
        b.FermerPlanche("pluie");
        b.Vrai("photos prises", true);
        Rendre(); await b.Image(2);
    }

    [Essai(G, 545)]
    public static async Awaitable CoutDeLaPluie(Banc b)
    {
        await b.Placer(Ici(-2f, 0.05f, 48f), 0f);
        await Temps(b, Ciel.Deluge); SolMouille.D.humidite = 1f; SolMouille.D.plein = 40f;
        var e = new EssaisPhotosVitesse.Ecran();
        var montre = new System.Diagnostics.Stopwatch();
        // Images avec et sans, en alternance : la chaleur et les autres programmes comptent autant des deux côtés
        async Awaitable<double> Ecart(System.Action<bool> mettre)
        {
            var l = new List<double>();
            for (int k = 0; k < 40; k++)
            {
                double avec = 0d, sans = 0d;
                foreach (bool oui in k % 2 == 0 ? new[] { true, false } : new[] { false, true }) { mettre(oui); await b.Image(1); await b.FinImage(); e.cam.Render(); e.Attendre(); montre.Restart(); e.cam.Render(); e.Attendre(); if (oui) avec = montre.Elapsed.TotalMilliseconds; else sans = montre.Elapsed.TotalMilliseconds; }
                l.Add(avec - sans);
            }
            mettre(true); l.Sort(); return l[20];
        }
        double gouttes = await Ecart(v => Precipitations.Actif = v), sol = await Ecart(v => SolAffiche.Actif = v), tout = await Ecart(v => Precipitations.Actif = SolAffiche.Actif = v);
        b.Vrai("gouttes et sol mouillé sous un déluge, en 1920 × 1080 : moins de 1,5 ms", tout < 1.5d, $"{tout:0.00} ms, dont gouttes {gouttes:0.00}, sol {sol:0.00}, sur {SystemInfo.graphicsDeviceName}");
        e.Fermer(); Rendre(); await b.Image(2);
    }

    /// <summary>La case du document : un déluge, 25 passants proches et la voiture du joueur, sous 16,7 ms par image. Comparé au même endroit par beau temps.</summary>
    [Essai("MeteoFluide", 995)]
    public static async Awaitable DelugeVingtCinqPassants(Banc b)
    {
        await b.Placer(Ici(-2f, 0.05f, 40f), 0f); var h = await EssaisVoiture.Auto(b, Ici(2f, 0.06f, 40f)); b.Joueur.GetComponent<PlayerVehicleInteraction>().MonterToutDeSuite(h.GetComponent<EnterableVehicle>()); await b.Image(20);
        for (int i = 0; i < 25; i++) GensDEssai.Passant(Ici(-4.5f + i % 5 * 0.7f, 0.05f, 44f + i * 1.1f), 180f, 18f); await b.Attendre(3f);
        var e = new EssaisPhotosVitesse.Ecran(); int cadence = Application.targetFrameRate, vsync = QualitySettings.vSyncCount; Application.targetFrameRate = -1; QualitySettings.vSyncCount = 0; Time.captureDeltaTime = 0f;
        // Deux mesures : l'image telle que le joueur la reçoit (processeur et carte graphique travaillent en même temps), puis les deux mis bout à bout, plus sévère, pour comparer
        async Awaitable<(double image, double pire, double milieu, double jeu, double carte)> Mesurer()
        {
            var montre = new System.Diagnostics.Stopwatch(); List<double> l = new List<double>(), jeu = new List<double>(), carte = new List<double>(); using var boucle = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Internal, "PlayerLoop"); using var gpu = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "GPU Frame Time");
            async Awaitable Suite(bool attendre) { await b.Image(60); l.Clear(); jeu.Clear(); carte.Clear(); for (int i = 0; i < 240; i++) { montre.Restart(); await b.Image(); if (attendre) e.Attendre(); l.Add(montre.Elapsed.TotalMilliseconds); jeu.Add(boucle.LastValue / 1e6); carte.Add(gpu.LastValue / 1e6); } l.Sort(); jeu.Sort(); carte.Sort(); }
            await Suite(false); double image = l[120], pire = l[228], seul = jeu[120], puce = carte[120]; await Suite(true); return (image, pire, l[120], seul, puce);
        }
        await Temps(b, Ciel.GrandSoleil); var beau = await Mesurer(); await Temps(b, Ciel.Deluge); SolMouille.D.humidite = 1f; SolMouille.D.plein = 40f; var deluge = await Mesurer(); await Temps(b, Ciel.GrandSoleil); var encore = await Mesurer();
        double sec = (beau.milieu + encore.milieu) / 2; Application.targetFrameRate = cadence; QualitySettings.vSyncCount = vsync; Time.captureDeltaTime = 1f / 60f;
        b.Vrai("déluge, 25 passants et la voiture du joueur en 1920 × 1080 : 16,7 ms ou moins", deluge.image <= 16.7, $"{deluge.image:0.0} ms (95 % sous {deluge.pire:0.0}) ; beau temps {(beau.image + encore.image) / 2:0.0} ms ; le jeu sans l'éditeur : processeur {deluge.jeu:0.0} (beau {beau.jeu:0.0}), carte {deluge.carte:0.0} (beau {beau.carte:0.0}) ; bout à bout {deluge.milieu:0.0} et {sec:0.0} ms, dans l'éditeur, sur {SystemInfo.graphicsDeviceName}");
        e.Fermer(); GensDEssai.Vider(); Rendre(); await b.Image(2);
    }
}
