using UnityEngine;

/// <summary>Le soleil et la lumière (docs/VIE_DE_LA_VOITURE.md, partie 5).</summary>
public static class EssaisSoleil
{
    /// <summary>Met le soleil où on veut, le temps d'un essai.</summary>
    internal sealed class SoleilImpose : System.IDisposable
    {
        private readonly Light l = RenderSettings.sun; private readonly Quaternion r; private readonly Color c;
        public SoleilImpose() { (r, c) = (l.transform.rotation, l.color); }
        /// <summary>azimut 0 = droit devant une voiture tournée vers +z.</summary>
        public void Mettre(float hauteur, float azimut) { l.transform.rotation = Quaternion.Euler(hauteur, azimut + 180f, 0f); l.color = Color.Lerp(new Color(1f, 0.62f, 0.34f), c, Mathf.InverseLerp(3f, 30f, hauteur)); }
        public void Dispose() { l.transform.rotation = r; l.color = c; }
    }

    [Essai("Soleil", 1070)]
    public static async Awaitable Reflexes(Banc b)
    {
        AmbianceConducteur.Active = false;
        var h = await EssaisVitesse.AuVolant(b, -165f);
        var gestes = b.Joueur.GetComponent<GestesHabitacle>(); var yeux = b.Joueur.GetComponent<Clignement>();
        using var s = new SoleilImpose();
        s.Mettre(45f, 0f);
        await b.Jusqua(() => gestes.Possible && gestes.EnCours(1) == null && gestes.EnAttente(1) == 0, 6f); await b.Attendre(0.8f);
        b.Vrai("soleil à 45° : rien", LumiereConduite.ContreJour == 0f && LumiereConduite.ForceDuVoile == 0f);
        s.Mettre(8f, 40f); await b.Attendre(0.6f);
        b.Vrai("soleil bas mais à 40° sur le côté : rien", LumiereConduite.ContreJour == 0f);
        s.Mettre(8f, 0f); float debut = Time.time;
        await b.Attendre(0.7f);
        b.Vrai("soleil bas en face : ébloui, il plisse les yeux", LumiereConduite.ContreJour > 0.95f && LumiereConduite.ForceDuVoile > 0.95f && yeux.Plisse > 0.4f, $"{LumiereConduite.ContreJour:0.00}, yeux {yeux.Plisse:0.00}");
        await b.Jusqua(() => gestes.EnCours(1) == "pare-soleil", 4f); float geste = Time.time - debut;
        await b.Jusqua(() => h.Valeur(PieceVehicule.PareSoleilGauche) > 60f, 3f); await b.Attendre(0.3f);
        b.Vrai("après 2 s, il baisse le pare-soleil", geste > 1.9f && geste < 3f && h.Valeur(PieceVehicule.PareSoleilGauche) > 60f, $"{geste:0.0} s");
        b.Vrai("à l'abri, il plisse moins", yeux.Plisse < 0.25f, $"{yeux.Plisse:0.00}");
        // Un immeuble devant le soleil
        var mur = GameObject.CreatePrimitive(PrimitiveType.Cube);
        mur.transform.position = new Vector3(-110f, 15f, -100f); mur.transform.localScale = new Vector3(60f, 40f, 4f); Physics.SyncTransforms();
        debut = Time.time; await b.Attendre(0.6f);
        b.Vrai("un immeuble cache le soleil", LumiereConduite.ContreJour == 0f && LumiereConduite.ForceDuVoile == 0f);
        await b.Jusqua(() => gestes.EnCours(1) == "pare-soleil", 8f); geste = Time.time - debut;
        await b.Jusqua(() => h.Valeur(PieceVehicule.PareSoleilGauche) < 8f, 3f);
        b.Vrai("il le relève 5 s après", geste > 4.9f && geste < 6.2f && h.Valeur(PieceVehicule.PareSoleilGauche) < 8f, $"{geste:0.0} s");
        Object.Destroy(mur); await b.Image();
        // Main prise au moment voulu : la main en visière dès qu'elle est libre, puis le pare-soleil
        await b.Attendre(1f);
        gestes.SEventer(); await b.Attendre(0.2f);
        bool prise = gestes.EnCours(1) != null, visiere = false;
        for (float t = 0f; t < 9f && h.Valeur(PieceVehicule.PareSoleilGauche) < 60f; t += Time.deltaTime) { if (t < 2.4f && gestes.EnCours(1) == null) gestes.SEventer(); visiere |= gestes.EnCours(1) == "s'abriter du soleil"; await b.Image(); }
        b.Vrai("main prise : il attend, se protège d'une main, puis baisse le pare-soleil", prise && visiere && h.Valeur(PieceVehicule.PareSoleilGauche) >= 60f, $"{prise}, {visiere}, {h.Valeur(PieceVehicule.PareSoleilGauche):0}°");
        LumiereConduite.Voile = false; await b.Attendre(0.5f);
        b.Vrai("voile coupé seul", LumiereConduite.ForceDuVoile == 0f && LumiereConduite.ContreJour > 0.9f);
        LumiereConduite.Voile = true; AmbianceConducteur.Active = true;
        EssaisVoiture.Ranger(b, h);
    }

    // Écart moyen de clarté entre deux images, dans un rectangle de l'écran (0 à 1)
    private static float Ecart(Color32[] a, Color32[] c, int l, RectInt z)
    {
        float s = 0f;
        for (int y = z.yMin; y < z.yMax; y++) for (int x = z.xMin; x < z.xMax; x++) { var p = a[y * l + x]; var q = c[y * l + x]; s += Mathf.Abs((p.r - q.r) * 0.3f + (p.g - q.g) * 0.59f + (p.b - q.b) * 0.11f); }
        return s / (z.width * z.height) / 255f;
    }

    [Essai("Soleil", 1071)]
    public static async Awaitable VoitureACinquanteMetres(Banc b)
    {
        AmbianceConducteur.Active = false;
        var h = await EssaisVitesse.AuVolant(b, -120f);
        PareBriseSale.Actif = false;
        using var s = new SoleilImpose();
        s.Mettre(5f, 0f);
        var autre = EssaisVie.Voiture("Carthago406/Carthago406", new Vector3(-110f, 0.05f, -70f));
        await b.Attendre(1f);
        var e = new EssaisPhotosVitesse.Ecran();
        async Awaitable<Color32[]> Voir(bool la, bool voile, string nom = null)
        {
            foreach (var r in autre.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = !la;
            LumiereConduite.Voile = voile; await b.Attendre(0.5f); await b.FinImage(); await b.Image();
            if (nom != null) e.Photo(nom);
            var avant = RenderTexture.active; RenderTexture.active = e.cam.targetTexture;
            var t = new Texture2D(1920, 1080, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); RenderTexture.active = avant;
            var p = t.GetPixels32(); Object.Destroy(t); return p;
        }
        Vector3 c = e.cam.WorldToScreenPoint(autre.transform.position + Vector3.up * 0.75f), d = e.cam.WorldToScreenPoint(autre.transform.position + Vector3.up * 0.75f + Vector3.right * 0.85f);
        int demi = Mathf.Max(3, Mathf.RoundToInt(d.x - c.x)), haut = Mathf.RoundToInt(demi * 0.75f);
        // La voiture du joueur en cache une partie : on compare seulement ce qui dépasse, dans les deux cas pareil
        var zone = new RectInt((int)c.x - demi, (int)c.y - haut, demi * 2, haut * 2);
        float sans = Ecart(await Voir(true, false, "soleil_1"), await Voir(false, false), 1920, zone), avec = Ecart(await Voir(true, true, "soleil_2"), await Voir(false, true), 1920, zone);
        b.Vrai("face au soleil couchant, la voiture à 50 m se distingue toujours", avec > 0.04f && avec > sans * 0.5f, $"contraste {avec:P1}, contre {sans:P1} sans éblouissement ; {zone.width}×{zone.height} pixels");
        OptionsDuJoueur.Actuelles.eblouissementReduit = true; await Voir(true, true, "soleil_3"); OptionsDuJoueur.Actuelles.eblouissementReduit = false;
        e.Fermer(); LumiereConduite.Voile = PareBriseSale.Actif = AmbianceConducteur.Active = true;
        Object.Destroy(autre); await b.Image();
        EssaisVoiture.Ranger(b, h);
    }

    [Essai("Tunnels", 1072)]
    public static async Awaitable VingtTunnels(Banc b)
    {
        var (h, rue) = await EssaisPhotosVitesse.DansLaRue(b, 215f);
        var o = EssaisPhotosVitesse.OrigineRue;
        await b.Attendre(1.5f);
        b.Vrai("au départ : aucune correction", LumiereConduite.Exposition == 0f, $"ciel {LumiereConduite.Ciel:P0}");
        // Un vrai passage, à 50 km/h
        var roule = h.gameObject.AddComponent<EssaisVitesse.Rouler>(); roule.kmh = 50f;
        float bas = 0f, haut = 0f, finBas = 0f, finHaut = 0f, entre = 0f, sort = 0f;
        for (float t = 0f; t < 9f; t += Time.deltaTime)
        {
            await b.Image();
            float x = LumiereConduite.Exposition;
            bas = Mathf.Min(bas, x); haut = Mathf.Max(haut, x);
            if (x < 0f) { if (entre == 0f) entre = Time.time; finBas = Time.time; }
            if (x > 0f) { if (sort == 0f) sort = Time.time; finHaut = Time.time; }
        }
        b.Vrai("à l'entrée : trop sombre, puis normal", bas < -0.4f && bas >= -1.2f && finBas - entre > 0.7f && finBas - entre < 2.2f, $"{bas:0.00}, {finBas - entre:0.0} s");
        b.Vrai("à la sortie : trop clair, puis normal", haut > 0.4f && haut <= 1.2f && finHaut - sort > 0.5f && finHaut - sort < 1.7f, $"+{haut:0.00}, {finHaut - sort:0.0} s");
        // Et vingt autres, plus courts : dedans, dehors
        roule.kmh = 0f; int justes = 0; float reste = 0f;
        for (int i = 0; i < 20; i++)
        {
            h.transform.position = o + new Vector3(0f, h.transform.position.y, 285f); Physics.SyncTransforms(); await b.Attendre(0.9f);
            h.transform.position = o + new Vector3(0f, h.transform.position.y, 215f); Physics.SyncTransforms(); await b.Attendre(0.9f);
        }
        await b.Attendre(1.5f);
        reste = LumiereConduite.Exposition; if (reste == 0f) justes++;
        bool volume = false; foreach (var v in Object.FindObjectsByType<UnityEngine.Rendering.Volume>()) volume |= v.name == "Yeux qui s'habituent" && v.isActiveAndEnabled;
        b.Vrai("après 20 tunnels, la luminosité est exactement celle du départ", reste == 0f && !volume, $"{reste}");
        LumiereConduite.Adaptation = false; h.transform.position = o + new Vector3(0f, h.transform.position.y, 285f); Physics.SyncTransforms(); await b.Attendre(0.6f);
        b.Vrai("coupée seule", LumiereConduite.Exposition == 0f); LumiereConduite.Adaptation = true;
        Object.Destroy(roule); await b.Image();
        EssaisVoiture.Ranger(b, h); Object.Destroy(rue);
    }

    [Essai("Soleil", 1073)]
    public static async Awaitable PareBrise(Banc b)
    {
        AmbianceConducteur.Active = false;
        var h = await EssaisVitesse.AuVolant(b, -120f);
        var sale = h.GetComponent<PareBriseSale>();
        using var s = new SoleilImpose();
        b.Vrai("chaque voiture a sa saleté", sale.Salete >= 0.25f && sale.Salete <= 0.75f, $"{sale.Salete:0.00}");
        sale.Salete = 0.6f;
        s.Mettre(45f, 0f); await b.Attendre(0.8f); float jour = sale.Visible;
        s.Mettre(9f, 0f); await b.Attendre(0.8f); float contre = sale.Visible;
        b.Vrai("elle se voit surtout à contre-jour", Mathf.Abs(jour - 0.6f * 0.15f) < 0.001f && Mathf.Abs(contre - 0.6f) < 0.02f, $"{jour:0.00} puis {contre:0.00}");
        LumiereConduite.Reflexes = false;
        void Dedans() { Vector3 p = h.transform.position; b.PhotoMonde(p + new Vector3(-0.1f, 1.12f, -0.62f), p + new Vector3(0f, 1.0f, 1.2f), 62f); }
        void Dehors() { Vector3 p = h.transform.position; b.PhotoMonde(p + new Vector3(0.5f, 1.9f, 3.4f), p + new Vector3(0f, 0.95f, 0.6f), 32f); }
        b.OuvrirPlanche(960, 540, 2, 3);
        s.Mettre(45f, 0f); await b.Attendre(0.8f); await b.FinImage(); Dedans(); Dehors();
        s.Mettre(9f, 0f); await b.Attendre(0.8f); await b.FinImage(); Dedans(); Dehors();
        var e = h.GetComponent<EquipementVoiture>();
        e.ReglerLesEssuieGlaces(); await b.Attendre(5f);
        for (int i = 0; i < 3; i++) e.ReglerLesEssuieGlaces(); await b.Attendre(2f); await b.FinImage(); Dedans(); Dehors();
        b.FermerPlanche("parebrise");
        b.Vrai("les balais essuient leur arc", sale.Essuye(0) > 0.7f && sale.Essuye(1) > 0.7f, $"{sale.Essuye(0):P0} et {sale.Essuye(1):P0}");
        LumiereConduite.Reflexes = AmbianceConducteur.Active = true;
        EssaisVoiture.Ranger(b, h);
    }
}
