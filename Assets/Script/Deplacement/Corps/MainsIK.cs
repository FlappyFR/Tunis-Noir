using UnityEngine;

/// <summary>
/// Pose les mains sur le décor : sol, muret, porte... Un geste demande une place pour la paume à chaque image (Poser),
/// ou fixe la main au sol là où l'animation l'amène (FixerAuSol). Le poids monte et descend toujours en douceur.
/// </summary>
[DefaultExecutionOrder(60)] // après les pieds et le regard, avant l'arme
[RequireComponent(typeof(Squelette))]
[DisallowMultipleComponent]
public class MainsIK : MonoBehaviour
{
    [Tooltip("Longueur du poignet au milieu de la paume, en mètres.")] [SerializeField] private float paume = 0.08f;
    [Tooltip("Hauteur du poignet au-dessus de la surface quand la main est à plat.")] [SerializeField] private float epaisseur = 0.035f;

    /// <summary>0 = gauche, 1 = droite.</summary>
    public readonly Main[] Mains = { new Main(), new Main() };

    public class Main
    {
        /// <summary>Force réelle de la correction, de 0 à 1.</summary>
        public float Poids { get; internal set; }
        /// <summary>Distance entre la paume et sa place, en mètres (bras trop court).</summary>
        public float Manque { get; internal set; }
        /// <summary>Point de la surface où la paume doit être.</summary>
        public Vector3 Point { get; internal set; }
        internal Vector3 normale = Vector3.up, doigts = Vector3.forward;
        internal float voulu, duree = 0.12f;
        internal bool demandee, auSol, fixee;
        internal float debut, fin;
    }

    private MoteurDeplacement moteur;
    private Squelette corps;

    private void Awake()
    {
        moteur = GetComponent<MoteurDeplacement>();
        corps = GetComponent<Squelette>();
    }

    /// <summary>À redemander à chaque image. duree : temps pour aller de 0 à 1, à l'aller comme au retour.</summary>
    public void Poser(int cote, Vector3 point, Vector3 normale, Vector3 doigts, float poids = 1f, float duree = 0.12f)
    {
        var m = Mains[cote];
        (m.Point, m.normale, m.doigts, m.voulu, m.duree, m.demandee, m.auSol) = (point, normale, doigts, poids, duree, true, false);
    }

    /// <summary>Dans « delai » secondes, la main reste fixée au vrai sol à l'endroit où l'animation l'amène, pendant « maintien » secondes.</summary>
    public void FixerAuSol(int cote, float delai, float maintien, float duree = 0.06f)
    {
        var m = Mains[cote];
        (m.auSol, m.fixee, m.debut, m.fin, m.duree) = (true, false, Time.time + delai, Time.time + delai + maintien, duree);
    }

    public void ToutLacher()
    {
        foreach (var m in Mains) m.auSol = m.demandee = false;
    }

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (!corps.Valide || !corps.Animator.enabled) { foreach (var m in Mains) { m.Poids = 0f; m.auSol = m.demandee = false; } return; }
        for (int c = 0; c < 2; c++)
        {
            var m = Mains[c];
            var bras = corps.Bras[c];
            if (m.auSol) SuivreLeSol(m, bras);
            m.Poids = Mathf.MoveTowards(m.Poids, m.demandee ? m.voulu : 0f, dt / Mathf.Max(0.01f, m.duree));
            m.demandee = false;
            if (m.Poids <= 0.0001f) { m.Manque = 0f; continue; }

            Vector3 n = m.normale, doigts = Vector3.ProjectOnPlane(m.doigts, n).normalized;
            if (doigts == Vector3.zero) doigts = Vector3.ProjectOnPlane(transform.forward, n).normalized;
            // Repère de la main : z = doigts, y = pouce. La paume regarde la surface.
            Quaternion voulue = Quaternion.LookRotation(doigts, Vector3.Cross(doigts, c == 0 ? -n : n)) * Quaternion.Inverse(Repere(c, bras));
            Vector3 poignet = m.Point - doigts * paume + n * epaisseur;
            float w = Mathf.SmoothStep(0f, 1f, m.Poids);
            Quaternion rotation = Quaternion.Slerp(bras.bas.rotation, voulue, w);
            m.Manque = Squelette.DeuxOs(bras, Vector3.Lerp(bras.bas.position, poignet, w), -transform.forward + transform.right * (c == 0 ? -0.6f : 0.6f));
            bras.bas.rotation = rotation;
        }
    }

    private void SuivreLeSol(Main m, Squelette.Membre bras)
    {
        if (Time.time < m.debut) return;
        if (Time.time > m.fin) { m.auSol = false; return; }
        if (!m.fixee)
        {
            Vector3 milieu = Vector3.Lerp(bras.bas.position, bras.pointe.position, 0.8f);
            if (!moteur.Rayon(new Vector3(milieu.x, Mathf.Max(milieu.y, transform.position.y) + 0.5f, milieu.z), Vector3.down, 1.6f, out var sol) || sol.normal.y < 0.5f) { m.auSol = false; return; }
            m.Point = sol.point;
            m.normale = sol.normal;
            // Trop loin pour le bras : la main se pose plus près de l'épaule
            Vector3 epaule = bras.haut.position, ecart = Vector3.ProjectOnPlane(m.Point - epaule, Vector3.up);
            float h = epaule.y - m.Point.y - epaisseur, portee = bras.longueur * 0.97f;
            float maximum = Mathf.Sqrt(Mathf.Max(0.01f, portee * portee - h * h));
            if (ecart.magnitude > maximum && moteur.Rayon(epaule + ecart.normalized * maximum, Vector3.down, 1.8f, out var pres) && pres.normal.y > 0.5f)
            {
                m.Point = pres.point;
                m.normale = pres.normal;
            }
            m.doigts = transform.forward + transform.right * (bras == corps.Bras[0] ? 0.25f : -0.25f);
            m.fixee = true;
        }
        m.voulu = 1f;
        m.demandee = true;
    }

    // Repère « doigts, pouce » dans l'os de la main, d'après la pose en T (paumes vers le bas, pouces devant)
    private static Quaternion Repere(int cote, Squelette.Membre bras) =>
        Quaternion.Inverse(bras.reposBas) * Quaternion.LookRotation(cote == 0 ? Vector3.left : Vector3.right, Vector3.forward);
}
