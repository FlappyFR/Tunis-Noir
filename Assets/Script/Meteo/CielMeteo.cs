using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Le ciel et la lumière du temps qu'il fait (docs/METEO.md, partie 10). JourEtNuit place le soleil et la lune selon l'heure ; ici on y ajoute les nuages, le voile, le brouillard et la couleur,
/// chaque image, à partir de la valeur de l'heure. LumiereConduite ajoute ses décalages par-dessus. Par beau temps, il ne reste que le ciel.
/// </summary>
[DefaultExecutionOrder(-989)] // juste après JourEtNuit
[AddComponentMenu("")] // créé tout seul
public class CielMeteo : MonoBehaviour
{
    public static bool Actif { get; set; } = true;
    public static CielMeteo Instance { get; private set; }
    /// <summary>Éclair en cours, de 0 à 1 (voir Foudre).</summary>
    public static float Eclair { get; set; }
    /// <summary>Lumière qu'il reste au soleil ou à la lune, directe, de 0 à 1 et plus.</summary>
    public static float Direct { get; private set; } = 1f;
    /// <summary>Lumière du jour, 0 la nuit, 1 en plein soleil : les phares des autres s'allument sous 0,6.</summary>
    public static float Clarte { get; private set; } = 1f;
    public static Color Brouillard { get; private set; }
    /// <summary>Luminosité que la canicule ajoute à l'image. Posée par ExpositionJeu.</summary>
    public static float Chaleur { get; private set; }
    /// <summary>Il reste tant de l'arc-en-ciel, de 0 à 1.</summary>
    public static float ArcEnCiel { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() { Instance = null; Actif = true; Eclair = ArcEnCiel = Chaleur = 0f; Direct = Clarte = 1f; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)] private static void Creer() { Instance = new GameObject("Ciel de la météo").AddComponent<CielMeteo>(); DontDestroyOnLoad(Instance.gameObject); }

    private static readonly int AstreId = Shader.PropertyToID("_Astre"), LuneId = Shader.PropertyToID("_Lune"), BrouillardId = Shader.PropertyToID("_Brouillard"), NuagesId = Shader.PropertyToID("_Nuages"), ReglageId = Shader.PropertyToID("_Reglage"), TeinteId = Shader.PropertyToID("_Teinte");
    private static readonly int SeuilId = Shader.PropertyToID("_Seuil"), ForceId = Shader.PropertyToID("_Force");

    private Material ciel, air, nuages;
    private Light soleil;
    private bool pris, brouillardAvant;
    private Color couleurAvant;
    private FogMode modeAvant;
    private float densiteAvant, ombresAvant, tour, finDeLaPluie = -999f, finDeLArc = -999f;
    private Material skyboxAvant;
    private Vector4 vu = new Vector4(-9f, 0f, 0f, 0f);
    private float prochainReflet;
    private RenderTexture ombre;
    private float ombreFaite = -1f;
    private Vector2 glisse;
    private MeshRenderer nappe;
    private MaterialPropertyBlock bloc;
    private Volume volume;
    private VolumeProfile profil;
    private ColorAdjustments couleurs;
    private bool pleuvait;

    private void OnDestroy()
    {
        Rendre();
        if (ciel != null) Destroy(ciel);
        if (air != null) Destroy(air);
        if (nuages != null) Destroy(nuages);
        if (ombre != null) Destroy(ombre);
        if (volume != null) Destroy(volume.gameObject);
        if (profil != null) Destroy(profil);
        if (nappe != null) Destroy(nappe.GetComponent<MeshFilter>().sharedMesh);
    }

    private void Update()
    {
        var jour = JourEtNuit.DeLaScene;
        if (!Actif || !Meteo.Actif || !JourEtNuit.Actif || jour == null || jour.Soleil == null) { Rendre(); return; }
        if (!pris || soleil != jour.Soleil) { Rendre(); Prendre(jour); }
        var e = Meteo.Etat;
        float dt = Time.deltaTime, h = jour.Hauteur;
        float clair = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-7f, 12f, h)), soir = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-9f, -1f, h)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(4f, 20f, h)));
        float couvert = EtatMeteo.Passage(55f, 95f, e.nuages), voile = Mathf.Max(couvert, e.brume * 0.85f, e.poussiere * 0.9f), orage = Orageux(e);

        // La lumière : sous les nuages, elle vient de partout et ne fait plus d'ombre nette
        // Couvert : le quart du soleil. Vent de sable : 40 % (docs/LUMIERE.md, partie 2)
        Direct = e.lumiere * (1f - Mathf.Lerp(0.5455f, 0.123f, e.poussiere) * voile);
        soleil.intensity *= Direct;
        soleil.shadowStrength = Mathf.Lerp(Mathf.Lerp(ombresAvant, 0.25f, voile), 0.12f, e.poussiere);
        if (e.poussiere > 0f) soleil.color *= Color.Lerp(Color.white, new Color(1f, 0.66f, 0.36f), e.poussiere);
        Color t = Color.Lerp(Color.white, new Color(0.90f, 0.96f, 1.06f), EtatMeteo.Passage(0.5f, 12f, e.pluie) + couvert * 0.4f);
        t = Color.Lerp(t, new Color(0.92f, 0.86f, 1.08f), orage * 0.7f);
        t = Color.Lerp(t, new Color(1.18f, 0.88f, 0.55f), e.poussiere);
        if (e.neige > 0f) t = Color.Lerp(t, new Color(0.88f, 0.97f, 1.18f), e.neige);
        // Couvert : l'ambiance monte à 1,3. Sous la grosse pluie, le ciel est trop épais pour ça
        float diffus = e.lumiere * Mathf.Lerp(Mathf.Lerp(1f, 1.45f, voile), 2.05f, couvert * (1f - EtatMeteo.Passage(1f, 30f, e.pluie)) * (1f - e.neige)) + Eclair * (0.7f - clair * 0.4f);
        // La nuit, un ciel couvert renvoie un peu la lumière de la ville : on distingue toujours quelqu'un à 15 m
        diffus = Mathf.Lerp(Mathf.Max(diffus, 0.85f), diffus, clair);
        RenderSettings.ambientSkyColor *= t * diffus; RenderSettings.ambientEquatorColor *= t * diffus; RenderSettings.ambientGroundColor *= t * diffus; RenderSettings.ambientLight *= t * diffus;
        RenderSettings.ambientIntensity *= diffus;
        if (voile > 0f && clair < 1f)
        {
            Color lueur = t * new Color(0.27f, 0.28f, 0.31f) * (voile * (1f - clair));
            RenderSettings.ambientSkyColor += lueur; RenderSettings.ambientEquatorColor += lueur * 0.85f; RenderSettings.ambientGroundColor += lueur * 0.5f; RenderSettings.ambientLight += lueur;
        }
        RenderSettings.reflectionIntensity *= Mathf.Lerp(1f, 1.1f, voile);
        Clarte = clair * e.lumiere;

        // Le brouillard : à la visibilité annoncée, il ne reste que 2 % de l'image
        Color horizon = Color.Lerp(new Color(0.011f, 0.017f, 0.033f), new Color(0.50f, 0.64f, 0.80f), clair);
        horizon = Color.Lerp(horizon, new Color(0.62f, 0.38f, 0.28f), soir * 0.6f);
        horizon = Color.Lerp(horizon, Color.Lerp(new Color(0.036f, 0.041f, 0.053f), new Color(0.60f, 0.64f, 0.68f), clair) * Mathf.Lerp(1f, 0.55f + e.lumiere, clair), Mathf.Max(couvert, e.brume));
        horizon = Color.Lerp(horizon, Color.Lerp(new Color(0.060f, 0.036f, 0.018f), new Color(0.74f, 0.47f, 0.22f), clair) * (0.55f + e.lumiere), Mathf.Clamp01(e.poussiere * 2f)); // dès que le mur est là, l'air est ocre
        if (e.neige > 0f) horizon = Color.Lerp(horizon, Color.Lerp(new Color(0.075f, 0.085f, 0.115f), new Color(0.75f, 0.79f, 0.85f), clair), e.neige);
        horizon = Color.Lerp(horizon, new Color(0.88f, 0.87f, 0.83f), EtatMeteo.Passage(36f, 42f, e.temperature) * clair * 0.6f * (1f - e.poussiere));
        horizon += new Color(0.5f, 0.55f, 0.7f) * (Eclair * 0.22f);
        horizon.a = 1f;
        Brouillard = horizon;
        if (!EffetsEau.CameraDansLEau)
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = horizon.gamma;
            // Un soir de canicule, l'air est lourd : 3 km (docs/LUMIERE.md, partie 7)
            float vue = e.ciel == Ciel.Canicule ? Mathf.Lerp(e.visibilite, Mathf.Min(e.visibilite, 3000f), EtatMeteo.Passage(15f, 18f, HeureJeu.Heure)) : e.visibilite;
            RenderSettings.fogDensity = 1.978f / Mathf.Max(20f, vue);
        }

        // Le ciel
        tour = Mathf.Repeat(tour + dt * (0.00012f + e.vent * 0.000016f) * Mathf.Clamp(HeureJeu.Vitesse / 24f, 0f, 20f), 1f);
        Vector3 vers = -(soleil.transform.rotation * Vector3.forward);
        bool lune = h <= -4f;
        Vector3 astre = lune ? jour.VersLeSoleil : vers;
        Arc(e, h);
        ciel.SetVector(AstreId, new Vector4(astre.x, astre.y, astre.z, h));
        ciel.SetVector(LuneId, new Vector4(vers.x, vers.y, vers.z, lune ? Mathf.InverseLerp(-4f, -9f, h) : 0f));
        ciel.SetVector(BrouillardId, new Vector4(horizon.r, horizon.g, horizon.b, Mathf.Clamp(e.visibilite / 700f, 0.12f, 14f)));
        ciel.SetVector(NuagesId, new Vector4(EtatMeteo.Passage(2f, 55f, e.nuages), couvert, Mathf.Clamp01(EtatMeteo.Passage(4f, 30f, e.pluie) + orage), Eclair));
        ciel.SetVector(ReglageId, new Vector4(tour, Mathf.Lerp(1f, 0.55f + 0.5f * Mathf.Min(1.1f, e.lumiere), couvert), Mathf.Max(e.poussiere, e.brume), ArcEnCiel));
        ciel.SetVector(TeinteId, t * (1f + 0.2f * (1f - clair) * e.neige * 4f));
        if (RenderSettings.skybox != ciel) RenderSettings.skybox = ciel;
        // Les reflets et l'ambiance pris dans le ciel : seulement quand il a vraiment changé
        var ici = new Vector4(h / 40f, e.nuages / 60f, e.lumiere, e.poussiere + e.brume + e.neige);
        if (Time.unscaledTime >= prochainReflet && (ici - vu).sqrMagnitude > 0.0025f && Eclair <= 0f) { prochainReflet = Time.unscaledTime + 1.5f; vu = ici; DynamicGI.UpdateEnvironment(); }

        Ombres(e, dt, clair);
        Epaisseur(e, horizon, clair);
        Colorer(e, orage, clair);
    }

    /// <summary>Le ciel vire au violet avant l'orage, puis pendant.</summary>
    private static float Orageux(in EtatMeteo e) => EtatMeteo.Passage(12f, 40f, e.pluie) * (e.orage ? 1f : 0.6f) + (e.pluie < 12f && Foudre.Approche > 0f ? Foudre.Approche * (1f - e.pluie / 12f) : 0f);

    private void Prendre(JourEtNuit jour)
    {
        var l = soleil = jour.Soleil;
        pris = true;
        (brouillardAvant, couleurAvant, modeAvant, densiteAvant, ombresAvant, skyboxAvant) = (RenderSettings.fog, RenderSettings.fogColor, RenderSettings.fogMode, RenderSettings.fogDensity, l.shadowStrength, jour.CielDOrigine);
        if (ciel == null)
        {
            ciel = new Material(Resources.Load<Shader>("Meteo/Ciel")) { hideFlags = HideFlags.HideAndDontSave };
            ciel.SetTexture("_Epars", Resources.Load<Texture2D>("Meteo/Ciel/NuagesEpars")); ciel.SetTexture("_Couvert", Resources.Load<Texture2D>("Meteo/Ciel/CielCouvert"));
            ciel.SetTexture("_Orage", Resources.Load<Texture2D>("Meteo/Ciel/CielDOrage")); ciel.SetTexture("_LuneImage", Resources.Load<Texture2D>("Meteo/Ciel/Lune"));
        }
        JourEtNuit.CielPris = true;
        vu.x = -9f; prochainReflet = 0f;
    }

    private void Rendre()
    {
        if (!pris) return;
        pris = false;
        JourEtNuit.CielPris = false;
        (RenderSettings.fog, RenderSettings.fogColor, RenderSettings.fogMode, RenderSettings.fogDensity) = (brouillardAvant, couleurAvant, modeAvant, densiteAvant);
        RenderSettings.skybox = skyboxAvant;
        if (soleil != null) { soleil.shadowStrength = ombresAvant; soleil.cookie = null; }
        if (nappe != null) nappe.enabled = false;
        if (volume != null && volume.enabled) { volume.enabled = false; EffetsImage.Demander(this, false); }
        (Direct, Clarte, ArcEnCiel, Chaleur, soleil) = (1f, 1f, 0f, 0f, null);
        DynamicGI.UpdateEnvironment();
    }

    // ------------------------------------------------------------------
    // L'arc-en-ciel : le soleil revient juste après la pluie, le matin ou le soir, une fois sur quatre
    // ------------------------------------------------------------------

    private void Arc(in EtatMeteo e, float h)
    {
        bool pleut = e.pluie > 0.5f;
        if (pleuvait && !pleut) finDeLaPluie = Time.time;
        pleuvait = pleut;
        if (!pleut && Time.time - finDeLaPluie < 300f && e.nuages < 75f && h is > 2f and < 38f && finDeLaPluie > 0f)
        {
            if (Hasard.De("arc", (long)(HeureJeu.Total / 2d)) < 0.25f) finDeLArc = Time.time + 60f;
            finDeLaPluie = -999f;
        }
        ArcEnCiel = Mathf.MoveTowards(ArcEnCiel, Time.time < finDeLArc && !pleut && h > 0f ? 1f : 0f, Time.deltaTime / 8f);
    }
    /// <summary>Un arc-en-ciel tout de suite (panneau, essais).</summary>
    public void MontrerLArc() => finDeLArc = Time.time + 60f;

    // ------------------------------------------------------------------
    // Des ombres de nuages glissent sur la rue quand c'est nuageux
    // ------------------------------------------------------------------

    private void Ombres(in EtatMeteo e, float dt, float clair)
    {
        float force = Mathf.Clamp01(EtatMeteo.Passage(8f, 45f, e.nuages) * (1f - EtatMeteo.Passage(65f, 90f, e.nuages))) * clair * (1f - Mathf.Max(e.brume, e.poussiere));
        if (force < 0.02f) { if (soleil.cookie != null) soleil.cookie = null; return; }
        if (ombre == null) { ombre = new RenderTexture(512, 512, 0, RenderTextureFormat.R8) { wrapMode = TextureWrapMode.Mirror, name = "Ombre des nuages", useMipMap = false }; ombreFaite = -1f; }
        if (Mathf.Abs(force - ombreFaite) > 0.03f || !ombre.IsCreated())
        {
            ombreFaite = force;
            if (nuages == null) { nuages = new Material(Resources.Load<Shader>("Meteo/OmbreDesNuages")) { hideFlags = HideFlags.HideAndDontSave }; nuages.SetTexture("_Epars", Resources.Load<Texture2D>("Meteo/Ciel/NuagesEpars")); }
            nuages.SetFloat(SeuilId, EtatMeteo.Passage(2f, 55f, e.nuages)); nuages.SetFloat(ForceId, 0.72f * force);
            Graphics.Blit(null, ombre, nuages, 0);
        }
        if (soleil.cookie != ombre) soleil.cookie = ombre;
        var plus = soleil.GetUniversalAdditionalLightData();
        plus.lightCookieSize = new Vector2(260f, 260f);
        Vector3 v = Quaternion.Inverse(soleil.transform.rotation) * (e.VersOu * (e.vent / 3.6f * 0.8f));
        glisse += new Vector2(v.x, v.y) * dt;
        plus.lightCookieOffset = glisse;
    }

    // ------------------------------------------------------------------
    // La nappe près du sol et les boules de lumière
    // ------------------------------------------------------------------

    private readonly Vector4[] lampes = new Vector4[16], teintes = new Vector4[16];
    private readonly List<(float d, LumiereDeNuit.Lampe l)> proches = new List<(float, LumiereDeNuit.Lampe)>();
    private float prochainesLampes;

    private void Epaisseur(in EtatMeteo e, Color horizon, float clair)
    {
        float nappeForce = e.brume * 0.05f + e.poussiere * 0.025f;
        float halo = (1f - clair) * Mathf.Clamp01(e.brume + e.poussiere * 0.6f + e.neige * 0.8f + EtatMeteo.Passage(2f, 40f, e.pluie) * 0.4f);
        bool oui = nappeForce > 0.001f || halo > 0.02f;
        var cam = OeilDuJoueur.Camera;
        if (!oui || cam == null || EffetsEau.CameraDansLEau) { if (nappe != null && nappe.enabled) { nappe.enabled = false; Shader.SetGlobalInt("_LampesMeteoNombre", 0); } return; }
        if (nappe == null)
        {
            air = new Material(Resources.Load<Shader>("Meteo/Air")) { hideFlags = HideFlags.HideAndDontSave };
            nappe = GrandEcran("Air épais", transform, air);
            bloc = new MaterialPropertyBlock();
        }
        nappe.enabled = true;
        if (Time.unscaledTime >= prochainesLampes)
        {
            prochainesLampes = Time.unscaledTime + 0.5f;
            proches.Clear();
            Vector3 o = cam.transform.position;
            if (halo > 0.02f) foreach (var x in LumiereDeNuit.Allumees) if (x.dehors && x.zone == null && !x.Perdue) { float d = (x.Place - o).sqrMagnitude; if (d < 14400f) proches.Add((d, x)); }
            proches.Sort((a, b) => a.d.CompareTo(b.d));
        }
        int n = Mathf.Min(16, proches.Count);
        for (int i = 0; i < n; i++)
        {
            var l = proches[i].l;
            if (l.Perdue || !l.allumee) { lampes[i] = teintes[i] = Vector4.zero; continue; }
            Vector3 p = l.Place;
            lampes[i] = new Vector4(p.x, p.y, p.z, l.Portee);
            teintes[i] = l.Couleur.linear * (l.lumiere != null && l.lumiere.useColorTemperature ? Mathf.CorrelatedColorTemperatureToRGB(l.lumiere.colorTemperature) : Color.white) * (0.05f * Mathf.Min(1.5f, Mathf.Sqrt(Mathf.Max(0f, l.Intensite)) * 0.4f));
        }
        Shader.SetGlobalVectorArray("_LampesMeteo", lampes); Shader.SetGlobalVectorArray("_LampesMeteoCouleur", teintes); Shader.SetGlobalInt("_LampesMeteoNombre", n);
        // Elle se déchire d'abord en hauteur : la nappe reste quand le haut s'éclaircit
        bloc.SetVector("_NappeCouleur", new Vector4(horizon.r, horizon.g, horizon.b, nappeForce));
        bloc.SetVector("_Nappe", new Vector4(Sol(cam.transform.position), e.poussiere > e.brume ? 6f : 1.8f, halo, 0f));
        bloc.SetVectorArray("_Lampe", lampes); bloc.SetVectorArray("_LampeCouleur", teintes); bloc.SetInt("_Lampes", n);
        nappe.SetPropertyBlock(bloc);
    }

    private float sol, prochainSol;
    private float Sol(Vector3 o)
    {
        if (Time.time < prochainSol) return sol;
        prochainSol = Time.time + 1f;
        if (Physics.Raycast(o, Vector3.down, out var t, 200f, ~0, QueryTriggerInteraction.Ignore)) sol = t.point.y;
        return sol;
    }

    /// <summary>Un triangle qui couvre toute l'image, dessiné avec les objets transparents.</summary>
    public static MeshRenderer GrandEcran(string nom, Transform parent, Material m)
    {
        var mesh = new Mesh { name = "Écran", vertices = new[] { new Vector3(-1f, -1f), new Vector3(-1f, 3f), new Vector3(3f, -1f) }, triangles = new[] { 0, 1, 2 }, bounds = new Bounds(Vector3.zero, Vector3.one * 20000f) };
        var o = new GameObject(nom);
        o.transform.SetParent(parent, false);
        o.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = o.AddComponent<MeshRenderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.motionVectorGenerationMode = MotionVectorGenerationMode.Camera;
        return r;
    }

    // ------------------------------------------------------------------
    // La couleur de l'image
    // ------------------------------------------------------------------

    private void Colorer(in EtatMeteo e, float orage, float clair)
    {
        float eau = EtatMeteo.Passage(0.5f, 12f, e.pluie), chaud = EtatMeteo.Passage(36f, 42f, e.temperature) * clair * (1f - e.poussiere);
        float force = Mathf.Max(eau, e.poussiere, chaud, orage, e.neige);
        Chaleur = 0.12f * chaud;
        bool oui = force > 0.01f;
        if (volume == null)
        {
            if (!oui) return;
            volume = EffetsImage.Volume("Couleur du temps", transform, EffetsImage.Neutre + 0.5f, out profil);
            couleurs = profil.Add<ColorAdjustments>();
            volume.enabled = false;
        }
        if (volume.enabled != oui) { volume.enabled = oui; EffetsImage.Demander(this, oui); }
        if (!oui) return;
        Color f = Color.Lerp(Color.white, new Color(0.93f, 0.98f, 1.04f), eau);
        f = Color.Lerp(f, new Color(0.97f, 0.93f, 1.06f), orage * 0.8f);
        f = Color.Lerp(f, new Color(1.06f, 0.95f, 0.78f), e.poussiere);
        f = Color.Lerp(f, new Color(1.03f, 1.01f, 0.96f), chaud);
        couleurs.colorFilter.Override(f);
        couleurs.saturation.Override(-14f * eau - 10f * e.poussiere - 16f * chaud);
        couleurs.contrast.Override(-6f * e.poussiere - 7f * chaud);
    }
}
