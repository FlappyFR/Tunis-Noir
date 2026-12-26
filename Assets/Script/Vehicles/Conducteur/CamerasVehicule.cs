using UnityEngine;

/// <summary>
/// Vues ajoutées à la caméra de voiture existante (CarCamera, qui n'est pas modifiée).
/// La vue de test, depuis le siège passager, sert à vérifier les mains et les pieds : seul le panneau F3 l'allume, jamais le joueur.
/// </summary>
[DefaultExecutionOrder(200)] // après CarCamera
[RequireComponent(typeof(CarCamera))]
[DisallowMultipleComponent]
public class CamerasVehicule : MonoBehaviour
{
    /// <summary>Vue depuis le siège passager (éditeur et versions de test seulement).</summary>
    public static bool VueDeTest { get; set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Remettre() => VueDeTest = false;

    private CarCamera voiture;
    private Camera cam;
    private float presAvant;

    private void Awake()
    {
        voiture = GetComponent<CarCamera>();
        cam = GetComponent<Camera>();
        presAvant = cam.nearClipPlane;
    }

    private void LateUpdate()
    {
        bool test = VueDeTest && voiture.enabled && voiture.Car != null && (Application.isEditor || Debug.isDebugBuild);
        cam.nearClipPlane = test ? 0.03f : presAvant;
        if (!test) return;
        Transform v = voiture.Car.transform;
        transform.position = v.TransformPoint(new Vector3(0.55f, 1.12f, -0.18f));
        transform.rotation = Quaternion.LookRotation(v.TransformPoint(new Vector3(-0.35f, 0.72f, 0.22f)) - transform.position, v.up);
        cam.fieldOfView = 75f;
    }
}
