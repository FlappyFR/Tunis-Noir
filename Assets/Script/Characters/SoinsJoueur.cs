using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Les bandages du joueur : touche B (flèche du bas à la manette). La pose se fait sur place : se déplacer, tirer,
/// viser ou prendre un coup l'interrompt, sans perdre le bandage.
/// </summary>
[RequireComponent(typeof(Sante))]
[DisallowMultipleComponent]
public class SoinsJoueur : MonoBehaviour
{
    [Tooltip("Bandages portés au début du jeu.")]
    [Min(0)] [SerializeField] private int bandages = 3;
    [Tooltip("Vitesse (m/s) à partir de laquelle on considère que le joueur ne reste plus sur place.")]
    [SerializeField] private float vitesseMaximale = 0.4f;

    /// <summary>Bandages restants.</summary>
    public int Bandages { get => bandages; set => bandages = Mathf.Max(0, value); }

    private Sante sante;
    private ThirdPersonController personnage;
    private ArmeAFeu arme;
    private PostureTir posture;
    private InputAction poser;

    private void Awake()
    {
        sante = GetComponent<Sante>();
        personnage = GetComponent<ThirdPersonController>();
        poser = new InputAction("Bandage", InputActionType.Button);
        poser.AddBinding("<Keyboard>/b");
        poser.AddBinding("<Gamepad>/dpad/down");
    }

    private void Start()
    {
        arme = GetComponent<ArmeAFeu>();
        posture = GetComponent<PostureTir>();
    }

    private void OnEnable()
    {
        poser.Enable();
        sante.BandageFini += SurBandageFini;
    }

    private void OnDisable()
    {
        poser.Disable();
        sante.InterrompreBandage();
        sante.BandageFini -= SurBandageFini;
    }

    private void OnDestroy() => poser.Dispose();

    /// <summary>Commence à poser un bandage. Renvoie faux si c'est impossible (aucun bandage, vie pleine, en mouvement...).</summary>
    public bool PoserUnBandage() => bandages > 0 && SurPlace && MainsLibres && sante.PoserUnBandage();

    private bool SurPlace => personnage == null || (personnage.isActiveAndEnabled && personnage.CurrentSpeed <= vitesseMaximale);
    private bool MainsLibres => (posture == null || posture.Actuelle == Posture.AuRepos) && (arme == null || !arme.Occupee);

    private void SurBandageFini(bool utilise)
    {
        if (utilise) bandages = Mathf.Max(0, bandages - 1);
    }

    private void Update()
    {
        if (poser.WasPressedThisFrame() && !CommandesTelephone.Garde(poser) && PoserUnBandage() && Telephone.DuJoueur != null) Telephone.DuJoueur.RangerTout(true);
        if (sante.PoseUnBandage && !(SurPlace && MainsLibres)) sante.InterrompreBandage();
    }
}
