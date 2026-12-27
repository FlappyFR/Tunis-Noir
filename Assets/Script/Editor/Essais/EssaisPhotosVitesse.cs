using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Photos de la conduite, vues par la caméra du jeu (Logs/Photos). Lancées seulement si on demande « PhotosVitesse ».</summary>
public static partial class EssaisPhotosVitesse
{
    private const string G = "PhotosVitesse";
    internal static readonly Vector3 OrigineRue = new Vector3(-120f, 0f, -198f);

    /// <summary>La caméra du jeu dessine dans une image de 1920 × 1080, quelle que soit la fenêtre. Fermer() la rend.</summary>
    internal class Ecran
    {
        public readonly Camera cam;
        private readonly RenderTexture rt;
        public Ecran()
        {
            cam = OeilDuJoueur.Camera;
            rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            OeilDuJoueur.Imposer(cam);
            cam.targetTexture = rt;
        }
        public void Photo(string nom)
        {
            var t = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            var avant = RenderTexture.active;
            RenderTexture.active = rt;
            t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            RenderTexture.active = avant;
            System.IO.Directory.CreateDirectory("Logs/Photos");
            System.IO.File.WriteAllBytes($"Logs/Photos/{nom}.jpg", t.EncodeToJPG(90));
            Object.Destroy(t);
        }
        public void Fermer() { cam.targetTexture = null; OeilDuJoueur.Imposer(null); rt.Release(); }
    }

    /// <summary>Le joueur au volant au début d'une rue montée pour l'essai.</summary>
    internal static async Awaitable<(Habitacle h, GameObject rue)> DansLaRue(Banc b, float z)
    {
        await b.Placer(new Vector3(-20f, 0f, 0f));
        var rue = SceneEssai.Rue(OrigineRue);
        var h = await EssaisVoiture.Auto(b, OrigineRue + new Vector3(2f, 0.06f, z));
        b.Joueur.GetComponent<PlayerVehicleInteraction>().MonterToutDeSuite(h.GetComponent<EnterableVehicle>());
        await b.Image(20);
        return (h, rue);
    }

    [Essai(G, 960)]
    public static async Awaitable Flou(Banc b)
    {
        var (h, rue) = await DansLaRue(b, 20f);
        OptionsDuJoueur.Actuelles.flou = 70;
        var e = new Ecran();
        var r = h.gameObject.AddComponent<EssaisVitesse.Rouler>();
        async Awaitable Prendre(string nom, float z, float kmh, bool flou)
        {
            FlouVitesse.Actif = flou;
            h.transform.position = OrigineRue + new Vector3(2f, h.transform.position.y, z - kmh / 3.6f * 1.5f);
            Physics.SyncTransforms();
            r.kmh = kmh;
            await b.Attendre(1.5f);
            await b.FinImage(); await b.Image();
            e.Photo(nom);
        }
        await Prendre("flou_80_poteaux", 85f, 80f, true);
        await Prendre("flou_80_poteaux_sans", 85f, 80f, false);
        await Prendre("flou_80_facades", 180f, 80f, true);
        await Prendre("flou_50_facades", 180f, 50f, true);
        b.Appuyer(Key.V); await b.Image(2); b.Relacher(Key.V); await b.Attendre(0.5f);
        await Prendre("flou_80_autre_vue", 180f, 80f, true);
        FlouVitesse.Actif = true;
        e.Fermer();
        Object.Destroy(rue);
        EssaisVoiture.Ranger(b, h);
    }
}
