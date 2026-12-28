using UnityEngine;

/// <summary>
/// Ce qu'on voit et ce qu'on entend dans l'eau : éclaboussures, ronds, bulles, gouttes, traces de pas mouillées, voile bleu et sons étouffés.
/// Écoute Nage, Apnee et Mouille. Ne change jamais le mouvement.
/// </summary>
[DefaultExecutionOrder(210)] // après la caméra et tout le corps
[RequireComponent(typeof(Nage), typeof(Apnee), typeof(Mouille))]
[DisallowMultipleComponent]
public class EffetsEau : MonoBehaviour
{
    [Tooltip("Voile de l'eau quand la caméra est dessous.")] [SerializeField] private Color teinte = new Color(0.05f, 0.21f, 0.26f, 0.38f);
    [Tooltip("On voit jusqu'à environ 2,5 / cette valeur, en mètres.")] [SerializeField] private float brume = 0.13f;
    [Tooltip("Sous l'eau, on n'entend plus les sons plus aigus que cela, en hertz.")] [SerializeField] private float frequenceSousLEau = 520f;

    /// <summary>La caméra est sous l'eau.</summary>
    public bool CameraSousLEau { get; private set; }
    /// <summary>Son le plus aigu entendu, en hertz.</summary>
    public float Frequence { get; private set; } = 22000f;
    public int Bulles { get; private set; }
    public int Traces { get; private set; }

    private Nage nage;
    private Apnee apnee;
    private Mouille mouille;
    private MoteurDeplacement moteur;
    private AnimationCorps corps;
    private Squelette squelette;
    private ThirdPersonController personnage;
    private AudioLowPassFilter filtre;
    private AudioSource ambiance, tete;
    private UnityEngine.UI.Image voile;
    private float prochainesBulles, prochaineGoutte, tempsAvant, prochaineToux, prochainRond, oreille;
    private int touxRestantes;
    private bool brouillardPris, brouillardAvant;
    private Color couleurAvant;
    private FogMode modeAvant;
    private float densiteAvant;

    /// <summary>Le brouillard est celui de l'eau : la météo n'y touche pas.</summary>
    public static bool CameraDansLEau { get; private set; }
    private static ParticleSystem gouttes, ronds, bulles, traces;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() { gouttes = ronds = bulles = traces = null; CameraDansLEau = false; }

    private static SonsDuCorps Sons => SonsDuCorps.ParDefaut;

    private void Awake()
    {
        nage = GetComponent<Nage>();
        apnee = GetComponent<Apnee>();
        mouille = GetComponent<Mouille>();
        moteur = GetComponent<MoteurDeplacement>();
        corps = GetComponent<AnimationCorps>();
        squelette = GetComponent<Squelette>();
        personnage = GetComponent<ThirdPersonController>();
    }

    private void OnEnable()
    {
        nage.EntreeEau += SurEntree;
        nage.Emerge += SurEmerge;
        apnee.Battement += SurBattement;
        apnee.Inspire += SurInspiration;
        apnee.Tousse += SurToux;
        corps.PiedPose += SurPas;
    }

    private void OnDisable()
    {
        nage.EntreeEau -= SurEntree;
        nage.Emerge -= SurEmerge;
        apnee.Battement -= SurBattement;
        apnee.Inspire -= SurInspiration;
        apnee.Tousse -= SurToux;
        corps.PiedPose -= SurPas;
        Sortir();
        if (filtre != null) { filtre.enabled = false; Frequence = 22000f; }
        if (ambiance != null) ambiance.Stop();
    }

    private void OnDestroy() { if (voile != null) Destroy(voile.gameObject); if (filtre != null) Destroy(filtre); }

    // ------------------------------------------------------------------
    // Évènements
    // ------------------------------------------------------------------

    private Vector3 SurLEau(Vector3 p) => new Vector3(p.x, nage.Eau != null ? nage.Eau.Surface + 0.015f : p.y, p.z);

    // Entrer dans l'eau : rien en marchant, un geyser en tombant de haut
    private void SurEntree(float hauteur)
    {
        Vector3 p = SurLEau(squelette.Valide && hauteur > 0f && nage.EnPlongeon ? squelette.Bassin.position + nage.Axe(120f) * 0.7f : transform.position);
        if (hauteur < 0.15f) { Gerbe(p, 10, 0.9f, 0.18f); Rond(p, 0.5f, 0.5f); SonsDuJeu.Jouer(Sons.pasDansLEau, p, 1.5f, 25f, 0.8f); return; }
        float force = Mathf.InverseLerp(0.2f, 8f, hauteur) * (nage.EnPlongeon ? 0.55f : 1f); // un plongeon propre éclabousse moins
        Gerbe(p, Mathf.RoundToInt(Mathf.Lerp(40f, 170f, force)), Mathf.Lerp(2f, 6.5f, force), Mathf.Lerp(0.25f, 0.55f, force));
        for (int i = 0; i < 3; i++) Rond(p + new Vector3(Random.Range(-0.2f, 0.2f), 0f, Random.Range(-0.2f, 0.2f)), Mathf.Lerp(1.1f, 2.6f, force) * (0.6f + 0.35f * i), 0.75f);
        SonsDuJeu.Jouer(force > 0.12f ? Sons.grosseEclaboussure : Sons.petiteEclaboussure, p, 3f, Mathf.Lerp(30f, 80f, force), Mathf.Lerp(0.6f, 1f, force));
        nuage = Mathf.Lerp(0.35f, 1.1f, force);
    }

    private float nuage;

    private void SurEmerge()
    {
        if (!squelette.Valide) return;
        Vector3 p = SurLEau(squelette.Tete.position);
        Gerbe(p, 14, 1.2f, 0.2f);
        Rond(p, 0.8f, 0.6f);
        SonsDuJeu.Jouer(Sons.petiteEclaboussure, p, 1.5f, 25f, 0.6f);
    }

    private void SurPas(int pied)
    {
        if (!squelette.Valide || nage.EnCours) return;
        Vector3 p = squelette.Jambes[pied].bas.position;
        float v = moteur.VitesseSol;
        if (nage.Profondeur > 0.02f)
        {
            if (v < 0.2f) return;
            float force = Mathf.InverseLerp(0.4f, 5f, v), peu = Mathf.InverseLerp(0.9f, 0.1f, nage.Profondeur);
            Vector3 e = SurLEau(p);
            Gerbe(e, Mathf.RoundToInt(Mathf.Lerp(3f, 26f, force) * (0.35f + 0.65f * peu)), Mathf.Lerp(0.5f, 2.6f, force), 0.14f);
            Rond(e, 0.35f + 0.5f * force, 0.5f);
            SonsDuJeu.Jouer(Sons.pasDansLEau, e, 1.5f, 25f, Mathf.Lerp(0.35f, 1f, force));
        }
        else if (mouille.Valeur > 0.08f && moteur.AuSol && moteur.Rayon(p + Vector3.up * 0.25f, Vector3.down, 0.6f, out var sol) && sol.normal.y > 0.9f)
        {
            Trace(sol.point, squelette.Jambes[pied].pointe.position - p, mouille.Valeur);
            if (mouille.Valeur > 0.5f && v > 0.5f) SonsDuJeu.Jouer(Sons.pasDansLEau, p, 1f, 10f, 0.16f);
        }
    }

    // Le cœur et la respiration sont dans la tête du joueur : l'eau ne les étouffe pas
    private void DansLaTete(SonVarie son, float volume)
    {
        if (!EstLeJoueur || son == null || !son.Choisir(out var fichier, out float force, out float ton)) return;
        if (tete == null)
        {
            tete = gameObject.AddComponent<AudioSource>();
            tete.playOnAwake = false;
            tete.spatialBlend = 0f;
            tete.bypassListenerEffects = true;
        }
        tete.pitch = ton;
        tete.PlayOneShot(fichier, force * volume);
    }

    private bool EstLeJoueur => personnage != null && personnage.CameraPied != null;
    private Vector3 Bouche => squelette.Valide ? squelette.Tete.position + squelette.Tete.rotation * Quaternion.Inverse(squelette.ReposTete) * new Vector3(0f, 0.03f, 0.12f) : transform.position + Vector3.up * 1.6f;

    private void SurBattement(float force) => DansLaTete(Sons.coeur, 0.25f + 0.75f * force);
    private void SurInspiration(float force) => SonsDuJeu.Jouer(Sons.inspiration, Bouche, 1f, 20f, 0.3f + 0.7f * force, squelette.Valide ? squelette.Tete : transform);
    private void SurToux() => (touxRestantes, prochaineToux) = (3, Time.time + 0.55f);

    // ------------------------------------------------------------------
    // Chaque image
    // ------------------------------------------------------------------

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        if (EstLeJoueur) { VoirSousLEau(); Etouffer(dt); }
        if (touxRestantes > 0 && Time.time >= prochaineToux)
        {
            touxRestantes--;
            prochaineToux = Time.time + Random.Range(0.45f, 0.62f);
            if (!nage.TeteSousLEau) SonsDuJeu.Jouer(Sons.toux, Bouche, 1.5f, 30f, 1f, squelette.Tete);
        }
        if (!squelette.Valide) return;
        if (nage.EnCours) { Nager(dt); Buller(dt); }
        else if (nage.Profondeur > 0.25f && moteur.VitesseSol > 0.3f && Time.time >= prochainRond) { prochainRond = Time.time + 0.45f; Rond(SurLEau(transform.position), 0.6f + nage.Profondeur * 0.4f, 0.35f); }
        Goutter(dt);
    }

    // Les gestes de nage font de l'écume et du bruit, au moment où la main entre dans l'eau
    private void Nager(float dt)
    {
        if (nage.Eau == null) return;
        float t = corps.DureeDuGeste > 0f ? corps.TempsDuGeste / corps.DureeDuGeste : 0f, avant = tempsAvant;
        tempsAvant = t;
        if (nage.Phase == PhaseNage.Surface)
        {
            bool Passe(float m) => avant < m && t >= m && t - avant < 0.5f;
            if (corps.GesteEnCours == Geste.Crawl)
            {
                for (int c = 0; c < 2; c++)
                {
                    Vector3 main = squelette.Bras[c].pointe.position;
                    bool dessus = main.y > nage.Eau.Surface;
                    if (mainDessus[c] && !dessus) { Vector3 p = SurLEau(main); Gerbe(p, 10, 1.4f, 0.12f); Rond(p, 0.45f, 0.55f); SonsDuJeu.Jouer(Sons.brassee, p, 2f, 35f, 0.9f); }
                    mainDessus[c] = dessus;
                }
                // Les battements de jambes font mousser l'eau derrière lui
                if (Time.time >= prochainRond) { prochainRond = Time.time + 0.16f; Vector3 p = SurLEau(squelette.Jambes[Random.Range(0, 2)].bas.position); Gerbe(p, 5, 1f, 0.1f); Rond(p, 0.4f, 0.4f); }
            }
            else if (corps.GesteEnCours == Geste.Brasse)
            {
                if (Passe(0.25f)) { SonsDuJeu.Jouer(Sons.brassee, SurLEau(transform.position), 2f, 25f, 0.55f); for (int c = 0; c < 2; c++) Rond(SurLEau(squelette.Bras[c].pointe.position), 0.5f, 0.4f); }
            }
            else if (Time.time >= prochainRond) { prochainRond = Time.time + 0.8f; Rond(SurLEau(squelette.Bassin.position), 0.75f, 0.3f); }
        }
        else if (nage.Phase == PhaseNage.Canard && nage.Milieu.y > nage.Eau.Surface - 1.1f && Time.time >= prochainRond)
        {
            prochainRond = Time.time + 0.1f;
            Vector3 p = SurLEau(squelette.Jambes[0].bas.position);
            Gerbe(p, 5, 1.1f, 0.13f);
            Rond(p, 0.5f, 0.4f);
        }
    }

    private readonly bool[] mainDessus = new bool[2];

    private void Buller(float dt)
    {
        if (nage.Eau == null) return;
        // Le nuage de bulles d'une grande entrée dans l'eau
        if (nuage > 0f)
        {
            nuage -= dt;
            for (int i = 0; i < 4; i++)
            {
                Vector3 p = Vector3.Lerp(squelette.Tete.position, squelette.Jambes[Random.Range(0, 2)].bas.position, Random.value) + Random.insideUnitSphere * 0.25f;
                Bulle(p, nage.Vitesse * 0.35f + Random.insideUnitSphere * 0.5f, Random.Range(0.012f, 0.05f), 0.55f);
            }
        }
        if (!nage.TeteSousLEau) { prochainesBulles = Time.time + 0.5f; return; }
        if (Time.time < prochainesBulles) return;
        // Plus il manque d'air, moins il en laisse échapper ; les spasmes en font sortir d'un coup
        float air = apnee.Air;
        int nombre = air > 50f ? Random.Range(4, 8) : air > 30f ? Random.Range(2, 5) : air > 15f ? Random.Range(1, 3) : Random.Range(6, 12);
        prochainesBulles = Time.time + (air > 50f ? Random.Range(1.1f, 1.8f) : air > 30f ? Random.Range(2.2f, 3.4f) : air > 15f ? Random.Range(3f, 4.5f) : 0.8f) * (nage.Rapide ? 0.6f : 1f);
        for (int i = 0; i < nombre; i++) Bulle(Bouche + Random.insideUnitSphere * 0.04f, nage.Vitesse * 0.5f + Random.insideUnitSphere * 0.18f, Random.Range(0.008f, 0.026f), 0.7f);
        SonsDuJeu.Jouer(Sons.bulles, Bouche, 1.5f, 18f, air > 50f ? 0.6f : air > 15f ? 0.4f : 0.9f, squelette.Tete);
    }

    private void Goutter(float dt)
    {
        if (mouille.Valeur <= 0.02f || nage.EnCours || Time.time < prochaineGoutte) return;
        prochaineGoutte = Time.time + Mathf.Lerp(1.6f, 0.035f, Mathf.Pow(mouille.Valeur, 3f)) * Random.Range(0.6f, 1.4f);
        int c = Random.Range(0, 2);
        Transform os = Random.Range(0, 5) switch { 0 => squelette.Bras[c].bas, 1 => squelette.Bras[c].milieu, 2 => squelette.Tete, 3 => squelette.Jambes[c].milieu, _ => squelette.Bassin };
        if (os.position.y - transform.position.y > mouille.Hauteur + 0.1f) return;
        Goutte(os.position + Random.insideUnitSphere * 0.07f + Vector3.down * 0.05f, moteur.Vitesse * 0.8f + Vector3.down * 0.2f, Random.Range(0.008f, 0.014f), 0.8f);
        if (moteur.VitesseSol < 0.3f && Random.value < 0.12f) SonsDuJeu.Jouer(Sons.goutte, transform.position, 0.8f, 8f, mouille.Valeur);
    }

    // ------------------------------------------------------------------
    // Vue et sons sous l'eau
    // ------------------------------------------------------------------

    private void VoirSousLEau()
    {
        Vector3 oeil = personnage.CameraPied.transform.position;
        bool dessous = personnage.CameraPied.isActiveAndEnabled && ZoneEau.Au(oeil) != null;
        if (dessous == CameraSousLEau) return;
        if (!dessous) { Sortir(); return; }
        CameraSousLEau = true;
        if (voile == null)
        {
            var cadre = InterfaceJeu.Etendre(InterfaceJeu.Cadre("Sous l'eau", InterfaceJeu.Racine, Vector2.zero, Vector2.zero, Vector2.zero));
            cadre.SetAsFirstSibling();
            voile = cadre.gameObject.AddComponent<UnityEngine.UI.Image>();
            voile.raycastTarget = false;
        }
        voile.color = teinte;
        voile.enabled = true;
        (brouillardAvant, couleurAvant, modeAvant, densiteAvant, brouillardPris) = (RenderSettings.fog, RenderSettings.fogColor, RenderSettings.fogMode, RenderSettings.fogDensity, true);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(teinte.r * 1.5f, teinte.g * 1.5f, teinte.b * 1.5f);
        RenderSettings.fogDensity = brume;
    }

    private void Sortir()
    {
        CameraSousLEau = false;
        if (voile != null) voile.enabled = false;
        if (!brouillardPris) return;
        brouillardPris = false;
        (RenderSettings.fog, RenderSettings.fogColor, RenderSettings.fogMode, RenderSettings.fogDensity) = (brouillardAvant, couleurAvant, modeAvant, densiteAvant);
    }

    // L'oreille est celle du personnage : la tête à moitié dans l'eau, le son change à chaque mouvement
    private void Etouffer(float dt)
    {
        float sous = 0f;
        if (squelette.Valide && nage.Eau != null && moteur.enabled)
        {
            float vague = Mathf.Sin(Time.time * 2.3f) * 0.015f + Mathf.Sin(Time.time * 3.7f) * 0.01f;
            sous = Mathf.InverseLerp(-0.05f, 0.09f, nage.Eau.Surface + vague - (squelette.Tete.position.y + 0.04f));
        }
        oreille = Mathf.MoveTowards(oreille, sous, dt / 0.08f);
        if (oreille > 0f && filtre == null)
        {
            var ecoute = FindAnyObjectByType<AudioListener>();
            if (ecoute == null) return;
            if (!ecoute.TryGetComponent(out filtre)) filtre = ecoute.gameObject.AddComponent<AudioLowPassFilter>();
        }
        Frequence = Mathf.Exp(Mathf.Lerp(Mathf.Log(22000f), Mathf.Log(frequenceSousLEau), oreille));
        if (filtre != null) { filtre.enabled = oreille > 0f; filtre.cutoffFrequency = Frequence; }
        if (Sons.sousLEau == null) return;
        if (ambiance == null)
        {
            if (oreille <= 0f) return;
            ambiance = gameObject.AddComponent<AudioSource>();
            (ambiance.clip, ambiance.loop, ambiance.playOnAwake, ambiance.spatialBlend, ambiance.bypassListenerEffects) = (Sons.sousLEau, true, false, 0f, true);
        }
        ambiance.volume = 0.5f * oreille * oreille;
        if (oreille > 0f && !ambiance.isPlaying) ambiance.Play();
        else if (oreille <= 0f && ambiance.isPlaying) ambiance.Stop();
    }

    // ------------------------------------------------------------------
    // Particules
    // ------------------------------------------------------------------

    private static ParticleSystem Creer(string nom, int max, ParticleSystemRenderMode mode, float gravite)
    {
        var ps = new GameObject(nom).AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        (main.loop, main.playOnAwake, main.simulationSpace, main.maxParticles, main.gravityModifier, main.startSpeed) = (true, false, ParticleSystemSimulationSpace.World, max, gravite, 0f);
        var emission = ps.emission;
        emission.enabled = false;
        var forme = ps.shape;
        forme.enabled = false;
        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = VehicleFx.LoadMaterial("Dust");
        r.renderMode = mode;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return ps;
    }

    private static void Disparaitre(ParticleSystem ps, float debut)
    {
        var c = ps.colorOverLifetime;
        c.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, debut), new GradientAlphaKey(0f, 1f) });
        c.color = g;
    }

    private static void Goutte(Vector3 p, Vector3 v, float taille, float opacite)
    {
        if (gouttes == null)
        {
            gouttes = Creer("Gouttes d'eau", 700, ParticleSystemRenderMode.Stretch, 1f);
            var r = gouttes.GetComponent<ParticleSystemRenderer>();
            r.velocityScale = 0.035f;
            r.lengthScale = 1.3f;
            Disparaitre(gouttes, 0.7f);
        }
        float n = Random.Range(0.85f, 1f);
        gouttes.Emit(new ParticleSystem.EmitParams { position = p, velocity = v, startSize = taille, startLifetime = Random.Range(0.45f, 0.75f), startColor = new Color(0.86f * n, 0.93f * n, 0.96f * n, opacite) }, 1);
    }

    private static void Gerbe(Vector3 p, int nombre, float vitesse, float rayon)
    {
        for (int i = 0; i < nombre; i++)
        {
            Vector2 r = Random.insideUnitCircle;
            Vector3 v = new Vector3(r.x * 0.45f, Random.Range(0.35f, 1f), r.y * 0.45f) * (vitesse * Random.Range(0.5f, 1f));
            Goutte(p + new Vector3(r.x, 0f, r.y) * rayon, v, Random.Range(0.012f, 0.034f) * Mathf.Lerp(0.8f, 1.5f, vitesse / 6f), Random.Range(0.35f, 0.75f));
        }
    }

    // Un rond d'écume qui s'élargit à la surface
    private static void Rond(Vector3 p, float largeur, float opacite)
    {
        if (ronds == null)
        {
            ronds = Creer("Ronds dans l'eau", 160, ParticleSystemRenderMode.HorizontalBillboard, 0f);
            var t = ronds.sizeOverLifetime;
            t.enabled = true;
            t.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.25f, 0f, 2.2f), new Keyframe(1f, 1f, 0.2f, 0f)));
            Disparaitre(ronds, 0.15f);
        }
        ronds.Emit(new ParticleSystem.EmitParams { position = p, startSize = largeur * 1.7f, startLifetime = Random.Range(0.9f, 1.4f), rotation = Random.Range(0f, 360f), startColor = new Color(0.9f, 0.96f, 0.98f, opacite * 0.45f) }, 1);
    }

    private void Bulle(Vector3 p, Vector3 v, float taille, float opacite)
    {
        if (nage.Eau == null || p.y > nage.Eau.Surface) return;
        if (bulles == null)
        {
            bulles = Creer("Bulles", 500, ParticleSystemRenderMode.Billboard, -0.12f); // elles montent
            var l = bulles.limitVelocityOverLifetime;
            (l.enabled, l.limit, l.dampen) = (true, 0.55f, 0.18f);
            var b = bulles.noise;
            (b.enabled, b.strength, b.frequency) = (true, 0.12f, 1.4f);
            Disparaitre(bulles, 0.9f);
        }
        // Elles s'arrêtent à la surface
        float vie = Mathf.Clamp((nage.Eau.Surface - p.y) / 0.5f, 0.15f, 7f);
        bulles.Emit(new ParticleSystem.EmitParams { position = p, velocity = v + Vector3.up * 0.3f, startSize = taille * 1.6f, startLifetime = vie, startColor = new Color(0.85f, 0.96f, 1f, opacite) }, 1);
        Bulles++;
    }

    private void Trace(Vector3 p, Vector3 vers, float force)
    {
        if (traces == null)
        {
            traces = Creer("Traces mouillées", 220, ParticleSystemRenderMode.HorizontalBillboard, 0f);
            Disparaitre(traces, 0.4f);
        }
        float cap = Quaternion.LookRotation(Vector3.ProjectOnPlane(vers, Vector3.up)).eulerAngles.y;
        traces.Emit(new ParticleSystem.EmitParams { position = p + Vector3.up * 0.012f + Quaternion.Euler(0f, cap, 0f) * Vector3.forward * 0.07f, startSize3D = new Vector3(0.15f, 0.36f, 1f), rotation3D = new Vector3(0f, 0f, cap), startLifetime = Random.Range(18f, 28f), startColor = new Color(0.05f, 0.05f, 0.055f, 0.55f * Mathf.Clamp01(force * 1.3f)) }, 1);
        Traces++;
    }
}
