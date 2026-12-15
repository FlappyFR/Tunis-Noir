using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Niveau de dégâts d'une voiture ou d'une pièce.</summary>
public enum VehicleDamageLevel { Intact, Light, Medium, Heavy }

/// <summary>
/// Carrosserie déformable : à chaque choc, la tôle se cabosse autour du point d'impact,
/// d'autant plus que le choc est violent. Les bosses restent tant que la voiture existe.
///
/// Ne change rien à la conduite ni à la collision (la boîte de collision reste une boîte) :
/// c'est uniquement visuel. Les points de vie restent gérés par VehicleDamage.
///
/// Mise en place : sur l'objet racine de la voiture (celui qui a le Rigidbody), puis glisser dans
/// « Ne pas déformer » les roues, les freins et l'intérieur. Les modèles doivent avoir Read/Write coché à l'import.
/// Pour essayer sans conduire : en Play, menu ⋮ du composant → « Simuler un choc ».
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class VehicleDeformation : MonoBehaviour
{
    [Header("Violence du choc")]
    [Tooltip("En dessous de cette vitesse de choc (m/s), la tôle ne bouge pas. 3 m/s ≈ 11 km/h (comme VehicleDamage).")]
    [SerializeField] private float impactThreshold = 3f;
    [Tooltip("Enfoncement au centre de la bosse (mètres) selon la vitesse du choc (m/s), angle d'impact compris.")]
    [SerializeField] private AnimationCurve dentDepthBySpeed = new AnimationCurve(
        new Keyframe(3f, 0f), new Keyframe(6f, 0.04f), new Keyframe(10f, 0.09f), new Keyframe(15f, 0.15f), new Keyframe(25f, 0.25f));
    [Tooltip("Rayon de la bosse (mètres) selon la vitesse du choc (m/s). Il est réduit contre un obstacle étroit (poteau).")]
    [SerializeField] private AnimationCurve dentRadiusBySpeed = new AnimationCurve(
        new Keyframe(3f, 0.3f), new Keyframe(10f, 0.5f), new Keyframe(20f, 0.8f), new Keyframe(30f, 1.0f));
    [Tooltip("Un choc rasant compte pour cette part d'un choc de face (0,35 = 35 %).")]
    [Range(0f, 1f)] [SerializeField] private float glancingFactor = 0.35f;

    [Header("Limites")]
    [Tooltip("Enfoncement total maximal d'un endroit, en mètres : la tôle ne traverse jamais l'intérieur.")]
    [SerializeField] private float maxDisplacement = 0.25f;
    [Tooltip("Temps minimal entre deux déformations, en secondes (évite qu'un frottement contre un mur déforme à chaque instant).")]
    [SerializeField] private float cooldown = 0.1f;
    [Tooltip("Distance maximale (m) entre le point de contact de la boîte de collision et la vraie tôle : " +
             "le choc est recalé sur la tôle la plus proche dans cette limite.")]
    [SerializeField] private float surfaceSearchDistance = 0.35f;

    [Header("Pièces")]
    [Tooltip("Objets qui ne se déforment jamais, avec tout ce qu'ils contiennent : roues, freins, intérieur, volant...")]
    [SerializeField] private Transform[] doNotDeform = new Transform[0];

    private const int MaxContactsPerImpact = 4;
    private static readonly ContactPoint[] contactBuffer = new ContactPoint[16];

    private Rigidbody rb;
    private Health health;
    private readonly List<DeformableMesh> meshes = new List<DeformableMesh>();
    private float nextDeformTime;

    /// <summary>Appelé après chaque choc qui a déformé la tôle (point du choc, vitesse du choc en m/s).</summary>
    public event Action<Vector3, float> Impacted;

    /// <summary>Niveau de dégâts de la voiture, d'après ses points de vie (VehicleDamage).</summary>
    public VehicleDamageLevel Level
    {
        get
        {
            if (health == null) return VehicleDamageLevel.Intact;
            float n = health.Normalized;
            if (n >= 0.999f) return VehicleDamageLevel.Intact;
            if (n > 0.66f) return VehicleDamageLevel.Light;
            if (n > 0.33f) return VehicleDamageLevel.Medium;
            return VehicleDamageLevel.Heavy;
        }
    }

    private void Awake() => rb = GetComponent<Rigidbody>();

    // Start (et pas Awake) : CarController a déjà fini d'ajuster les colliders au modèle
    private void Start()
    {
        TryGetComponent(out health);
        foreach (var filter in GetComponentsInChildren<MeshFilter>(true))
        {
            if (IsExcluded(filter.transform)) continue;
            var deformable = DeformableMesh.TryCreate(filter);
            if (deformable != null) meshes.Add(deformable);
        }
    }

    private void OnDestroy()
    {
        foreach (var m in meshes) m.Dispose();
        meshes.Clear();
    }

    private bool IsExcluded(Transform t)
    {
        foreach (var root in doNotDeform)
            if (root != null && t.IsChildOf(root)) return true;
        return false;
    }

    // Contacts dont la direction vers l'intérieur pointe vers le haut de la voiture : sol, bordure, atterrissage
    private const float GroundDot = 0.7f;
    // Le recalage ne s'écarte pas de plus de ça de la droite du choc
    private const float SurfaceMaxOffset = 0.2f;
    private const float MinDentRadius = 0.15f, ObstacleRadiusMargin = 0.15f;

    private void OnCollisionEnter(Collision collision)
    {
        var other = collision.collider;
        if (other.transform.IsChildOf(transform)) return;
        if (other.GetComponentInParent<PedestrianAI>() != null) return;          // écraser un passant ne cabosse pas la voiture
        if (other.GetComponentInParent<ThirdPersonController>() != null) return;

        float impactSpeed = collision.impulse.magnitude / rb.mass;
        if (impactSpeed <= impactThreshold || Time.time < nextDeformTime) return;

        int count = collision.GetContacts(contactBuffer);
        if (count == 0) return;

        // On garde les points de contact qui ont reçu le plus d'impulsion
        int used = Mathf.Min(count, MaxContactsPerImpact);
        for (int i = 0; i < used; i++)
        {
            int best = i;
            for (int j = i + 1; j < count; j++)
                if (contactBuffer[j].impulse.sqrMagnitude > contactBuffer[best].impulse.sqrMagnitude) best = j;
            (contactBuffer[i], contactBuffer[best]) = (contactBuffer[best], contactBuffer[i]);
        }

        Vector3 relative = collision.relativeVelocity;
        Vector3 up = transform.up;
        Vector3 obstacleExtents = other.bounds.extents;
        int kept = 0;
        for (int i = 0; i < used; i++)
        {
            var contact = contactBuffer[i];
            Vector3 inward = contact.normal;
            if (Vector3.Dot(inward, rb.worldCenterOfMass - contact.point) < 0f) inward = -inward;
            if (Vector3.Dot(inward, up) > GroundDot) continue; // par en dessous : pas de bosse

            // Angle d'impact : de face = 100 %, rasant = glancingFactor
            float angle = relative.sqrMagnitude > 0.01f ? Mathf.Abs(Vector3.Dot(relative.normalized, inward)) : 1f;
            float speed = impactSpeed * Mathf.Lerp(glancingFactor, 1f, angle);
            if (speed <= impactThreshold) continue;

            // Taille de l'obstacle, mesurée en travers du choc : un poteau donne une bosse étroite
            float radius = dentRadiusBySpeed.Evaluate(speed);
            Vector3 across = Vector3.Cross(up, inward);
            if (across.sqrMagnitude > 0.01f)
            {
                across.Normalize();
                float halfWidth = Mathf.Abs(across.x) * obstacleExtents.x + Mathf.Abs(across.y) * obstacleExtents.y
                                + Mathf.Abs(across.z) * obstacleExtents.z;
                radius = Mathf.Min(radius, halfWidth + ObstacleRadiusMargin);
            }

            Vector3 direction = relative.sqrMagnitude > 1f ? relative.normalized * 0.6f + inward * 0.4f : inward;
            if (Vector3.Dot(direction, inward) < 0f) direction = inward; // jamais vers l'extérieur

            impactPoints[kept] = SnapToBody(contact.point, inward);
            impactDirections[kept] = direction;
            impactRadii[kept] = Mathf.Max(radius, MinDentRadius);
            impactDepths[kept] = dentDepthBySpeed.Evaluate(speed);
            kept++;
        }
        if (kept > 0 && Deform(impactPoints, impactDirections, impactRadii, impactDepths, kept, impactSpeed))
            nextDeformTime = Time.time + cooldown;
    }

    /// <summary>
    /// Recale un point de la boîte de collision sur la vraie tôle : le point de carrosserie le plus proche
    /// de la droite qui entre dans la voiture, rendu dans sa position d'origine. Sans tôle à portée, rend le point tel quel.
    /// </summary>
    private Vector3 SnapToBody(Vector3 point, Vector3 inward)
    {
        if (inward.sqrMagnitude < 1e-8f) return point;
        inward.Normalize();
        float bestScore = float.PositiveInfinity;
        Vector3 best = point;
        foreach (var m in meshes)
        {
            Bounds bounds = m.WorldBounds;
            bounds.Expand(surfaceSearchDistance * 2f);
            if (bounds.Contains(point))
                m.FindSurfacePoint(point, inward, surfaceSearchDistance, SurfaceMaxOffset, ref bestScore, ref best);
        }
        return best;
    }

    private static readonly Vector3[] impactPoints = new Vector3[MaxContactsPerImpact];
    private static readonly Vector3[] impactDirections = new Vector3[MaxContactsPerImpact];
    private static readonly float[] impactRadii = new float[MaxContactsPerImpact];
    private static readonly float[] impactDepths = new float[MaxContactsPerImpact];

    /// <summary>
    /// Cabosse la tôle autour de worldPoint, enfoncée dans la direction worldDirection, pour un choc de face
    /// à impactSpeed m/s. Le point est d'abord recalé sur la vraie tôle. Renvoie vrai si quelque chose a bougé.
    /// </summary>
    public bool ApplyImpact(Vector3 worldPoint, Vector3 worldDirection, float impactSpeed)
    {
        impactPoints[0] = SnapToBody(worldPoint, worldDirection);
        impactDirections[0] = worldDirection;
        impactRadii[0] = Mathf.Max(dentRadiusBySpeed.Evaluate(impactSpeed), MinDentRadius);
        impactDepths[0] = dentDepthBySpeed.Evaluate(impactSpeed);
        return Deform(impactPoints, impactDirections, impactRadii, impactDepths, 1, impactSpeed);
    }

    // Tous les points d'un même choc, avec un seul envoi de chaque mesh à la carte graphique
    private bool Deform(Vector3[] points, Vector3[] directions, float[] radii, float[] depths, int count, float impactSpeed)
    {
        bool deformed = false;
        foreach (var m in meshes)
        {
            Bounds bounds = m.WorldBounds;
            for (int i = 0; i < count; i++)
            {
                if (radii[i] <= 0f || depths[i] <= 0f) continue;
                Bounds reach = bounds;
                reach.Expand(radii[i] * 2f);
                if (reach.Contains(points[i]))
                    m.AddDent(points[i], directions[i], radii[i], depths[i], maxDisplacement);
            }
            deformed |= m.Commit();
        }
        if (deformed) Impacted?.Invoke(points[0], impactSpeed);
        return deformed;
    }

    // ------------------------------------------------------------------
    // Test sans conduire (Play mode) : menu ⋮ du composant dans l'Inspector
    // ------------------------------------------------------------------

    private const float TestLight = 6f, TestMedium = 12f, TestStrong = 22f;

    [ContextMenu("Simuler un choc/Avant léger")] private void TestFrontLight() => Simulate(Vector3.forward, TestLight);
    [ContextMenu("Simuler un choc/Avant moyen")] private void TestFrontMedium() => Simulate(Vector3.forward, TestMedium);
    [ContextMenu("Simuler un choc/Avant fort")] private void TestFrontStrong() => Simulate(Vector3.forward, TestStrong);
    [ContextMenu("Simuler un choc/Arrière moyen")] private void TestRearMedium() => Simulate(Vector3.back, TestMedium);
    [ContextMenu("Simuler un choc/Côté gauche moyen")] private void TestLeftMedium() => Simulate(Vector3.left, TestMedium);
    [ContextMenu("Simuler un choc/Côté droit moyen")] private void TestRightMedium() => Simulate(Vector3.right, TestMedium);

    // Choc sur la face de la boîte de collision de la voiture, à mi-hauteur, dirigé vers son centre
    private void Simulate(Vector3 localSide, float impactSpeed)
    {
        if (!Application.isPlaying)
        {
            Debug.Log("Simuler un choc : lance d'abord le jeu (Play).", this);
            return;
        }
        Vector3 localCenter = Vector3.zero, localSize = new Vector3(1.8f, 1.4f, 4.4f);
        if (TryGetComponent<BoxCollider>(out var box))
        {
            localCenter = box.center;
            localSize = box.size;
        }
        Vector3 localPoint = localCenter + Vector3.Scale(localSide, localSize * 0.5f);
        Vector3 worldPoint = transform.TransformPoint(localPoint);
        Vector3 direction = -transform.TransformDirection(localSide);
        if (!ApplyImpact(worldPoint, direction, impactSpeed))
            Debug.Log("Simuler un choc : aucune tôle touchée (vérifie que le modèle est lisible et pas dans « Ne pas déformer »).", this);
    }
}
