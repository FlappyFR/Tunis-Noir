using System;
using UnityEngine;

/// <summary>Un mur derrière lequel on peut se cacher.</summary>
public struct MurDeCouvert
{
    public bool trouve;
    /// <summary>Point de la face du mur, à la hauteur des pieds.</summary>
    public Vector3 point;
    /// <summary>Vers celui qui se cache, à l'horizontale.</summary>
    public Vector3 normale;
    /// <summary>Hauteur au-dessus des pieds.</summary>
    public float hauteur;
    public Collider objet;
    /// <summary>Droite de celui qui a le dos au mur.</summary>
    public Vector3 Cote => Vector3.Cross(Vector3.up, normale);
}

/// <summary>
/// Se mettre à couvert (docs/DEPLACEMENT.md, partie 8) : se coller à un mur, le longer, passer le coin, se pencher, tirer à l'aveugle.
/// Toujours une décision du joueur ou d'un PNJ, jamais automatique. Les murs sont mesurés dans le vrai décor, rien n'est posé à la main.
/// Un PNJ se sert des mêmes ordres : AllerA, Longer, Pencher, SeCacher, Quitter. PoseCouvert place le corps et les bras.
/// </summary>
[DefaultExecutionOrder(-5)] // après les commandes, juste avant le moteur
[RequireComponent(typeof(MoteurDeplacement), typeof(GestionnaireEtats))]
[DisallowMultipleComponent]
public class ACouvert : MonoBehaviour
{
    public enum Phase { Aucune, Courir, Entrer, Colle, Coin }
    public enum Sortie { Aucune, Gauche, Droite, Dessus }

    [Header("Choisir le mur")]
    [Tooltip("Distance maximale en marchant, en sprint, et pour courir d'un couvert à l'autre.")] [SerializeField] private float portee = 1.2f;
    [SerializeField] private float porteeSprint = 3f, porteeCourse = 8f;
    [SerializeField] private float angleMaximum = 45f, hauteurMinimum = 0.8f, largeurMinimum = 0.6f;
    [Tooltip("Au-dessus : debout, dos au mur. En dessous : accroupi.")] public float hauteurDebout = 1.6f;
    [Header("Bouger")]
    [SerializeField] private float dureeEntree = 0.35f;
    [SerializeField] private float dureeEntreeSprint = 0.5f, vitesseDebout = 1.1f, vitesseAccroupi = 0.9f;
    [Tooltip("Il s'arrête quand son épaule est à cette distance du coin.")] [SerializeField] private float margeDuCoin = 0.2f;
    [SerializeField] private float demiLargeur = 0.22f, delaiCoin = 0.3f, delaiSortie = 0.2f, delaiAnnuler = 0.12f;
    [Header("Se pencher")]
    [SerializeField] private float dureeSortir = 0.25f;
    [SerializeField] private float dureeCacher = 0.2f;
    [Tooltip("Penché, le milieu du corps reste à cette distance derrière le coin.")] [SerializeField] private float retraitPenche = 0.26f;
    [Tooltip("Tir à l'aveugle : il reste plus loin du coin, seul le bras dépasse.")] [SerializeField] private float retraitAveugle = 0.39f;
    [Tooltip("La même chose à sa droite : l'épaule de l'arme est plus près du mur, le bras va moins loin.")] [SerializeField] private float retraitAveugleDroite = 0.29f;
    [Tooltip("Décalage de plus quand le mur bloque le canon.")] [SerializeField] private float decalageMaximum = 0.1f;
    [Tooltip("Un impact à moins de cette distance le fait rentrer la tête.")] [SerializeField] private float distanceImpact = 0.5f;

    public Phase Actuelle { get; private set; }
    public bool EnCours => etat != null && etat.EnCours;
    public MurDeCouvert Mur => mur;
    public bool Haut => mur.hauteur > hauteurDebout;
    /// <summary>Sortie en cours ou qui se termine.</summary>
    public Sortie Vers { get; private set; }
    /// <summary>0 = caché, 1 = penché dehors.</summary>
    public float Avancee { get; private set; }
    /// <summary>0 = arme cachée, 1 = seule l'arme dépasse, prête à tirer.</summary>
    public float Aveugle { get; private set; }
    /// <summary>Il vise loin du mur : il garde sa place, sans se pencher.</summary>
    public bool DosAuMur { get; private set; }
    /// <summary>Distance du milieu du corps au coin de chaque côté (gauche, droite). Infini : pas de coin tout près.</summary>
    public readonly float[] Coins = { float.PositiveInfinity, float.PositiveInfinity };
    /// <summary>Côté le plus libre : -1 ou 1.</summary>
    public int CoteLibre { get; private set; } = 1;
    /// <summary>Le mur bloque le canon malgré le décalage : où la balle taperait.</summary>
    public Vector3? CanonBloque { get; private set; }
    /// <summary>Décalage en plus pour dégager le canon, en mètres.</summary>
    public float EnPlus { get; private set; }
    /// <summary>0 à 1 : il rentre la tête, une balle vient de taper le mur.</summary>
    public float Crispation { get; private set; }
    /// <summary>Distance voulue entre le milieu du corps et le mur, corrigée par PoseCouvert pour que le dos soit à 3 cm.</summary>
    public float DistanceAuMur { get; set; } = 0.24f;
    public float ProgressionEntree => Actuelle == Phase.Entrer ? Mathf.Clamp01((Time.time - debutPhase) / dureePhase) : 1f;
    public bool EntreeEnSprint { get; private set; }
    /// <summary>Vitesse le long du mur, positive vers sa droite.</summary>
    public float VitesseLeLong { get; private set; }

    public event Action<MurDeCouvert> CouvertPris;
    public event Action CouvertQuitte;
    public event Action<Sortie> Penche;

    private MoteurDeplacement moteur;
    private GestionnaireEtats etats;
    private ThirdPersonController personnage;
    private PostureTir posture;
    private ArmeAFeu arme;
    private BloomEtRecul bloom;
    private Regard regard;
    private Grimper grimper;
    private Squelette corps;
    private TenueArme tenue;
    private Etat etat;
    private MurDeCouvert mur, but;
    private Vector3 direction, passage, ancienStick;
    private Sortie voulue, voulueParOrdre;
    private float longer, debutPhase, dureePhase, pousseCoin, pousseDehors, pousseAilleurs, sansMur, finAveugle, rayonAvant, coinSignale, bloqueDepuis;
    private bool sprinte, accroupiAvant, versLeCoinFait, ordrePnj, demarre;
    private int coteDuCoin;

    private void Awake()
    {
        moteur = GetComponent<MoteurDeplacement>();
        etats = GetComponent<GestionnaireEtats>();
        personnage = GetComponent<ThirdPersonController>();
        corps = GetComponent<Squelette>();
        regard = GetComponent<Regard>();
        etat = new Etat("À couvert", Priorites.ACouvert) { IK = new Poids(1f, 0.6f, 1f, 1f), Fin = Finir };
    }

    private void Start()
    {
        posture = GetComponent<PostureTir>();
        arme = GetComponent<ArmeAFeu>();
        bloom = GetComponent<BloomEtRecul>();
        grimper = GetComponent<Grimper>();
        tenue = GetComponent<TenueArme>();
        if (arme != null) arme.Pret = PretATirer;
        EffetsDeTir.ImpactSurDecor += SurImpact;
        demarre = true;
    }

    private void OnDestroy() { if (demarre) EffetsDeTir.ImpactSurDecor -= SurImpact; }

    // ------------------------------------------------------------------
    // Ordres (joueur ou PNJ)
    // ------------------------------------------------------------------

    /// <summary>La touche « à couvert ». vers : direction du corps. regardVers : direction de la caméra ou des yeux.</summary>
    public bool Demander(Vector3 vers, Vector3 regardVers)
    {
        if (EnCours)
        {
            // Il regarde un autre mur : il y court. Sinon, il quitte celui-ci.
            if (AutreCouvert(Vector3.ProjectOnPlane(regardVers, Vector3.up).normalized, out var autre)) return Courir(autre);
            Quitter();
            return false;
        }
        if (!moteur.enabled || !moteur.AuSol || moteur.Glisse || !etats.Accepte(etat)) return false;
        bool enSprint = moteur.Allure == Allure.Sprint && moteur.VitesseSol > 4.5f;
        float loinMax = enSprint ? porteeSprint : portee;
        vers = Vector3.ProjectOnPlane(vers, Vector3.up).normalized;
        regardVers = Vector3.ProjectOnPlane(regardVers, Vector3.up).normalized;
        // Celui que le joueur regarde d'abord, puis celui qui est devant le corps
        if (!Chercher(transform.position, regardVers, loinMax, angleMaximum, out var m) && !Chercher(transform.position, vers, loinMax, angleMaximum, out m)) return false;
        return AllerA(m, enSprint);
    }

    /// <summary>Va se coller à ce mur (ordre d'un PNJ, ou choix de Demander).</summary>
    public bool AllerA(in MurDeCouvert m, bool enSprint = false)
    {
        if (!m.trouve) return false;
        Vector3 place = m.point + m.normale * DistanceAuMur;
        float loin = Vector3.ProjectOnPlane(place - transform.position, Vector3.up).magnitude;
        if (loin > (enSprint ? porteeSprint : portee) + 0.5f) return EnCours || Prendre() ? Courir(m) : false;
        if (!EnCours && !Prendre()) return false;
        but = m;
        EntreeEnSprint = enSprint;
        Commencer(Phase.Entrer, enSprint ? dureeEntreeSprint : dureeEntree);
        CouvertPris?.Invoke(m);
        return true;
    }

    /// <summary>Avance le long du mur. valeur : de -1 (sa gauche, dos au mur) à 1.</summary>
    public void Longer(float valeur) => (longer, ordrePnj) = (Mathf.Clamp(valeur, -1f, 1f), true);
    /// <summary>Sort de ce côté et y reste (PNJ).</summary>
    public void Pencher(Sortie cote) => voulueParOrdre = cote;
    /// <summary>Rentre derrière le mur (PNJ).</summary>
    public void SeCacher() => voulueParOrdre = Sortie.Aucune;

    public void Quitter() { if (EnCours) etats.Terminer(etat); }

    /// <summary>Stick du joueur, dans le monde.</summary>
    public void Diriger(Vector3 stick, bool sprint)
    {
        (direction, sprinte) = (stick, sprint);
        // Un ordre donné par un script reste valable tant que personne ne touche au stick
        if (sprint || stick.sqrMagnitude > 0.01f) { ordrePnj = false; voulueParOrdre = Sortie.Aucune; }
        else if (!ordrePnj) longer = 0f;
    }

    /// <summary>Touche « s'accroupir » : derrière un mur haut, il choisit. Derrière un mur bas, il reste accroupi.</summary>
    public void BasculerAccroupi() => accroupiAvant = !accroupiAvant;

    /// <summary>Touche de saut : un mur de moins de 1 m s'enjambe. Sinon, rien.</summary>
    public bool Sauter()
    {
        if (!EnCours || mur.hauteur >= 1f || grimper == null) return false;
        Vector3 vers = -mur.normale;
        Quitter();
        moteur.AccroupiVoulu = false;
        return grimper.DemanderVers(vers);
    }

    // ------------------------------------------------------------------
    // Mesurer les murs
    // ------------------------------------------------------------------

    private bool MemeMur(in MurDeCouvert m) => Vector3.Dot(m.normale, mur.normale) > 0.9f && Mathf.Abs(Vector3.Dot(m.point - mur.point, mur.normale)) < 0.25f && Vector3.Distance(m.point, mur.point) < 1.5f;

    // Le mur que le joueur regarde, à 8 m au plus : directement, ou en sortant par le coin tout proche
    private bool AutreCouvert(Vector3 regardVers, out MurDeCouvert m)
    {
        m = default;
        if (Actuelle != Phase.Colle) return false;
        Vector3 ici = transform.position;
        etape = null;
        if (Vector3.Dot(regardVers, mur.normale) > -0.15f)
            return Chercher(ici, regardVers, porteeCourse, 25f, out m) && !MemeMur(m) && CheminLibre(ici, m);
        for (int i = 0; i < 2; i++)
        {
            int c = (CoteLibre > 0) == (i == 0) ? 1 : 0;
            if (Coins[c] > 0.8f) continue;
            Vector3 coin = mur.point + mur.Cote * ((c == 0 ? -1f : 1f) * (Coins[c] + 0.45f)) + mur.normale * 0.15f;
            if (!Chercher(coin, regardVers, porteeCourse, 25f, out m) || MemeMur(m) || !CheminLibre(coin, m)) continue;
            etape = coin;
            return true;
        }
        return false;
    }

    private Vector3? etape;

    private bool CheminLibre(Vector3 depuis, in MurDeCouvert m)
    {
        Vector3 v = m.point + m.normale * 0.5f - depuis;
        v.y = 0f;
        return !moteur.Sphere(depuis + Vector3.up * 0.75f, 0.24f, v.normalized, Mathf.Max(0.01f, v.magnitude - 0.1f), out _);
    }

    private bool Chercher(Vector3 origine, Vector3 vers, float distance, float angle, out MurDeCouvert m)
    {
        m = default;
        if (vers.sqrMagnitude < 0.5f) return false;
        for (int i = 0; i < 5; i++)
        {
            // Tout droit, puis un peu de chaque côté : on ne vise pas un poteau au degré près
            float a = i == 0 ? 0f : (i % 2 == 1 ? 1f : -1f) * ((i + 1) / 2) * angle * 0.4f;
            if (Mesurer(origine, Quaternion.Euler(0f, a, 0f) * vers, distance + 0.3f, out m) && Vector3.Angle(vers, -m.normale) <= angleMaximum) return true;
        }
        m = default;
        return false;
    }

    /// <summary>Le mur dans cette direction, s'il est assez haut et assez large pour s'y cacher.</summary>
    public bool Mesurer(Vector3 pieds, Vector3 vers, float distance, out MurDeCouvert m)
    {
        m = default;
        if (!moteur.Rayon(pieds + Vector3.up * 0.6f, vers, distance, out var t) || !BonAppui(t)) return false;
        Vector3 n = Vector3.ProjectOnPlane(t.normal, Vector3.up).normalized;
        Vector3 face = new Vector3(t.point.x, pieds.y, t.point.z);
        // Le sol au pied du mur
        if (moteur.Rayon(face + n * 0.3f + Vector3.up * 0.6f, Vector3.down, 1.1f, out var sol)) face.y = sol.point.y;
        float h = Hauteur(face, n);
        if (h < hauteurMinimum - 0.01f) return false;
        Vector3 cote = Vector3.Cross(Vector3.up, n);
        float g = Etendue(face, n, -cote, 0.9f, out _), d = Etendue(face, n, cote, 0.9f, out _);
        if (g + d < largeurMinimum - 0.02f) return false;
        m = new MurDeCouvert { trouve = true, point = face, normale = n, hauteur = h, objet = t.collider };
        return true;
    }

    private static bool BonAppui(in RaycastHit t)
    {
        if (Mathf.Abs(t.normal.y) > 0.45f || t.collider is CharacterController) return false;
        if (t.collider.GetComponentInParent<ICibleVivante>() != null) return false;
        var rb = t.collider.attachedRigidbody;
        return rb == null || rb.isKinematic || (rb.mass > 200f && rb.linearVelocity.sqrMagnitude < 0.5f);
    }

    // Jusqu'où monte la face, sans trou (au plus 2,2 m)
    private float Hauteur(Vector3 face, Vector3 n)
    {
        float h = 0.45f;
        for (; h < 2.2f; h += 0.15f) if (!moteur.Rayon(face + n * 0.35f + Vector3.up * h, -n, 0.65f, out _)) break;
        if (h >= 2.2f) return 2.2f;
        // Le dessus exact, juste derrière la face
        return moteur.Rayon(face - n * 0.1f + Vector3.up * (h + 0.05f), Vector3.down, 0.35f, out var t) ? t.point.y - face.y : h - 0.08f;
    }

    // Distance jusqu'au bout du mur dans cette direction. coin : le mur s'arrête vraiment là (sinon, un obstacle ou trop loin)
    private float Etendue(Vector3 face, Vector3 n, Vector3 vers, float maximum, out bool coin)
    {
        coin = false;
        Vector3 ici = face + n * 0.3f + Vector3.up * 0.6f;
        float libre = moteur.Rayon(ici, vers, maximum, out var obstacle) ? obstacle.distance : maximum;
        float d = 0f, pas = 0.12f;
        while (d < libre)
        {
            float e = Mathf.Min(libre, d + pas);
            if (!moteur.Rayon(ici + vers * e, -n, 0.48f, out var t) || Vector3.Angle(Vector3.ProjectOnPlane(t.normal, Vector3.up), n) > 40f)
            {
                // Le bout exact, à 5 mm près
                float a = d, b = e;
                for (int i = 0; i < 5; i++) { float mil = (a + b) * 0.5f; if (moteur.Rayon(ici + vers * mil, -n, 0.48f, out _)) a = mil; else b = mil; }
                coin = true;
                return a;
            }
            d = e;
        }
        return d;
    }

    // ------------------------------------------------------------------
    // Vie de l'état
    // ------------------------------------------------------------------

    private bool Prendre()
    {
        if (!etats.Demander(etat)) return false;
        accroupiAvant = moteur.EstAccroupi;
        rayonAvant = moteur.Corps.radius;
        moteur.Corps.radius = 0.16f; // le corps vient vraiment contre le mur
        longer = pousseCoin = pousseDehors = pousseAilleurs = sansMur = Avancee = Aveugle = EnPlus = 0f;
        DistanceAuMur = 0.24f;
        voulue = voulueParOrdre = Vers = Sortie.Aucune;
        finAveugle = float.NegativeInfinity;
        CoteLibre = 1;
        SprintRelache = false;
        return true;
    }

    private void Commencer(Phase p, float duree) => (Actuelle, debutPhase, dureePhase, placePrevue) = (p, Time.time, duree, false);

    private bool placePrevue;

    private bool Courir(in MurDeCouvert m)
    {
        but = m;
        Commencer(Phase.Courir, 4f);
        moteur.AccroupiVoulu = false;
        moteur.Corps.radius = rayonAvant;
        voulue = Sortie.Aucune;
        bloqueDepuis = Time.time;
        pousseAilleurs = 0f;
        ancienStick = direction;
        return true;
    }

    private void Finir(bool interrompu)
    {
        Actuelle = Phase.Aucune;
        moteur.Corps.radius = rayonAvant;
        moteur.FaceVers = Vector3.zero;
        moteur.AccroupiVoulu = accroupiAvant;
        // Il s'écarte assez du mur pour que sa vraie largeur y tienne
        if (mur.trouve)
        {
            float d = Vector3.Dot(transform.position - mur.point, mur.normale), manque = rayonAvant + moteur.Corps.skinWidth + 0.01f - d;
            if (!interrompu && manque > 0f && manque < 0.5f && Mathf.Abs(Vector3.Dot(transform.position - mur.point, mur.Cote)) < 0.6f) moteur.Pousser(mur.normale * manque);
        }
        if (posture != null) posture.ViseeInterdite = false;
        if (bloom != null) bloom.TirAveugle = false;
        if (arme != null) arme.OrigineDuBras = null;
        if (tenue != null) tenue.SansRepli = false;
        CanonBloque = null;
        DosAuMur = false;
        voulue = Sortie.Aucune;
        Camera(false);
        CouvertQuitte?.Invoke();
    }

    // ------------------------------------------------------------------
    // Chaque image
    // ------------------------------------------------------------------

    /// <summary>Il a relâché le sprint depuis qu'il est à couvert : le presser à nouveau fait sortir.</summary>
    public bool SprintRelache { get; set; }

    // La caméra du joueur se place du côté libre du mur, à la hauteur de ce couvert
    private void Camera(bool active)
    {
        var vue = personnage != null ? personnage.CameraPied : null;
        if (vue == null) return;
        if (!active || Actuelle == Phase.Courir)
        {
            if (!cameraPrise) return;
            cameraPrise = false;
            vue.SituationImposee = null;
            vue.EpauleImposee = 0;
            vue.HauteurImposee = 0f;
            return;
        }
        cameraPrise = true;
        int cote = Vers == Sortie.Gauche ? -1 : Vers == Sortie.Droite ? 1 : CoteLibre;
        float dansLaVue = Vector3.Dot(mur.Cote * cote, vue.transform.right);
        vue.SituationImposee = SituationCamera.ACouvert;
        if (Mathf.Abs(dansLaVue) > 0.25f || vue.EpauleImposee == 0) vue.EpauleImposee = dansLaVue >= 0f ? 1 : -1;
        vue.HauteurImposee = Haut ? (moteur.EstAccroupi ? 1.15f : 0f) : Mathf.Clamp(mur.hauteur + 0.22f, 1.1f, 1.55f);
    }

    private bool cameraPrise;

    private void Update()
    {
        float dt = Time.deltaTime;
        Crispation = Mathf.MoveTowards(Crispation, 0f, dt / 0.7f);
        if (!EnCours)
        {
            Avancee = Mathf.MoveTowards(Avancee, 0f, dt / dureeCacher);
            Aveugle = Mathf.MoveTowards(Aveugle, 0f, dt / dureeCacher);
            return;
        }
        if (dt <= 0f) return;
        if (Bouscule(dt)) return;
        if (tenue != null) tenue.SansRepli = true;
        switch (Actuelle)
        {
            case Phase.Courir: Course(); break;
            case Phase.Entrer: Entrer(); break;
            case Phase.Coin: PasserLeCoin(); break;
            case Phase.Colle: Coller(dt); break;
        }
        if (EnCours) { Sortir(dt); Camera(true); }
    }

    private Vector3 vitesseDuMur;
    private Rigidbody murMobile;

    // Le mur est une voiture : heurtée, elle le repousse et il trébuche, ou s'effondre si le coup est fort ; si elle s'en va, il la quitte
    private bool Bouscule(float dt)
    {
        var corps = Actuelle != Phase.Courir && mur.objet != null ? mur.objet.attachedRigidbody : null;
        if (corps == null || corps.isKinematic) { murMobile = null; return false; }
        Vector3 v = Vector3.ProjectOnPlane(corps.GetPointVelocity(transform.position + Vector3.up * 0.6f), Vector3.up);
        if (corps != murMobile) { murMobile = corps; vitesseDuMur = v; }
        Vector3 coup = v - vitesseDuMur;
        vitesseDuMur = Vector3.Lerp(vitesseDuMur, v, 1f - Mathf.Exp(-dt / 0.3f));
        if (coup.magnitude < 0.8f && v.magnitude < 1.2f) return false;
        Vector3 normale = mur.normale;
        float versLui = Vector3.Dot(v, normale);
        Quitter();
        if (coup.magnitude < 0.8f) return true; // elle est seulement partie
        if (versLui > 3f && TryGetComponent(out PlayerRagdoll mou) && mou.KnockDown(v, 1f, 0.6f)) return true;
        moteur.ImposerVitesse(normale * Mathf.Clamp(versLui + 0.8f, 1f, 3f), moteur.VitesseVerticale);
        if (TryGetComponent(out Desequilibre d)) d.Trebucher(normale, 0.8f);
        return true;
    }

    private void Mener(Vector3 v, Allure allure)
    {
        v.y = 0f;
        if (v.sqrMagnitude < 0.0009f) { moteur.Ordonner(Vector3.zero, allure); moteur.ImposerVitesse(Vector3.zero, moteur.VitesseVerticale); return; }
        // La vitesse voulue exactement : ni plus vite ni plus lentement que l'allure normale
        float normale = moteur.Reglages.Ligne(moteur.EstAccroupi ? Allure.Accroupi : allure).vitesse;
        moteur.Ordonner(v.normalized * Mathf.Min(1f, v.magnitude / normale), allure);
        moteur.ImposerVitesse(v, moteur.VitesseVerticale);
    }

    private void Course()
    {
        Vector3 place = etape ?? but.point + but.normale * 0.5f, reste = Vector3.ProjectOnPlane(place - transform.position, Vector3.up);
        if (etape.HasValue && reste.magnitude < 0.3f) { etape = null; return; }
        // Toute autre direction annule
        // (celle qu'il tenait déjà en appuyant ne compte pas)
        if (Vector3.Angle(direction, ancienStick) > 30f || direction.magnitude < 0.3f) ancienStick = Vector3.zero;
        if (ancienStick == Vector3.zero && direction.magnitude > 0.5f && Vector3.Angle(direction, reste) > 60f) pousseAilleurs += Time.deltaTime; else pousseAilleurs = 0f;
        if (moteur.VitesseSol > 0.8f) bloqueDepuis = Time.time;
        if (pousseAilleurs > delaiAnnuler || Time.time - bloqueDepuis > 0.7f || Time.time - debutPhase > dureePhase) { mur.trouve = false; Quitter(); return; }
        if (!etape.HasValue && reste.magnitude < 0.75f)
        {
            moteur.Corps.radius = 0.16f;
            EntreeEnSprint = false;
            Commencer(Phase.Entrer, dureeEntree);
            CouvertPris?.Invoke(but);
            return;
        }
        moteur.FaceVers = Vector3.zero;
        // 4 m/s, penché (PoseCouvert). Il prend son élan au lieu de partir d'un coup.
        float v = Mathf.Min(4f, moteur.VitesseSol + 9f * Time.deltaTime);
        moteur.Ordonner(reste.normalized * Mathf.Min(1f, 4f / moteur.Reglages.trot.vitesse), Allure.Trot);
        if (Vector3.Angle(moteur.Vitesse, reste) < 40f) moteur.ImposerVitesse(reste.normalized * v, moteur.VitesseVerticale);
    }

    private void Entrer()
    {
        mur = but;
        if (!placePrevue) (placePrevue, DistanceAuMur) = (true, mur.hauteur > hauteurDebout && !accroupiAvant ? 0.24f : 0.4f); // accroupi, les genoux prennent de la place
        // Assez loin du bout du mur pour que rien ne dépasse
        MesurerLesCoins(mur.point);
        float de = 0f, marge = demiLargeur + 0.04f;
        if (Coins[1] < marge) de = Coins[1] - marge;
        if (Coins[0] < marge) de = Coins[1] < marge ? (Coins[1] - Coins[0]) * 0.5f : marge - Coins[0];
        Vector3 place = mur.point + mur.normale * DistanceAuMur + mur.Cote * de, reste = Vector3.ProjectOnPlane(place - transform.position, Vector3.up);
        float t = Time.time - debutPhase, encore = Mathf.Max(Time.deltaTime, dureePhase - t);
        // Il ralentit en arrivant : pas de glissade
        Mener(Vector3.ClampMagnitude(reste * (1.7f / encore), EntreeEnSprint ? 6.5f : 4f), Allure.Trot);
        moteur.AccroupiVoulu = !Haut || accroupiAvant;
        // Une main d'abord, puis il se retourne
        moteur.FaceVers = t > dureePhase * 0.25f ? Face(true) : -mur.normale;
        if (t < dureePhase) return;
        if (reste.magnitude > 0.35f && t < dureePhase + 0.6f) return; // plus loin que prévu : il finit d'arriver
        if (reste.magnitude > 0.6f) { Quitter(); return; }
        Commencer(Phase.Colle, 0f);
        SuivreLeMur(true);
    }

    private void MesurerLesCoins(Vector3 face)
    {
        for (int i = 0; i < 2; i++)
        {
            float d = Etendue(face, mur.normale, mur.Cote * (i == 0 ? -1f : 1f), 1.2f, out bool coin);
            Coins[i] = coin ? d : float.PositiveInfinity;
            obstacles[i] = coin ? float.PositiveInfinity : d < 1.19f ? d : float.PositiveInfinity;
        }
    }

    private readonly float[] obstacles = new float[2];

    // Retrouve la face du mur en face du corps. Faux : il n'y a plus de mur.
    private bool SuivreLeMur(bool premier = false)
    {
        Vector3 p = transform.position;
        // Penché au-delà du coin, le corps peut dépasser : on mesure un peu en retrait
        for (int i = 0; i < 3; i++)
        {
            Vector3 d = i == 0 ? Vector3.zero : mur.Cote * (i == 1 ? 0.3f : -0.3f);
            if (!moteur.Rayon(p + d + mur.normale * 0.25f + Vector3.up * 0.6f, -mur.normale, 1.3f, out var t) || !BonAppui(t)) continue;
            Vector3 n = Vector3.ProjectOnPlane(t.normal, Vector3.up).normalized;
            if (Vector3.Angle(n, mur.normale) > 40f) continue;
            Vector3 face = new Vector3(t.point.x, p.y, t.point.z) - d;
            mur.normale = premier ? n : Vector3.Slerp(mur.normale, n, 0.3f).normalized;
            mur.point = face;
            mur.objet = t.collider;
            float h = Hauteur(face + d, n);
            // Bientôt plus bas du côté où il va : il s'accroupit avant d'y être
            if (i == 0)
            {
                Vector3 cote = mur.Cote * 0.42f;
                if (moteur.Rayon(face + n * 0.35f + cote + Vector3.up * 0.6f, -n, 0.65f, out _)) h = Mathf.Min(h, Hauteur(face + cote, n));
                if (moteur.Rayon(face + n * 0.35f - cote + Vector3.up * 0.6f, -n, 0.65f, out _)) h = Mathf.Min(h, Hauteur(face - cote, n));
            }
            mur.hauteur = h;
            return h >= hauteurMinimum - 0.05f;
        }
        return false;
    }

    private void Coller(float dt)
    {
        if (SuivreLeMur()) sansMur = 0f; else { sansMur += dt; if (sansMur > 0.2f) { Quitter(); return; } }
        MesurerLesCoins(mur.point);
        CoteLibre = Coins[0] < Coins[1] - 0.05f ? -1 : Coins[1] < Coins[0] - 0.05f ? 1 : CoteLibre;

        // Ce que veut le joueur
        if (!ordrePnj)
        {
            float dehors = Vector3.Dot(direction, mur.normale);
            longer = Vector3.Dot(direction, mur.Cote);
            if (Mathf.Abs(longer) < 0.35f) longer = 0f;
            if (Avancee < 0.1f && dehors > 0.6f) pousseDehors += dt; else pousseDehors = 0f;
            if (pousseDehors > delaiSortie || (sprinte && direction.sqrMagnitude > 0.1f)) { accroupiAvant = accroupiAvant && !sprinte; Quitter(); return; }
        }
        // Par-dessus un mur presque aussi haut que ses épaules, il se met debout
        moteur.AccroupiVoulu = (!Haut || accroupiAvant) && !(Vers == Sortie.Dessus && Avancee > 0.01f && mur.hauteur > 1.05f && !voulueAveugle);

        // Le long du mur, jusqu'à 20 cm du coin
        bool dehorsOuVersLui = voulue == Sortie.Gauche || voulue == Sortie.Droite, arrete = voulue != Sortie.Aucune || DosAuMur;
        float v = arrete ? 0f : longer * (moteur.EstAccroupi ? vitesseAccroupi : vitesseDebout);
        float gauche = Limite(0), droite = Limite(1);
        if (dehorsOuVersLui)
        {
            // Un pas vers le coin pour se pencher
            int c = voulue == Sortie.Droite ? 1 : 0;
            float aller = Coins[c] - ((voulueAveugle ? c == 1 ? retraitAveugleDroite : retraitAveugle : retraitPenche) - EnPlus);
            v = Mathf.Clamp((c == 1 ? aller : -aller) * 12f, -1.9f, 1.9f);
        }
        else if (gauche < -0.01f) v = Mathf.Min(1.9f, -gauche * 12f);  // il rentre derrière le mur
        else if (droite < -0.01f) v = Mathf.Max(-1.9f, droite * 12f);
        else if (v < 0f) v = Mathf.Max(v, -gauche * 8f);
        else if (v > 0f) v = Mathf.Min(v, droite * 8f);
        VitesseLeLong = Mathf.MoveTowards(VitesseLeLong, v, (dehorsOuVersLui || Mathf.Abs(v) > 1.3f ? 25f : 7f) * dt);
        if (Mathf.Abs(VitesseLeLong) > 0.1f && !arrete) dernierSens = VitesseLeLong > 0f ? 1 : -1;

        float ecart = DistanceAuMur - Vector3.Dot(transform.position - mur.point, mur.normale);
        Mener(mur.Cote * VitesseLeLong + mur.normale * Mathf.Clamp(ecart * 9f, -1.3f, 1.3f), Allure.Marche);
        moteur.FaceVers = Face(false);

        // Arrivé au coin : un coup d'œil. S'il pousse encore, il passe de l'autre côté.
        int cote = longer > 0.5f ? 1 : longer < -0.5f ? 0 : -1;
        bool auCoin = cote >= 0 && !arrete && (cote == 0 ? gauche : droite) < 0.03f && Coins[cote] < 1f && Mathf.Abs(VitesseLeLong) < 0.06f;
        if (!auCoin) { pousseCoin = 0f; return; }
        Vector3 sens = mur.Cote * (cote == 0 ? -1f : 1f);
        if (Time.time - coinSignale > 1.5f && regard != null) { coinSignale = Time.time; regard.Attirer(2, transform.position + sens * 2.5f - mur.normale * 2.5f + Vector3.up * 1.4f, 0.7f); }
        pousseCoin += dt;
        if (pousseCoin < delaiCoin) return;
        pousseCoin = 0f;
        // L'autre face, mesurée depuis le côté
        Vector3 bout = mur.point + sens * Coins[cote];
        if (!Mesurer(bout + sens * 0.7f - mur.normale * 0.45f, -sens, 1.1f, out var suite) || !moteur.PlaceLibre(suite.point + suite.normale * 0.4f, moteur.Reglages.hauteurAccroupi)) return;
        passage = bout + sens * 0.36f + mur.normale * 0.3f;
        but = suite;
        // Sa place sur l'autre face : juste après le coin, à la même distance
        but.point = bout - mur.normale * (demiLargeur + margeDuCoin) + Vector3.Dot(suite.point - bout, sens) * sens;
        coteDuCoin = cote;
        versLeCoinFait = false;
        Commencer(Phase.Coin, 2f);
    }

    private int dernierSens = 1;

    private float Limite(int c) => Mathf.Min(Coins[c] - demiLargeur - margeDuCoin, obstacles[c] - demiLargeur - 0.05f);

    private void PasserLeCoin()
    {
        Vector3 place = but.point + but.normale * DistanceAuMur;
        Vector3 cible = versLeCoinFait ? place : passage, reste = Vector3.ProjectOnPlane(cible - transform.position, Vector3.up);
        if (!versLeCoinFait && reste.magnitude < 0.12f) { versLeCoinFait = true; mur = but; }
        if (versLeCoinFait && reste.magnitude < 0.06f || Time.time - debutPhase > dureePhase) { mur = but; Commencer(Phase.Colle, 0f); SuivreLeMur(true); VitesseLeLong = 0f; return; }
        float vitesse = versLeCoinFait ? Mathf.Clamp(reste.magnitude * 7f, 0.35f, 1.5f) : 1.5f;
        Mener(reste.normalized * vitesse, Allure.Marche);
        moteur.FaceVers = versLeCoinFait ? but.normale : (mur.normale + but.normale).normalized;
    }

    /// <summary>Où regarde le corps.</summary>
    private Vector3 Face(bool entree)
    {
        Vector3 vise = Vise();
        if (Actuelle == Phase.Colle && (voulue != Sortie.Aucune && Aveugle < 0.01f || DosAuMur)) return vise;
        if (Aveugle > 0.01f || voulueAveugle) return (mur.Cote * (Vers == Sortie.Gauche ? -1f : 1f) - mur.normale * 0.25f).normalized;
        if (Haut || entree && Haut) return mur.normale;
        // Accroupi : l'épaule arrière contre le mur, prêt à se retourner. En avançant, il marche droit devant lui.
        float a = Mathf.Abs(VitesseLeLong) > 0.15f ? 88f : 50f;
        return Quaternion.AngleAxis(a * dernierSens, Vector3.up) * mur.normale;
    }

    private Vector3 Vise()
    {
        Vector3 d = arme != null && arme.Regard != null ? arme.Regard.forward : transform.forward;
        d.y = 0f;
        return d.sqrMagnitude > 0.01f ? d.normalized : -mur.normale;
    }

    // ------------------------------------------------------------------
    // Se pencher, tirer à l'aveugle
    // ------------------------------------------------------------------

    private bool voulueAveugle;

    // Par où sortir pour viser dans cette direction : au-dessus d'un mur bas, sinon par le coin tout proche
    private Sortie Choisir(Vector3 vise, bool seulementLArme = false)
    {
        if (Vector3.Dot(vise, mur.normale) > 0.35f) return Sortie.Aucune;
        float cote = Vector3.Dot(vise, mur.Cote), proche = demiLargeur + margeDuCoin + 0.12f;
        bool g = Coins[0] < proche && cote < 0.75f, d = Coins[1] < proche && cote > -0.75f;
        // Plus haut que 1,30 m, ses épaules n'y arrivent pas : par-dessus, il ne peut que lever l'arme
        if (!Haut && !g && !d) return mur.hauteur <= 1.3f || seulementLArme ? Sortie.Dessus : Sortie.Aucune;
        if (!Haut && mur.hauteur <= 1.3f && Mathf.Abs(cote) < 0.6f) return Sortie.Dessus;
        if (g && d) return cote < 0f ? Sortie.Gauche : Sortie.Droite;
        return g ? Sortie.Gauche : d ? Sortie.Droite : Sortie.Aucune;
    }

    private void Sortir(float dt)
    {
        bool colle = Actuelle == Phase.Colle;
        bool armee = arme != null && arme.AUneArme, viser = colle && armee && posture.VeutViser && !arme.Occupee; // il recharge caché
        Vector3 vise = Vise();
        var choix = viser || voulueParOrdre == Sortie.Aucune ? Sortie.Aucune : voulueParOrdre;
        DosAuMur = viser && Vector3.Dot(vise, mur.normale) > 0.35f;
        if (viser && !DosAuMur) choix = voulue != Sortie.Aucune && !voulueAveugle ? voulue : Choisir(vise);

        // Clic sans viser : seule l'arme sort
        voulueAveugle = false;
        if (colle && armee && !viser && choix == Sortie.Aucune)
        {
            if (arme.TirEnAttente && !arme.Occupee)
            {
                var ou = finAveugle > Time.time ? Vers : Choisir(vise, true);
                if (Vector3.Dot(vise, mur.normale) > 0.35f) DosAuMur = true;
                else if (ou == Sortie.Aucune) arme.OublierLeClic(); // au milieu d'un grand mur : rien à viser
                else { Vers = ou; finAveugle = Time.time + 0.7f; }
            }
            else if (Time.time - arme.DernierTir.moment < 0.1f && finAveugle > Time.time) finAveugle = Time.time + 0.7f;
            voulueAveugle = finAveugle > Time.time && !arme.Occupee && !DosAuMur;
        }
        if (!colle) choix = Sortie.Aucune;
        if (choix != voulue)
        {
            voulue = choix;
            if (choix != Sortie.Aucune)
            {
                Vers = choix;
                if (moteur.EstAccroupi) DistanceAuMur = Mathf.Max(DistanceAuMur, 0.4f); // la place des genoux
                Penche?.Invoke(choix);
            }
        }
        if (voulueAveugle) voulue = Vers; // il s'approche du coin, sans se montrer

        bool dehors = voulue != Sortie.Aucune && !voulueAveugle && Crispation < 0.75f;
        Avancee = Mathf.MoveTowards(Avancee, dehors ? 1f : 0f, dt / (dehors ? dureeSortir : dureeCacher));
        Aveugle = Mathf.MoveTowards(Aveugle, voulueAveugle ? 1f : 0f, dt / (voulueAveugle ? dureeSortir : dureeCacher));
        if (Avancee <= 0f && Aveugle <= 0f && voulue == Sortie.Aucune) Vers = Sortie.Aucune;

        if (posture != null) posture.ViseeInterdite = voulue == Sortie.Aucune && !DosAuMur || voulueAveugle;
        if (bloom != null) bloom.TirAveugle = Aveugle > 0.01f;
        if (arme != null) arme.OrigineDuBras = Aveugle > 0.01f ? (corps.Valide ? corps.Bras[1].bas : null) : Avancee > 0.01f && corps.Valide ? corps.Tete : null; // au coin, l'épaule reste derrière le mur : l'œil et le canon sont dehors
        DegagerLeCanon(dt);
    }

    private float sortiDepuis;

    // Le mur bloque le canon : il se décale encore un peu, de 10 cm au maximum
    private void DegagerLeCanon(float dt)
    {
        CanonBloque = null;
        bool sorti = Avancee > 0.95f && posture != null && posture.EstLevee || Aveugle > 0.95f;
        bool bloque = false;
        if (!sorti) sortiDepuis = Time.time;
        if (sorti && arme.AUneArme && Time.time - sortiDepuis > 0.18f) // le temps que le buste et les bras arrivent
        {
            Vector3 depuis = arme.OrigineDuBras != null ? arme.OrigineDuBras.position : arme.Bouche, bouche = arme.Bouche, vers = arme.PointVise - bouche;
            RaycastHit t = default;
            bloque = moteur.Rayon(depuis, (bouche - depuis).normalized, Vector3.Distance(depuis, bouche), out t)
                     || moteur.Rayon(bouche, vers.normalized, Mathf.Min(1.5f, vers.magnitude - 0.05f), out t);
            if (bloque && EnPlus >= decalageMaximum - 0.001f) CanonBloque = t.point;
        }
        // À l'aveugle, le coup attend que le canon ait vraiment dépassé le bord (ou que le décalage ne suffise pas)
        canonDegage = sorti && Time.time - sortiDepuis > 0.18f && (!bloque || CanonBloque.HasValue);
        EnPlus = Mathf.MoveTowards(EnPlus, !sorti && Avancee <= 0f && Aveugle <= 0f ? 0f : bloque ? decalageMaximum : EnPlus, dt * 0.4f);
    }

    private bool canonDegage;

    private bool PretATirer() => !EnCours || Actuelle == Phase.Colle && (DosAuMur || (Avancee > 0.9f && !voulueAveugle) || (Aveugle > 0.9f && canonDegage));

    // Une balle tape le décor tout près : il se crispe et rentre la tête
    private void SurImpact(Vector3 point)
    {
        if (!EnCours || !corps.Valide || arme != null && arme.BalleEnVol) return; // pas à cause de ses propres tirs
        Vector3 p = transform.position;
        float bas = p.y, haut = corps.Tete.position.y + 0.15f;
        Vector3 pres = new Vector3(p.x, Mathf.Clamp(point.y, bas, haut), p.z);
        if (Vector3.Distance(point, pres) - 0.2f <= distanceImpact) Crispation = 1f;
    }
}
