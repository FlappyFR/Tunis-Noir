using System.Linq;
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
        /// <summary>Attend que la carte graphique ait fini l'image.</summary>
        public void Attendre()
        {
            var t = petite != null ? petite : petite = new Texture2D(1, 1, TextureFormat.RGB24, false);
            var avant = RenderTexture.active;
            RenderTexture.active = rt;
            t.ReadPixels(new Rect(0, 0, 1, 1), 0, 0);
            RenderTexture.active = avant;
        }
        private Texture2D petite;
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

    /// <summary>Les roues de près, à l'arrêt, à 30, 50 et 80 km/h, sur les deux voitures.</summary>
    [Essai(G, 961)]
    public static async Awaitable Roues(Banc b)
    {
        await b.Placer(new Vector3(-34f, 0f, -8f));
        var e = new Ecran();
        b.OuvrirPlanche(560, 420, 4, 3);
        foreach (var nom in new[] { "Carthago406/Carthago406", "Lada/Lada" })
        {
            var o = Object.Instantiate(UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Vehicles/{nom}.prefab"), new Vector3(-20f, 0.06f, -60f), Quaternion.identity);
            var car = o.GetComponent<CarController>();
            var r = o.AddComponent<EssaisVitesse.Rouler>();
            foreach (float v in new[] { 0f, 30f, 50f, 80f })
            {
                o.transform.position = new Vector3(-20f, o.transform.position.y, -v / 3.6f * 0.8f);
                Physics.SyncTransforms();
                r.kmh = v;
                await b.Attendre(0.8f);
                await b.FinImage();
                // La roue avant droite, d'après sa place et non son numéro
                int d = Enumerable.Range(0, car.WheelCount).Where(car.IsSteerWheel).OrderByDescending(i => { var c = car.GetWheelCollider(i); return o.transform.InverseTransformPoint(c.transform.TransformPoint(c.center)).x; }).First();
                car.GetWheelCollider(d).GetWorldPose(out var p, out _);
                b.PhotoMonde(p + new Vector3(1.5f, 0.25f, 0.35f), p, 32f);
            }
            if (nom[0] == 'C') { Vector3 q = car.GetWheelMesh(3).position; for (int i = 0; i < 4; i++) { await b.FinImage(); q = car.GetWheelMesh(3).position; b.PhotoMonde(q + new Vector3(2.4f, 1.1f, -2.6f), q, 24f); await b.Image(); } }
            Object.Destroy(o);
            await b.Image(2);
        }
        b.FermerPlanche("roues_floues");
        e.Fermer();
    }

    [Essai("PhotosVitesse", 962)]
    public static async Awaitable Traces(Banc b)
    {
        var (h, rue) = await DansLaRue(b, 10f);
        TracesPneus.Effacer();
        var c = h.Conduite.Corps;
        c.linearVelocity = Vector3.forward * (75f / 3.6f);
        await b.Image(2);
        b.Appuyer(UnityEngine.InputSystem.Key.Space);
        await b.Attendre(0.55f); b.Appuyer(UnityEngine.InputSystem.Key.A); await b.Attendre(0.35f); b.Relacher(UnityEngine.InputSystem.Key.A);
        await b.Attendre(0.12f);
        b.OuvrirPlanche(960, 540, 2, 2);
        Vector3 p = h.transform.position;
        b.PhotoMonde(p + new Vector3(-4.5f, 1.6f, -8f), p + new Vector3(0f, 0.4f, -1f), 45f);
        await b.Attendre(3f);
        b.ToutRelacher();
        p = h.transform.position;
        b.PhotoMonde(p + new Vector3(-3f, 1.7f, -9f), p + new Vector3(0f, 0f, -2f), 50f);
        b.PhotoMonde(p + h.transform.TransformDirection(new Vector3(-1.6f, 1.1f, -4.2f)), p + h.transform.TransformDirection(new Vector3(-0.5f, 0f, -2.2f)), 40f);
        b.PhotoMonde(p + new Vector3(0f, 9f, -12f), p + new Vector3(0f, 0f, -5f), 45f);
        b.FermerPlanche("traces_pneus");
        TracesPneus.Effacer();
        Object.Destroy(rue);
        EssaisVoiture.Ranger(b, h);
    }
}
