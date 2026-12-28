using System;
using UnityEngine;

/// <summary>
/// Suspendu à un bord, bras tendus (docs/DEPLACEMENT.md, partie 4) : attendre, se déplacer de côté main après main, remonter, lâcher.
/// Le souffle baisse ; à 0, les doigts glissent et il a 1,5 s pour remonter. Descendre et RattrapageBord y mènent.
/// </summary>
[DefaultExecutionOrder(-7)]
[RequireComponent(typeof(DetecteurObstacle), typeof(GestionnaireEtats), typeof(PrisesAuBord))]
[DisallowMultipleComponent]
public class Suspension : MonoBehaviour
{
    [Tooltip("Longueur du corps, bras tendus : des pieds au bord, en mètres.")] [SerializeField] private float longueurDuCorps = 2.1f;
    [Tooltip("Distance entre le corps et le mur, en mètres.")] public float distanceAuMur = 0.32f;
    [Tooltip("Vitesse de côté, en m/s.")] [SerializeField] private float vitesseDeCote = 0.5f;
    [Tooltip("Souffle perdu par seconde.")] [SerializeField] private float souffle = -4f;
    [Tooltip("Temps pour remonter quand les doigts glissent, en secondes.")] [SerializeField] private float dureeGlisse = 1.5f;

    /// <summary>Il vient d'attraper un bord et y reste suspendu.</summary>
    public event Action BordAttrape;

    public bool EnCours => etat.EnCours;
    public bool Glisse => etat.EnCours && glisse > 0f;
    public Bord Bord => bord;
    /// <summary>Distance entre le bord et les pieds quand il pend, en mètres.</summary>
    public float Portee => longueurDuCorps;
    /// <summary>Hauteur du dernier bord lâché : le suivant doit être au moins 1 m plus bas.</summary>
    public float DernierBordLache { get; private set; } = float.PositiveInfinity;

    private MoteurDeplacement moteur;
    private GestionnaireEtats etats;
    private AnimationCorps corps;
    private DetecteurObstacle detecteur;
    private PrisesAuBord prises;
    private Grimper grimper;
    private Saut saut;
    private Regard regard;
    private Etat etat;
    private Bord bord;
    private readonly Vector3[] tenues = new Vector3[2], departs = new Vector3[2];
    private readonly float[] pas = { 1f, 1f };
    private float glisse, vitesse, sol;
    private float mouille = 1f, prise;
    private bool lachee;
    private ThirdPersonController personnage;
    private CommandesJoueur commandes;

    private void Awake()
    {
        moteur = GetComponent<MoteurDeplacement>();
        etats = GetComponent<GestionnaireEtats>();
        corps = GetComponent<AnimationCorps>();
        detecteur = GetComponent<DetecteurObstacle>();
        prises = GetComponent<PrisesAuBord>();
        saut = GetComponent<Saut>();
        personnage = GetComponent<ThirdPersonController>();
        commandes = GetComponent<CommandesJoueur>();
        regard = GetComponent<Regard>();
        etat = new Etat("Suspendu", Priorites.Suspendu) { PiloteLeCorps = true, PrendLeHaut = true, IK = new Poids(0f, 0.7f, 1f, 0f), Fin = Finir };
    }

    private void Start() => grimper = GetComponent<Grimper>();

    /// <summary>Place du corps pendu à ce bord. Les pieds ne passent jamais sous le sol.</summary>
    public Vector3 Place(in Bord b)
    {
        Vector3 p = b.point + b.normale * distanceAuMur;
        p.y = b.point.y - longueurDuCorps;
        if (moteur.Rayon(b.point + b.normale * distanceAuMur + Vector3.up * -0.05f, Vector3.down, longueurDuCorps, out var s)) p.y = Mathf.Max(p.y, s.point.y);
        return p;
    }

    /// <summary>Il pend à ce bord, les mains déjà posées sur ces deux points.</summary>
    public bool Commencer(in Bord b, Vector3 gauche, Vector3 droite)
    {
        if (!etats.Demander(etat)) return false;
        bord = b;
        (tenues[0], tenues[1], pas[0], pas[1]) = (gauche, droite, 1f, 1f);
        glisse = vitesse = 0f;
        mouille = CorpsMeteo.Bord(b.point); prise = 0f;
        lachee = false;
        saut.Oublier();
        moteur.QuitterLeSol(); // il ne touche plus le sol, mais il ne tombe pas : l'état tient le corps
        moteur.Souffle.ParSeconde = souffle * mouille;
        if (corps.GesteEnCours != Geste.SuspenduAttente) corps.Jouer(Geste.SuspenduAttente, 0.25f);
        BordAttrape?.Invoke();
        return true;
    }

    /// <summary>Touche de saut : il remonte, s'il y a la place en haut.</summary>
    public bool Remonter() => etat.EnCours && grimper.Remonter(Ici(), false);

    private Bord Ici() { var b = bord; b.point.y = bord.point.y; return b; }

    /// <summary>Touche « s'accroupir » ou B : il se laisse tomber.</summary>
    public void Lacher()
    {
        if (!etat.EnCours) return;
        lachee = true;
        etats.Terminer(etat);
    }

    private void Finir(bool interrompu)
    {
        moteur.Souffle.ParSeconde = 0f;
        // Remplacé par « remonter » : le geste suivant prend le relais. Sinon, il tombe d'ici.
        if (interrompu && !lachee) return;
        Tomber();
    }

    /// <summary>Tombe depuis la place actuelle. La chute se compte depuis les pieds.</summary>
    public void Tomber()
    {
        DernierBordLache = bord.trouve ? bord.point.y : DernierBordLache;
        moteur.QuitterLeSol();
        moteur.ImposerVitesse(bord.normale * 0.05f); // tout droit : le bord d'en dessous reste à portée
        corps.Jouer(Geste.SautEnLair, 0.2f);
    }

    /// <summary>Un bord vient d'être lâché par un autre geste (descente).</summary>
    public void Retenir(in Bord b) => bord = b;

    private void Update()
    {
        if (moteur.AuSol && !moteur.Pilote) DernierBordLache = float.PositiveInfinity;
        if (!etat.EnCours) return;
        float dt = Time.deltaTime;
        moteur.Souffle.ParSeconde = souffle * mouille;
        prise += dt;
        if (regard != null && moteur.DirectionVoulue.sqrMagnitude < 0.01f) regard.Attirer(4, bord.point + Vector3.up * 0.3f, 0.2f);

        // Plus de souffle : les doigts glissent
        if (moteur.Souffle.Valeur <= 0f)
        {
            if (glisse <= 0f) corps.Jouer(Geste.DoigtsGlissent, 0.2f);
            glisse += dt;
            if (glisse >= dureeGlisse) { Lacher(); return; }
        }

        DeCote(dt);
        Vector3 place = Place(bord);
        place.y -= glisse > 0f ? 0.03f * Mathf.Clamp01(glisse / dureeGlisse) : 0f;
        if (mouille > 1f && prise < 0.7f) place.y -= 0.025f * Mathf.Sin(prise / 0.7f * Mathf.PI); // bord mouillé : les doigts glissent un peu, puis tiennent
        transform.SetPositionAndRotation(Vector3.MoveTowards(transform.position, place, 1.5f * dt), Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(-bord.normale), 240f * dt));
        Mains(dt);
        prises.Mur(bord, true);
        if (personnage != null && personnage.CameraPied != null) personnage.CameraPied.ResterDevant(bord.normale);
    }

    private void DeCote(float dt)
    {
        // Le joueur : droite du stick = sa droite, où que regarde la caméra. Un PNJ : une direction du monde.
        float voulu = commandes != null && commandes.isActiveAndEnabled ? commandes.Stick.x : Vector3.Dot(moteur.DirectionVoulue, bord.Droite);
        voulu = Mathf.Abs(voulu) > 0.4f && glisse <= 0f ? Mathf.Sign(voulu) * vitesseDeCote : 0f;
        // Le bord s'arrête : la main la plus avancée doit encore le trouver
        if (voulu != 0f && !detecteur.Suite(bord, Mathf.Sign(voulu) * (prises.demiEcart + 0.1f), out _)) voulu = 0f;
        // Un obstacle à côté du corps
        if (voulu != 0f && moteur.Rayon(transform.position + Vector3.up * 1.1f, bord.Droite * Mathf.Sign(voulu), 0.45f, out _)) voulu = 0f;
        vitesse = Mathf.MoveTowards(vitesse, voulu, 2.5f * dt);
        if (Mathf.Abs(vitesse) < 0.001f) return;
        if (detecteur.Suite(bord, vitesse * dt, out var suivant)) bord = suivant; else vitesse = 0f;
    }

    // Une main après l'autre : elle reste collée au bord jusqu'à ce que le corps l'ait dépassée
    private void Mains(float dt)
    {
        for (int c = 0; c < 2; c++)
        {
            float cote = (c == 0 ? -1f : 1f) * prises.demiEcart, avance = Mathf.Abs(vitesse) > 0.02f ? Mathf.Sign(vitesse) * 0.11f : 0f;
            Vector3 ideal = bord.point + bord.Droite * (cote + avance);
            float loin = Vector3.Dot(ideal - tenues[c], bord.Droite);
            bool enPas = pas[c] < 1f, autreLibre = pas[1 - c] >= 1f;
            if (!enPas && autreLibre && Mathf.Abs(loin) > (vitesse != 0f ? 0.2f : 0.07f) && Mathf.Abs(loin) >= Mathf.Abs(Vector3.Dot(bord.point + bord.Droite * (-cote + avance) - tenues[1 - c], bord.Droite)) - 0.001f)
            {
                departs[c] = tenues[c];
                pas[c] = 0f;
                enPas = true;
            }
            if (enPas)
            {
                pas[c] = Mathf.Min(1f, pas[c] + dt / 0.24f);
                if (detecteur.Main(bord, cote + avance, out Vector3 but))
                {
                    float s = Mathf.SmoothStep(0f, 1f, pas[c]);
                    tenues[c] = Vector3.Lerp(departs[c], but, s) + (bord.normale * 0.02f + Vector3.up * 0.05f) * Mathf.Sin(pas[c] * Mathf.PI);
                }
            }
            prises.Tenir(c, tenues[c], 1f, 0.1f);
        }
    }

    /// <summary>Une main est en train de changer de place (tests).</summary>
    public bool MainEnPas(int c) => pas[c] < 1f;
}
