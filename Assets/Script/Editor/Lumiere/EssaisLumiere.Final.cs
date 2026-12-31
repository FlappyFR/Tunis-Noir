using UnityEngine;
using UnityEngine.Rendering.Universal;

public static partial class EssaisLumiere
{
    [Essai("LumPassages", 1430)]
    public static async Awaitable VingtPassages(Banc b)
    {
        try
        {
            Vector3 p = SceneEssai.PieceSombre;
            JeuNormal(true, 12.3f); await b.Placer(p + new Vector3(0f, 0.05f, -5f), 0f); await b.Attendre(4f);
            float depart = ExpositionJeu.Total, dedans = 0f;
            for (int i = 0; i < 20; i++)
            {
                await b.Placer(p + new Vector3(0.3f, 0.05f, 2f), 180f); await b.Attendre(0.7f); dedans = Mathf.Max(dedans, Mathf.Abs(ExpositionJeu.Total - depart));
                await b.Placer(p + new Vector3(0f, 0.05f, -5f), 0f); await b.Attendre(0.7f);
            }
            await b.Attendre(4f);
            b.Vrai("dedans, l'exposition change", dedans > 0.2f, dedans);
            b.Egal("après 20 passages, elle revient au départ", ExpositionJeu.Total, depart, 0.001f);
        }
        finally { JeuNormal(false); await b.Image(2); }
    }

    /// <summary>60 s à 100 km/h : chaque image réduite à 32 × 18 cases. Une case qui devient noire une seule image, ou un éclair, se voit.</summary>
    [Essai("LumRouler", 1431)]
    public static async Awaitable SansClignoter(Banc b)
    {
        RenderTexture rt = null, petite = null; Texture2D lue = null; Camera cam = null; EssaisVitesse.Rouler r = null; Habitacle h = null;
        try
        {
            JeuNormal(true, 17f); TailleImage.Actif = true;
            h = await EssaisVitesse.AuVolant(b); await b.Attendre(1f);
            r = h.gameObject.AddComponent<EssaisVitesse.Rouler>(); r.kmh = 100f;
            cam = OeilDuJoueur.Camera; rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGBHalf); petite = new RenderTexture(32, 18, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); lue = new Texture2D(32, 18, TextureFormat.RGB24, false);
            OeilDuJoueur.Imposer(cam); cam.targetTexture = rt;
            var a = new float[576]; var c = new float[576]; var d = new float[576];
            int images = 0, noires = 0, eclairs = 0, depuis = 0; float pire = 0f;
            for (int tour = 0; tour < 6; tour++)
            {
                h.transform.position = new Vector3(-110f, h.transform.position.y, -170f); Physics.SyncTransforms(); depuis = 0;
                for (float t = 0f; t < 10f; t += Time.deltaTime)
                {
                    await b.FinImage(); await b.Image();
                    var reduite = RenderTexture.GetTemporary(240, 135, 0, RenderTextureFormat.ARGBHalf); Graphics.Blit(rt, reduite); Graphics.Blit(reduite, petite); RenderTexture.ReleaseTemporary(reduite);
                    var avant = RenderTexture.active; RenderTexture.active = petite; lue.ReadPixels(new Rect(0, 0, 32, 18), 0, 0); RenderTexture.active = avant;
                    var px = lue.GetPixels32(); (a, c, d) = (c, d, a); for (int i = 0; i < 576; i++) d[i] = (px[i].r + 2 * px[i].g + px[i].b) / 1020f;
                    images++; if (++depuis < 20) continue; // le temps que la caméra rejoigne la voiture
                    float ma = 0f, mc = 0f, md = 0f; int n = 0;
                    for (int i = 0; i < 576; i++) { ma += a[i]; mc += c[i]; md += d[i]; if (c[i] < 0.01f && a[i] > 0.1f && d[i] > 0.1f) n++; }
                    noires += n; float saut = Mathf.Min(Mathf.Abs(mc - ma), Mathf.Abs(mc - md)) / Mathf.Max(1f, ma); if ((mc - ma) * (mc - md) > 0f) { pire = Mathf.Max(pire, saut); if (saut > 0.05f) eclairs++; }
                }
            }
            b.Note($"{images} images, vitesse {h.Conduite.VitesseKmh:0} km/h");
            b.Vrai("60 s à 100 km/h : aucune surface noire d'une image", noires == 0, noires);
            b.Vrai("et aucun clignotement", eclairs == 0, $"pire écart d'une image : {pire * 100f:0.0} %");
        }
        finally
        {
            if (cam != null) cam.targetTexture = null; OeilDuJoueur.Imposer(null); if (r != null) Object.Destroy(r);
            if (rt != null) Object.Destroy(rt); if (petite != null) Object.Destroy(petite); if (lue != null) Object.Destroy(lue);
            TailleImage.Actif = false; JeuNormal(false); EssaisVoiture.Ranger(b, h); await b.Image(2);
        }
    }

    /// <summary>Tout ce que la lumière coûte, par niveau : ombres du soleil, contact, lampes, cônes et reflets, avec moins sans. Dans l'éditeur, image pleine taille.</summary>
    [Essai("LumBudgets", 1432)]
    public static async Awaitable BudgetsParNiveau(Banc b)
    {
        var niveau = LumiereDuJeu.Niveau; Transform g = null;
        try
        {
            foreach (float heure in new[] { 9f, 22f })
            {
                await SurLAvenue(b, heure); JeuNormal(true, heure);
                if (heure > 20f) { g = new GameObject("Lampes d'essai").transform; Vector3 f = b.Joueur.transform.forward, d = b.Joueur.transform.right; for (int i = 0; i < 40; i++) PoserLampe(g, b.Pos + f * (i / 2 * 14f - 14f) + d * (i % 2 * 8f - 4f), Modele("Lampadaire ancien")); await b.Attendre(2f); }
                foreach (NiveauLumiere n in new[] { NiveauLumiere.Basse, NiveauLumiere.Moyenne })
                {
                    LumiereDuJeu.Choisir(n); await b.Attendre(0.5f); var u = Urp; float loin = u.shadowDistance;
                    var ssao = u.rendererDataList[0].rendererFeatures.Find(x => x != null && x.GetType().Name == "ScreenSpaceAmbientOcclusion");
                    void Tout(bool v) { u.shadowDistance = v ? loin : 0f; ssao.SetActive(v); GestionnaireLampes.Actif = ConesDeLumiere.Actif = SondesDeReflet.Voiture = RefletsDObjectif.Actif = v; }
                    using var m = new MesureLumiere(b);
                    var cout = await m.Comparer($"Toute la lumière, avenue, {heure:0} h, {n}, budget {LumiereDuJeu.Qualite.Budget:0.0} ms", Tout, 4, 1f);
                    b.Note($"{n} à {heure:0} h : {cout.carte:0.00} ms sur la carte, budget {LumiereDuJeu.Qualite.Budget:0.0} : {(cout.carte <= LumiereDuJeu.Qualite.Budget ? "tenu" : "DEPASSE")}");
                }
            }
        }
        finally { LumiereDuJeu.Choisir(niveau); if (g != null) Object.Destroy(g.gameObject); JeuNormal(false); await b.Image(2); }
    }
}
