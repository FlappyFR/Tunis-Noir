using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Niveau de dégâts d'une voiture ou d'une pièce.</summary>
public enum VehicleDamageLevel { Intact, Light, Medium, Heavy }

/// <summary>
/// Carrosserie déformable : à chaque choc, la tôle se cabosse autour du point d'impact,
/// d'autant plus que le choc est violent. Les bosses restent tant que la voiture existe.
///
/// Les points de vie, le moteur, les roues et la réparation complète sont gérés par VehicleDamage.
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
        new Keyframe(3f, 0f), new Keyframe(6f, 0.055f), new Keyframe(10f, 0.125f), new Keyframe(15f, 0.21f), new Keyframe(25f, 0.35f));
    [Tooltip("Rayon de la bosse (mètres) selon la vitesse du choc (m/s). Il est réduit contre un obstacle étroit (poteau).")]
    [SerializeField] private AnimationCurve dentRadiusBySpeed = new AnimationCurve(
        new Keyframe(3f, 0.35f), new Keyframe(10f, 0.58f), new Keyframe(20f, 0.9f), new Keyframe(30f, 1.1f));
    [Tooltip("Un choc rasant compte pour cette part d'un choc de face (0,35 = 35 %). Sans effet avec le froissement avancé, qui mesure l'angle réel.")]
    [Range(0f, 1f)] [SerializeField] private float glancingFactor = 0.35f;

    [Header("Limites")]
    [Tooltip("Enfoncement total maximal d'un endroit, en mètres : la tôle ne traverse jamais l'intérieur.")]
    [SerializeField] private float maxDisplacement = 0.35f;
    [Tooltip("Temps minimal entre deux déformations, en secondes (évite qu'un frottement contre un mur déforme à chaque instant).")]
    [SerializeField] private float cooldown = 0.1f;
    [Tooltip("Distance maximale (m) entre le point de contact de la boîte de collision et la vraie tôle : " +
             "le choc est recalé sur la tôle la plus proche dans cette limite.")]
    [SerializeField] private float surfaceSearchDistance = 0.35f;

    [Header("Froissement avancé")]
    [Tooltip("Froisse la tôle contre la vraie forme de l'obstacle, avec des zones souples et rigides. " +
             "Prévu pour une voiture qui a une forme de collision par pièce. Décoché : bosses rondes (courbes ci-dessus).")]
    [SerializeField] private bool advancedCrush = false;
    [Tooltip("Recul de la tôle (mètres) selon la vitesse du choc (m/s), angle d'impact compris.")]
    [SerializeField] private AnimationCurve crushDepthBySpeed = new AnimationCurve(
        new Keyframe(3f, 0f), new Keyframe(6f, 0.07f), new Keyframe(10f, 0.18f), new Keyframe(15f, 0.32f), new Keyframe(25f, 0.55f));
    [Tooltip("Étendue maximale de la zone écrasée autour d'un contact (mètres) selon la vitesse du choc (m/s).")]
    [SerializeField] private AnimationCurve crushRadiusBySpeed = new AnimationCurve(
        new Keyframe(3f, 0.3f), new Keyframe(8f, 0.8f), new Keyframe(14f, 1.6f));
    [SerializeField] private CrushSettings crush = CrushSettings.Default;
    [Tooltip("Les formes de collision suivent la tôle froissée : la voiture enfoncée touche vraiment l'obstacle suivant.")]
    [SerializeField] private bool crushColliders = true;

    [Header("Peinture (froissement avancé)")]
    [Tooltip("La peinture se raye et s'écaille là où ça touche et là où la tôle se plie. Nom (ou partie du nom) du matériau de peinture. Vide = désactivé.")]
    [SerializeField] private string paintMaterialName = "CarPaint";
    [Tooltip("Pièces peintes en plastique, avec tout ce qu'elles contiennent : sous la peinture, du plastique noir et non du métal.")]
    [SerializeField] private string[] plasticParts = { "Bumper_F", "Bumper_R" };

    [Header("Pièces")]
    [Tooltip("Objets qui ne se déforment jamais, avec tout ce qu'ils contiennent : roues, freins, intérieur, volant...")]
    [SerializeField] private Transform[] doNotDeform = new Transform[0];

    private const int MaxContactsPerImpact = 4;
    private static readonly ContactPoint[] contactBuffer = new ContactPoint[16];

    private Rigidbody rb;
    private Sante health;
    private readonly List<DeformableMesh> meshes = new List<DeformableMesh>();
    private readonly List<DeformableCollider> colliders = new List<DeformableCollider>();
    private float nextDeformTime;

    /// <summary>Appelé après chaque choc qui a déformé la tôle (point du choc, vitesse du choc en m/s).</summary>
    public event Action<Vector3, float> Impacted;

    /// <summary>
    /// Froissement avancé seulement : appelé à chaque choc avec ses contacts (repère de la voiture) et leur nombre.
    /// Le tableau est réutilisé au choc suivant : ne pas le garder.
    /// </summary>
    public event Action<CrushImpact[], int> Crushed;

    /// <summary>Vrai si le froissement avancé est actif : Crushed est alors appelé à chaque choc.</summary>
    public bool AdvancedCrush => advancedCrush;
    /// <summary>Vrai juste après un choc.</summary>
    public bool RecentImpact => Time.time - lastCrushTime < 0.5f;
    private float lastCrushTime = float.NegativeInfinity;

    /// <summary>Vitesse de la voiture juste avant le dernier choc.</summary>
    public Vector3 VelocityBeforeImpact { get; private set; }

    /// <summary>Niveau de dégâts de la voiture, d'après ses points de vie (VehicleDamage).</summary>
    public VehicleDamageLevel Level
    {
        get
        {
            if (health == null) return VehicleDamageLevel.Intact;
            float n = health.Proportion;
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
        CollectMeshes();
    }

    private void CollectMeshes()
    {
        Material metal = advancedCrush ? VehicleFx.LoadMaterial("PaintDamage") : null, plastic = advancedCrush ? VehicleFx.LoadMaterial("PaintDamagePlastic") : null;
        foreach (var filter in GetComponentsInChildren<MeshFilter>(true))
        {
            if (IsExcluded(filter.transform)) continue;
            var deformable = DeformableMesh.TryCreate(filter);
            if (deformable == null) continue;
            meshes.Add(deformable);
            if (metal != null) deformable.EnablePaint(transform, paintMaterialName, IsPlastic(filter.transform) ? plastic : metal);
        }
        if (!advancedCrush || !crushColliders) return;
        foreach (var shape in GetComponentsInChildren<MeshCollider>(true))
        {
            if (IsExcluded(shape.transform)) continue;
            var deformable = DeformableCollider.TryCreate(shape);
            if (deformable != null) colliders.Add(deformable);
        }
    }

    private bool IsPlastic(Transform t)
    {
        for (; t != null && t != transform; t = t.parent)
            if (Array.IndexOf(plasticParts, t.name) >= 0) return true;
        return false;
    }

    private void OnDestroy() => ReleaseAll();

    private void ReleaseAll()
    {
        crushQueue.Clear();
        foreach (var m in meshes) m.Dispose();
        meshes.Clear();
        foreach (var c in colliders) c.Dispose();
        colliders.Clear();
    }

    /// <summary>Tôle, peinture et formes de collision neuves. Les pièces décrochées doivent déjà être remises en place.</summary>
    public void Repair()
    {
        ReleaseAll();
        pendingCount = 0;
        CollectMeshes();
    }

    /// <summary>
    /// Raye la peinture à cet endroit, sans la déformer (la voiture frotte un mur, une autre voiture...).
    /// normal : perpendiculaire à l'obstacle ; slide : sens du frottement ; amount : 0 à 1.
    /// </summary>
    public void Scrape(Vector3 worldPoint, Vector3 normal, Vector3 slide, float amount)
    {
        if (!advancedCrush || amount <= 0f) return;
        Vector3 inward = transform.InverseTransformDirection(normal);
        if (inward.y > GroundDot) return;
        Vector3 along = Vector3.ProjectOnPlane(transform.InverseTransformDirection(slide), inward);
        if (along.sqrMagnitude < 0.01f) return;
        Vector3 point = transform.InverseTransformPoint(worldPoint);
        foreach (var m in meshes)
        {
            Bounds bounds = m.WorldBounds;
            bounds.Expand(0.3f);
            if (!bounds.Contains(worldPoint)) continue;
            m.AddScrape(transform, point, inward, along.normalized, amount);
            m.Commit();
        }
    }

    /// <summary>Termine tout de suite le froissement de cette pièce (avant qu'elle ne bouge par rapport à la voiture).</summary>
    public void FinishCrush(Transform part)
    {
        for (int i = crushQueue.Count - 1; i >= 0; i--)
        {
            var m = crushQueue[i];
            if (!m.IsPartOf(part)) continue;
            crushQueue.RemoveAt(i);
            if (m.AddCrush(transform, crushImpacts, crushImpactCount, crush)) m.Commit();
        }
    }

    /// <summary>
    /// La pièce quitte la voiture : elle garde ses bosses mais n'en recevra plus.
    /// Ses meshes déformés sont ajoutés à "released" ; celui qui les reçoit doit les libérer (Dispose).
    /// </summary>
    public void ReleasePart(Transform part, List<IDisposable> released)
    {
        FinishCrush(part);
        for (int i = meshes.Count - 1; i >= 0; i--)
            if (meshes[i].IsPartOf(part)) { released.Add(meshes[i]); meshes.RemoveAt(i); }
        for (int i = colliders.Count - 1; i >= 0; i--)
            if (colliders[i].collider != null && colliders[i].collider.transform.IsChildOf(part))
            {
                released.Add(colliders[i]);
                colliders.RemoveAt(i);
            }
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
        if (advancedCrush) { RecordCrushContacts(collision); return; }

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
        Vector3 best = point, bestCurrent = point;
        foreach (var m in meshes)
        {
            Bounds bounds = m.WorldBounds;
            bounds.Expand(surfaceSearchDistance * 2f);
            if (bounds.Contains(point))
                m.FindSurfacePoint(point, inward, surfaceSearchDistance, SurfaceMaxOffset, ref bestScore, ref best, ref bestCurrent);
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
        => ApplyImpact(worldPoint, worldDirection, impactSpeed, float.PositiveInfinity);

    /// <summary>
    /// Comme ci-dessus, contre un obstacle de cette demi-largeur (m) : 0,1 = poteau, infini = mur.
    /// La largeur ne compte qu'avec le froissement avancé.
    /// </summary>
    public bool ApplyImpact(Vector3 worldPoint, Vector3 worldDirection, float impactSpeed, float obstacleHalfWidth)
    {
        if (advancedCrush)
        {
            Vector3 inward = transform.InverseTransformDirection(worldDirection).normalized;
            if (inward == Vector3.zero) return false;
            GetSurfaceAxes(inward, out Vector3 axisA, out _);
            Vector3 local = transform.InverseTransformPoint(worldPoint);
            float a = Vector3.Dot(local, axisA);
            pendingContacts[0] = new CrushContact
            {
                point = local, inward = inward, direction = inward, share = 1f,
                minA = a - obstacleHalfWidth, maxA = a + obstacleHalfWidth,
                minB = float.NegativeInfinity, maxB = float.PositiveInfinity
            };
            VelocityBeforeImpact = rb.linearVelocity;
            return Crush(1, impactSpeed);
        }

        impactPoints[0] = SnapToBody(worldPoint, worldDirection);
        impactDirections[0] = worldDirection;
        impactRadii[0] = Mathf.Max(dentRadiusBySpeed.Evaluate(impactSpeed), MinDentRadius);
        impactDepths[0] = dentDepthBySpeed.Evaluate(impactSpeed);
        return Deform(impactPoints, impactDirections, impactRadii, impactDepths, 1, impactSpeed);
    }

    /// <summary>Un grêlon : une bosse de quelques millimètres sur le toit ou le capot. Ne compte pas comme un choc, n'abîme rien d'autre.</summary>
    public void Grelonner()
    {
        if (meshes.Count == 0 || grelons >= 24) return;
        // Une tôle large et haute : toit, capot ou coffre
        float haut = 0f;
        foreach (var m in meshes) haut = Mathf.Max(haut, m.WorldBounds.max.y);
        float plancher = transform.position.y + (haut - transform.position.y) * 0.55f;
        tolesPlates.Clear();
        foreach (var m in meshes) { Bounds b = m.WorldBounds; if (b.size.x * b.size.z > 0.5f && b.max.y > plancher) tolesPlates.Add(b); }
        if (tolesPlates.Count == 0) return;
        Bounds t = tolesPlates[UnityEngine.Random.Range(0, tolesPlates.Count)];
        var p = new Vector3(UnityEngine.Random.Range(t.min.x, t.max.x), t.max.y, UnityEngine.Random.Range(t.min.z, t.max.z));
        p = SnapToBody(p, Vector3.down);
        float creux = UnityEngine.Random.Range(0.003f, 0.007f);
        bool touche = false;
        foreach (var m in meshes)
        {
            Bounds b = m.WorldBounds; b.Expand(0.28f);
            if (!b.Contains(p)) continue;
            m.AddDent(p, Vector3.down, 0.14f, creux, maxDisplacement);
            touche |= m.Commit();
        }
        if (touche) grelons++;
    }
    private static readonly List<Bounds> tolesPlates = new List<Bounds>();
    private int grelons;
    /// <summary>Petites bosses de grêle reçues.</summary>
    public int Grelons => grelons;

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
    // Froissement avancé
    // ------------------------------------------------------------------

    // Contact mémorisé pendant le pas de physique, dans le repère de la voiture (elle bouge avant qu'on le traite)
    private struct CrushContact
    {
        public Vector3 point, inward, direction;
        public float share;                     // part de la vitesse du choc reçue à ce contact (0 à 1)
        public float minA, maxA, minB, maxB;    // étendue de l'obstacle le long de sa surface
    }

    private const int MaxCrushContacts = 8;
    // Deux contacts plus proches que ça, orientés pareil, donnent le même froissement
    private const float ContactMergeDistance = 0.25f;
    // Temps de calcul maximal par image, pour qu'un gros choc ne fasse pas saccader le jeu
    private const double CrushBudgetSeconds = 0.004;

    private readonly CrushContact[] pendingContacts = new CrushContact[MaxCrushContacts];
    private readonly CrushImpact[] crushImpacts = new CrushImpact[MaxCrushContacts];
    private readonly List<DeformableMesh> crushQueue = new List<DeformableMesh>(); // meshes qui n'ont pas encore reçu le dernier choc
    private int crushImpactCount;
    private int pendingCount;
    private Vector3 lastVelocity, lastAngularVelocity;

    // Un vrai choc dure 50 à 100 ms, et Unity l'étale souvent sur 2 ou 3 pas : on mesure la variation de vitesse
    // sur toute cette durée, sinon seule une partie du choc serait comptée
    private const int ImpactSteps = 3;
    private int stepsLeft;
    private Vector3 velocityBefore, angularVelocityBefore;

    // Une voiture à plusieurs formes de collision reçoit un message par forme : on mémorise tout,
    // et FixedUpdate traite le choc entier quand il est fini
    private void RecordCrushContacts(Collision collision)
    {
        int count = collision.GetContacts(contactBuffer);
        if (count == 0) return;
        var other = collision.collider;
        Vector3 relative = transform.InverseTransformDirection(collision.relativeVelocity);

        for (int i = 0; i < count; i++)
        {
            Vector3 inward = transform.InverseTransformDirection(contactBuffer[i].normal); // va de l'obstacle vers la voiture
            if (inward.y > GroundDot) continue; // par en dessous : sol, bordure, atterrissage
            Vector3 point = transform.InverseTransformPoint(contactBuffer[i].point);
            if (pendingCount >= MaxCrushContacts || IsAlreadyPending(point, inward)) continue;

            Vector3 direction = inward;
            if (relative.sqrMagnitude > 1f && Vector3.Dot(relative, inward) > 0f)
                direction = (relative.normalized * 0.4f + inward * 0.6f).normalized;

            GetSurfaceAxes(inward, out Vector3 axisA, out Vector3 axisB);
            GetObstacleSpan(other, axisA, out float minA, out float maxA);
            GetObstacleSpan(other, axisB, out float minB, out float maxB);
            if (pendingCount == 0) // premier contact du choc
            {
                stepsLeft = ImpactSteps;
                velocityBefore = lastVelocity;
                angularVelocityBefore = lastAngularVelocity;
            }
            pendingContacts[pendingCount++] = new CrushContact
            {
                point = point, inward = inward, direction = direction,
                minA = minA, maxA = maxA, minB = minB, maxB = maxB
            };
        }
    }

    private bool IsAlreadyPending(Vector3 point, Vector3 inward)
    {
        for (int i = 0; i < pendingCount; i++)
            if ((pendingContacts[i].point - point).sqrMagnitude < ContactMergeDistance * ContactMergeDistance
                && Vector3.Dot(pendingContacts[i].inward, inward) > 0.9f) return true;
        return false;
    }

    private void FixedUpdate()
    {
        if (pendingCount > 0 && --stepsLeft <= 0)
        {
            VelocityBeforeImpact = velocityBefore;
            Crush(pendingCount, MeasureImpact());
            pendingCount = 0;
        }
        lastVelocity = rb.linearVelocity;
        lastAngularVelocity = rb.angularVelocity;
    }

    // Violence du choc (m/s) au contact le plus fort ; chaque contact reçoit sa part.
    // On compare la vitesse avant et après, perpendiculairement à l'obstacle : freiner ou frotter ne compte pas.
    // La moyenne entre le point touché et le centre de la voiture correspond à l'énergie absorbée par la tôle :
    // un coin accroché fait surtout tourner la voiture, il s'écrase donc moins qu'en plein centre.
    private float MeasureImpact()
    {
        Vector3 change = rb.linearVelocity - velocityBefore, spinChange = rb.angularVelocity - angularVelocityBefore;
        float strongest = 0f;
        for (int i = 0; i < pendingCount; i++)
        {
            Vector3 inward = transform.TransformDirection(pendingContacts[i].inward);
            Vector3 arm = transform.TransformPoint(pendingContacts[i].point) - rb.worldCenterOfMass;
            float center = Mathf.Max(0f, Vector3.Dot(change, inward));
            float atPoint = Mathf.Max(0f, Vector3.Dot(change + Vector3.Cross(spinChange, arm), inward));
            pendingContacts[i].share = Mathf.Sqrt(center * atPoint);
            strongest = Mathf.Max(strongest, pendingContacts[i].share);
        }
        if (strongest > 0f)
            for (int i = 0; i < pendingCount; i++) pendingContacts[i].share /= strongest;
        return strongest;
    }

    // Froisse la tôle pour les "count" premiers contacts mémorisés
    private bool Crush(int count, float impactSpeed)
    {
        if (impactSpeed <= impactThreshold) return false;
        ProcessCrushQueue(double.PositiveInfinity); // choc précédent pas encore fini : on le termine d'abord

        int used = 0;
        for (int i = 0; i < count; i++)
        {
            CrushContact c = pendingContacts[i];
            float speed = impactSpeed * c.share;
            float depth = crushDepthBySpeed.Evaluate(speed);
            if (speed <= impactThreshold || depth <= 0f) continue;

            Vector3 point = SnapToCurrentBody(c.point, c.inward);
            GetSurfaceAxes(c.inward, out Vector3 axisA, out Vector3 axisB);
            float a = Vector3.Dot(point, axisA), b = Vector3.Dot(point, axisB);
            crushImpacts[used++] = new CrushImpact
            {
                point = point, inward = c.inward, direction = c.direction, axisA = axisA, axisB = axisB,
                minA = c.minA - a, maxA = c.maxA - a, minB = c.minB - b, maxB = c.maxB - b,
                depth = depth, length = Mathf.Max(0.5f, depth * 2.6f), margin = 0.2f + depth * 0.6f,
                radius = crushRadiusBySpeed.Evaluate(speed), speed = speed
            };
        }
        if (used == 0) return false;

        crushImpactCount = used;
        lastCrushTime = Time.time;
        crushQueue.AddRange(meshes);
        foreach (var c in colliders) c.AddCrush(transform, crushImpacts, used, crush);
        Impacted?.Invoke(transform.TransformPoint(crushImpacts[0].point), impactSpeed);
        Crushed?.Invoke(crushImpacts, used);
        return true;
    }

    // La tôle dans sa forme actuelle : un deuxième choc au même endroit repart du fond de la bosse
    private Vector3 SnapToCurrentBody(Vector3 localPoint, Vector3 localInward)
    {
        Vector3 point = transform.TransformPoint(localPoint), inward = transform.TransformDirection(localInward);
        float reach = surfaceSearchDistance + crush.MaxLimit, bestScore = float.PositiveInfinity;
        Vector3 best = point, bestCurrent = point;
        foreach (var m in meshes)
        {
            if (m.IsDistantLod) continue; // même forme que la version détaillée, inutile de la chercher deux fois
            Bounds bounds = m.WorldBounds;
            bounds.Expand(reach * 2f);
            if (bounds.Contains(point))
                m.FindSurfacePoint(point, inward, reach, SurfaceMaxOffset, ref bestScore, ref best, ref bestCurrent);
        }
        return transform.InverseTransformPoint(bestCurrent);
    }

    // Les deux axes de la surface de contact (repère de la voiture)
    private static void GetSurfaceAxes(Vector3 inward, out Vector3 axisA, out Vector3 axisB)
    {
        axisA = Vector3.Cross(Vector3.up, inward);
        axisA = axisA.sqrMagnitude > 0.01f ? axisA.normalized : Vector3.right;
        axisB = Vector3.Cross(inward, axisA).normalized;
    }

    // Étendue de l'obstacle le long d'un axe de la voiture (coordonnées de la voiture)
    private void GetObstacleSpan(Collider obstacle, Vector3 localAxis, out float min, out float max)
    {
        Vector3 axis = transform.TransformDirection(localAxis);
        Vector3 center;
        float half;
        Transform t = obstacle.transform;
        if (obstacle is BoxCollider box) OrientedSpan(t, box.center, box.size * 0.5f, axis, out center, out half);
        else if (obstacle is MeshCollider mesh && mesh.sharedMesh != null)
            OrientedSpan(t, mesh.sharedMesh.bounds.center, mesh.sharedMesh.bounds.extents, axis, out center, out half);
        else
        {
            Bounds b = obstacle.bounds;
            center = b.center;
            half = Mathf.Abs(axis.x) * b.extents.x + Mathf.Abs(axis.y) * b.extents.y + Mathf.Abs(axis.z) * b.extents.z;
        }
        float middle = Vector3.Dot(center - transform.position, axis);
        min = middle - half;
        max = middle + half;
    }

    private static void OrientedSpan(Transform t, Vector3 localCenter, Vector3 extents, Vector3 axis, out Vector3 center, out float half)
    {
        center = t.TransformPoint(localCenter);
        half = Mathf.Abs(Vector3.Dot(t.TransformVector(new Vector3(extents.x, 0f, 0f)), axis))
             + Mathf.Abs(Vector3.Dot(t.TransformVector(new Vector3(0f, extents.y, 0f)), axis))
             + Mathf.Abs(Vector3.Dot(t.TransformVector(new Vector3(0f, 0f, extents.z)), axis));
    }

    private void LateUpdate()
    {
        if (crushQueue.Count > 0) ProcessCrushQueue(Time.realtimeSinceStartupAsDouble + CrushBudgetSeconds);
    }

    // Froisse les meshes en attente jusqu'à l'heure "end" ; le reste attend l'image suivante.
    // Ceux qu'on voit passent d'abord : les versions lointaines (LOD) peuvent attendre.
    private void ProcessCrushQueue(double end)
    {
        for (int pass = 0; pass < 2; pass++)
            for (int i = crushQueue.Count - 1; i >= 0; i--)
            {
                var m = crushQueue[i];
                if (pass == 0 && !m.IsVisible) continue;
                crushQueue.RemoveAt(i);
                if (!m.AddCrush(transform, crushImpacts, crushImpactCount, crush)) continue;
                m.Commit();
                if (Time.realtimeSinceStartupAsDouble > end) return;
            }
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
    [ContextMenu("Simuler un choc/Toit moyen")] private void TestRoofMedium() => Simulate(Vector3.up, TestMedium);
    [ContextMenu("Simuler un choc/Poteau avant fort")] private void TestPoleStrong() => Simulate(Vector3.forward, TestStrong, 0.12f);

    // Choc sur la face de la boîte de collision de la voiture, à mi-hauteur, dirigé vers son centre
    private void Simulate(Vector3 localSide, float impactSpeed, float obstacleHalfWidth = float.PositiveInfinity)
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
        if (advancedCrush && localSide.y == 0f) localPoint.y = 0.55f; // à hauteur de pare-chocs
        Vector3 worldPoint = transform.TransformPoint(localPoint);
        Vector3 direction = -transform.TransformDirection(localSide);
        if (!ApplyImpact(worldPoint, direction, impactSpeed, obstacleHalfWidth))
            Debug.Log("Simuler un choc : aucune tôle touchée (vérifie que le modèle est lisible et pas dans « Ne pas déformer »).", this);
    }
}
