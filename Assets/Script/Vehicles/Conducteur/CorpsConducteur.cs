using UnityEngine;

/// <summary>Où et comment une main tient quelque chose, dans le repère de la voiture.</summary>
public struct Prise
{
    /// <summary>Le poignet.</summary>
    public Vector3 poignet;
    /// <summary>Repère de la main : avant = doigts, haut = pouce.</summary>
    public Quaternion rotation;
    /// <summary>Flexion des doigts (voir Doigts).</summary>
    public float[] doigts;

    /// <summary>
    /// point : ce que la main touche. paume : direction que la paume regarde. doigts : direction des doigts.
    /// profondeur : distance entre le poignet et ce point du côté de la paume ; avance : le long de la main.
    /// </summary>
    public static Prise Sur(int cote, Vector3 point, Vector3 paume, Vector3 doigts, float profondeur, float avance, float[] pose, float versLePouce = 0f)
    {
        paume.Normalize();
        doigts = Vector3.ProjectOnPlane(doigts, paume).normalized;
        Vector3 pouce = cote == 0 ? Vector3.Cross(doigts, paume) : Vector3.Cross(paume, doigts);
        return new Prise { poignet = point - paume * profondeur - doigts * avance - pouce * versLePouce, rotation = Quaternion.LookRotation(doigts, pouce), doigts = pose };
    }
}

/// <summary>
/// Le corps assis dans une voiture : bassin sur le siège, dos contre le dossier, pieds sur les pédales, mains où on le lui demande.
/// Tout est calculé à partir de la pose en T et des vraies pièces de la voiture : marche avec tout personnage Humanoid et toute FicheVehicule.
/// Pendant ce temps l'Animator est coupé : ce script écrit tous les os. MainsVolant, PiedsPedales et RegardConducteur décident,
/// lui exécute. N'a aucun effet sur la conduite.
/// </summary>
[DefaultExecutionOrder(70)] // après MainsVolant, PiedsPedales et RegardConducteur
[RequireComponent(typeof(Squelette))]
[DisallowMultipleComponent]
public class CorpsConducteur : MonoBehaviour
{
    [Header("Posture, en degrés par rapport au dossier")]
    [SerializeField] private float bassinIncline = 5f;
    [Tooltip("Du bas vers le haut du dos : le haut est plus droit, les épaules quittent un peu le dossier.")]
    [SerializeField] private float basDuDos = 1f, hautDuDos = -6f, cou = -13f;
    [Tooltip("Écart entre le haut de la tête et le plafond, au minimum.")] [SerializeField] private float gardeAuPlafond = 0.04f;
    [Header("Réglage du siège")]
    [Tooltip("Longueur utile idéale, en part du membre tendu : 0,87 = coude à 120°.")] [SerializeField] private float brasIdeal = 0.87f;
    [SerializeField] private float jambeIdeale = 0.85f;
    [Tooltip("Quand une main vise trop loin, le dos décolle du siège et le buste tourne : au plus de tant de degrés.")] [SerializeField] private Vector2 allongeMaximum = new Vector2(38f, 32f);

    /// <summary>Une main : où elle est, où elle va. Elle ne saute jamais d'une cible à l'autre.</summary>
    public class Main
    {
        public readonly int Cote;
        /// <summary>Pose actuelle, dans le repère de la voiture.</summary>
        public Prise Actuelle;
        /// <summary>Ce que la main vise (n'importe quel objet qui identifie la cible).</summary>
        public object Cible { get; private set; }
        /// <summary>0 = vient de partir, 1 = arrivée.</summary>
        public float Avancement { get; private set; } = 1f;
        public bool Posee => Avancement >= 1f;
        /// <summary>Distance entre le poignet voulu et le vrai, en mètres (bras trop court).</summary>
        public float Manque { get; internal set; }

        private Prise depart;
        private Prise voulue;
        private readonly float[] doigtsDepart = new float[16], doigts = new float[16];
        private float duree = 0.2f, ecart;
        private Vector3 detour;
        private int image = -1;

        internal Main(int cote) { Cote = cote; Actuelle.doigts = doigts; Actuelle.rotation = Quaternion.identity; }

        /// <summary>
        /// À appeler à chaque image. Une nouvelle cible déclenche un trajet : lent au départ et à l'arrivée, rapide au milieu,
        /// en passant à « ecart » mètres dans la direction « detour ».
        /// </summary>
        public void Viser(object cible, in Prise prise, float dureeDuTrajet, Vector3 detour = default, float ecart = 0f)
        {
            if (!Equals(cible, Cible))
            {
                Cible = cible;
                depart = Actuelle;
                System.Array.Copy(doigts, doigtsDepart, 16);
                Avancement = 0f;
                duree = Mathf.Max(0.02f, dureeDuTrajet);
                (this.detour, this.ecart) = (detour, ecart);
            }
            voulue = prise;
            image = Time.frameCount;
        }

        /// <summary>Se place tout de suite, sans trajet.</summary>
        public void Placer(object cible, in Prise prise)
        {
            Cible = cible; voulue = prise; Avancement = 1f; image = Time.frameCount;
        }

        internal void Avancer(float dt)
        {
            if (voulue.doigts == null) return;
            Avancement = Mathf.Min(1f, Avancement + dt / duree);
            float t = Avancement, s = t * t * t * (t * (t * 6f - 15f) + 10f);
            // Les doigts s'ouvrent au départ et se referment à la fin
            float ferme = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 1f, t)), ouvre = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.4f, t));
            if (t >= 1f) { Actuelle.poignet = voulue.poignet; Actuelle.rotation = voulue.rotation; }
            else
            {
                Actuelle.poignet = Vector3.Lerp(depart.poignet, voulue.poignet, s) + detour * (ecart * Mathf.Sin(t * Mathf.PI));
                Actuelle.rotation = Quaternion.Slerp(depart.rotation, voulue.rotation, s);
            }
            for (int i = 0; i < 16; i++) doigts[i] = t >= 1f ? voulue.doigts[i] : Mathf.Lerp(Mathf.Lerp(doigtsDepart[i], Mathf.Min(doigtsDepart[i], Doigts.Ouverts[i] * 1.6f), ouvre), voulue.doigts[i], ferme);
            Actuelle.doigts = doigts;
        }
    }

    /// <summary>Un pied : talon et direction de la semelle, dans le repère de la voiture.</summary>
    public class Pied
    {
        public Vector3 Talon, Direction = Vector3.forward;
        public object Cible { get; private set; }
        public float Avancement { get; private set; } = 1f;
        public bool Pose => Avancement >= 1f;
        /// <summary>Distance entre la semelle et la pédale, en mètres.</summary>
        public float Manque { get; internal set; }
        private Vector3 talonDepart, directionDepart, talonVoulu, directionVoulue;
        private float duree = 0.12f;

        public void Viser(object cible, Vector3 talon, Vector3 direction, float dureeDuTrajet)
        {
            if (!Equals(cible, Cible)) { Cible = cible; (talonDepart, directionDepart) = (Talon, Direction); Avancement = 0f; duree = Mathf.Max(0.02f, dureeDuTrajet); }
            (talonVoulu, directionVoulue) = (talon, direction.normalized);
        }

        public void Placer(object cible, Vector3 talon, Vector3 direction)
        {
            Cible = cible; Avancement = 1f;
            Talon = talonVoulu = talon; Direction = directionVoulue = direction.normalized;
        }

        internal void Avancer(float dt)
        {
            Avancement = Mathf.Min(1f, Avancement + dt / duree);
            float s = Mathf.SmoothStep(0f, 1f, Avancement);
            Talon = Vector3.Lerp(talonDepart, talonVoulu, s);
            Direction = Vector3.Slerp(directionDepart, directionVoulue, s);
            // La pointe se lève un peu en passant d'une pédale à l'autre
            Direction = (Direction + Vector3.up * (0.25f * Mathf.Sin(Avancement * Mathf.PI))).normalized;
        }
    }

    /// <summary>0 = gauche, 1 = droite.</summary>
    public readonly Main[] Mains = { new Main(0), new Main(1) };
    public readonly Pied[] Pieds = { new Pied(), new Pied() };

    public Habitacle Voiture { get; private set; }
    public bool Assis => Voiture != null;
    public bool Conduit { get; private set; }
    public Squelette Corps { get; private set; }
    /// <summary>Réglage du siège choisi pour ce corps, en mètres vers l'avant.</summary>
    public float Siege { get; private set; }
    /// <summary>Inclinaison du dossier choisie pour ce corps, en degrés depuis la verticale.</summary>
    public float Dossier { get; private set; }

    // --- Mouvements ajoutés par les autres scripts, dans le repère de la voiture ---
    /// <summary>Rotation du buste en plus de la posture, en degrés : x vers l'avant, y vers la droite, z penché à droite.</summary>
    public Vector3 Buste => BusteVolant + BustePoids + BusteRegard + BusteGeste + new Vector3(allonge.x, allonge.y, 0f);
    /// <summary>Part due au volant tourné, aux accélérations, au geste en cours.</summary>
    public Vector3 BusteVolant { get; set; }
    public Vector3 BustePoids { get; set; }
    public Vector3 BusteRegard { get; set; }
    public Vector3 BusteGeste { get; set; }
    /// <summary>La nuque plie : degrés vers l'avant, en plus du regard.</summary>
    public float Hochement { get; set; }
    /// <summary>Direction de chaque coude, dans le repère de la voiture. Zéro = naturelle (vers le bas et l'extérieur).</summary>
    public readonly Vector3[] Coudes = new Vector3[2];
    /// <summary>Le bassin quitte un peu l'assise (bosse), en mètres.</summary>
    public float Bassin { get; set; }
    /// <summary>Direction du regard, en degrés : x vers la droite, y vers le haut.</summary>
    public Vector2 Regard { get; set; }
    /// <summary>Avancée de chaque épaule, en degrés.</summary>
    public Vector2 Epaules { get; set; }
    /// <summary>Tête : inclinaison en plus, en degrés.</summary>
    public float TetePenchee { get; set; }

    private float respiration;
    private readonly Vector3[] coudeActuel = new Vector3[2];
    private Vector2 allonge, elanAllonge;

    private void Awake() => Corps = GetComponent<Squelette>();

    /// <summary>Assoit ce corps tout de suite. Faux si la voiture n'a pas de fiche ou si le modèle n'est pas Humanoid.</summary>
    public bool Asseoir(Habitacle voiture, bool conducteur)
    {
        if (voiture == null || voiture.Fiche == null || !Corps.Valide || !voiture.AContact(conducteur ? ContactVehicule.AssiseConducteur : ContactVehicule.AssisePassager)) return false;
        Voiture = voiture;
        Conduit = conducteur;
        Corps.Animator.enabled = false;
        BusteVolant = BustePoids = BusteRegard = BusteGeste = Coudes[0] = Coudes[1] = Vector3.zero;
        coudeActuel[0] = coudeActuel[1] = Vector3.zero;
        allonge = elanAllonge = Vector2.zero;
        Regard = Epaules = Vector2.zero;
        Bassin = TetePenchee = Hochement = 0f;
        ReglerLeSiege();
        return true;
    }

    /// <summary>Rend le corps à ses animations.</summary>
    public void Lever()
    {
        if (!Assis) return;
        Voiture = null;
        Corps.Animator.enabled = true;
    }

    /// <summary>Du repère de la voiture à celui du monde.</summary>
    public Vector3 Monde(Vector3 p) => Voiture.transform.TransformPoint(p);
    public Vector3 Local(Vector3 p) => Voiture.transform.InverseTransformPoint(p);

    // ------------------------------------------------------------------
    // Siège
    // ------------------------------------------------------------------

    // Le siège avance ou recule pour que les genoux et les coudes restent pliés, et le dossier se couche si la tête touche le plafond
    private void ReglerLeSiege()
    {
        var f = Voiture.Fiche;
        var siege = Conduit ? PieceVehicule.SiegeConducteur : PieceVehicule.SiegePassager;
        var dossier = Conduit ? PieceVehicule.DossierConducteur : PieceVehicule.DossierPassager;
        float baisse = 0f;
        void Regler(float avance, float incline)
        {
            (Siege, Dossier) = (avance, incline);
            Voiture.Glisser(siege, avance, -baisse);
            Voiture.Tourner(dossier, incline - f.dossier);
            Poser(0f);
        }
        Regler(0f, f.dossier);
        float plafond = Local(Voiture.Point(Conduit ? ContactVehicule.AssiseConducteur : ContactVehicule.AssisePassager)).y + f.hauteurSousPlafond - gardeAuPlafond;
        float tete = Local(Corps.Tete.position).y, crane = Crane() - tete;
        if (tete + crane > plafond) { baisse = Mathf.Min(f.baisseDuSiege, tete + crane - plafond); Regler(0f, f.dossier); tete = Local(Corps.Tete.position).y; }
        if (!Conduit)
        {
            for (float d = f.dossier; d <= f.reglageDossier.y && tete + crane > plafond; d += 1f) { Regler(0f, d); tete = Local(Corps.Tete.position).y; }
            return;
        }
        // Essaie tous les réglages du siège et garde celui où les genoux et les coudes sont le mieux pliés
        Vector3 cheville = Local(Voiture.Point(ContactVehicule.Accelerateur)) + new Vector3(0f, 0.02f, -0.15f);
        Voiture.ProfondeurVolant = 0f;
        Voiture.PointDuVolant(90f, out var p, out _, out _, out Vector3 vers);
        vers = Voiture.transform.InverseTransformDirection(vers);
        Vector3 volant = Local(p) + new Vector3(0f, -0.02f, -0.075f);
        float mieux = float.PositiveInfinity, x = 0f, y = f.dossier, colonne = 0f;
        for (float d = f.reglageDossier.x; d <= f.reglageDossier.y; d += 2f)
        {
            Regler(0f, d);
            Vector3 epaule = Local(Corps.Bras[1].haut.position), hanche = Local(Corps.Jambes[1].haut.position);
            float cogne = Mathf.Max(0f, Local(Corps.Tete.position).y + crane - plafond);
            for (float s = -f.courseDuSiege.x; s <= f.courseDuSiege.y + 0.001f; s += 0.01f)
            {
                Vector3 avance = Vector3.forward * s;
                float a = Vector3.Distance(hanche + avance, cheville) / Corps.Jambes[1].longueur - jambeIdeale;
                for (float v = 0f; v <= f.reglageDuVolant + 0.001f; v += 0.01f)
                {
                    float b = Vector3.Distance(epaule + avance, volant + vers * v) / Corps.Bras[1].longueur - brasIdeal;
                    float cout = a * a + 2f * b * b + 100f * cogne * cogne + Mathf.Pow((d - 20f) / 100f, 2f) * 0.3f + v * v * 0.2f;
                    if (cout < mieux) { mieux = cout; x = s; y = d; colonne = v; }
                }
            }
        }
        Voiture.ProfondeurVolant = colonne;
        Regler(x, y);
    }

    /// <summary>Le plus haut point du vrai corps (cheveux compris), dans le repère de la voiture.</summary>
    public float Crane()
    {
        float haut = float.NegativeInfinity;
        var m = new Mesh();
        foreach (var r in GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            r.BakeMesh(m, true);
            m.GetVertices(sommets);
            foreach (var v in sommets) haut = Mathf.Max(haut, Local(r.transform.TransformPoint(v)).y);
        }
        Destroy(m);
        return float.IsNegativeInfinity(haut) ? Local(Corps.Tete.position).y + 0.2f : haut;
    }
    private static readonly System.Collections.Generic.List<Vector3> sommets = new System.Collections.Generic.List<Vector3>();

    // ------------------------------------------------------------------
    // Chaque image
    // ------------------------------------------------------------------

    private void LateUpdate()
    {
        if (!Assis) return;
        if (Voiture == null) { Lever(); return; }
        Poser(Time.deltaTime);
    }

    private void Poser(float dt)
    {
        Transform v = Voiture.transform;
        Quaternion q = v.rotation;
        respiration += dt * 0.26f;
        float souffle = Mathf.Sin(respiration * Mathf.PI * 2f);

        // --- Bassin et dos ---
        Voiture.Trouver(Conduit ? ContactVehicule.AssiseConducteur : ContactVehicule.AssisePassager, out Vector3 hanche, out _, out _);
        Quaternion Part(float arriere, float part) => q * Quaternion.Euler(Buste.x * part, Buste.y * part, -Buste.z * part) * Quaternion.Euler(-arriere - Dossier, 0f, 0f);
        Quaternion haut = q;
        void PoserLeDos()
        {
            Corps.Bassin.rotation = Part(bassinIncline, 0.12f) * Corps.Repos(Corps.Bassin);
            Vector3 milieu = (Corps.Jambes[0].haut.position + Corps.Jambes[1].haut.position) * 0.5f;
            Corps.Bassin.position += hanche + v.up * Bassin - milieu;
            int n = Corps.Colonne.Length;
            for (int i = 0; i < n; i++)
            {
                float t = n > 1 ? i / (n - 1f) : 1f;
                haut = Part(Mathf.Lerp(basDuDos, hautDuDos, t) + (i == n - 1 ? souffle * 0.5f : 0f), Mathf.Lerp(0.45f, 1f, t));
                Corps.Colonne[i].rotation = haut * Corps.Repos(Corps.Colonne[i]);
            }
            for (int c = 0; c < 2; c++) PoserLEpaule(c, haut, souffle);
        }
        for (int c = 0; c < 2; c++) Mains[c].Avancer(dt);
        PoserLeDos();
        if (Allonger(dt, hanche)) PoserLeDos();

        // --- Tête : elle garde les yeux droits ---
        Quaternion regard = q * Quaternion.Euler(Hochement - Regard.y, Regard.x, -TetePenchee);
        if (Corps.Cou != null)
        {
            Quaternion coup = Quaternion.Slerp(Part(cou, 1f), regard, 0.45f);
            Corps.Cou.rotation = coup * Corps.Repos(Corps.Cou);
        }
        Corps.Tete.rotation = regard * Corps.Repos(Corps.Tete);

        // --- Jambes ---
        for (int c = 0; c < 2; c++)
        {
            var p = Pieds[c];
            p.Avancer(dt);
            var j = Corps.Jambes[c];
            Vector3 avant = q * p.Direction, dessus = Vector3.ProjectOnPlane(v.up - v.forward * 0.2f, avant).normalized;
            Quaternion pied = Quaternion.LookRotation(avant, dessus) * j.reposBas;
            Vector3 cheville = Monde(p.Talon) - pied * Vector3.Scale(j.talon, j.bas.lossyScale);
            float cote = c == 0 ? -1f : 1f;
            p.Manque = Squelette.DeuxOsDirect(j, cheville, v.up + v.right * (cote * 0.22f), Corps.Reglages.extensionMaximum);
            j.bas.rotation = pied;
            if (j.pointe != null) j.pointe.rotation = Quaternion.LookRotation(avant, dessus) * Corps.Repos(j.pointe);
        }

        // --- Bras ---
        for (int c = 0; c < 2; c++)
        {
            var m = Mains[c];
            var b = Corps.Bras[c];
            float cote = c == 0 ? -1f : 1f;
            Vector3 poignet = Monde(m.Actuelle.poignet);
            Quaternion main = q * m.Actuelle.rotation * Quaternion.Inverse(Corps.Doigts[c].Repere);
            Vector3 naturel = new Vector3(cote * 0.42f, -1f, -0.12f).normalized;
            coudeActuel[c] = coudeActuel[c] == Vector3.zero ? naturel : Vector3.Slerp(coudeActuel[c], Coudes[c] == Vector3.zero ? naturel : Coudes[c].normalized, 1f - Mathf.Exp(-9f * dt));
            m.Manque = Squelette.DeuxOsDirect(b, poignet, q * coudeActuel[c], 0.985f);
            TournerLAvantBras(b, c, main);
            b.bas.rotation = main;
            Corps.Doigts[c].Plier(m.Actuelle.doigts);
        }
    }

    // L'épaule accompagne : vers l'avant avec la portée, vers le haut quand la main monte
    private void PoserLEpaule(int c, Quaternion haut, float souffle)
    {
        if (Corps.Epaules[c] == null) return;
        var b = Corps.Bras[c];
        float cote = c == 0 ? -1f : 1f;
        Corps.Epaules[c].rotation = haut * Corps.Repos(Corps.Epaules[c]); // mesure depuis l'épaule au repos : sinon elle dépend de l'image d'avant et tremble
        Vector3 vers = Quaternion.Inverse(haut) * (Monde(Mains[c].Actuelle.poignet) - b.haut.position);
        float loin = Mathf.InverseLerp(0.78f, 1.08f, vers.magnitude / b.longueur);
        float avance = 4f + loin * 17f + (c == 0 ? Epaules.x : Epaules.y);
        float monte = Mathf.Clamp(vers.y * 30f, -4f, 14f) + souffle * 0.6f;
        Corps.Epaules[c].rotation = haut * Quaternion.Euler(0f, -cote * avance, cote * monte) * Corps.Repos(Corps.Epaules[c]);
    }

    // Une main vise un point trop loin pour le bras : le dos décolle du siège et le buste tourne, juste ce qu'il faut.
    // Il part vite et revient doucement contre le dossier.
    private bool Allonger(float dt, Vector3 hanche)
    {
        Vector2 correction = Vector2.zero;
        Transform v = Voiture.transform;
        for (int c = 0; c < 2; c++)
        {
            var b = Corps.Bras[c];
            Vector3 vers = Monde(Mains[c].Actuelle.poignet) - b.haut.position;
            float manque = vers.magnitude - b.longueur * 0.965f;
            if (manque <= 0f) { if (allonge.sqrMagnitude < 0.0001f) continue; manque = Mathf.Max(manque, -0.02f) * 0.5f; }
            Vector3 u = vers.normalized, r = b.haut.position - hanche;
            // Ce que gagne l'épaule, en mètres par degré, quand le dos se penche ou se tourne (le bas du dos suit moins)
            Vector2 gain = new Vector2(Vector3.Dot(Vector3.Cross(v.right, r), u), Vector3.Dot(Vector3.Cross(v.up, r), u)) * (Mathf.Deg2Rad * 0.72f);
            if (manque > 0f) correction += gain * (manque / (gain.sqrMagnitude + 0.000004f));
        }
        Vector2 voulu = correction.sqrMagnitude > 0f ? allonge + correction : allonge * 0f;
        voulu = new Vector2(Mathf.Clamp(voulu.x, 0f, allongeMaximum.x), Mathf.Clamp(voulu.y, -allongeMaximum.y, allongeMaximum.y));
        Vector2 avant = allonge;
        allonge = Vector2.SmoothDamp(allonge, voulu, ref elanAllonge, correction.sqrMagnitude > 0f ? 0.05f : 0.32f, 200f, Mathf.Max(dt, 0.0001f));
        return (allonge - avant).sqrMagnitude > 0.000001f;
    }

    // L'avant-bras tourne avec la main, comme les deux os du vrai : le poignet ne se vrille pas
    private void TournerLAvantBras(Squelette.Membre b, int c, Quaternion main)
    {
        Quaternion naturelle = b.milieu.rotation * Quaternion.Inverse(b.reposMilieu) * b.reposBas;
        Vector3 axe = (b.bas.position - b.milieu.position).normalized;
        Quaternion ecart = main * Quaternion.Inverse(naturelle);
        // Part de la rotation autour de l'avant-bras
        Vector3 xyz = new Vector3(ecart.x, ecart.y, ecart.z);
        float angle = 2f * Mathf.Atan2(Vector3.Dot(xyz, axe), ecart.w) * Mathf.Rad2Deg;
        angle = Mathf.DeltaAngle(0f, angle);
        b.milieu.rotation = Quaternion.AngleAxis(Mathf.Clamp(angle, -140f, 140f) * 0.6f, axe) * b.milieu.rotation;
    }
}
