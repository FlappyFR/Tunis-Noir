using UnityEngine;

/// <summary>
/// Pendant une conversation, il cale son allure sur l'autre personne, entre 0,9 et 1,6 m/s (docs/DEPLACEMENT.md, partie 13).
/// Une conversation appelle Suivre au début et Arreter à la fin. Le joueur garde la direction, et le sprint le libère.
/// </summary>
[RequireComponent(typeof(MoteurDeplacement))]
[DisallowMultipleComponent]
public class MarcherAvec : MonoBehaviour
{
    [SerializeField] private Vector2 vitesses = new Vector2(0.9f, 1.6f);
    [Tooltip("Plus loin que cela, ils ne marchent plus ensemble.")] [SerializeField] private float distanceMaximum = 4f;

    public Transform Compagnon { get; private set; }
    /// <summary>Vitesse de l'autre, lissée, en m/s.</summary>
    public float VitesseDeLAutre { get; private set; }

    private MoteurDeplacement moteur;
    private Regard regard;
    private Vector3 avant;
    private float prochainRegard;

    private void Awake()
    {
        moteur = GetComponent<MoteurDeplacement>();
        regard = GetComponent<Regard>();
    }

    private void OnDisable() => Arreter();

    public void Suivre(Transform autre)
    {
        Compagnon = autre;
        if (autre != null) avant = autre.position;
        VitesseDeLAutre = 0f;
    }

    public void Arreter() { Compagnon = null; moteur.VitesseDeMarche = 0f; }

    private void Update()
    {
        if (Compagnon == null) { moteur.VitesseDeMarche = 0f; return; }
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        Vector3 p = Compagnon.position, pas = Vector3.ProjectOnPlane(p - avant, Vector3.up);
        avant = p;
        VitesseDeLAutre = Mathf.Lerp(VitesseDeLAutre, pas.magnitude / dt, 1f - Mathf.Exp(-4f * dt));
        Vector3 ecart = Vector3.ProjectOnPlane(p - transform.position, Vector3.up);
        if (ecart.magnitude > distanceMaximum || VitesseDeLAutre < 0.3f) { moteur.VitesseDeMarche = 0f; return; }
        // Un peu plus vite s'il est derrière, un peu moins vite s'il est devant
        float retard = Vector3.Dot(ecart, moteur.VitesseSol > 0.2f ? moteur.Vitesse.normalized : transform.forward);
        moteur.VitesseDeMarche = Mathf.Clamp(VitesseDeLAutre + Mathf.Clamp(retard * 0.6f, -0.5f, 0.5f), vitesses.x, vitesses.y);
        // De temps en temps, il tourne la tête vers l'autre
        if (regard == null || Time.time < prochainRegard) return;
        prochainRegard = Time.time + Random.Range(3f, 6f);
        regard.Attirer(2, p + Vector3.up * 1.6f, Random.Range(0.9f, 1.6f));
    }
}
