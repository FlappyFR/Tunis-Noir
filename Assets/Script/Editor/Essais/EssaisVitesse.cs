using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

/// <summary>Le flou et la sensation de vitesse (docs/FLOU_DE_VITESSE.md).</summary>
public static partial class EssaisVitesse
{
    private const string G = "Vitesse";

    /// <summary>Prend la place de la caméra de voiture après elle : un point fixe par rapport à la voiture, pour mesurer.</summary>
    [DefaultExecutionOrder(290)]
    internal class OeilFixe : MonoBehaviour
    {
        public Transform voiture;
        public Vector3 place, vers;
        public float champ = 58f;
        private void LateUpdate()
        {
            if (voiture == null) return;
            transform.SetPositionAndRotation(voiture.TransformPoint(place), Quaternion.LookRotation(voiture.TransformDirection(vers), Vector3.up));
            GetComponent<Camera>().fieldOfView = champ;
        }
    }

    /// <summary>Garde une voiture à cette vitesse, droit devant : des mesures toujours pareilles.</summary>
    internal class Rouler : MonoBehaviour
    {
        public float kmh;
        private void FixedUpdate()
        {
            var c = GetComponent<Rigidbody>();
            Vector3 v = transform.forward * (kmh / 3.6f);
            v.y = c.linearVelocity.y;
            c.linearVelocity = v;
            c.angularVelocity = Vector3.zero;
        }
    }

    private static Material blanc, noir;
    private static Material Uni(Color c) => new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = c };

    private static GameObject Tige(Transform parent, Vector3 place, float epaisseur, float hauteur = 6f, Material m = null)
    {
        var o = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Object.DestroyImmediate(o.GetComponent<Collider>());
        o.transform.SetParent(parent, false);
        o.transform.localPosition = place;
        o.transform.localScale = new Vector3(epaisseur, hauteur, epaisseur);
        o.GetComponent<Renderer>().sharedMaterial = m != null ? m : blanc;
        return o;
    }

    /// <summary>Le joueur au volant d'une voiture neuve, dans la grande ligne droite (x = -110).</summary>
    internal static async Awaitable<Habitacle> AuVolant(Banc b, float z = -170f)
    {
        await b.Placer(new Vector3(-20f, 0f, 0f));
        OptionsDuJoueur.Actuelles.flou = 100;
        var h = await EssaisVoiture.Auto(b, new Vector3(-110f, 0.05f, z));
        b.Joueur.GetComponent<PlayerVehicleInteraction>().MonterToutDeSuite(h.GetComponent<EnterableVehicle>());
        await b.Image(20);
        return h;
    }

    // Largeur d'une tige claire sur fond noir, en pixels : la largeur de sa bande de lumière à mi-hauteur
    private static float Largeur(Color32[] image, int l, int h, int milieu, int autour)
    {
        var somme = new float[autour * 2];
        for (int x = 0; x < somme.Length; x++)
            for (int y = h / 2 - 60; y < h / 2 + 60; y++) { int k = milieu - autour + x; if (k >= 0 && k < l) somme[x] += image[y * l + k].g; }
        float max = somme.OrderByDescending(v => v).Take(3).Last();
        if (max < 120f * 3f) return 0f;
        return somme.Count(v => v > max * 0.5f);
    }

    private static Color32[] Lire(RenderTexture rt)
    {
        var t = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false, true);
        var avant = RenderTexture.active;
        RenderTexture.active = rt;
        t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
        RenderTexture.active = avant;
        var p = t.GetPixels32();
        Object.Destroy(t);
        return p;
    }

    /// <summary>Longueur du flou d'une rangée de tiges, à cette distance et à cette vitesse, moins leur propre largeur.</summary>
    [Essai(G, 900)]
    public static async Awaitable LongueurDuFlou(Banc b)
    {
        (blanc, noir) = (Uni(Color.white), Uni(Color.black));
        var h = await AuVolant(b);
        var flou = Object.FindAnyObjectByType<FlouVitesse>();
        b.Vrai("le flou est posé sur la caméra", flou != null);
        var decor = new GameObject("Tiges").transform;
        const float cote = 3f; // l'œil est à 3 m à droite de la voiture et regarde à droite
        for (int i = 0; i < 80; i++) Tige(decor, new Vector3(-110f + cote + 5f, 2f, -170f + i * 4f), 0.03f);
        var fond = Tige(decor, new Vector3(-110f + cote + 5.1f, 2f, 0f), 0.1f, 40f, noir);
        fond.transform.localScale = new Vector3(0.1f, 40f, 400f);
        // URP étale chaque point selon son propre mouvement : le fond est donc juste derrière les tiges. Une tige est aussi fixée à la voiture
        var avecElle = Tige(h.transform, new Vector3(cote + 4f, 1f, 1.2f), 0.03f, 2f);
        avecElle.transform.localPosition = new Vector3(cote + 4f, 2.6f, 1.2f);

        var oeil = flou.gameObject.AddComponent<OeilFixe>();
        (oeil.voiture, oeil.place, oeil.vers) = (h.transform, new Vector3(cote, 1.6f, 0f), Vector3.right);
        var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var cam = flou.GetComponent<Camera>();
        OeilDuJoueur.Imposer(cam);
        cam.targetTexture = rt;
        var r = h.gameObject.AddComponent<Rouler>();

        float derniereZ = 0f;
        // Mesure la tige la plus proche du milieu de l'image
        async Awaitable<float> Mesurer(float kmh, float fps, string photo = null)
        {
            Time.captureDeltaTime = 1f / fps;
            h.transform.position = new Vector3(-110f, h.transform.position.y, -170f);
            Physics.SyncTransforms();
            r.kmh = kmh;
            await b.Attendre(0.6f);
            float somme = 0f; int n = 0;
            for (int i = 0; i < 60 && n < 5; i++)
            {
                await b.Image();
                float z = cam.transform.position.z, proche = Mathf.Round((z + 170f) / 4f) * 4f - 170f - z;
                // L'œil regarde à droite : ce qui est devant la voiture est à gauche de l'image
                if (Mathf.Abs(proche) > 0.75f) continue;
                await b.FinImage();
                await b.Image(); // l'image dessinée est celle de la fin de l'image d'avant
                z = derniereZ;
                proche = Mathf.Round((z + 170f) / 4f) * 4f - 170f - z;
                var p = Lire(rt);
                if (photo != null) { var t = new Texture2D(1920, 1080, TextureFormat.RGBA32, false); t.SetPixels32(p); System.IO.File.WriteAllBytes($"Logs/Photos/{photo}.jpg", t.EncodeToJPG(90)); Object.Destroy(t); photo = null; }
                somme += Largeur(p, 1920, 1080, 960 - Mathf.RoundToInt(proche / 5f * 974f), 170);
                n++;
            }
            return n > 0 ? somme / n : -1f;
        }
        void Noter(ScriptableRenderContext c, Camera x) { if (x == cam) derniereZ = x.transform.position.z; }
        RenderPipelineManager.beginCameraRendering += Noter;
        try
        {
            float repos = await Mesurer(0f, 60f);
            b.Vrai("à l'arrêt, la tige est nette", repos is > 3f and < 10f, $"{repos:0} pixels");
            float a = await Mesurer(50f, 60f, "vitesse_poteaux_50");
            b.Note($"intensité {flou.Intensite:0.00}, réglage d'URP allumé : {flou.Allume}");
            b.Egal("à 50 km/h, un poteau à 5 m : 34 pixels de flou", a, 33.8f, 33.8f * 0.2f);
            float c30 = await Mesurer(50f, 30f);
            b.Egal("même longueur à 30 images par seconde", c30, a, a * 0.15f);
            float v80 = await Mesurer(80f, 60f);
            b.Egal("à 80 km/h : 54 pixels", v80, 54f, 54f * 0.2f);
            float v12 = await Mesurer(14f, 60f) - repos;
            b.Vrai("à 14 km/h : aucun flou, effet éteint", Mathf.Abs(v12) <= 1f && !flou.Allume && !EffetsImage.Allumes, $"{v12:0} pixels");
            ReglagesVitesse.ParDefaut.longueurMaximale = 0.02f;
            float borne = await Mesurer(80f, 60f);
            b.Egal("la longueur est bornée (2 % de la largeur : 38 pixels)", borne, 38.4f, 8f);
            ReglagesVitesse.ParDefaut.longueurMaximale = 0.05f;
            OptionsDuJoueur.Actuelles.flou = 0;
            float zero = await Mesurer(80f, 60f) - repos;
            b.Vrai("réglage à 0 % : aucun flou, effets d'image éteints", Mathf.Abs(zero) <= 1f && !EffetsImage.Allumes && !cam.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>().renderPostProcessing, $"{zero:0} pixels");
            OptionsDuJoueur.Actuelles.flou = 100;

            // Ce qui roule avec nous
            async Awaitable<float> Suivie(float x, float distance)
            {
                await b.Attendre(0.5f);
                await b.FinImage(); await b.Image();
                return Largeur(Lire(rt), 1920, 1080, 960 - Mathf.RoundToInt(x / distance * 974f), 60);
            }
            decor.gameObject.SetActive(false);
            // Le même fond noir, mais porté par la voiture
            fond.SetActive(false);
            fond.transform.SetParent(h.transform, false);
            fond.transform.localPosition = new Vector3(cote + 4.2f, 2.6f, 0f);
            fond.transform.localScale = new Vector3(0.1f, 40f, 40f);
            fond.SetActive(true);
            oeil.place = new Vector3(cote, 2.6f, 0f);
            h.transform.position = new Vector3(-110f, h.transform.position.y, -170f); Physics.SyncTransforms();
            r.kmh = 0f; float s0 = await Suivie(1.2f, 4f);
            r.kmh = 80f; float s80 = await Suivie(1.2f, 4f);
            b.Vrai("à 80 km/h, ce que porte la voiture du joueur est aussi net qu'à l'arrêt", s0 > 3f && Mathf.Abs(s80 - s0) <= 1.5f, $"{s80:0} pixels, {s0:0} à l'arrêt");
            Object.Destroy(avecElle);
            var autre = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Vehicles/Carthago406/Carthago406.prefab"), h.transform.position + new Vector3(cote + 5f, 0f, 1f), Quaternion.identity);
            Tige(autre.transform, new Vector3(0f, 2.6f, 0f), 0.03f, 2f);
            // Le fond noir suit l'autre voiture
            fond.transform.SetParent(autre.transform, false);
            fond.transform.localPosition = new Vector3(1.6f, 2.6f, 0f);
            autre.AddComponent<Rouler>().kmh = 80f;
            float cotes = await Suivie(autre.transform.position.z - h.transform.position.z, 5f);
            b.Vrai("une voiture à côté, à la même vitesse, est presque nette", cotes is > 3f and < 14f, $"{cotes:0} pixels");
            Object.Destroy(autre);
        }
        finally
        {
            RenderPipelineManager.beginCameraRendering -= Noter;
            cam.targetTexture = null;
            OeilDuJoueur.Imposer(null);
            Object.Destroy(oeil);
            Object.Destroy(decor.gameObject);
            Object.Destroy(fond);
            rt.Release();
            Time.captureDeltaTime = 1f / 60f;
        }
        EssaisVoiture.Ranger(b, h);
    }

    /// <summary>Ce qui coupe ou baisse le flou : caméra qui tourne, vue arrière, choc, marche à pied. Et il ne clignote jamais.</summary>
    [Essai(G, 901)]
    public static async Awaitable QuandLeFlouBaisse(Banc b)
    {
        var h = await AuVolant(b);
        var flou = Object.FindAnyObjectByType<FlouVitesse>();
        var corps = h.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        b.Vrai("la physique de la voiture n'est pas changée", h.GetComponent<Rigidbody>().interpolation == RigidbodyInterpolation.None);
        b.Vrai("voiture et conducteur : aucun mouvement propre", corps.Length > 0 && h.GetComponentsInChildren<MeshRenderer>(true).All(r => r.motionVectorGenerationMode == MotionVectorGenerationMode.ForceNoMotion) && corps.All(r => r.motionVectorGenerationMode == MotionVectorGenerationMode.ForceNoMotion && !r.skinnedMotionVectors), $"{corps.Length} corps");
        var roule = h.gameObject.AddComponent<Rouler>();
        roule.kmh = 70f;
        await b.Attendre(1.5f);
        float normale = flou.Intensite, min = 1f, max = 0f;
        for (int i = 0; i < 240; i++) { await b.Image(); min = Mathf.Min(min, flou.Intensite); max = Mathf.Max(max, flou.Intensite); }
        b.Vrai("tout droit : l'intensité ne clignote pas", max - min < 0.02f && max > 0.5f, $"de {min:0.000} à {max:0.000}");
        b.Egal("60 images par seconde : 0,75", normale, 0.75f, 0.02f);
        // À 60 images par seconde pour 50 pas de physique : la voiture doit avancer d'autant à chaque image dessinée
        float court = 9f, longs = 0f, z = 0f, caisse = 0f; bool vue = false;
        var tole = h.GetComponentsInChildren<MeshRenderer>().OrderByDescending(r => r.bounds.size.sqrMagnitude).First().transform;
        var oeil = flou.GetComponent<Camera>();
        float juste = 70f / 3.6f / 60f, ancienne = 0f;
        void Avance(ScriptableRenderContext c, Camera x)
        {
            if (x != oeil) return;
            float a = oeil.transform.position.z;
            float c1 = tole.position.z;
            if (vue) caisse = Mathf.Max(caisse, Mathf.Abs(c1 - ancienne - juste));
            ancienne = c1;
            if (vue) { court = Mathf.Min(court, a - z); longs = Mathf.Max(longs, a - z); }
            (z, vue) = (a, true);
        }
        RenderPipelineManager.beginCameraRendering += Avance;
        await b.Image(60);
        RenderPipelineManager.beginCameraRendering -= Avance;
        b.Vrai("la carrosserie avance du même pas à chaque image", vue && caisse < juste * 0.1f, $"écart {caisse:0.000} m");
        b.Vrai("la caméra avance sans à-coups à l'écran", vue && court > juste * 0.9f && longs < juste * 1.1f, $"de {court:0.000} à {longs:0.000} m par image, attendu {juste:0.000}");
        h.transform.position = new Vector3(-110f, h.transform.position.y, -170f); Physics.SyncTransforms();
        await b.FinImage();
        b.Vrai("voiture déplacée d'un coup : pas de flou", flou.Intensite == 0f);
        await b.Attendre(0.5f);
        b.Appuyer(Key.LeftCtrl);
        int nettes = 0, coupures = flou.Coupures;
        for (int i = 0; i < 6; i++) { await b.FinImage(); if (flou.Intensite == 0f) nettes++; await b.Image(); }
        b.Vrai("changer de vue : 2 images sans flou", nettes == 2 && flou.Coupures == coupures + 1, $"{nettes} images, {flou.Coupures - coupures} coupure");
        b.Relacher(Key.LeftCtrl);
        await b.Attendre(0.6f);
        // La souris fait tourner la caméra de 200° par seconde
        async Awaitable<float> Tourner() { for (int i = 0; i < 25; i++) { b.Souris(new Vector2(200f / 60f / 0.12f, 0f)); await b.Image(); } await b.FinImage(); return flou.Rotation; }
        float sans = await Tourner();
        b.Vrai("caméra tournée vite : plus de flou au départ", sans < 0.02f, $"{sans:0.00} à {flou.Tourne:0}°/s");
        OptionsDuJoueur.Actuelles.flouEnTournant = true;
        await b.Attendre(0.8f);
        float avec = await Tourner();
        b.Egal("avec l'option : 0,3", avec, 0.3f, 0.03f);
        OptionsDuJoueur.Actuelles.flouEnTournant = false;
        await b.Attendre(3.5f);
        float avant = flou.Intensite;
        h.GetComponent<ChocsVehicule>().Simuler(Vector3.back * 3f, new Vector3(0f, 0.6f, 2f));
        await b.Image(2); await b.FinImage();
        b.Egal("un choc : flou divisé par trois", flou.Intensite, avant / 3f, 0.05f);
        await b.Attendre(0.4f);
        b.Egal("puis il revient", flou.Intensite, avant, 0.05f);
        roule.kmh = 0f;
        Object.Destroy(roule);
        await b.Attendre(0.6f);
        EssaisVoiture.Ranger(b, h);
        await b.Attendre(0.5f);
        b.Vrai("à pied : effet éteint, image d'origine", !flou.Allume && !EffetsImage.Allumes);
        b.Vrai("le conducteur descendu retrouve son mouvement propre", b.Joueur.GetComponentsInChildren<SkinnedMeshRenderer>(true).All(r => r.motionVectorGenerationMode != MotionVectorGenerationMode.ForceNoMotion));
    }
}
