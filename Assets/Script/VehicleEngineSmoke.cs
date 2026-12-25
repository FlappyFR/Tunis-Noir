using UnityEngine;

/// <summary>
/// Fumée du moteur. Elle n'apparaît QUE si la zone du moteur a été touchée : un choc à l'arrière ou sur une portière
/// n'en fait jamais sortir.
///  - Plusieurs petits chocs : une vapeur légère qui s'épaissit peu à peu.
///  - Un choc très violent : beaucoup de fumée d'un coup.
/// Légère, c'est de la vapeur blanche (radiateur percé) ; puis elle devient grise, et noire quand l'huile brûle.
///
/// Ajouté automatiquement à toutes les voitures par VehicleDamage.
/// </summary>
public class VehicleEngineSmoke : MonoBehaviour
{
    [Tooltip("Choc reçu par le moteur (m/s) en dessous duquel il ne subit rien.")]
    [SerializeField] private float impactThreshold = 4f;
    [Tooltip("Choc reçu (m/s) qui détruit le moteur en une seule fois.")]
    [SerializeField] private float destroySpeed = 20f;
    [Tooltip("Dégât du moteur à partir duquel la fumée apparaît.")]
    [Range(0f, 1f)] [SerializeField] private float smokeAbove = 0.08f;
    [Tooltip("Temps (secondes) pour que la fumée atteigne son niveau après un choc léger. Un choc violent est bien plus rapide.")]
    [SerializeField] private float buildUpTime = 7f;

    // Distance (m) à laquelle le moteur ne reçoit plus que la moitié du choc
    private const float HalfShareDistance = 0.3f;

    private ParticleSystem smoke, fire;
    private Bounds zone;            // repère de la voiture
    private float shown, rate;      // niveau affiché, et sa vitesse d'évolution
    private Rigidbody rb;

    /// <summary>Dégâts du moteur : 0 = intact, 1 = détruit.</summary>
    public float Damage { get; private set; }
    public bool IsBurning => fire != null;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        // Le compartiment moteur : l'avant de la voiture, sous le capot
        zone = new Bounds(new Vector3(0f, 0.6f, 1.5f), new Vector3(1.3f, 0.6f, 1.2f));
        if (TryGetComponent(out BoxCollider box))
            zone = new Bounds(box.center + new Vector3(0f, -box.size.y * 0.08f, box.size.z * 0.33f),
                              new Vector3(box.size.x * 0.72f, box.size.y * 0.55f, box.size.z * 0.25f));
    }

    /// <summary>Part du choc (m/s) qui atteint le moteur, pour un contact à cet endroit (repère de la voiture).</summary>
    public float LoadAt(Vector3 localPoint, float speed)
    {
        float d = Mathf.Sqrt(zone.SqrDistance(localPoint)) / HalfShareDistance;
        return speed / (1f + d * d);
    }

    /// <summary>Choc à cet endroit de la voiture (repère de la voiture), en m/s.</summary>
    public void AddImpact(Vector3 localPoint, float speed)
    {
        float load = LoadAt(localPoint, speed);
        if (load <= impactThreshold) return;
        // Exposant > 1 : deux petits chocs font moins de mal qu'un gros
        float t = (load - impactThreshold) / Mathf.Max(destroySpeed - impactThreshold, 0.1f);
        AddDamage(Mathf.Pow(t, 1.5f), t);
    }

    /// <summary>Balle reçue : n'abîme le moteur que si elle touche son compartiment.</summary>
    public void AddShot(Vector3 worldPoint)
    {
        Bounds reach = zone;
        reach.Expand(0.3f);
        if (reach.Contains(transform.InverseTransformPoint(worldPoint))) AddDamage(0.05f, 0.1f);
    }

    private void AddDamage(float amount, float violence)
    {
        Damage = Mathf.Clamp01(Damage + amount);
        // Choc léger : montée lente. Choc violent : presque immédiate.
        rate = Mathf.Max(rate, Mathf.Lerp(1f / buildUpTime, 2.5f, Mathf.Clamp01(violence) * Mathf.Clamp01(violence)));
    }

    /// <summary>Le moteur prend feu (voiture détruite et moteur touché).</summary>
    public void Ignite()
    {
        if (fire != null) return;
        Damage = 1f;
        rate = Mathf.Max(rate, 0.5f);
        fire = CreateFire();
    }

    /// <summary>Moteur neuf : la fumée se dissipe.</summary>
    public void Repair()
    {
        Damage = shown = rate = 0f;
        if (fire != null) Destroy(fire.gameObject);
        fire = null;
        if (smoke != null) smoke.Stop(true, ParticleSystemStopBehavior.StopEmitting);
    }

    private void Update()
    {
        float target = Damage > smokeAbove ? Damage : 0f;
        if (Mathf.Approximately(shown, target) && (target <= 0f || !smoke)) return;
        shown = Mathf.MoveTowards(shown, target, rate * Time.deltaTime);
        if (shown >= target) rate = 0f; // le prochain choc léger montera de nouveau lentement
        if (shown <= 0f) return;
        if (smoke == null) smoke = CreateSmoke();
        if (!smoke.isEmitting) smoke.Play();
        Apply(shown);
    }

    // Débit, taille, couleur et opacité suivent le niveau de fumée, sans palier visible
    private void Apply(float level)
    {
        var emission = smoke.emission;
        emission.rateOverTime = Mathf.Lerp(3f, 26f, level);
        // En roulant, il en faut plus pour que la traînée reste continue
        emission.rateOverDistance = Mathf.Lerp(0.3f, 2.2f, level);

        var main = smoke.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(Mathf.Lerp(1.2f, 3f, level), Mathf.Lerp(2f, 5f, level));
        main.startSpeed = new ParticleSystem.MinMaxCurve(Mathf.Lerp(0.3f, 0.9f, level), Mathf.Lerp(0.7f, 1.9f, level));
        main.startSize = new ParticleSystem.MinMaxCurve(Mathf.Lerp(0.2f, 0.45f, level), Mathf.Lerp(0.4f, 0.9f, level));

        Color steam = new Color(0.86f, 0.88f, 0.9f), grey = new Color(0.42f, 0.42f, 0.43f), black = new Color(0.07f, 0.07f, 0.075f);
        Color c = level < 0.6f ? Color.Lerp(steam, grey, Mathf.InverseLerp(0.25f, 0.6f, level))
                               : Color.Lerp(grey, black, Mathf.InverseLerp(0.6f, 0.95f, level));
        c.a = Mathf.Lerp(0.10f, 0.62f, Mathf.Pow(level, 0.8f));
        Color light = Color.Lerp(c, Color.white, 0.12f);
        light.a = c.a * 0.65f;
        main.startColor = new ParticleSystem.MinMaxGradient(c, light);
    }

    private ParticleSystem CreateSmoke()
    {
        var ps = Create("Fumée moteur", "Smoke", 260, new Vector3(zone.size.x * 0.8f, zone.size.z * 0.6f, 0.05f));
        var main = ps.main;
        main.gravityModifier = -0.045f; // l'air chaud monte

        var color = ps.colorOverLifetime;
        color.enabled = true;
        color.color = VehicleFx.MakeGradient(new[] { (Color.white, 0f), (Color.white, 1f) },
                                             new[] { (0f, 0f), (1f, 0.12f), (0.6f, 0.5f), (0f, 1f) });
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.5f, 0f, 2.2f), new Keyframe(1f, 3.4f, 2.2f, 0f)));
        var spin = ps.rotationOverLifetime;
        spin.enabled = true;
        spin.z = new ParticleSystem.MinMaxCurve(-0.45f, 0.45f);
        // Volutes, et léger vent toujours dans le même sens
        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.35f;
        noise.frequency = 0.45f;
        noise.scrollSpeed = 0.25f;
        noise.quality = ParticleSystemNoiseQuality.Medium;
        var wind = ps.forceOverLifetime;
        wind.enabled = true;
        wind.space = ParticleSystemSimulationSpace.World;
        wind.x = 0.18f; wind.y = 0f; wind.z = 0.07f;
        var drag = ps.limitVelocityOverLifetime;
        drag.enabled = true;
        drag.dampen = 0f;
        drag.drag = 0.7f;
        VehicleFx.UsePuffs(ps);
        return ps;
    }

    private static ParticleSystemRenderer RendererOf(ParticleSystem ps) => ps.GetComponent<ParticleSystemRenderer>();

    private ParticleSystem CreateFire()
    {
        var ps = Create("Flammes", "Fire", 120, new Vector3(zone.size.x * 0.6f, zone.size.z * 0.5f, 0.05f));
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.5f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.35f);
        // Flammes plus hautes que larges, toujours debout
        main.startSize3D = true;
        main.startSizeX = new ParticleSystem.MinMaxCurve(0.45f, 0.8f);
        main.startSizeY = new ParticleSystem.MinMaxCurve(0.9f, 1.6f);
        main.startSizeZ = 1f;
        main.startRotation = 0f;
        RendererOf(ps).pivot = new Vector3(0f, -0.08f, 0f); // la base de la flamme touche le moteur
        RendererOf(ps).renderMode = ParticleSystemRenderMode.VerticalBillboard;
        var emission = ps.emission;
        emission.rateOverTime = 11f;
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

    private ParticleSystem Create(string objectName, string materialName, int max, Vector3 boxSize)
    {
        var go = new GameObject(objectName);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = new Vector3(zone.center.x, zone.max.y, zone.center.z);
        go.transform.localRotation = Quaternion.LookRotation(Vector3.up, Vector3.forward);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = max;
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, 2f * Mathf.PI);
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = boxSize;
        // La fumée part avec une petite partie de la vitesse de la voiture
        var inherit = ps.inheritVelocity;
        inherit.enabled = rb != null;
        inherit.mode = ParticleSystemInheritVelocityMode.Initial;
        inherit.curve = new ParticleSystem.MinMaxCurve(0.25f);
        main.emitterVelocityMode = ParticleSystemEmitterVelocityMode.Rigidbody;
        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = VehicleFx.LoadMaterial(materialName);
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.sortMode = ParticleSystemSortMode.OldestInFront;
        return ps;
    }
}
