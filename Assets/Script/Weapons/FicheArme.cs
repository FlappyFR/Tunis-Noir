using UnityEngine;

/// <summary>Façon de tirer d'une arme.</summary>
public enum ModeDeTir
{
    [InspectorName("Coup par coup (un clic, une balle)")] CoupParCoup,
    [InspectorName("Automatique (tir continu en maintenant)")] Automatique,
}

/// <summary>
/// Fiche d'une arme : tout ce qui la distingue des autres. Jamais modifiée en jeu
/// (ce qui change en jeu, balles et enrayage, est dans EtatArme).
///
/// Seules les neuf notes sont enregistrées : dégâts, portée, cadence, recul... sont calculés par ConversionStats.
/// Pour ajouter une arme : clic droit dans le dossier Project → Create → Tunis Noir → Fiche d'arme,
/// remplir la fiche, puis l'ajouter à « Armes De Départ » de InventaireArmes (ou la poser au sol dans la scène).
/// </summary>
[CreateAssetMenu(menuName = "Tunis Noir/Fiche d'arme", fileName = "NouvelleArme", order = 0)]
public class FicheArme : ScriptableObject
{
    [Header("Identité")]
    [SerializeField] private string nom = "Arme";
    [Tooltip("Catégorie, par exemple « Pistolet ».")]
    [SerializeField] private string type = "Pistolet";
    [Tooltip("Objet 3D de l'arme (un prefab avec le composant ModeleArme).")]
    [SerializeField] private ModeleArme modele;
    [Tooltip("Silhouette affichée dans la roue des armes.")]
    [SerializeField] private Sprite icone;

    [Header("Notes, de 0 à 100")]
    [Tooltip("Points de vie retirés par balle.")]
    [Range(0, 100)] [SerializeField] private int degats = 50;
    [Tooltip("Ouverture du cône de tir (bloom).")]
    [Range(0, 100)] [SerializeField] private int precision = 50;
    [Tooltip("Distance avant que les dégâts baissent.")]
    [Range(0, 100)] [SerializeField] private int portee = 50;
    [Tooltip("Temps minimum entre deux tirs.")]
    [Range(0, 100)] [SerializeField] private int cadence = 50;
    [Tooltip("Déplacement, temps pour lever l'arme, tir au jugé.")]
    [Range(0, 100)] [SerializeField] private int mobilite = 50;
    [Tooltip("Recul.")]
    [Range(0, 100)] [SerializeField] private int controle = 50;
    [Tooltip("Durée d'une recharge.")]
    [Range(0, 100)] [SerializeField] private int recharge = 50;
    [Tooltip("Distance à laquelle on remarque l'arme sortie.")]
    [Range(0, 100)] [SerializeField] private int discretion = 50;
    [Tooltip("Risque d'enrayage.")]
    [Range(0, 100)] [SerializeField] private int fiabilite = 50;

    [Header("Munitions, tir et bruit")]
    [Tooltip("Nombre de balles dans un chargeur plein.")]
    [Min(1)] [SerializeField] private int chargeur = 10;
    [Tooltip("Balles en réserve quand on découvre l'arme.")]
    [Min(0)] [SerializeField] private int reserveDeDepart = 20;
    [SerializeField] private ModeDeTir modeDeTir = ModeDeTir.CoupParCoup;
    [Tooltip("Distance à laquelle on entend un tir, en mètres.")]
    [Min(0f)] [SerializeField] private float bruitDuTir = 150f;

    [Header("Effet sur un corps (docs/ZONES_DU_CORPS.md)")]
    [Tooltip("Ce que tire l'arme.")]
    [SerializeField] private TypeDeDegats typeDeDegats = TypeDeDegats.Balle;
    [Tooltip("Force face à un casque ou à un gilet.")]
    [SerializeField] private Penetration penetration = Penetration.Faible;
    [Tooltip("Munitions perforantes : un casque arrête une balle de moins.")]
    [SerializeField] private bool perforante = false;
    [Tooltip("Plombs par tir (fusil à pompe). Les dégâts de l'arme sont partagés entre eux.")]
    [Min(1)] [SerializeField] private int plombs = 1;
    [Tooltip("Ouverture de la gerbe de plombs, en degrés. S'ajoute au bloom.")]
    [Min(0f)] [SerializeField] private float gerbe = 0f;
    [Tooltip("Tenue à deux mains : un bras gauche blessé la gêne.")]
    [SerializeField] private bool deuxMains = false;

    public string Nom => nom;
    public string Type => type;
    public ModeleArme Modele => modele;
    public Sprite Icone => icone;
    public int Degats => degats;
    public int Precision => precision;
    public int Portee => portee;
    public int Cadence => cadence;
    public int Mobilite => mobilite;
    public int Controle => controle;
    public int Recharge => recharge;
    public int Discretion => discretion;
    public int Fiabilite => fiabilite;
    public int Chargeur => chargeur;
    public int ReserveDeDepart => reserveDeDepart;
    public ModeDeTir Mode => modeDeTir;
    public float BruitDuTir => bruitDuTir;
    public TypeDeDegats TypeDeDegats => typeDeDegats;
    public Penetration Penetration => penetration;
    public bool Perforante => perforante;
    public int Plombs => Mathf.Max(1, plombs);
    public float Gerbe => gerbe;
    public bool ADeuxMains => deuxMains;
}
