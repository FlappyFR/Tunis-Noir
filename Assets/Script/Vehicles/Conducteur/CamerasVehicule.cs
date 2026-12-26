using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Vues ajoutées à la caméra de voiture existante (CarCamera) : proche ou éloignée (V, Select à la manette), passage en douceur entre
/// « à pied » et « en voiture », secousse après un choc.
/// La vue de test, depuis le siège passager, sert à vérifier les mains et les pieds : seul le panneau F3 l'allume, jamais le joueur.
/// </summary>
[DefaultExecutionOrder(200)] // après CarCamera et ThirdPersonCamera
[RequireComponent(typeof(CarCamera))]
[DisallowMultipleComponent]
public class CamerasVehicule : MonoBehaviour
{
    [Header("Vue éloignée")]
    [SerializeField] private float recul = 2.6f;
    [SerializeField] private float angle = 6f;

    [Header("Passage à pied ↔ en voiture")]
    [SerializeField] private float duree = 0.9f;

    [Header("Secousse")]
    [SerializeField] private float amplitude = 0.9f;

    /// <summary>Vue depuis le siège passager (éditeur et versions de test seulement).</summary>
    public static bool VueDeTest { get; set; }
    /// <summary>Option du joueur : la caméra tremble après un choc.</summary>
    public static bool Secousses { get; set; } = true;
    /// <summary>Vue éloignée choisie. Gardée pour la voiture suivante.</summary>
    public static bool Eloignee { get; set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Remettre() { VueDeTest = Eloignee = false; Secousses = true; }

    /// <summary>1 = la caméra est arrivée, 0 = elle vient de changer de mode.</summary>
    public float Passage { get; private set; } = 1f;

    private CarCamera voiture;
    private Camera cam;
    private InputAction changer;
    private float presAvant, part, secousse, fovAvant;
    private bool enVoiture, connue;
    private Vector3 positionAvant;
    private Quaternion rotationAvant;
    private Vector3 dernierePosition;
    private Quaternion derniereRotation;
    private float dernierFov;
    private Transform ancre, ancreAvant;

    private void Awake()
    {
        voiture = GetComponent<CarCamera>();
        cam = GetComponent<Camera>();
        presAvant = cam.nearClipPlane;
        changer = new InputAction("ChangerDeVue", InputActionType.Button);
        changer.AddBinding("<Keyboard>/v");
        changer.AddBinding("<Gamepad>/select");
    }

    private void OnEnable() => changer.Enable();
    private void OnDisable() => changer.Disable();
    private void OnDestroy() => changer.Dispose();

    /// <summary>Un choc de cette force, en m/s.</summary>
    public void Secouer(float force) { if (Secousses) secousse = Mathf.Max(secousse, Mathf.Clamp01(force / 14f)); }

    private void Update()
    {
        if (voiture.isActiveAndEnabled && changer.WasPressedThisFrame()) Eloignee = !Eloignee;
        part = Mathf.MoveTowards(part, Eloignee ? 1f : 0f, Time.deltaTime / 0.45f);
        float p = Mathf.SmoothStep(0f, 1f, part);
        voiture.DistanceEnPlus = recul * p;
        voiture.AngleEnPlus = angle * p;
    }

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        bool dedans = voiture.enabled && voiture.Car != null;
        ancre = dedans ? voiture.Car.transform : ancre;
        Transition(dedans, dt);
        Secousse(dt);

        bool test = VueDeTest && dedans && (Application.isEditor || Debug.isDebugBuild);
        cam.nearClipPlane = test ? 0.03f : presAvant;
        if (!test) return;
        Transform v = voiture.Car.transform;
        transform.position = v.TransformPoint(new Vector3(0.55f, 1.12f, -0.18f));
        transform.rotation = Quaternion.LookRotation(v.TransformPoint(new Vector3(-0.35f, 0.72f, 0.22f)) - transform.position, v.up);
        cam.fieldOfView = 75f;
    }

    // Quand l'une des deux caméras remplace l'autre, l'image glisse de l'ancienne vue à la nouvelle, sans coupure
    private void Transition(bool dedans, float dt)
    {
        if (connue && dedans != enVoiture && ancre != null && Vector3.Distance(dernierePosition, transform.position) < 15f)
        {
            Passage = 0f;
            ancreAvant = ancre;
            (positionAvant, rotationAvant, fovAvant) = (ancre.InverseTransformPoint(dernierePosition), Quaternion.Inverse(ancre.rotation) * derniereRotation, dernierFov);
        }
        enVoiture = dedans;
        connue = true;
        if (Passage < 1f && ancreAvant != null)
        {
            Passage = Mathf.Min(1f, Passage + dt / duree);
            float t = Passage * Passage * Passage * (Passage * (Passage * 6f - 15f) + 10f);
            Vector3 depart = ancreAvant.TransformPoint(positionAvant), arrivee = transform.position;
            // En arc autour de la voiture : la caméra ne passe jamais à travers elle
            Vector3 centre = ancreAvant.position + Vector3.up * 1.2f, a = depart - centre, b = arrivee - centre;
            transform.position = centre + Vector3.Slerp(a.normalized, b.normalized, t) * Mathf.Lerp(a.magnitude, b.magnitude, t);
            transform.rotation = Quaternion.Slerp(ancreAvant.rotation * rotationAvant, transform.rotation, t);
            cam.fieldOfView = Mathf.Lerp(fovAvant, cam.fieldOfView, t);
        }
        (dernierePosition, derniereRotation, dernierFov) = (transform.position, transform.rotation, cam.fieldOfView);
    }

    private void Secousse(float dt)
    {
        if (secousse <= 0.001f) return;
        float t = Time.time * 23f, f = secousse * secousse * amplitude;
        transform.rotation *= Quaternion.Euler((Mathf.PerlinNoise(t, 1f) - 0.5f) * 5f * f, (Mathf.PerlinNoise(2f, t) - 0.5f) * 4f * f, (Mathf.PerlinNoise(t, 5f) - 0.5f) * 5f * f);
        secousse = Mathf.MoveTowards(secousse, 0f, dt / 0.55f);
    }
}
