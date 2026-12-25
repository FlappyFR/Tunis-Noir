using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Inventaire d'armes du joueur, visée et tir. À placer sur le Player.
///
/// Commandes :
///   E                    : ramasser l'arme au sol (« E : Équiper le 1911 »)
///   Clic droit (maintenir) : viser (zoom par-dessus l'épaule, réticule)
///   Clic gauche          : tirer (en visant)
///   R                    : recharger
///   Molette / 1 2 3 4    : changer d'arme (1 = mains nues)
///   G                    : lâcher l'arme
/// Manette : Y ramasser, gâchette gauche viser, gâchette droite tirer, X recharger, LB / RB changer d'arme.
/// </summary>
[RequireComponent(typeof(ThirdPersonController))]
public class PlayerWeapons : MonoBehaviour
{
    [Header("Inventaire")]
    [Tooltip("Distance à laquelle on peut ramasser une arme, en mètres.")]
    [SerializeField] private float pickupRadius = 1.5f;
    [Tooltip("Nombre maximal d'armes portées.")]
    [SerializeField] private int maxWeapons = 3;

    [Header("Tir")]
    [Tooltip("Couches que les balles peuvent toucher.")]
    [SerializeField] private LayerMask shootableLayers = ~0;
    [Tooltip("Distance à laquelle les passants entendent un coup de feu et paniquent, en mètres.")]
    [SerializeField] private float gunshotHearingDistance = 50f;

    [Header("Réglage")]
    [Tooltip("Pour régler la tenue de l'arme en visant : coche en Play, la visée reste active sans tenir le clic droit. " +
             "Appuie sur Échap pour libérer la souris et modifie « Aim Position / Aim Rotation » sur l'arme.")]
    [SerializeField] private bool lockAimForTuning = false;

    [Header("Réticule")]
    [SerializeField] private Color crosshairColor = new Color(1f, 1f, 1f, 0.9f);
    [Tooltip("Longueur des traits du réticule, en pixels.")]
    [SerializeField] private float crosshairLength = 6f;

    /// <summary>Arme en main (null = mains nues).</summary>
    public Weapon Current => currentIndex >= 0 && currentIndex < inventory.Count ? inventory[currentIndex] : null;
    public bool IsAiming { get; private set; }
    public bool HasPickupInRange => nearbyPickup != null;
    /// <summary>Image où E a servi à ramasser une arme (pour ne pas monter en voiture en même temps).</summary>
    public int InteractFrame { get; private set; } = -1;
    /// <summary>Point visé (au centre de l'écran), mis à jour chaque image.</summary>
    public Vector3 AimPoint { get; private set; }
    public Vector3 AimGunPosition { get; private set; }
    public Quaternion AimGunRotation { get; private set; }

    private readonly List<Weapon> inventory = new List<Weapon>();
    private int currentIndex = -1;
    private Weapon nearbyPickup;
    private float bloom;                 // imprécision due aux tirs, en degrés
    private float hitMarkerEnd;
    private bool hitMarkerKill;

    private ThirdPersonController controller;
    private ThirdPersonCamera thirdPersonCamera;
    private AimThreat aimThreat;
    private Animator animator;
    private Transform rightHand;
    private Camera cam;
    private Camera thirdPersonCam; // la caméra de ThirdPersonCamera, cherchée une seule fois

    private InputAction interactAction, aimAction, fireAction, reloadAction, dropAction, scrollAction, nextAction, previousAction;
    private InputAction[] slotActions;

    private static readonly RaycastHit[] hits = new RaycastHit[32];

    private void Awake()
    {
        controller = GetComponent<ThirdPersonController>();
        aimThreat = GetComponent<AimThreat>();
        if (aimThreat == null) aimThreat = gameObject.AddComponent<AimThreat>();

        interactAction = Button("Interact", "<Keyboard>/e", "<Gamepad>/buttonNorth");
        aimAction = Button("Aim", "<Mouse>/rightButton", "<Gamepad>/leftTrigger");
        fireAction = Button("Fire", "<Mouse>/leftButton", "<Gamepad>/rightTrigger");
        reloadAction = Button("Reload", "<Keyboard>/r", "<Gamepad>/buttonWest");
        dropAction = Button("Drop", "<Keyboard>/g", null);
        nextAction = Button("Next", "<Gamepad>/rightShoulder", null);
        previousAction = Button("Previous", "<Gamepad>/leftShoulder", null);
        scrollAction = new InputAction("Scroll", InputActionType.Value, "<Mouse>/scroll/y");
        slotActions = new InputAction[4];
        for (int i = 0; i < slotActions.Length; i++)
            slotActions[i] = Button("Slot" + (i + 1), "<Keyboard>/" + (i + 1), null); // "1" = touche & sur AZERTY (même position)
    }

    private static InputAction Button(string name, string binding1, string binding2)
    {
        var action = new InputAction(name, InputActionType.Button);
        action.AddBinding(binding1);
        if (binding2 != null) action.AddBinding(binding2);
        return action;
    }

    private IEnumerable<InputAction> AllActions()
    {
        yield return interactAction; yield return aimAction; yield return fireAction; yield return reloadAction;
        yield return dropAction; yield return scrollAction; yield return nextAction; yield return previousAction;
        foreach (var a in slotActions) yield return a;
    }

    private void OnEnable() { foreach (var a in AllActions()) a.Enable(); }
    private void OnDisable() { foreach (var a in AllActions()) a.Disable(); }
    private void OnDestroy() { foreach (var a in AllActions()) a.Dispose(); }

    private void Start()
    {
        thirdPersonCamera = FindAnyObjectByType<ThirdPersonCamera>();
        if (thirdPersonCamera != null) thirdPersonCam = thirdPersonCamera.GetComponent<Camera>();
        animator = controller.Animator != null ? controller.Animator : GetComponentInChildren<Animator>();
        if (animator != null && animator.isHuman)
        {
            rightHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            if (!animator.TryGetComponent<WeaponAimIK>(out var ik)) ik = animator.gameObject.AddComponent<WeaponAimIK>();
            ik.Weapons = this;
        }
        if (rightHand == null)
        {
            Debug.LogWarning("PlayerWeapons : main droite introuvable (modèle Humanoid requis). L'arme sera tenue devant le personnage.", this);
            rightHand = transform;
        }
    }

    private void Update()
    {
        cam = thirdPersonCamera != null ? thirdPersonCam : Camera.main;
        bool onFoot = controller.isActiveAndEnabled;

        // En voiture : arme rangée, pas de visée
        if (Current != null) Current.gameObject.SetActive(onFoot);
        if (!onFoot || cam == null)
        {
            SetAiming(false);
            nearbyPickup = null;
            return;
        }

        nearbyPickup = FindPickup();
        if (interactAction.WasPressedThisFrame() && nearbyPickup != null)
        {
            PickUp(nearbyPickup);
            InteractFrame = Time.frameCount;
            nearbyPickup = null;
        }

        HandleWeaponSwitching();

        if (dropAction.WasPressedThisFrame() && Current != null) DropCurrent();

        SetAiming(Current != null && (aimAction.IsPressed() || lockAimForTuning));

        UpdateAimPose();

        bloom = Current != null ? Mathf.MoveTowards(bloom, 0f, Current.SpreadRecovery * Time.deltaTime) : 0f;

        if (Current != null)
        {
            if (reloadAction.WasPressedThisFrame()) Current.Reload();

            bool wantsFire = Current.Automatic ? fireAction.IsPressed() : fireAction.WasPressedThisFrame();
            if (IsAiming && wantsFire)
            {
                if (Current.CanFire) Shoot();
                else if (Current.IsEmpty && !Current.IsReloading)
                {
                    Current.DryFire();
                    Current.Reload(); // rechargement automatique quand le chargeur est vide
                }
            }
        }
    }

    private void LateUpdate()
    {
        var weapon = Current;
        if (weapon == null || !weapon.gameObject.activeInHierarchy) return;

        if (IsAiming)
        {
            // En visant, l'arme pointe exactement vers le réticule ; les mains viennent la tenir (WeaponAimIK)
            weapon.transform.SetPositionAndRotation(AimGunPosition, AimGunRotation);
        }
        else
        {
            weapon.PlaceInHand(rightHand);
        }
    }

    private void SetAiming(bool aiming)
    {
        IsAiming = aiming;
        controller.IsAiming = aiming;
        if (thirdPersonCamera != null) thirdPersonCamera.IsAiming = aiming;
        aimThreat.IsAiming = aiming;
    }

    // ------------------------------------------------------------------
    // Visée et tir
    // ------------------------------------------------------------------

    /// <summary>Imprécision actuelle, en degrés : de base + en mouvement + après les tirs.</summary>
    public float CurrentSpread
    {
        get
        {
            if (Current == null) return 0f;
            float moving = Mathf.Clamp01(controller.CurrentSpeed / 2f);
            return Current.BaseSpread + Current.MovingSpread * moving + bloom;
        }
    }

    private void UpdateAimPose()
    {
        Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        float range = Current != null ? Current.Range : 100f;
        AimPoint = FindHit(ray, range, out RaycastHit hit) ? hit.point : ray.origin + ray.direction * range;

        // L'arme se tient devant l'épaule droite (réglage "Aim Position" de l'arme), tendue vers le point visé
        Vector3 shoulder = transform.position + Vector3.up * (controller.CurrentHeight * 0.8f) + transform.right * 0.18f;
        Vector3 toAim = AimPoint - shoulder;
        Quaternion basis = toAim.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(toAim, Vector3.up) : transform.rotation;
        Vector3 offset = Current != null ? Current.AimPosition : new Vector3(0f, -0.03f, 0.45f);
        AimGunPosition = shoulder + basis * offset;

        // Le canon vise exactement le point visé depuis là où se trouve l'arme
        Vector3 toTarget = AimPoint - AimGunPosition;
        Quaternion pointing = toTarget.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(toTarget, Vector3.up) : basis;
        AimGunRotation = Current != null ? pointing * Current.AimRotation : pointing;
    }

    private void Shoot()
    {
        var weapon = Current;

        // La balle part du centre de l'écran, déviée selon l'imprécision
        Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        Vector3 direction = Spread(ray.direction, CurrentSpread);
        Vector3 target = FindHit(new Ray(ray.origin, direction), weapon.Range, out RaycastHit hit)
            ? hit.point : ray.origin + direction * weapon.Range;
        bool hasHit = hit.collider != null;

        // Vérifie que rien ne bloque entre le canon et la cible (un mur juste devant le personnage)
        Vector3 muzzle = weapon.Muzzle.position;
        Vector3 toTarget = target - muzzle;
        if (toTarget.sqrMagnitude > 0.0001f &&
            FindHit(new Ray(muzzle, toTarget.normalized), toTarget.magnitude - 0.05f, out RaycastHit blocker))
        {
            hit = blocker;
            target = blocker.point;
            hasHit = true;
        }

        weapon.Fire(target);
        if (hasHit) ApplyHit(hit, (target - muzzle).normalized, weapon);

        bloom += weapon.SpreadPerShot;
        if (thirdPersonCamera != null)
            thirdPersonCamera.AddRecoil(weapon.RecoilUp, Random.Range(-weapon.RecoilSide, weapon.RecoilSide));

        // Les passants entendent le coup de feu et fuient
        foreach (var pedestrian in PedestrianAI.All)
        {
            if (Vector3.Distance(pedestrian.transform.position, transform.position) <= gunshotHearingDistance)
                pedestrian.Panic(transform.position, false);
        }
    }

    private void ApplyHit(RaycastHit hit, Vector3 direction, Weapon weapon)
    {
        float distance = Vector3.Distance(weapon.Muzzle.position, hit.point);
        float falloff = distance <= weapon.FalloffStart ? 1f
            : Mathf.Lerp(1f, 0.6f, (distance - weapon.FalloffStart) / Mathf.Max(1f, weapon.Range - weapon.FalloffStart));
        float damage = weapon.Damage * falloff;

        var pedestrian = hit.collider.GetComponentInParent<PedestrianAI>();
        if (pedestrian != null)
        {
            bool killed = pedestrian.OnShot(damage, hit.collider, hit.point, direction, weapon.ImpactForce, transform.position);
            ShowHitMarker(killed);
            return;
        }

        // Vitre, moteur... : ce qui réagit à l'endroit exact touché (avant les points de vie : la dernière balle peut mettre le feu)
        foreach (var receiver in hit.collider.GetComponentsInParent<IShotReceiver>()) receiver.OnShot(hit.point, direction);

        var health = hit.collider.GetComponentInParent<Health>();
        if (health != null)
        {
            health.TakeDamage(damage);
            ShowHitMarker(health.IsDead);
        }

        var body = hit.rigidbody;
        if (body != null && !body.isKinematic)
            body.AddForceAtPosition(direction * weapon.ImpactForce, hit.point, ForceMode.Impulse);
    }

    private void ShowHitMarker(bool kill)
    {
        hitMarkerEnd = Time.time + (kill ? 0.35f : 0.15f);
        hitMarkerKill = kill;
    }

    // Premier objet touché par le rayon, en ignorant le joueur et ce qui est entre la caméra et le joueur
    private bool FindHit(Ray ray, float maxDistance, out RaycastHit best)
    {
        best = default;
        float minDistance = Mathf.Max(0f, Vector3.Dot(transform.position - ray.origin, ray.direction) - 0.5f);
        int count = Physics.RaycastNonAlloc(ray, hits, maxDistance, shootableLayers, QueryTriggerInteraction.Ignore);
        float closest = float.PositiveInfinity;
        for (int i = 0; i < count; i++)
        {
            var h = hits[i];
            if (h.collider.transform.IsChildOf(transform)) continue;
            if (h.distance < minDistance && ray.origin == cam.transform.position) continue;
            if (h.distance < closest)
            {
                closest = h.distance;
                best = h;
            }
        }
        return closest < float.PositiveInfinity;
    }

    private static Vector3 Spread(Vector3 direction, float angle)
    {
        if (angle <= 0f) return direction;
        // Plus de tirs près du centre qu'au bord du cône
        Vector2 offset = Random.insideUnitCircle * Mathf.Tan(angle * Mathf.Deg2Rad);
        Quaternion basis = Quaternion.LookRotation(direction);
        return (basis * new Vector3(offset.x, offset.y, 1f)).normalized;
    }

    // ------------------------------------------------------------------
    // Inventaire
    // ------------------------------------------------------------------

    private Weapon FindPickup()
    {
        if (IsAiming) return null;
        Weapon best = null;
        float bestDistance = pickupRadius;
        foreach (var weapon in Weapon.Dropped)
        {
            Vector3 d = weapon.transform.position - transform.position;
            if (d.y < -1f || d.y > 2f) continue;
            d.y = 0f;
            float distance = d.magnitude;
            if (distance <= bestDistance)
            {
                best = weapon;
                bestDistance = distance;
            }
        }
        return best;
    }

    private void PickUp(Weapon weapon)
    {
        // Même arme déjà portée : on récupère seulement ses munitions
        foreach (var owned in inventory)
        {
            if (owned.WeaponName == weapon.WeaponName)
            {
                owned.ReserveAmmo += weapon.AmmoInMagazine + weapon.ReserveAmmo;
                Destroy(weapon.gameObject);
                return;
            }
        }

        if (inventory.Count >= maxWeapons)
        {
            // Inventaire plein : on échange avec l'arme en main
            if (Current != null) DropCurrent();
            else return;
        }

        weapon.Equip(rightHand);
        inventory.Add(weapon);
        SelectSlot(inventory.Count - 1);
    }

    private void DropCurrent()
    {
        var weapon = Current;
        inventory.RemoveAt(currentIndex);
        currentIndex = -1;
        Vector3 position = transform.position + Vector3.up * 1.2f + transform.forward * 0.5f;
        weapon.Drop(position, transform.forward * 2f + Vector3.up * 1.5f);
        SetAiming(false);
    }

    private void HandleWeaponSwitching()
    {
        for (int i = 0; i < slotActions.Length; i++)
        {
            if (!slotActions[i].WasPressedThisFrame()) continue;
            SelectSlot(i == 0 ? -1 : i - 1); // 1 = mains nues, 2 = première arme...
            return;
        }

        int step = 0;
        float scroll = scrollAction.ReadValue<float>();
        if (scroll > 0.1f || nextAction.WasPressedThisFrame()) step = 1;
        else if (scroll < -0.1f || previousAction.WasPressedThisFrame()) step = -1;
        if (step == 0) return;

        // Cycle : mains nues (-1), arme 0, arme 1...
        int count = inventory.Count + 1;
        int index = ((currentIndex + 1 + step) % count + count) % count - 1;
        SelectSlot(index);
    }

    private void SelectSlot(int index)
    {
        if (index >= inventory.Count) return;
        currentIndex = index;
        for (int i = 0; i < inventory.Count; i++)
            inventory[i].gameObject.SetActive(i == currentIndex);
        bloom = 0f;
    }

    // ------------------------------------------------------------------
    // Affichage
    // ------------------------------------------------------------------

    private static GUIStyle ammoStyle;

    private void OnGUI()
    {
        // Rien d'interactif ici : on ne dessine qu'une fois par image (pas pendant les autres événements de l'interface)
        if (Event.current.type != EventType.Repaint) return;
        if (!controller.isActiveAndEnabled) return;

        if (nearbyPickup != null)
            DrawPrompt($"E : Équiper le {nearbyPickup.WeaponName}");

        var weapon = Current;
        if (weapon != null)
        {
            // Nom de l'arme et munitions, en bas à droite
            string ammo = weapon.IsReloading ? "Rechargement..." : $"{weapon.AmmoInMagazine} / {weapon.ReserveAmmo}";
            if (ammoStyle == null)
            {
                ammoStyle = new GUIStyle(GUI.skin.label) { fontSize = 22, alignment = TextAnchor.LowerRight, fontStyle = FontStyle.Bold };
                ammoStyle.normal.textColor = Color.white;
            }
            GUI.Label(new Rect(Screen.width - 320f, Screen.height - 90f, 300f, 70f), $"{weapon.WeaponName}\n{ammo}", ammoStyle);
        }

        if (IsAiming && cam != null) DrawCrosshair();
    }

    private void DrawCrosshair()
    {
        float cx = Screen.width * 0.5f, cy = Screen.height * 0.5f;
        // L'écart des traits montre l'imprécision réelle
        float gap = Mathf.Tan(CurrentSpread * Mathf.Deg2Rad) / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * Screen.height * 0.5f;
        gap = Mathf.Max(3f, gap);
        float len = crosshairLength, t = 2f;

        Color previous = GUI.color;
        Texture2D tex = Texture2D.whiteTexture;

        GUI.color = new Color(0f, 0f, 0f, 0.5f); // contour sombre, lisible sur fond clair
        DrawCross(tex, cx, cy, gap, len, t + 2f);
        GUI.color = crosshairColor;
        DrawCross(tex, cx, cy, gap, len, t);
        GUI.DrawTexture(new Rect(cx - 1f, cy - 1f, 2f, 2f), tex);

        // Marqueur de touche : croix en X (rouge si le coup a tué)
        if (Time.time < hitMarkerEnd)
        {
            GUI.color = hitMarkerKill ? new Color(1f, 0.15f, 0.15f) : Color.white;
            var matrix = GUI.matrix;
            GUIUtility.RotateAroundPivot(45f, new Vector2(cx, cy));
            DrawCross(tex, cx, cy, gap + 4f, len, t);
            GUI.matrix = matrix;
        }

        GUI.color = previous;
    }

    private static void DrawCross(Texture2D tex, float cx, float cy, float gap, float len, float t)
    {
        GUI.DrawTexture(new Rect(cx - gap - len, cy - t * 0.5f, len, t), tex);
        GUI.DrawTexture(new Rect(cx + gap, cy - t * 0.5f, len, t), tex);
        GUI.DrawTexture(new Rect(cx - t * 0.5f, cy - gap - len, t, len), tex);
        GUI.DrawTexture(new Rect(cx - t * 0.5f, cy + gap, t, len), tex);
    }

    private static GUIStyle promptStyle;

    private static void DrawPrompt(string text)
    {
        if (promptStyle == null)
        {
            promptStyle = new GUIStyle(GUI.skin.box) { fontSize = 22, alignment = TextAnchor.MiddleCenter };
            promptStyle.normal.textColor = Color.white;
        }
        var size = new Vector2(380f, 44f);
        GUI.Box(new Rect((Screen.width - size.x) * 0.5f, Screen.height - size.y - 60f, size.x, size.y), text, promptStyle);
    }
}
