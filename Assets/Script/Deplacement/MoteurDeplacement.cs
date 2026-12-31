using System;
using UnityEngine;

/// <summary>
/// Déplace un personnage : vitesse, rotation, pentes, escaliers, chute, hauteur du corps.
/// Ne lit jamais le clavier et ne connaît ni l'animation ni l'IK : le joueur (CommandesJoueur) et les PNJ
/// (leur navigation) lui donnent des ordres, toujours de la même façon.
/// </summary>
[RequireComponent(typeof(CharacterController), typeof(Souffle))]
[DisallowMultipleComponent]
public class MoteurDeplacement : MonoBehaviour
{
    [Tooltip("Réglages utilisés. Vide = Assets/Resources/Reglages/ReglagesDeplacement.")]
    [SerializeField] private ReglagesDeplacement reglages;
    [Tooltip("Couches sur lesquelles on marche et qui bloquent.")]
    [SerializeField] private LayerMask decor = ~0;

    public ReglagesDeplacement Reglages => reglages != null ? reglages : ReglagesDeplacement.ParDefaut;
    public LayerMask Decor => decor;

    // --- Ordres ---
    /// <summary>Direction voulue dans le monde, à plat, de longueur 0 (arrêt) à 1.</summary>
    public Vector3 DirectionVoulue { get; private set; }
    /// <summary>Allure demandée : marche, trot ou sprint. Accroupi, le sprint devient l'accroupi rapide.</summary>
    public Allure AllureVoulue { get; private set; } = Allure.Trot;
    public bool AccroupiVoulu { get; set; }
    /// <summary>Le corps reste tourné vers cette direction et se déplace de côté (visée). Zéro = il se tourne vers où il va.</summary>
    public Vector3 FaceVers { get; set; }
    /// <summary>Part de la vitesse normale (arme en main). 1 = tout.</summary>
    public float MultiplicateurVitesse { get; set; } = 1f;
    /// <summary>Vitesse à garder en marchant avec quelqu'un, en m/s. 0 = la sienne.</summary>
    public float VitesseDeMarche { get; set; }
    /// <summary>Jamais plus vite que cela, en m/s (téléphone en main). 0 = pas de limite.</summary>
    public float VitesseMaximale { get; set; }
    /// <summary>Autre ralentissement : eau, bousculade... 1 = aucun.</summary>
    public float FacteurMilieu { get; set; } = 1f;
    public bool SprintInterdit { get; set; }
    /// <summary>Un geste déplace le corps lui-même : les ordres de marche sont ignorés (géré par GestionnaireEtats).</summary>
    public bool Pilote
    {
        get => pilote;
        set
        {
            if (pilote == value) return;
            pilote = value;
            if (pilote) { EnDemiTour = Glisse = false; Rotation = rotationLissee = 0f; Souffle.ParSeconde = 0f; }
            else if (AuSol) HauteurDeDepart = transform.position.y;
        }
    }

    // --- État ---
    public Allure Allure { get; private set; } = Allure.Immobile;
    public bool EstAccroupi { get; private set; }
    public bool AuSol { get; private set; } = true;
    public bool Glisse { get; private set; }
    public bool EnDemiTour { get; private set; }
    public bool SurEscalier { get; private set; }
    /// <summary>Vitesse le long du sol, en m/s.</summary>
    public float VitesseSol => vitesse.magnitude;
    /// <summary>Vitesse horizontale, dans le monde.</summary>
    public Vector3 Vitesse => vitesse;
    public float VitesseVerticale { get; private set; }
    /// <summary>Rotation du corps, en degrés par seconde (positive vers la droite).</summary>
    public float Rotation { get; private set; }
    public float Inclinaison => Reglages.Inclinaison(VitesseSol, Rotation);
    /// <summary>Pente dans le sens de la marche, en degrés (positive en montée).</summary>
    public float Pente { get; private set; }
    public Vector3 NormaleDuSol { get; private set; } = Vector3.up;
    public float Hauteur => Corps.height;
    public CharacterController Corps => corps != null ? corps : corps = GetComponent<CharacterController>();
    public Souffle Souffle { get; private set; }
    /// <summary>Distance à laquelle on entend les pas en ce moment, en mètres.</summary>
    public float BruitDesPas => VitesseSol < 0.2f || !AuSol ? 0f : Reglages.Ligne(Allure).bruit;
    /// <summary>Point le plus haut depuis qu'on a quitté le sol.</summary>
    public float HauteurDeDepart { get; private set; }

    public event Action<Allure> AllureChangee;
    /// <summary>Retour au sol : hauteur de la chute, en mètres.</summary>
    public event Action<float> Reception;
    public event Action QuitteLeSol;

    /// <summary>Contrôle de la trajectoire en l'air : 1 = normal, 0 = aucun.</summary>
    public float FacteurControleEnLair { get; set; } = 1f;
    /// <summary>Contre le vent de sable : 0,85 (voir CorpsMeteo). 1 = normal.</summary>
    public float FacteurMeteo { get; set; } = 1f;
    /// <summary>Normale du mur touché pendant cette image, ou zéro.</summary>
    public Vector3 MurTouche => contreUnMur ? normaleDuMur : Vector3.zero;
    /// <summary>Point de contact avec ce mur.</summary>
    public Vector3 PointDuMur { get; private set; }
    /// <summary>Résultat du dernier PrevoirReception : temps avant de toucher le sol.</summary>
    public float TempsPrevu { get; private set; }

    /// <summary>Il avance encore sur sa lancée, sans ordre du joueur.</summary>
    public bool SurSaLancee => dureeLancee > 0f;
    private float dureeLancee, vitesseLancee;

    /// <summary>Sans ordre du joueur, il s'arrêtera en douceur pendant ce temps au lieu de freiner sec. Le moindre ordre lui rend la main.</summary>
    public void GarderLElan(float duree) => (dureeLancee, vitesseLancee) = VitesseSol > finDeLancee ? (duree, VitesseSol) : (0f, 0f);
    private const float finDeLancee = 1f; // plus lent que cela, le dernier pas est l'arrêt normal

    // La lancée s'arrête si le joueur commande, s'il vise, contre un mur ou devant un vide
    private void SuivreLaLancee()
    {
        if (!SurSaLancee) return;
        float arret = CourbeAllure.DistanceDArret(VitesseSol, 0f, Reglages.freinage, Reglages.douceurArret) + 0.35f;
        if (DirectionVoulue.sqrMagnitude > 0.0001f || FaceVers != Vector3.zero || !AuSol || Glisse || contreUnMur || VitesseSol <= finDeLancee
            || !Rayon(transform.position + transform.forward * arret + Vector3.up * 0.5f, Vector3.down, 0.5f + Reglages.marcheMaximum + 0.1f, out _)) dureeLancee = 0f;
    }

    /// <summary>Accélération du moment, en m/s² (négative : il freine). Elle ne change jamais d'un coup.</summary>
    public float Effort => effort;
    private float effort;
    private int imageMarchee;
    /// <summary>Chemin qu'il lui faut encore pour s'arrêter, s'il freine maintenant.</summary>
    public float DistanceDArret => CourbeAllure.DistanceDArret(VitesseSol, Mathf.Min(0f, effort), Reglages.freinage, Reglages.douceurArret);

    private CharacterController corps;
    private bool pilote;
    private Vector3 vitesse;
    private float rotationLissee;
    private bool contreUnMur;
    private Vector3 normaleDuMur;
    private float tempsSansSol, yAppui = float.NegativeInfinity;
    private static readonly RaycastHit[] touches = new RaycastHit[24];
    private static readonly Collider[] voisins = new Collider[24];

    private void Reset()
    {
        var cc = GetComponent<CharacterController>();
        cc.radius = 0.3f;
        cc.skinWidth = 0.03f;
    }

    private void Awake()
    {
        Souffle = GetComponent<Souffle>();
        Corps.minMoveDistance = 0f; // sinon les petits pas sont ignorés quand le jeu tourne à beaucoup d'images par seconde
        Corps.slopeLimit = Reglages.penteMaximum;
        Corps.stepOffset = Reglages.marcheMaximum;
        ChangerHauteur(Reglages.hauteurDebout);
    }

    private void OnEnable() => Arreter();

    /// <summary>Ordre de déplacement, à redonner à chaque image.</summary>
    public void Ordonner(Vector3 direction, Allure allure)
    {
        direction.y = 0f;
        DirectionVoulue = Vector3.ClampMagnitude(direction, 1f);
        AllureVoulue = allure;
    }

    /// <summary>Repart de zéro : plus de vitesse ni d'ordre.</summary>
    public void Arreter()
    {
        vitesse = Vector3.zero;
        VitesseVerticale = Rotation = rotationLissee = tempsSansSol = dureeLancee = 0f;
        DirectionVoulue = Vector3.zero;
        EnDemiTour = Glisse = false;
        AuSol = true;
        HauteurDeDepart = yAppui = transform.position.y;
        ChangerAllure(Allure.Immobile);
    }

    /// <summary>Impose la vitesse (sortie d'un geste, éjection...).</summary>
    public void ImposerVitesse(Vector3 horizontale, float verticale = 0f)
    {
        vitesse = new Vector3(horizontale.x, 0f, horizontale.z);
        VitesseVerticale = verticale;
        if (verticale > 0f && AuSol) Decoller();
    }

    /// <summary>Fin d'un geste qui a déplacé le corps lui-même : il a les pieds au sol ici, sans chute ni dégâts.</summary>
    public void SePoser()
    {
        Physics.SyncTransforms();
        ToucherLeSol();
        VitesseVerticale = 0f;
        HauteurDeDepart = yAppui = transform.position.y;
    }

    /// <summary>Il n'a plus rien sous les pieds : la chute commence ici, sans élan.</summary>
    public void QuitterLeSol()
    {
        Physics.SyncTransforms();
        vitesse = Vector3.zero;
        VitesseVerticale = 0f;
        Decoller();
    }

    /// <summary>Quelque chose a freiné la chute : la hauteur déjà parcourue ne compte plus que pour cette part.</summary>
    public void AllegerLaChute(float part) => HauteurDeDepart = transform.position.y + Mathf.Max(0f, HauteurDeDepart - transform.position.y) * part;

    /// <summary>Déplace le corps sans passer par la marche (gestes, poussées). Les murs l'arrêtent.</summary>
    public CollisionFlags Pousser(Vector3 deplacement) => Corps.enabled ? Corps.Move(deplacement) : CollisionFlags.None;

    private void Update()
    {
        if (!Corps.enabled) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        if (Pilote) return;
        SuivreLaLancee();
        ChoisirAllure();
        ChangerDeHauteur(dt);
        SonderLeSol();
        if (Glisse) Glisser(dt);
        else if (AuSol) Marcher(dt);
        else Voler(dt);
        Souffle.ParSeconde = DepenseDeSouffle();
    }

    // ------------------------------------------------------------------
    // Allure et souffle
    // ------------------------------------------------------------------

    private void ChoisirAllure()
    {
        bool bouge = DirectionVoulue.sqrMagnitude > 0.0001f;
        if (AccroupiVoulu) EstAccroupi = true;
        else if (EstAccroupi && PlaceDebout()) EstAccroupi = false;

        bool rapide = AllureVoulue == Allure.Sprint && Souffle.PeutSprinter && !SprintInterdit;
        Allure nouvelle;
        if (!bouge && SurSaLancee) nouvelle = EstAccroupi ? Allure.Accroupi : Allure.Trot;
        else if (!bouge) nouvelle = Allure.Immobile;
        else if (EstAccroupi) nouvelle = rapide ? Allure.AccroupiRapide : Allure.Accroupi;
        else if (rapide && FaceVers == Vector3.zero) nouvelle = Allure.Sprint;
        else nouvelle = AllureVoulue == Allure.Marche ? Allure.Marche : Allure.Trot;
        ChangerAllure(nouvelle);
    }

    private void ChangerAllure(Allure nouvelle)
    {
        if (nouvelle == Allure) return;
        Allure = nouvelle;
        AllureChangee?.Invoke(nouvelle);
    }

    private float DepenseDeSouffle()
    {
        var r = Reglages;
        if (!AuSol) return 0f;
        if (VitesseSol < 0.2f) return r.souffleRepos;
        return Allure switch
        {
            Allure.Sprint => r.souffleSprint,
            Allure.AccroupiRapide => r.souffleAccroupiRapide,
            Allure.Trot => r.souffleTrot,
            _ => r.souffleRepos,
        };
    }

    // ------------------------------------------------------------------
    // Hauteur du corps
    // ------------------------------------------------------------------

    private void ChangerDeHauteur(float dt)
    {
        float voulue = !EstAccroupi ? Reglages.hauteurDebout
            : Allure == Allure.AccroupiRapide ? Reglages.hauteurAccroupiRapide : Reglages.hauteurAccroupi;
        if (Mathf.Approximately(Hauteur, voulue)) return;
        float suivante = Mathf.MoveTowards(Hauteur, voulue, Reglages.vitesseAccroupissement * dt);
        if (suivante > Hauteur && !PlaceLibre(suivante)) return;
        ChangerHauteur(suivante);
    }

    /// <summary>Change la hauteur de la capsule en gardant les pieds au même endroit.</summary>
    public void ChangerHauteur(float hauteur)
    {
        Corps.height = hauteur;
        // + skinWidth : sinon le modèle flotte de quelques centimètres au-dessus du sol
        Corps.center = new Vector3(0f, hauteur * 0.5f + Corps.skinWidth, 0f);
    }

    /// <summary>Y a-t-il la place de se tenir debout ici ?</summary>
    public bool PlaceDebout() => PlaceLibre(Reglages.hauteurDebout);

    /// <summary>Y a-t-il la place pour un corps de cette hauteur, au-dessus des pieds ?</summary>
    public bool PlaceLibre(float hauteur) => PlaceLibre(transform.position, hauteur);

    public bool PlaceLibre(Vector3 pieds, float hauteur)
    {
        float r = Corps.radius * 0.95f;
        // Le bas commence au-dessus des petites marches : seul ce qui gêne vraiment le corps compte
        float bas = Mathf.Min(Reglages.marcheMaximum + 0.05f + r, hauteur * 0.5f);
        Vector3 a = pieds + Vector3.up * bas, b = pieds + Vector3.up * Mathf.Max(bas, hauteur - r);
        int n = Physics.OverlapCapsuleNonAlloc(a, b, r, voisins, decor, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
            if (!EstAMoi(voisins[i])) return false;
        return true;
    }

    public bool EstAMoi(Collider c) => c.transform == transform || c.transform.IsChildOf(transform);

    // ------------------------------------------------------------------
    // Sol
    // ------------------------------------------------------------------

    private void SonderLeSol()
    {
        NormaleDuSol = Vector3.up;
        Glisse = false;
        SurEscalier = false;
        if (!AuSol) { Pente = 0f; return; }

        Vector3 pieds = transform.position;
        yAppui = Mathf.Max(yAppui, pieds.y);
        if (Rayon(pieds + Vector3.up * 0.4f, Vector3.down, 0.9f, out var sol)) { NormaleDuSol = sol.normal; yAppui = pieds.y; }
        Vector3 sens = vitesse.sqrMagnitude > 0.01f ? vitesse.normalized : DirectionVoulue.sqrMagnitude > 0.01f ? DirectionVoulue.normalized : transform.forward;
        Pente = Mathf.Atan2(-Vector3.Dot(NormaleDuSol, sens), NormaleDuSol.y) * Mathf.Rad2Deg;

        if (Vector3.Angle(NormaleDuSol, Vector3.up) > Reglages.penteMaximum + 0.5f)
        {
            // Vraie pente trop raide, et pas seulement l'arête d'une marche : le sol continue de descendre un peu plus bas
            Vector3 aval = Vector3.ProjectOnPlane(Vector3.down, NormaleDuSol).normalized;
            Vector3 plat = new Vector3(aval.x, 0f, aval.z).normalized;
            Glisse = Rayon(pieds + Vector3.up * 0.4f + plat * 0.12f, Vector3.down, 1.1f, out var plusBas)
                     && Vector3.Angle(plusBas.normal, Vector3.up) > Reglages.penteMaximum + 0.5f;
            if (!Glisse) { NormaleDuSol = Vector3.up; Pente = 0f; }
        }
        else if (vitesse.sqrMagnitude > 0.01f) SurEscalier = CompterLesMarches(pieds, sens);
    }

    // Un escalier : au moins deux ressauts de 8 à 35 cm, à plat, sur un mètre
    private bool CompterLesMarches(Vector3 pieds, Vector3 sens)
    {
        float precedente = float.NaN;
        int ressauts = 0;
        // Plus il va vite, plus il regarde loin : il ralentit et règle son pas avant la première marche
        int loin = 6 + Mathf.CeilToInt(VitesseSol * (0.15f + Reglages.douceurArret) / 0.12f);
        for (int i = -3; i <= loin; i++)
        {
            if (!Rayon(pieds + sens * (i * 0.12f) + Vector3.up * 0.9f, Vector3.down, 1.8f, out var h) || h.normal.y < 0.98f) { precedente = float.NaN; continue; }
            float ecart = Mathf.Abs(h.point.y - precedente);
            if (ecart > 0.07f && ecart <= Reglages.marcheMaximum + 0.01f) ressauts++;
            precedente = h.point.y;
        }
        return ressauts >= 2;
    }

    /// <summary>Premier obstacle du décor sur ce rayon (le personnage lui-même est ignoré).</summary>
    public bool Rayon(Vector3 origine, Vector3 direction, float distance, out RaycastHit touche)
    {
        int n = Physics.RaycastNonAlloc(origine, direction, touches, distance, decor, QueryTriggerInteraction.Ignore);
        touche = default;
        float plusPres = float.PositiveInfinity;
        for (int i = 0; i < n; i++)
        {
            if (touches[i].distance >= plusPres || EstAMoi(touches[i].collider)) continue;
            plusPres = touches[i].distance;
            touche = touches[i];
        }
        return plusPres < float.PositiveInfinity;
    }

    /// <summary>Premier obstacle du décor sur le trajet de cette sphère (le personnage lui-même est ignoré).</summary>
    public bool Sphere(Vector3 origine, float rayon, Vector3 direction, float distance, out RaycastHit touche) =>
        PlusProche(Physics.SphereCastNonAlloc(origine, rayon, direction, touches, distance, decor, QueryTriggerInteraction.Ignore), out touche);

    /// <summary>Premier obstacle du décor sur le trajet de cette capsule (le personnage lui-même est ignoré).</summary>
    public bool Capsule(Vector3 a, Vector3 b, float rayon, Vector3 direction, float distance, out RaycastHit touche) =>
        PlusProche(Physics.CapsuleCastNonAlloc(a, b, rayon, direction, touches, distance, decor, QueryTriggerInteraction.Ignore), out touche);

    /// <summary>
    /// En l'air : où va-t-il toucher le sol, à cette vitesse et sans autre commande ? Le temps est dans TempsPrevu.
    /// Faux si aucun sol n'est trouvé en 4 secondes de chute.
    /// </summary>
    public bool PrevoirReception(out Vector3 pieds)
    {
        const float pas = 0.05f;
        float r = Corps.radius * 0.85f, vy = VitesseVerticale;
        Vector3 p = transform.position + Vector3.up * (r + Corps.skinWidth), v = vitesse;
        for (float t = 0f; t < 4f; t += pas)
        {
            float suivante = Mathf.Max(vy - Reglages.gravite * pas, -Reglages.vitesseChuteMaximum);
            Vector3 d = v * pas + Vector3.up * ((vy + suivante) * 0.5f * pas);
            float longueur = d.magnitude;
            vy = suivante;
            if (longueur < 0.0001f) continue;
            if (Sphere(p, r, d / longueur, longueur, out var h))
            {
                if (h.normal.y > 0.5f && d.y < 0f)
                {
                    pieds = p + d * (h.distance / longueur) - Vector3.up * r;
                    TempsPrevu = t + pas * h.distance / longueur;
                    return true;
                }
                v = Vector3.zero; // un mur ou un plafond : il retombe tout droit
                if (h.normal.y < -0.5f) vy = Mathf.Min(vy, 0f);
                p += d * (Mathf.Max(0f, h.distance - 0.02f) / longueur);
                continue;
            }
            p += d;
        }
        pieds = p;
        TempsPrevu = 4f;
        return false;
    }

    /// <summary>Pendant un geste (Pilote) : avance en suivant le sol, les marches et les pentes. Faux : il n'y a plus de sol, c'est une chute.</summary>
    public bool AvancerAuSol(Vector3 pas)
    {
        if (!Corps.enabled) return AuSol;
        pas.y = 0f;
        float dt = Mathf.Max(Time.deltaTime, 0.0001f), y = transform.position.y;
        vitesse = pas / dt;
        if (!AuSol) { Voler(dt, false); return AuSol; } // le geste a commencé en l'air : il retombe
        SonderLeSol();
        if (pas.sqrMagnitude > 0f && !SurEscalier) pas = Vector3.ProjectOnPlane(pas, NormaleDuSol).normalized * pas.magnitude;
        contreUnMur = false;
        LongerLeMur(Corps.Move(pas + Vector3.down * 0.02f));
        RecollerAuSol(y);
        return AuSol;
    }

    /// <summary>La voiture dont il vient de sauter : elle avance avec lui, ce n'est pas un obstacle. Vide le reste du temps.</summary>
    public Transform Quittee { get; set; }

    private bool PlusProche(int n, out RaycastHit touche)
    {
        touche = default;
        float plusPres = float.PositiveInfinity;
        for (int i = 0; i < n; i++)
        {
            if (Quittee != null && touches[i].collider.transform.IsChildOf(Quittee)) continue;
            if (touches[i].distance <= 0f || touches[i].distance >= plusPres || EstAMoi(touches[i].collider)) continue;
            plusPres = touches[i].distance;
            touche = touches[i];
        }
        return plusPres < float.PositiveInfinity;
    }

    // ------------------------------------------------------------------
    // Marcher
    // ------------------------------------------------------------------

    /// <summary>Vitesse visée en ce moment, en m/s (allure, arme, pente, escalier, eau).</summary>
    public float VitesseCible
    {
        get
        {
            float normale = VitesseDeMarche > 0f && Allure is Allure.Marche or Allure.Trot ? VitesseDeMarche : Reglages.Ligne(Allure).vitesse;
            float v = normale * MultiplicateurVitesse * FacteurMilieu * FacteurMeteo * ReglagesDeplacement.FacteurMontee(Pente);
            if (SurEscalier) v = Mathf.Min(v, Reglages.VitesseEscalier(Allure));
            if (VitesseMaximale > 0f) v = Mathf.Min(v, VitesseMaximale);
            return Allure == Allure.Immobile ? 0f : v * DirectionVoulue.magnitude;
        }
    }

    /// <summary>Déplacement horizontal prévu dans ce délai, en tenant compte de l'accélération ou du freinage en cours.</summary>
    public Vector3 DeplacementDans(float duree)
    {
        float v = VitesseSol, cible = VitesseCible;
        if (v < 0.01f) return Vector3.zero;
        float e = effort;
        CourbeAllure.Avancer(v, cible, ref e, Mathf.Max(0.1f, Rythme(v, cible, out float montee)), montee, duree, out float distance);
        return vitesse / v * (distance * (SurEscalier ? 1f : Mathf.Cos(Pente * Mathf.Deg2Rad)));
    }

    private void Marcher(float dt)
    {
        float cible = VitesseCible;
        bool bouge = DirectionVoulue.sqrMagnitude > 0.0001f;
        float avant = VitesseSol, yaw = transform.eulerAngles.y;
        if (Time.frameCount - imageMarchee > 1) effort = 0f; // il sort d'un geste ou d'un saut
        imageMarchee = Time.frameCount;
        Vector3 deplacement;

        if (FaceVers.sqrMagnitude > 0.0001f)
        {
            // Le corps garde sa direction (visée) : on se déplace de côté ou en arrière
            EnDemiTour = false;
            Tourner(Quaternion.LookRotation(new Vector3(FaceVers.x, 0f, FaceVers.z)).eulerAngles.y, 600f, dt);
            Vector3 voulue = bouge ? DirectionVoulue.normalized * cible : Vector3.zero;
            Vector3 ancienne = vitesse;
            // Même courbe, sur ce qui sépare la vitesse actuelle de la voulue, dans n'importe quelle direction
            float ecartVitesse = (voulue - ancienne).magnitude, rythme = Rythme(avant, cible, out float montee);
            effort = -Mathf.Abs(effort);
            vitesse = Vector3.MoveTowards(voulue, ancienne, CourbeAllure.Avancer(ecartVitesse, 0f, ref effort, rythme, montee, dt, out _));
            deplacement = (ancienne + vitesse) * 0.5f;
        }
        else
        {
            float ecart = bouge ? Mathf.DeltaAngle(yaw, Quaternion.LookRotation(DirectionVoulue).eulerAngles.y) : 0f;
            float rotationMax = Reglages.Ligne(Allure).rotation;

            // Demi-tour en plein sprint : il freine, pivote et repart
            if (!EnDemiTour && Allure == Allure.Sprint && avant > 4.5f && Mathf.Abs(ecart) > Reglages.angleDemiTour) EnDemiTour = true;
            if (EnDemiTour)
            {
                if (!bouge || Mathf.Abs(ecart) < 25f) EnDemiTour = false;
                else
                {
                    cible = 0f;
                    rotationMax = avant > 1.8f ? 0f : 600f;
                }
            }
            else if (Mathf.Abs(ecart) > 70f && Allure != Allure.Sprint)
                cible *= Mathf.Lerp(1f, 0.15f, (Mathf.Abs(ecart) - 70f) / 80f); // il se tourne presque sur place au lieu de décrire un grand arc

            if (bouge) Tourner(yaw + ecart, rotationMax, dt);
            else Rotation = 0f;

            float rythme = Rythme(avant, cible, out float montee);
            float nouvelle = CourbeAllure.Avancer(avant, cible, ref effort, rythme, montee, dt, out float chemin);
            vitesse = transform.forward * nouvelle;
            deplacement = transform.forward * (chemin / dt); // la distance d'arrêt ne dépend pas du nombre d'images
        }

        // Le long de la pente : la vitesse mesurée est bien celle du sol
        Vector3 pas = deplacement * dt;
        if (pas.sqrMagnitude > 0f && !SurEscalier)
            pas = Vector3.ProjectOnPlane(pas, NormaleDuSol).normalized * pas.magnitude;
        contreUnMur = false;
        float yAvant = transform.position.y;
        CollisionFlags contacts = Corps.Move(pas + Vector3.down * 0.02f);
        RecollerAuSol(yAvant);
        LongerLeMur(contacts);
        VitesseVerticale = 0f;
    }

    // montee : temps pour que l'effort arrive à ce maximum
    private float Rythme(float avant, float cible, out float montee)
    {
        montee = Reglages.douceurDepart;
        if (cible >= avant) return Reglages.acceleration;
        montee = 0f;
        if (SurSaLancee) return 2f * Mathf.Sqrt(vitesseLancee * avant) / dureeLancee; // vitesse = départ × (1 - t / durée)² : il freine de moins en moins
        // À bout de souffle : il ralentit jusqu'au trot en 0,5 s au lieu de freiner sec
        if (Souffle.Epuise && avant > Reglages.trot.vitesse && Allure == Allure.Trot)
            return (Reglages.sprint.vitesse - Reglages.trot.vitesse) / Mathf.Max(0.05f, Reglages.retourAuTrotEssouffle);
        if (Allure == Allure.Marche && !EnDemiTour && avant > Reglages.marche.vitesse) { montee = Reglages.douceurDepart; return Reglages.freinageVersLaMarche * Mathf.Lerp(0.42f, 1f, Mathf.InverseLerp(Reglages.marche.vitesse, Reglages.sprint.vitesse, avant)); }
        montee = EnDemiTour ? 0.06f : Reglages.douceurArret; // demi-tour en sprint : il plante le pied
        return Reglages.freinage;
    }

    private void Tourner(float yawVoulu, float maximum, float dt)
    {
        float avant = transform.eulerAngles.y;
        float ecart = Mathf.DeltaAngle(avant, yawVoulu);
        float voulue = Mathf.Clamp(ecart * 14f, -maximum, maximum); // ralentit en arrivant, au lieu de s'arrêter net
        rotationLissee = Mathf.MoveTowards(rotationLissee, voulue, Mathf.Max(maximum, 200f) * dt / 0.05f);
        float pas = Mathf.Abs(rotationLissee * dt) > Mathf.Abs(ecart) ? ecart : rotationLissee * dt;
        transform.rotation = Quaternion.Euler(0f, avant + pas, 0f);
        Rotation = pas / dt;
    }

    // Reste collé aux descentes et aux marches. Plus de 35 cm de vide : c'est une chute.
    private void RecollerAuSol(float yAvant)
    {
        if (Corps.isGrounded) { ToucherLeSol(); return; }
        float r = Corps.radius * 0.9f;
        Vector3 origine = transform.position + Vector3.up * (r + 0.1f);
        if (Sphere(origine, r, Vector3.down, 0.1f + Reglages.marcheMaximum + 0.06f, out var sol)
            && transform.position.y - sol.point.y <= Reglages.marcheMaximum + 0.05f)
        {
            Corps.Move(Vector3.down * (sol.distance - 0.1f + Corps.skinWidth));
            ToucherLeSol();
            return;
        }
        AuSol = false;
        // La capsule est ronde : elle glisse un peu sur l'arête avant de tomber. La chute se compte depuis le bord.
        HauteurDeDepart = Mathf.Max(yAvant, yAppui);
        VitesseVerticale = 0f;
        QuitteLeSol?.Invoke();
    }

    private void ToucherLeSol()
    {
        AuSol = true;
        tempsSansSol = 0f;
    }

    // Contre un mur, on garde seulement la vitesse qui le longe. Surtout pas relire Corps.velocity :
    // au démarrage, le premier pas est si petit que la vitesse retomberait à zéro.
    private void LongerLeMur(CollisionFlags contacts)
    {
        if (!contreUnMur || (contacts & CollisionFlags.Sides) == 0 || Vector3.Dot(vitesse, normaleDuMur) >= 0f) return;
        vitesse = Vector3.ProjectOnPlane(vitesse, normaleDuMur);
    }

    private void OnControllerColliderHit(ControllerColliderHit touche)
    {
        if (Mathf.Abs(touche.normal.y) > 0.3f) return; // sol, pente ou plafond : pas un mur
        Vector3 normale = new Vector3(touche.normal.x, 0f, touche.normal.z).normalized;
        if (normale == Vector3.zero) return;
        // Une marche assez basse pour monter dessus n'est pas un mur
        if (AuSol && touche.point.y - transform.position.y < Reglages.marcheMaximum * 0.9f
            && !Physics.Raycast(transform.position + Vector3.up * (Reglages.marcheMaximum + 0.03f), -normale, Corps.radius + 0.25f, decor, QueryTriggerInteraction.Ignore)) return;
        if (!contreUnMur || Vector3.Dot(vitesse, normale) < Vector3.Dot(vitesse, normaleDuMur)) { normaleDuMur = normale; PointDuMur = touche.point; }
        contreUnMur = true;
    }

    // ------------------------------------------------------------------
    // Glisser, tomber
    // ------------------------------------------------------------------

    private void Glisser(float dt)
    {
        EnDemiTour = false;
        Vector3 aval = Vector3.ProjectOnPlane(Vector3.down, NormaleDuSol).normalized;
        float acceleration = Reglages.gravite * Mathf.Sin(Vector3.Angle(NormaleDuSol, Vector3.up) * Mathf.Deg2Rad) * 0.7f;
        float v = Mathf.Min(12f, Mathf.Max(0f, Vector3.Dot(vitesse, new Vector3(aval.x, 0f, aval.z).normalized)) + acceleration * dt);
        vitesse = new Vector3(aval.x, 0f, aval.z).normalized * v;
        Rotation = 0f;
        float y = transform.position.y;
        Corps.Move(aval * (v * dt) + Vector3.down * 0.02f);
        RecollerAuSol(y);
    }

    private void Decoller()
    {
        AuSol = false;
        HauteurDeDepart = transform.position.y;
        QuitteLeSol?.Invoke();
    }

    private void Voler(float dt, bool controle = true)
    {
        EnDemiTour = false;
        tempsSansSol += dt;
        Rotation = 0f;
        // Un peu de contrôle en l'air, sans jamais aller plus vite ni faire demi-tour
        if (controle && DirectionVoulue.sqrMagnitude > 0.01f)
        {
            float limite = Mathf.Max(VitesseSol, Reglages.marche.vitesse);
            vitesse = Vector3.ClampMagnitude(vitesse + DirectionVoulue * (Reglages.controleEnLair * FacteurControleEnLair * dt), limite);
        }
        float vy = VitesseVerticale;
        VitesseVerticale = Mathf.Max(vy - Reglages.gravite * dt, -Reglages.vitesseChuteMaximum);
        contreUnMur = false;
        CollisionFlags contacts = Corps.Move(vitesse * dt + Vector3.up * ((vy + VitesseVerticale) * 0.5f * dt));
        HauteurDeDepart = Mathf.Max(HauteurDeDepart, transform.position.y);
        if ((contacts & CollisionFlags.Above) != 0 && VitesseVerticale > 0f) VitesseVerticale = 0f;
        LongerLeMur(contacts);
        if (!Corps.isGrounded || VitesseVerticale > 0f) return;
        float chute = HauteurDeDepart - transform.position.y;
        yAppui = transform.position.y;
        ToucherLeSol();
        VitesseVerticale = 0f;
        Reception?.Invoke(Mathf.Max(0f, chute));
    }
}
