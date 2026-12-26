using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// La roue des armes : affichage et choix d'une case, et rien d'autre.
/// Lit le contenu de InventaireArmes : ajouter une arme ne demande aucune modification ici.
/// Les touches sont lues par CommandesArmes, le changement d'arme est fait par InventaireArmes.
/// </summary>
[RequireComponent(typeof(InventaireArmes))]
[DisallowMultipleComponent]
public class RoueDesArmes : MonoBehaviour
{
    [Tooltip("Nombre de cases. La case 0, en haut, est toujours « mains nues ».")]
    [Range(2, 16)] [SerializeField] private int nombreDeCases = 8;
    [Tooltip("Longueur minimale de la direction (souris ou stick, de 0 à 1) pour choisir une case. En dessous : aucune.")]
    [Range(0f, 0.95f)] [SerializeField] private float zoneMorte = 0.3f;
    [Tooltip("Vitesse du temps pendant que la roue est ouverte. 1 = normal, 0,3 = ralenti.")]
    [Range(0.05f, 1f)] [SerializeField] private float echelleDeTemps = 1f;

    [Header("Apparence (pour un écran de 1920 × 1080)")]
    [SerializeField] private float rayonInterieur = 150f;
    [SerializeField] private float rayonExterieur = 310f;
    [SerializeField] private Color couleurCase = new Color(0.07f, 0.07f, 0.075f, 0.78f);
    [SerializeField] private Color couleurVide = new Color(0.20f, 0.20f, 0.20f, 0.35f);
    [SerializeField] private Color couleurChoisie = new Color(0.878f, 0.627f, 0.188f, 0.92f);
    [SerializeField] private Color couleurEnMain = new Color(0.949f, 0.929f, 0.890f, 1f);
    [SerializeField] private Sprite iconeMainsNues;

    public bool Ouverte { get; private set; }
    /// <summary>Case montrée par la souris ou le stick : -1 = aucune (zone morte).</summary>
    public int CaseMontree { get; private set; } = -1;
    public int ImageDeFermeture { get; private set; } = -1;
    public int NombreDeCases { get => nombreDeCases; set { nombreDeCases = Mathf.Clamp(value, 2, 16); perimee = true; } }
    public float EchelleDeTemps { get => echelleDeTemps; set => echelleDeTemps = Mathf.Clamp(value, 0.05f, 1f); }
    // Jamais moins de cases que d'armes portées : aucune ne peut devenir inaccessible
    private int Cases => Mathf.Max(nombreDeCases, inventaire.NombreDeCases);

    private InventaireArmes inventaire;
    private RectTransform racine;
    private CanvasGroup groupe;
    private Text nom, balles;
    private readonly List<SecteurDeRoue> secteurs = new List<SecteurDeRoue>();
    private readonly List<Graphic> icones = new List<Graphic>();
    private bool perimee = true;
    private float tempsAvant = -1f;
    private int caseAffichee = -2;
    private string nomAffiche;

    private void Awake() => inventaire = GetComponent<InventaireArmes>();
    private void OnEnable() => inventaire.ContenuChange += Perimer;
    private void OnDisable()
    {
        inventaire.ContenuChange -= Perimer;
        Fermer();
        if (racine != null) racine.gameObject.SetActive(false);
    }
    private void OnDestroy() { if (racine != null) Destroy(racine.gameObject); }
    private void Perimer() => perimee = true;

    // ------------------------------------------------------------------
    // Choix d'une case
    // ------------------------------------------------------------------

    /// <summary>
    /// Case montrée par une direction (x vers la droite, y vers le haut, de -1 à 1), ou -1 dans la zone morte.
    /// La case 0 est en haut et on tourne dans le sens des aiguilles d'une montre.
    /// </summary>
    public static int CaseDepuisDirection(Vector2 direction, int nombreDeCases, float zoneMorte)
    {
        if (direction.magnitude < zoneMorte || nombreDeCases <= 0) return -1;
        float largeurCase = 360f / nombreDeCases;
        float angle = Mathf.Atan2(direction.x, direction.y) * Mathf.Rad2Deg;
        if (angle < 0f) angle += 360f;
        return Mathf.FloorToInt((angle + largeurCase / 2f) / largeurCase) % nombreDeCases;
    }

    public void Ouvrir()
    {
        if (Ouverte) return;
        Ouverte = true;
        CaseMontree = -1;
        if (!Mathf.Approximately(echelleDeTemps, 1f))
        {
            tempsAvant = Time.timeScale;
            Time.timeScale = tempsAvant * echelleDeTemps;
        }
        if (perimee || racine == null) Construire();
        racine.gameObject.SetActive(true);
        caseAffichee = -2;
        Afficher();
    }

    /// <summary>Direction de la souris ou du stick droit, entre -1 et 1.</summary>
    public void Diriger(Vector2 direction)
    {
        if (!Ouverte) return;
        CaseMontree = CaseDepuisDirection(direction, Cases, zoneMorte);
        Afficher();
    }

    /// <summary>Ferme la roue et renvoie la case choisie, ou -1 si rien ne change (centre, case vide, arme déjà en main).</summary>
    public int Valider()
    {
        int choix = CaseMontree;
        Fermer();
        return choix < 0 || !inventaire.CaseDisponible(choix) || choix == inventaire.CaseVoulue ? -1 : choix;
    }

    public void Annuler() => Fermer();

    private void Fermer()
    {
        if (!Ouverte) return;
        Ouverte = false;
        CaseMontree = -1;
        ImageDeFermeture = Time.frameCount;
        if (tempsAvant >= 0f) Time.timeScale = tempsAvant;
        tempsAvant = -1f;
    }

    // ------------------------------------------------------------------
    // Affichage
    // ------------------------------------------------------------------

    private void Update()
    {
        if (racine == null || !racine.gameObject.activeSelf) return;
        // Apparition et disparition brèves, en temps réel (même au ralenti)
        groupe.alpha = Mathf.MoveTowards(groupe.alpha, Ouverte ? 1f : 0f, Time.unscaledDeltaTime / 0.09f);
        if (!Ouverte && groupe.alpha <= 0f) racine.gameObject.SetActive(false);
        else if (Ouverte && perimee) { Construire(); caseAffichee = -2; Afficher(); }
    }

    private void Construire()
    {
        perimee = false;
        float alpha = groupe != null ? groupe.alpha : 0f;
        if (racine != null) Destroy(racine.gameObject);
        secteurs.Clear();
        icones.Clear();

        var milieu = new Vector2(0.5f, 0.5f);
        racine = InterfaceJeu.Cadre("Roue des armes", InterfaceJeu.Racine, milieu, Vector2.zero, Vector2.one * (rayonExterieur * 2f));
        groupe = racine.gameObject.AddComponent<CanvasGroup>();
        groupe.alpha = alpha;
        groupe.blocksRaycasts = groupe.interactable = false;

        int nombre = Cases;
        float largeur = 360f / nombre, rayonMilieu = (rayonInterieur + rayonExterieur) * 0.5f;
        for (int i = 0; i < nombre; i++)
        {
            var rect = InterfaceJeu.Cadre("Case " + i, racine, milieu, Vector2.zero, Vector2.one * (rayonExterieur * 2f));
            var secteur = rect.gameObject.AddComponent<SecteurDeRoue>();
            secteur.raycastTarget = false;
            secteur.Definir(rayonInterieur, rayonExterieur, i * largeur, largeur, 6f);
            secteurs.Add(secteur);

            float angle = i * largeur * Mathf.Deg2Rad;
            Vector2 position = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle)) * rayonMilieu;
            var arme = inventaire.Case(i);
            Sprite icone = i == 0 ? iconeMainsNues : arme?.Fiche.Icone;
            if (icone != null)
            {
                float cote = Mathf.Min((rayonExterieur - rayonInterieur) * 0.86f, rayonMilieu * largeur * Mathf.Deg2Rad * 0.8f);
                var image = InterfaceJeu.Rectangle("Icône", rect, milieu, position, Vector2.one * cote, Color.white);
                image.sprite = icone;
                image.preserveAspect = true;
                icones.Add(image);
            }
            else if (inventaire.CaseDisponible(i))
            {
                var texte = InterfaceJeu.Texte("Nom", rect, milieu, position, new Vector2(120f, 40f), 20, TextAnchor.MiddleCenter, Color.white);
                texte.text = i == 0 ? "Mains\nnues" : arme.Fiche.Nom;
                icones.Add(texte);
            }
            else icones.Add(null);
        }

        var fond = InterfaceJeu.Cadre("Centre", racine, milieu, Vector2.zero, Vector2.one * (rayonInterieur * 2f)).gameObject.AddComponent<SecteurDeRoue>();
        fond.raycastTarget = false;
        fond.color = new Color(0.05f, 0.05f, 0.055f, 0.72f);
        fond.Definir(0.1f, rayonInterieur - 7f, 0f, 360f, 0f);
        nom = InterfaceJeu.Texte("Arme", racine, milieu, new Vector2(0f, 14f), new Vector2(260f, 40f), 30, TextAnchor.MiddleCenter, couleurEnMain);
        balles = InterfaceJeu.Texte("Balles", racine, milieu, new Vector2(0f, -24f), new Vector2(260f, 40f), 26, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.75f));
        nomAffiche = null;
    }

    // Ne touche à l'interface que si la case montrée ou les balles ont changé
    private void Afficher()
    {
        int montree = CaseMontree >= 0 && inventaire.CaseDisponible(CaseMontree) ? CaseMontree : -1;
        // Au centre : l'arme montrée, sinon celle en main
        int decrite = montree >= 0 ? montree : inventaire.CaseVoulue;
        var arme = inventaire.Case(decrite);
        string texte = arme != null ? arme.Fiche.Nom : "Mains nues";
        string munitions = arme == null ? "" : arme.Etat.enrayee ? $"{arme.Etat.balles} / {arme.Etat.reserve}  (enrayée)" : $"{arme.Etat.balles} / {arme.Etat.reserve}";
        if (nomAffiche != texte) nom.text = nomAffiche = texte;
        if (balles.text != munitions) balles.text = munitions;

        if (caseAffichee == montree) return;
        caseAffichee = montree;
        for (int i = 0; i < secteurs.Count; i++)
        {
            bool disponible = inventaire.CaseDisponible(i), choisie = i == montree;
            secteurs[i].color = choisie ? couleurChoisie : disponible ? couleurCase : couleurVide;
            if (icones[i] != null)
                icones[i].color = choisie ? new Color(0.06f, 0.06f, 0.06f, 1f) : i == inventaire.CaseVoulue ? couleurEnMain : new Color(1f, 1f, 1f, 0.6f);
        }
    }
}
