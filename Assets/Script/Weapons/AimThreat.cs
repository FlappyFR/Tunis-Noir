using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Indique aux passants (PedestrianAI) que ce personnage pointe une arme, et dans quelle direction.
/// À placer sur le Player.
///
/// CommandesArmes le tient à jour : arme levée (IsAiming), arme à la main même baissée (ArmeSortie),
/// et distance à laquelle on la remarque (la note de discrétion de l'arme).
/// Sur un personnage sans armes, « Test With Right Click » simule la visée avec le clic droit.
/// </summary>
public class AimThreat : MonoBehaviour
{
    [Tooltip("Test : maintenir le clic droit (ou la gâchette gauche) simule la visée avec une arme. À décocher quand les armes seront codées.")]
    [SerializeField] private bool testWithRightClick = true;
    [Tooltip("Caméra qui donne la direction de visée. Vide = Main Camera.")]
    [SerializeField] private Transform aimCamera;

    private static readonly List<AimThreat> all = new List<AimThreat>();
    public static IReadOnlyList<AimThreat> All => all;

    /// <summary>Vrai pendant que le personnage pointe une arme (à mettre à jour par le script des armes).</summary>
    public bool IsAiming { get; set; }
    /// <summary>Vrai dès que le personnage tient une arme, même baissée.</summary>
    public bool ArmeSortie { get; set; }
    /// <summary>Distance à laquelle on remarque l'arme, en mètres (0 = non précisée).</summary>
    public float DistanceRemarquee { get; set; }

    /// <summary>Point de départ de la visée (la caméra en vue à la 3e personne).</summary>
    public Vector3 AimOrigin => aimCamera != null ? aimCamera.position : transform.position + Vector3.up * 1.5f;
    /// <summary>Direction de la visée.</summary>
    public Vector3 AimDirection => aimCamera != null ? aimCamera.forward : transform.forward;

    private ThirdPersonController controller;
    private InventaireArmes weapons;
    private InputAction testAimAction;
    private GUIStyle crosshairStyle;

    private void Awake()
    {
        controller = GetComponent<ThirdPersonController>();
        weapons = GetComponent<InventaireArmes>();
        testAimAction = new InputAction("TestAim", InputActionType.Button);
        testAimAction.AddBinding("<Mouse>/rightButton");
        testAimAction.AddBinding("<Gamepad>/leftTrigger");
    }

    private void Start()
    {
        if (aimCamera == null && Camera.main != null) aimCamera = Camera.main.transform;
    }

    private void OnEnable()
    {
        all.Add(this);
        testAimAction.Enable();
    }

    private void OnDisable()
    {
        all.Remove(this);
        testAimAction.Disable();
        IsAiming = ArmeSortie = false;
    }

    private void OnDestroy() => testAimAction.Dispose();

    private void Update()
    {
        // Les vraies armes gèrent la visée : le mode test est ignoré
        if (weapons == null) weapons = GetComponent<InventaireArmes>();
        if (!testWithRightClick || weapons != null) return;
        // Pas de visée en voiture (le contrôleur à pied est alors désactivé)
        bool onFoot = controller == null || controller.isActiveAndEnabled;
        IsAiming = onFoot && testAimAction.IsPressed();
    }

    private void OnGUI()
    {
        if (!testWithRightClick || !IsAiming || weapons != null || Event.current.type != EventType.Repaint) return;
        if (crosshairStyle == null)
        {
            crosshairStyle = new GUIStyle(GUI.skin.label) { fontSize = 28, alignment = TextAnchor.MiddleCenter };
            crosshairStyle.normal.textColor = Color.white;
        }
        GUI.Label(new Rect(Screen.width * 0.5f - 20f, Screen.height * 0.5f - 20f, 40f, 40f), "+", crosshairStyle);
    }
}
