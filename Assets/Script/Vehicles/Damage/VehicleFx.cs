using UnityEngine;

/// <summary>
/// Étincelles et poussière de tous les véhicules. Un seul système de particules de chaque sorte pour tout le jeu :
/// le nombre de particules est limité quel que soit le nombre d'accidents.
/// Les matériaux sont dans Assets/Resources/VehicleFx (créés par Tools → Tunis Noir → Créer les effets des véhicules).
/// </summary>
public static class VehicleFx
{
    private static ParticleSystem sparks, dust, tyres, road;

    // Le projet ne recharge pas les scripts en entrant en Play
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => sparks = dust = tyres = road = null;

    /// <summary>Matériau des effets : Smoke, Dust, Spark, Fire, GlassStar, GlassNet, GlassGrain, PaintDamage, PaintDamagePlastic, Soot.</summary>
    public static Material LoadMaterial(string materialName) => Resources.Load<Material>("VehicleFx/" + materialName);

    /// <summary>Étincelles projetées autour de "direction". speed : vitesse du frottement ou du choc (m/s).</summary>
    public static void Sparks(Vector3 position, Vector3 direction, Vector3 carried, float speed, int count)
    {
        if (count <= 0) return;
        if (sparks == null) sparks = CreateSparks();
        var p = new ParticleSystem.EmitParams();
        for (int i = 0; i < count; i++)
        {
            Vector3 d = (direction.normalized + Random.insideUnitSphere * 0.75f).normalized;
            p.position = position + Random.insideUnitSphere * 0.05f;
            p.velocity = carried * Random.Range(0.3f, 0.8f) + d * Random.Range(1.5f, 2f + speed * 0.45f);
            p.startLifetime = Random.Range(0.15f, 0.35f) + Random.value * Random.value * 0.6f;
            p.startSize = Random.Range(0.004f, 0.009f);
            sparks.Emit(p, 1);
        }
    }

    /// <summary>Nuage de poussière. amount : 0 (à peine visible) à 1 (très gros choc).</summary>
    public static void Dust(Vector3 position, Vector3 direction, Vector3 carried, float amount, int count)
    {
        if (count <= 0) return;
        if (dust == null) dust = CreateDust();
        var p = new ParticleSystem.EmitParams();
        for (int i = 0; i < count; i++)
        {
            p.position = position + Random.insideUnitSphere * (0.15f + 0.35f * amount);
            p.velocity = carried * Random.Range(0.05f, 0.25f) + direction * Random.Range(0.3f, 1f + 2.5f * amount)
                       + Random.insideUnitSphere * (0.5f + 1.5f * amount);
            p.startLifetime = Random.Range(0.8f, 1.4f + 1.6f * amount);
            p.startSize = Random.Range(0.25f, 0.5f + 0.6f * amount);
            p.rotation = Random.Range(0f, 360f);
            float tint = Random.Range(0.85f, 1.05f);
            p.startColor = new Color(0.56f * tint, 0.52f * tint, 0.46f * tint, Random.Range(0.10f, 0.18f) + 0.2f * amount);
            dust.Emit(p, 1);
        }
    }

    /// <summary>Fumée blanche d'un pneu qui glisse, au ras du sol. carried : vitesse de la voiture ; back : vers l'arrière. amount : 0 à 1.</summary>
    public static void TyreSmoke(Vector3 position, Vector3 carried, Vector3 back, float amount, float life)
    {
        if (tyres == null) tyres = CreateTyreSmoke();
        var wind = Climat.Maintenant.vent / 3.6f * 0.25f;
        var p = new ParticleSystem.EmitParams
        {
            position = position + Random.insideUnitSphere * 0.05f,
            // Entraînée par l'air que la voiture déplace, puis freinée
            velocity = carried * Random.Range(0.45f, 0.8f) + back * Random.Range(0.3f, 1.2f) + Vector3.up * Random.Range(0.15f, 0.5f) + Meteo.Etat.VersOu * wind + Random.insideUnitSphere * 0.35f,
            startLifetime = life * Random.Range(0.8f, 1f),
            startSize = Random.Range(0.55f, 0.85f) * (1f + 0.4f * amount),
            rotation = Random.Range(0f, 360f),
            startColor = new Color(0.93f, 0.93f, 0.94f, Random.Range(0.09f, 0.14f) + 0.07f * amount),
        };
        tyres.Emit(p, 1);
    }
    /// <summary>Voile de poussière soulevé en roulant : bas, clair, et qui retombe. amount : 0 à 1.</summary>
    public static void RoadDust(Vector3 position, Vector3 carried, float amount, float life)
    {
        if (amount <= 0f) return;
        if (road == null) road = CreateRoadDust();
        float tint = Random.Range(0.92f, 1.05f);
        var p = new ParticleSystem.EmitParams
        {
            position = position + new Vector3(Random.Range(-0.25f, 0.25f), Random.Range(0.02f, 0.12f), Random.Range(-0.25f, 0.25f)),
            velocity = carried * Random.Range(0.12f, 0.3f) + Vector3.up * Random.Range(0.35f, 0.8f) + Meteo.Etat.VersOu * (Climat.Maintenant.vent / 3.6f * 0.12f) + Random.insideUnitSphere * 0.5f,
            startLifetime = life * Random.Range(0.75f, 1f),
            startSize = Random.Range(0.5f, 0.9f),
            rotation = Random.Range(0f, 360f),
            startColor = new Color(0.66f * tint, 0.60f * tint, 0.51f * tint, Random.Range(0.05f, 0.09f) + 0.11f * amount),
        };
        road.Emit(p, 1);
    }
    private static ParticleSystem water;
    public static int WaterDrops => water != null ? water.particleCount : 0;
    /// <summary>Un paquet d'eau projeté par une roue. amount : 0 à 1, size en mètres.</summary>
    public static void Eau(Vector3 position, Vector3 velocity, float amount, float size)
    {
        if (water == null) water = CreateWater();
        float clair = CielMeteo.Actif && JourEtNuit.Actif ? Mathf.Lerp(0.16f, 0.82f, CielMeteo.Clarte) : 0.8f;
        var p = new ParticleSystem.EmitParams
        {
            position = position + Random.insideUnitSphere * 0.08f,
            velocity = velocity + Random.insideUnitSphere * 0.5f,
            startLifetime = Random.Range(0.45f, 0.8f),
            startSize = size * Random.Range(0.6f, 1.15f),
            rotation = Random.Range(0f, 360f),
            startColor = new Color(clair * 0.94f, clair * 0.98f, clair, Random.Range(0.55f, 0.85f) * amount),
        };
        water.Emit(p, 1);
    }
    private static ParticleSystem CreateWater()
    {
        var ps = Create("Eau de la route", "Dust", 420, out var r);
        // La même bouffée, plus claire : de l'eau, pas de la poussière
        r.sharedMaterial = new Material(r.sharedMaterial) { hideFlags = HideFlags.DontSave };
        r.sharedMaterial.SetColor("_BaseColor", new Color(2.3f, 2.4f, 2.5f, 1f));
        r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.035f; r.lengthScale = 1f;
        var main = ps.main;
        main.gravityModifier = 1f;
        UsePuffs(ps);
        var color = ps.colorOverLifetime;
        color.enabled = true;
        color.color = MakeGradient(new[] { (Color.white, 0f), (Color.white, 1f) }, new[] { (0.6f, 0f), (1f, 0.15f), (0.5f, 0.6f), (0f, 1f) });
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.35f, 0f, 2.4f), new Keyframe(1f, 1.7f, 0.4f, 0f)));
        ps.Play();
        return ps;
    }

    public static int RoadPuffs => road != null ? road.particleCount : 0;

    private static ParticleSystem CreateRoadDust()
    {
        var ps = Create("Poussière de la route", "Dust", 220, out var r);
        r.sortMode = ParticleSystemSortMode.OldestInFront;
        var main = ps.main;
        main.gravityModifier = 0.035f; // elle retombe
        UsePuffs(ps);
        var color = ps.colorOverLifetime;
        color.enabled = true;
        color.color = MakeGradient(new[] { (Color.white, 0f), (Color.white, 1f) }, new[] { (0f, 0f), (1f, 0.12f), (0.5f, 0.5f), (0f, 1f) });
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.4f, 0f, 3f), new Keyframe(1f, 2.2f, 0.6f, 0f)));
        var drag = ps.limitVelocityOverLifetime;
        drag.enabled = true;
        drag.dampen = 0f;
        drag.drag = 1.8f;
        ps.Play();
        return ps;
    }

    /// <summary>Bouffées de fumée de pneu visibles (tests).</summary>
    public static int TyrePuffs => tyres != null ? tyres.particleCount : 0;

    private static ParticleSystem CreateTyreSmoke()
    {
        var ps = Create("Fumée des pneus", "Smoke", 160, out var r);
        r.sortMode = ParticleSystemSortMode.OldestInFront;
        UsePuffs(ps);
        var color = ps.colorOverLifetime;
        color.enabled = true;
        color.color = MakeGradient(new[] { (Color.white, 0f), (Color.white, 1f) }, new[] { (0f, 0f), (1f, 0.08f), (0.5f, 0.45f), (0f, 1f) });
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.45f, 0f, 5f), new Keyframe(1f, 3.8f, 1.2f, 0f)));
        var drag = ps.limitVelocityOverLifetime;
        drag.enabled = true;
        drag.dampen = 0f;
        drag.drag = 1.9f;
        ps.Play();
        return ps;
    }

    private static ParticleSystem Create(string objectName, string materialName, int max, out ParticleSystemRenderer renderer)
    {
        var go = new GameObject(objectName);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = max;
        var emission = ps.emission;
        emission.enabled = false;
        var shape = ps.shape;
        shape.enabled = false;
        renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = LoadMaterial(materialName);
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return ps;
    }

    private static ParticleSystem CreateSparks()
    {
        var ps = Create("Étincelles", "Spark", 600, out var r);
        r.renderMode = ParticleSystemRenderMode.Stretch;
        r.velocityScale = 0.03f;
        r.lengthScale = 1.5f;

        var main = ps.main;
        main.gravityModifier = 1f;

        // Métal brûlant qui refroidit : blanc-jaune, orange, rouge sombre
        var color = ps.colorOverLifetime;
        color.enabled = true;
        color.color = MakeGradient(
            new[] { (new Color(1f, 0.88f, 0.62f), 0f), (new Color(1f, 0.42f, 0.10f), 0.35f), (new Color(0.7f, 0.10f, 0.02f), 1f) },
            new[] { (1f, 0f), (1f, 0.6f), (0f, 1f) });
        var drag = ps.limitVelocityOverLifetime;
        drag.enabled = true;
        drag.dampen = 0f;
        drag.drag = 1.2f;
        var collision = ps.collision;
        collision.enabled = true;
        collision.type = ParticleSystemCollisionType.World;
        collision.mode = ParticleSystemCollisionMode.Collision3D;
        collision.quality = ParticleSystemCollisionQuality.High; // exacte : sinon elles traversent le sol
        collision.enableDynamicColliders = false;
        collision.bounce = 0.35f;
        collision.dampen = 0.4f;
        collision.lifetimeLoss = 0.15f;
        ps.Play();
        return ps;
    }

    private static ParticleSystem CreateDust()
    {
        var ps = Create("Poussière", "Dust", 250, out var r);
        r.sortMode = ParticleSystemSortMode.OldestInFront;
        var main = ps.main;
        main.gravityModifier = 0.03f;
        UsePuffs(ps);

        var color = ps.colorOverLifetime;
        color.enabled = true;
        color.color = MakeGradient(new[] { (Color.white, 0f), (Color.white, 1f) }, new[] { (0f, 0f), (1f, 0.06f), (0.55f, 0.4f), (0f, 1f) });
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.45f, 0f, 3f), new Keyframe(1f, 2.4f, 0.8f, 0f)));
        var drag = ps.limitVelocityOverLifetime;
        drag.enabled = true;
        drag.dampen = 0f;
        drag.drag = 2.2f;
        ps.Play();
        return ps;
    }

    /// <summary>Chaque particule prend au hasard une des 16 bouffées de la texture (4 × 4).</summary>
    internal static void UsePuffs(ParticleSystem ps)
    {
        var sheet = ps.textureSheetAnimation;
        sheet.enabled = true;
        sheet.numTilesX = 4;
        sheet.numTilesY = 4;
        sheet.animation = ParticleSystemAnimationType.WholeSheet;
        sheet.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
        sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.999f);
    }

    internal static Gradient MakeGradient((Color color, float time)[] colors, (float alpha, float time)[] alphas)
    {
        var g = new Gradient();
        g.SetKeys(System.Array.ConvertAll(colors, c => new GradientColorKey(c.color, c.time)),
                  System.Array.ConvertAll(alphas, a => new GradientAlphaKey(a.alpha, a.time)));
        return g;
    }
}
