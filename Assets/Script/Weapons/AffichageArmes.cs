using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Réticule, munitions et message « ramasser ». Affichage seulement.
///
/// Réticule : au repos, un simple point discret ; au jugé, il s'ouvre et se ferme selon le bloom réel ;
/// en visée, il se resserre. Les balles tombent toujours à l'intérieur des quatre traits.
/// </summary>
[RequireComponent(typeof(InventaireArmes), typeof(ArmeAFeu), typeof(BloomEtRecul))]
[DisallowMultipleComponent]
public class AffichageArmes : MonoBehaviour
{
    [Header("Réticule")]
    [SerializeField] private Color couleurReticule = new Color(1f, 1f, 1f, 0.85f);
    [Tooltip("Opacité du point quand l'arme est au repos.")]
    [Range(0f, 1f)] [SerializeField] private float opaciteAuRepos = 0.35f;
    [Tooltip("Longueur et épaisseur des traits, en pixels pour un écran de 1080 de haut.")]
    [SerializeField] private Vector2 tailleTraits = new Vector2(8f, 2f);
    [Tooltip("Coché : les traits s'écartent brièvement en croix quand une balle touche quelqu'un.")]
    [SerializeField] private bool marqueurDeTouche = true;

    [Header("Munitions")]
    [Tooltip("Affiche les munitions en bas à droite quand une arme est en main.")]
    [SerializeField] private bool afficherMunitions = true;

    private InventaireArmes inventaire;
    private SoignerBlesse soin;
    private DeboucherEgout egout;
    private AuDistributeur billets;
    private ChutDansLaRue chut;
    private ArmeAFeu arme;
    private PostureTir posture;
    private BloomEtRecul bloom;
    private RoueDesArmes roue;
    private Camera vue;

    private RectTransform racine, croix;
    private Image point;
    private CanvasGroup groupeTraits, groupeTouche;
    private readonly RectTransform[] traits = new RectTransform[4];
    private Text munitions, message;
    private float ecartAffiche = 10f, ouverture, finTouche, opacitePoint;
    private bool toucheFinale;
    private string messageAffiche = "";

    private void Awake()
    {
        inventaire = GetComponent<InventaireArmes>();
        arme = GetComponent<ArmeAFeu>();
        posture = GetComponent<PostureTir>();
        bloom = GetComponent<BloomEtRecul>();
        Construire();
    }

    private void Start() => roue = GetComponent<RoueDesArmes>();

    private void OnEnable()
    {
        arme.MunitionsChangees += EcrireMunitions;
        inventaire.ArmeChangee += EcrireMunitions;
        inventaire.ContenuChange += EcrireMunitions;
        arme.Tir += SurTir;
        if (racine != null) racine.gameObject.SetActive(true);
        EcrireMunitions();
    }

    private void OnDisable()
    {
        arme.MunitionsChangees -= EcrireMunitions;
        inventaire.ArmeChangee -= EcrireMunitions;
        inventaire.ContenuChange -= EcrireMunitions;
        arme.Tir -= SurTir;
        if (racine != null) racine.gameObject.SetActive(false);
    }

    private void OnDestroy() { if (racine != null) Destroy(racine.gameObject); }

    private void Construire()
    {
        var milieu = new Vector2(0.5f, 0.5f);
        racine = InterfaceJeu.Etendre(InterfaceJeu.Cadre("Armes", InterfaceJeu.Racine, milieu, Vector2.zero, Vector2.zero));
        var ombre = new Color(0f, 0f, 0f, 0.45f);

        croix = InterfaceJeu.Cadre("Réticule", racine, milieu, Vector2.zero, Vector2.zero);
        var contour = InterfaceJeu.Rectangle("Point", croix, milieu, Vector2.zero, Vector2.one * 5.5f, couleurReticule);
        contour.sprite = InterfaceJeu.Rond;
        point = contour;
        groupeTraits = InterfaceJeu.Cadre("Traits", croix, milieu, Vector2.zero, Vector2.zero).gameObject.AddComponent<CanvasGroup>();
        for (int i = 0; i < 4; i++)
        {
            bool horizontal = i < 2;
            Vector2 taille = horizontal ? tailleTraits : new Vector2(tailleTraits.y, tailleTraits.x);
            var fond = InterfaceJeu.Rectangle("Trait " + i, groupeTraits.transform, milieu, Vector2.zero, taille + Vector2.one * 2f, ombre);
            InterfaceJeu.Rectangle("Clair", fond.transform, milieu, Vector2.zero, taille, couleurReticule);
            traits[i] = fond.rectTransform;
        }

        var touche = InterfaceJeu.Cadre("Touche", croix, milieu, Vector2.zero, Vector2.zero);
        groupeTouche = touche.gameObject.AddComponent<CanvasGroup>();
        groupeTouche.alpha = 0f;
        for (int i = 0; i < 4; i++)
        {
            var bras = InterfaceJeu.Rectangle("Bras " + i, touche, milieu, Quaternion.Euler(0f, 0f, 45f + 90f * i) * Vector3.right * 15f, new Vector2(8f, 2f), Color.white);
            bras.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f + 90f * i);
        }

        munitions = InterfaceJeu.Texte("Munitions", racine, new Vector2(1f, 0f), new Vector2(-48f, 48f), new Vector2(420f, 74f), 28, TextAnchor.LowerRight, new Color(0.949f, 0.929f, 0.890f, 0.9f));
        munitions.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.6f);
        message = InterfaceJeu.Texte("Message", racine, new Vector2(0.5f, 0f), new Vector2(0f, 70f), new Vector2(700f, 44f), 24, TextAnchor.MiddleCenter, Color.white);
        message.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.7f);
        message.text = "";
    }

    // À couvert : une petite croix là où le mur bloque le canon
    private void MontrerLeBlocage()
    {
        if (couvert == null) TryGetComponent(out couvert);
        Vector3? ou = couvert != null ? couvert.CanonBloque : null;
        Vector3 ecran = ou.HasValue && vue != null ? vue.WorldToViewportPoint(ou.Value) : Vector3.back;
        bool montrer = ecran.z > 0f;
        if (croixDuMur == null)
        {
            if (!montrer) return;
            croixDuMur = InterfaceJeu.Cadre("Canon bloqué", racine, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            for (int i = 0; i < 2; i++)
                InterfaceJeu.Rectangle("Trait " + i, croixDuMur, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(12f, 2f), new Color(0.784f, 0.251f, 0.184f, 0.95f)).rectTransform.localRotation = Quaternion.Euler(0f, 0f, i == 0 ? 45f : -45f);
        }
        if (croixDuMur.gameObject.activeSelf != montrer) croixDuMur.gameObject.SetActive(montrer);
        if (montrer) croixDuMur.anchorMin = croixDuMur.anchorMax = ecran;
    }

    private ACouvert couvert;
    private RectTransform croixDuMur;

    // Seulement quand les munitions ou l'arme changent
    private void EcrireMunitions()
    {
        if (munitions == null) return;
        string texte = "";
        if (afficherMunitions && inventaire.APied && arme.AUneArme)
        {
            string suite = arme.EnDeblocage ? "Déblocage..." : arme.EnRecharge ? "Rechargement..."
                : arme.Etat.enrayee ? "ENRAYÉE  (R)" : $"{arme.Etat.balles} / {arme.Etat.reserve}";
            texte = $"<size=20>{arme.Fiche.Nom}</size>\n{suite}";
        }
        if (munitions.text != texte) munitions.text = texte;
    }

    private void SurTir(ArmeAFeu.TirEffectue tir)
    {
        if (!marqueurDeTouche || tir.sante == null) return;
        toucheFinale = tir.sante.EstHorsDeCombat;
        finTouche = Time.time + (toucheFinale ? 0.35f : 0.15f);
        foreach (var image in groupeTouche.GetComponentsInChildren<Image>()) image.color = toucheFinale ? new Color(0.784f, 0.251f, 0.184f) : Color.white;
    }

    private void LateUpdate()
    {
        // Message « ramasser »
        if (soin == null) inventaire.TryGetComponent(out soin);
        if (egout == null) inventaire.TryGetComponent(out egout);
        if (billets == null) inventaire.TryGetComponent(out billets);
        if (chut == null) inventaire.TryGetComponent(out chut);
        string voulu = inventaire.ArmeAPortee ? $"E : ramasser le {inventaire.ArmeProche.Nom}" : soin != null && soin.Message != "" ? soin.Message : egout != null && egout.Message != "" ? egout.Message : CompteurElectrique.Message != "" ? CompteurElectrique.Message : billets != null && billets.Message != "" ? billets.Message : chut != null ? chut.Message : "";
        if (voulu != messageAffiche) message.text = messageAffiche = voulu;

        bool enMain = inventaire.APied && arme.AUneArme && (roue == null || !roue.Ouverte);
        if (croix.gameObject.activeSelf != enMain) croix.gameObject.SetActive(enMain);
        if (!enMain) { ouverture = 0f; return; }

        float dt = Time.deltaTime;
        bool levee = posture.Actuelle != Posture.AuRepos;
        ouverture = Mathf.MoveTowards(ouverture, levee ? 1f : 0f, dt / 0.12f);
        groupeTraits.alpha = ouverture;
        float opacite = Mathf.Lerp(opaciteAuRepos, couleurReticule.a, ouverture);
        if (!Mathf.Approximately(opacite, opacitePoint))
        {
            opacitePoint = opacite;
            point.color = new Color(couleurReticule.r, couleurReticule.g, couleurReticule.b, opacite);
        }

        // Écart = bord réel du cône de tir (la moitié de son ouverture), à l'écran
        if (vue == null && arme.Regard != null) vue = arme.Regard.GetComponent<Camera>();
        float champ = vue != null ? vue.fieldOfView : 60f;
        float ecart = Mathf.Tan(bloom.BloomActuel * 0.5f * Mathf.Deg2Rad) / Mathf.Tan(champ * 0.5f * Mathf.Deg2Rad) * 540f;
        // Très légèrement lissé : l'ouverture après un tir se voit, sans sauter
        ecartAffiche = Mathf.Lerp(ecartAffiche, ecart, 1f - Mathf.Exp(-30f * dt));
        float place = Mathf.Max(4f, ecartAffiche) + tailleTraits.x * 0.5f;
        traits[0].anchoredPosition = new Vector2(-place, 0f);
        traits[1].anchoredPosition = new Vector2(place, 0f);
        traits[2].anchoredPosition = new Vector2(0f, place);
        traits[3].anchoredPosition = new Vector2(0f, -place);

        MontrerLeBlocage();
        groupeTouche.alpha = Mathf.Clamp01((finTouche - Time.time) / 0.08f);
    }
}
