using UnityEngine;

/// <summary>
/// Les os du personnage, trouvés par le système Humanoid (jamais par leur nom), et les calculs d'IK communs.
/// Le personnage est en deux parties : la Logique (cet objet) et l'Apparence (l'enfant qui porte l'Animator).
/// </summary>
[DefaultExecutionOrder(-20)]
[DisallowMultipleComponent]
public class Squelette : MonoBehaviour
{
    [Tooltip("Mesures du modèle. Vide = mesurées toutes seules.")]
    [SerializeField] private ReglagesCorps reglages;

    public bool Valide { get; private set; }
    public Animator Animator { get; private set; }
    public ReglagesCorps Reglages { get; private set; }
    public Transform Bassin { get; private set; }
    public Transform Tete { get; private set; }
    public Transform Cou { get; private set; }
    /// <summary>Du bas du dos vers le haut.</summary>
    public Transform[] Colonne { get; private set; }

    /// <summary>Une jambe ou un bras : trois articulations, plus la pointe (orteils ou doigts).</summary>
    public class Membre
    {
        public Transform haut, milieu, bas, pointe;
        public float longueur;
        /// <summary>Rotation de l'os du bas (pied ou main) en pose en T, dans le repère du modèle.</summary>
        public Quaternion reposBas;
        /// <summary>Talon, dans le repère du pied (jambe seulement).</summary>
        public Vector3 talon;
        /// <summary>En pose en T, dans le repère du modèle : directions des deux os et axe du coude ou du genou.</summary>
        public Vector3 directionHaut, directionBas, charniere;
        public Quaternion reposHaut, reposMilieu;
    }

    /// <summary>0 = gauche, 1 = droite.</summary>
    public readonly Membre[] Jambes = new Membre[2], Bras = new Membre[2];
    /// <summary>Clavicules, 0 = gauche, 1 = droite (null si le modèle n'en a pas).</summary>
    public readonly Transform[] Epaules = new Transform[2];
    /// <summary>Doigts, 0 = gauche, 1 = droite.</summary>
    public readonly Doigts[] Doigts = new Doigts[2];
    private readonly System.Collections.Generic.Dictionary<Transform, Quaternion> repos = new System.Collections.Generic.Dictionary<Transform, Quaternion>();
    /// <summary>Rotation d'un os en pose en T, dans le repère du modèle.</summary>
    public Quaternion Repos(Transform os) => repos.TryGetValue(os, out var r) ? r : Quaternion.identity;

    /// <summary>Rotation de la tête et du bassin en pose en T, dans le repère du modèle.</summary>
    public Quaternion ReposTete { get; private set; }
    public Quaternion ReposBassin { get; private set; }

    private void Awake() => Preparer();

    /// <summary>À appeler après avoir changé de modèle (objet Apparence).</summary>
    public void Preparer()
    {
        Valide = false;
        Animator = GetComponentInChildren<Animator>();
        if (Animator == null || !Animator.isHuman || Animator.avatar == null || !Animator.avatar.isValid) return;
        // L'IK, la physique et les mains se servent des os même quand la caméra ne voit pas le personnage
        Animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        Transform Os(HumanBodyBones b) => Animator.GetBoneTransform(b);

        // La pose en T de l'avatar, sans dépendre de la pose du moment
        var garde = new (Transform t, Vector3 p, Quaternion r)[Animator.GetComponentsInChildren<Transform>(true).Length];
        int n = 0;
        foreach (var t in Animator.GetComponentsInChildren<Transform>(true)) garde[n++] = (t, t.localPosition, t.localRotation);
        foreach (var os in Animator.avatar.humanDescription.skeleton)
            foreach (var g in garde)
                if (g.t != Animator.transform && g.t.name == os.name) { g.t.localPosition = os.position; g.t.localRotation = os.rotation; break; }

        Bassin = Os(HumanBodyBones.Hips);
        Tete = Os(HumanBodyBones.Head);
        Cou = Os(HumanBodyBones.Neck);
        var colonne = new System.Collections.Generic.List<Transform>();
        foreach (var b in new[] { HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest }) if (Os(b) != null) colonne.Add(Os(b));
        Colonne = colonne.ToArray();
        Quaternion modele = Quaternion.Inverse(Animator.transform.rotation);
        ReposTete = modele * Tete.rotation;
        ReposBassin = modele * Bassin.rotation;
        for (int c = 0; c < 2; c++)
        {
            bool g = c == 0;
            Jambes[c] = Creer(Os(g ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg), Os(g ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg),
                              Os(g ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot), Os(g ? HumanBodyBones.LeftToes : HumanBodyBones.RightToes), modele);
            Bras[c] = Creer(Os(g ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm), Os(g ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm),
                            Os(g ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand), Os(g ? HumanBodyBones.LeftMiddleProximal : HumanBodyBones.RightMiddleProximal), modele);
            Preciser(Jambes[c], modele, Vector3.right);
            Preciser(Bras[c], modele, g ? Vector3.up : Vector3.down);
            Epaules[c] = Os(g ? HumanBodyBones.LeftShoulder : HumanBodyBones.RightShoulder);
            Doigts[c] = new Doigts(Animator, !g);
            // Talon : sous la cheville, 5 cm en arrière
            Vector3 cheville = Jambes[c].bas.position;
            float hauteur = Animator.transform.InverseTransformPoint(cheville).y;
            Jambes[c].talon = Jambes[c].bas.InverseTransformPoint(cheville - Animator.transform.forward * 0.05f - Animator.transform.up * hauteur);
        }
        repos.Clear();
        for (var b = HumanBodyBones.Hips; b < HumanBodyBones.LastBone; b++) if (Os(b) != null) repos[Os(b)] = modele * Os(b).rotation;
        var mesures = Animator.TryGetComponent<ApparencePersonnage>(out var ap) && ap.reglages != null ? ap.reglages : reglages;
        Reglages = mesures != null ? Instantiate(mesures) : ScriptableObject.CreateInstance<ReglagesCorps>();
        Reglages.Completer(Animator);
        foreach (var (t, p, r) in garde) { t.localPosition = p; t.localRotation = r; }
        Valide = true;
    }

    private static Membre Creer(Transform haut, Transform milieu, Transform bas, Transform pointe, Quaternion modele) => new Membre
    {
        haut = haut, milieu = milieu, bas = bas, pointe = pointe,
        longueur = Vector3.Distance(haut.position, milieu.position) + Vector3.Distance(milieu.position, bas.position),
        reposBas = modele * bas.rotation,
    };

    private static void Preciser(Membre m, Quaternion modele, Vector3 charniere)
    {
        m.directionHaut = modele * (m.milieu.position - m.haut.position).normalized;
        m.directionBas = modele * (m.bas.position - m.milieu.position).normalized;
        m.charniere = charniere;
        m.reposHaut = modele * m.haut.rotation;
        m.reposMilieu = modele * m.milieu.rotation;
    }


    /// <summary>Direction d'un membre (épaule-main, hanche-pied) et côté où il plie.</summary>
    public static (Vector3 ligne, Vector3 cote) Direction(Membre m)
    {
        Vector3 a = m.haut.position, ligne = (m.bas.position - a).normalized, cote = Vector3.ProjectOnPlane(m.milieu.position - a, ligne);
        return (ligne, cote.sqrMagnitude > 1e-6f ? cote.normalized : Vector3.ProjectOnPlane(Vector3.up, ligne).normalized);
    }

    /// <summary>
    /// Amène le bout du membre à « cible » en tordant le moins possible la pose actuelle. Le coude ou le genou passe en douceur
    /// de son côté de départ à son côté d'arrivée (part : de 0 à 1).
    /// </summary>
    public static void Amener(Membre m, Vector3 cible, (Vector3 ligne, Vector3 cote) depart, (Vector3 ligne, Vector3 cote) arrivee, float part)
    {
        Vector3 a = m.haut.position, b = m.milieu.position, c = m.bas.position;
        float ab = Vector3.Distance(a, b), bc = Vector3.Distance(b, c), d = Mathf.Clamp(Vector3.Distance(a, cible), Mathf.Abs(ab - bc) + 0.02f, (ab + bc) * 0.995f);
        Vector3 vers = (cible - a).normalized;
        Vector3 pli = Vector3.Slerp(Quaternion.FromToRotation(depart.ligne, vers) * depart.cote, Quaternion.FromToRotation(arrivee.ligne, vers) * arrivee.cote, part);
        Vector3 cote = Vector3.ProjectOnPlane(pli, vers).normalized;
        if (vers == Vector3.zero) return;
        if (cote == Vector3.zero) cote = Vector3.ProjectOnPlane(b - a, vers).normalized;
        float cos = Mathf.Clamp((ab * ab + d * d - bc * bc) / (2f * ab * d), -1f, 1f);
        Vector3 coude = a + vers * (ab * cos) + cote * (ab * Mathf.Sqrt(1f - cos * cos)), bout = a + vers * d;
        m.haut.rotation = Quaternion.FromToRotation(b - a, coude - a) * m.haut.rotation;
        m.milieu.rotation = Quaternion.FromToRotation(m.bas.position - m.milieu.position, bout - m.milieu.position) * m.milieu.rotation;
    }

    /// <summary>
    /// Comme DeuxOs, mais sans dépendre de la pose de l'animation : le coude ou le genou part exactement vers « pli » et les os ne se
    /// vrillent jamais. Renvoie la distance qui manque (0 = atteint).
    /// </summary>
    public static float DeuxOsDirect(Membre m, Vector3 cible, Vector3 pli, float extension = 0.99f)
    {
        Vector3 a = m.haut.position;
        float ab = Vector3.Distance(a, m.milieu.position), bc = Vector3.Distance(m.milieu.position, m.bas.position);
        Vector3 vers = cible - a;
        float voulu = vers.magnitude, d = Mathf.Clamp(voulu, Mathf.Abs(ab - bc) + 0.01f, (ab + bc) * extension);
        if (voulu < 0.0001f) return 0f;
        vers /= voulu;
        Vector3 cote = Vector3.ProjectOnPlane(pli, vers).normalized;
        if (cote == Vector3.zero) cote = Vector3.ProjectOnPlane(Vector3.up, vers).normalized;
        float cos = Mathf.Clamp((ab * ab + d * d - bc * bc) / (2f * ab * d), -1f, 1f);
        Vector3 b = a + vers * (ab * cos) + cote * (ab * Mathf.Sqrt(Mathf.Max(0f, 1f - cos * cos))), c = a + vers * d;
        Vector3 haut = (b - a).normalized, bas = (c - b).normalized, axe = Vector3.Cross(vers, -cote).normalized;
        m.haut.rotation = Quaternion.LookRotation(haut, axe) * Quaternion.Inverse(Quaternion.LookRotation(m.directionHaut, m.charniere)) * m.reposHaut;
        m.milieu.rotation = Quaternion.LookRotation(bas, axe) * Quaternion.Inverse(Quaternion.LookRotation(m.directionBas, m.charniere)) * m.reposMilieu;
        return Mathf.Max(0f, voulu - d);
    }

    /// <summary>
    /// Plie un membre pour que son extrémité atteigne la cible. Le coude ou le genou garde le plan de l'animation ;
    /// s'il est presque tendu, il part vers « pli ». Renvoie la distance qui manque (0 = atteint).
    /// </summary>
    public static float DeuxOs(Membre m, Vector3 cible, Vector3 pli, float extension = 0.995f)
    {
        Vector3 a = m.haut.position, b = m.milieu.position, c = m.bas.position;
        float ab = Vector3.Distance(a, b), bc = Vector3.Distance(b, c);
        Vector3 vers = cible - a;
        float voulu = vers.magnitude, d = Mathf.Clamp(voulu, Mathf.Abs(ab - bc) + 0.01f, (ab + bc) * extension);
        if (voulu < 0.0001f) return 0f;
        vers /= voulu;

        // Direction du genou, perpendiculaire à la ligne hanche-cheville
        Vector3 ligne = (c - a).normalized;
        Vector3 genou = Vector3.ProjectOnPlane(b - a, ligne);
        float franc = Mathf.InverseLerp(0.01f, 0.04f, genou.magnitude);
        Vector3 secours = Vector3.ProjectOnPlane(pli, ligne).normalized;
        genou = Vector3.Slerp(secours, genou.sqrMagnitude > 1e-8f ? genou.normalized : secours, franc);
        genou = Quaternion.FromToRotation(ligne, vers) * genou;
        genou = Vector3.ProjectOnPlane(genou, vers).normalized;

        float cos = Mathf.Clamp((ab * ab + d * d - bc * bc) / (2f * ab * d), -1f, 1f);
        Vector3 nouveauB = a + vers * (ab * cos) + genou * (ab * Mathf.Sqrt(Mathf.Max(0f, 1f - cos * cos)));
        m.haut.rotation = Quaternion.FromToRotation(b - a, nouveauB - a) * m.haut.rotation;
        m.milieu.rotation = Quaternion.FromToRotation(m.bas.position - m.milieu.position, a + vers * d - m.milieu.position) * m.milieu.rotation;
        return Mathf.Max(0f, voulu - d);
    }
}
