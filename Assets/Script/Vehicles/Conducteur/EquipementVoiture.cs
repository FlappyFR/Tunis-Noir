using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Ce que les commandes de l'habitacle mettent en marche : contact, klaxon, clignotants, phares, essuie-glaces, vitres, frein à main,
/// avec leurs lampes, leurs voyants et leurs sons. Les gestes du conducteur l'appellent au contact du doigt. N'a aucun effet sur la conduite.
/// </summary>
[DefaultExecutionOrder(13)] // après Habitacle et Portiere
[RequireComponent(typeof(Habitacle))]
[DisallowMultipleComponent]
public class EquipementVoiture : MonoBehaviour
{
    [Header("Clignotants")]
    [Tooltip("Durée d'un tic, en secondes.")] [SerializeField] private float tic = 0.34f;
    [Tooltip("Le volant doit être allé plus loin que x, puis être revenu à moins de y degrés : la manette revient toute seule.")] [SerializeField] private Vector2 retour = new Vector2(60f, 18f);

    [Header("Phares")]
    [SerializeField] private float portee = 55f;
    [SerializeField] private float puissance = 120f;
    [SerializeField] private Vector2 ouverture = new Vector2(22f, 68f);
    [Tooltip("Inclinaison vers le sol, en degrés.")] [SerializeField] private float plongee = 2.5f;

    [Header("Essuie-glaces")]
    [Tooltip("Durée d'un aller-retour : lent, puis rapide.")] [SerializeField] private Vector2 balayage = new Vector2(1.35f, 0.85f);

    private enum Lampe { Phare, Brouillard, Feu, Stop, Clignotant, VitreRouge, Cadran, Aiguille, Ecran }
    private enum Voyant { Gauche, Droite, Phares, Ceinture, Frein, Batterie, Huile, Moteur }

    private class Ampoule
    {
        public Lampe type;
        public int cote;                    // -1 = gauche, 1 = droite, 0 = au milieu
        public string piece;                // pièce qui peut se détacher
        public Color couleur;
        public float niveau = -1f;
        public readonly List<(Renderer rendu, int matiere)> surfaces = new List<(Renderer, int)>();
    }

    private static readonly int Emission = Shader.PropertyToID("_EmissionColor"), Couleur = Shader.PropertyToID("_BaseColor"), Decoupe = Shader.PropertyToID("_BaseMap_ST");
    private static MaterialPropertyBlock bloc;

    private readonly List<Ampoule> ampoules = new List<Ampoule>();
    private readonly MeshRenderer[] voyants = new MeshRenderer[8];
    private readonly Light[] phares = new Light[2], rouges = new Light[2];
    private readonly Light[,] oranges = new Light[2, 2];
    private Habitacle h;
    private LectureConduite c;
    private SonsVehicule sons;
    private VehicleDetachableParts pieces;
    private AudioSource avertisseur, moteurDeVitre, moteur, roulement;
    private float phase, commodo, commodoDroit, plusLoin, essuie, levier, clef, clefVoulue, attenteVoyants, ouvreFrein;
    private int coteVitre, imageVitre = -10;
    private bool allumee, freinAvant, essuieEnCours, contactAvant, demarreur, contactMain;

    /// <summary>Le courant passe : tableau de bord, clignotants, vitres.</summary>
    public bool Contact => c.MoteurAllume || contactMain;
    public bool PharesAllumes { get; private set; }
    public bool Detresse { get; private set; }
    /// <summary>-1 = gauche, 0 = aucun, 1 = droite.</summary>
    public int Clignotant { get; private set; }
    /// <summary>Les lampes des clignotants sont allumées en ce moment.</summary>
    public bool LampesOranges => allumee;
    /// <summary>0 = arrêt, 1 = lent, 2 = rapide.</summary>
    public int EssuieGlaces { get; private set; }
    public bool Klaxonne { get; private set; }
    /// <summary>Ceinture du conducteur pas mise (voyant).</summary>
    public bool CeintureOubliee { get; set; }
    /// <summary>Part d'ouverture d'une vitre, de 0 à 1. Une portière arrachée ou ouverte compte aussi.</summary>
    public float VitreOuverte(int cote) => h.Valeur(Vitre(cote)) / Mathf.Max(0.01f, h.Course(Vitre(cote)));
    /// <summary>La clé, dans sa serrure, en degrés.</summary>
    public float Clef => clef;

    private static PieceVehicule Vitre(int cote) => cote < 0 ? PieceVehicule.VitreGauche : PieceVehicule.VitreDroite;

    private void Awake()
    {
        h = GetComponent<Habitacle>();
        c = GetComponent<LectureConduite>();
        TryGetComponent(out pieces);
        sons = h.Fiche != null && h.Fiche.sons != null ? h.Fiche.sons : ScriptableObject.CreateInstance<SonsVehicule>();
        bloc ??= new MaterialPropertyBlock();
        TrouverLesLampes();
        CreerLesVoyants();
    }

    private void Start()
    {
        foreach (int cote in new[] { -1, 1 })
        {
            var p = Portiere.De(h, cote);
            if (p == null) continue;
            p.Ouverte += x => Son(sons.portiereOuvre, h.Point(x.Poignee), 1.5f, 30f);
            p.Claquee += (x, vitesse) => Son(sons.portiereClaque, h.Point(x.Poignee), 2f, 45f, Mathf.Lerp(0.35f, 1f, Mathf.InverseLerp(20f, 200f, Mathf.Abs(vitesse))));
        }
    }

    private void OnEnable() { if (pieces != null) pieces.PartChanged += SurPiece; }
    private void OnDisable()
    {
        if (pieces != null) pieces.PartChanged -= SurPiece;
        Klaxonne = false;
        foreach (var s in new[] { avertisseur, moteurDeVitre, moteur, roulement }) if (s != null) s.Stop();
    }

    private void SurPiece(string nom, VehiclePartState etat) { foreach (var a in ampoules) if (a.piece == nom) a.niveau = -1f; }

    private void Son(SonVarie son, Vector3 ou, float pres = 1.2f, float loin = 18f, float volume = 1f) => SonsDuJeu.Jouer(son, ou, pres, loin, volume, transform);
    private void Son(SonVarie son, ContactVehicule ou, float volume = 1f) => Son(son, h.Point(ou), 1.2f, 18f, volume);

    // ------------------------------------------------------------------
    // Commandes, appelées au contact de la main
    // ------------------------------------------------------------------

    /// <summary>La clé tourne : 0 = retirée ou coupée, 1 = contact, 2 = démarreur.</summary>
    public void TournerLaClef(int cran)
    {
        clefVoulue = cran == 0 ? 0f : cran == 1 ? 45f : 70f;
        contactMain = cran > 0;
        if (cran != 2) demarreur = false;
        Son(sons.clef, ContactVehicule.Clef);
    }

    /// <summary>Le démarreur tourne : il prend presque tout le courant, l'écran de la radio faiblit.</summary>
    public event System.Action Demarre;

    /// <summary>Bruit du démarreur : le moteur prend, ou bien il tousse.</summary>
    public void Demarrer(bool prend)
    {
        Demarre?.Invoke();
        demarreur = !prend;
        Son(prend ? sons.demarrage : sons.tousse, transform.TransformPoint(0f, 0.6f, 1.4f), 2.5f, 45f);
    }

    /// <summary>À appeler à chaque image tant que la main appuie.</summary>
    public void Klaxonner() => imageKlaxon = Time.frameCount;
    private int imageKlaxon = -10;
    private float finDuBlocage = -1f;
    /// <summary>Après un gros choc, le klaxon reste coincé tant de secondes.</summary>
    public void BloquerLeKlaxon(float duree) => finDuBlocage = Time.time + duree;

    /// <summary>Commande à distance : les clignotants s'allument tant de fois, avec un petit bip à chaque fois.</summary>
    public void Signaler(int fois) => (debutDuSignal, finDuSignal) = (Time.time, Time.time + fois * Eclat * 2f);
    /// <summary>« Où es-tu ? » : klaxon et phares, par coups, pendant tant de secondes.</summary>
    public void Appeler(float duree) => (debutDeLAppel, finDeLAppel) = (Time.time, Time.time + duree);
    public bool Signale => Time.time < finDuSignal;
    public bool Appelle => Time.time < finDeLAppel;
    private const float Eclat = 0.2f;
    private float debutDuSignal, finDuSignal = -1f, debutDeLAppel, finDeLAppel = -1f;
    private bool SignalAllume => Signale && Mathf.Repeat(Time.time - debutDuSignal, Eclat * 2f) < Eclat;
    private bool Coup => Appelle && Mathf.Repeat(Time.time - debutDeLAppel, 0.6f) < 0.36f;
    private bool Bip => Signale && Mathf.Repeat(Time.time - debutDuSignal, Eclat * 2f) < 0.07f;

    /// <summary>-1 = gauche, 1 = droite. Une deuxième fois du même côté : arrêt.</summary>
    public void MettreUnClignotant(int cote)
    {
        if (Detresse) { Detresse = false; Clignotant = 0; }
        else Clignotant = Clignotant == cote ? 0 : cote;
        phase = plusLoin = 0f;
        Son(sons.manette, ContactVehicule.CommodoGauche);
    }

    public void BasculerLaDetresse()
    {
        Detresse = !Detresse;
        Clignotant = 0;
        phase = 0f;
        Son(sons.bouton, ContactVehicule.Detresse);
    }

    public void BasculerLesPhares() { PharesAllumes = !PharesAllumes; Son(sons.manette, ContactVehicule.CommodoGauche); }

    public void ReglerLesEssuieGlaces() { EssuieGlaces = (EssuieGlaces + 1) % 3; Son(sons.manette, ContactVehicule.CommodoDroit); }

    /// <summary>À appeler à chaque image tant que le doigt reste sur le bouton. sens : 1 = descendre, -1 = remonter.</summary>
    public void BougerLaVitre(int cote, int sens)
    {
        if (!Contact || !h.A(Vitre(cote))) return;
        float course = h.Course(Vitre(cote)), avant = h.Valeur(Vitre(cote));
        float maintenant = Mathf.Clamp(avant + sens * course / Mathf.Max(0.3f, h.Fiche.dureeDeLaVitre) * Time.deltaTime, 0f, course);
        if (maintenant == avant) return;
        if (Time.frameCount - imageVitre > 1) Son(sons.vitreDebut, cote < 0 ? ContactVehicule.VitreGauche : ContactVehicule.VitreDroite, 0.6f);
        h.Glisser(Vitre(cote), maintenant);
        (imageVitre, coteVitre) = (Time.frameCount, cote);
        if (maintenant <= 0f || maintenant >= course) Son(sons.vitreFin, cote < 0 ? ContactVehicule.VitreGauche : ContactVehicule.VitreDroite, 0.7f);
    }

    /// <summary>Clic de la boucle, ou bruit de la sangle qui s'enroule.</summary>
    public void SonDeCeinture(bool clic, Vector3 ou) => Son(clic ? sons.ceintureClic : sons.ceintureEnroule, ou, 1f, 12f);
    public void SonDeBouton(Vector3 ou) => Son(sons.bouton, ou, 1f, 12f);
    /// <summary>Un coup du plat de la main sur le tableau de bord : le même plastique creux qu'une portière, en plus petit.</summary>
    public void CoupSurLeTableau(Vector3 ou) => Son(sons.portiereClaqueDedans, ou, 1f, 12f, 0.35f);

    // ------------------------------------------------------------------
    // Chaque image
    // ------------------------------------------------------------------

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f || h.Fiche == null) return;
        if (c.MoteurAllume) { contactMain = false; if (clefVoulue < 45f) clefVoulue = 45f; }
        else if (contactAvant && !contactMain) clefVoulue = 0f; // moteur coupé
        contactAvant = c.MoteurAllume;
        if (Time.time < finDuBlocage || Coup) Klaxonner();

        Pieces(dt);
        Clignoter(dt);
        Balayer(dt);
        Eclairer(dt);
        Voyants();
        Boucles(dt);
    }

    private void Pieces(float dt)
    {
        clef = Mathf.MoveTowards(clef, clefVoulue, 420f * dt);
        h.Tourner(PieceVehicule.Clef, clef);
        commodo = Mathf.MoveTowards(commodo, -Clignotant * h.Course(PieceVehicule.CommodoGauche), 110f * dt);
        h.Tourner(PieceVehicule.CommodoGauche, commodo);
        commodoDroit = Mathf.MoveTowards(commodoDroit, EssuieGlaces * 0.5f * h.Course(PieceVehicule.CommodoDroit), 110f * dt);
        h.Tourner(PieceVehicule.CommodoDroit, commodoDroit);
        // Le levier claque de cran en cran ; la main le rattrape
        if (Mathf.Abs(c.Vitesse) > 0.8f || (c.MoteurAllume && c.Accelerateur > 0.05f)) FreinDeParking = false;
        bool serre = c.FreinAMain || FreinDeParking;
        if (serre != freinAvant)
        {
            freinAvant = serre;
            if (serre || ouvreFrein > 0.12f) Son(serre ? sons.freinSerre : sons.freinRelache, ContactVehicule.FreinAMain);
        }
        ouvreFrein = serre ? ouvreFrein + dt : 0f;
        levier = Mathf.MoveTowards(levier, serre ? h.Course(PieceVehicule.FreinAMain) : 0f, h.Course(PieceVehicule.FreinAMain) / (serre ? 0.13f : 0.18f) * dt);
        h.Tourner(PieceVehicule.FreinAMain, levier);
        h.Glisser(PieceVehicule.Detresse, Detresse ? h.Course(PieceVehicule.Detresse) * 0.6f : 0f);
    }

    /// <summary>Frein à main serré par le conducteur en se garant. Seulement le levier : la conduite garde la voiture immobile toute seule.</summary>
    public bool FreinDeParking { get; set; }

    private void Clignoter(float dt)
    {
        if (Clignotant != 0)
        {
            // Une fois le virage pris, la manette revient toute seule
            float tourne = h.AngleVolant * Clignotant;
            plusLoin = Mathf.Max(plusLoin, tourne);
            if (plusLoin > retour.x && tourne < retour.y) { Clignotant = 0; Son(sons.manette, ContactVehicule.CommodoGauche, 0.7f); }
        }
        bool marche = Detresse || (Clignotant != 0 && Contact);
        bool avant = allumee;
        phase = marche ? phase + dt : 0f;
        allumee = marche && Mathf.Repeat(phase, tic * 2f) < tic || SignalAllume;
        if (allumee != avant && marche) Son(allumee ? sons.clignotantTic : sons.clignotantTac, transform.TransformPoint(-0.37f, 0.8f, 0.45f), 0.9f, 10f);
    }

    private void Balayer(float dt)
    {
        float duree = EssuieGlaces == 2 ? balayage.y : balayage.x;
        // Le balai finit toujours sa course avant de s'arrêter
        if ((EssuieGlaces > 0 && Contact) || (essuie > 0f && Contact))
        {
            float avant = essuie;
            essuie += dt / duree;
            if (avant == 0f || (avant < 0.5f && essuie >= 0.5f)) Son(sons.essuieGlace, transform.TransformPoint(0f, 1.05f, 0.85f), 1.2f, 14f);
            if (essuie >= 1f) essuie = EssuieGlaces > 0 ? essuie - 1f : 0f;
            if (EssuieGlaces > 0 && avant > essuie) Son(sons.essuieGlace, transform.TransformPoint(0f, 1.05f, 0.85f), 1.2f, 14f);
        }
        float u = 0.5f - 0.5f * Mathf.Cos(essuie * Mathf.PI * 2f);
        h.Tourner(PieceVehicule.BalaiGauche, u * h.Course(PieceVehicule.BalaiGauche));
        h.Tourner(PieceVehicule.BalaiDroit, u * h.Course(PieceVehicule.BalaiDroit));
    }

    // ------------------------------------------------------------------
    // Lampes
    // ------------------------------------------------------------------

    private void TrouverLesLampes()
    {
        foreach (var r in GetComponentsInChildren<MeshRenderer>(true))
        {
            var m = r.sharedMaterials;
            for (int i = 0; i < m.Length; i++)
            {
                if (m[i] == null) continue;
                string n = m[i].name;
                Lampe? type = n.Contains("Light_Head") ? Lampe.Phare : n.Contains("Light_Fog") ? Lampe.Brouillard : n.Contains("Light_Tail") ? Lampe.Feu : n.Contains("Light_Brake") ? Lampe.Stop
                    : n.Contains("Light_Indicator") ? Lampe.Clignotant : n.Contains("LensRed") ? Lampe.VitreRouge : n.Contains("GaugesRed") ? Lampe.Aiguille : n.Contains("Light_Gauges") ? Lampe.Cadran
                    : n.EndsWith("_Panel") ? Lampe.Ecran : (Lampe?)null;
                if (type == null) continue;
                Transform piece = r.transform;
                while (piece.parent != null && piece.parent != transform) piece = piece.parent;
                int cote = type == Lampe.Clignotant ? (n.EndsWith("_L") ? -1 : 1) : type >= Lampe.Cadran ? 0 : piece.name.EndsWith("_L") ? -1 : piece.name.EndsWith("_R") ? 1 : 0;
                string nom = piece.name.Replace("Glass_", "");
                var a = ampoules.Find(x => x.type == type && x.cote == cote && x.piece == nom);
                if (a == null)
                    ampoules.Add(a = new Ampoule
                    {
                        type = type.Value, cote = cote, piece = nom,
                        couleur = type switch
                        {
                            Lampe.Phare => new Color(1f, 0.93f, 0.80f) * 9f, Lampe.Brouillard => new Color(1f, 0.93f, 0.80f) * 5f,
                            Lampe.Feu => new Color(1f, 0.06f, 0.03f) * 3f, Lampe.Stop => new Color(1f, 0.08f, 0.04f) * 9f,
                            Lampe.Clignotant => new Color(1f, 0.42f, 0.04f) * 9f, Lampe.VitreRouge => new Color(0.55f, 0.018f, 0.014f),
                            Lampe.Aiguille => new Color(1f, 0.08f, 0.02f), Lampe.Cadran => new Color(0.75f, 0.75f, 0.70f), _ => Color.white,
                        },
                    });
                a.surfaces.Add((r, i));
            }
        }
    }

    private void Eclairer(float dt)
    {
        bool contact = Contact, feux = PharesAllumes && contact || Coup;
        bool stop = c.Conduite && c.Frein > 0.05f;
        foreach (var a in ampoules)
        {
            float voulu = a.type switch
            {
                Lampe.Phare => feux ? 1f : 0f,
                Lampe.Brouillard => 0f,
                Lampe.Feu => feux ? 1f : 0f,
                Lampe.Stop => stop ? 1f : 0f,
                Lampe.Clignotant => allumee && (Detresse || Signale || Clignotant == a.cote) ? 1f : 0f,
                Lampe.VitreRouge => stop ? 1.8f : feux ? 0.55f : 0f,
                // Le tableau de bord s'éclaire avec les phares ; de jour, une lueur
                Lampe.Cadran => !contact ? 0f : feux ? 1f : 0.35f,
                Lampe.Aiguille => !contact ? 0f : feux ? 1f : 0.7f,
                _ => contact ? (feux ? 1f : 0.8f) : 0f,
            };
            // Fil arraché : plus de lumière
            if (voulu > 0f && pieces != null && a.type < Lampe.Cadran && pieces.GetState(a.piece) == VehiclePartState.Detached) voulu = 0f;
            // Une ampoule chauffe vite et refroidit un peu plus lentement
            float n = a.niveau < 0f ? voulu : Mathf.MoveTowards(a.niveau, voulu, dt / (voulu > a.niveau ? 0.05f : 0.09f) * Mathf.Max(1f, voulu));
            if (n == a.niveau) continue;
            a.niveau = n;
            foreach (var (rendu, matiere) in a.surfaces)
            {
                if (rendu == null) continue;
                rendu.GetPropertyBlock(bloc, matiere);
                bloc.SetColor(Emission, a.couleur * n);
                rendu.SetPropertyBlock(bloc, matiere);
            }
        }
        for (int i = 0; i < 2; i++)
        {
            int cote = i * 2 - 1;
            Lumiere(ref phares[i], Niveau(Lampe.Phare, cote) * puissance, i == 0 ? "Point_Headlight_L" : "Point_Headlight_R", new Color(1f, 0.94f, 0.83f), portee, true);
            Lumiere(ref rouges[i], Mathf.Max(Niveau(Lampe.Feu, cote) * 0.12f, Niveau(Lampe.Stop, cote) * 0.45f), i == 0 ? "Point_Taillight_L" : "Point_Taillight_R", new Color(1f, 0.07f, 0.04f), 3f, false);
            float orange = allumee && (Detresse || Signale || Clignotant == cote) ? 0.3f : 0f;
            Lumiere(ref oranges[i, 0], orange * (Entier("Headlight", cote) ? 1f : 0f), i == 0 ? "Point_Headlight_L" : "Point_Headlight_R", new Color(1f, 0.45f, 0.05f), 2.2f, false);
            Lumiere(ref oranges[i, 1], orange * (Entier("Taillight", cote) ? 1f : 0f), i == 0 ? "Point_Taillight_L" : "Point_Taillight_R", new Color(1f, 0.45f, 0.05f), 2.2f, false);
        }
    }

    private bool Entier(string piece, int cote) => pieces == null || pieces.GetState(piece + (cote < 0 ? "_L" : "_R")) != VehiclePartState.Detached;

    private float Niveau(Lampe type, int cote)
    {
        float n = 0f;
        foreach (var a in ampoules) if (a.type == type && a.cote == cote) n = Mathf.Max(n, a.niveau);
        return n;
    }

    private void Lumiere(ref Light l, float intensite, string repere, Color couleur, float distance, bool faisceau)
    {
        if (l == null)
        {
            if (intensite <= 0f) return;
            Transform ou = transform.Find(repere);
            l = new GameObject(faisceau ? "Faisceau" : "Lueur").AddComponent<Light>();
            l.transform.SetParent(transform, false);
            float avant = ou != null && transform.InverseTransformPoint(ou.position).z > 0f ? 1f : -1f;
            l.transform.localPosition = (ou != null ? transform.InverseTransformPoint(ou.position) : Vector3.zero) + Vector3.forward * (avant * (faisceau ? 0.08f : 0.16f));
            l.type = faisceau ? LightType.Spot : LightType.Point;
            l.color = couleur;
            l.range = distance;
            if (faisceau)
            {
                l.transform.localRotation = Quaternion.Euler(plongee, 0f, 0f);
                l.innerSpotAngle = ouverture.x;
                l.spotAngle = ouverture.y;
                l.shadows = LightShadows.Hard;
                l.shadowNearPlane = 0.3f;
            }
        }
        l.enabled = intensite > 0.001f;
        l.intensity = intensite;
    }

    // ------------------------------------------------------------------
    // Voyants
    // ------------------------------------------------------------------

    private void CreerLesVoyants()
    {
        if (h.Fiche == null || h.Fiche.voyants == null) return;
        // Sur le plan des cadrans : flèches et phares en haut, alertes en bas
        Vector3 n = new Vector3(0f, 0.243f, -0.970f), haut = Vector3.ProjectOnPlane(Vector3.up, n).normalized;
        var places = new[] { new Vector2(-0.015f, 0.039f), new Vector2(0.015f, 0.039f), new Vector2(0f, 0.036f), new Vector2(-0.0155f, -0.034f), new Vector2(-0.0052f, -0.034f), new Vector2(0.0052f, -0.034f), new Vector2(0.0155f, -0.034f), new Vector2(0f, -0.024f) };
        Color vert = new Color(0.1f, 1f, 0.2f), rouge = new Color(1f, 0.08f, 0.04f);
        var couleurs = new[] { vert, vert, vert, rouge, rouge, rouge, rouge, new Color(1f, 0.55f, 0.05f) };
        var carre = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
        for (int i = 0; i < voyants.Length; i++)
        {
            var o = new GameObject("Voyant_" + (Voyant)i);
            o.layer = gameObject.layer;
            o.transform.SetParent(transform, false);
            o.transform.SetLocalPositionAndRotation(h.Fiche.placeDesVoyants + Vector3.right * places[i].x + haut * places[i].y + n * 0.0012f, Quaternion.LookRotation(-n, haut));
            o.transform.localScale = Vector3.one * (i < 2 ? 0.0115f : 0.0095f);
            o.AddComponent<MeshFilter>().sharedMesh = carre;
            var r = voyants[i] = o.AddComponent<MeshRenderer>();
            r.sharedMaterial = h.Fiche.voyants;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            bloc.Clear();
            bloc.SetColor(Couleur, couleurs[i]);
            bloc.SetVector(Decoupe, new Vector4(1f / voyants.Length, 1f, i / (float)voyants.Length, 0f));
            r.SetPropertyBlock(bloc);
            r.enabled = false;
        }
        bloc.Clear();
    }

    /// <summary>Ce voyant est allumé (tests) : Gauche, Droite, Phares, Ceinture, Frein, Batterie, Huile, Moteur.</summary>
    public bool VoyantAllume(string nom) => System.Enum.TryParse(nom, out Voyant v) && voyants[(int)v] != null && voyants[(int)v].enabled;

    private void Voyants()
    {
        if (voyants[0] == null) return;
        bool contact = Contact, coupe = contact && !c.MoteurAllume;
        // Après le démarrage, l'huile et la batterie mettent un instant à s'éteindre
        attenteVoyants = coupe ? 0.7f : Mathf.Max(0f, attenteVoyants - Time.deltaTime);
        void Mettre(Voyant v, bool oui) { var r = voyants[(int)v]; if (r.enabled != oui) r.enabled = oui; }
        Mettre(Voyant.Gauche, allumee && (Detresse || Clignotant < 0));
        Mettre(Voyant.Droite, allumee && (Detresse || Clignotant > 0));
        Mettre(Voyant.Phares, contact && PharesAllumes);
        Mettre(Voyant.Ceinture, contact && CeintureOubliee);
        Mettre(Voyant.Frein, contact && (c.FreinAMain || attenteVoyants > 0.35f));
        Mettre(Voyant.Batterie, contact && attenteVoyants > 0f);
        Mettre(Voyant.Huile, contact && attenteVoyants > 0.2f);
        Mettre(Voyant.Moteur, contact && (attenteVoyants > 0f || Abime));
    }

    private SonMoteur vraiMoteur;
    private VehicleDamage degats;
    /// <summary>Le moteur a souffert : voyant orange, démarrage difficile.</summary>
    public bool Abime => (degats != null || TryGetComponent(out degats)) && degats.Sante != null && degats.Sante.Proportion < 0.5f;

    // ------------------------------------------------------------------
    // Sons qui durent
    // ------------------------------------------------------------------

    private void Boucles(float dt)
    {
        Klaxonne = Time.frameCount - imageKlaxon <= 1;
        Tourner(ref avertisseur, sons.klaxon, new Vector3(0f, 0.45f, 1.9f), 4f, 120f, Klaxonne ? sons.volumeDuKlaxon : Bip ? sons.volumeDuKlaxon * 0.16f : 0f, Bip && !Klaxonne ? 2.2f : 1f, dt / 0.03f, "Klaxon");
        Tourner(ref moteurDeVitre, sons.vitre, new Vector3(0.8f * coteVitre, 0.6f, 0.2f), 1f, 12f, Time.frameCount - imageVitre <= 1 ? sons.volumeDeLaVitre : 0f, 1f, dt / 0.05f, "Vitre");
        if (Klaxonne) Mixage.Choc();
        // Moteur : SonMoteur le joue avec de vraies boucles. S'il est coupé, le même enregistrement, plus aigu et plus fort quand il monte en régime
        bool ancien = !(vraiMoteur != null || TryGetComponent(out vraiMoteur)) || !vraiMoteur.Remplace;
        float regime = c.Regime / Mathf.Max(1f, h.Fiche.ralenti);
        Tourner(ref moteur, sons.ralenti, new Vector3(0f, 0.6f, 1.3f), 2.2f, 60f, ancien && c.MoteurAllume ? sons.volumeDuMoteur * Mathf.Clamp(0.55f + 0.12f * (regime - 1f) + 0.35f * c.Accelerateur, 0f, 1f) : 0f,
                Mathf.Clamp(Mathf.Pow(Mathf.Max(0.5f, regime), 0.6f), 0.7f, 2.9f), dt / 0.25f, "Moteur");
        float vite = Mathf.InverseLerp(8f, 120f, Mathf.Abs(c.VitesseKmh)) * Mathf.Clamp01(c.RouesAuSol / 2f);
        Tourner(ref roulement, sons.route, new Vector3(0f, 0.4f, 0f), 2f, 35f, sons.volumeDeLaRoute * Mathf.Sqrt(vite) * (1f + 0.8f * Mathf.Max(VitreOuverte(-1), VitreOuverte(1))), Mathf.Lerp(0.72f, 1.2f, vite), dt / 0.3f, "Roulement");
    }

    private void Tourner(ref AudioSource s, AudioClip fichier, Vector3 place, float pres, float loin, float volume, float ton, float pas, string nom)
    {
        if (fichier == null) return;
        if (s == null)
        {
            if (volume <= 0f) return;
            s = SonsDuJeu.Boucle(transform, place, fichier, pres, loin, nom, nom == "Klaxon" ? RangSon.Chocs : nom == "Moteur" ? RangSon.Moteur : nom == "Roulement" ? RangSon.Vent : RangSon.Autres);
            s.volume = 0f;
        }
        s.volume = Mathf.MoveTowards(s.volume, volume, pas);
        s.pitch = Mathf.Lerp(s.pitch, ton, Mathf.Clamp01(Time.deltaTime / 0.08f));
        if (s.volume > 0f && !s.isPlaying) { s.time = Random.value * fichier.length * 0.9f; s.pitch = ton; s.Play(); }
        else if (s.volume <= 0f && s.isPlaying) s.Stop();
    }
}
