using UnityEngine;

/// <summary>
/// Pendant un raccord difficile (se relever après une chute), les mains, les pieds, les coudes et les genoux suivent leur place
/// avec un léger retard : jamais d'à-coup, et jamais sous le sol. À redemander à chaque image avec Suivre.
/// </summary>
[DefaultExecutionOrder(62)] // après l'IK des pieds et des mains
[RequireComponent(typeof(Squelette), typeof(MoteurDeplacement))]
[DisallowMultipleComponent]
public class AdoucirMembres : MonoBehaviour
{
    [Tooltip("Retard, en secondes. Plus grand = plus doux.")] [SerializeField] private float retard = 0.06f;
    [Tooltip("Hauteur minimale au-dessus du sol : poignet, cheville, coude, genou (m).")] [SerializeField] private float poignet = 0.03f, cheville = 0.075f, coude = 0.05f, genou = 0.09f;

    [Tooltip("Vitesse maximale à laquelle un coude ou un genou change de côté (degrés par seconde).")] [SerializeField] private float vitesseDuPli = 420f;

    [Tooltip("Accélération maximale d'une main ou d'un pied, en m/s².")] [SerializeField] private float acceleration = 130f;

    private struct Suivi { public Vector3 bout, vBout, cote; public float vCote, souple; }
    private readonly Suivi[] suivis = new Suivi[4]; // 0 et 1 = bras, 2 et 3 = jambes
    private Squelette corps;
    private MoteurDeplacement moteur;
    private float poids;
    private bool commence;

    private void Awake()
    {
        corps = GetComponent<Squelette>();
        moteur = GetComponent<MoteurDeplacement>();
    }

    /// <summary>À redemander à chaque image. poids : 1 = tout adouci, 0 = la pose telle quelle.</summary>
    public void Suivre(float force) => poids = Mathf.Clamp01(force);

    private void LateUpdate()
    {
        float w = poids, dt = Time.deltaTime;
        poids = 0f;
        if (w <= 0f || !corps.Valide || !corps.Animator.enabled || dt <= 0f) { commence = false; return; }
        for (int i = 0; i < 4; i++)
        {
            var m = i < 2 ? corps.Bras[i] : corps.Jambes[i - 2];
            Vector3 bout = AuDessus(m.bas.position, i < 2 ? poignet : cheville), pli = AuDessus(m.milieu.position, i < 2 ? coude : genou);
            ref var s = ref suivis[i];
            if (!commence) s = new Suivi { bout = m.bas.position, cote = Squelette.Direction(m).cote };
            Vector3 vAvant = s.vBout, boutAvant = s.bout;
            s.bout = Vector3.SmoothDamp(s.bout, bout, ref s.vBout, retard, float.PositiveInfinity, dt);
            if ((s.vBout - vAvant).magnitude > acceleration * dt && dt > 0f)
            {
                s.vBout = vAvant + Vector3.ClampMagnitude(s.vBout - vAvant, acceleration * dt);
                s.bout = boutAvant + s.vBout * dt;
            }

            Quaternion fin = m.bas.rotation;
            s.souple = Mathf.MoveTowards(s.souple, i < 2 ? w : 0f, dt / 0.3f); // les bras seulement, et pas d'un coup
            Squelette.DeuxOs(m, Souple(m, Vector3.Lerp(m.bas.position, s.bout, w), s.souple), Vector3.up);
            // Le coude ou le genou tourne autour du membre pour rejoindre sa place
            Vector3 a = m.haut.position, axe = (m.bas.position - a).normalized;
            Vector3 la = Vector3.ProjectOnPlane(m.milieu.position - a, axe), voulu = Vector3.ProjectOnPlane(pli - a, axe), avant = Vector3.ProjectOnPlane(s.cote, axe).normalized;
            if (avant == Vector3.zero) avant = la.normalized;
            // Membre presque tendu : le sens du coude ne veut plus rien dire, il garde le dernier
            float franc = Mathf.InverseLerp(0.02f, 0.1f, voulu.magnitude);
            // Il prend sa vitesse et freine en douceur : aucun à-coup du coude
            s.vCote = Mathf.MoveTowards(s.vCote, Mathf.Min(vitesseDuPli, Vector3.Angle(avant, voulu) * 14f) * franc, 3600f * dt);
            s.cote = Vector3.RotateTowards(avant, voulu.normalized, s.vCote * Mathf.Deg2Rad * dt, 0f);
            if (la.sqrMagnitude > 1e-6f)
            {
                Quaternion r = Quaternion.AngleAxis(Vector3.SignedAngle(la, s.cote, axe) * w, axe), milieu = r * m.milieu.rotation;
                m.haut.rotation = r * m.haut.rotation;
                m.milieu.rotation = milieu;
            }
            m.bas.rotation = fin;
            // En tournant, le pli ne s'enfonce jamais dans le sol : il fait le tour par le dessus
            Vector3 p = m.milieu.position, libre = AuDessus(p, 0.01f);
            if (libre.y > p.y + 0.001f)
            {
                // Le pli décrit un cercle autour du membre : on prend le point du cercle juste assez haut, du même côté
                Vector3 bas = m.bas.position, bras = Vector3.ProjectOnPlane(p - a, axe), haut = Vector3.ProjectOnPlane(Vector3.up, axe);
                float r = bras.magnitude, monte = haut.magnitude;
                if (r > 0.01f && monte > 0.05f)
                {
                    haut /= monte;
                    Vector3 cote = Vector3.Cross(axe, haut);
                    float c = Mathf.Clamp((libre.y - (p.y - bras.y)) / (r * monte), -1f, 1f), signe = Vector3.Dot(bras, cote) < 0f ? -1f : 1f;
                    Vector3 vers = haut * c + cote * (signe * Mathf.Sqrt(1f - c * c));
                    // À peine sous le sol : il remonte en douceur. Bien enfoncé : tout de suite.
                    float vite = 5f + 12f * Mathf.InverseLerp(0.005f, 0.03f, libre.y - p.y), angle = Mathf.Clamp(Vector3.SignedAngle(bras, vers, axe), -vite, vite);
                    Quaternion tour = Quaternion.AngleAxis(angle, axe), milieu = tour * m.milieu.rotation;
                    m.haut.rotation = tour * m.haut.rotation;
                    m.milieu.rotation = milieu;
                    m.bas.rotation = fin;
                    s.cote = tour * bras;
                }
            }
        }
        commence = true;
    }

    // Près de l'extension complète, un centimètre de main en plus fait bondir le coude : l'approche est freinée
    private static Vector3 Souple(Squelette.Membre m, Vector3 cible, float w)
    {
        Vector3 a = m.haut.position, v = cible - a;
        float d = v.magnitude, debut = m.longueur * 0.93f, reste = m.longueur * 0.065f;
        if (d <= debut) return cible;
        return Vector3.Lerp(cible, a + v / d * (debut + reste * (1f - Mathf.Exp(-(d - debut) / reste))), w);
    }

    private Vector3 AuDessus(Vector3 p, float marge)
    {
        if (moteur.Rayon(new Vector3(p.x, Mathf.Max(p.y, transform.position.y) + 0.45f, p.z), Vector3.down, 1.6f, out var sol) && sol.normal.y > 0.5f)
            p.y = Mathf.Max(p.y, sol.point.y + marge);
        return p;
    }
}
