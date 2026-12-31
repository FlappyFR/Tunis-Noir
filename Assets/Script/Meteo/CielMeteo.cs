using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Le ciel de Tunis (docs/CIEL.md) : le seul service qui rassemble l'air, les nuages, les astres, l'horizon et la lueur de la ville, et qui les donne aux autres systèmes.
/// JourEtNuit place le soleil et la lune ; ici on ajoute le temps qu'il fait (docs/METEO.md, partie 10), chaque image, à partir de la valeur de l'heure. LumiereConduite ajoute ses décalages par-dessus.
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
    /// <summary>Ce que le jour laisse de lumière au milieu de la nuit, sans lampe : plus avec la pleine lune, ou sous des nuages qui renvoient la ville (Eclairement).</summary>
    public static float Nuit { get; private set; } = 0.05f;
    /// <summary>Part du soleil ou de la lune que les nuages laissent passer jusqu'au joueur.</summary>
    public static float Passe => Instance != null && Instance.pris ? CarteNuages.Passe : 1f;
    public static PresagesCiel Presages => Instance != null ? Instance.presages : null;
    public Atmosphere Air => atmosphere; public NuagesCiel Nuages => image; public DetailsCiel Details => details; public PresagesCiel Signes => presages;
    /// <summary>Les heures défilent (Réveil) : le ciel court avec elles.</summary>
    public bool Defile { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() { Instance = null; Actif = true; Eclair = ArcEnCiel = Chaleur = 0f; Direct = Clarte = 1f; Nuit = 0.05f; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)] private static void Creer() { Instance = new GameObject("Ciel de la météo").AddComponent<CielMeteo>(); DontDestroyOnLoad(Instance.gameObject); }

    private static readonly int AstreId = Shader.PropertyToID("_CielAstre"), NuitId = Shader.PropertyToID("_CielNuit"), AirId = Shader.PropertyToID("_CielAir"), VoileId = Shader.PropertyToID("_CielVoile"), SoleilNuagesId = Shader.PropertyToID("_CielSoleilNuages"), MoyenId = Shader.PropertyToID("_CielMoyen"), LuneId = Shader.PropertyToID("_CielLune"), EclairId = Shader.PropertyToID("_CielEclair"), HautId = Shader.PropertyToID("_CielHaut"), PluieId = Shader.PropertyToID("_CielPluie"), VersionId = Shader.PropertyToID("versionCiel"), RayonsId = Shader.PropertyToID("_CielRayons");

    private Atmosphere atmosphere; private NuagesCiel image; private Material calcul; private UnityEngine.Rendering.CommandBuffer ordres;
    private Etoiles etoiles; private HorizonCiel horizonCiel; private LueurVille lueur; private PresagesCiel presages; private DetailsCiel details;
    private double totalAvant = -1d; private EtatMeteo etatAvant; private int calmeApres; private Vector2 eclairOu; private Vector2 voileGlisse; private bool toutDeSuite = true;
    private Material ciel, air;
    private Light soleil;
    private bool pris, brouillardAvant;
    private Color couleurAvant;
    private FogMode modeAvant;
    private float densiteAvant, ombresAvant, finDeLaPluie = -999f, finDeLArc = -999f;
    private Material skyboxAvant;
    private Vector4 vu = new Vector4(-9f, 0f, 0f, 0f);
    private float prochainReflet;
    private MeshRenderer nappe;
    private MaterialPropertyBlock bloc;
    private Volume volume;
    private VolumeProfile profil;
    private ColorAdjustments couleurs;
    private bool pleuvait;

    private void Awake() { Foudre.EclairVu += Eclairer; CarteNuages.Charge += Refaire; HeureJeu.Saute += Sauter; }
    private void Eclairer(Vector3 ou, float km) { var c = OeilDuJoueur.Camera; if (c != null) eclairOu = new Vector2(ou.x - c.transform.position.x, ou.z - c.transform.position.z); }
    private void Refaire() => toutDeSuite = true;
    private void Sauter(double heures) { if (!Defile) toutDeSuite = true; }

    private void OnDestroy()
    {
        Rendre();
        Foudre.EclairVu -= Eclairer; CarteNuages.Charge -= Refaire; HeureJeu.Saute -= Sauter;
        atmosphere?.Dispose(); image?.Dispose(); CarteNuages.Jeter(); ordres?.Release(); if (calcul != null) Destroy(calcul);
        if (ciel != null) Destroy(ciel);
        if (air != null) Destroy(air);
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

        var oeil = OeilDuJoueur.Camera; Vector3 ici = oeil != null ? oeil.transform.position : Vector3.zero, regard = oeil != null ? oeil.transform.forward : Vector3.forward;
        double total = HeureJeu.Total, saut = totalAvant < 0d ? 99d : total - totalAvant; totalAvant = total; int jourAn = Climat.JourDeLAnnee(HeureJeu.Jour);
        bool net = toutDeSuite || etatAvant.de != e.de && etatAvant.vers != e.de && etatAvant.vers != e.vers || Mathf.Abs(e.passage - etatAvant.passage) > 0.3f && etatAvant.vers == e.vers && etatAvant.de == e.de; toutDeSuite = false; etatAvant = e;
        // Réveil : les heures filent, image après image. Un saut sec refait tout le ciel d'un coup
        if (System.Math.Abs(saut) > 0.0004d * System.Math.Max(1f, HeureJeu.Vitesse) * System.Math.Max(dt, 0.001f) * 6d && saut is > 0d and < 0.6d && HeureJeu.Vitesse <= 60f) { Defile = !net; calmeApres = 20; } else if (System.Math.Abs(saut) >= 0.6d || saut < 0d) net = true; else if (calmeApres > 0) calmeApres--; else Defile = false;
        var fa = FicheCiel.De(e.de); var fb = FicheCiel.De(e.vers); presages.Suivre(ici, h, net); CarteNuages.Regler(e, presages.Orage, CouchesCiel.Nuages ? presages.Enclume : Vector4.zero);
        float k = EtatMeteo.Passage(0f, 1f, CarteNuages.Arrivee), poudre = Mathf.Max(e.poussiere, Mathf.Lerp(fa.ocre, fb.ocre, k) * e.poussiere);
        float aerosols = Mathf.Lerp(Mathf.Lerp(Mathf.Min(fa.aerosols, 4f), Mathf.Min(fb.aerosols, 4f), k), 12f, poudre) * (1f + 0.9f * presages.SoirRouge); Etoiles.FicheAerosols = aerosols;

        // La lumière : sous les nuages, elle vient de partout et ne fait plus d'ombre nette
        Direct = e.lumiere * (1f - 0.88f * voile);
        soleil.intensity *= Direct;
        soleil.shadowStrength = Mathf.Lerp(ombresAvant, 0.25f, voile);
        if (e.poussiere > 0f) soleil.color *= Color.Lerp(Color.white, new Color(1f, 0.66f, 0.36f), e.poussiere);
        Color t = Color.Lerp(Color.white, new Color(0.90f, 0.96f, 1.06f), EtatMeteo.Passage(0.5f, 12f, e.pluie) + couvert * 0.4f);
        t = Color.Lerp(t, new Color(0.92f, 0.86f, 1.08f), orage * 0.7f);
        t = Color.Lerp(t, new Color(1.18f, 0.88f, 0.55f), e.poussiere);
        if (e.neige > 0f) t = Color.Lerp(t, new Color(0.88f, 0.97f, 1.18f), e.neige);

        // L'air, puis l'ambiance de la ville lue dans ses tables : moyenne sur huit directions, sans le soleil
        atmosphere.Suivre(h, aerosols, poudre);
        float pleine = Lune.PartEclairee * Mathf.Clamp01(jour.HauteurLune / 15f) * (1f - clair);
        Color nuit = new Color(0.0036f, 0.0056f, 0.0112f) * (1f + 0.9f * pleine), gris = Color.white * (0.32f * e.lumiere + 0.05f);
        float lampes = lueur.Suivre(ici, 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-9f, 0f, h)), Mathf.Lerp(fa.lueur, fb.lueur, k), jour.Nord);
        Couvrir(jour, clair, voile);
        float diffus = e.lumiere * Mathf.Lerp(1f, 1.45f, voile) + Eclair * (0.7f - clair * 0.4f);
        // La nuit, un ciel couvert renvoie un peu la lumière de la ville : on distingue toujours quelqu'un à 15 m
        diffus = Mathf.Lerp(Mathf.Max(diffus, 0.85f), diffus, clair);
        RenderSettings.ambientSkyColor *= t * diffus; RenderSettings.ambientEquatorColor *= t * diffus; RenderSettings.ambientGroundColor *= t * diffus; RenderSettings.ambientLight *= t * diffus;
        RenderSettings.ambientIntensity *= diffus;
        if (clair < 1f)
        {
            // La pleine lune, ou les nuages qui renvoient les lampes : une nuit couverte est plus claire qu'une nuit sans lune
            Color plus = (t * Color.Lerp(new Color(0.27f, 0.28f, 0.31f), new Color(0.32f, 0.275f, 0.235f), couvert * 0.8f) * voile + new Color(0.050f, 0.062f, 0.088f) * pleine * (1f - voile)) * (1f - clair);
            RenderSettings.ambientSkyColor += plus; RenderSettings.ambientEquatorColor += plus * 0.85f; RenderSettings.ambientGroundColor += plus * 0.5f; RenderSettings.ambientLight += plus;
        }
        RenderSettings.reflectionIntensity *= Mathf.Lerp(1f, 1.1f, voile);
        Clarte = clair * e.lumiere; Nuit = 0.035f + 0.030f * pleine * Direct + 0.020f * voile;

        // L'air sous les nuages, dans la brume ou dans le sable : on est dedans, et il a une couleur à lui
        Color airEpais = Color.Lerp(new Color(0.016f, 0.017f, 0.021f), new Color(0.60f, 0.64f, 0.68f) * (0.25f + 0.85f * e.lumiere), clair);
        airEpais = Color.Lerp(airEpais, Color.Lerp(new Color(0.034f, 0.021f, 0.011f), new Color(0.74f, 0.47f, 0.22f), clair) * (0.55f + e.lumiere), Mathf.Clamp01(e.poussiere * 2f)); // dès que le mur est là, l'air est ocre
        if (e.neige > 0f) airEpais = Color.Lerp(airEpais, Color.Lerp(new Color(0.055f, 0.062f, 0.080f), new Color(0.75f, 0.79f, 0.85f), clair), e.neige);
        // Le couchant se voit encore à travers un air épais
        if (soir > 0f && atmosphere.Prete) { Color bas = atmosphere.Bas; bas /= Mathf.Max(0.001f, Atmosphere.Clair(bas)); airEpais = Color.Lerp(airEpais, bas * Atmosphere.Clair(airEpais), 0.6f * soir); }
        airEpais += new Color(1f, 0.52f, 0.20f) * (lampes * (0.45f + 0.35f * e.neige));
        float epais = CouchesCiel.Brume ? Mathf.Clamp01(Mathf.Max(Mathf.Max(couvert * 0.92f, e.brume), Mathf.Max(e.poussiere * 2f, e.neige))) : 0f;

        // L'horizon : la couleur du ciel, là où regarde la caméra. À la visibilité annoncée, il ne reste que 2 % de l'image
        Vector3 bord = Vector3.ProjectOnPlane(regard, Vector3.up); bord = bord.sqrMagnitude > 0.001f ? bord.normalized : Vector3.forward; bord.y = 0.017f;
        Vector3 vs = jour.VersLeSoleil; Color horizon = atmosphere.Lire(Mathf.Atan2(vs.x * bord.z - vs.z * bord.x, vs.x * bord.x + vs.z * bord.z), 0.017f) + nuit * (1f + 1.6f * Mathf.Exp(-0.085f)) + lueur.Lire(bord);
        horizon = horizonCiel.Suivre(Color.Lerp(horizon, airEpais, epais), net) + new Color(0.5f, 0.55f, 0.7f) * (Eclair * 0.05f); horizon.a = 1f;
        Brouillard = horizon;
        if (!EffetsEau.CameraDansLEau)
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = horizon.gamma;
            RenderSettings.fogDensity = 1.978f / Mathf.Max(20f, e.visibilite);
        }

        // Les nuages : la carte glisse, l'image se refait carreau par carreau
        var q = QualiteCiel.Actuelle; Vector3 vers = -(soleil.transform.rotation * Vector3.forward); bool lune = Astres.Lune(h); if (!lune && h < 1.2f) vers = vs;
        float fois = Defile ? 20f : 1f; CarteNuages.Avancer(e, Time.unscaledDeltaTime > 0.2f ? dt : Mathf.Min(dt, 0.1f), fois); CarteNuages.Calculer(calcul, ordres);
        if (CouchesCiel.Nuages) image.Suivre(Defile ? QualiteCiel.TailleDuDefilement : q.taille, Defile ? QualiteCiel.DureeDuDefilement : q.duree, q.pas, ici, vers, net);
        else Shader.SetGlobalVector("_CielNuages", Vector4.zero);
        // Des ombres de nuages glissent sur la rue quand c'est nuageux
        float force = CouchesCiel.Ombre && CouchesCiel.Nuages ? EtatMeteo.Passage(1f, 20f, e.nuages) * (1f - EtatMeteo.Passage(65f, 90f, e.nuages)) * clair * (1f - Mathf.Max(e.brume, e.poussiere)) : 0f;
        CarteNuages.Ombrer(soleil, calcul, ordres, ici, force, net);

        // Le dessin du ciel
        Arc(e, h);
        Vector3 vent = e.VersOu; voileGlisse += new Vector2(vent.x, vent.z) * (dt * fois * Mathf.Max(12f, e.vent * 0.8f));
        Color haut = lune ? atmosphere.Traverse(jour.HauteurLune, 1500f) * (0.055f * pleine) : atmosphere.Traverse(h, 2500f) * (2.0f * Mathf.Clamp01(0.10f + Atmosphere.Clarte(h) / 0.26f));
        Color moyen = Color.Lerp(atmosphere.Moyenne + nuit * 1.6f, gris * Mathf.Max(clair, 0.02f), couvert * 0.75f * clair) + new Color(1f, 0.52f, 0.20f) * (lampes * 0.10f);
        moyen = Color.Lerp(moyen, moyen * new Color(0.93f, 0.86f, 1.10f), orage * 0.25f);
        haut *= Mathf.Lerp(1f, e.lumiere, couvert);
        Shader.SetGlobalVector(AstreId, new Vector4(vs.x, vs.y, vs.z, 1f)); Shader.SetGlobalVector(NuitId, new Vector4(nuit.r, nuit.g, nuit.b, pleine)); Shader.SetGlobalVector(AirId, new Vector4(airEpais.r, airEpais.g, airEpais.b, epais));
        float monte = CouchesCiel.Brume ? HorizonCiel.HauteurDuVoile(e.visibilite) : 0.5f, cirrus = CouchesCiel.VoileHaut ? Mathf.Clamp01(Mathf.Lerp(fa.voileHaut, fb.voileHaut, k) + 0.45f * presages.Pluie) * (1f - couvert) : 0f;
        Shader.SetGlobalVector(VoileId, new Vector4(Mathf.Max(0.5f, monte) * Mathf.Deg2Rad, Mathf.Clamp01(1.4f - e.visibilite / 9000f), lampes, cirrus));
        ciel.SetVector(SoleilNuagesId, haut); ciel.SetVector(MoyenId, new Vector4(moyen.r, moyen.g, moyen.b, Mathf.Lerp(1.7f, 2.7f, couvert) * Mathf.Lerp(1f, 0.55f, EtatMeteo.Passage(8f, 60f, e.pluie))));
        ciel.SetVector(LuneId, new Vector4(vers.x, vers.y, vers.z, ArcEnCiel)); ciel.SetVector(EclairId, new Vector4(eclairOu.x, eclairOu.y, Eclair * 1.6f, 2600f));
        ciel.SetVector(HautId, new Vector4(voileGlisse.x, voileGlisse.y, 1f / Mathf.Max(1f, Mathf.Lerp(fa.etirement, fb.etirement, k)), presages.Pluie * (1f - couvert) * Mathf.Clamp01((lune ? jour.HauteurLune : h) / 10f)));
        // Il pleut ailleurs avant de pleuvoir ici
        float avant = presages.AvantLaPluie; Vector3 au = -vent; ciel.SetVector(PluieId, new Vector4(au.x, au.z, Mathf.Lerp(0.55f, 0.25f, Mathf.Clamp01(avant)), CouchesCiel.Signes && avant is > 0f and < 1f && e.pluie < 0.1f ? 0.75f * EtatMeteo.Passage(1f, 0.7f, avant) : 0f));
        ciel.SetFloat(RayonsId, q.rayons && CouchesCiel.Nuages && !lune ? EtatMeteo.Passage(24f, 8f, h) * EtatMeteo.Passage(-1f, 2f, h) * EtatMeteo.Passage(25f, 60f, e.nuages) * (1f - e.pluie / 5f) : 0f);
        ciel.SetFloat(VersionId, atmosphere.Version);
        if (RenderSettings.skybox != ciel) RenderSettings.skybox = ciel;

        etoiles.Suivre(new Etoiles.Donnees { oeil = ici, soleil = h, nuit = 1f - clair, clair = clair, tremble = 0.35f + 0.9f * presages.VentDemain + 0.4f * Mathf.Clamp01(e.vent / 60f), sable = e.poussiere, brume = e.brume, auSoleil = atmosphere.Traverse(h, 50f), aLaLune = atmosphere.Traverse(jour.HauteurLune, 50f), jour = jourAn }, jour);
        details.Suivre(ici, e, h, cirrus, atmosphere.Moyenne + nuit, haut, jourAn, jour.Nord);
        Lune.Suivre(h);

        // Les reflets et l'ambiance pris dans le ciel : seulement quand il a vraiment changé
        Color me = atmosphere.Moyenne; var etat = new Vector4(Mathf.Sqrt(Atmosphere.Clair(me) + 0.0004f) * 2f, e.nuages / 60f, e.lumiere, e.poussiere + e.brume + e.neige + me.r / Mathf.Max(0.0001f, me.b) * 0.5f * clair);
        if (net || Time.unscaledTime >= prochainReflet && (etat - vu).sqrMagnitude > 0.0025f && Eclair <= 0f) { prochainReflet = Time.unscaledTime + 2f; vu = etat; DynamicGI.UpdateEnvironment(); }

        Epaisseur(e, horizon, clair);
        Colorer(e, orage, clair);
    }

    // La couleur vient du ciel calculé ; la force, de la courbe de LUMIERE.md, que JourEtNuit vient de poser : la rue garde sa clarté
    private void Couvrir(JourEtNuit jour, float clair, float voile)
    {
        if (!atmosphere.Prete || clair <= 0f) return;
        Color C(Color pose, Color lue, float part) { Color p = pose.linear; float y = Atmosphere.Clair(p); lue *= y / Mathf.Max(1e-5f, Atmosphere.Clair(lue)); Color r = Color.Lerp(p, lue, part * clair * (1f - 0.7f * voile)).gamma; r.a = 1f; return r; }
        Color s = C(RenderSettings.ambientSkyColor, atmosphere.Haut, 0.55f); RenderSettings.ambientSkyColor = RenderSettings.ambientLight = s; RenderSettings.ambientEquatorColor = C(RenderSettings.ambientEquatorColor, atmosphere.Bas, 0.6f);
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
            ciel.SetTexture("_VoieLactee", Resources.Load<Texture2D>("Meteo/Ciel/VoieLactee")); ciel.SetTexture("_VoileHaut", Resources.Load<Texture2D>("Meteo/Ciel/VoileHaut"));
            calcul = new Material(Resources.Load<Shader>("Meteo/Nuages")) { hideFlags = HideFlags.HideAndDontSave }; ordres = new UnityEngine.Rendering.CommandBuffer { name = "Nuages" };
            atmosphere = new Atmosphere(); image = new NuagesCiel(calcul, ordres);
            T Enfant<T>(string nom) where T : Component { var o = new GameObject(nom); o.transform.SetParent(transform, false); return o.AddComponent<T>(); }
            etoiles = Enfant<Etoiles>("Étoiles, soleil et lune"); horizonCiel = Enfant<HorizonCiel>("Horizon"); presages = Enfant<PresagesCiel>("Présages"); details = Enfant<DetailsCiel>("Détails du ciel");
            lueur = FindAnyObjectByType<LueurVille>(); if (lueur == null) lueur = Enfant<LueurVille>("Lueur de la ville");
        }
        JourEtNuit.CielPris = true;
        if (lueur == null) { lueur = FindAnyObjectByType<LueurVille>(); if (lueur == null) lueur = new GameObject("Lueur de la ville").AddComponent<LueurVille>(); } // celle de la scène est partie avec elle
        etoiles.Montrer(true); details.Montrer(true); toutDeSuite = true;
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
        if (etoiles != null) etoiles.Montrer(false); if (details != null) details.Montrer(false);
        if (nappe != null) nappe.enabled = false;
        if (volume != null && volume.enabled) { volume.enabled = false; EffetsImage.Demander(this, false); }
        (Direct, Clarte, ArcEnCiel, Chaleur, Nuit, soleil) = (1f, 1f, 0f, 0f, 0.05f, null);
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
