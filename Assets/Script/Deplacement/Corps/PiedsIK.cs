using UnityEngine;

/// <summary>
/// Pose les pieds sur le vrai sol : marches, pentes, trottoirs. Un pied posé reste fixé au sol jusqu'à ce que l'animation le lève.
/// Le bassin descend pour que le pied le plus bas atteigne le sol, et ne dépasse jamais la longueur des jambes.
/// </summary>
[DefaultExecutionOrder(50)]
[RequireComponent(typeof(AnimationCorps))]
[DisallowMultipleComponent]
public class PiedsIK : MonoBehaviour
{
    [Tooltip("Coupe seulement le verrouillage des pieds posés.")] public bool verrouiller = true;

    public class Pied
    {
        /// <summary>Le pied est fixé au sol.</summary>
        public bool pose = true;
        /// <summary>Correction horizontale par rapport à l'animation.</summary>
        public Vector3 ecart;
        public float sol;
        public Vector3 normale = Vector3.up;
        /// <summary>Cheville voulue, dans le monde.</summary>
        public Vector3 cible;
        /// <summary>Le pied n'a pas pu atteindre sa place, en mètres.</summary>
        public float manque;
        internal Vector3 talon, pointe;
        internal bool parTalon, libere;
        internal float inclinaison, depuis;
        /// <summary>Où l'animation mettrait le milieu de ce pied, sans aucune correction.</summary>
        public Vector3 naturel;
        /// <summary>Un autre script pose ce pied à cette image (Rattrapage).</summary>
        public bool Impose => image == Time.frameCount;
        internal int image = -1;
        internal bool imposePose;
        internal Vector3 imposePoint, imposeNormale;
        internal float imposeLeve;
    }

    /// <summary>
    /// Place ce pied pour cette image : milieu de la semelle sur le sol, hauteur au-dessus de ce point. pose : il porte le corps.
    /// À redonner à chaque image. L'animation des jambes ne compte plus, seulement la longueur de la jambe.
    /// </summary>
    public void Imposer(int cote, Vector3 point, Vector3 normale, float leve, bool pose)
    {
        var p = Pieds[cote];
        (p.image, p.imposePoint, p.imposeNormale, p.imposeLeve, p.imposePose) = (Time.frameCount, point, normale, leve, pose);
    }

    /// <summary>0 = gauche, 1 = droite.</summary>
    public readonly Pied[] Pieds = { new Pied(), new Pied() };
    /// <summary>Décalage vertical du bassin, en mètres.</summary>
    public float Bassin { get; private set; }

    private MoteurDeplacement moteur;
    private Squelette corps;
    private AnimationCorps animationCorps;
    private Foulee foulee;
    private PrevisionPieds prevision;
    private PoidsIK poids;
    private GestionnaireEtats etats;
    private float yBassin, vitesseBassin, yRacine, vitesseMontee;
    private Vector3 positionAvant;
    private bool initialise;
    private float genoux; // 1 = debout à l'arrêt : les genoux restent au-dessus des pieds

    private void Awake()
    {
        moteur = GetComponent<MoteurDeplacement>();
        corps = GetComponent<Squelette>();
        animationCorps = GetComponent<AnimationCorps>();
        foulee = GetComponent<Foulee>();
        prevision = GetComponent<PrevisionPieds>();
        poids = GetComponent<PoidsIK>();
        etats = GetComponent<GestionnaireEtats>();
    }

    private void OnEnable() => initialise = false;

    /// <summary>Oublie tout (téléportation, sortie d'un geste).</summary>
    public void Remettre() => initialise = false;

    private void LateUpdate()
    {
        float dt = Time.deltaTime, w = poids.Actuel.pieds;
        if (!corps.Valide || !corps.Animator.enabled || !animationCorps.enabled) { initialise = false; return; }
        Vector3 racine = transform.position;
        if ((racine - positionAvant).sqrMagnitude > 1f) initialise = false;
        positionAvant = racine;
        if (!initialise)
        {
            initialise = true;
            yBassin = yRacine = racine.y;
            vitesseBassin = vitesseMontee = 0f;
            foreach (var p in Pieds) { p.pose = false; p.ecart = Vector3.zero; p.sol = racine.y; p.normale = Vector3.up; p.inclinaison = 0f; p.libere = false; }
        }
        // En l'air ou pendant un geste sans IK des pieds : on suit l'animation
        bool actif = moteur.AuSol && w > 0.001f;
        bool verrou = verrouiller && actif && w > 0.3f && (etats == null || etats.Corps == null || etats.Corps.VerrouillerLesPieds);

        for (int c = 0; c < 2; c++)
        {
            var p = Pieds[c];
            var j = corps.Jambes[c];
            Vector3 cheville = j.bas.position, deplacement = foulee != null ? foulee.Decalage(c, cheville) : Vector3.zero;
            cheville += deplacement;
            Vector3 talon = j.bas.TransformPoint(j.talon) + deplacement, pointe = j.pointe.position + deplacement;
            float contact = animationCorps.PoidsPied(c), reste = animationCorps.TempsAvantPose(c);
            p.naturel = Milieu(cheville, pointe);

            if (p.Impose)
            {
                p.pose = p.imposePose;
                p.libere = false;
                p.depuis = 0.1f;
                p.ecart = new Vector3(p.imposePoint.x - p.naturel.x, 0f, p.imposePoint.z - p.naturel.z);
                p.sol = p.imposePoint.y;
                p.normale = p.imposeNormale;
                p.inclinaison = 1f;
            }
            else if (!actif) { p.pose = false; p.ecart = Vector3.MoveTowards(p.ecart, Vector3.zero, dt); p.sol = Mathf.MoveTowards(p.sol + racine.y - yRacine, racine.y, 3f * dt); } // les pieds tombent avec le corps
            else if (contact > 0.5f)
            {
                if (!p.pose)
                {
                    p.pose = true;
                    p.libere = false;
                    p.depuis = 0f;
                }
                else if (verrou && !p.libere)
                {
                    // Le point qui touche le sol (talon, puis pointe) ne bouge plus : on annule son déplacement dans l'animation
                    Vector3 mouvement = p.parTalon ? talon - p.talon : pointe - p.pointe;
                    mouvement.y = 0f;
                    p.ecart -= mouvement;
                    if (p.ecart.magnitude > corps.Reglages.ecartVerrou) p.libere = true;
                }
                if (!verrou || p.libere)
                {
                    p.ecart = Vector3.MoveTowards(p.ecart, Vector3.zero, Mathf.Max(0.6f, moteur.VitesseSol * 0.5f) * dt);
                    if (p.ecart.magnitude < 0.01f) p.libere = false;
                }
                bool aplati = p.depuis >= 0.05f;
                p.depuis += dt;
                if (!aplati && p.depuis >= 0.05f && prevision != null) prevision.Vols[c].reel = Milieu(cheville, pointe) + p.ecart;
                Sonder(cheville + p.ecart, talon + p.ecart, pointe + p.ecart, racine.y, out float sol, out Vector3 normale);
                p.sol = Mathf.MoveTowards(p.sol, sol, 1.6f * dt + Mathf.Abs(sol - p.sol) * Mathf.Clamp01(14f * dt));
                p.normale = Vector3.Slerp(p.normale, normale, 1f - Mathf.Exp(-22f * dt));
                p.inclinaison = Mathf.MoveTowards(p.inclinaison, 1f, dt / 0.08f);
            }
            else
            {
                if (p.pose) { p.pose = false; prevision?.Decoller(c, Milieu(cheville, pointe) + p.ecart, p.sol, reste); }
                Vector3 but = Vector3.zero;
                bool prevu = false;
                if (prevision != null && animationCorps.PartEnMarche > 0.6f && reste > 0f)
                {
                    prevision.Prevoir(c, Arrivee(c, reste), reste);
                    var vol = prevision.Vols[c];
                    if (vol.valable)
                    {
                        prevu = true;
                        but = vol.deplacement;
                        float avance = Mathf.Clamp01(1f - reste / vol.duree);
                        p.sol = Mathf.MoveTowards(p.sol, prevision.Base(c, avance), 3.5f * dt);
                        // Le pied prend l'angle du sol dans le dernier tiers
                        float fin = Mathf.InverseLerp(0.66f, 1f, avance);
                        p.normale = Vector3.Slerp(p.normale, Vector3.Slerp(Vector3.up, vol.normale, fin), 1f - Mathf.Exp(-14f * dt));
                    }
                }
                if (!prevu)
                {
                    Sonder(cheville + p.ecart, talon + p.ecart, pointe + p.ecart, racine.y, out float sol, out Vector3 normale);
                    p.sol = Mathf.MoveTowards(p.sol, sol, 2f * dt);
                    p.normale = Vector3.Slerp(p.normale, normale, 1f - Mathf.Exp(-10f * dt));
                }
                // La correction s'efface pendant le vol : le pied arrive où l'animation l'attend
                p.ecart = Vector3.Lerp(p.ecart, but, Mathf.Clamp01(dt / Mathf.Max(dt, Mathf.Min(reste, 0.25f))));
            }
            p.talon = talon;
            p.pointe = pointe;
            float hTalon = talon.y - racine.y, hPointe = pointe.y - racine.y - 0.012f;
            p.parTalon = p.parTalon ? hTalon < hPointe + 0.008f : hTalon < hPointe - 0.008f;
            p.cible = cheville;
        }
        float plusBas = actif ? Mathf.Max(Appui() - racine.y, -corps.Reglages.descenteBassin) : 0f;

        // Le bassin suit le pied le plus bas, sans secousse dans les escaliers
        // En montée régulière, un lissage simple resterait en arrière : on ajoute l'avance correspondante
        float montee = dt > 0f ? Mathf.Clamp((racine.y - yRacine) / dt, -4f, 4f) : 0f;
        if (!moteur.AuSol) yBassin += racine.y - yRacine; // en l'air, le bassin monte et descend avec le corps
        yRacine = racine.y;
        vitesseMontee = Mathf.Lerp(vitesseMontee, moteur.AuSol ? montee : 0f, 1f - Mathf.Exp(-6f * dt));
        float voulu = racine.y + plusBas * w + vitesseMontee * corps.Reglages.lissageBassin;
        if (!moteur.AuSol || Mathf.Abs(yBassin - racine.y) > 0.6f) { yBassin = Mathf.Abs(yBassin - racine.y) > 0.6f ? racine.y : Mathf.MoveTowards(yBassin, racine.y, 2.5f * dt); vitesseBassin = 0f; }
        else yBassin = Mathf.SmoothDamp(yBassin, voulu, ref vitesseBassin, corps.Reglages.lissageBassin, float.PositiveInfinity, Mathf.Max(dt, 0.0001f));
        Bassin = yBassin - racine.y;

        // Une jambe trop courte pour atteindre son pied fait descendre le bassin de ce qui manque
        float extension = corps.Reglages.extensionMaximum, enPlus = 0f;
        for (int c = 0; c < 2; c++)
        {
            var p = Pieds[c];
            var j = corps.Jambes[c];
            p.cible += p.ecart + Vector3.up * Mathf.Lerp(Bassin, p.sol - racine.y, w);
            if (p.Impose)
            {
                // Semelle à plat sur ce point, quelle que soit l'animation
                Quaternion pente = Quaternion.FromToRotation(Vector3.up, p.imposeNormale) * transform.rotation * corps.Repos(j.bas);
                Vector3 semelle = Vector3.Lerp(Vector3.zero, Quaternion.Inverse(j.bas.rotation) * (j.pointe.position - j.bas.position), 0.4f);
                float cheville = -(pente * semelle).y - (pente * (Quaternion.Inverse(j.bas.rotation) * (j.pointe.position - j.bas.position))).y * 0.6f;
                p.cible = p.imposePoint - Vector3.ProjectOnPlane(pente * semelle, Vector3.up) + Vector3.up * (cheville + 0.012f + p.imposeLeve);
            }
            if (!actif) continue;
            // Jamais sous le sol : si l'animation y enfonce la semelle, on la remonte
            if (!p.Impose) p.cible.y += Mathf.Clamp(racine.y - Mathf.Min(p.talon.y, p.pointe.y - 0.012f), 0f, 0.2f) * w;
            Vector3 hanche = j.haut.position + Vector3.up * Bassin;
            float plat = new Vector2(p.cible.x - hanche.x, p.cible.z - hanche.z).magnitude, maximum = j.longueur * extension;
            float hauteur = Mathf.Sqrt(Mathf.Max(0.01f, maximum * maximum - plat * plat));
            float contact = p.pose ? 1f : Mathf.Clamp01(animationCorps.PoidsPied(c) * 2f);
            enPlus = Mathf.Max(enPlus, (hanche.y - p.cible.y - hauteur) * contact * (verrou ? 1f : w));
        }
        Bassin -= Mathf.Min(enPlus, 0.2f);
        bool tranquille = actif && moteur.Allure == Allure.Immobile && !moteur.EstAccroupi && animationCorps.PartEnMarche <= 0f && animationCorps.GesteEnCours == null && (etats == null || etats.Corps == null);
        genoux = Mathf.MoveTowards(genoux, tranquille ? 1f : 0f, dt / 0.25f);
        if (actif) Bassin -= animationCorps.Amorti;
        corps.Bassin.position += Vector3.up * Bassin;

        for (int c = 0; c < 2; c++)
        {
            var p = Pieds[c];
            var j = corps.Jambes[c];
            Quaternion rotation = j.bas.rotation;
            if (genoux > 0f) GenouAuDessusDuPied(j, genoux);
            p.manque = Squelette.DeuxOs(j, p.cible, transform.forward + transform.up * 0.2f);
            if (p.Impose) rotation = transform.rotation * corps.Repos(j.bas);
            // Semelle parallèle au sol
            Quaternion pente = Quaternion.FromToRotation(Vector3.up, p.normale);
            pente.ToAngleAxis(out float angle, out Vector3 axe);
            if (angle > 0.1f && !float.IsInfinity(axe.x)) rotation = Quaternion.AngleAxis(Mathf.Min(angle, corps.Reglages.inclinaisonPied) * w, axe) * rotation;
            j.bas.rotation = rotation;
        }
    }

    // Debout à l'arrêt, la jambe est presque tendue : dans l'animation, le sens du pli ne veut plus rien dire et le genou part d'un côté à l'autre.
    // On le ramène dans le sens de la pointe du pied, en tournant la jambe sur elle-même.
    private static void GenouAuDessusDuPied(Squelette.Membre j, float part)
    {
        Vector3 a = j.haut.position, axe = (j.bas.position - a).normalized, pli = Vector3.ProjectOnPlane(j.milieu.position - a, axe), voulu = Vector3.ProjectOnPlane(j.pointe.position - j.bas.position, axe);
        if (pli.sqrMagnitude < 1e-8f || voulu.sqrMagnitude < 1e-6f) return;
        Quaternion tour = Quaternion.AngleAxis(Vector3.SignedAngle(pli, voulu, axe) * part, axe), bas = j.bas.rotation;
        j.haut.rotation = tour * j.haut.rotation;
        j.bas.rotation = bas;
    }

    // Hauteur du sol qui porte le corps : le pied posé le plus bas. Le pied levé ne compte pas,
    // mais le bassin commence à monter ou descendre vers lui avant qu'il se pose.
    private float Appui()
    {
        float bas = float.PositiveInfinity;
        for (int c = 0; c < 2; c++) if (Pieds[c].pose) bas = Mathf.Min(bas, Pieds[c].sol);
        int prochain = animationCorps.TempsAvantPose(0) < animationCorps.TempsAvantPose(1) ? 0 : 1;
        if (Pieds[0].pose || Pieds[1].pose) prochain = Pieds[0].pose ? 1 : 0;
        if (Pieds[0].pose && Pieds[1].pose) return bas;
        var vol = prevision != null ? prevision.Vols[prochain] : null;
        if (vol == null || !vol.valable || animationCorps.PartEnMarche < 0.5f) return float.IsInfinity(bas) ? Mathf.Min(Pieds[0].sol, Pieds[1].sol) : bas;
        if (float.IsInfinity(bas)) return vol.solArrivee; // en suspension, pendant une course
        float avance = Mathf.Clamp01(1f - animationCorps.TempsAvantPose(prochain) / vol.duree);
        float part = vol.solArrivee < bas ? Mathf.SmoothStep(0f, 0.8f, Mathf.InverseLerp(0.35f, 1f, avance)) : 0.3f * Mathf.InverseLerp(0.6f, 1f, avance);
        return Mathf.Lerp(bas, vol.solArrivee, part);
    }

    // Où ce pied se poserait sans correction : hanche + vitesse × temps + place du pied à la pose
    private Vector3 Arrivee(int cote, float reste)
    {
        var place = animationCorps.PlaceALaPose(cote);
        Vector3 sens = moteur.Vitesse.sqrMagnitude > 0.01f ? transform.InverseTransformDirection(moteur.Vitesse.normalized) : Vector3.forward;
        float longueur = foulee != null ? foulee.Longueur(cote) : 1f;
        Vector3 local = place.milieu + sens * (Vector3.Dot(place.cheville - place.hanche, sens) * (longueur - 1f));
        local.y = 0f;
        return transform.position + moteur.DeplacementDans(reste) + transform.TransformDirection(local);
    }

    private static Vector3 Milieu(Vector3 cheville, Vector3 pointe) => Vector3.Lerp(cheville, pointe, 0.4f);

    // Sol sous la cheville. Entre deux marches, c'est la plus haute qui porte le pied ; sur une pente, le pied s'incline.
    private void Sonder(Vector3 cheville, Vector3 talon, Vector3 pointe, float yRacine, out float sol, out Vector3 normale)
    {
        bool a = Rayon(talon, yRacine, out var hTalon), b = Rayon(pointe, yRacine, out var hPointe);
        if (!a && !b) { sol = yRacine; normale = Vector3.up; return; }
        if (!a || !b) { var h = a ? hTalon : hPointe; sol = h.point.y; normale = h.normal; return; }
        Vector3 pied = hPointe.point - hTalon.point;
        float plat = Mathf.Max(0.05f, new Vector2(pied.x, pied.z).magnitude);
        bool pente = Vector3.Angle(hTalon.normal, hPointe.normal) < 12f && Mathf.Abs(pied.y - PenteAttendue(hTalon.normal, pied)) < 0.03f;
        if (!pente)
        {
            var haut = hTalon.point.y > hPointe.point.y ? hTalon : hPointe;
            sol = haut.point.y;
            normale = haut.normal;
            return;
        }
        float t = Mathf.Clamp(Vector2.Dot(new Vector2(cheville.x - hTalon.point.x, cheville.z - hTalon.point.z), new Vector2(pied.x, pied.z)) / (plat * plat), -0.5f, 1.5f);
        sol = Mathf.LerpUnclamped(hTalon.point.y, hPointe.point.y, t);
        normale = Vector3.Slerp(hTalon.normal, hPointe.normal, 0.5f);
    }

    private static float PenteAttendue(Vector3 normale, Vector3 pied) => normale.y > 0.2f ? -(normale.x * pied.x + normale.z * pied.z) / normale.y : 0f;

    private bool Rayon(Vector3 p, float yRacine, out RaycastHit h) =>
        moteur.Rayon(new Vector3(p.x, yRacine + 0.5f, p.z), Vector3.down, 1.1f, out h) && h.normal.y > 0.5f;
}
