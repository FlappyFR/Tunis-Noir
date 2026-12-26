using UnityEngine;

/// <summary>À l'arrêt au bord d'un vide, il écarte un peu les bras, plie les genoux et regarde en bas (docs/DEPLACEMENT.md, partie 13).</summary>
[DefaultExecutionOrder(46)] // après l'animation, avant les mains
[RequireComponent(typeof(MoteurDeplacement), typeof(Squelette), typeof(Regard))]
[DisallowMultipleComponent]
public class Equilibre : MonoBehaviour
{
    [Tooltip("Distance entre ses pieds et le vide, en mètres.")] [SerializeField] private float distance = 0.2f;
    [Tooltip("Profondeur à partir de laquelle il a peur, en mètres.")] [SerializeField] private float vide = 1.2f;
    [Tooltip("Écart des mains, vers l'extérieur puis sous l'épaule, en part de la longueur du bras.")] [SerializeField] private Vector2 ecart = new Vector2(0.62f, 0.62f);

    /// <summary>Bras écartés, de 0 à 1.</summary>
    public float Poids { get; private set; }
    /// <summary>Direction du vide, ou zéro.</summary>
    public Vector3 Vide { get; private set; }

    private MoteurDeplacement moteur;
    private GestionnaireEtats etats;
    private Squelette corps;
    private Regard regard;
    private AnimationCorps animations;
    private InventaireArmes inventaire;
    private float prochain, prochainRegard;

    private void Awake()
    {
        moteur = GetComponent<MoteurDeplacement>();
        etats = GetComponent<GestionnaireEtats>();
        corps = GetComponent<Squelette>();
        regard = GetComponent<Regard>();
        animations = GetComponent<AnimationCorps>();
    }

    private void Start() => inventaire = GetComponent<InventaireArmes>();

    private void Update()
    {
        bool arrete = moteur.enabled && !moteur.Pilote && moteur.AuSol && moteur.VitesseSol < 0.05f && !moteur.EstAccroupi && etats.Corps == null;
        if (!arrete) { Vide = Vector3.zero; return; }
        if (Time.time >= prochain) { prochain = Time.time + 0.2f; Chercher(); }
        if (Vide == Vector3.zero || Time.time < prochainRegard) return;
        prochainRegard = Time.time + Random.Range(5f, 8f);
        regard.Attirer(3, transform.position + Vide * 0.75f + Vector3.down * 1.5f, 1.8f);
    }

    private void Chercher()
    {
        Vide = Vector3.zero;
        for (int i = 0; i < 8; i++)
        {
            Vector3 d = Quaternion.Euler(0f, i * 45f, 0f) * transform.forward;
            Vector3 p = transform.position + d * (distance + 0.05f) + Vector3.up * 0.3f;
            // Rien sous ce point ni un peu plus loin : ce n'est pas une simple rainure
            if (moteur.Rayon(p, Vector3.down, vide + 0.3f, out _) || moteur.Rayon(p + d * 0.3f, Vector3.down, vide + 0.3f, out _)) continue;
            Vector3 surface = Vector3.up * 0.3f + transform.position;
            if (moteur.Rayon(surface, d, distance + 0.35f, out _)) continue; // un mur ou une rambarde le protège
            Vide += d;
        }
        if (Vide != Vector3.zero) Vide = Vide.sqrMagnitude > 0.01f ? Vide.normalized : transform.forward;
    }

    private void LateUpdate()
    {
        bool libre = Vide != Vector3.zero && etats.HautLibre && corps.Valide && corps.Animator.enabled && animations.GesteEnCours == null && (inventaire == null || inventaire.CaseEnMain == 0);
        Poids = Mathf.MoveTowards(Poids, libre ? 1f : 0f, Time.deltaTime / (libre ? 0.55f : 0.35f));
        if (Poids <= 0f || !corps.Valide || !corps.Animator.enabled) return;
        float w = Mathf.SmoothStep(0f, 1f, Poids), t = Time.time;
        for (int c = 0; c < 2; c++)
        {
            var b = corps.Bras[c];
            Quaternion haut = b.haut.rotation, milieu = b.milieu.rotation, bas = b.bas.rotation;
            Vector3 dehors = transform.right * (c == 0 ? -1f : 1f);
            // De petites corrections, différentes à gauche et à droite
            float vague = Mathf.Sin(t * 2.1f + c * 1.9f) * 0.035f + Mathf.Sin(t * 3.3f + c * 0.7f) * 0.02f;
            Vector3 cible = b.haut.position + dehors * (ecart.x * b.longueur) + Vector3.down * ((ecart.y + vague) * b.longueur) + transform.forward * (0.1f + vague);
            Squelette.DeuxOsDirect(b, cible, -transform.forward - Vector3.up * 0.6f, 0.97f);
            Quaternion main = b.milieu.rotation * Quaternion.Inverse(b.reposMilieu) * b.reposBas;
            b.haut.rotation = Quaternion.Slerp(haut, b.haut.rotation, w);
            b.milieu.rotation = Quaternion.Slerp(milieu, b.milieu.rotation, w);
            b.bas.rotation = Quaternion.Slerp(bas, main, w);
        }
    }
}
