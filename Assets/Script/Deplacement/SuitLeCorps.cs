using UnityEngine;

/// <summary>
/// Un accessoire accroché au corps (pan de veste, sac, chaîne) bouge avec un léger retard (docs/DEPLACEMENT.md, partie 13).
/// À poser sur l'objet, enfant d'un os. Il se balance autour de son point d'attache, sans jamais traverser l'angle maximal.
/// </summary>
[DefaultExecutionOrder(130)] // après tout le corps
[DisallowMultipleComponent]
public class SuitLeCorps : MonoBehaviour
{
    [Tooltip("Oscillations par seconde : un sac lourd 1,2, une chaîne 2,5.")] [SerializeField] private float frequence = 1.8f;
    [Tooltip("0 = se balance longtemps, 1 = s'arrête tout de suite.")] [Range(0f, 1f)] [SerializeField] private float frein = 0.28f;
    [Tooltip("Angle maximal, en degrés.")] [SerializeField] private float angleMaximum = 28f;
    [Tooltip("Longueur de l'objet sous son attache, en mètres.")] [SerializeField] private float longueur = 0.35f;

    /// <summary>Écart avec sa place de repos, en degrés.</summary>
    public float Angle { get; private set; }

    private Quaternion repos;
    private Vector3 bout, vitesse;
    private bool pret;

    private void Awake() => repos = transform.localRotation;
    private void OnEnable() => pret = false;

    private void LateUpdate()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        if (dt <= 0f || transform.parent == null) return;
        Quaternion r = transform.parent.rotation * repos;
        Vector3 attache = transform.position, place = attache + r * Vector3.down * longueur;
        if (!pret || Vector3.Distance(bout, place) > 1.5f) { (bout, vitesse, pret) = (place, Vector3.zero, true); }
        // Le bout de l'objet est tiré vers sa place par un ressort
        float w = frequence * Mathf.PI * 2f;
        int n = Mathf.CeilToInt(dt / 0.009f);
        for (int i = 0; i < n; i++)
        {
            float h = dt / n;
            vitesse += ((place - bout) * (w * w) - vitesse * (2f * frein * w)) * h;
            bout += vitesse * h;
        }
        Vector3 repose = r * Vector3.down, vers = (bout - attache).normalized;
        Angle = Vector3.Angle(repose, vers);
        if (Angle > angleMaximum) { vers = Vector3.RotateTowards(repose, vers, angleMaximum * Mathf.Deg2Rad, 0f); bout = attache + vers * longueur; vitesse *= 0.6f; Angle = angleMaximum; }
        transform.rotation = Quaternion.FromToRotation(repose, vers) * r;
    }
}
