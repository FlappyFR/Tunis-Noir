using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Barre de vie du joueur : quatre segments en bas à gauche. Affichage seulement : elle écoute les événements
/// de Sante et ne modifie jamais les points de vie.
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
    [SerializeField] private Color degatsRecents = new Color32(0xE0, 0xA0, 0x30, 0xFF);
    [SerializeField] private Color soinEnCours = new Color32(0x4F, 0xA3, 0xA5, 0xFF);
    [SerializeField] private Color etatCritique = new Color32(0xC8, 0x40, 0x2F, 0xFF);

    [Header("Apparaître et disparaître")]
    [Tooltip("Coché : la barre reste affichée en permanence.")]
    [SerializeField] private bool toujoursVisible = false;
    [Min(0.01f)] [SerializeField] private float dureeApparition = 0.15f;
    [Min(0.01f)] [SerializeField] private float dureeDisparition = 0.5f;
    [Tooltip("Temps sans changement avant de disparaître, en secondes.")]
    [Min(0f)] [SerializeField] private float stableAvantDisparition = 4f;

    [Header("Animations")]
    [Tooltip("Temps pendant lequel la partie perdue reste en orange, en secondes.")]
    [Min(0f)] [SerializeField] private float dureeTrace = 0.4f;
    [Tooltip("Temps que met ensuite la trace à se vider, en secondes.")]
    [Min(0.01f)] [SerializeField] private float dureeVidage = 0.25f;
    [Tooltip("Secousse d'un segment perdu, en pixels. Désactivable aussi dans EffetsSante.")]
    [SerializeField] private float amplitudeSecousse = 3f;

    private const float DureeSecousse = 0.28f, DureeEclat = 0.35f;

    private class Segment
    {
        public RectTransform racine, plein, trace, soin;
        public Image imagePlein, imageSoin, eclat;
        public GameObject contour;
        public Vector2 place;
        public float finSecousse, finEclat;
    }

    private Sante sante;
    private InventaireArmes inventaire;
    private EffetsSante effets;
    private RectTransform racine;
    private CanvasGroup groupe;
    private Segment[] segments;
    private InputAction montrer;

    private float traceValeur, debutVidage, vidageDepart;   // partie perdue, en points de vie
    private float dernierChangement = float.NegativeInfinity;
    private float couleurDeSoin;
    private bool animee;                                    // quelque chose bouge : à redessiner
    private float soinPrecedent;

    /// <summary>Emplacement libre juste au-dessus de la barre, pour l'état du gilet pare-balles (plus tard).</summary>
    public RectTransform EmplacementGilet { get; private set; }
    public bool ToujoursVisible { get => toujoursVisible; set { toujoursVisible = value; animee = true; } }
    /// <summary>Opacité actuelle, de 0 à 1 (tests).</summary>
    public float Opacite => groupe != null ? groupe.alpha : 0f;
    /// <summary>Nombre d'images où la barre a été redessinée (tests).</summary>
    public int NombreDeDessins { get; private set; }
    /// <summary>Vie que montre la trace orange (tests).</summary>
    public float Trace => traceValeur;

    private void Awake()
    {
        sante = GetComponent<Sante>();
        montrer = new InputAction("MontrerLaVie", InputActionType.Button);
        montrer.AddBinding("<Keyboard>/h");
        montrer.AddBinding("<Gamepad>/dpad/up");
        traceValeur = sante.PointsDeVie;
        Construire();
    }

    private void Start()
    {
        inventaire = GetComponent<InventaireArmes>();
        effets = GetComponent<EffetsSante>();
        if (inventaire != null) inventaire.ArmeChangee += Bouger;
        Dessiner();
    }

    private void OnEnable()
    {
        sante.SanteChangee += SurSanteChangee;
        sante.SegmentPerdu += SurSegmentPerdu;
        sante.SegmentRegagne += SurSegmentRegagne;
        sante.EtatCritique += SurEtatCritique;
        sante.BandageCommence += Bouger;
        sante.BandageFini += SurBandageFini;
        montrer.Enable();
        if (racine != null) racine.gameObject.SetActive(true);
        animee = true;
    }

    private void OnDisable()
    {
        sante.SanteChangee -= SurSanteChangee;
        sante.SegmentPerdu -= SurSegmentPerdu;
        sante.SegmentRegagne -= SurSegmentRegagne;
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
            var s = new Segment { place = new Vector2(i * (tailleSegment.x + ecart), 0f) };
            s.racine = InterfaceJeu.Cadre("Segment " + (i + 1), racine, bas, s.place, tailleSegment);
            InterfaceJeu.Rectangle("Fond", s.racine, bas, Vector2.zero, tailleSegment, segmentVide);
            s.trace = InterfaceJeu.Rectangle("Dégâts récents", s.racine, bas, Vector2.zero, tailleSegment, degatsRecents).rectTransform;
            s.imageSoin = InterfaceJeu.Rectangle("Soin", s.racine, bas, Vector2.zero, tailleSegment, soinEnCours);
            s.soin = s.imageSoin.rectTransform;
            s.imagePlein = InterfaceJeu.Rectangle("Vie", s.racine, bas, Vector2.zero, tailleSegment, segmentRempli);
            s.plein = s.imagePlein.rectTransform;

            var contour = InterfaceJeu.Cadre("Contour", s.racine, bas, Vector2.zero, tailleSegment);
            const float trait = 1.5f;
            InterfaceJeu.Rectangle("Bas", contour, bas, Vector2.zero, new Vector2(tailleSegment.x, trait), contourVide);
            InterfaceJeu.Rectangle("Haut", contour, bas, new Vector2(0f, tailleSegment.y - trait), new Vector2(tailleSegment.x, trait), contourVide);
            InterfaceJeu.Rectangle("Gauche", contour, bas, new Vector2(0f, trait), new Vector2(trait, tailleSegment.y - 2f * trait), contourVide);
            InterfaceJeu.Rectangle("Droite", contour, bas, new Vector2(tailleSegment.x - trait, trait), new Vector2(trait, tailleSegment.y - 2f * trait), contourVide);
            s.contour = contour.gameObject;

            s.eclat = InterfaceJeu.Rectangle("Éclat", s.racine, bas, new Vector2(-2f, -2f), tailleSegment + Vector2.one * 4f, new Color(1f, 1f, 1f, 0f));
            segments[i] = s;
        }

        EmplacementGilet = InterfaceJeu.Cadre("Emplacement du gilet pare-balles", racine, bas, new Vector2(0f, tailleSegment.y + ecart + 2f), new Vector2(largeur, tailleSegment.y));
    }

    // ------------------------------------------------------------------
    // Événements
    // ------------------------------------------------------------------

    private void SurSanteChangee(float ancienne, float nouvelle, float plafond)
    {
        dernierChangement = Time.time;
        animee = true;
        if (nouvelle < ancienne)
        {
            // La partie perdue reste en orange, même si plusieurs dégâts se suivent
            traceValeur = Mathf.Max(traceValeur, ancienne);
            vidageDepart = traceValeur;
            debutVidage = Time.time + dureeTrace;
        }
        else traceValeur = Mathf.Max(traceValeur, nouvelle);
    }

    private void SurSegmentPerdu(int numero)
    {
        if (numero >= 1 && numero <= segments.Length) segments[numero - 1].finSecousse = Time.time + DureeSecousse;
        animee = true;
    }

    private void SurSegmentRegagne(int numero)
    {
        if (numero >= 1 && numero <= segments.Length) segments[numero - 1].finEclat = Time.time + DureeEclat;
        animee = true;
    }

    private void SurEtatCritique(bool critique) => Bouger();
    private void SurBandageFini(bool utilise) => Bouger();

    private void Bouger()
    {
        dernierChangement = Time.time;
        animee = true;
    }

    // ------------------------------------------------------------------
    // Animation
    // ------------------------------------------------------------------

    private bool DoitEtreVisible => toujoursVisible || sante.EstCritique || sante.PoseUnBandage || sante.EstHorsDeCombat
        || (inventaire != null && inventaire.ArmeSortie) || Time.time - dernierChangement < stableAvantDisparition;

    private void Update()
    {
        if (montrer.WasPressedThisFrame()) Bouger();

        float cible = DoitEtreVisible ? 1f : 0f;
        if (groupe.alpha != cible)
            groupe.alpha = Mathf.MoveTowards(groupe.alpha, cible, Time.deltaTime / (cible > 0f ? dureeApparition : dureeDisparition));

        // Rien ne bouge : rien à redessiner
        if (animee || sante.EstCritique || sante.PoseUnBandage) Dessiner();
    }

    private void Dessiner()
    {
        NombreDeDessins++;
        float maintenant = Time.time, vie = sante.PointsDeVie, parSegment = sante.PointsParSegment;
        bool encore = false;

        // Trace orange : reste 0,4 s, puis se vide
        if (traceValeur > vie)
        {
            if (maintenant >= debutVidage)
                traceValeur = Mathf.Lerp(vidageDepart, vie, Mathf.SmoothStep(0f, 1f, (maintenant - debutVidage) / dureeVidage));
            if (traceValeur - vie < 0.01f) traceValeur = vie;
            encore |= traceValeur > vie;
        }
        else traceValeur = vie;

        // Soin : le bandage montre d'avance ce qu'il va rendre ; le remplissage colore le bout de la barre
        float soin = vie;
        if (sante.PoseUnBandage) soin = Mathf.Min(sante.Maximum, vie + sante.Reglages.pointsBandage * sante.ProgressionBandage);
        couleurDeSoin = Mathf.MoveTowards(couleurDeSoin, sante.SeRemplitEnCeMoment ? 1f : 0f, Time.deltaTime / 0.25f);
        encore |= couleurDeSoin > 0f || sante.SeRemplitEnCeMoment || soin != soinPrecedent;
        soinPrecedent = soin;

        bool secousses = effets == null || effets.SecoussesActives;
        float pulsation = sante.EstCritique && effets != null ? effets.Pulsation : 0f;
        int actif = sante.SegmentsNonVides;
        for (int i = 0; i < segments.Length; i++)
        {
            var s = segments[i];
            float debut = i * parSegment;
            float plein = Mathf.Clamp01((vie - debut) / parSegment);
            Largeur(s.plein, plein);
            Largeur(s.trace, Mathf.Clamp01((traceValeur - debut) / parSegment));
            Largeur(s.soin, soin > vie ? Mathf.Clamp01((soin - debut) / parSegment) : 0f);
            if (s.contour.activeSelf != plein <= 0f) s.contour.SetActive(plein <= 0f);

            Color couleur = segmentRempli;
            if (sante.EstCritique && i == 0) couleur = Color.Lerp(etatCritique, Color.Lerp(etatCritique, Color.white, 0.45f), pulsation);
            else if (couleurDeSoin > 0f && i == actif - 1) couleur = Color.Lerp(segmentRempli, soinEnCours, couleurDeSoin);
            s.imagePlein.color = couleur;

            float reste = s.finSecousse - maintenant;
            Vector2 decalage = Vector2.zero;
            if (reste > 0f)
            {
                encore = true;
                if (secousses) decalage = new Vector2(Mathf.Sin(reste * 95f), Mathf.Cos(reste * 70f) * 0.5f) * (amplitudeSecousse * reste / DureeSecousse);
            }
            s.racine.anchoredPosition = s.place + decalage;
            // L'état critique change aussi la forme : le dernier segment gonfle légèrement à chaque battement
            s.racine.localScale = new Vector3(1f, 1f + (i == 0 && sante.EstCritique ? 0.35f * pulsation : 0f), 1f);

            reste = s.finEclat - maintenant;
            s.eclat.color = new Color(1f, 1f, 1f, reste > 0f ? 0.85f * reste / DureeEclat : 0f);
            encore |= reste > 0f;
        }
        animee = encore;
    }

    private void Largeur(RectTransform rect, float proportion) =>
        rect.sizeDelta = new Vector2(tailleSegment.x * proportion, tailleSegment.y);
}
