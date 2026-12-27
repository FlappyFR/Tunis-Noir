using UnityEngine;

/// <summary>
/// Le personnage regarde où regarde la caméra : les yeux d'abord, puis la tête, puis le haut du torse.
/// Le regard peut quitter la caméra un instant pour un danger, une personne, un objet (Attirer).
/// </summary>
[DefaultExecutionOrder(55)] // après l'animation et les pieds, avant les bras
[DisallowMultipleComponent]
public class Regard : MonoBehaviour
{
    [System.Serializable]
    public struct Partie
    {
        [Range(0f, 1f)] public float part;
        [Tooltip("En degrés.")] public float limite;
        [Tooltip("Temps de réaction, en secondes.")] public float reaction;
        public Partie(float part, float limite, float reaction) { this.part = part; this.limite = limite; this.reaction = reaction; }
    }

    [Header("Part de l'angle, limite, temps de réaction")]
    public Partie yeux = new Partie(0.15f, 15f, 0.05f);
    public Partie tete = new Partie(0.60f, 60f, 0.15f);
    public Partie torse = new Partie(0.25f, 25f, 0.30f);
    [Tooltip("Hauteur maximale du regard, vers le bas puis vers le haut, en degrés.")] public Vector2 hauteur = new Vector2(-40f, 50f);

    [Header("En marchant, caméra derrière soi")]
    [Tooltip("Angle maximal du coup d'œil par-dessus l'épaule.")] public float angleCoupDOeil = 100f;
    public float dureeCoupDOeil = 1f;

    [Header("Curiosité")]
    [Tooltip("Il regarde un passant à moins de cette distance, en mètres.")] public float distancePassant = 6f;
    public Vector2 intervallePassant = new Vector2(8f, 15f);

    /// <summary>Angle entre l'avant du corps et ce qu'il regarde. Peut dépasser 180° : il garde le côté par lequel on a tourné.</summary>
    public float Angle { get; private set; }
    /// <summary>Angle entre l'avant du corps et la caméra, même s'il regarde autre chose (son téléphone).</summary>
    public float AngleDeLaVue => Mathf.DeltaAngle(transform.eulerAngles.y, Camera().x);
    /// <summary>Angles des trois parties, en degrés (gauche-droite).</summary>
    public float Yeux => yYeux.valeur;
    public float Tete => yTete.valeur;
    public float Torse => yTorse.valeur;
    /// <summary>Orientation du haut du corps : la visée s'appuie dessus.</summary>
    public Quaternion Buste => Quaternion.AngleAxis(Torse, Vector3.up) * transform.rotation;
    /// <summary>Coup d'œil par-dessus l'épaule en cours.</summary>
    public bool CoupDOeil { get; private set; }
    /// <summary>Priorité de ce qu'il regarde : 1 danger, 2 personne, 3 objet, 4 curiosité, 5 caméra.</summary>
    public int Priorite => cibleFin > Time.time ? ciblePriorite : 5;

    private struct Suivi
    {
        public float valeur, vitesse;
        public void Vers(float voulu, float temps, float dt) => valeur = Mathf.SmoothDamp(valeur, voulu, ref vitesse, temps * 0.5f, float.PositiveInfinity, dt);
    }

    private Suivi yYeux, yTete, yTorse, hYeux, hTete, hTorse;
    private MoteurDeplacement moteur;
    private Squelette corps;
    private PoidsIK poids;
    private ThirdPersonController personnage;
    private PostureTir posture;
    private ThirdPersonCamera vue;
    private Transform cibleSuivie;
    private Vector3 ciblePoint;
    private float cibleFin = float.NegativeInfinity, prochainPassant, tempsDerriere, visee, yawAvant;
    private int ciblePriorite = 5;
    private bool derriere, surEscalier;
    private static readonly Collider[] autour = new Collider[24];

    private void Awake()
    {
        moteur = GetComponent<MoteurDeplacement>();
        corps = GetComponent<Squelette>();
        poids = GetComponent<PoidsIK>();
        personnage = GetComponent<ThirdPersonController>();
        prochainPassant = Time.time + Random.Range(intervallePassant.x, intervallePassant.y);
        YawVoulu = transform.eulerAngles.y;
    }

    /// <summary>Un PNJ n'a pas de caméra : il regarde dans cette direction (degrés, dans le monde). Il tourne la tête, puis le corps (PivotSurPlace).</summary>
    public float YawVoulu { get; set; }

    /// <summary>Attire le regard. priorite : 1 danger, 2 personne qui parle, 3 objet ou bord, 4 détail. Refusé s'il regarde déjà plus important.</summary>
    public bool Attirer(int priorite, Vector3 point, float duree) => Attirer(priorite, null, point, duree);
    public bool Attirer(int priorite, Transform cible, float duree) => Attirer(priorite, cible, cible.position, duree);

    private bool Attirer(int priorite, Transform suivie, Vector3 point, float duree)
    {
        if (priorite > Priorite) return false;
        (ciblePriorite, cibleSuivie, ciblePoint, cibleFin) = (priorite, suivie, point, Time.time + duree);
        return true;
    }

    public void Oublier() => cibleFin = float.NegativeInfinity;

    private void Update()
    {
        if (vue == null && personnage != null && personnage.Vue != null) vue = personnage.Vue.GetComponent<ThirdPersonCamera>();
        if (posture == null) posture = GetComponent<PostureTir>();
        // Un coup d'œil aux marches juste avant un escalier
        if (moteur.SurEscalier && !surEscalier && moteur.VitesseSol > 0.5f)
            Attirer(3, transform.position + moteur.Vitesse.normalized * 1.3f + Vector3.up * 0.2f, 0.7f);
        surEscalier = moteur.SurEscalier;
        // La caméra bouge : le joueur reprend la main sur les détails
        float yaw = Camera().x;
        if (ciblePriorite == 4 && Mathf.Abs(Mathf.DeltaAngle(yaw, yawAvant)) > 40f * Time.deltaTime) Oublier();
        yawAvant = yaw;
        if (Time.time > prochainPassant)
        {
            prochainPassant = Time.time + Random.Range(intervallePassant.x, intervallePassant.y);
            RegarderUnPassant();
        }
    }

    // Direction de la caméra : gauche-droite et haut-bas (positif = vers le haut). Pendant qu'on regarde autour, il ne bouge pas la tête.
    private Vector2 Camera()
    {
        if (personnage == null) return new Vector2(YawVoulu, 0f);
        if (vue != null && vue.isActiveAndEnabled) return new Vector2(vue.YawDuCorps, vue.RegardLibre ? 0f : -vue.Pitch);
        var oeil = personnage.Vue;
        if (oeil == null) return new Vector2(transform.eulerAngles.y, 0f);
        Vector3 e = oeil.eulerAngles;
        return new Vector2(e.y, -Mathf.DeltaAngle(0f, e.x));
    }

    private void RegarderUnPassant()
    {
        if (corps.Tete == null) return;
        int n = Physics.OverlapSphereNonAlloc(transform.position, distancePassant, autour, ~0, QueryTriggerInteraction.Ignore);
        Transform choix = null;
        float mieux = 95f;
        for (int i = 0; i < n; i++)
        {
            var p = autour[i].GetComponentInParent<PedestrianAI>();
            if (p == null || p.transform == transform) continue;
            float a = Vector3.Angle(transform.forward, Vector3.ProjectOnPlane(p.transform.position - transform.position, Vector3.up));
            if (a >= mieux) continue;
            mieux = a;
            var an = p.GetComponentInChildren<Animator>();
            choix = an != null && an.isHuman ? an.GetBoneTransform(HumanBodyBones.Head) : p.transform;
        }
        if (choix != null) Attirer(4, choix, 1f);
    }

    private void LateUpdate()
    {
        float dt = Mathf.Max(Time.deltaTime, 0.0001f);
        if (!corps.Valide || !corps.Animator.enabled || corps.Tete == null) { Remettre(); return; }

        Vector2 voulu = Camera();
        if (cibleFin > Time.time)
        {
            Vector3 d = (cibleSuivie != null ? cibleSuivie.position : ciblePoint) - corps.Tete.position;
            voulu = new Vector2(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg);
        }
        else ciblePriorite = 5;

        // Angle qui garde son côté : passer par la droite ne fait pas basculer la tête à gauche au-delà de 180°
        float court = Mathf.DeltaAngle(transform.eulerAngles.y, voulu.x);
        float suite = Angle + Mathf.DeltaAngle(Angle, court);
        Angle = Mathf.Abs(suite) <= 230f ? suite : court;

        float angle = Angle, haut = Mathf.Clamp(voulu.y, hauteur.x, hauteur.y);
        bool bouge = moteur.VitesseSol > 0.3f;
        if (!bouge || Mathf.Abs(angle) < angleCoupDOeil - 10f) { derriere = false; tempsDerriere = 0f; }
        else if (Mathf.Abs(angle) > angleCoupDOeil) derriere = true;
        CoupDOeil = false;
        if (derriere && cibleFin <= Time.time)
        {
            tempsDerriere += dt;
            CoupDOeil = tempsDerriere < dureeCoupDOeil;
            angle = CoupDOeil ? Mathf.Clamp(angle, -angleCoupDOeil, angleCoupDOeil) : 0f; // puis il regarde de nouveau devant lui
            if (!CoupDOeil) haut *= 0.3f;
        }

        // Arme levée : le torse suit complètement le point visé
        visee = Mathf.MoveTowards(visee, posture != null && posture.Actuelle != Posture.AuRepos && (personnage == null || personnage.isActiveAndEnabled) ? 1f : 0f, dt / 0.15f);
        float w = poids.Actuel.regard;
        yYeux.Vers(Borne(angle, yeux) * w, yeux.reaction, dt);
        yTete.Vers(Borne(angle, tete) * w, tete.reaction, dt);
        yTorse.Vers(Mathf.Lerp(Borne(angle, torse) * w, Mathf.Clamp(Angle, -75f, 75f), visee), Mathf.Lerp(torse.reaction, 0.08f, visee), dt);
        hYeux.Vers(Borne(haut, yeux) * w, yeux.reaction, dt);
        hTete.Vers(Borne(haut, tete) * w, tete.reaction, dt);
        hTorse.Vers(Borne(haut, torse) * w * (1f - visee), torse.reaction, dt); // en visée, TenueArme penche le buste

        // Torse
        Vector3 droite = Buste * Vector3.right;
        Quaternion part = Quaternion.AngleAxis(yTorse.valeur / corps.Colonne.Length, Vector3.up);
        Quaternion penche = Quaternion.AngleAxis(-hTorse.valeur / corps.Colonne.Length, droite);
        foreach (var os in corps.Colonne) os.rotation = penche * part * os.rotation;

        // Cou et tête. Pas d'os pour les yeux : la tête prend leur part.
        // La tête reste stable pendant la marche, comme chez quelqu'un qui regarde vraiment quelque chose.
        float cote = yTorse.valeur + yTete.valeur + yYeux.valeur, vertical = hTorse.valeur + hTete.valeur + hYeux.valeur;
        Quaternion actuelle = corps.Tete.rotation * Quaternion.Inverse(transform.rotation * corps.ReposTete);
        Quaternion simple = Quaternion.AngleAxis(-(hTete.valeur + hYeux.valeur), droite) * Quaternion.AngleAxis(yTete.valeur + yYeux.valeur, Vector3.up) * actuelle;
        Quaternion stable = transform.rotation * Quaternion.Euler(-vertical, cote, 0f) * Quaternion.Inverse(transform.rotation);
        Quaternion voulue = Quaternion.Slerp(simple, stable, 0.75f * w) * Quaternion.Inverse(actuelle);
        if (corps.Cou != null)
        {
            Quaternion moitie = Quaternion.Slerp(Quaternion.identity, voulue, 0.45f);
            Quaternion t = voulue * corps.Tete.rotation;
            corps.Cou.rotation = moitie * corps.Cou.rotation;
            corps.Tete.rotation = t;
        }
        else corps.Tete.rotation = voulue * corps.Tete.rotation;
    }

    private static float Borne(float angle, Partie p) => Mathf.Clamp(angle * p.part, -p.limite, p.limite);

    private void Remettre()
    {
        yYeux = yTete = yTorse = hYeux = hTete = hTorse = default;
        Angle = 0f;
        visee = 0f;
    }
}
