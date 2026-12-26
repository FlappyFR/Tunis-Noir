using UnityEngine;

/// <summary>
/// La pose du corps dans l'eau : il s'incline entièrement dans le sens du mouvement, se penche dans les virages, tourne la tête pour respirer,
/// lève les bras en marchant dans l'eau et touche les murs du bout des doigts. Ne déplace jamais le personnage.
/// </summary>
[DefaultExecutionOrder(44)] // après l'animation du corps, avant les pieds, le regard et les mains
[RequireComponent(typeof(Nage), typeof(Squelette), typeof(MainsIK))]
[DisallowMultipleComponent]
public class PoseNage : MonoBehaviour
{
    [Tooltip("Vitesse à laquelle le corps change d'inclinaison, en degrés par seconde : nager, plongeon canard, plongeon en l'air, retour debout.")]
    [SerializeField] private Vector4 vitesses = new Vector4(130f, 240f, 420f, 300f);
    [Tooltip("Il se penche dans les virages, au plus de cet angle.")] [SerializeField] private float roulisMaximum = 28f;
    [Tooltip("Profondeur à partir de laquelle il lève les bras en marchant : la taille, en mètres.")] [SerializeField] private float taille = 0.88f;
    [Tooltip("Sous l'eau, une main touche ce qui est plus près que cela, en mètres.")] [SerializeField] private float portee = 0.5f;

    /// <summary>Inclinaison réelle : 0 = droit, 90 = allongé sur le ventre, 180 = la tête en bas.</summary>
    public float Assiette { get; private set; }
    public float Roulis { get; private set; }
    /// <summary>Part des bras levés en marchant dans l'eau.</summary>
    public float BrasLeves { get; private set; }
    /// <summary>Main posée sur un mur ou sur le fond : 0 gauche, 1 droite, -1 aucune.</summary>
    public int MainAuMur { get; private set; } = -1;
    public bool Tousse => Time.time < finToux;

    private Nage nage;
    private Apnee apnee;
    private MoteurDeplacement moteur;
    private AnimationCorps corps;
    private Squelette squelette;
    private MainsIK mains;
    private InventaireArmes inventaire;
    private float taux, baseVoulue, baseDepart, baseLisse, resteAvant, vitesseRoulis, tete, vitesseTete, tour, vitesseTour;
    private float debutInspiration = -10f, forceInspiration, finToux = -10f, finContact, prochainContact;
    private Vector3 pointContact, normaleContact, doigtsContact;
    private readonly Vector3[] ecarte = new Vector3[4], vitesseEcarte = new Vector3[4];

    private void Awake()
    {
        nage = GetComponent<Nage>();
        moteur = GetComponent<MoteurDeplacement>();
        corps = GetComponent<AnimationCorps>();
        squelette = GetComponent<Squelette>();
        mains = GetComponent<MainsIK>();
    }

    private void Start()
    {
        apnee = GetComponent<Apnee>();
        inventaire = GetComponent<InventaireArmes>();
    }

    /// <summary>Grande inspiration : force de 0 à 1 selon le manque d'air.</summary>
    public void Inspirer(float force) => (debutInspiration, forceInspiration) = (Time.time, Mathf.Clamp01(force));
    public void Tousser(float duree) => finToux = Time.time + duree;

    // Ces animations montrent un corps allongé. Les autres sont droites.
    private static float AngleDuGeste(Geste? g) => g switch
    {
        Geste.Brasse or Geste.Crawl or Geste.NageLente or Geste.NageRapide or Geste.PlongeonCanard => 90f,
        _ => 0f,
    };

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (!squelette.Valide || !squelette.Animator.enabled) { Assiette = taux = Roulis = baseLisse = baseVoulue = baseDepart = BrasLeves = 0f; MainAuMur = -1; nage.CorpsIncline = 0f; return; }
        if (dt <= 0f) return;
        Incliner(dt);
        Tete(dt);
        Buste();
        LeverLesBras(dt);
        RentrerLesMembres(dt);
        ToucherLesMurs();
        if (nage.Etouffe && nage.EnCours && nage.Phase == PhaseNage.Dessous)
            mains.PoserSurLeCorps(1, squelette.Cou != null ? squelette.Cou : squelette.Tete, new Vector3(0.02f, 0.02f, 0.09f), new Vector3(0.1f, 0f, 1f), new Vector3(-1f, 0.35f, 0f), 1f, 0.35f);
    }

    private void Incliner(float dt)
    {
        float max = nage.EnPlongeon ? vitesses.z : !nage.EnCours ? vitesses.w : nage.Phase == PhaseNage.Canard ? vitesses.y : vitesses.x;
        float ecart = nage.AssietteVoulue - Assiette;
        taux = Mathf.MoveTowards(taux, Mathf.Clamp(ecart * 6f, -max, max), max * 8f * dt);
        Assiette = Mathf.Abs(taux * dt) >= Mathf.Abs(ecart) && Mathf.Sign(taux) == Mathf.Sign(ecart) ? nage.AssietteVoulue : Assiette + taux * dt;
        nage.CorpsIncline = Assiette;

        // Le raccord d'animation fait déjà passer le corps de droit à allongé : ici, on n'ajoute que ce qui manque pour avoir l'angle réel
        float b = AngleDuGeste(corps.GesteEnCours);
        float reste = corps.ResteDuRaccord;
        if (b != baseVoulue || reste > resteAvant + 0.001f) (baseDepart, baseVoulue) = (baseLisse, b); // un nouveau raccord part de l'angle actuel
        resteAvant = reste;
        baseLisse = Mathf.Lerp(baseVoulue, baseDepart, reste);
        if (baseVoulue == 0f && baseLisse < 0.5f) baseLisse = 0f;

        float penche = Assiette > 45f && nage.EnCours ? Mathf.Clamp(-nage.Rotation * 0.24f, -roulisMaximum, roulisMaximum) : 0f;
        Roulis = Mathf.SmoothDamp(Roulis, penche, ref vitesseRoulis, 0.25f, float.PositiveInfinity, dt);
        float applique = Assiette - baseLisse;
        if (Mathf.Abs(applique) < 0.05f && Mathf.Abs(Roulis) < 0.05f) return;
        squelette.Bassin.rotation = Quaternion.AngleAxis(Roulis, nage.Axe(Assiette)) * Quaternion.AngleAxis(applique, transform.right) * squelette.Bassin.rotation;
    }

    private void Tete(float dt)
    {
        float voulue = 0f, cote = 0f;
        if (nage.EnCours)
        {
            bool allonge = Assiette > 45f;
            if (nage.Phase == PhaseNage.Dessous) voulue = apnee != null && apnee.CherchLaSurface ? (allonge ? 52f : 34f) : allonge ? 20f : 6f;
            else if (nage.Phase == PhaseNage.Surface && allonge)
            {
                voulue = corps.GesteEnCours == Geste.Brasse ? 12f : 4f;
                // Crawl : il respire du côté du bras qui revient, une fois par cycle
                if (corps.GesteEnCours == Geste.Crawl && corps.DureeDuGeste > 0.1f)
                {
                    float p = Mathf.Repeat(corps.TempsDuGeste / corps.DureeDuGeste - 0.74f, 1f);
                    cote = p < 0.36f ? Mathf.Sin(p / 0.36f * Mathf.PI) * 62f : 0f;
                }
            }
        }
        tete = Mathf.SmoothDamp(tete, voulue, ref vitesseTete, 0.22f, float.PositiveInfinity, dt);
        tour = Mathf.SmoothDamp(tour, cote, ref vitesseTour, 0.05f, float.PositiveInfinity, dt);
        if (Mathf.Abs(tete) < 0.1f && Mathf.Abs(tour) < 0.1f) return;
        Quaternion r = Quaternion.AngleAxis(-tour, nage.Axe(Assiette)) * Quaternion.AngleAxis(-tete, transform.right);
        TournerLaTete(r);
    }

    private void TournerLaTete(Quaternion r)
    {
        Quaternion t = r * squelette.Tete.rotation;
        if (squelette.Cou != null) squelette.Cou.rotation = Quaternion.Slerp(Quaternion.identity, r, 0.45f) * squelette.Cou.rotation;
        squelette.Tete.rotation = t;
    }

    // Inspiration, toux, spasmes : tout le buste travaille
    private void Buste()
    {
        float flexion = 0f, t = (Time.time - debutInspiration) / 0.95f;
        if (t >= 0f && t < 1f) flexion -= Mathf.Sin(Mathf.Pow(t, 0.7f) * Mathf.PI) * Mathf.Lerp(4f, 15f, forceInspiration);
        if (Tousse) flexion += Secousse(Mathf.Repeat(finToux - Time.time, 0.52f) / 0.52f) * 13f;
        if (nage.Etouffe && nage.EnCours) flexion += Secousse(Mathf.Repeat(Time.time, 0.8f) / 0.8f) * 16f;
        if (Mathf.Abs(flexion) < 0.05f) return;
        foreach (var o in squelette.Colonne) o.rotation = Quaternion.AngleAxis(flexion / squelette.Colonne.Length, transform.right) * o.rotation;
        TournerLaTete(Quaternion.AngleAxis(flexion * 0.9f, transform.right));
    }

    private static float Secousse(float p) => p < 0.18f ? Mathf.SmoothStep(0f, 1f, p / 0.18f) : Mathf.SmoothStep(1f, 0f, (p - 0.18f) / 0.6f);

    // De l'eau jusqu'à la taille : les bras restent au-dessus, et se balancent un peu
    private void LeverLesBras(float dt)
    {
        bool leve = moteur.enabled && !moteur.Pilote && moteur.AuSol && nage.Profondeur > taille && corps.GesteEnCours == null && (inventaire == null || inventaire.CaseEnMain == 0);
        BrasLeves = Mathf.MoveTowards(BrasLeves, leve ? 1f : 0f, dt / 0.6f);
        if (BrasLeves <= 0f || nage.Eau == null) return;
        float w = Mathf.SmoothStep(0f, 1f, BrasLeves), elan = Mathf.Clamp01(moteur.VitesseSol / 0.6f);
        for (int c = 0; c < 2; c++)
        {
            var b = squelette.Bras[c];
            Quaternion bas = b.bas.rotation;
            Vector3 dehors = transform.right * (c == 0 ? -1f : 1f);
            float pas = Mathf.Clamp(Vector3.Dot(squelette.Jambes[1 - c].bas.position - squelette.Bassin.position, transform.forward), -0.35f, 0.35f) * 0.3f * elan;
            Vector3 cible = b.haut.position + dehors * (b.longueur * 0.52f) + transform.forward * (b.longueur * 0.42f + pas);
            // Dans l'eau jusqu'aux épaules, elles restent posées à la surface
            cible.y = Mathf.Clamp(nage.Eau.Surface + 0.14f + Mathf.Abs(pas) * 0.3f, b.haut.position.y - b.longueur * 0.45f, b.haut.position.y + 0.12f);
            Quaternion h = b.haut.rotation, m = b.milieu.rotation;
            Squelette.DeuxOsDirect(b, cible, -Vector3.up + dehors * 0.8f - transform.forward * 0.4f, 0.97f);
            Quaternion main = b.milieu.rotation * Quaternion.Inverse(b.reposMilieu) * b.reposBas;
            b.haut.rotation = Quaternion.Slerp(h, b.haut.rotation, w);
            b.milieu.rotation = Quaternion.Slerp(m, b.milieu.rotation, w);
            b.bas.rotation = Quaternion.Slerp(bas, main, w);
        }
    }

    // Dans un passage étroit, les gestes de nage sont plus petits : ni les mains ni les pieds n'entrent dans les parois
    private void RentrerLesMembres(float dt)
    {
        bool nage_ = nage.EnCours && Assiette > 30f;
        for (int i = 0; i < 4; i++)
        {
            var b = i < 2 ? squelette.Bras[i] : squelette.Jambes[i - 2];
            Vector3 voulu = Vector3.zero;
            if (nage_)
            {
                Vector3 depart = b.haut.position, bout = b.bas.position + (b.bas.position - b.milieu.position).normalized * (i < 2 ? 0.17f : 0.1f), d = bout - depart;
                float l = d.magnitude;
                if (l > 0.05f && moteur.Rayon(depart, d / l, l + 0.06f, out var h))
                {
                    float dedans = Vector3.Dot(h.point - bout, h.normal) + 0.05f;
                    if (dedans > 0f) voulu = h.normal * dedans;
                }
            }
            ecarte[i] = Vector3.SmoothDamp(ecarte[i], voulu, ref vitesseEcarte[i], voulu.sqrMagnitude > ecarte[i].sqrMagnitude ? 0.03f : 0.12f, float.PositiveInfinity, dt);
            if (ecarte[i].sqrMagnitude < 1e-5f) continue;
            Quaternion bas = b.bas.rotation;
            Vector3 coude = b.milieu.position - (b.haut.position + b.bas.position) * 0.5f;
            Squelette.DeuxOsDirect(b, b.bas.position + ecarte[i], coude.sqrMagnitude > 1e-4f ? coude : nage.Axe(Assiette), 0.99f);
            b.bas.rotation = bas;
        }
    }

    // Sous l'eau, tout près d'un mur ou du fond : une main vient le toucher et repousse légèrement le corps
    private void ToucherLesMurs()
    {
        bool possible = nage.EnCours && nage.Phase == PhaseNage.Dessous && !nage.Etouffe;
        if (MainAuMur >= 0)
        {
            Vector3 epaule = squelette.Bras[MainAuMur].haut.position;
            if (!possible || Time.time > finContact || Vector3.Distance(epaule, pointContact) > squelette.Bras[MainAuMur].longueur * 1.08f) { MainAuMur = -1; prochainContact = Time.time + 1.1f; }
            else { mains.Poser(MainAuMur, pointContact, normaleContact, doigtsContact, 1f, 0.22f, Doigts.Ouverts); return; }
        }
        if (!possible || Time.time < prochainContact || nage.Vitesse.magnitude > 1.8f) return;
        Vector3 axe = nage.Axe(Assiette), ventre = Quaternion.AngleAxis(Assiette, transform.right) * transform.forward;
        float mieux = Mathf.Min(portee + 0.12f, squelette.Bras[0].longueur * 1.04f); // jamais plus loin que le bras
        for (int c = 0; c < 2; c++)
        {
            Vector3 epaule = squelette.Bras[c].haut.position, dehors = transform.right * (c == 0 ? -1f : 1f);
            for (int i = 0; i < 3; i++)
            {
                Vector3 d = i == 0 ? ventre : i == 1 ? dehors : (dehors + ventre).normalized;
                if (!moteur.Rayon(epaule, (d + axe * 0.35f).normalized, mieux, out var h) || h.distance < 0.12f) continue;
                mieux = h.distance;
                (MainAuMur, pointContact, normaleContact) = (c, h.point, h.normal);
                doigtsContact = axe;
            }
        }
        if (MainAuMur < 0) return;
        finContact = Time.time + 0.55f;
        nage.Repousser(normaleContact);
    }
}
