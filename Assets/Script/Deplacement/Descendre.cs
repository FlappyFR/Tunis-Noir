using UnityEngine;

/// <summary>
/// Descendre d'un bord en marchant (docs/DEPLACEMENT.md, partie 4) : il pousse vers le vide 0,15 s et descend tout seul, avec le bon geste.
/// À partir du trot, il tombe. En visée ou au jugé, il s'arrête au bord. Longer un bord ne déclenche jamais rien.
/// </summary>
[DefaultExecutionOrder(-7)] // après les commandes, avant le moteur
[RequireComponent(typeof(DetecteurObstacle), typeof(GestionnaireEtats), typeof(PrisesAuBord))]
[DisallowMultipleComponent]
public class Descendre : MonoBehaviour
{
    [Header("Profondeurs du vide (mètres)")]
    [SerializeField] private float videMain = 1f;
    [SerializeField] private float videAssis = 1.6f, videLache = 4f;
    [Header("Durées (secondes)")]
    [SerializeField] private float dureeMain = 0.7f;
    [SerializeField] private float dureeAssis = 1f, dureeSuspendre = 1.65f;
    [Header("Déclenchement")]
    [Tooltip("Temps pendant lequel il doit pousser vers le vide, en secondes.")] [SerializeField] private float delai = 0.15f;
    [Tooltip("Angle maximal entre la marche et le vide, en degrés.")] [SerializeField] private float angleMaximum = 45f;

    public bool EnCours => etat.EnCours;
    public Geste Actuel { get; private set; }
    /// <summary>Il est retenu au bord parce qu'il tient son arme levée.</summary>
    public bool RetenuAuBord { get; private set; }

    private MoteurDeplacement moteur;
    private GestionnaireEtats etats;
    private AnimationCorps corps;
    private DetecteurObstacle detecteur;
    private PrisesAuBord prises;
    private ThirdPersonController personnage;
    private Suspension suspension;
    private MonterEchelle monteur;
    private Echelle echelle;
    private Etat etat;
    private Bord bord;
    private readonly TrajetAuBord trajet = new TrajetAuBord();
    private readonly Vector3[] tenues = new Vector3[2];
    private readonly bool[] tenable = new bool[2];
    private MesuresClip mesures;
    private float pousse, vitesse, arrivee;
    private bool suspendu, resteSuspendu;

    private void Awake()
    {
        moteur = GetComponent<MoteurDeplacement>();
        etats = GetComponent<GestionnaireEtats>();
        corps = GetComponent<AnimationCorps>();
        detecteur = GetComponent<DetecteurObstacle>();
        prises = GetComponent<PrisesAuBord>();
        personnage = GetComponent<ThirdPersonController>();
        suspension = GetComponent<Suspension>();
        monteur = GetComponent<MonterEchelle>();
        etat = new Etat("Descendre", Priorites.Geste) { PiloteLeCorps = true, PrendLeHaut = true, IK = new Poids(0f, 0.4f, 1f, 0f), PartEngagee = 0.9f, Fin = Finir };
    }

    private void Update()
    {
        if (etat.EnCours) { Avancer(); return; }
        RetenuAuBord = false;
        if (!moteur.enabled || moteur.Pilote || !moteur.AuSol || moteur.Glisse || etats.Corps != null || moteur.DirectionVoulue.sqrMagnitude < 0.01f) { pousse = 0f; return; }
        bool marche = moteur.AllureVoulue == Allure.Marche || (moteur.EstAccroupi && moteur.AllureVoulue != Allure.Sprint);
        bool arme = personnage != null && (personnage.AuPas || personnage.FaceALaCamera);
        if (!arme && (!marche || moteur.VitesseSol > 2.2f)) { pousse = 0f; return; }
        Vector3 vers = moteur.DirectionVoulue.normalized;
        if (!detecteur.MesurerLeVide(vers, out Bord b)) { pousse = 0f; return; }
        float distance = Vector3.Dot(b.point - transform.position, b.normale);
        if (arme) { Retenir(b, distance); return; }
        if (Vector3.Angle(vers, b.normale) > angleMaximum) { pousse = 0f; return; }
        pousse += Time.deltaTime;
        if (pousse < delai) return;
        pousse = 0f;
        Commencer(b);
    }

    // Arme levée : on ne lâche pas son arme par accident, il s'arrête au bord et peut le longer
    private void Retenir(in Bord b, float distance)
    {
        if (distance > 0.05f + moteur.VitesseSol * 0.12f) return;
        RetenuAuBord = true;
        Vector3 d = moteur.DirectionVoulue;
        float dehors = Vector3.Dot(d, b.normale);
        if (dehors <= 0f) return;
        moteur.Ordonner(d - b.normale * dehors, moteur.AllureVoulue);
        float v = Vector3.Dot(moteur.Vitesse, b.normale);
        if (v > 0f) moteur.ImposerVitesse(moteur.Vitesse - b.normale * v);
    }

    private bool Commencer(in Bord b)
    {
        bool eau = b.eau;
        // Une échelle arrive ici : il se retourne et la prend, quelle que soit la hauteur
        var e = b.vide > videMain ? Echelle.AuBord(b) : null;
        Geste g = e != null ? Geste.DescendreSuspendre : eau || (b.vide > videMain && b.vide <= videAssis) ? Geste.DescendreAssis : b.vide <= videMain ? Geste.DescendreMain : Geste.DescendreSuspendre;
        var m = corps.Catalogue.De(g)?.mesures;
        if (m == null || !m.AUnBord) return false;
        suspendu = g == Geste.DescendreSuspendre;
        resteSuspendu = b.vide > videLache;
        // Place en bas, ou le long du mur
        Vector3 enBas = e != null ? e.A(0f) + e.Normale * 0.42f : b.point + b.normale * 0.42f;
        arrivee = suspendu ? Mathf.Max(suspension.Place(b).y, b.point.y - b.vide) : b.point.y - b.vide;
        if (eau && e == null) arrivee = Mathf.Max(arrivee, b.surface - 1.2f); // il se laisse glisser dans l'eau
        if (!moteur.PlaceLibre(new Vector3(enBas.x, arrivee, enBas.z), suspendu ? moteur.Reglages.hauteurDebout : moteur.Reglages.hauteurAccroupi)) return false;
        etat.Duree = g == Geste.DescendreMain ? dureeMain : g == Geste.DescendreAssis ? dureeAssis : dureeSuspendre;
        etat.PartEngagee = suspendu ? 2f : 0.9f; // 2 : jusqu'au bout, même s'il pousse encore le stick
        if (!etats.Demander(etat)) return false;
        (bord, mesures, Actuel, echelle) = (b, m, g, e);
        vitesse = m.duree / etat.Duree;
        // Pour s'asseoir, les mains sont de chaque côté du corps. En se retournant, la gauche et la droite échangent leur place.
        var vuDuMur = b;
        for (int c = 0; c < 2; c++)
        {
            float cote = (c == 0 ? -1f : 1f) * (g == Geste.DescendreAssis ? 0.34f : prises.demiEcart) * (suspendu ? 1f : -1f);
            tenable[c] = detecteur.Main(vuDuMur, cote, out tenues[c]);
        }
        if (moteur.EstAccroupi) moteur.AccroupiVoulu = false;
        moteur.ChangerHauteur(moteur.Reglages.hauteurDebout);
        trajet.Commencer(transform, moteur.Vitesse, m, b, b.normale, arrivee, 0f, m.duree, vitesse, 0.2f);
        corps.Jouer(g, 0.18f, vitesse, 0f);
        return true;
    }

    private void Avancer()
    {
        float t = Mathf.Min(mesures.duree, etat.Temps * vitesse);
        if (corps.GesteEnCours == Actuel) { corps.VitesseDuGeste = 0f; corps.TempsDuGeste = Mathf.Min(t, mesures.duree - 0.0001f); }
        var (p, r) = trajet.A(t);
        transform.SetPositionAndRotation(p, r);
        for (int c = 0; c < 2; c++)
        {
            Vector2 quand = c == 0 ? mesures.mainGauche : mesures.mainDroite;
            if (tenable[c] && quand.y > quand.x && t >= quand.x && t <= quand.y) prises.Tenir(c, tenues[c], 1f, 0.12f, suspendu ? 0.08f : Actuel == Geste.DescendreMain ? 0.32f : 0.2f);
        }
        prises.Mur(bord, suspendu && t > mesures.duree * 0.8f);
        if (suspendu && personnage != null && personnage.CameraPied != null) personnage.CameraPied.ResterDevant(bord.normale);
        if (etat.Progression < 0.9999f) return;
        etats.Terminer(etat);
        if (!suspendu) return;
        if (echelle != null && (monteur != null || TryGetComponent(out monteur)) && monteur.Commencer(echelle, true)) return;
        // Suspendu : il reste là, ou se lâche si le sol est proche
        if (!suspension.Commencer(bord, tenues[0], tenues[1])) { suspension.Retenir(bord); suspension.Tomber(); }
        else if (!resteSuspendu) suspension.Lacher();
    }

    private void Finir(bool interrompu)
    {
        if (interrompu)
        {
            corps.FinirLeGeste(0.15f);
            if (transform.position.y > arrivee + 0.1f) { suspension.Retenir(bord); moteur.QuitterLeSol(); }
            return;
        }
        if (suspendu) return;
        corps.FinirLeGeste(0.25f);
        if (bord.eau) { moteur.QuitterLeSol(); return; }
        moteur.SePoser();
        if (moteur.DirectionVoulue.sqrMagnitude > 0.01f) moteur.ImposerVitesse(transform.forward * 1.2f);
    }

    /// <summary>20 points de dégâts ou plus : il lâche prise.</summary>
    public void LacherPrise() { if (etat.EnCours) etats.Interrompre(etat); }
}
