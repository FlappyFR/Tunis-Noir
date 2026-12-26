using UnityEngine;

/// <summary>
/// Un calque ajouté à la marche (docs/ZONES_DU_CORPS.md, partie 7) : il quitte vite la jambe malade, le bassin descend de 3 cm sur l'autre
/// et le buste passe au-dessus de la jambe qui a mal. Se combine avec viser, parler ou ouvrir une porte.
/// </summary>
[DefaultExecutionOrder(46)] // après l'animation et la foulée, avant PiedsIK
[RequireComponent(typeof(AnimationCorps), typeof(Squelette), typeof(MoteurDeplacement))]
[DisallowMultipleComponent]
public class Boiterie : MonoBehaviour
{
    [Tooltip("Descente du bassin quand il s'appuie sur la bonne jambe, en mètres.")] [SerializeField] private float descente = 0.03f;
    [Tooltip("Inclinaison du buste au-dessus de la jambe malade, en degrés.")] [SerializeField] private float inclinaison = 6f;
    [Tooltip("Il traîne la jambe : part de la hauteur du pas que le pied malade perd.")] [Range(0f, 1f)] [SerializeField] private float trainee = 0.65f;

    /// <summary>Jambe malade : 0 gauche, 1 droite, -1 aucune.</summary>
    public int Jambe { get; private set; } = -1;
    /// <summary>Force voulue, de 0 à 1, et force du moment.</summary>
    public float Force { get; private set; }
    public float Actuelle { get; private set; }

    private AnimationCorps corps;
    private Squelette squelette;
    private MoteurDeplacement moteur;
    private float appuiMalade, appuiBon;

    private void Awake()
    {
        corps = GetComponent<AnimationCorps>();
        squelette = GetComponent<Squelette>();
        moteur = GetComponent<MoteurDeplacement>();
    }

    /// <summary>Boite de cette jambe. force 0 = plus rien.</summary>
    public void Regler(int jambe, float force)
    {
        if (jambe >= 0) Jambe = jambe;
        Force = jambe < 0 ? 0f : Mathf.Clamp01(force);
    }

    private void OnDisable() { corps.Boite = 0f; }

    private void Update()
    {
        Actuelle = Mathf.MoveTowards(Actuelle, moteur.EstAccroupi || moteur.Pilote ? 0f : Force, Time.deltaTime / 0.4f);
        corps.JambeMalade = Jambe;
        corps.Boite = Actuelle;
        // Le corps avance par à-coups, comme les pieds : ils ne glissent pas
        float f = corps.FacteurDuPas - 1f;
        if (Mathf.Abs(f) > 0.01f && moteur.enabled && !moteur.Pilote && moteur.AuSol && Time.deltaTime > 0f) moteur.Pousser(moteur.Vitesse * (f * Time.deltaTime));
    }

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (Actuelle < 0.002f || Jambe < 0 || !squelette.Valide || !squelette.Animator.enabled || dt <= 0f) return;
        float a = corps.PoidsPied(Jambe), b = corps.PoidsPied(1 - Jambe);
        appuiMalade = Mathf.Lerp(appuiMalade, a * (1f - 0.55f * b), 1f - Mathf.Exp(-14f * dt));
        appuiBon = Mathf.Lerp(appuiBon, b * (1f - 0.55f * a), 1f - Mathf.Exp(-14f * dt));
        float w = Actuelle * corps.PartEnMarche;
        if (w < 0.002f) return;
        float s = Jambe == 0 ? -1f : 1f, sol = transform.position.y;
        Vector3 cote = transform.right * s;
        var j0 = squelette.Jambes[0];
        var j1 = squelette.Jambes[1];
        Vector3 p0 = j0.bas.position, p1 = j1.bas.position, g0 = j0.milieu.position - j0.haut.position, g1 = j1.milieu.position - j1.haut.position;
        Quaternion q0 = j0.bas.rotation, q1 = j1.bas.rotation;

        squelette.Bassin.position += Vector3.down * (descente * appuiBon * w) + cote * (0.014f * appuiMalade * w);
        float angle = -inclinaison * appuiMalade * w * s;
        squelette.Bassin.rotation = Quaternion.AngleAxis(angle * 0.4f, transform.forward) * squelette.Bassin.rotation;
        foreach (var os in squelette.Colonne)
            os.rotation = Quaternion.AngleAxis(angle * 0.85f / squelette.Colonne.Length, transform.forward) * Quaternion.AngleAxis(4f * w * (0.5f + appuiMalade) / squelette.Colonne.Length, transform.right) * os.rotation;

        // Il traîne la jambe : le pied malade se lève à peine
        ref Vector3 pied = ref (Jambe == 0 ? ref p0 : ref p1);
        float cheville = Mathf.Max(0.05f, (Jambe == 0 ? j0 : j1).talon.magnitude * 0.6f), haut = pied.y - sol - cheville;
        if (haut > 0f) pied.y -= haut * trainee * w * (1f - a);
        Squelette.DeuxOs(j0, p0, g0);
        Squelette.DeuxOs(j1, p1, g1);
        (j0.bas.rotation, j1.bas.rotation) = (q0, q1);
    }
}
