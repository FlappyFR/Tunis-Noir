using System;
using UnityEngine;

/// <summary>Comment une personne est hors de combat.</summary>
public enum Issue
{
    Aucune,
    /// <summary>Vivant, il ne se bat plus.</summary>
    KO,
    /// <summary>À 0 point de vie : un soin peut encore le sauver.</summary>
    Agonie,
    Mort,
}

/// <summary>
/// Santé d'un personnage (joueur, passant, mannequin) ou d'un véhicule.
///
/// Les points de vie sont partagés en segments. Un segment entamé se remplit seul après un moment sans dégâts ;
/// un segment vide reste vide et demande un vrai soin (bandage, pharmacie, infirmier).
///
/// Ce script ne sait ni quelle arme a blessé le personnage, ni comment la vie est affichée :
/// il reçoit un montant déjà calculé (distance et tête comprises) et prévient les autres par des événements.
/// </summary>
[DisallowMultipleComponent]
public class Sante : MonoBehaviour
{
    [Tooltip("Réglages utilisés. Vide = Assets/Resources/Reglages/ReglagesSante.")]
    [SerializeField] private ReglagesSante reglages;
    [Tooltip("Coché : le segment entamé se remplit seul. À décocher pour les mannequins de test et les véhicules.")]
    [SerializeField] private bool seRemplitSeul = true;
    [Tooltip("Points de vie actuels (visible en Play, pour vérifier).")]
    [SerializeField] private float pointsDeVie;

    // Écart toléré : 50,00001 compte comme 50 (sinon le troisième segment paraîtrait entamé)
    private const float Tolerance = 0.0005f;

    /// <summary>La santé a changé : ancienne valeur, nouvelle valeur, plafond.</summary>
    public event Action<float, float, float> SanteChangee;
    /// <summary>Un segment vient de se vider : son numéro (1 = le dernier qui reste, 4 = le premier perdu).</summary>
    public event Action<int> SegmentPerdu;
    /// <summary>Un segment vide vient de recevoir de la vie : son numéro.</summary>
    public event Action<int> SegmentRegagne;
    /// <summary>Entrée (vrai) ou sortie (faux) de l'état critique.</summary>
    public event Action<bool> EtatCritique;
    /// <summary>Hors de combat, une seule fois : le personnage, et l'auteur du dégât (null si inconnu).</summary>
    public event Action<Sante, GameObject> HorsDeCombat;

    private float maximum = -1f;             // -1 : pas encore initialisé
    private float maximumPropre = -1f;       // vie maximale imposée par un script (véhicules)
    private float attente;                   // temps restant avant le remplissage
    private bool critique;
    private float bandage = -1f;             // temps écoulé depuis le début de la pose, -1 = pas de bandage

    public ReglagesSante Reglages => reglages != null ? reglages : ReglagesSante.ParDefaut;
    public float Maximum { get { Initialiser(); return maximum; } }
    public float PointsDeVie { get { Initialiser(); return pointsDeVie; } }
    /// <summary>Vie entre 0 et 1.</summary>
    public float Proportion => Maximum > 0f ? pointsDeVie / maximum : 0f;
    public bool EstHorsDeCombat { get; private set; }

    /// <summary>Comment il est hors de combat. Déjà à jour quand HorsDeCombat est envoyé.</summary>
    public Issue Issue { get; private set; }
    /// <summary>Vrai : à 0 point de vie, il entre en agonie au lieu de mourir (EtatBlesse s'en occupe).</summary>
    public bool EntreEnAgonie { get; set; }
    /// <summary>Il passe du KO à l'agonie, est sauvé, ou meurt après avoir été mis hors de combat. HorsDeCombat, lui, ne part qu'une fois.</summary>
    public event Action<Sante, GameObject> IssueChangee;
    public bool EstCritique => critique;
    /// <summary>Moment du dernier dégât reçu (Time.time).</summary>
    public float DernierDegat { get; private set; } = float.NegativeInfinity;
    /// <summary>Le dernier dégât vient d'une balle. Déjà à jour quand SanteChangee est envoyé.</summary>
    public bool ParBalle { get; private set; }
    public bool SeRemplitSeul { get => seRemplitSeul; set => seRemplitSeul = value; }
    public int NombreDeSegments => Mathf.Max(1, Reglages.nombreDeSegments);
    public float PointsParSegment => Maximum / NombreDeSegments;
    /// <summary>Jusqu'où la vie remonte toute seule.</summary>
    public float Plafond => CalculerPlafond(PointsDeVie, PointsParSegment);
    /// <summary>Nombre de segments qui ne sont pas vides.</summary>
    public int SegmentsNonVides => CompterSegments(PointsDeVie, PointsParSegment);
    /// <summary>Temps restant avant que le remplissage commence, en secondes.</summary>
    public float TempsAvantRemplissage => attente;
    public bool SeRemplitEnCeMoment => seRemplitSeul && !EstHorsDeCombat && attente <= 0f && pointsDeVie < Plafond;

    public bool PoseUnBandage => bandage >= 0f;
    /// <summary>Avancement de la pose du bandage, de 0 à 1.</summary>
    public float ProgressionBandage => bandage < 0f ? 0f : Reglages.dureeBandage <= 0f ? 1f : Mathf.Clamp01(bandage / Reglages.dureeBandage);
    /// <summary>La pose d'un bandage commence.</summary>
    public event Action BandageCommence;
    /// <summary>La pose est finie : vrai si le bandage a servi, faux s'il a été interrompu (il n'est pas perdu).</summary>
    public event Action<bool> BandageFini;

    /// <summary>Plafond du remplissage automatique : arrondi supérieur au segment.</summary>
    public static float CalculerPlafond(float points, float pointsParSegment) => CompterSegments(points, pointsParSegment) * pointsParSegment;

    private static int CompterSegments(float points, float pointsParSegment) =>
        points <= 0f ? 0 : Mathf.Max(1, Mathf.CeilToInt((points - Tolerance) / pointsParSegment));

    private void Awake() => Initialiser();

    // Les autres scripts peuvent lire la santé avant son Awake (ordre des composants)
    private void Initialiser()
    {
        if (maximum > 0f) return;
        maximum = maximumPropre > 0f ? maximumPropre : Mathf.Max(1f, Reglages.pointsDeVieMaximum);
        pointsDeVie = maximum;
    }

    /// <summary>Pour les scripts qui ajoutent Sante eux-mêmes (véhicules) : vie maximale propre et remplissage.</summary>
    public void Configurer(float viePropre, bool remplissageAutomatique)
    {
        maximumPropre = Mathf.Max(1f, viePropre);
        maximum = -1f;
        seRemplitSeul = remplissageAutomatique;
        EstHorsDeCombat = false;
        Issue = Issue.Aucune;
        critique = false;
        Initialiser();
    }

    private void Update() => Avancer(Time.deltaTime);

    /// <summary>Fait avancer le remplissage et le bandage. Appelé à chaque image (et par les tests, avec un temps choisi).</summary>
    public void Avancer(float dt)
    {
        if (EstHorsDeCombat || dt <= 0f) return;

        if (bandage >= 0f)
        {
            bandage += dt;
            if (bandage >= Reglages.dureeBandage) TerminerBandage();
        }

        if (attente > 0f)
        {
            attente -= dt;
            if (attente > 0f) return;
            dt = -attente; // le reste de l'image sert déjà à remplir
            attente = 0f;
        }

        if (!seRemplitSeul) return;
        float plafond = Plafond;
        if (pointsDeVie >= plafond) return;
        float nouvelle = pointsDeVie + Reglages.pointsParSeconde * dt;
        if (nouvelle >= plafond - Tolerance) nouvelle = plafond; // exactement 75, pas 74,9998
        Changer(nouvelle);
    }

    // ------------------------------------------------------------------
    // Dégâts
    // ------------------------------------------------------------------

    /// <summary>Retire un montant déjà calculé (distance et zone comprises). auteur : qui a blessé, si on le sait.</summary>
    public void RecevoirDegats(float montant, GameObject auteur = null, bool balle = false)
    {
        Initialiser();
        if (!(montant > 0f)) return; // « !( > ) » écarte aussi une valeur invalide (NaN)
        ParBalle = balle;
        if (EstHorsDeCombat) { BlesserAuSol(montant, auteur); return; }

        DernierDegat = Time.time;
        attente = Reglages.attenteAvantRemplissage;
        InterrompreBandage();

        float nouvelle = Mathf.Max(0f, pointsDeVie - montant);
        if (nouvelle < Tolerance) nouvelle = 0f;
        // Posé avant les événements : un dégât donné par un abonné ne peut pas envoyer HorsDeCombat une deuxième fois
        bool fini = nouvelle <= 0f;
        if (fini) { EstHorsDeCombat = true; Issue = EntreEnAgonie ? Issue.Agonie : Issue.Mort; }
        Changer(nouvelle);
        if (fini) HorsDeCombat?.Invoke(this, auteur);
    }

    // Déjà hors de combat : une personne KO peut encore perdre de la vie, un nouveau coup pendant l'agonie tue
    private void BlesserAuSol(float montant, GameObject auteur)
    {
        if (Issue == Issue.Agonie) { Tuer(auteur); return; }
        if (Issue != Issue.KO) return;
        DernierDegat = Time.time;
        float nouvelle = Mathf.Max(0f, pointsDeVie - montant);
        if (nouvelle < Tolerance) nouvelle = 0f;
        if (nouvelle <= 0f) Issue = EntreEnAgonie ? Issue.Agonie : Issue.Mort;
        Changer(nouvelle);
        if (nouvelle <= 0f) IssueChangee?.Invoke(this, auteur);
    }

    /// <summary>Mort immédiate, quels que soient les points de vie (crâne, cœur). Achève aussi une personne KO ou en agonie.</summary>
    public void Tuer(GameObject auteur = null)
    {
        Initialiser();
        if (Issue == Issue.Mort) return;
        bool deja = EstHorsDeCombat;
        InterrompreBandage();
        DernierDegat = Time.time;
        EstHorsDeCombat = true;
        Issue = Issue.Mort;
        Changer(0f);
        if (deja) IssueChangee?.Invoke(this, auteur); else HorsDeCombat?.Invoke(this, auteur);
    }

    /// <summary>Vivant, mais il ne se bat plus. Ses points de vie restent ce qu'ils sont.</summary>
    public void MettreKO(GameObject auteur = null)
    {
        Initialiser();
        if (EstHorsDeCombat) return;
        InterrompreBandage();
        EstHorsDeCombat = true;
        Issue = Issue.KO;
        HorsDeCombat?.Invoke(this, auteur);
    }

    /// <summary>Un soin arrive à temps : il ne mourra pas, mais il reste hors de combat.</summary>
    public bool Sauver(float points)
    {
        if (Issue is not (Issue.Agonie or Issue.KO)) return false;
        bool agonisait = Issue == Issue.Agonie;
        Issue = Issue.KO;
        Changer(Mathf.Min(maximum, pointsDeVie + Mathf.Max(1f, points)));
        if (agonisait) IssueChangee?.Invoke(this, null);
        return true;
    }

    // ------------------------------------------------------------------
    // Soins
    // ------------------------------------------------------------------

    /// <summary>Rend des points de vie, sans dépasser le maximum. Sans effet hors de combat.</summary>
    public void Soigner(float points)
    {
        Initialiser();
        if (EstHorsDeCombat || !(points > 0f)) return;
        Changer(Mathf.Min(maximum, pointsDeVie + points));
    }

    public bool PeutPoserUnBandage => !EstHorsDeCombat && !PoseUnBandage && PointsDeVie < Maximum;

    /// <summary>
    /// Commence à poser un bandage. Renvoie faux si c'est impossible (déjà en cours, vie pleine, hors de combat).
    /// Le bandage n'est utilisé qu'à la fin de la pose : voir BandageFini.
    /// </summary>
    public bool PoserUnBandage()
    {
        if (!PeutPoserUnBandage) return false;
        bandage = 0f;
        BandageCommence?.Invoke();
        return true;
    }

    /// <summary>Arrête la pose (dégât, déplacement...). Le bandage n'est pas perdu.</summary>
    public void InterrompreBandage()
    {
        if (bandage < 0f) return;
        bandage = -1f;
        BandageFini?.Invoke(false);
    }

    private void TerminerBandage()
    {
        bandage = -1f;
        Soigner(Reglages.pointsBandage);
        BandageFini?.Invoke(true);
    }

    /// <summary>Soin de la pharmacie (à appeler par la boutique, plus tard).</summary>
    public void SoignerPharmacie() => Soigner(Reglages.pointsPharmacie);

    /// <summary>Soin complet par un infirmier (à appeler par le PNJ, plus tard).</summary>
    public void SoignerInfirmier() => Soigner(Maximum);

    /// <summary>Tout remettre à neuf, même hors de combat (réapparition, réparation, tests).</summary>
    public void RemettreANeuf()
    {
        Initialiser();
        InterrompreBandage();
        EstHorsDeCombat = false;
        Issue = Issue.Aucune;
        attente = 0f;
        DernierDegat = float.NegativeInfinity;
        Changer(maximum);
    }

    // ------------------------------------------------------------------

    private void Changer(float nouvelle)
    {
        float ancienne = pointsDeVie;
        if (nouvelle == ancienne) return;
        float parSegment = PointsParSegment;
        int avant = CompterSegments(ancienne, parSegment), apres = CompterSegments(nouvelle, parSegment);

        pointsDeVie = nouvelle;
        bool etaitCritique = critique;
        critique = nouvelle > 0f && nouvelle <= Reglages.seuilCritique / Reglages.pointsDeVieMaximum * maximum + Tolerance;

        SanteChangee?.Invoke(ancienne, nouvelle, CalculerPlafond(nouvelle, parSegment));
        for (int n = avant; n > apres; n--) SegmentPerdu?.Invoke(n);
        for (int n = avant + 1; n <= apres; n++) SegmentRegagne?.Invoke(n);
        if (critique != etaitCritique) EtatCritique?.Invoke(critique);
    }
}
