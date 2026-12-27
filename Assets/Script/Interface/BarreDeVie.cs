using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Barre de vie du joueur : quatre segments en bas à gauche. Affichage seulement : elle écoute les événements
/// de Sante et ne modifie jamais les points de vie. Sobre : aucun effet sur la barre elle-même (ni trace, ni secousse,
/// ni éclat, ni pulsation). Ce que le joueur ressent quand il est blessé est dans EffetsSante.
///
/// Discrète : elle apparaît quand la santé change, quand une arme est sortie ou avec la touche H (flèche du haut
/// à la manette), et s'efface quand tout va bien. Rien n'est recalculé tant que rien ne bouge.
/// </summary>
[RequireComponent(typeof(Sante))]
[DisallowMultipleComponent]
public class BarreDeVie : MonoBehaviour
{
    [Header("Forme (pixels, pour un écran de 1920 × 1080)")]
    [SerializeField] private Vector2 tailleSegment = new Vector2(60f, 10f);
    [SerializeField] private float ecart = 4f;
    [SerializeField] private float marge = 48f;

    [Header("Couleurs")]
    [SerializeField] private Color segmentRempli = new Color32(0xF2, 0xED, 0xE3, 0xFF);
    [SerializeField] private Color segmentVide = new Color32(0x1C, 0x1C, 0x1C, 115); // 45 %
    [Tooltip("Contour des segments vides : la couleur n'est jamais le seul signal.")]
    [SerializeField] private Color contourVide = new Color32(0xF2, 0xED, 0xE3, 110);
    [SerializeField] private Color etatCritique = new Color32(0xC8, 0x40, 0x2F, 0xFF);

    [Header("Apparaître et disparaître")]
    [Tooltip("Coché : la barre reste affichée en permanence.")]
    [SerializeField] private bool toujoursVisible = false;
    [Min(0.01f)] [SerializeField] private float dureeApparition = 0.15f;
    [Min(0.01f)] [SerializeField] private float dureeDisparition = 0.5f;
    [Tooltip("Temps sans changement avant de disparaître, en secondes.")]
    [Min(0f)] [SerializeField] private float stableAvantDisparition = 4f;

    private class Segment
    {
        public RectTransform plein;
        public Image imagePlein;
        public GameObject contour;
    }

    private Sante sante;
    private InventaireArmes inventaire;
    private RectTransform racine;
    private CanvasGroup groupe;
    private Segment[] segments;
    private InputAction montrer;
    private CorpsConducteur corps;

    private Text soin;                                      // « Bandage... » à côté de la barre
    private float dernierChangement = float.NegativeInfinity;
    private bool perimee;                                   // quelque chose a changé : à redessiner

    /// <summary>Emplacement libre juste au-dessus de la barre, pour l'état du gilet pare-balles (plus tard).</summary>
    public RectTransform EmplacementGilet { get; private set; }
    public bool ToujoursVisible { get => toujoursVisible; set { toujoursVisible = value; perimee = true; } }
    /// <summary>Opacité actuelle, de 0 à 1 (tests).</summary>
    public float Opacite => groupe != null ? groupe.alpha : 0f;
    /// <summary>Nombre d'images où la barre a été redessinée (tests).</summary>
    public int NombreDeDessins { get; private set; }

    private void Awake()
    {
        sante = GetComponent<Sante>();
        montrer = new InputAction("MontrerLaVie", InputActionType.Button);
        montrer.AddBinding("<Keyboard>/h");
        montrer.AddBinding("<Gamepad>/dpad/up");
        Construire();
    }

    private void Start()
    {
        inventaire = GetComponent<InventaireArmes>();

        if (inventaire != null) inventaire.ArmeChangee += Bouger;
        Dessiner();
    }

    private void OnEnable()
    {
        sante.SanteChangee += SurSanteChangee;
        sante.EtatCritique += SurEtatCritique;
        sante.BandageCommence += Bouger;
        sante.BandageFini += SurBandageFini;
        montrer.Enable();
        if (racine != null) racine.gameObject.SetActive(true);
        perimee = true;
    }

    private void OnDisable()
    {
        sante.SanteChangee -= SurSanteChangee;
        sante.EtatCritique -= SurEtatCritique;
        sante.BandageCommence -= Bouger;
        sante.BandageFini -= SurBandageFini;
        montrer.Disable();
        if (racine != null) racine.gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        montrer.Dispose();
        if (inventaire != null) inventaire.ArmeChangee -= Bouger;
        if (racine != null) Destroy(racine.gameObject);
    }

    // ------------------------------------------------------------------
    // Construction (une seule fois)
    // ------------------------------------------------------------------

    private void Construire()
    {
        int nombre = sante.NombreDeSegments;
        var bas = Vector2.zero;
        float largeur = nombre * tailleSegment.x + (nombre - 1) * ecart;
        racine = InterfaceJeu.Cadre("Barre de vie", InterfaceJeu.Racine, bas, new Vector2(marge, marge), new Vector2(largeur, tailleSegment.y));
        groupe = racine.gameObject.AddComponent<CanvasGroup>();
        groupe.alpha = 0f;
        groupe.blocksRaycasts = groupe.interactable = false;

        segments = new Segment[nombre];
        for (int i = 0; i < nombre; i++)
        {
            var s = new Segment();
            var cadre = InterfaceJeu.Cadre("Segment " + (i + 1), racine, bas, new Vector2(i * (tailleSegment.x + ecart), 0f), tailleSegment);
            InterfaceJeu.Rectangle("Fond", cadre, bas, Vector2.zero, tailleSegment, segmentVide);
            s.imagePlein = InterfaceJeu.Rectangle("Vie", cadre, bas, Vector2.zero, tailleSegment, segmentRempli);
            s.plein = s.imagePlein.rectTransform;

            var contour = InterfaceJeu.Cadre("Contour", cadre, bas, Vector2.zero, tailleSegment);
            const float trait = 1.5f;
            InterfaceJeu.Rectangle("Bas", contour, bas, Vector2.zero, new Vector2(tailleSegment.x, trait), contourVide);
            InterfaceJeu.Rectangle("Haut", contour, bas, new Vector2(0f, tailleSegment.y - trait), new Vector2(tailleSegment.x, trait), contourVide);
            InterfaceJeu.Rectangle("Gauche", contour, bas, new Vector2(0f, trait), new Vector2(trait, tailleSegment.y - 2f * trait), contourVide);
            InterfaceJeu.Rectangle("Droite", contour, bas, new Vector2(tailleSegment.x - trait, trait), new Vector2(trait, tailleSegment.y - 2f * trait), contourVide);
            s.contour = contour.gameObject;

            segments[i] = s;
        }

        soin = InterfaceJeu.Texte("Soin", racine, new Vector2(1f, 0.5f), new Vector2(14f, 0f), new Vector2(0f, 20f), 17, TextAnchor.MiddleLeft, segmentRempli);
        soin.text = "";
        EmplacementGilet = InterfaceJeu.Cadre("Emplacement du gilet pare-balles", racine, bas, new Vector2(0f, tailleSegment.y + ecart + 2f), new Vector2(largeur, tailleSegment.y));
    }

    // ------------------------------------------------------------------
    // Événements
    // ------------------------------------------------------------------

    private void SurSanteChangee(float ancienne, float nouvelle, float plafond) => Bouger();
    private void SurEtatCritique(bool critique) => Bouger();
    private void SurBandageFini(bool utilise) => Bouger();

    private void Bouger()
    {
        dernierChangement = Time.time;
        perimee = true;
    }

    // ------------------------------------------------------------------
    // Affichage
    // ------------------------------------------------------------------

    private bool DoitEtreVisible => toujoursVisible || sante.EstCritique || sante.PoseUnBandage || sante.EstHorsDeCombat
        || (inventaire != null && inventaire.ArmeSortie) || Time.time - dernierChangement < stableAvantDisparition;

    private void Update()
    {
        // Au volant, la même touche sert au klaxon
        if (montrer.WasPressedThisFrame() && !CommandesTelephone.Garde(montrer) && !((corps != null || TryGetComponent(out corps)) && corps.Assis)) Bouger();

        float cible = DoitEtreVisible ? 1f : 0f;
        if (groupe.alpha != cible)
            groupe.alpha = Mathf.MoveTowards(groupe.alpha, cible, Time.deltaTime / (cible > 0f ? dureeApparition : dureeDisparition));

        // Rien ne bouge : rien à redessiner
        if (perimee) Dessiner();
    }

    private void Dessiner()
    {
        perimee = false;
        NombreDeDessins++;
        float vie = sante.PointsDeVie, parSegment = sante.PointsParSegment;
        for (int i = 0; i < segments.Length; i++)
        {
            float plein = Mathf.Clamp01((vie - i * parSegment) / parSegment);
            Largeur(segments[i].plein, plein);
            segments[i].contour.SetActive(plein <= 0f);
            segments[i].imagePlein.color = sante.EstCritique ? etatCritique : segmentRempli;
        }
        soin.text = sante.PoseUnBandage ? "Bandage..." : "";
    }

    private void Largeur(RectTransform rect, float proportion) =>
        rect.sizeDelta = new Vector2(tailleSegment.x * proportion, tailleSegment.y);
}
