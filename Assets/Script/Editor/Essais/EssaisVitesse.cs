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
            // Elle arrive en face : 25 + 25 km/h, comme un poteau à 50
            autre.transform.SetPositionAndRotation(h.transform.position + new Vector3(cote + 5f, 0f, 14f), Quaternion.Euler(0f, 180f, 0f));
            fond.transform.localPosition = new Vector3(-1.6f, 2.6f, 0f);
            Physics.SyncTransforms();
            autre.GetComponent<Rouler>().kmh = 25f;
            r.kmh = 25f;
            float face = 0f; int vues = 0;
            for (int i = 0; i < 120 && vues < 4; i++)
            {
                await b.Image();
                if (Mathf.Abs(autre.transform.position.z - cam.transform.position.z) > 0.6f) continue;
                float ecart = 0f;
                void Ecart(ScriptableRenderContext c, Camera x) { if (x == cam) ecart = autre.GetComponentsInChildren<MeshRenderer>().First(m => m.name == "Cube" && m.enabled && m.transform != fond.transform).transform.position.z - x.transform.position.z; }
                RenderPipelineManager.beginCameraRendering += Ecart;
                await b.FinImage();
                RenderPipelineManager.beginCameraRendering -= Ecart;
                face += Largeur(Lire(rt), 1920, 1080, 960 - Mathf.RoundToInt(ecart / 5f * 974f), 120); vues++;
            }
            face /= Mathf.Max(1, vues);
            // Le flou commence à 15 km/h et n'est complet qu'à 50 : à 25 km/h, il est réduit d'autant
            float prevu = 33.8f * flou.Vitesse;
            b.Egal("une voiture qui arrive en face est floue, selon la vitesse des deux", face, Mathf.Max(repos, prevu), 4f);
            Object.Destroy(autre);
            var passant = GensDEssai.Creer(new Vector3(-20f, 0f, 4f));
            b.Vrai("un passant a son propre mouvement, jambes comprises", passant.GetComponentsInChildren<SkinnedMeshRenderer>().All(x => x.motionVectorGenerationMode == MotionVectorGenerationMode.Object && x.skinnedMotionVectors));
            GensDEssai.Vider();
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
        // La piste fait 300 m : on repart du début en chemin, sans compter les images coupées par ce saut
        for (int i = 0, passer = 0; i < 3600; i++)
        {
            if (h.transform.position.z > 130f) { h.transform.position = new Vector3(-110f, h.transform.position.y, -170f); Physics.SyncTransforms(); passer = 6; }
            await b.Image();
            if (passer-- > 0) continue;
            min = Mathf.Min(min, flou.Intensite); max = Mathf.Max(max, flou.Intensite);
        }
        b.Vrai("tout droit pendant 60 s : l'intensité ne clignote pas", max - min < 0.02f && max > 0.5f, $"de {min:0.000} à {max:0.000}");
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
        roule.kmh = 100f;
        await b.Attendre(0.5f);
        b.Appuyer(Key.LeftCtrl);
        int nettes = 0, coupures = flou.Coupures;
        for (int i = 0; i < 6; i++) { await b.FinImage(); if (flou.Intensite == 0f) nettes++; await b.Image(); }
        b.Vrai("changer de vue à 100 km/h : 2 images sans flou", nettes == 2 && flou.Coupures == coupures + 1, $"{nettes} images, {flou.Coupures - coupures} coupure");
        b.Relacher(Key.LeftCtrl);
        roule.kmh = 70f;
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

    /// <summary>Les jantes : floues selon la vraie rotation de chaque roue, nettes au frein à main, jamais à l'envers.</summary>
    [Essai(G, 902)]
    public static async Awaitable Roues(Banc b)
    {
        var h = await AuVolant(b);
        var r = h.GetComponent<RoueFloue>();
        b.Vrai("à l'arrêt : la vraie jante", r != null && r.Angle(0) == 0f);
        var pousse = h.gameObject.AddComponent<Rouler>();
        async Awaitable A(float kmh) { pousse.kmh = kmh; h.transform.position = new Vector3(-110f, h.transform.position.y, -170f); Physics.SyncTransforms(); await b.Attendre(1f); }
        float rayon = h.Conduite.Voiture.GetWheelCollider(0).radius;
        float Prevu(float kmh) => Mathf.Min(60f, kmh / 3.6f / (2f * Mathf.PI * rayon) * 360f / 80f);
        await A(50f);
        b.Egal("50 km/h", r.Angle(0), Prevu(50f), 3f);
        await A(80f);
        b.Egal("80 km/h", r.Angle(0), Prevu(80f), 3f);
        await A(15f);
        b.Vrai("15 km/h : de nouveau la vraie jante", r.Angle(0) == 0f && h.Conduite.Voiture.GetWheelMesh(0).GetComponentsInChildren<MeshRenderer>().All(x => !x.forceRenderingOff));
        // De 0 à 130 km/h : à l'image, une jante ne tourne jamais à l'envers. Cinq branches : elle paraît reculer au-delà d'un demi-écart, 36°
        float pire = 0f, recule = 0f;
        for (float v = 5f; v <= 130f; v += 5f)
        {
            if (h.transform.position.z > 120f) { h.transform.position = new Vector3(-110f, h.transform.position.y, -170f); Physics.SyncTransforms(); }
            pousse.kmh = v;
            await b.Attendre(0.25f);
            pire = Mathf.Max(pire, r.Pas(0)); recule = Mathf.Min(recule, r.Pas(0));
        }
        b.Vrai("de 0 à 130 km/h : jamais à l'envers", pire < 30f && recule >= -0.5f, $"au plus {pire:0}° par image");
        Object.Destroy(pousse);
        await b.Attendre(0.1f);
        // Frein à main à 40 km/h : l'arrière se bloque
        h.transform.position = new Vector3(-110f, h.transform.position.y, -170f); h.Conduite.Corps.linearVelocity = Vector3.forward * (45f / 3.6f); Physics.SyncTransforms();
        await b.Attendre(0.4f);
        float avant = r.Angle(2);
        b.Appuyer(Key.Space);
        await b.Attendre(0.35f);
        b.Vrai("frein à main vers 40 km/h : les roues arrière redeviennent nettes, pas celles de devant", avant > 5f && r.Angle(2) == 0f && r.Angle(3) == 0f && r.Angle(0) > 5f, $"arrière {avant:0}° puis {r.Angle(2):0}° et {r.Angle(3):0}°, avant {r.Angle(0):0}°, {h.Conduite.VitesseKmh:0} km/h");
        b.ToutRelacher();
        RoueFloue.Actif = false;
        h.Conduite.Corps.linearVelocity = Vector3.forward * 20f;
        await b.Attendre(0.3f);
        b.Vrai("coupé : la vraie jante", r.Angle(0) == 0f);
        RoueFloue.Actif = true;
        h.Conduite.Corps.linearVelocity = Vector3.zero;
        await b.Attendre(0.5f);
        EssaisVoiture.Ranger(b, h);
    }

    /// <summary>La caméra réagit : champ, recul, freinage sans rebond, regard dans le virage, murs.</summary>
    [Essai(G, 903)]
    public static async Awaitable CameraQuiReagit(Banc b)
    {
        var h = await AuVolant(b);
        var vue = Object.FindAnyObjectByType<CameraVitesse>().GetComponent<CarCamera>();
        var react = vue.GetComponent<CameraVitesse>();
        var cam = vue.GetComponent<Camera>();
        await b.Attendre(1f);
        float repos = cam.fieldOfView, distance = Recul(h, vue);
        var r = h.gameObject.AddComponent<Rouler>();
        r.kmh = 80f;
        h.transform.position = new Vector3(-110f, h.transform.position.y, -190f); Physics.SyncTransforms();
        await b.Attendre(6f);
        b.Egal("à 80 km/h : 5° de champ en plus", cam.fieldOfView - repos, 5f, 0.3f);
        float debut = Recul(h, vue) - distance;
        await b.FinImage();
        b.Note($"en début d'image +{debut:0.000} m, à la fin +{Recul(h, vue) - distance:0.000} m");
        b.Egal("et 30 cm de recul", Recul(h, vue) - distance, 0.3f, 0.06f);
        Object.Destroy(r);
        // Un vrai freinage depuis 100 km/h
        h.transform.position = new Vector3(-110f, h.transform.position.y, -190f); Physics.SyncTransforms();
        h.Conduite.Corps.linearVelocity = Vector3.forward * (100f / 3.6f);
        b.Appuyer(Key.W);
        await b.Attendre(1.5f);
        b.Relacher(Key.W); b.Appuyer(Key.S);
        float pres = 0f, rebond = -1f; bool arrete = false;
        for (int i = 0; i < 900 && !arrete; i++) { await b.Image(); pres = Mathf.Min(pres, react.Ressort); arrete = h.Conduite.VitesseKmh < 1.5f; }
        b.ToutRelacher();
        for (int i = 0; i < 60; i++) { await b.Image(); rebond = Mathf.Max(rebond, react.Ressort); }
        b.Vrai("freiner de 100 à 0 : plus près, de 35 cm au maximum", arrete && pres < -0.12f && pres >= -0.351f, $"{pres * 100f:0} cm");
        b.Vrai("puis elle se stabilise sans rebond", rebond < 0.03f && Mathf.Abs(react.Ressort) < 0.01f, $"rebond {rebond * 100f:0.0} cm");
        await b.Attendre(5f);
        b.Vrai("à l'arrêt, le champ revient exactement au départ", cam.fieldOfView == repos, $"{cam.fieldOfView} pour {repos}");
        // Virage à droite
        h.transform.SetPositionAndRotation(new Vector3(-110f, h.transform.position.y, -100f), Quaternion.identity); Physics.SyncTransforms();
        h.Conduite.Corps.linearVelocity = Vector3.forward * (45f / 3.6f);
        b.Appuyer(Key.W); await b.Attendre(0.3f); b.Appuyer(Key.D);
        float lacet = 0f, penche = 0f;
        for (int i = 0; i < 80; i++) { await b.Image(); lacet = Mathf.Max(lacet, vue.LacetEnPlus); penche = Mathf.Min(penche, vue.Roulis); }
        b.Vrai("virage à droite : elle regarde vers la sortie et se penche un peu", lacet > 1.5f && lacet <= 6f && penche < -0.4f && penche >= -1.5f, $"{lacet:0.0}°, {penche:0.0}°");
        b.Souris(new Vector2(4f, 0f)); await b.Image(2); await b.Attendre(0.9f);
        b.Vrai("le joueur tourne la caméra : elle le laisse faire", Mathf.Abs(vue.LacetEnPlus) < 1f, $"{vue.LacetEnPlus:0.0}°");
        b.ToutRelacher();
        CameraVitesse.Actif = false;
        await b.Image(2);
        b.Vrai("coupée : plus aucun décalage", vue.ReculEnPlus == 0f && vue.LacetEnPlus == 0f && vue.ChampEnPlus == null);
        CameraVitesse.Actif = true;
        h.Conduite.Corps.linearVelocity = Vector3.zero;
        await b.Attendre(0.5f);
        // Un mur juste derrière la voiture : la caméra reste devant lui, même quand la voiture pousse
        h.transform.SetPositionAndRotation(new Vector3(-110f, h.transform.position.y, 0f), Quaternion.identity); Physics.SyncTransforms();
        var mur = GameObject.CreatePrimitive(PrimitiveType.Cube);
        mur.transform.position = new Vector3(-110f, 3f, -4.2f); mur.transform.localScale = new Vector3(20f, 6f, 0.4f);
        await b.Attendre(0.5f);
        float loin = 99f;
        b.Appuyer(Key.W);
        for (int i = 0; i < 20; i++) { await b.Image(); loin = Mathf.Min(loin, vue.transform.position.z + 4f); }
        b.Vrai("elle ne traverse pas le mur", loin > 0.1f, $"{loin:0.00} m devant");
        b.ToutRelacher();
        Object.Destroy(mur);
        h.Conduite.Corps.linearVelocity = Vector3.zero;
        await b.Attendre(1f);
        EssaisVoiture.Ranger(b, h);
    }
    // Par rapport à la carrosserie affichée : la position physique avance par pas de 0,02 s, soit 44 cm à 80 km/h
    private static float Recul(Habitacle h, CarCamera c)
    {
        var car = h.GetComponent<CarController>();
        Vector3 milieu = Vector3.zero;
        for (int i = 0; i < car.WheelCount; i++) milieu += car.GetWheelMesh(i).position / car.WheelCount;
        return Vector3.ProjectOnPlane(milieu - c.transform.position, Vector3.up).magnitude;
    }

    /// <summary>La photo d'une jante est prise une seule fois par modèle, quel que soit le nombre de voitures.</summary>
    [Essai(G, 905)]
    public static async Awaitable UnePhotoParModele(Banc b)
    {
        int Images() => Resources.FindObjectsOfTypeAll<RenderTexture>().Count(x => x.name.StartsWith("Jante, "));
        int une = 0;
        for (int i = 0; i < 5; i++)
        {
            var h = await AuVolant(b, -165f);
            var r = h.gameObject.AddComponent<Rouler>(); r.kmh = 60f;
            await b.Attendre(1f);
            if (i == 0) { une = RoueFloue.NombreDePhotos; b.Vrai("la première voiture prend ses photos", une is > 0 and <= 4 && h.GetComponent<RoueFloue>().Angle(0) > 5f, $"{une} photos, {h.GetComponent<RoueFloue>().Angle(0):0}°"); }
            Object.Destroy(r); await b.Image(); EssaisVoiture.Ranger(b, h); await b.Image(2);
        }
        b.Vrai("cinq voitures : aucune photo de plus, aucune image oubliée", RoueFloue.NombreDePhotos == une && Images() == une * 2, $"{RoueFloue.NombreDePhotos} photos, {Images()} images");
    }

    /// <summary>Le temps pris à la carte graphique par le flou, en 1920 × 1080.</summary>
    [Essai(G, 904)]
    public static async Awaitable CoutDuFlou(Banc b)
    {
        int cadence = Application.targetFrameRate; Application.targetFrameRate = -1; // on mesure le vrai temps d'une image
        var (h, rue) = await EssaisPhotosVitesse.DansLaRue(b, 20f);
        var e = new EssaisPhotosVitesse.Ecran();
        var r = h.gameObject.AddComponent<Rouler>();
        r.kmh = 80f;
        await b.Attendre(1f);
        // Temps d'une image entière, carte graphique comprise (on attend qu'elle ait fini), avec et sans : en alternant, pour que le reste s'annule
        async Awaitable<float> Images(int n)
        {
            double t = 0; int k = 0;
            for (int i = 0; i < n + 3; i++)
            {
                e.Attendre();
                double a = Time.realtimeSinceStartupAsDouble;
                await b.Image(); await b.FinImage();
                e.Attendre();
                if (i >= 3) { t += Time.realtimeSinceStartupAsDouble - a; k++; }
            }
            return (float)(t / k * 1000.0);
        }
        var ecarts = new System.Collections.Generic.List<float>();
        float total = 0f;
        for (int i = 0; i < 12; i++)
        {
            h.transform.position = new Vector3(h.transform.position.x, h.transform.position.y, EssaisPhotosVitesse.OrigineRue.z + 90f); Physics.SyncTransforms();
            FlouVitesse.Actif = false; float sans = await Images(15);
            FlouVitesse.Actif = true; float avec = await Images(15);
            ecarts.Add(avec - sans); total += avec;
        }
        ecarts.Sort();
        b.Note($"{SystemInfo.graphicsDeviceName} : le flou ajoute {ecarts[ecarts.Count / 2]:0.00} ms (médiane, de {ecarts[2]:0.00} à {ecarts[ecarts.Count - 3]:0.00}) à une image de {total / 12f:0.0} ms");
        e.Fermer();
        Object.Destroy(r); Object.Destroy(rue);
        h.Conduite.Corps.linearVelocity = Vector3.zero;
        Application.targetFrameRate = cadence;
        EssaisVoiture.Ranger(b, h);
    }
}
