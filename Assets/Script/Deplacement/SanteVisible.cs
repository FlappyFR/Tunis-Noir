using UnityEngine;

/// <summary>
/// La santé se lit sur le corps (docs/DEPLACEMENT.md, partie 13) : à 2 segments ou moins il boite, à 1 segment il garde une main sur sa blessure.
/// Le corps se penche du côté de la jambe malade quand il s'appuie dessus, et la quitte vite. Sa vitesse ne change pas.
/// </summary>
[DefaultExecutionOrder(46)] // après l'animation et la foulée, avant PiedsIK
[RequireComponent(typeof(AnimationCorps), typeof(Squelette), typeof(MainsIK))]
[DisallowMultipleComponent]
public class SanteVisible : MonoBehaviour
{
    [Tooltip("Il boite s'il lui reste ce nombre de segments ou moins.")] [SerializeField] private int segmentsBoite = 2;
    [Tooltip("Main sur la blessure à ce nombre de segments ou moins.")] [SerializeField] private int segmentsMain = 1;
    [Tooltip("Descente du bassin sur la jambe malade, en mètres.")] [SerializeField] private float descente = 0.035f;
    [Tooltip("Inclinaison du bassin et du buste vers la jambe malade, en degrés.")] [SerializeField] private float inclinaison = 5f;

    /// <summary>Il boite, de 0 à 1.</summary>
    public float Boite { get; private set; }
    /// <summary>Jambe malade : 0 gauche, 1 droite.</summary>
    public int Jambe { get; private set; } = 1;
    /// <summary>Main posée sur la blessure : 0 gauche, 1 droite, -1 aucune.</summary>
    public int MainPosee { get; private set; } = -1;

    private AnimationCorps corps;
    private Squelette squelette;
    private MainsIK mains;
    private MoteurDeplacement moteur;
    private GestionnaireEtats etats;
    private Sante sante;
    private PostureTir posture;
    private InventaireArmes inventaire;
    private ArmeAFeu arme;
    private ACouvert couvert;
    private Nage nage;
    private float appui;

    private void Awake()
    {
        corps = GetComponent<AnimationCorps>();
        squelette = GetComponent<Squelette>();
        mains = GetComponent<MainsIK>();
        moteur = GetComponent<MoteurDeplacement>();
        etats = GetComponent<GestionnaireEtats>();
    }

    private void Start()
    {
        sante = GetComponent<Sante>();
        posture = GetComponent<PostureTir>();
        inventaire = GetComponent<InventaireArmes>();
        arme = GetComponent<ArmeAFeu>();
        couvert = GetComponent<ACouvert>();
        nage = GetComponent<Nage>();
    }

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        MainPosee = -1;
        if (sante == null || !squelette.Valide || !squelette.Animator.enabled || dt <= 0f) { Boite = 0f; return; }
        int segments = sante.SegmentsNonVides;
        bool aPied = moteur.enabled && !moteur.Pilote && moteur.AuSol && sante.PointsDeVie > 0f && (nage == null || !nage.EnCours);
        if (Boite <= 0f && segments <= segmentsBoite) Jambe = Random.Range(0, 2);
        Boite = Mathf.MoveTowards(Boite, aPied && segments <= segmentsBoite && corps.GesteEnCours == null && !moteur.EstAccroupi ? 1f : 0f, dt / 0.5f);
        Boiter(dt);
        if (aPied && segments <= segmentsMain) TenirLaBlessure();
    }

    // Appuyé sur la jambe malade, le bassin descend et tout le haut du corps passe au-dessus d'elle. Les pieds restent où l'animation les pose.
    private void Boiter(float dt)
    {
        float malade = corps.PoidsPied(Jambe) * (1f - 0.55f * corps.PoidsPied(1 - Jambe));
        appui = Mathf.Lerp(appui, malade, 1f - Mathf.Exp(-14f * dt));
        float w = Boite * appui * corps.PartEnMarche;
        if (w < 0.002f) return;
        Vector3 cote = transform.right * (Jambe == 0 ? -1f : 1f);
        var pieds = (squelette.Jambes[0].bas.position, squelette.Jambes[1].bas.position);
        var orientations = (squelette.Jambes[0].bas.rotation, squelette.Jambes[1].bas.rotation);
        var genoux = (squelette.Jambes[0].milieu.position - squelette.Jambes[0].haut.position, squelette.Jambes[1].milieu.position - squelette.Jambes[1].haut.position);
        float vite = Mathf.Lerp(1f, 0.6f, Mathf.InverseLerp(2f, 6f, moteur.VitesseSol)), angle = inclinaison * w * vite * (Jambe == 0 ? 1f : -1f);
        squelette.Bassin.position += Vector3.down * (descente * w * vite) + cote * (0.012f * w);
        squelette.Bassin.rotation = Quaternion.AngleAxis(angle * 0.45f, transform.forward) * squelette.Bassin.rotation;
        foreach (var os in squelette.Colonne) os.rotation = Quaternion.AngleAxis(angle * 0.8f / squelette.Colonne.Length, transform.forward) * Quaternion.AngleAxis(3.5f * w / squelette.Colonne.Length, transform.right) * os.rotation;
        for (int c = 0; c < 2; c++)
        {
            Squelette.DeuxOs(squelette.Jambes[c], c == 0 ? pieds.Item1 : pieds.Item2, c == 0 ? genoux.Item1 : genoux.Item2);
            squelette.Jambes[c].bas.rotation = c == 0 ? orientations.Item1 : orientations.Item2;
        }
    }

    // Une main libre appuie sur le flanc, du côté de la jambe malade
    private void TenirLaBlessure()
    {
        if (etats.Corps != null || !etats.HautLibre || moteur.VitesseSol > 4.6f || (arme != null && arme.Occupee) || (couvert != null && couvert.EnCours)) return;
        bool armee = inventaire != null && (inventaire.CaseEnMain != 0 || inventaire.CaseVoulue != 0);
        if (armee && posture != null && posture.Actuelle != Posture.AuRepos) return;
        MainPosee = armee ? 0 : Jambe;
        float s = MainPosee == 0 ? -1f : 1f;
        var os = squelette.Colonne.Length > 0 ? squelette.Colonne[0] : squelette.Bassin;
        // Flanc, juste au-dessus de la hanche, un peu devant
        mains.Reserver(MainPosee);
        mains.PoserSurLeCorps(MainPosee, os, new Vector3(0.125f * s, 0.03f, 0.105f), new Vector3(0.72f * s, 0.05f, 0.7f), new Vector3(-0.72f * s, -0.28f, 0.62f), 1f, 0.45f);
    }
}
