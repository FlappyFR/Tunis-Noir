using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Feu d'une voiture. Un choc n'enflamme jamais rien : il faut un moteur qui fume énormément ET continuer de rouler avec.
///  - Le moteur chauffe tant qu'on roule ; si on s'arrête à temps, il refroidit et le feu ne prend pas.
///  - Le feu commence par de petites flammes sous le capot, gagne tout l'avant, puis l'habitacle, puis l'arrière.
///  - La carrosserie noircit au même rythme, en partant du moteur, et les vitres éclatent sous la chaleur. Le moteur lâche en route.
///  - Une fois tout brûlé, les flammes finissent par s'éteindre : il reste une épave noire.
/// Ajouté automatiquement à toutes les voitures par VehicleDamage.
/// </summary>
[RequireComponent(typeof(VehicleEngineSmoke))]
public class VehicleFire : MonoBehaviour
{
    [Header("Départ du feu")]
    [Tooltip("Niveau de fumée (0 à 1) à partir duquel continuer de rouler fait chauffer le moteur.")]
    [Range(0.1f, 1f)] [SerializeField] private float smokeNeeded = 0.7f;
    [Tooltip("Vitesse (km/h) en dessous de laquelle le moteur refroidit au lieu de chauffer.")]
    [SerializeField] private float minSpeedKmh = 10f;
    [Tooltip("Secondes à rouler à 50 km/h ou plus avant que le feu prenne. Deux fois plus long à très petite vitesse.")]
    [SerializeField] private float timeToIgnite = 25f;
    [Tooltip("Secondes à l'arrêt pour que le moteur refroidisse complètement.")]
    [SerializeField] private float coolingTime = 30f;

    [Header("Propagation")]
    [Tooltip("Secondes entre les premières flammes et la voiture entièrement en feu.")]
    [SerializeField] private float spreadTime = 75f;
    [Tooltip("Avancée du feu (0 à 1) à laquelle le moteur lâche.")]
    [Range(0f, 1f)] [SerializeField] private float engineDiesAt = 0.3f;
    [Tooltip("Secondes pendant lesquelles la voiture entière brûle avant que les flammes baissent.")]
    [SerializeField] private float fullBurnTime = 45f;

    private const float FadeTime = 25f;

    // Un foyer : il s'allume à "start" et atteint sa pleine force à "full" (avancée du feu, 0 à 1)
    private sealed class Hearth
    {
        public Vector3 position, box;
        public float start, full, scale;
        public ParticleSystem flames;
    }

    private static readonly int ToCar = Shader.PropertyToID("_ToCar"), Origin = Shader.PropertyToID("_FireOrigin"), Reach = Shader.PropertyToID("_FireReach");

    private VehicleEngineSmoke engine;
    private CarController car;
    private Sante health;
    private Rigidbody body;
    private VehicleGlassDamage glass; // absent sur les voitures sans vitres destructibles
    private Hearth[] hearths;
    private Light glow;
    private float burnedFor, length, middleZ;
    private bool burnedOut;
    private float weather = 1f, nextLook;
    /// <summary>Durée du feu par ce temps : 1 = normale.</summary>
    public float Weather => weather;

    private Material charMaterial;
    private MaterialPropertyBlock block;
    private readonly Dictionary<MeshRenderer, Soot> soots = new Dictionary<MeshRenderer, Soot>();
    private readonly List<MeshRenderer> found = new List<MeshRenderer>();
    private readonly List<Material> materials = new List<Material>();
    private float nextSearch;

    // Suie d'un morceau de la voiture. Elle garde sa place et son avancée si le morceau tombe.
    private sealed class Soot
    {
        public MeshFilter filter;
        public Matrix4x4 toCar;
        public float reach;
    }

    /// <summary>Chaleur du moteur : à 1, le feu prend.</summary>
    public float Heat { get; private set; }
    /// <summary>Avancée du feu : 0 = pas de feu, 1 = toute la voiture.</summary>
    public float Spread { get; private set; }
    public bool HasCaughtFire { get; private set; }
    /// <summary>Distance (m) brûlée autour du moteur : elle suit les flammes, et couvre toute la voiture à la fin, coins compris.</summary>
    private float BurnedReach => Mathf.Pow(Spread, 1.35f) * (length + 0.8f);
    /// <summary>Vrai tant qu'il y a des flammes.</summary>
    public bool IsBurning => HasCaughtFire && !burnedOut;

    private void Awake()
    {
        engine = GetComponent<VehicleEngineSmoke>();
        car = GetComponent<CarController>();
        health = GetComponent<Sante>();
        body = GetComponent<Rigidbody>();
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (!HasCaughtFire)
        {
            HeatUp(dt);
            if (Heat >= 1f) CatchFire();
            return;
        }
        if (burnedOut) return;

        Spread = Mathf.Min(1f, Spread + dt / Mathf.Max(spreadTime, 1f));
        if (Spread >= engineDiesAt && health != null && !health.EstHorsDeCombat) health.RecevoirDegats(health.PointsDeVie);
        if (Time.time >= nextLook) { nextLook = Time.time + 1f; weather = Meteo.Actif ? TracesEffacees.DureeDuFeu(Meteo.Etat, CarteAbri.Abrite(transform.position + Vector3.up * 1.6f)) : 1f; }
        if (Spread >= 1f) burnedFor += dt / weather; // la pluie l'éteint, le vent l'attise (docs/METEO.md, partie 6)
        float fade = 1f - Mathf.Clamp01((burnedFor - fullBurnTime) / FadeTime);
        engine.Burn(Spread, length, middleZ);
        UpdateFlames(fade);
        if (fade > 0f) return;
        burnedOut = true;
        engine.BurnOut();
    }

    private void HeatUp(float dt)
    {
        bool driving = !car.EngineBroken && car.SpeedKmh > minSpeedKmh;
        if (driving && engine.SmokeLevel >= smokeNeeded)
            Heat += Mathf.Lerp(0.5f, 1f, Mathf.InverseLerp(minSpeedKmh, 50f, car.SpeedKmh)) * dt / Mathf.Max(timeToIgnite, 0.1f);
        else if (Heat > 0f)
            Heat = Mathf.Max(0f, Heat - dt / Mathf.Max(coolingTime, 0.1f));
    }

    private void CatchFire()
    {
        HasCaughtFire = true;
        Bounds e = engine.Zone;
        Vector3 center = new Vector3(0f, 0.7f, 0f), size = new Vector3(1.75f, 1.4f, 4.4f);
        if (TryGetComponent(out BoxCollider shape)) { center = shape.center; size = shape.size; }
        length = size.z;
        middleZ = center.z;
        float x = center.x, floor = center.y - size.y * 0.5f;
        hearths = new[]
        {
            // Sous le capot, puis tout l'avant
            new Hearth { position = new Vector3(e.center.x, e.max.y - 0.22f, e.center.z), box = new Vector3(0.25f, 0.25f, 0.05f), start = 0f, full = 0.18f, scale = 0.6f },
            new Hearth { position = new Vector3(e.center.x, e.max.y - 0.22f, e.center.z), box = new Vector3(size.x * 0.6f, size.z * 0.16f, 0.05f), start = 0.12f, full = 0.4f, scale = 1f },
            // L'habitacle, à hauteur des sièges, puis le coffre
            new Hearth { position = new Vector3(x, floor + size.y * 0.5f, center.z), box = new Vector3(size.x * 0.6f, size.z * 0.28f, 0.05f), start = 0.42f, full = 0.72f, scale = 1.15f },
            new Hearth { position = new Vector3(x, floor + size.y * 0.55f, center.z - size.z * 0.36f), box = new Vector3(size.x * 0.55f, size.z * 0.12f, 0.05f), start = 0.7f, full = 1f, scale = 0.95f }
        };
        charMaterial = VehicleFx.LoadMaterial("Soot");
        block = new MaterialPropertyBlock();

        glow = new GameObject("Lueur du feu").AddComponent<Light>();
        glow.transform.SetParent(transform, false);
        glow.type = LightType.Point;
        glow.color = new Color(1f, 0.5f, 0.18f);
        glow.shadows = LightShadows.None;
        glow.intensity = 0f;
        glass = GetComponent<VehicleGlassDamage>();

        // Pièces qui pendent déjà : elles brûlent avec la voiture. Celles tombées avant le feu restent propres.
        foreach (var part in FindObjectsByType<DetachedPart>())
            if (!part.IsFree && part.Owner is Component owner && owner.transform == transform) AddSurfaces(part);
    }

    /// <summary>Plus de feu, carrosserie propre.</summary>
    public void Repair()
    {
        Heat = Spread = burnedFor = 0f;
        HasCaughtFire = burnedOut = false;
        if (hearths != null)
            foreach (var h in hearths) if (h.flames != null) Destroy(h.flames.gameObject);
        hearths = null;
        if (glow != null) Destroy(glow.gameObject);
        soots.Clear();
        nextSearch = 0f;
    }

    // ------------------------------------------------------------------
    // Flammes
    // ------------------------------------------------------------------

    private void UpdateFlames(float fade)
    {
        float total = 0f;
        Vector3 middle = Vector3.zero;
        Vector3 windSpeed = body != null ? Vector3.ClampMagnitude(body.linearVelocity * 0.06f, 1.5f) : Vector3.zero;
        if (Meteo.Actif) windSpeed -= Vector3.ClampMagnitude(VentMeteo.Souffle * 0.07f, 1.3f); // il penche avec le vent
        foreach (var h in hearths)
        {
            float level = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(h.start, h.full, Spread)) * fade;
            if (level <= 0f)
            {
                if (h.flames != null && h.flames.isEmitting) h.flames.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                continue;
            }
            if (h.flames == null) h.flames = CreateFlames(h);
            var emission = h.flames.emission;
            emission.rateOverTime = Mathf.Lerp(4f, 11f, level);
            var main = h.flames.main;
            float s = h.scale * Mathf.Lerp(0.3f, 1f, level);
            main.startSizeX = new ParticleSystem.MinMaxCurve(0.45f * s, 0.8f * s);
            main.startSizeY = new ParticleSystem.MinMaxCurve(0.9f * s, 1.6f * s);
            // En roulant, le vent couche les flammes vers l'arrière
            var wind = h.flames.velocityOverLifetime;
            wind.x = -windSpeed.x; wind.y = -windSpeed.y; wind.z = -windSpeed.z;
            total += level * h.scale;
            middle += h.position * (level * h.scale);
        }
        if (total <= 0f) { glow.intensity = 0f; return; }
        glow.transform.localPosition = middle / total + Vector3.up * 0.9f;
        glow.range = 3f + 2.5f * total;
        glow.intensity = total * 0.6f * Mathf.Lerp(0.75f, 1.2f, Mathf.PerlinNoise(Time.time * 7f, 0.3f));
    }

    private ParticleSystem CreateFlames(Hearth h)
    {
        var ps = engine.CreateEmitter("Flammes", "Fire", 40, h.position, h.box);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.5f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.35f);
        main.startSize3D = true; // plus hautes que larges, toujours debout
        main.startSizeZ = 1f;
        main.startRotation = 0f;
        // Le feu tient à la voiture, même si elle freine fort
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        var inherit = ps.inheritVelocity;
        inherit.enabled = false;
        var wind = ps.velocityOverLifetime;
        wind.enabled = true;
        wind.space = ParticleSystemSimulationSpace.World;
        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.pivot = new Vector3(0f, -0.08f, 0f); // la base de la flamme touche ce qui brûle
        r.renderMode = ParticleSystemRenderMode.VerticalBillboard;
        // Vraie flamme filmée image par image (16 × 4)
        var sheet = ps.textureSheetAnimation;
        sheet.enabled = true;
        sheet.numTilesX = 16;
        sheet.numTilesY = 4;
        sheet.animation = ParticleSystemAnimationType.WholeSheet;
        sheet.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0f, 1f, 0.6f));
        sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.4f);
        var color = ps.colorOverLifetime;
        color.enabled = true;
        color.color = VehicleFx.MakeGradient(
            new[] { (Color.white, 0f), (new Color(1f, 0.75f, 0.55f), 1f) },
            new[] { (0f, 0f), (1f, 0.2f), (0.85f, 0.65f), (0f, 1f) });
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.75f, 1f, 1.05f));
        ps.Play();
        return ps;
    }

    // ------------------------------------------------------------------
    // Carrosserie qui noircit
    // ------------------------------------------------------------------

    // La suie est redessinée par-dessus la voiture : aucun matériau n'est modifié, la réparation n'a rien à remettre
    private void LateUpdate()
    {
        if (!HasCaughtFire || charMaterial == null) return;
        float reach = BurnedReach;
        if (Time.time >= nextSearch)
        {
            nextSearch = Time.time + 0.5f;
            if (glass != null) glass.ApplyHeat(engine.Zone.center, reach);
            AddSurfaces(this);
        }
        block.SetVector(Origin, engine.Zone.center);
        var parameters = new RenderParams(charMaterial) { matProps = block, shadowCastingMode = ShadowCastingMode.Off };
        foreach (var pair in soots)
        {
            var r = pair.Key;
            var soot = pair.Value;
            if (r == null || soot.filter == null) continue;
            Matrix4x4 place = r.localToWorldMatrix;
            if (r.transform.IsChildOf(transform))
            {
                soot.toCar = transform.worldToLocalMatrix * place;
                soot.reach = reach;
            }
            else
            {
                var part = r.GetComponentInParent<DetachedPart>();
                if (part != null && !part.IsFree) soot.reach = reach; // elle pend encore : le feu la gagne aussi
            }
            Mesh mesh = soot.filter.sharedMesh;
            if (mesh == null || !r.enabled) continue;
            block.SetMatrix(ToCar, soot.toCar);
            block.SetFloat(Reach, soot.reach);
            parameters.layer = r.gameObject.layer;
            r.GetSharedMaterials(materials);
            for (int i = 0; i < mesh.subMeshCount; i++)
            {
                // Couches posées sur la tôle (rayures) : mêmes triangles, la suie y serait comptée deux fois
                if (i < materials.Count && materials[i] != null && materials[i].shader.name == "Tunis Noir/Paint Damage") continue;
                Graphics.RenderMesh(parameters, mesh, i, place);
            }
        }
    }

    private void AddSurfaces(Component root)
    {
        root.GetComponentsInChildren(false, found);
        foreach (var r in found)
        {
            if (soots.ContainsKey(r) || !r.TryGetComponent(out MeshFilter filter)) continue;
            soots.Add(r, new Soot { filter = filter, toCar = transform.worldToLocalMatrix * r.localToWorldMatrix });
        }
    }

    [ContextMenu("Mettre le feu (Play)")] private void TestFire() { if (Application.isPlaying && !HasCaughtFire) CatchFire(); }
}
