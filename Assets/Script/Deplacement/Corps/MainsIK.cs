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
        /// <summary>Base des doigts à l'image affichée.</summary>
        public Vector3 Bout { get; internal set; }
        internal Vector3 normale = Vector3.up, doigts = Vector3.forward;
        internal float voulu, duree = 0.12f;
        internal bool demandee, auSol, fixee, appui, appuyee;
        internal float debut, fin;
        // Main posée sur le corps lui-même : l'os suivi, et la place dans le repère du personnage debout
        internal Transform os;
        internal Vector3 milieuAvant, pointOs, normaleOs, doigtsOs, dePoint, deNormale, deDoigts;
        internal float passage = 1f;
        internal float[] pliure; // pose des doigts, ou null pour garder celle de l'animation
        internal Vector3 coude;  // où va le coude, dans le repère du personnage. Zéro = derrière et un peu dehors
        /// <summary>Place du coude à l'image affichée.</summary>
        public Vector3 Coude { get; internal set; }
    }

    private MoteurDeplacement moteur;
    private Squelette corps;

    private void Awake()
    {
        moteur = GetComponent<MoteurDeplacement>();
        corps = GetComponent<Squelette>();
    }

    /// <summary>À redemander à chaque image. duree : temps pour aller de 0 à 1, à l'aller comme au retour. pliure : pose des doigts (voir Doigts). coude : où il va, dans le repère du personnage ; zéro = derrière.</summary>
    public void Poser(int cote, Vector3 point, Vector3 normale, Vector3 doigts, float poids = 1f, float duree = 0.12f, float[] pliure = null, Vector3 coude = default)
    {
        var m = Mains[cote];
        m.pliure = pliure;
        (m.Point, m.normale, m.doigts, m.voulu, m.duree, m.demandee, m.auSol, m.os, m.coude) = (point, normale, doigts, poids, duree, true, false, null, coude);
    }

    /// <summary>Place directement le poignet : repere = avant vers les doigts, haut vers le pouce. Pour tenir un objet dont la prise est connue.</summary>
    public void PoserLePoignet(int cote, Vector3 poignet, Quaternion repere, float poids = 1f, float duree = 0.12f, float[] pliure = null, Vector3 coude = default)
    {
        Vector3 doigts = repere * Vector3.forward, n = Vector3.Cross(repere * Vector3.up, doigts) * (cote == 0 ? -1f : 1f);
        Poser(cote, poignet + doigts * paume - n * epaisseur, n, doigts, poids, duree, pliure, coude);
    }

    /// <summary>
    /// La main se pose sur le corps lui-même (blessure, gorge, front) et suit l'os. À redemander à chaque image.
    /// decalage, normale et doigts : dans le repère du personnage debout (x droite, y haut, z devant).
    /// coude : où il va, pour passer devant le torse au lieu de le traverser. Zéro = derrière, comme un bras le long du corps.
    /// </summary>
    public void PoserSurLeCorps(int cote, Transform os, Vector3 decalage, Vector3 normale, Vector3 doigts, float poids = 1f, float duree = 0.3f, Vector3 coude = default)
    {
        var m = Mains[cote];
        m.coude = coude;
        if (m.os != os) (m.passage, m.dePoint, m.deNormale, m.deDoigts) = (m.Poids > 0.01f ? 0f : 1f, m.Point, m.normale, m.doigts);
        (m.os, m.pointOs, m.normaleOs, m.doigtsOs, m.voulu, m.duree, m.demandee, m.auSol) = (os, decalage, normale, doigts, poids, duree, true, false);
    }

    /// <summary>Dès que l'animation amène une main au ras du sol, elle y reste posée jusqu'à ce que l'animation la relève. À redemander à chaque image.</summary>
    public void AppuyerAuSol()
    {
        foreach (var m in Mains) m.appui = true;
    }

    /// <summary>Dans « delai » secondes, la main reste fixée au vrai sol à l'endroit où l'animation l'amène, pendant « maintien » secondes.</summary>
    public void FixerAuSol(int cote, float delai, float maintien, float duree = 0.06f)
    {
        var m = Mains[cote];
        (m.auSol, m.fixee, m.debut, m.fin, m.duree) = (true, false, Time.time + delai, Time.time + delai + maintien, duree);
    }

    private readonly float[] reservee = new float[2];
    /// <summary>Cette main sert à quelque chose qui dure (blessure, poche, téléphone) : les petits contacts avec le décor la laissent. À redemander à chaque image.</summary>
    public void Reserver(int cote) => reservee[cote] = Time.time + 0.1f;
    public bool EstReservee(int cote) => Time.time < reservee[cote];

    public void ToutLacher()
    {
        foreach (var m in Mains) m.auSol = m.demandee = m.appui = m.appuyee = false;
    }

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (!corps.Valide || !corps.Animator.enabled) { foreach (var m in Mains) { m.Poids = 0f; m.auSol = m.demandee = false; } return; }
        for (int c = 0; c < 2; c++) Corriger(c, dt);
    }

    private void Corriger(int c, float dt)
    {
        var m = Mains[c];
        var bras = corps.Bras[c];
        if (m.auSol) SuivreLeSol(m, bras);
        if (m.appui && !m.demandee) Appuyer(m, bras); else m.appuyee = false;
        m.appui = false;
        m.passage = Mathf.MoveTowards(m.passage, 1f, dt / Mathf.Max(0.01f, m.duree));
        m.Poids = Mathf.MoveTowards(m.Poids, m.demandee ? m.voulu : 0f, dt / Mathf.Max(0.01f, m.duree));
        m.demandee = false;
        if (m.Poids <= 0.0001f) { m.Manque = 0f; m.os = null; m.pliure = null; m.Coude = bras.milieu.position; return; }
        if (m.os != null)
        {
            Quaternion r = m.os.rotation * Quaternion.Inverse(corps.Repos(m.os));
            // Déjà posée ailleurs (au sol) : elle y va en douceur
            float g = Mathf.SmoothStep(0f, 1f, m.passage);
            (m.Point, m.normale, m.doigts) = (Vector3.Lerp(m.dePoint, m.os.position + r * m.pointOs, g), Vector3.Slerp(m.deNormale, r * m.normaleOs, g), Vector3.Slerp(m.deDoigts, r * m.doigtsOs, g));
        }

        Vector3 n = m.normale, doigts = Vector3.ProjectOnPlane(m.doigts, n).normalized;
        if (doigts == Vector3.zero) doigts = Vector3.ProjectOnPlane(transform.forward, n).normalized;
        // Repère de la main : z = doigts, y = pouce. La paume regarde la surface.
        Quaternion voulue = Quaternion.LookRotation(doigts, Vector3.Cross(doigts, c == 0 ? -n : n)) * Quaternion.Inverse(Repere(c, bras));
        Vector3 poignet = m.Point - doigts * paume + n * epaisseur;
        float w = Mathf.SmoothStep(0f, 1f, m.Poids);
        Quaternion rotation = Quaternion.Slerp(bras.bas.rotation, voulue, w);
        m.Manque = Squelette.DeuxOs(bras, Vector3.Lerp(bras.bas.position, poignet, w), -transform.forward + transform.right * (c == 0 ? -0.6f : 0.6f));
        if (m.coude != Vector3.zero)
        {
            // Le bras tourne autour de la ligne épaule-poignet : la main ne bouge pas
            Vector3 ligne = (bras.bas.position - bras.haut.position).normalized;
            Vector3 la = Vector3.ProjectOnPlane(bras.milieu.position - bras.haut.position, ligne), voulu = Vector3.ProjectOnPlane(transform.TransformDirection(m.coude), ligne);
            if (la.sqrMagnitude > 0.0004f && voulu.sqrMagnitude > 0.01f) bras.haut.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(la, voulu, ligne) * w, ligne) * bras.haut.rotation;
        }
        m.Coude = bras.milieu.position;
        bras.bas.rotation = rotation;
        m.Bout = bras.pointe.position;
        if (m.pliure != null) corps.Doigts[c].Plier(m.pliure, w);
    }

    /// <summary>Oublie ce qui vient d'être demandé à cette main : elle repart dans l'animation.</summary>
    public void Relacher(int cote) => Mains[cote].demandee = false;

    /// <summary>Où est vraiment le milieu de la paume, d'après les os affichés à cet instant (mesures et essais).</summary>
    public Vector3 PaumeReelle(int cote)
    {
        var bras = corps.Bras[cote];
        Quaternion q = bras.bas.rotation * Repere(cote, bras);
        Vector3 doigts = q * Vector3.forward, n = Vector3.Cross(q * Vector3.up, doigts) * (cote == 0 ? -1f : 1f);
        return bras.bas.position + doigts * paume - n * epaisseur;
    }

    /// <summary>Où ira le poignet pour poser la paume à la place demandée.</summary>
    public Vector3 PoignetVoulu(int cote)
    {
        var m = Mains[cote];
        Vector3 doigts = Vector3.ProjectOnPlane(m.doigts, m.normale).normalized;
        return m.Point - doigts * paume + m.normale * epaisseur;
    }

    private void Appuyer(Main m, Squelette.Membre bras)
    {
        Vector3 milieu = Vector3.Lerp(bras.bas.position, bras.pointe.position, 0.8f);
        if (!moteur.Rayon(new Vector3(milieu.x, Mathf.Max(milieu.y, transform.position.y) + 0.5f, milieu.z), Vector3.down, 1.6f, out var sol) || sol.normal.y < 0.5f) { m.appuyee = false; return; }
        float h = milieu.y - sol.point.y, dt = Mathf.Max(Time.deltaTime, 0.0001f);
        // Elle ne se pose qu'une fois arrivée : pas quand elle frôle le sol en passant
        bool arrivee = Vector3.ProjectOnPlane(milieu - m.milieuAvant, Vector3.up).magnitude / dt < 1.2f;
        m.milieuAvant = milieu;
        // 16 cm : l'acteur n'a pas la même longueur de bras. Pas de nouvelle place tant que l'ancienne n'est pas quittée.
        if (!m.appuyee && h < 0.16f && arrivee && m.Poids < 0.02f)
        {
            m.appuyee = true;
            (m.Point, m.normale, m.doigts, m.os) = (sol.point, sol.normal, bras.pointe.position - bras.bas.position, null);
        }
        else if (m.appuyee && (h > 0.24f || m.Manque > 0.04f || Vector3.ProjectOnPlane(milieu - m.Point, Vector3.up).magnitude > 0.22f)) m.appuyee = false;
        // Elle quitte le sol plus doucement qu'elle n'y arrive : le bras repart sans à-coup
        if (m.appuyee) (m.voulu, m.duree, m.demandee) = (1f, 0.15f, true); else m.duree = 0.3f;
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
