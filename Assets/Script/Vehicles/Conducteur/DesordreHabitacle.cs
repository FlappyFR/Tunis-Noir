using UnityEngine;

/// <summary>
/// Pendant un tonneau, la poussière et les petits objets volent dans l'habitacle, rebondissent sur les vitres et retombent au plafond
/// (docs/VOITURE.md, partie 6). Créé au premier tonneau par ReactionChocs.
/// </summary>
[DisallowMultipleComponent]
public class DesordreHabitacle : MonoBehaviour
{
    [Tooltip("La voiture tourne plus vite que cela, en degrés par seconde.")] [SerializeField] private float rotationMinimum = 45f;

    /// <summary>Objets et poussières en l'air en ce moment.</summary>
    public int EnLAir => (poussiere != null ? poussiere.particleCount : 0) + (objets != null ? objets.particleCount : 0);

    private Rigidbody caisse;
    private ParticleSystem poussiere, objets;
    private bool lances;

    /// <summary>L'habitacle de cette voiture, créé au premier besoin.</summary>
    public static DesordreHabitacle De(Habitacle h) => h.TryGetComponent(out DesordreHabitacle d) ? d : h.gameObject.AddComponent<DesordreHabitacle>();

    private void Awake()
    {
        caisse = GetComponent<Rigidbody>();
        poussiere = Creer("Poussière de l'habitacle", new Vector2(0.004f, 0.013f), new Vector2(1.2f, 3f), 0.05f, new Color(0.78f, 0.72f, 0.62f, 0.55f), null, 0.9f);
        // Papiers, pièces, paquet de cigarettes : de petites plaques, plus lourdes
        objets = Creer("Objets de l'habitacle", new Vector2(0.018f, 0.05f), new Vector2(2.5f, 4.5f), 1f, new Color(0.62f, 0.58f, 0.5f, 1f), Resources.GetBuiltinResource<Mesh>("Cube.fbx"), 0.25f);
    }

    private ParticleSystem Creer(string nom, Vector2 taille, Vector2 vie, float pesanteur, Color couleur, Mesh maille, float frein)
    {
        var o = new GameObject(nom);
        o.transform.SetParent(transform, false);
        o.transform.localPosition = new Vector3(0f, 0.85f, -0.15f);
        var p = o.AddComponent<ParticleSystem>();
        p.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var m = p.main;
        m.playOnAwake = false;
        m.loop = false;
        m.simulationSpace = ParticleSystemSimulationSpace.World;
        m.startLifetime = new ParticleSystem.MinMaxCurve(vie.x, vie.y);
        m.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.9f);
        m.gravityModifier = pesanteur;
        m.startColor = couleur;
        m.maxParticles = 160;
        m.startRotation3D = maille != null;
        if (maille == null) m.startSize = new ParticleSystem.MinMaxCurve(taille.x, taille.y);
        else
        {
            m.startSize3D = true;
            m.startSizeX = new ParticleSystem.MinMaxCurve(taille.x, taille.y);
            m.startSizeY = new ParticleSystem.MinMaxCurve(0.002f, 0.014f);
            m.startSizeZ = new ParticleSystem.MinMaxCurve(taille.x, taille.y * 1.4f);
            m.startRotationX = m.startRotationY = m.startRotationZ = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            var tourne = p.rotationOverLifetime;
            tourne.enabled = true;
            tourne.separateAxes = true;
            tourne.x = tourne.y = tourne.z = new ParticleSystem.MinMaxCurve(-4f, 4f);
        }
        var e = p.emission;
        e.enabled = false; // lancées à la main
        var f = p.shape;
        f.shapeType = ParticleSystemShapeType.Box;
        f.scale = new Vector3(1.1f, 0.5f, 1.3f);
        // Elles restent dans l'habitacle : plancher, plafond, vitres, dossiers
        var c = p.collision;
        c.enabled = true;
        c.type = ParticleSystemCollisionType.Planes;
        c.bounce = 0.25f;
        c.dampen = frein * 0.4f;
        c.radiusScale = 0.5f;
        foreach (var (place, vers) in new[] { (new Vector3(0f, 0.32f, 0f), Vector3.up), (new Vector3(0f, 1.27f, 0f), Vector3.down), (new Vector3(-0.66f, 0.8f, 0f), Vector3.right), (new Vector3(0.66f, 0.8f, 0f), Vector3.left), (new Vector3(0f, 0.8f, 0.62f), Vector3.back), (new Vector3(0f, 0.8f, -1.25f), Vector3.forward) })
        {
            var mur = new GameObject("Paroi").transform;
            mur.SetParent(o.transform, false);
            mur.position = transform.TransformPoint(place);
            mur.rotation = transform.rotation * Quaternion.FromToRotation(Vector3.up, vers);
            c.AddPlane(mur);
        }
        var r = o.GetComponent<ParticleSystemRenderer>();
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        if (maille != null) { r.renderMode = ParticleSystemRenderMode.Mesh; r.mesh = maille; r.sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Objets de l'habitacle", color = couleur }; }
        else r.sharedMaterial = VehicleFx.LoadMaterial("Dust");
        return p;
    }

    private void FixedUpdate()
    {
        float tourne = caisse.angularVelocity.magnitude * Mathf.Rad2Deg;
        bool renverse = transform.up.y < 0.35f;
        if (renverse && tourne > rotationMinimum)
        {
            // La poussière n'arrête pas de se décoller tant qu'elle tourne ; les objets ne partent qu'une fois
            Lancer(poussiere, Random.value < 0.6f ? 2 : 1);
            if (!lances) { lances = true; Lancer(objets, 11); Lancer(poussiere, 25); }
        }
        else if (transform.up.y > 0.8f && objets.particleCount == 0) lances = false;
    }

    private void Lancer(ParticleSystem p, int combien)
    {
        var e = new ParticleSystem.EmitParams { velocity = caisse.linearVelocity + Random.insideUnitSphere * 0.9f, applyShapeToPosition = true };
        for (int i = 0; i < combien; i++) { e.velocity = caisse.linearVelocity + Random.insideUnitSphere * 1.1f; p.Emit(e, 1); }
    }
}
