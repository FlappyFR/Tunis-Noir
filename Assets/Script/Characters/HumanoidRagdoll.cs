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
/// Articulations réalistes : un genou et un coude ne plient que dans un sens, la tête ne tourne pas de plus de 60°.
/// Avec SuivreLesOs, chaque os garde la vitesse qu'il avait à l'image précédente (le joueur) ; avec Muscles, le corps résiste
/// un instant et les bras protègent la tête avant que tout se relâche.
///
/// Le modèle doit être importé en Humanoid (onglet Rig) avec un avatar valide.
/// </summary>
[DefaultExecutionOrder(-600)] // lit la pose de l'image précédente avant que quelqu'un d'autre la change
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
        // Vitesse de l'os à l'image précédente
        public Vector3 position, vitesse, vitesseRotation;
        public Quaternion rotation;
        // Articulation : pose de référence, et ce que visent les muscles
        public ConfigurableJoint joint;
        public Part parent; // l'os physique au-dessus : il y a parfois un os non physique entre les deux (cou, clavicule)
        public Quaternion repos, repere, pose; // rotations par rapport à cet os
        public float tolere; // dépassement que l'animation lui avait laissé, en degrés
        public Quaternion Relative => Quaternion.Inverse(parent.bone.rotation) * bone.rotation;
        public float raideur, coupleMaximum;
        public bool mou; // blessé : ce morceau n'a plus de force
    }

    private readonly List<Part> parts = new List<Part>();
    private Transform[] poseBones;
    private Quaternion[] savedRotations;
    private Vector3 savedHipsPosition;
    private Quaternion savedHipsRotation;
    private Quaternion[] chemins; // sens du passage de chaque os, gardé d'une image à l'autre
    private Vector3 hipsForwardLocal;     // l'avant du personnage, vu depuis les hanches
    private float blendStart, blendDuration;
    private bool blending;
    private Part brasGauche, brasDroit, avantBrasGauche, avantBrasDroit, torse;
    private float finDesMuscles = -1f, dureeDesMuscles = 1f, dtMesure;
    private int imagesMesurees;

    /// <summary>Chaque os garde la vitesse qu'il avait à l'image précédente. Sinon : walkVelocity pour tous.</summary>
    public bool SuivreLesOs { get; set; }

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

    /// <summary>Couché et immobile, il garde sa position sans coûter de physique. Une balle ou un choc le réveille.</summary>
    public bool Fige { get; private set; }
    public void Figer(bool vrai)
    {
        if (!IsRagdoll || Fige == vrai) return;
        Fige = vrai;
        foreach (var p in parts) p.body.isKinematic = vrai;
    }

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

        Fige = false;
        SetPhysicsActive(true);
        float feetY = animator.transform.position.y;
        bool mesure = SuivreLesOs && imagesMesurees > 2;
        foreach (var p in parts)
        {
            float height01 = Mathf.Clamp01((p.bone.position.y - feetY) / 1.7f);
            Vector3 choc = velocity * Mathf.Lerp(lowRatio, highRatio, height01);
            p.body.angularVelocity = mesure ? p.vitesseRotation : Vector3.zero;
            p.body.linearVelocity = choc + (mesure ? p.vitesse + Vector3.Cross(p.vitesseRotation, p.body.worldCenterOfMass - p.bone.position) : walkVelocity);
            if (p.joint != null) p.pose = p.Relative;
            p.tolere = p.joint != null ? Mathf.Max(0f, Ecart(p, Quaternion.Inverse(p.parent.bone.rotation) * p.bone.rotation, out _, out _, out _, out _)) : 0f;
        }
        physiqueDepuis = Time.time;
        finDesMuscles = -1f;
        if (inerteDepuis >= 0f) { inerteDepuis = -1f; foreach (var p in parts) if (EstUnPied(p)) p.collider.sharedMaterial = BodyMaterial; }
        foreach (var p in parts) p.mou = false;
        RelacherLesMuscles();
        IsRagdoll = true;
    }

    // ------------------------------------------------------------------
    // Vitesse des os et muscles
    // ------------------------------------------------------------------

    // Tôt dans l'image : les os sont encore dans la pose vue à l'écran, IK comprise
    private void Update()
    {
        if (!SuivreLesOs || !IsValid) return;
        float dt = dtMesure;
        dtMesure = Time.deltaTime;
        if (IsRagdoll || !animator.enabled || dt <= 0f) { imagesMesurees = 0; if (IsRagdoll) return; }
        foreach (var p in parts)
        {
            Vector3 position = p.bone.position;
            Quaternion rotation = p.bone.rotation;
            if (imagesMesurees > 0)
            {
                Vector3 v = (position - p.position) / dt;
                Quaternion q = rotation * Quaternion.Inverse(p.rotation);
                if (q.w < 0f) q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
                q.ToAngleAxis(out float angle, out Vector3 axe);
                Vector3 w = float.IsInfinity(axe.x) || angle < 0.01f ? Vector3.zero : axe * (angle * Mathf.Deg2Rad / dt);
                // Une téléportation n'est pas une vitesse ; un mouvement humain ne dépasse pas une vingtaine de radians par seconde
                bool saut = v.sqrMagnitude > 45f * 45f;
                p.vitesse = saut ? Vector3.zero : Vector3.Lerp(p.vitesse, v, 0.7f);
                p.vitesseRotation = saut ? Vector3.zero : Vector3.ClampMagnitude(Vector3.Lerp(p.vitesseRotation, w, 0.7f), 18f);
            }
            else p.vitesse = p.vitesseRotation = Vector3.zero;
            p.position = position;
            p.rotation = rotation;
        }
        imagesMesurees++;
    }

    /// <summary>
    /// Pendant « duree » secondes, le corps résiste de moins en moins et les bras viennent devant la tête, puis tout se relâche.
    /// À appeler juste après EnableRagdoll.
    /// </summary>
    public void Muscles(float duree, bool protegerLaTete = true)
    {
        if (!IsRagdoll || duree <= 0f) return;
        dureeDesMuscles = duree;
        finDesMuscles = Time.time + duree;
        if (!protegerLaTete) return;
        // Le bras se lève devant, le coude plie : les mains arrivent devant le visage
        Vector3 devant = Hips.TransformDirection(hipsForwardLocal), haut = (Head.position - torse.bone.position).normalized;
        devant = Vector3.ProjectOnPlane(devant, haut).normalized;
        Vector3 droite = Vector3.Cross(haut, devant);
        Lever(brasGauche, avantBrasGauche, devant * 0.8f + haut * 0.2f - droite * 0.4f);
        Lever(brasDroit, avantBrasDroit, devant * 0.8f + haut * 0.2f + droite * 0.4f);
    }

    /// <summary>
    /// Mort ou évanoui : plus rien ne tient les jambes. Les semelles glissent et les genoux tombent sur le côté,
    /// au lieu de rester pliés en l'air. À appeler après EnableRagdoll.
    /// </summary>
    public void Inerte()
    {
        if (!IsRagdoll) return;
        inerteDepuis = Time.time;
        coteDesJambes = Random.value < 0.35f ? (Random.value < 0.5f ? -1 : 1) : 0;
        foreach (var p in parts) if (EstUnPied(p)) p.collider.sharedMaterial = Semelles;
    }

    private float inerteDepuis = -1f;
    private int coteDesJambes; // 0 : chacune du sien, sinon les deux du même côté
    private static PhysicsMaterial semelles;
    private static PhysicsMaterial Semelles => semelles != null ? semelles : semelles = new PhysicsMaterial("Semelle inerte")
        { dynamicFriction = 0.12f, staticFriction = 0.12f, bounciness = 0f, frictionCombine = PhysicsMaterialCombine.Minimum, bounceCombine = PhysicsMaterialCombine.Minimum };

    private bool EstUnPied(Part p) => p.bone == Animator.GetBoneTransform(HumanBodyBones.LeftFoot) || p.bone == Animator.GetBoneTransform(HumanBodyBones.RightFoot);

    private void LaisserTomberLesGenoux()
    {
        if (Time.time - inerteDepuis > 4f) return;
        Transform g = Animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg), d = Animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
        Vector3 droite = Vector3.ProjectOnPlane(d.position - g.position, Vector3.up);
        if (droite.sqrMagnitude < 0.0016f) return; // sur le flanc : ses jambes sont déjà couchées
        droite.Normalize();
        foreach (var p in parts)
        {
            if (p.bone != g && p.bone != d) continue;
            Vector3 genou = Animator.GetBoneTransform(p.bone == g ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg).position;
            float haut = genou.y - Hips.position.y;
            if (haut < 0.08f || p.body.angularVelocity.sqrMagnitude > 9f) continue;
            float cote = coteDesJambes != 0 ? coteDesJambes : p.bone == g ? -1f : 1f;
            p.body.AddTorque(Vector3.Cross(Vector3.up, droite * cote) * 14f, ForceMode.Acceleration);
        }
    }

    /// <summary>Ce membre n'a plus aucune force : sa jambe cède, son bras pend. À appeler après Muscles. Null = tous en ont de nouveau.</summary>
    public void SansForce(Transform os)
    {
        foreach (var p in parts) p.mou = os != null && (p.bone == os || p.bone.IsChildOf(os));
    }

    /// <summary>Les jambes n'ont plus de force, le haut du corps résiste encore : elles retombent au lieu de rester en l'air. À appeler après Muscles.</summary>
    public void JambesMolles()
    {
        foreach (var p in parts) p.mou |= p.bone == Animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg) || p.bone == Animator.GetBoneTransform(HumanBodyBones.RightUpperLeg)
            || p.bone == Animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg) || p.bone == Animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
    }

    private static void Lever(Part bras, Part avantBras, Vector3 direction)
    {
        Vector3 actuelle = avantBras.bone.position - bras.bone.position;
        Quaternion voulue = Quaternion.FromToRotation(actuelle, direction) * bras.bone.rotation;
        bras.pose = Quaternion.Inverse(bras.parent.bone.rotation) * voulue;
        // Coude plié à 105° : rotation négative autour de l'axe de l'articulation (voir Charniere)
        avantBras.pose = avantBras.repos * Quaternion.AngleAxis(105f, avantBras.joint.axis);
    }

    private void FixedUpdate()
    {
        if (!IsRagdoll || Fige) return;
        TenirLesLimites(false);
        if (inerteDepuis >= 0f) LaisserTomberLesGenoux();
        if (finDesMuscles < 0f) return;
        float reste = Mathf.Clamp01((finDesMuscles - Time.time) / dureeDesMuscles);
        if (reste <= 0f) { finDesMuscles = -1f; RelacherLesMuscles(); return; }
        foreach (var p in parts)
        {
            if (p.joint == null) continue;
            if (p.mou) { p.joint.slerpDrive = new JointDrive { positionSpring = 0f, positionDamper = Frein, maximumForce = 5f }; continue; }
            p.joint.targetRotation = Quaternion.Inverse(p.repere) * (Quaternion.Inverse(p.pose) * p.repos) * p.repere;
            p.joint.slerpDrive = new JointDrive { positionSpring = p.raideur * reste, positionDamper = p.raideur * 0.12f * reste + Frein, maximumForce = p.coupleMaximum * reste + 5f };
        }
    }

    // Un corps inerte garde un peu de frottement dans les articulations, jamais de raideur
    private const float Frein = 0.6f;
    private void RelacherLesMuscles()
    {
        foreach (var p in parts)
            if (p.joint != null) p.joint.slerpDrive = new JointDrive { positionSpring = 0f, positionDamper = Frein, maximumForce = 5f };
    }

    /// <summary>Pousse le morceau du corps le plus proche de "point" (impact de balle sur un corps au sol par exemple).</summary>
    public void AddImpulseAtPoint(Vector3 point, Vector3 impulse)
    {
        if (!IsRagdoll) return;
        Figer(false);
        Part closest = null;
        float best = float.PositiveInfinity;
        foreach (var p in parts)
        {
            float d = (p.collider.ClosestPoint(point) - point).sqrMagnitude;
            if (d < best) { best = d; closest = p; }
        }
        if (closest != null) closest.body.AddForceAtPosition(impulse, point, ForceMode.Impulse);
    }

    /// <summary>Le tronc se traîne dans cette direction, à cette vitesse (m/s) ; le reste suit. À redonner à chaque pas de physique.</summary>
    public void Trainer(Vector3 vitesse)
    {
        if (!IsRagdoll || Fige) return;
        foreach (var p in parts)
        {
            if (p.body != HipsBody && p != torse) continue;
            Vector3 v = p.body.linearVelocity;
            p.body.linearVelocity = new Vector3(vitesse.x, Mathf.Min(v.y, 0.3f), vitesse.z);
        }
    }

    /// <summary>Quelqu'un le tient par le haut du buste : il va vers cette prise sans dépasser cette vitesse, le reste traîne. À redonner à chaque pas de physique.</summary>
    public void Tirer(Vector3 prise, float vitesse)
    {
        if (!IsRagdoll || Fige) return;
        torse.body.linearVelocity = Vector3.ClampMagnitude((prise - torse.bone.position) * 7f, vitesse);
        torse.body.angularVelocity *= 0.8f;
        // Le bassin glisse mieux qu'il ne frotte : c'est un homme qui tire de tout son poids
        Vector3 v = HipsBody.linearVelocity, vers = Vector3.ProjectOnPlane(torse.bone.position - Hips.position, Vector3.up);
        if (vers.magnitude > 0.12f) HipsBody.linearVelocity = Vector3.Lerp(v, vers.normalized * Mathf.Min(vitesse, torse.body.linearVelocity.magnitude) + Vector3.up * Mathf.Min(v.y, 0f), 0.5f);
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
        Fige = false;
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
        chemins = new Quaternion[poseBones.Length];
    }

    // Entre deux poses presque opposées, le plus court chemin change de sens d'une image à l'autre et l'os saute.
    // On garde donc le sens pris au départ.
    private static Quaternion Passer(Quaternion de, Quaternion vers, float t, ref Quaternion chemin)
    {
        Quaternion d = Quaternion.Inverse(de) * vers;
        if (chemin.x == 0f && chemin.y == 0f && chemin.z == 0f && chemin.w == 0f) { if (d.w < 0f) d = new Quaternion(-d.x, -d.y, -d.z, -d.w); }
        else if (Quaternion.Dot(d, chemin) < 0f) d = new Quaternion(-d.x, -d.y, -d.z, -d.w);
        chemin = d;
        Vector3 axe = new Vector3(d.x, d.y, d.z);
        float s = axe.magnitude;
        if (s < 1e-5f) return de;
        float demi = Mathf.Atan2(s, d.w) * t;
        axe *= Mathf.Sin(demi) / s;
        return de * new Quaternion(axe.x, axe.y, axe.z, Mathf.Cos(demi));
    }

    public bool IsBlending => blending;

    private void LateUpdate()
    {
        if (IsRagdoll) TenirLesLimites(true);
        if (!blending) return;

        float t = Mathf.Clamp01((Time.time - blendStart) / blendDuration);
        t = t * t * (3f - 2f * t); // départ et arrivée en douceur

        // L'Animator vient d'écrire la pose animée : on la mélange avec la pose au sol
        Hips.position = Vector3.Lerp(savedHipsPosition, Hips.position, t);
        Hips.rotation = Passer(savedHipsRotation, Hips.rotation, t, ref chemins[0]);
        for (int i = 1; i < poseBones.Length; i++) // 0 = les hanches, déjà traitées
            poseBones[i].localRotation = Passer(savedRotations[i], poseBones[i].localRotation, t, ref chemins[i]);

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
    // Construction : capsules et boîtes à la taille du modèle, articulations aux limites d'un vrai corps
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
        // Mesuré sur la peau : le ventre va 17 cm devant, les reins 11 cm derrière
        AddBox(hipsPart, hipsCenter + forward * (hipsWidth * 0.12f), right, hipsWidth, up, hipsHeight * 1.2f, forward, hipsWidth * 0.85f);
        HipsBody = hipsPart.body;

        // Torse (boîte, du torse jusqu'au cou)
        float shoulderWidth = Vector3.Distance(lArm.position, rArm.position);
        float chestHeight = Mathf.Max(0.1f, Vector3.Distance(chest.position, neck.position));
        var chestPart = AddPart(chest, 0.28f);
        AddBox(chestPart, (chest.position + neck.position) * 0.5f - forward * 0.012f, right, shoulderWidth, up, chestHeight * 1.1f, forward, shoulderWidth * 0.74f); // l'épaisseur du vrai corps habillé
        torse = chestPart;
        // Se pencher en avant 40°, en arrière 20°, de côté 20°, tourner 25°
        Rotule(chestPart, hipsPart, right, up, -40f, 20f, 25f, 20f, 260f, 160f);

        // Tête (sphère)
        float headRadius = Mathf.Max(0.05f, Vector3.Distance(neck.position, Head.position) * 1.1f);
        headRadius = Mathf.Clamp(headRadius, shoulderWidth * 0.2f, shoulderWidth * 0.35f);
        headRadius = Mathf.Max(headRadius, 0.13f * animator.humanScale); // la vraie tête, nez et arrière du crâne compris : elle ne passe pas sous le sol
        var headPart = AddPart(Head, 0.08f);
        AddSphere(headPart, Head.position + up * headRadius * 0.83f + forward * headRadius * 0.3f, headRadius);
        // Menton vers la poitrine 45°, tête en arrière 45°, tourner 60°, pencher 35°
        Rotule(headPart, chestPart, right, up, -45f, 45f, 60f, 35f, 45f, 30f);

        for (int c = 0; c < 2; c++)
        {
            bool g = c == 0;
            Transform cuisse = g ? lUpLeg : rUpLeg, tibia = g ? lLeg : rLeg, pied = g ? lFoot : rFoot;
            Transform bras = g ? lArm : rArm, avantBras = g ? lForearm : rForearm, main = g ? lHand : rHand;

            // Hanche : lever le genou 105°, jambe en arrière 15°
            var pCuisse = AddLimb(cuisse, tibia.position, 0.10f, 0.20f);
            Rotule(pCuisse, hipsPart, right, up, -15f, 105f, 35f, 35f, 220f, 160f);
            // Genou : une charnière, jamais vers l'avant
            var pTibia = AddLimb(tibia, pied.position, 0.046f, 0.15f);
            Charniere(pTibia, pCuisse, cuisse.position, pied.position, right, 134f, 6f, 180f, 150f);
            Transform orteils = Bone(g ? HumanBodyBones.LeftToes : HumanBodyBones.RightToes);
            if (orteils != null)
            {
                var pPied = AddPart(pied, 0.014f);
                pPied.collider = Semelle(pied, orteils, root);
                Rotule(pPied, pTibia, right, up, -45f, 20f, 12f, 15f, 40f, 40f);
            }

            Vector3 cote = g ? -right : right;
            Transform doigts = Bone(g ? HumanBodyBones.LeftMiddleProximal : HumanBodyBones.RightMiddleProximal);
            var pBras = AddLimb(bras, avantBras.position, 0.03f, 0.18f);
            var pAvantBras = AddLimb(avantBras, doigts != null ? doigts.position : main.position, 0.023f, 0.17f);
            // Coude : une charnière qui plie vers l'avant du bras
            Vector3 sensDuBras = (avantBras.position - bras.position).normalized;
            Charniere(pAvantBras, pBras, bras.position, main.position, Vector3.Cross(sensDuBras, forward).normalized, 140f, 30f, 80f, 70f);
            // Épaule : un cône. Unity le centre sur la pose qu'a le bras quand l'articulation est créée, donc un peu en avant et en bas
            Quaternion avant = bras.rotation;
            bras.rotation = Quaternion.FromToRotation(sensDuBras, cote * 0.75f + forward * 0.62f - up * 0.15f) * avant;
            Physics.SyncTransforms();
            Vector3 long_ = (avantBras.position - bras.position).normalized;
            Rotule(pBras, chestPart, long_, Vector3.ProjectOnPlane(up, long_).normalized, -70f, 70f, 85f, 82f, 100f, 90f);
            bras.rotation = avant;
            Physics.SyncTransforms();
            if (g) (brasGauche, avantBrasGauche) = (pBras, pAvantBras); else (brasDroit, avantBrasDroit) = (pBras, pAvantBras);
        }

        // Masses : proportions réelles du corps humain (tronc ~50 %, tête 8 %, cuisse 10 %, jambe 6 %, bras 3 %, avant-bras 2,3 %)
        float sum = 0f;
        foreach (var p in parts) sum += p.body.mass;
        foreach (var p in parts)
        {
            p.body.mass *= totalMass / sum;
            p.collider.sharedMaterial = BodyMaterial;
        }
        Physics.SyncTransforms();
        foreach (var p in parts)
        {
            // Une main ou un pied pèse trop peu pour tenir tête au poids du corps : sans ce minimum, ses limites cèdent
            p.body.ResetInertiaTensor();
            float minimum = Mathf.Lerp(0.09f, 0.15f, Mathf.InverseLerp(1f, 8f, p.body.mass));
            p.body.inertiaTensor = Vector3.Max(p.body.inertiaTensor, Vector3.one * minimum);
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
        body.solverIterations = 60;          // articulations plus solides (pas de membres qui s'étirent ni qui se retournent)
        body.solverVelocityIterations = 20;
        body.maxDepenetrationVelocity = 4f;  // pas d'explosion si un morceau démarre dans un obstacle
        body.maxAngularVelocity = 25f;       // la valeur d'Unity (7) arrête net un bras lancé
        var part = new Part { bone = bone, body = body };
        parts.Add(part);

        var reporter = bone.gameObject.AddComponent<RagdollPart>();
        reporter.Owner = this;
        reporter.IsHead = bone == Head;
        return part;
    }

    private Part AddLimb(Transform bone, Vector3 end, float massFraction, float radiusRatio)
    {
        var part = AddPart(bone, massFraction);
        var capsule = bone.gameObject.AddComponent<CapsuleCollider>();
        Vector3 localEnd = bone.InverseTransformPoint(end);
        int direction = LargestAxis(localEnd);
        float length = Mathf.Abs(localEnd[direction]);
        capsule.direction = direction;
        capsule.center = localEnd * 0.5f;
        capsule.radius = length * radiusRatio;
        capsule.height = length + capsule.radius; // déborde un peu aux articulations
        part.collider = capsule;
        return part;
    }

    // Le pied : une boîte droite de la cheville à la pointe, sur un objet à part car l'os du pied est penché
    private Collider Semelle(Transform pied, Transform orteils, Transform root)
    {
        float hauteur = Mathf.Max(0.05f, root.InverseTransformPoint(pied.position).y), longueur = Vector3.ProjectOnPlane(orteils.position - pied.position, root.up).magnitude;
        var o = new GameObject("Semelle (corps)") { layer = pied.gameObject.layer }.transform;
        o.SetParent(pied, true);
        Vector3 devant = Vector3.ProjectOnPlane(orteils.position - pied.position, root.up).normalized;
        // Du talon (5 cm derrière la cheville) au bout des orteils (6 cm devant leur articulation)
        o.SetPositionAndRotation(pied.position - root.up * (hauteur * 0.55f) + devant * ((longueur + 0.01f) * 0.5f), Quaternion.LookRotation(devant, root.up));
        var boite = o.gameObject.AddComponent<BoxCollider>();
        Vector3 e = o.lossyScale;
        boite.size = new Vector3(0.105f / Mathf.Abs(e.x), hauteur * 0.85f / Mathf.Abs(e.y), (longueur + 0.125f) / Mathf.Abs(e.z));
        o.gameObject.AddComponent<RagdollPart>().Owner = this; // une balle dans le pied touche bien le corps
        return boite;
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

    // Genou ou coude. flexion : axe autour duquel le membre plie (main gauche : pouce dans l'axe, les doigts montrent le sens).
    // Le modèle a peut-être déjà le membre un peu plié : les limites comptent à partir de « tendu ».
    private static void Charniere(Part part, Part parent, Vector3 hautDuMembre, Vector3 bout, Vector3 flexion, float maximum, float torsion, float raideur, float couple)
    {
        Vector3 haut = (part.bone.position - hautDuMembre).normalized, bas = (bout - part.bone.position).normalized;
        float deja = Vector3.SignedAngle(haut, bas, flexion);
        // Unity compte à l'envers : plier est un angle négatif
        Rotule(part, parent, flexion, bas, -(maximum - deja), Mathf.Max(0f, deja) + 1f, torsion, 0f, raideur, couple);
    }

    // axe : rotation principale, de bas à haut degrés. second : deuxième axe, plus ou moins y ; le troisième, plus ou moins z.
    private static void Rotule(Part part, Part parent, Vector3 axe, Vector3 second, float bas, float haut, float y, float z, float raideur, float couple)
    {
        var os = part.bone;
        var joint = os.gameObject.AddComponent<ConfigurableJoint>();
        joint.connectedBody = parent.body;
        joint.axis = os.InverseTransformDirection(axe).normalized;
        joint.secondaryAxis = os.InverseTransformDirection(Vector3.ProjectOnPlane(second, axe)).normalized;
        joint.xMotion = joint.yMotion = joint.zMotion = ConfigurableJointMotion.Locked;
        joint.angularXMotion = joint.angularYMotion = ConfigurableJointMotion.Limited;
        joint.angularZMotion = z > 0f ? ConfigurableJointMotion.Limited : ConfigurableJointMotion.Locked;
        joint.lowAngularXLimit = new SoftJointLimit { limit = bas };
        joint.highAngularXLimit = new SoftJointLimit { limit = haut };
        joint.angularYLimit = new SoftJointLimit { limit = y };
        joint.angularZLimit = new SoftJointLimit { limit = z };
        joint.rotationDriveMode = RotationDriveMode.Slerp;
        joint.projectionMode = JointProjectionMode.PositionAndRotation; // évite que les membres s'étirent
        joint.projectionDistance = 0.02f;
        joint.projectionAngle = 10f;
        joint.enablePreprocessing = false;
        part.joint = joint;
        part.raideur = raideur;
        part.coupleMaximum = couple;
        part.parent = parent;
        part.repos = part.Relative;
        Vector3 devant = Vector3.Cross(joint.axis, joint.secondaryAxis).normalized;
        part.repere = Quaternion.LookRotation(devant, Vector3.Cross(devant, joint.axis).normalized);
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

    /// <summary>Angle de flexion d'une articulation (0 = tendu), pour les essais : 0 et 1 = coudes, 2 et 3 = genoux.</summary>
    public float Flexion(int laquelle)
    {
        Transform Os(HumanBodyBones b) => animator.GetBoneTransform(b);
        var (a, m, e) = laquelle switch
        {
            0 => (Os(HumanBodyBones.LeftUpperArm), Os(HumanBodyBones.LeftLowerArm), Os(HumanBodyBones.LeftHand)),
            1 => (Os(HumanBodyBones.RightUpperArm), Os(HumanBodyBones.RightLowerArm), Os(HumanBodyBones.RightHand)),
            2 => (Os(HumanBodyBones.LeftUpperLeg), Os(HumanBodyBones.LeftLowerLeg), Os(HumanBodyBones.LeftFoot)),
            _ => (Os(HumanBodyBones.RightUpperLeg), Os(HumanBodyBones.RightLowerLeg), Os(HumanBodyBones.RightFoot)),
        };
        // Signe : l'axe de la charnière, vu depuis l'os du haut
        foreach (var p in parts)
            if (p.bone == m) return Vector3.SignedAngle(m.position - a.position, e.position - m.position, p.parent.bone.rotation * p.repos * p.joint.axis);
        return 0f;
    }

    // Rotation depuis la pose de départ, dans le repère de l'articulation : inclinaison y et z (s), puis rotation autour de x.
    // Renvoie le dépassement de la limite la plus dépassée, en degrés (négatif : il reste de la marge).
    private static float Ecart(Part p, Quaternion relative, out float x, out float y, out float z, out Quaternion s)
    {
        Quaternion q = Quaternion.Inverse(p.repere) * Quaternion.Inverse(p.repos) * relative * p.repere;
        if (q.w < 0f) q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
        x = -2f * Mathf.Atan2(q.x, q.w) * Mathf.Rad2Deg;
        Quaternion torsion = new Quaternion(q.x, 0f, 0f, q.w).normalized;
        s = Quaternion.Inverse(torsion) * q;
        y = 2f * Mathf.Asin(Mathf.Clamp(Mathf.Abs(s.y), 0f, 1f)) * Mathf.Rad2Deg;
        z = 2f * Mathf.Asin(Mathf.Clamp(Mathf.Abs(s.z), 0f, 1f)) * Mathf.Rad2Deg;
        return Mathf.Max(p.joint.lowAngularXLimit.limit - x, x - p.joint.highAngularXLimit.limit, y - p.joint.angularYLimit.limit, z - p.joint.angularZLimit.limit);
    }

    private float physiqueDepuis;
    /// <summary>Depuis combien de temps la physique tient le corps, en secondes.</summary>
    public float TempsDePhysique => IsRagdoll ? Time.time - physiqueDepuis : 0f;

    // Un bras coincé sous le corps peut vaincre la limite de son articulation : la physique cède sous le poids.
    // On le ramène dans ses limites, avec tout ce qui y est attaché, un peu à chaque pas de calcul.
    // affichage : juste avant l'image, on corrige ce que le dernier calcul a encore laissé passer.
    private void TenirLesLimites(bool affichage)
    {
        const float jeu = 3f, parPas = 9f, retour = 70f;
        // La pose de l'animation dépassait parfois une limite : il y revient peu à peu, sinon la jambe saute et le pied passe sous le sol
        float rendu = (Time.time - physiqueDepuis) * retour;
        foreach (var p in parts)
        {
            if (p.joint == null) continue;
            Quaternion parent = affichage ? p.parent.bone.rotation : p.parent.body.rotation, actuelle = affichage ? p.bone.rotation : p.body.rotation;
            float trop = Ecart(p, Quaternion.Inverse(parent) * actuelle, out float x, out _, out _, out Quaternion s);
            float laisse = Mathf.Max(0f, p.tolere - rendu);
            if (trop <= jeu + laisse) continue;
            float bonX = Mathf.Clamp(x, p.joint.lowAngularXLimit.limit, p.joint.highAngularXLimit.limit) * -0.5f * Mathf.Deg2Rad;
            float my = Mathf.Sin(p.joint.angularYLimit.limit * 0.5f * Mathf.Deg2Rad), mz = Mathf.Sin(p.joint.angularZLimit.limit * 0.5f * Mathf.Deg2Rad);
            s.y = Mathf.Clamp(s.y, -my, my);
            s.z = Mathf.Clamp(s.z, -mz, mz);
            s.x = 0f;
            s.w = Mathf.Sqrt(Mathf.Max(0f, 1f - s.y * s.y - s.z * s.z));
            Quaternion bonne = parent * p.repos * p.repere * new Quaternion(Mathf.Sin(bonX), 0f, 0f, Mathf.Cos(bonX)) * s.normalized * Quaternion.Inverse(p.repere);
            Quaternion r = bonne * Quaternion.Inverse(actuelle);
            if (r.w < 0f) r = new Quaternion(-r.x, -r.y, -r.z, -r.w);
            r.ToAngleAxis(out float angle, out Vector3 axe);
            angle -= laisse;
            if (angle < 0.5f || float.IsInfinity(axe.x)) continue;
            if (affichage) { p.bone.rotation = Quaternion.AngleAxis(Mathf.Max(0f, angle - 1f), axe) * actuelle; continue; } // les os suivants suivent tout seuls
            r = Quaternion.AngleAxis(Mathf.Min(angle, Mathf.Max(parPas, angle * 0.6f)), axe);
            Vector3 pivot = p.body.position;
            foreach (var e in parts)
            {
                if (!DescendDe(e, p)) continue;
                e.body.position = pivot + r * (e.body.position - pivot);
                e.body.rotation = r * e.body.rotation;
            }
            // Il ne continue pas à forcer dans ce sens
            float force = Vector3.Dot(p.body.angularVelocity - p.parent.body.angularVelocity, axe);
            if (force < 0f) p.body.angularVelocity -= axe * force;
        }
    }

    private static bool DescendDe(Part e, Part p)
    {
        for (var x = e; x != null; x = x.parent) if (x == p) return true;
        return false;
    }

    /// <summary>Le plus grand dépassement d'une limite d'articulation en ce moment, en degrés, et l'os concerné (pour les essais).</summary>
    public float Depassement(out string os)
    {
        float pire = 0f;
        os = "";
        foreach (var p in parts)
        {
            if (p.joint == null) continue;
            float trop = Ecart(p, p.Relative, out float x, out float y, out float z, out _);
            if (trop > pire) (pire, os) = (trop, $"{p.bone.name} x {x:0} [{p.joint.lowAngularXLimit.limit:0};{p.joint.highAngularXLimit.limit:0}], y {y:0} [{p.joint.angularYLimit.limit:0}], z {z:0} [{p.joint.angularZLimit.limit:0}]");
        }
        return pire;
    }

    /// <summary>De combien la tête est tournée par rapport au torse, en degrés.</summary>
    public float RotationDeLaTete
    {
        get
        {
            foreach (var p in parts) if (p.bone == Head) return Quaternion.Angle(p.repos, p.Relative);
            return 0f;
        }
    }
}
