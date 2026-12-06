using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Ragdoll construit automatiquement au lancement à partir du squelette Humanoid du modèle :
/// rien à régler à la main (pas besoin de l'assistant Ragdoll de Unity).
///
/// - Animé normalement tant que le ragdoll est éteint (les morceaux physiques sont inactifs).
/// - EnableRagdoll : le corps devient physique et tombe.
/// - Pour se relever : SavePose, puis DisableRagdoll, puis StartBlend. Le corps passe en douceur
///   de la pose au sol à la pose de l'animation.
///
/// Le modèle doit être importé en Humanoid (onglet Rig) avec un avatar valide.
/// </summary>
[DisallowMultipleComponent]
public class HumanoidRagdoll : MonoBehaviour
{
    [Tooltip("Animator du modèle. Vide = cherché dans les enfants.")]
    [SerializeField] private Animator animator;
    [Tooltip("Masse totale du corps, en kg.")]
    [SerializeField] private float totalMass = 70f;

    private class Part
    {
        public Transform bone;
        public Rigidbody body;
        public Collider collider;
    }

    private readonly List<Part> parts = new List<Part>();
    private Transform[] poseBones;
    private Quaternion[] savedRotations;
    private Vector3 savedHipsPosition;
    private Quaternion savedHipsRotation;
    private Vector3 hipsForwardLocal;     // l'avant du personnage, vu depuis les hanches
    private float blendStart, blendDuration;
    private bool blending;

    public bool IsValid => parts.Count > 0;
    public bool IsRagdoll { get; private set; }
    public Transform Hips { get; private set; }
    public Transform Head { get; private set; }
    public Rigidbody HipsBody { get; private set; }
    public Animator Animator => animator;

    /// <summary>Vrai si le personnage est couché sur le dos (visage vers le ciel).</summary>
    public bool IsFaceUp => Vector3.Dot(Hips.TransformDirection(hipsForwardLocal), Vector3.up) > 0f;

    /// <summary>Vitesse du bassin, pour savoir si le corps s'est immobilisé.</summary>
    public float HipsSpeed => HipsBody != null ? HipsBody.linearVelocity.magnitude : 0f;

    private void Awake()
    {
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (animator == null || !animator.isHuman || animator.avatar == null || !animator.avatar.isValid)
        {
            Debug.LogWarning($"HumanoidRagdoll ({name}) : le modèle doit être Humanoid avec un avatar valide. Pas de ragdoll.", this);
            return;
        }

        Build();
        SetPhysicsActive(false);
    }

    /// <summary>Choc reçu par un morceau du corps pendant le ragdoll (morceau, collision).</summary>
    public event System.Action<RagdollPart, Collision> Impact;

    /// <summary>Le personnage tombe : l'animation s'arrête et la physique prend le relais.</summary>
    public void EnableRagdoll(Vector3 velocity) => EnableRagdoll(velocity, 1f, 1f, Vector3.zero);

    /// <summary>
    /// Le personnage tombe, avec une vitesse de départ différente selon la hauteur de chaque morceau :
    /// lowRatio pour les pieds, highRatio pour le haut du corps.
    /// Ex. une voiture fauche les jambes (bas 1, haut 0,35) : le corps bascule vers le capot.
    /// Une bousculade pousse le torse (bas 0,3, haut 1) : le personnage trébuche et bascule.
    /// walkVelocity : vitesse du personnage juste avant (il marchait peut-être), donnée à tout le corps.
    /// </summary>
    public void EnableRagdoll(Vector3 velocity, float lowRatio, float highRatio, Vector3 walkVelocity)
    {
        if (!IsValid) return;
        blending = false;
        animator.enabled = false;

        SetPhysicsActive(true);
        float feetY = animator.transform.position.y;
        foreach (var p in parts)
        {
            float height01 = Mathf.Clamp01((p.bone.position.y - feetY) / 1.7f);
            p.body.linearVelocity = walkVelocity + velocity * Mathf.Lerp(lowRatio, highRatio, height01);
            p.body.angularVelocity = Vector3.zero;
        }
        IsRagdoll = true;
    }

    /// <summary>Pousse le morceau du corps le plus proche de "point" (impact de balle sur un corps au sol par exemple).</summary>
    public void AddImpulseAtPoint(Vector3 point, Vector3 impulse)
    {
        if (!IsRagdoll) return;
        Part closest = null;
        float best = float.PositiveInfinity;
        foreach (var p in parts)
        {
            float d = (p.collider.ClosestPoint(point) - point).sqrMagnitude;
            if (d < best) { best = d; closest = p; }
        }
        if (closest != null) closest.body.AddForceAtPosition(impulse, point, ForceMode.Impulse);
    }

    /// <summary>Appelé par RagdollPart quand un morceau du corps percute quelque chose.</summary>
    public void ReportImpact(RagdollPart part, Collision collision)
    {
        if (IsRagdoll) Impact?.Invoke(part, collision);
    }

    /// <summary>Retient la pose actuelle du corps (à appeler juste avant DisableRagdoll pour se relever).</summary>
    public void SavePose()
    {
        if (!IsValid) return;
        for (int i = 0; i < poseBones.Length; i++)
            savedRotations[i] = poseBones[i].localRotation;
        savedHipsPosition = Hips.position;
        savedHipsRotation = Hips.rotation;
    }

    /// <summary>La physique s'arrête (l'Animator doit être réactivé ensuite par le script qui pilote le personnage).</summary>
    public void DisableRagdoll()
    {
        if (!IsValid) return;
        SetPhysicsActive(false);
        IsRagdoll = false;
    }

    /// <summary>Passe en douceur de la pose retenue (SavePose) à la pose de l'animation, en "duration" secondes.</summary>
    public void StartBlend(float duration)
    {
        if (!IsValid) return;
        blendStart = Time.time;
        blendDuration = Mathf.Max(0.01f, duration);
        blending = true;
    }

    public bool IsBlending => blending;

    private void LateUpdate()
    {
        if (!blending) return;

        float t = Mathf.Clamp01((Time.time - blendStart) / blendDuration);
        t = t * t * (3f - 2f * t); // départ et arrivée en douceur

        // L'Animator vient d'écrire la pose animée : on la mélange avec la pose au sol
        Hips.position = Vector3.Lerp(savedHipsPosition, Hips.position, t);
        Hips.rotation = Quaternion.Slerp(savedHipsRotation, Hips.rotation, t);
        for (int i = 1; i < poseBones.Length; i++) // 0 = les hanches, déjà traitées
            poseBones[i].localRotation = Quaternion.Slerp(savedRotations[i], poseBones[i].localRotation, t);

        if (t >= 1f) blending = false;
    }

    private void SetPhysicsActive(bool active)
    {
        foreach (var p in parts)
        {
            if (active)
            {
                p.body.isKinematic = false;
                // Détection continue : un corps projeté vite ne traverse pas le sol ou les murs
                p.body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            }
            else
            {
                p.body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                p.body.isKinematic = true;
            }
            p.body.detectCollisions = active;
            p.collider.enabled = active;
            p.body.interpolation = active ? RigidbodyInterpolation.Interpolate : RigidbodyInterpolation.None;
        }
    }

    private static PhysicsMaterial bodyMaterial;

    // Un corps humain frotte beaucoup et ne rebondit pas (sinon il glisse au sol comme sur de la glace)
    private static PhysicsMaterial BodyMaterial
    {
        get
        {
            if (bodyMaterial == null)
            {
                bodyMaterial = new PhysicsMaterial("Ragdoll")
                {
                    dynamicFriction = 0.7f,
                    staticFriction = 0.9f,
                    bounciness = 0f,
                    frictionCombine = PhysicsMaterialCombine.Maximum,
                    bounceCombine = PhysicsMaterialCombine.Minimum,
                };
            }
            return bodyMaterial;
        }
    }

    // ------------------------------------------------------------------
    // Construction (mêmes réglages que l'assistant Ragdoll de Unity)
    // ------------------------------------------------------------------

    private void Build()
    {
        Transform Bone(HumanBodyBones b) => animator.GetBoneTransform(b);

        Hips = Bone(HumanBodyBones.Hips);
        Head = Bone(HumanBodyBones.Head);
        Transform chest = Bone(HumanBodyBones.Chest) ?? Bone(HumanBodyBones.Spine);
        Transform neck = Bone(HumanBodyBones.Neck) ?? Head;
        Transform lUpLeg = Bone(HumanBodyBones.LeftUpperLeg), rUpLeg = Bone(HumanBodyBones.RightUpperLeg);
        Transform lLeg = Bone(HumanBodyBones.LeftLowerLeg), rLeg = Bone(HumanBodyBones.RightLowerLeg);
        Transform lFoot = Bone(HumanBodyBones.LeftFoot), rFoot = Bone(HumanBodyBones.RightFoot);
        Transform lArm = Bone(HumanBodyBones.LeftUpperArm), rArm = Bone(HumanBodyBones.RightUpperArm);
        Transform lForearm = Bone(HumanBodyBones.LeftLowerArm), rForearm = Bone(HumanBodyBones.RightLowerArm);
        Transform lHand = Bone(HumanBodyBones.LeftHand), rHand = Bone(HumanBodyBones.RightHand);

        if (Hips == null || Head == null || chest == null || lUpLeg == null || rUpLeg == null || lLeg == null || rLeg == null ||
            lFoot == null || rFoot == null || lArm == null || rArm == null || lForearm == null || rForearm == null ||
            lHand == null || rHand == null)
        {
            Debug.LogWarning($"HumanoidRagdoll ({name}) : il manque des os dans l'avatar. Pas de ragdoll.", this);
            return;
        }

        Transform root = animator.transform;
        Vector3 right = root.right, up = root.up, forward = root.forward;
        hipsForwardLocal = Hips.InverseTransformDirection(forward);

        // Bassin (boîte)
        float hipsWidth = Vector3.Distance(lUpLeg.position, rUpLeg.position) * 1.8f;
        float hipsHeight = Mathf.Max(0.1f, Vector3.Distance(Hips.position, chest.position));
        Vector3 hipsCenter = (Hips.position + chest.position) * 0.5f - up * hipsHeight * 0.15f;
        var hipsPart = AddPart(Hips, 0.22f);
        AddBox(hipsPart, hipsCenter, right, hipsWidth, up, hipsHeight * 1.2f, forward, hipsWidth * 0.6f);
        HipsBody = hipsPart.body;

        // Torse (boîte, du torse jusqu'au cou)
        float shoulderWidth = Vector3.Distance(lArm.position, rArm.position);
        float chestHeight = Mathf.Max(0.1f, Vector3.Distance(chest.position, neck.position));
        var chestPart = AddPart(chest, 0.28f);
        AddBox(chestPart, (chest.position + neck.position) * 0.5f, right, shoulderWidth, up, chestHeight * 1.1f, forward, shoulderWidth * 0.5f);
        AddJoint(chestPart, hipsPart, right, forward, -20f, 20f, 10f);

        // Tête (sphère)
        float headRadius = Mathf.Max(0.05f, Vector3.Distance(neck.position, Head.position) * 1.1f);
        headRadius = Mathf.Clamp(headRadius, shoulderWidth * 0.2f, shoulderWidth * 0.35f);
        var headPart = AddPart(Head, 0.08f);
        AddSphere(headPart, Head.position + up * headRadius * 0.8f, headRadius);
        AddJoint(headPart, chestPart, right, forward, -40f, 25f, 25f);

        // Jambes et bras (capsules)
        AddLimb(lUpLeg, lLeg, 0.10f, 0.20f, hipsPart, right, forward, -20f, 70f, 30f, out var lThigh);
        AddLimb(rUpLeg, rLeg, 0.10f, 0.20f, hipsPart, right, forward, -20f, 70f, 30f, out var rThigh);
        AddLimb(lLeg, lFoot, 0.06f, 0.15f, lThigh, right, forward, -80f, 0f, 0f, out _);
        AddLimb(rLeg, rFoot, 0.06f, 0.15f, rThigh, right, forward, -80f, 0f, 0f, out _);
        AddLimb(lArm, lForearm, 0.03f, 0.20f, chestPart, up, forward, -70f, 10f, 50f, out var lUpper);
        AddLimb(rArm, rForearm, 0.03f, 0.20f, chestPart, up, forward, -70f, 10f, 50f, out var rUpper);
        AddLimb(lForearm, lHand, 0.023f, 0.17f, lUpper, forward, up, -90f, 0f, 0f, out _);
        AddLimb(rForearm, rHand, 0.023f, 0.17f, rUpper, forward, up, -90f, 0f, 0f, out _);

        // Masses : proportions réelles du corps humain (tronc ~50 %, tête 8 %, cuisse 10 %, jambe 6 %, bras 3 %, avant-bras 2,3 %)
        float sum = 0f;
        foreach (var p in parts) sum += p.body.mass;
        foreach (var p in parts)
        {
            p.body.mass *= totalMass / sum;
            p.collider.sharedMaterial = BodyMaterial;
        }

        poseBones = Hips.GetComponentsInChildren<Transform>(); // [0] = les hanches
        savedRotations = new Quaternion[poseBones.Length];
    }

    private Part AddPart(Transform bone, float massFraction)
    {
        var body = bone.gameObject.AddComponent<Rigidbody>();
        body.mass = massFraction;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        body.linearDamping = 0.05f;
        body.angularDamping = 1.5f;          // les muscles freinent les membres : pas de bras en "spaghetti"
        body.solverIterations = 16;          // articulations plus solides (pas de membres qui s'étirent)
        body.solverVelocityIterations = 6;
        body.maxDepenetrationVelocity = 4f;  // pas d'explosion si un morceau démarre dans un obstacle
        var part = new Part { bone = bone, body = body };
        parts.Add(part);

        var reporter = bone.gameObject.AddComponent<RagdollPart>();
        reporter.Owner = this;
        reporter.IsHead = bone == Head;
        return part;
    }

    private void AddLimb(Transform bone, Transform end, float massFraction, float radiusRatio,
                         Part parent, Vector3 axis, Vector3 swingAxis, float lowTwist, float highTwist, float swing,
                         out Part part)
    {
        part = AddPart(bone, massFraction);
        var capsule = bone.gameObject.AddComponent<CapsuleCollider>();
        Vector3 localEnd = bone.InverseTransformPoint(end.position);
        int direction = LargestAxis(localEnd);
        float length = Mathf.Abs(localEnd[direction]);
        capsule.direction = direction;
        capsule.center = localEnd * 0.5f;
        capsule.radius = length * radiusRatio;
        capsule.height = length + capsule.radius; // déborde un peu aux articulations
        part.collider = capsule;
        AddJoint(part, parent, axis, swingAxis, lowTwist, highTwist, swing);
    }

    private static void AddBox(Part part, Vector3 worldCenter, Vector3 axisA, float sizeA, Vector3 axisB, float sizeB, Vector3 axisC, float sizeC)
    {
        var box = part.bone.gameObject.AddComponent<BoxCollider>();
        box.center = part.bone.InverseTransformPoint(worldCenter);
        Vector3 size = Vector3.zero;
        AssignSize(ref size, part.bone.InverseTransformVector(axisA * sizeA));
        AssignSize(ref size, part.bone.InverseTransformVector(axisB * sizeB));
        AssignSize(ref size, part.bone.InverseTransformVector(axisC * sizeC));
        box.size = size;
        part.collider = box;
    }

    private static void AddSphere(Part part, Vector3 worldCenter, float worldRadius)
    {
        var sphere = part.bone.gameObject.AddComponent<SphereCollider>();
        sphere.center = part.bone.InverseTransformPoint(worldCenter);
        sphere.radius = part.bone.InverseTransformVector(Vector3.up * worldRadius).magnitude;
        part.collider = sphere;
    }

    private static void AddJoint(Part part, Part parent, Vector3 worldAxis, Vector3 worldSwingAxis, float lowTwist, float highTwist, float swing)
    {
        var joint = part.bone.gameObject.AddComponent<CharacterJoint>();
        joint.connectedBody = parent.body;
        joint.axis = MainAxis(part.bone.InverseTransformDirection(worldAxis));
        joint.swingAxis = MainAxis(part.bone.InverseTransformDirection(worldSwingAxis));
        joint.lowTwistLimit = new SoftJointLimit { limit = lowTwist };
        joint.highTwistLimit = new SoftJointLimit { limit = highTwist };
        joint.swing1Limit = new SoftJointLimit { limit = swing };
        joint.swing2Limit = new SoftJointLimit { limit = 0f };
        joint.enableProjection = true;   // évite que les membres s'étirent
        joint.enablePreprocessing = false;
    }

    // Une taille donnée le long d'une direction du monde va sur l'axe local le plus proche de cette direction
    private static void AssignSize(ref Vector3 size, Vector3 local)
    {
        int i = LargestAxis(local);
        size[i] = Mathf.Abs(local[i]);
    }

    private static int LargestAxis(Vector3 v)
    {
        float x = Mathf.Abs(v.x), y = Mathf.Abs(v.y), z = Mathf.Abs(v.z);
        return x >= y && x >= z ? 0 : y >= z ? 1 : 2;
    }

    private static Vector3 MainAxis(Vector3 v)
    {
        int i = LargestAxis(v);
        Vector3 axis = Vector3.zero;
        axis[i] = Mathf.Sign(v[i]);
        return axis;
    }
}
