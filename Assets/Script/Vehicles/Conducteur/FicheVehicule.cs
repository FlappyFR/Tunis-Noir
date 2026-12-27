using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Pièces mobiles d'une voiture. Ajouter seulement à la fin : les fiches gardent les numéros.</summary>
public enum PieceVehicule
{
    Aucune = 0, Volant = 1, Levier = 2, SouffletDuLevier = 3, FreinAMain = 4, Accelerateur = 5, Frein = 6, Embrayage = 7,
    CommodoGauche = 8, CommodoDroit = 9, BoutonVolume = 10, BoutonStation = 11, Clef = 12, PorteClefs = 13, Detresse = 14,
    AiguilleRegime = 20, AiguilleVitesse = 21, AiguilleEssence = 22, AiguilleTemperature = 23,
    Retroviseur = 30, PareSoleilGauche = 31, PareSoleilDroit = 32, BalaiGauche = 33, BalaiDroit = 34, Pendentif = 35,
    PortiereGauche = 40, PortiereDroite = 41, PoigneeGauche = 42, PoigneeDroite = 43, LoquetGauche = 44, LoquetDroit = 45,
    VitreGauche = 46, VitreDroite = 47, Capot = 48, Coffre = 49, SiegeConducteur = 50, SiegePassager = 51, DossierConducteur = 52, DossierPassager = 53,
}

/// <summary>Endroits que le corps touche.</summary>
public enum ContactVehicule
{
    PoigneeGauche = 1, PoigneeDroite = 2, LoquetGauche = 3, LoquetDroit = 4, TirageGauche = 5, TirageDroit = 6, ToitGauche = 7, ToitDroit = 8,
    AssiseConducteur = 10, AssisePassager = 11, DossierConducteur = 12, DossierPassager = 13,
    Accelerateur = 20, Frein = 21, Embrayage = 22, ReposePied = 23, PiedPassagerGauche = 24, PiedPassagerDroit = 25,
    Pommeau = 30, FreinAMain = 31, Clef = 32, Klaxon = 33, CommodoGauche = 34, CommodoDroit = 35,
    RadioMarche = 40, RadioVolume = 41, RadioStation = 42, RadioEcran = 43, VitreGauche = 44, VitreDroite = 45, Detresse = 46,
    Retroviseur = 50, PareSoleilGauche = 51, PareSoleilDroit = 52, CeintureHauteGauche = 53, CeintureHauteDroite = 54,
    BoucleGauche = 55, BoucleDroite = 56, PoigneeDuToit = 57, TableauPassager = 58,
    EntreeGauche = 60, EntreeDroite = 61, // au sol, là où se tient celui qui ouvre
    SupportTelephone = 62, PiedDuSupport = 63, // milieu du téléphone sur son support (normale = vers celui qui regarde l'écran), et là où le support est collé
}

/// <summary>
/// Tout ce qui est propre à un modèle de voiture : ses pièces, où on les touche, ses réglages.
/// Adapter une nouvelle voiture = remplir une nouvelle fiche. Les mesures sont en mètres, dans le repère de la voiture au repos.
/// </summary>
[CreateAssetMenu(menuName = "Tunis Noir/Fiche de véhicule", fileName = "FicheVehicule", order = 30)]
public class FicheVehicule : ScriptableObject
{
    [Serializable]
    public class Piece
    {
        [HideInInspector] public string nom;
        public PieceVehicule piece;
        [Tooltip("Nom de l'objet dans la voiture.")] public string objet;
        [Tooltip("Axe de rotation ou de glissement, dans le repère de la voiture.")] public Vector3 axe = Vector3.right;
        [Tooltip("Second axe (levier de vitesse seulement).")] public Vector3 axe2;
        [Tooltip("Course : degrés, ou mètres pour une vitre.")] public float course = 20f;
    }

    [Serializable]
    public class Contact
    {
        [HideInInspector] public string nom;
        public ContactVehicule contact;
        [Tooltip("Pièce que ce point suit. Aucune = la caisse.")] public PieceVehicule suit;
        public Vector3 point;
        [Tooltip("Perpendiculaire à la surface, vers la main.")] public Vector3 normale = Vector3.up;
        [Tooltip("Direction des doigts quand la main est posée.")] public Vector3 doigts = Vector3.forward;
    }

    public List<Piece> pieces = new List<Piece>();
    public List<Contact> contacts = new List<Contact>();

    [Tooltip("Neuve : aucun petit défaut. Ordinaire : un. Très vieille : deux.")] public AgeVehicule age = AgeVehicule.Ordinaire;

    [Header("Dans l'application Voitures du téléphone")]
    [Tooltip("Voiture récente, ou équipée d'un boîtier : elle accepte les commandes à distance (verrouiller, faire sonner). Décoché : elle n'affiche que ses informations.")] public bool connectee;
    [Tooltip("Marque et modèle inventés.")] public string modele = "";
    [Tooltip("Photo montrée dans la liste.")] public Texture2D photo;

    [Header("Équipement")]
    public SonsVehicule sons;
    [Tooltip("Voyants du tableau de bord : une rangée de dessins blancs sur fond transparent.")] public Material voyants;
    [Tooltip("Milieu des voyants, entre les deux grands cadrans.")] public Vector3 placeDesVoyants = new Vector3(-0.37f, 0.93f, 0.55f);
    [Tooltip("Temps pour descendre une vitre entièrement, en secondes.")] public float dureeDeLaVitre = 3f;

    [Header("Radio")]
    [Tooltip("Station des voitures de ce modèle. Vide : chacune la sienne, au hasard.")] public StationRadio stationDeDepart;
    [Tooltip("Position du bouton de volume au départ.")] [Range(0, 10)] public int cranDeDepart = 6;
    [Tooltip("Part des voitures dont la radio est allumée.")] [Range(0f, 1f)] public float radioAllumee = 0.65f;
    [Tooltip("Milieu de l'écran de l'autoradio.")] public Vector3 placeDeLEcran;
    [Tooltip("Largeur et hauteur. Zéro : pas d'écran.")] public Vector2 tailleDeLEcran;
    [Tooltip("Penché en arrière de tant de degrés.")] public float inclinaisonDeLEcran;

    [Header("Volant")]
    [Tooltip("Rayon du cercle, au milieu du boudin.")] public float rayonDuVolant = 0.187f;
    [Tooltip("Rayon du boudin.")] public float rayonDuBoudin = 0.0145f;
    [Tooltip("Distance entre le pivot et le plan du cercle, vers le conducteur.")] public float hauteurDuCercle;
    [Tooltip("La colonne peut sortir de cette distance vers le conducteur, en mètres.")] public float reglageDuVolant = 0.04f;
    [Tooltip("Angle du volant pour 1° aux roues.")] public float rapportDeDirection = 15f;
    [Tooltip("Vitesse maximale du volant affiché, en degrés par seconde.")] public float vitesseDuVolant = 700f;
    [Tooltip("Au clavier, les roues démarrent d'un coup ; de vrais bras mettent un instant à lancer le volant. En degrés par seconde carrée.")] public float elanDuVolant = 5500f;

    [Header("Boîte de vitesses (affichage seulement)")]
    [Tooltip("Vitesse au régime maximal, pour chaque rapport, en part de la vitesse maximale de la voiture.")]
    public float[] vitesseParRapport = { 0.21f, 0.38f, 0.58f, 0.79f, 1.05f };
    public float vitesseMarcheArriere = 0.2f;
    public float ralenti = 850f, regimeMaximum = 6200f;
    [Tooltip("Inclinaison du levier : de gauche à droite (x), d'arrière en avant (y), en degrés. Première, seconde... puis marche arrière.")]
    public Vector2[] grille = { new Vector2(-8f, 9f), new Vector2(-8f, -9f), new Vector2(0f, 9f), new Vector2(0f, -9f), new Vector2(8f, 9f) };
    public Vector2 grilleArriere = new Vector2(8f, -9f);

    [Header("Compteurs (degrés depuis la position dessinée, dans le sens des aiguilles d'une montre)")]
    public float regimeParMille = 37.3f;
    public float regimeAuRepos = 830f;
    public float degresParKmh = 1.0875f;

    [Header("Sièges")]
    [Tooltip("Inclinaison du dossier depuis la verticale dans le modèle, en degrés.")] public float dossier = 22f;
    [Tooltip("Réglage possible du dossier, en degrés depuis la verticale.")] public Vector2 reglageDossier = new Vector2(12f, 36f);
    [Tooltip("Le siège peut descendre de cette distance pour une personne très grande.")] public float baisseDuSiege = 0.03f;
    [Tooltip("Le siège peut reculer (x) ou avancer (y) de cette distance.")] public Vector2 courseDuSiege = new Vector2(0.10f, 0.12f);
    [Tooltip("Hauteur du plafond au-dessus de l'articulation de la hanche, à la tête.")] public float hauteurSousPlafond = 0.86f;
    [Tooltip("Hauteur du plancher sous les pédales.")] public float plancher = 0.2f;

    private void OnValidate()
    {
        foreach (var p in pieces) p.nom = $"{p.piece} ({p.objet})";
        foreach (var c in contacts) c.nom = c.suit == PieceVehicule.Aucune ? c.contact.ToString() : $"{c.contact} (suit {c.suit})";
    }
}
