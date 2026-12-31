using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Tous les gestes du personnage. Le code ne connaît que ces noms, jamais un fichier d'animation.
/// Les numéros sont enregistrés dans le catalogue : on peut en ajouter, jamais les changer.
/// </summary>
public enum Geste
{
    Attente = 0, AttenteAppui = 1, AttenteBras = 2, AttenteRegard = 3, AttenteEpaules = 4, AttenteEssouffle = 5,
    Pivot90G = 10, Pivot90D = 11, Pivot180G = 12, Pivot180D = 13, PivotAccroupi90G = 14, PivotAccroupi90D = 15,
    Marche = 20, DepartMarche = 21, ArretMarche = 22, Trot = 23, DepartTrot = 24, ArretTrot = 25,
    Sprint = 26, ArretSprint = 27, DemiTourG = 28, DemiTourD = 29,
    Accroupi = 30, AccroupiMarche = 31, AccroupiRapide = 32, EntrerAccroupi = 33, SortirAccroupi = 34,
    ViseeAvant = 40, ViseeAvantDroite = 41, ViseeDroite = 42, ViseeArriereDroite = 43,
    ViseeArriere = 44, ViseeArriereGauche = 45, ViseeGauche = 46, ViseeAvantGauche = 47,
    RouladeTorpille = 48, // projeté d'une voiture : il tourne sur le flanc
    SautDepart = 50, SautEnLair = 51, ReceptionSouple = 52, ReceptionFlechie = 53, ReceptionLourde = 54, Roulade = 55,
    VolAllonge = 56, RouladeReprise = 57, SautCourseG = 58, SautCourseD = 59, // en course : appel du pied gauche ou droit
    Enjamber = 60, Monter = 61, SeHisser = 62, AttraperBord = 63,
    EchelleMonter = 64, EchelleDescendre = 65, EchelleEntrer = 66, EchelleSortir = 67,
    MonterPas = 68, // un seul grand pas, pour un obstacle de moins de 60 cm
    AppuiMur = 69, // un pied contre le mur pour atteindre un bord trop haut
    DescendreMain = 70, DescendreAssis = 71, DescendreSuspendre = 72,
    SuspenduAttente = 73, SuspenduGauche = 74, SuspenduDroite = 75, SuspenduRemonter = 76,
    RattraperBord = 77, DoigtsGlissent = 78, RemonterElan = 79,
    ReleverDos = 80, ReleverVentre = 81, Trebucher = 82, TrebucherArriere = 83, Vaciller = 84,
    MarcheEau = 90, Surplace = 91, Brasse = 92, Crawl = 93, SurplaceDessous = 94, NageLente = 95, NageRapide = 96, ManqueAir = 97,
    PlongeonCanard = 98, PlongeonTete = 99, SautPieds = 100, GrandeInspiration = 101, Toux = 102, SortieBord = 103,
    CouvertEntrer = 110, CouvertAttente = 111, CouvertDeplacement = 112, CouvertPencher = 113, CouvertAveugle = 114,
    CouvertBasEntrer = 115, CouvertBasAttente = 116, CouvertBasDeplacement = 117, CouvertBasViser = 118, CouvertBasAveugle = 119,
    PorteMarche = 120, PorteTrot = 121, PorteEpaule = 122, PorteTirer = 123, PorteBloquee = 124, PorteRebond = 125,
    // Blessés (docs/ZONES_DU_CORPS.md et docs/REACTIONS_AUX_BALLES.md)
    SolDos = 130, SolVentre = 131, SolCote = 132, SolAssis = 133, SolInerte = 134, Ramper = 135, RamperAssis = 136,
    GenouATerreG = 137, GenouATerreD = 138, PlieDouleur = 139, ReleverBlesse = 140,
    Soigner = 141, // un genou au sol, penché sur quelqu'un : les mains sont placées par l'IK
    ChuteGenoux = 150, ChuteAssis = 151, ChuteCote = 152, ChuteTourne = 153, ChuteEmporte = 154, ChuteMur = 155, ChuteRetenu = 156,
    CoupDePoingD = 165, CoupDePoingG = 166,
    ChuteGenouxM = 170, ChuteAssisM = 171, ChuteCoteM = 172, ChuteTourneM = 173, ChuteEmporteM = 174, // les mêmes, en miroir
}

/// <summary>
/// Place de la jambe au moment où le pied touche le sol, dans le repère du personnage.
/// milieu : milieu de la semelle une fois à plat (le pied touche par le talon puis se déroule).
/// </summary>
[Serializable]
public struct PoseDuPied { public Vector3 cheville, milieu, hanche; }

/// <summary>Ce que l'outil mesure tout seul sur un clip, avec le modèle du joueur.</summary>
[Serializable]
public class MesuresClip
{
    public float duree;
    public bool boucle;
    [Tooltip("Vitesse d'origine, en m/s : à cette vitesse, les pieds ne glissent pas sans rien corriger.")] public float vitesse;
    [Tooltip("Moment où le pied gauche se pose, de 0 à 1.")] public float phase;
    [Tooltip("Hauteur moyenne du bassin, en mètres.")] public float bassin;
    [Tooltip("1 = pied posé, 0 = pied levé.")] public AnimationCurve poidsPiedGauche = new AnimationCurve(), poidsPiedDroit = new AnimationCurve();
    [Tooltip("Secondes avant que le pied se pose.")] public AnimationCurve tempsAvantPoseGauche = new AnimationCurve(), tempsAvantPoseDroit = new AnimationCurve();
    [Tooltip("Place de la jambe au moment où le pied se pose, par rapport au personnage.")] public PoseDuPied poseGauche, poseDroite;
    [Tooltip("Chemin du corps pendant le geste (mètres et degrés). Vide pour une boucle.")] public AnimationCurve x = new AnimationCurve(), z = new AnimationCurve(), cap = new AnimationCurve();

    [Tooltip("Hauteur des pieds pendant le geste, en mètres (grimper, descendre). Vide = à plat.")] public AnimationCurve y = new AnimationCurve();
    [Tooltip("Place du bord dans l'animation : distance devant le personnage au départ, puis hauteur. Zéro = ce geste n'utilise pas de bord.")] public Vector2 bord;
    [Tooltip("Moments (début, fin) où chaque main est posée sur le bord, en secondes.")] public Vector2 mainGauche, mainDroite;

    /// <summary>Ce geste passe par un bord : son chemin est corrigé pour tomber sur le vrai.</summary>
    public bool AUnBord => bord != Vector2.zero;

    public Vector3 Chemin(float t) => z.length == 0 ? Vector3.zero : new Vector3(x.Evaluate(t), y.length == 0 ? 0f : y.Evaluate(t), z.Evaluate(t));
    public float Cap(float t) => cap.length == 0 ? 0f : cap.Evaluate(t);
}

/// <summary>
/// Associe chaque geste à une animation (docs/DEPLACEMENT.md, partie 14).
/// Remplacer une animation = glisser la nouvelle dans « clip », ici. Aucun code à toucher : tout est mesuré de nouveau.
/// Fichier utilisé : Assets/Resources/Reglages/CatalogueAnimations.asset.
/// </summary>
[CreateAssetMenu(menuName = "Tunis Noir/Catalogue d'animations", fileName = "CatalogueAnimations", order = 24)]
public class CatalogueAnimations : ScriptableObject
{
    [Serializable]
    public class Mouvement
    {
        public AnimationClip clip;
        [Tooltip("À remplacer avant la sortie du jeu.")] public bool provisoire = true;
        public string source;
        public string lien;
        public MesuresClip mesures = new MesuresClip();
        [HideInInspector] public string mesureSur; // identifie le clip mesuré, pour savoir s'il a changé
    }

    [Serializable]
    public class Entree
    {
        [HideInInspector] public string nom;
        public Geste geste;
        public Mouvement actuel = new Mouvement();
        [Tooltip("L'autre possibilité (ancienne animation, par exemple). Le menu Tunis Noir > Animations permet d'échanger.")]
        public Mouvement autre = new Mouvement();
    }

    public List<Entree> entrees = new List<Entree>();

    private Dictionary<Geste, Entree> index;

    public Entree Trouver(Geste geste)
    {
        if (index == null || index.Count != entrees.Count)
        {
            index = new Dictionary<Geste, Entree>();
            foreach (var e in entrees) index[e.geste] = e;
        }
        return index.TryGetValue(geste, out var r) ? r : null;
    }

    /// <summary>L'animation à jouer pour ce geste, ou null s'il n'y en a pas encore.</summary>
    public Mouvement De(Geste geste)
    {
        var e = Trouver(geste);
        return e != null && e.actuel.clip != null ? e.actuel : null;
    }

    public bool Existe(Geste geste) => De(geste) != null;

    /// <summary>Passe de l'animation actuelle à l'autre possibilité, et inversement.</summary>
    public void Echanger(Geste geste)
    {
        var e = Trouver(geste);
        if (e == null || e.autre.clip == null) return;
        (e.actuel, e.autre) = (e.autre, e.actuel);
        Modifie?.Invoke(geste);
    }

    /// <summary>Un geste a changé d'animation pendant le jeu.</summary>
    public event Action<Geste> Modifie;

    private void OnValidate() { index = null; foreach (var e in entrees) e.nom = e.geste + (e.actuel.clip == null ? " (vide)" : e.actuel.provisoire ? " (provisoire)" : ""); }

    private static CatalogueAnimations parDefaut;

    public static CatalogueAnimations ParDefaut
    {
        get
        {
            if (parDefaut == null) parDefaut = Resources.Load<CatalogueAnimations>("Reglages/CatalogueAnimations");
            return parDefaut;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Oublier() => parDefaut = null;
}
