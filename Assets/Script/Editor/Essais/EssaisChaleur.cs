using UnityEngine;

/// <summary>L'air qui tremble (docs/VIE_DE_LA_VOITURE.md, partie 6).</summary>
public static class EssaisChaleur
{
    [Essai("Chaleur", 1080)]
    public static async Awaitable Air(Banc b)
    {
        AmbianceConducteur.Active = false;
        var h = await EssaisVitesse.AuVolant(b, -165f);
        float heure = HeureJeu.Heure; int jour = HeureJeu.Jour;
        var moteur = h.GetComponent<SonMoteur>();
        h.Conduite.PrendreLeContact(true);
        async Awaitable<Vector3> Avec(float degres, float a, float marche = 10f) { HeureJeu.Regler(jour, a); AirChaud.TemperatureImposee = degres; moteur.TempsDeMarche = marche; await b.Attendre(1.3f); return AirChaud.Pixels; }
        var x = await Avec(32.9f, 14f, 400f); b.Vrai("à 32,9° : rien", x == Vector3.zero, $"{x}");
        x = await Avec(40f, 22f, 400f); b.Vrai("40° mais la nuit : rien", x == Vector3.zero, $"{x}");
        x = await Avec(40f, 9f, 400f); b.Vrai("40° mais à 9 h : rien", x == Vector3.zero, $"{x}");
        x = await Avec(40f, 14f); b.Vrai("40° à 14 h : route et échappement, capot encore froid", x.x == 2f && x.y == 0f && x.z == 1f, $"{x}");
        x = await Avec(40f, 14f, 301f); b.Vrai("après 5 minutes de conduite : le capot aussi", x == new Vector3(2f, 1f, 1f), $"{x}");
        // Ce qui bouge à l'image : la route au loin, mais ni le ciel, ni le premier plan, ni la voiture
        var e = new EssaisPhotosVitesse.Ecran();
        async Awaitable<Color32[]> Voir(bool oui, string nom)
        {
            AirChaud.Actif = oui; await b.Attendre(1.3f); await b.FinImage(); await b.Image();
            e.Photo(nom);
            var avant = RenderTexture.active; RenderTexture.active = e.cam.targetTexture;
            var t = new Texture2D(1920, 1080, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); RenderTexture.active = avant;
            var p = t.GetPixels32(); Object.Destroy(t); return p;
        }
        // Des repères au sol, à 20, 60, 100 m
        var bornes = new System.Collections.Generic.List<GameObject>();
        for (int i = 0; i < 16; i++) { var o = GameObject.CreatePrimitive(PrimitiveType.Cube); o.transform.position = new Vector3(-116f + (i % 2) * 12f, 0.35f, -155f + i * 9f); o.transform.localScale = new Vector3(0.5f, 0.7f, 0.5f); bornes.Add(o); }
        var avec = await Voir(true, "air_1"); var sans = await Voir(false, "air_2");
        // Part des pixels changés dans une bande du sol, à cette distance devant la caméra
        float Change(float d0, float d1, float cote)
        {
            int y0 = (int)e.cam.WorldToScreenPoint(e.cam.transform.position + Vector3.ProjectOnPlane(e.cam.transform.forward, Vector3.up).normalized * d0 - Vector3.up * e.cam.transform.position.y).y, y1 = (int)e.cam.WorldToScreenPoint(e.cam.transform.position + Vector3.ProjectOnPlane(e.cam.transform.forward, Vector3.up).normalized * d1 - Vector3.up * e.cam.transform.position.y).y;
            int n = 0, tout = 0;
            for (int y = Mathf.Min(y0, y1); y <= Mathf.Max(y0, y1); y++) for (int k = 0; k < 1920; k++) { if (Mathf.Abs(k - 960) < cote) continue; int j = y * 1920 + k; tout++; if (Mathf.Abs(avec[j].g - sans[j].g) > 3) n++; }
            return (float)n / Mathf.Max(1, tout);
        }
        float loin = Change(60f, 130f, 0f), pres = Change(9f, 28f, 420f);
        int cielChange = 0; for (int y = 900; y < 1080; y++) for (int k = 0; k < 1920; k++) if (Mathf.Abs(avec[y * 1920 + k].g - sans[y * 1920 + k].g) > 3) cielChange++;
        b.Vrai("la route au loin tremble, pas le premier plan ni le ciel", loin > 0.0005f && pres < 0.0002f && cielChange == 0, $"{loin:P2} des pixels au loin, {pres:P3} de près, {cielChange} dans le ciel");
        AirChaud.Actif = true;
        e.Fermer(); foreach (var o in bornes) Object.Destroy(o);
        var roule = h.gameObject.AddComponent<EssaisVitesse.Rouler>(); roule.kmh = 30f; await b.Attendre(1.5f);
        b.Vrai("à 30 km/h : plus rien à l'échappement", AirChaud.Pixels.z == 0f && AirChaud.Pixels.x == 2f, $"{AirChaud.Pixels}");
        roule.kmh = 95f; await b.Attendre(1.8f);
        b.Vrai("au-delà de 90 km/h : rien", AirChaud.Pixels == Vector3.zero, $"{AirChaud.Pixels}");
        roule.kmh = 0f; OptionsDuJoueur.Actuelles.airChaud = false; await b.Attendre(1.3f);
        b.Vrai("coupé dans les réglages : rien", AirChaud.Pixels == Vector3.zero); OptionsDuJoueur.Actuelles.airChaud = true;
        AirChaud.TemperatureImposee = null; HeureJeu.Regler(jour, heure); AmbianceConducteur.Active = true; h.Conduite.PrendreLeContact(null);
        Object.Destroy(roule); await b.Image();
        EssaisVoiture.Ranger(b, h);
    }
}
