using UnityEngine;

/// <summary>
/// Les animations de déplacement de côté ont été filmées en visant : les bras y sont levés. Sans arme levée (porte à tirer, couvert),
/// les bras retombent donc le long du corps et se balancent à l'opposé des pieds.
/// </summary>
[DefaultExecutionOrder(43)] // après l'animation du corps, avant les mains et l'arme
[RequireComponent(typeof(MoteurDeplacement), typeof(Squelette))]
[DisallowMultipleComponent]
public class BrasDetendus : MonoBehaviour
{
    [Tooltip("Place de la main sous l'épaule : vers l'extérieur, vers le bas (en part de la longueur du bras), vers l'avant.")]
    [SerializeField] private Vector3 main = new Vector3(0.09f, 0.95f, 0.07f);
    [Tooltip("Balancement, en part de l'écart du pied opposé.")] [SerializeField] private float balancement = 0.32f;
    [SerializeField] private float duree = 0.2f;

    public float Poids { get; private set; }

    private MoteurDeplacement moteur;
    private GestionnaireEtats etats;
    private Squelette corps;
    private PostureTir posture;

    private void Awake()
    {
        moteur = GetComponent<MoteurDeplacement>();
        etats = GetComponent<GestionnaireEtats>();
        corps = GetComponent<Squelette>();
    }

    private void Start() => posture = GetComponent<PostureTir>();

    private void LateUpdate()
    {
        bool actif = moteur.enabled && !moteur.Pilote && moteur.AuSol && !moteur.EstAccroupi && moteur.FaceVers != Vector3.zero && moteur.VitesseSol > 0.05f
                     && etats.HautLibre && (posture == null || posture.Niveau <= 0f) && corps.Valide && corps.Animator.enabled;
        Poids = Mathf.MoveTowards(Poids, actif ? 1f : 0f, Time.deltaTime / duree);
        if (Poids <= 0f || !corps.Valide || !corps.Animator.enabled) return;
        float w = Mathf.SmoothStep(0f, 1f, Poids);
        Vector3 vers = moteur.Vitesse.sqrMagnitude > 0.01f ? moteur.Vitesse.normalized : transform.forward;
        for (int c = 0; c < 2; c++)
        {
            var b = corps.Bras[c];
            Quaternion haut = b.haut.rotation, milieu = b.milieu.rotation, bas = b.bas.rotation;
            Vector3 dehors = transform.right * (c == 0 ? -1f : 1f);
            float pas = Mathf.Clamp(Vector3.Dot(corps.Jambes[1 - c].bas.position - corps.Bassin.position, vers), -0.4f, 0.4f) * balancement;
            Vector3 cible = b.haut.position + dehors * main.x + Vector3.down * (main.y * b.longueur) + transform.forward * main.z + vers * pas;
            Squelette.DeuxOsDirect(b, cible, -transform.forward + dehors * 0.35f, 0.965f);
            // La main reste dans l'axe de l'avant-bras, paume vers la cuisse
            Quaternion mainVoulue = b.milieu.rotation * Quaternion.Inverse(b.reposMilieu) * b.reposBas;
            Quaternion h = b.haut.rotation, m = b.milieu.rotation;
            b.haut.rotation = Quaternion.Slerp(haut, h, w);
            b.milieu.rotation = Quaternion.Slerp(milieu, m, w);
            b.bas.rotation = Quaternion.Slerp(bas, mainVoulue, w);
        }
    }
}
