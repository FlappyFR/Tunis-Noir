using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Le personnage du joueur, vu par les autres scripts (caméra, armes, voitures, passants) : un résumé de ce que fait son corps.
/// Tout le travail est fait ailleurs, dans des composants ajoutés automatiquement s'ils manquent :
///  - CommandesJoueur lit le clavier, la souris et la manette ;
///  - MoteurDeplacement déplace le corps (les PNJ utilisent le même) ;
///  - les valeurs sont dans Assets/Resources/Reglages/ReglagesDeplacement.
///
/// À placer sur un objet vide « Player » (la logique) dont le modèle 3D est un enfant (l'apparence), pieds à la position (0, 0, 0).
/// Désactiver ce composant coupe tout le déplacement (en voiture, au sol...).
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class ThirdPersonController : MonoBehaviour
{
    [Header("Références")]
    [Tooltip("Caméra qui définit l'avant / l'arrière. Vide = Main Camera.")]
    [SerializeField] private Transform cameraTransform;
    [Tooltip("Animator du modèle (optionnel). Vide = cherché automatiquement dans les enfants.")]
    [SerializeField] private Animator animator;

    [Header("Animation")]
    [Tooltip("Lissage du paramètre Speed envoyé à l'Animator, en secondes.")]
    [SerializeField] private float animatorSpeedDamping = 0.1f;

    // --- État lisible par les autres scripts (caméra, animations, sons...) ---
    public MoteurDeplacement Moteur { get; private set; }
    /// <summary>Ce que fait le corps, et ce qui a le droit de l'interrompre.</summary>
    public GestionnaireEtats Etats { get; private set; }
    public float CurrentSpeed => Moteur != null ? Moteur.VitesseSol : 0f;
    /// <summary>« Course » de GLOCK_17.md : trot, accroupi rapide, et aussi sprint.</summary>
    public bool IsRunning => Moteur != null && (Moteur.Allure == Allure.Trot || Moteur.Allure == Allure.Sprint || Moteur.Allure == Allure.AccroupiRapide);
    public bool IsSprinting => Moteur != null && Moteur.Allure == Allure.Sprint;
    public bool IsCrouching => Moteur != null && Moteur.EstAccroupi;
    public bool IsGrounded => Moteur != null && Moteur.AuSol;
    /// <summary>Hauteur actuelle de la capsule (change pendant la transition accroupi / debout).</summary>
    public float CurrentHeight => controller.height;
    public float RunSpeed => Moteur.Reglages.sprint.vitesse;
    public float StandingHeight => Moteur.Reglages.hauteurDebout;
    /// <summary>Mis à vrai par CommandesArmes quand l'arme est levée : le corps suit la caméra et on se déplace en pas chassés.</summary>
    public bool FaceALaCamera { get; set; }
    /// <summary>Il cadre une photo : le corps suit l'appareil.</summary>
    public bool Cadre { get; set; }
    /// <summary>Mis à vrai par CommandesArmes quand le joueur vise : on ne court pas en visant.</summary>
    public bool AuPas { get; set; }
    /// <summary>Un tir vient de partir : même en courant vers l'arrière, le corps reste tourné vers la cible.</summary>
    public bool TirRecent { get; set; }
    /// <summary>Vitesse en proportion de la normale (l'arme en main ralentit). 1 = sans arme.</summary>
    public float MultiplicateurVitesse { get => Moteur.MultiplicateurVitesse; set => Moteur.MultiplicateurVitesse = value; }
    /// <summary>Ignore la touche accroupi (roue des armes ouverte).</summary>
    public bool AccroupiBloque { get; set; }
    /// <summary>Direction du déplacement voulu (longueur 0 à l'arrêt).</summary>
    public Vector3 DirectionDeplacement => Moteur != null ? Moteur.DirectionVoulue : Vector3.zero;
    public Transform Vue => cameraTransform;
    /// <summary>La caméra à pied (null si le personnage est suivi autrement).</summary>
    public ThirdPersonCamera CameraPied => cameraPied != null ? cameraPied : cameraPied = cameraTransform != null ? cameraTransform.GetComponent<ThirdPersonCamera>() : null;
    private ThirdPersonCamera cameraPied;

    /// <summary>Si renseigné, la caméra suit ce point au lieu du personnage (le corps au sol pendant un ragdoll).</summary>
    public System.Func<Vector3> CameraFollowOverride { get; set; }
    /// <summary>Point suivi par la caméra.</summary>
    public Vector3 CameraFollowPoint => CameraFollowOverride != null ? CameraFollowOverride() : transform.position + DecalageCamera;
    /// <summary>Décalage du point suivi. Dans l'eau, la caméra suit le bassin : les pieds passent derrière.</summary>
    public Vector3 DecalageCamera { get; set; }
    public Animator Animator => animator;
    public float Radius => controller != null ? controller.radius : GetComponent<CharacterController>().radius;

    private static readonly int SpeedHash = Animator.StringToHash("Speed");
    private static readonly int SensMarcheHash = Animator.StringToHash("SensMarche");
    private static readonly int CrouchHash = Animator.StringToHash("Crouch");
    private static readonly int GroundedHash = Animator.StringToHash("Grounded");

    /// <summary>Les animations du corps, choisies dans le catalogue.</summary>
    public AnimationCorps Corps { get; private set; }

    private CharacterController controller;
    private CommandesJoueur commandes;
    private Transform modelTransform;
    private Vector3 modelLocalPosition;
    private Quaternion modelLocalRotation;

    private RuntimeAnimatorController knownAnimatorController;
    private readonly HashSet<int> animatorParameters = new HashSet<int>();

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        Moteur = Composant<MoteurDeplacement>();
        Etats = Composant<GestionnaireEtats>();
        commandes = Composant<CommandesJoueur>();
        Composant<Squelette>();
        // L'ordre compte : chaque composant cherche les précédents en démarrant
        Composant<PoidsIK>();
        Corps = Composant<AnimationCorps>();
        Composant<Foulee>();
        Composant<PrevisionPieds>();
        Composant<PiedsIK>();
        Composant<Regard>();
        Composant<PivotSurPlace>();
        Composant<MainsIK>();
        Composant<SautAgressif>(); // ajoute Saut
        Composant<DetecteurObstacle>();
        Composant<PrisesAuBord>();
        Composant<Suspension>();
        Composant<Grimper>();
        Composant<Descendre>();
        Composant<RattrapageBord>();
        Composant<MonterEchelle>();
        Composant<BrasDetendus>();
        Composant<PasserPorte>();
        Composant<ContactsMains>();
        Composant<ACouvert>();
        Composant<PoseCouvert>();
        Composant<Nage>();
        Composant<PoseNage>();
        Composant<Apnee>();
        Composant<Mouille>();
        Composant<CorpsMeteo>();
        Composant<EffetsEau>();
        Composant<Ramasser>();
        Composant<SoignerBlesse>();
        Composant<DeboucherEgout>();
        Composant<Telephone>();
        Composant<CorpsVivant>();
        Composant<PanneauDeplacement>();
        Composant<PanneauBlessures>();
        Composant<PanneauTelephone>();
        Composant<Parapluie>();
        Composant<ParapluieDuJoueur>();
        Composant<SalutDuJoueur>();
        Composant<VitreEtVille>();
        Composant<PanneauRue>();

        if (animator == null) animator = GetComponentInChildren<Animator>();
        // Le joueur peut être renversé par les voitures (ragdoll) : ajouté automatiquement
        Composant<PlayerRagdoll>();
        Composant<CorpsTouchable>();
        // Le script déplace le personnage lui-même : les animations ne doivent jamais le faire bouger
        if (animator != null)
        {
            animator.applyRootMotion = false;
            if (!animator.TryGetComponent<RootMotionBlocker>(out _))
                animator.gameObject.AddComponent<RootMotionBlocker>();

            // Le modèle (enfant) doit rester collé à la capsule : on retient sa place pour la lui imposer
            if (animator.transform != transform && animator.transform.IsChildOf(transform))
            {
                modelTransform = animator.transform;
                modelLocalPosition = modelTransform.localPosition;
                modelLocalRotation = modelTransform.localRotation;
            }
        }
    }

    private T Composant<T>() where T : Component => TryGetComponent<T>(out var c) ? c : gameObject.AddComponent<T>();

    private void Start()
    {
        // Erreur fréquente : le script mis à la fois sur le Player et sur son modèle. Les deux déplacements
        // s'additionnent et le modèle part loin de la capsule (et de la caméra). On garde seulement celui du haut.
        if (GetComponentsInParent<ThirdPersonController>(true).Length > 1)
        {
            Debug.LogError($"ThirdPersonController : il y a aussi un ThirdPersonController sur un parent de « {name} ». " +
                           "Il ne doit y en avoir qu'un, sur l'objet Player. Celui-ci est désactivé : retire-le.", this);
            enabled = false;
            if (TryGetComponent<CharacterController>(out var extra)) extra.enabled = false;
            return;
        }

        if (cameraTransform == null)
        {
            // Priorité à la caméra 3e personne : c'est elle qui tourne autour du personnage
            var thirdPersonCamera = FindAnyObjectByType<ThirdPersonCamera>();
            if (thirdPersonCamera != null)
                cameraTransform = thirdPersonCamera.transform;
            else if (Camera.main != null)
                cameraTransform = Camera.main.transform;
        }

        var tpc = cameraTransform != null ? cameraTransform.GetComponent<ThirdPersonCamera>() : null;
        if (tpc == null || !tpc.isActiveAndEnabled)
            Debug.LogWarning("ThirdPersonController : la caméra utilisée n'a pas de ThirdPersonCamera actif. " +
                             "Les touches iront toujours dans la même direction. Ajoute ThirdPersonCamera sur la caméra " +
                             "(et désactive CarCamera) pour que Z avance là où regarde la caméra.", this);
    }

    private void OnEnable()
    {
        // Repart à l'arrêt (par exemple en sortant d'une voiture)
        Moteur.enabled = commandes.enabled = true;
    }

    private void OnDisable()
    {
        if (Moteur == null) return;
        Moteur.Arreter();
        Moteur.enabled = commandes.enabled = false;
    }

    private void Update() => UpdateAnimator(Time.deltaTime);

    // Après les animations : le modèle reste exactement à sa place sous la capsule
    private void LateUpdate()
    {
        if (modelTransform == null) return;
        modelTransform.SetLocalPositionAndRotation(modelLocalPosition, modelLocalRotation);
    }

    // Un passant : c'est lui qui décide s'il tombe (si on sprinte) ou s'il s'écarte
    private void OnControllerColliderHit(ControllerColliderHit hit)
    {
        var pedestrian = hit.collider.GetComponentInParent<PedestrianAI>();
        if (pedestrian == null) return;
        bool debout = pedestrian.CurrentState is not (PedestrianAI.State.Ragdoll or PedestrianAI.State.GettingUp or PedestrianAI.State.Dead);
        pedestrian.OnHitByPlayer(this);
        if (debout && TryGetComponent<Desequilibre>(out var equilibre)) equilibre.Percuter(pedestrian.GetComponentInChildren<Animator>()); // en pleine course, il manque de tomber lui aussi
    }

    private void UpdateAnimator(float dt)
    {
        // Seulement si le corps n'est pas animé par AnimationCorps (modèle sans squelette Humanoid)
        if (animator == null || animator.runtimeAnimatorController == null) return;

        if (knownAnimatorController != animator.runtimeAnimatorController)
        {
            knownAnimatorController = animator.runtimeAnimatorController;
            animatorParameters.Clear();
            foreach (var p in animator.parameters) animatorParameters.Add(p.nameHash);
        }

        if (animatorParameters.Contains(SpeedHash))
            animator.SetFloat(SpeedHash, CurrentSpeed, animatorSpeedDamping, dt);
        if (animatorParameters.Contains(SensMarcheHash))
        {
            // À reculons (arme levée), la marche est jouée à l'envers
            float sens = CurrentSpeed > 0.2f && Vector3.Angle(transform.forward, Moteur.Vitesse) > 100f ? -1f : 1f;
            animator.SetFloat(SensMarcheHash, sens * Mathf.Max(1f, CurrentSpeed / 5.5f));
        }
        if (animatorParameters.Contains(CrouchHash))
            animator.SetBool(CrouchHash, IsCrouching);
        if (animatorParameters.Contains(GroundedHash))
            animator.SetBool(GroundedHash, IsGrounded);
    }
}
