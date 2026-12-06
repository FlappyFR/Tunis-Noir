using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Arme à feu. Posée dans le monde, elle tombe et roule avec la physique. Le joueur la ramasse avec E
/// (PlayerWeapons), et elle rejoint alors son inventaire.
///
/// Mise en place : objet vide (ex. "Pistol1911") avec ce script, et le modèle 3D en enfant.
/// Le modèle est remis automatiquement à sa taille réelle et tourné pour que le canon pointe vers
/// l'avant (flèche bleue). Si le canon pointe dans le mauvais sens, change "Model Barrel Axis".
/// Menu ⋮ du composant → "Ajuster le modèle" pour voir le résultat directement dans la scène.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class Weapon : MonoBehaviour
{
    public enum Axis { PlusZ, MinusZ, PlusX, MinusX }

    [Header("Identité")]
    [Tooltip("Nom affiché (« E : Équiper le 1911 »).")]
    [SerializeField] private string weaponName = "1911";

    [Header("Tir")]
    [Tooltip("Dégâts d'une balle dans le torse. Tête ×4, bras et jambes ×0,6.")]
    [SerializeField] private float damage = 35f;
    [Tooltip("Cadence maximale, en tirs par seconde.")]
    [SerializeField] private float fireRate = 6f;
    [Tooltip("Coché : tir en rafale en maintenant le clic. Décoché : un tir par clic (semi-automatique, comme un 1911).")]
    [SerializeField] private bool automatic = false;
    [Tooltip("Portée maximale, en mètres.")]
    [SerializeField] private float range = 120f;
    [Tooltip("Au-delà de cette distance, les dégâts diminuent (jusqu'à 60 % à la portée max).")]
    [SerializeField] private float falloffStart = 30f;
    [Tooltip("Poussée donnée à ce qui est touché (objets, corps).")]
    [SerializeField] private float impactForce = 8f;

    [Header("Précision")]
    [Tooltip("Imprécision de base en visant, en degrés.")]
    [SerializeField] private float baseSpread = 0.4f;
    [Tooltip("Imprécision ajoutée en marchant, en degrés.")]
    [SerializeField] private float movingSpread = 1.5f;
    [Tooltip("Imprécision ajoutée à chaque tir, en degrés (se résorbe ensuite).")]
    [SerializeField] private float spreadPerShot = 1.2f;
    [Tooltip("Vitesse à laquelle l'imprécision des tirs se résorbe, en degrés par seconde.")]
    [SerializeField] private float spreadRecovery = 4f;
    [Tooltip("Recul vers le haut, en degrés.")]
    [SerializeField] private float recoilUp = 2.5f;
    [Tooltip("Recul sur le côté (aléatoire), en degrés.")]
    [SerializeField] private float recoilSide = 0.7f;

    [Header("Munitions")]
    [SerializeField] private int magazineSize = 7;
    [Tooltip("Munitions de réserve à la découverte de l'arme.")]
    [SerializeField] private int startingReserve = 21;
    [Tooltip("Durée d'un rechargement, en secondes.")]
    [SerializeField] private float reloadTime = 1.6f;

    [Header("Modèle")]
    [Tooltip("Le modèle 3D (vide = premier enfant).")]
    [SerializeField] private Transform model;
    [Tooltip("Remet le modèle à sa taille réelle et dans le bon sens au lancement.")]
    [SerializeField] private bool autoFitModel = true;
    [Tooltip("Longueur réelle de l'arme, en mètres (1911 : 0,22 m).")]
    [SerializeField] private float realLength = 0.22f;
    [Tooltip("Dans quel sens pointe le canon dans le fichier 3D d'origine.")]
    [SerializeField] private Axis modelBarrelAxis = Axis.MinusZ;
    [Tooltip("Optionnel : bout du canon (d'où partent les balles). Vide = placé automatiquement.")]
    [SerializeField] private Transform muzzle;
    [Tooltip("Optionnel : poignée (là où se met la main). Vide = placée automatiquement.")]
    [SerializeField] private Transform grip;

    [Header("Tenue en main (sans visée)")]
    [Tooltip("Position de l'arme par rapport à la main droite. Règle-la en Play, puis recopie les valeurs.")]
    [SerializeField] private Vector3 holdPosition = new Vector3(0.02f, 0.09f, 0.03f);
    [Tooltip("Rotation de l'arme par rapport à la main droite, en degrés.")]
    [SerializeField] private Vector3 holdRotation = new Vector3(0f, 90f, 90f);

    [Header("Tenue en visant")]
    [Tooltip("Position de l'arme en visant, par rapport à l'épaule droite, en mètres : " +
             "X = vers la droite, Y = vers le haut, Z = bras tendu vers la cible. " +
             "Pour régler : PlayerWeapons → cocher « Lock Aim For Tuning » en Play.")]
    [SerializeField] private Vector3 aimPosition = new Vector3(0f, -0.03f, 0.45f);
    [Tooltip("Rotation ajoutée à l'arme en visant, en degrés (ex. Z pour pencher l'arme). " +
             "N'influence pas où vont les balles : elles partent toujours vers le réticule.")]
    [SerializeField] private Vector3 aimRotation = Vector3.zero;

    [Header("Effets")]
    [SerializeField] private AudioClip fireSound = null;
    [SerializeField] private AudioClip reloadSound = null;
    [SerializeField] private AudioClip emptySound = null;
    [SerializeField] private Color muzzleFlashColor = new Color(1f, 0.75f, 0.4f);

    private static readonly List<Weapon> dropped = new List<Weapon>();
    /// <summary>Armes posées dans le monde (ramassables).</summary>
    public static IReadOnlyList<Weapon> Dropped => dropped;

    public string WeaponName => weaponName;
    public float Damage => damage;
    public float Range => range;
    public float FalloffStart => falloffStart;
    public float ImpactForce => impactForce;
    public bool Automatic => automatic;
    public float BaseSpread => baseSpread;
    public float MovingSpread => movingSpread;
    public float SpreadPerShot => spreadPerShot;
    public float SpreadRecovery => spreadRecovery;
    public float RecoilUp => recoilUp;
    public float RecoilSide => recoilSide;
    public int MagazineSize => magazineSize;
    public int AmmoInMagazine { get; private set; }
    public int ReserveAmmo { get; set; }
    public bool IsReloading { get; private set; }
    public bool IsEquipped { get; private set; }
    public Vector3 HoldPosition => holdPosition;
    public Quaternion HoldRotation => Quaternion.Euler(holdRotation);
    public Vector3 AimPosition => aimPosition;
    public Quaternion AimRotation => Quaternion.Euler(aimRotation);
    public Transform Muzzle => muzzle;
    public Transform Grip => grip;

    private Rigidbody body;
    private Collider[] colliders;
    private AudioSource audioSource;
    private Light flashLight;
    private LineRenderer tracer;
    private float lastShotTime = float.NegativeInfinity;
    private float effectsEndTime;

    private void Awake()
    {
        body = GetComponent<Rigidbody>();
        if (model == null && transform.childCount > 0) model = transform.GetChild(0);
        if (autoFitModel) FitModel();

        colliders = GetComponentsInChildren<Collider>();
        if (colliders.Length == 0)
        {
            // Une boîte à la taille de l'arme, pour qu'elle tombe et roule au sol
            var box = gameObject.AddComponent<BoxCollider>();
            if (TryGetLocalBounds(out Bounds b)) { box.center = b.center; box.size = b.size; }
            colliders = new Collider[] { box };
        }

        body.mass = Mathf.Max(body.mass, 1.1f);
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

        CreateAutoPoints();
        CreateEffects();

        AmmoInMagazine = magazineSize;
        ReserveAmmo = startingReserve;
    }

    private void OnEnable() { if (!IsEquipped) dropped.Add(this); }
    private void OnDisable()
    {
        dropped.Remove(this);
        IsReloading = false; // un rechargement interrompu (arme rangée) est annulé
    }

    private void Update()
    {
        if (effectsEndTime > 0f && Time.time > effectsEndTime)
        {
            flashLight.enabled = false;
            tracer.enabled = false;
            effectsEndTime = 0f;
        }
    }

    // ------------------------------------------------------------------
    // Ramassage / lâcher
    // ------------------------------------------------------------------

    /// <summary>L'arme rejoint l'inventaire : plus de physique, elle suit la main.</summary>
    public void Equip(Transform hand)
    {
        IsEquipped = true;
        dropped.Remove(this);
        body.isKinematic = true;
        body.detectCollisions = false;
        foreach (var c in colliders) c.enabled = false;
        transform.SetParent(hand, true); // garde sa taille réelle, quelle que soit l'échelle des os
        PlaceInHand(hand);
    }

    /// <summary>
    /// Place l'arme dans la main avec Hold Position / Hold Rotation, en mètres
    /// (indépendant de l'échelle des os du modèle).
    /// </summary>
    public void PlaceInHand(Transform hand)
    {
        transform.SetPositionAndRotation(hand.position + hand.rotation * holdPosition, hand.rotation * HoldRotation);
    }

    /// <summary>L'arme est lâchée : elle retombe avec la physique.</summary>
    public void Drop(Vector3 position, Vector3 velocity)
    {
        StopAllCoroutines();
        IsReloading = false;
        IsEquipped = false;
        gameObject.SetActive(true);
        transform.SetParent(null, true);
        transform.position = position;
        foreach (var c in colliders) c.enabled = true;
        body.isKinematic = false;
        body.detectCollisions = true;
        body.linearVelocity = velocity;
        body.angularVelocity = Random.insideUnitSphere * 5f;
        if (!dropped.Contains(this)) dropped.Add(this);
    }

    // ------------------------------------------------------------------
    // Tir
    // ------------------------------------------------------------------

    public bool CanFire => !IsReloading && AmmoInMagazine > 0 && Time.time - lastShotTime >= 1f / fireRate;
    public bool IsEmpty => AmmoInMagazine <= 0;
    public bool CanReload => !IsReloading && AmmoInMagazine < magazineSize && ReserveAmmo > 0;

    /// <summary>Consomme une balle et joue les effets (flash, traçante vers hitPoint, son).</summary>
    public void Fire(Vector3 hitPoint)
    {
        lastShotTime = Time.time;
        AmmoInMagazine--;

        Vector3 origin = muzzle.position;
        flashLight.enabled = true;
        flashLight.intensity = Random.Range(2.5f, 4f);
        tracer.enabled = true;
        tracer.SetPosition(0, origin);
        tracer.SetPosition(1, hitPoint);
        effectsEndTime = Time.time + 0.04f;

        if (fireSound != null) audioSource.PlayOneShot(fireSound);
    }

    /// <summary>Clic à vide.</summary>
    public void DryFire()
    {
        if (Time.time - lastShotTime < 0.25f) return;
        lastShotTime = Time.time;
        if (emptySound != null) audioSource.PlayOneShot(emptySound);
    }

    public void Reload()
    {
        if (!CanReload || !isActiveAndEnabled) return;
        StartCoroutine(ReloadRoutine());
    }

    private IEnumerator ReloadRoutine()
    {
        IsReloading = true;
        if (reloadSound != null) audioSource.PlayOneShot(reloadSound);
        yield return new WaitForSeconds(reloadTime);
        int needed = magazineSize - AmmoInMagazine;
        int taken = Mathf.Min(needed, ReserveAmmo);
        AmmoInMagazine += taken;
        ReserveAmmo -= taken;
        IsReloading = false;
    }

    // ------------------------------------------------------------------
    // Modèle : taille réelle, sens du canon, points automatiques
    // ------------------------------------------------------------------

    [ContextMenu("Ajuster le modèle (taille et sens du canon)")]
    private void FitModelInEditor()
    {
        if (model == null && transform.childCount > 0) model = transform.GetChild(0);
#if UNITY_EDITOR
        if (model != null) UnityEditor.Undo.RecordObject(model, "Ajuster le modèle");
#endif
        FitModel();
    }

    // Toujours le même résultat, qu'on l'applique une ou plusieurs fois (rotation et échelle absolues)
    private void FitModel()
    {
        if (model == null) return;

        Quaternion rotation = modelBarrelAxis switch
        {
            Axis.MinusZ => Quaternion.Euler(0f, 180f, 0f),
            Axis.PlusX => Quaternion.Euler(0f, -90f, 0f),
            Axis.MinusX => Quaternion.Euler(0f, 90f, 0f),
            _ => Quaternion.identity,
        };
        model.SetLocalPositionAndRotation(Vector3.zero, rotation);
        model.localScale = Vector3.one;

        if (!TryGetLocalBounds(out Bounds bounds)) return;
        float longest = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
        if (longest <= 0f) return;

        float factor = realLength / longest;
        model.localScale = Vector3.one * factor;
        model.localPosition = -bounds.center * factor; // l'arme centrée sur son objet racine
    }

    private void CreateAutoPoints()
    {
        if (!TryGetLocalBounds(out Bounds b)) b = new Bounds(Vector3.zero, new Vector3(0.04f, 0.14f, realLength));

        if (muzzle == null)
        {
            // Bout du canon : tout à l'avant, dans la partie haute (la culasse)
            muzzle = new GameObject("Muzzle (auto)").transform;
            muzzle.SetParent(transform, false);
            muzzle.localPosition = new Vector3(b.center.x, b.max.y - b.size.y * 0.2f, b.max.z);
        }
        if (grip == null)
        {
            // Poignée : à l'arrière, sous la culasse
            grip = new GameObject("Grip (auto)").transform;
            grip.SetParent(transform, false);
            grip.localPosition = new Vector3(b.center.x, b.min.y + b.size.y * 0.45f, b.min.z + b.size.z * 0.2f);
        }
    }

    private void CreateEffects()
    {
        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 1f;
        audioSource.minDistance = 3f;
        audioSource.maxDistance = 150f;

        var flash = new GameObject("Muzzle Flash");
        flash.transform.SetParent(muzzle, false);
        flashLight = flash.AddComponent<Light>();
        flashLight.type = LightType.Point;
        flashLight.range = 5f;
        flashLight.color = muzzleFlashColor;
        flashLight.shadows = LightShadows.None;
        flashLight.enabled = false;

        var tracerObject = new GameObject("Tracer");
        tracerObject.transform.SetParent(transform, false);
        tracer = tracerObject.AddComponent<LineRenderer>();
        tracer.useWorldSpace = true;
        tracer.positionCount = 2;
        tracer.startWidth = 0.012f;
        tracer.endWidth = 0.004f;
        tracer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        tracer.receiveShadows = false;
        var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
        if (shader != null)
        {
            var material = new Material(shader);
            Color tracerColor = new Color(1f, 0.85f, 0.5f, 1f);
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", tracerColor);
            material.color = tracerColor;
            tracer.material = material;
        }
        tracer.enabled = false;
    }

    // Boîte englobant tous les maillages, dans le repère de l'objet racine
    private bool TryGetLocalBounds(out Bounds bounds)
    {
        bounds = default;
        bool any = false;
        foreach (var filter in GetComponentsInChildren<MeshFilter>())
        {
            var mesh = filter.sharedMesh;
            if (mesh == null) continue;
            Bounds mb = mesh.bounds;
            Vector3 min = mb.min, max = mb.max;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = new Vector3((i & 1) == 0 ? min.x : max.x, (i & 2) == 0 ? min.y : max.y, (i & 4) == 0 ? min.z : max.z);
                Vector3 local = transform.InverseTransformPoint(filter.transform.TransformPoint(corner));
                if (!any) { bounds = new Bounds(local, Vector3.zero); any = true; }
                else bounds.Encapsulate(local);
            }
        }
        return any;
    }
}
