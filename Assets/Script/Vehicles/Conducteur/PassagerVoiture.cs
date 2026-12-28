using System;
using UnityEngine;

/// <summary>
/// Un passager (docs/VOITURE.md, partie 7). Il suit le joueur en voiture : il monte à droite quand le joueur est au volant, descend quand il descend.
/// Mêmes gestes que le joueur pour la portière (EntreeSortie), mêmes penchements (PoidsConducteur), sans volant. En virage il tient la poignée du toit,
/// au freinage il tend les bras vers le tableau de bord ; il regarde dehors, le conducteur, la radio, et change parfois la station.
/// À poser sur n'importe quel modèle Humanoid ; il ajoute lui-même ce qui lui manque.
/// </summary>
[DefaultExecutionOrder(64)] // après PoidsIK, avant RegardConducteur et CorpsConducteur
[DisallowMultipleComponent]
public class PassagerVoiture : MonoBehaviour, IOccupant
{
    [Header("Suivre le joueur")]
    [Tooltip("Il monte tout seul dans la voiture que conduit le joueur, si elle est à moins de cette distance. 0 = seulement quand on le lui demande.")]
    [SerializeField] private float suitLeJoueur = 12f;
    [SerializeField] private float marche = 1.5f;
    [SerializeField] private float taille = 1.8f, rayon = 0.28f;

    [Header("Se tenir")]
    [Tooltip("En virage, au-dessus de cette accélération, il prend la poignée du toit. m/s².")] [SerializeField] private float virage = 5f;
    [Tooltip("Au freinage, au-dessus de cette décélération, il tend les bras vers le tableau de bord. m/s².")] [SerializeField] private float freinage = 5f;

    [Header("Radio")]
    [Tooltip("Il change la station de temps en temps, en secondes. 0 = jamais.")] [SerializeField] private Vector2 changeLaStation = new Vector2(45f, 110f);

    public enum Humeur { Dehors, Marche, Monte, Assis, Descend }

    private class Etape
    {
        public string cible;
        public Func<Prise> prise;
        public float aller = 0.3f, ecart = 0.05f, tient = 0.06f;
        public Vector3 detour = Vector3.up, coude, buste;
        public Func<Vector3> yeux;
        public Action contact;
        public Action<float> trajet;
        public Func<float, bool> reste;
    }

    private class Geste { public string nom; public int main; public Etape[] etapes; public Action interrompu; public int etape; public float depuis; public bool touche; }

    private CorpsConducteur corps;
    private RegardConducteur regard;
    private PoidsConducteur poids;
    private EntreeSortie entree;
    private Collider[] collisions;
    private Animator animator;
    private EnterableVehicle voiture;
    private Habitacle h;
    private EmetteurRadio radio;
    private Ceintures ceintures;
    private EquipementVoiture equipement;
    private PoigneeDuToit poignee;
    private Transform parent;
    private PlayerVehicleInteraction joueur;

    private readonly Geste[] gestes = new Geste[2];
    private float lateral, freine, calmeVirage = 10f, calmeFrein = 10f, prochainRegard, prochaineStation, vide, repousse = -1f, attache = -1f;
    private Vector3 buste, elanBuste;
    private bool tientPoignee, tendLesBras;

    public Humeur Etat { get; private set; }
    public bool Assis => Etat == Humeur.Assis;
    /// <summary>Il tient la poignée du toit (la main est arrivée).</summary>
    public bool TientLaPoignee => tientPoignee && corps.Mains[1].Posee && Equals(corps.Mains[1].Cible, "poignée du toit");
    /// <summary>Ses deux bras sont tendus vers le tableau de bord.</summary>
    public bool TendLesBras => tendLesBras;
    /// <summary>Geste en cours de cette main, ou null.</summary>
    public string EnCours(int main) => gestes[main]?.nom;
    /// <summary>Sa main est sur la radio, ou presque.</summary>
    public bool ALaRadio => gestes[0] != null && gestes[0].nom == "station";
    /// <summary>Stations qu'il a changées.</summary>
    public int Changements { get; private set; }
    public CorpsConducteur Corps => corps;
    public string Regarde { get; private set; } = "dehors";

    /// <summary>Le passager de cette voiture, ou null.</summary>
    public static PassagerVoiture De(Component voiture)
    {
        foreach (var p in tous) if (p != null && p.voiture != null && p.voiture.gameObject == voiture.gameObject && p.Etat != Humeur.Dehors && p.Etat != Humeur.Marche) return p;
        return null;
    }
    private static readonly System.Collections.Generic.List<PassagerVoiture> tous = new();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Vider() { tous.Clear(); Automatique = true; }

    /// <summary>Il suit le joueur de lui-même. Coupé pendant les essais.</summary>
    public static bool Automatique { get; set; } = true;

    private T Avoir<T>() where T : Component => TryGetComponent(out T c) ? c : gameObject.AddComponent<T>();

    private void Awake()
    {
        animator = GetComponentInChildren<Animator>();
        corps = Avoir<CorpsConducteur>();
        Avoir<MainsVolant>();       // ne tourne pas, mais EntreeSortie s'en sert pour les mains
        Avoir<PiedsPedales>();
        regard = Avoir<RegardConducteur>();
        poids = Avoir<PoidsConducteur>();
        entree = Avoir<EntreeSortie>();
        if (GetComponentInChildren<Collider>() == null)
        {
            var c = gameObject.AddComponent<CapsuleCollider>();
            (c.height, c.radius, c.center) = (taille, rayon, new Vector3(0f, taille * 0.5f, 0f));
        }
        collisions = GetComponentsInChildren<Collider>();
    }

    private void OnEnable() => tous.Add(this);
    private void OnDisable() { tous.Remove(this); if (h != null && Etat is Humeur.Assis or Humeur.Monte or Humeur.Descend) DescendreToutDeSuite(); }

    // ------------------------------------------------------------------
    // Monter, descendre
    // ------------------------------------------------------------------

    /// <summary>Il va à la portière droite et monte. Faux si la place est prise ou la portière bloquée.</summary>
    public bool Monter(EnterableVehicle v)
    {
        if (Etat != Humeur.Dehors || v == null || !v.TryGetComponent(out Habitacle cabine) || cabine.Fiche == null || De(v) != null || !corps.Corps.Valide) return false;
        if (entree.Bloquee(cabine, v, 1)) return false;
        voiture = v;
        h = cabine;
        Etat = Humeur.Marche;
        return true;
    }

    /// <summary>Il s'assoit tout de suite, sans geste (essais).</summary>
    public bool AssoirToutDeSuite(EnterableVehicle v)
    {
        if (v == null || !v.TryGetComponent(out Habitacle cabine)) return false;
        if (Etat != Humeur.Dehors) DescendreToutDeSuite();
        (voiture, h) = (v, cabine);
        Embarquer(v);
        transform.SetPositionAndRotation(v.transform.position, v.transform.rotation);
        if (!corps.Asseoir(cabine, false)) { Debarquer(v.transform.TransformPoint(1.6f, 0f, -0.5f), v.transform.rotation); return false; }
        SInstaller();
        return true;
    }

    /// <summary>Il descend de son côté. Faux si la portière est bloquée.</summary>
    public bool Descendre()
    {
        if (Etat != Humeur.Assis || !entree.Descendre(false)) return false;
        Arreter();
        SeDetacher();
        Etat = Humeur.Descend;
        return true;
    }

    /// <summary>Il se retrouve debout à côté, sans geste.</summary>
    public void DescendreToutDeSuite()
    {
        if (Etat is Humeur.Dehors or Humeur.Marche) { Etat = Humeur.Dehors; return; }
        entree.Oublier();
        Vector3 p = voiture != null ? voiture.transform.TransformPoint(1.7f, 0f, -0.5f) : transform.position;
        if (voiture != null && SolSous(p, voiture, out float y)) p.y = y;
        Debarquer(p, voiture != null ? Quaternion.Euler(0f, voiture.transform.eulerAngles.y, 0f) : transform.rotation);
    }

    private void SInstaller()
    {
        Etat = Humeur.Assis;
        transform.SetPositionAndRotation(voiture.transform.position, voiture.transform.rotation);
        h.TryGetComponent(out radio); h.TryGetComponent(out ceintures); h.TryGetComponent(out equipement);
        poignee = PoigneeDuToit.De(h);
        prochainRegard = Time.time + UnityEngine.Random.Range(2f, 5f);
        prochaineStation = Time.time + UnityEngine.Random.Range(changeLaStation.x, changeLaStation.y);
        attache = Time.time + 0.6f;
        vide = 0f;
        (calmeVirage, calmeFrein) = (10f, 10f);
    }

    private void SeDetacher()
    {
        attache = -1f;
        poids.Ceinture = false;
        if (ceintures != null && ceintures.Etat(1) != Ceintures.EtatSangle.Rangee) ceintures.Lacher(1);
    }

    // --- IOccupant : ce dont EntreeSortie a besoin
    public EnterableVehicle CurrentVehicle => voiture;
    public bool ResteADroite => true;
    public float Rayon => rayon;
    public float Taille => taille;
    public bool VeutRouler => false;
    public bool VeutMarcher => false;
    public void Demarrer() { }
    public void PrendreLeVolant() { }
    public void LacherLeVolant() { }

    public void Embarquer(EnterableVehicle v)
    {
        voiture = v;
        parent = transform.parent;
        foreach (var c in collisions) if (c != null) c.enabled = false;
        if (TryGetComponent(out CharacterController cc)) cc.enabled = false;
        transform.SetParent(v.transform, true);
        Etat = Humeur.Monte;
    }

    public void Debarquer(Vector3 pieds, Quaternion rotation)
    {
        Arreter();
        SeDetacher();
        transform.SetParent(parent, true);
        transform.SetPositionAndRotation(pieds, Quaternion.Euler(0f, rotation.eulerAngles.y, 0f));
        corps.Lever();
        foreach (var c in collisions) if (c != null) c.enabled = true;
        if (TryGetComponent(out CharacterController cc)) cc.enabled = true;
        Etat = Humeur.Dehors;
        (voiture, h, radio, ceintures, equipement) = (null, null, null, null, null);
    }

    public bool SolSous(Vector3 point, EnterableVehicle v, out float y)
    {
        y = 0f;
        float mieux = float.PositiveInfinity;
        foreach (var t in Physics.RaycastAll(point + Vector3.up * 1f, Vector3.down, 2.5f, ~0, QueryTriggerInteraction.Ignore))
            if (t.distance < mieux && !t.transform.IsChildOf(v.transform) && !t.transform.IsChildOf(transform) && t.normal.y > 0.6f) { mieux = t.distance; y = t.point.y; }
        return !float.IsPositiveInfinity(mieux);
    }

    public bool PlaceLibre(Vector3 pieds, float r, float hauteur, EnterableVehicle v)
    {
        foreach (var c in Physics.OverlapCapsule(pieds + Vector3.up * (r + 0.12f), pieds + Vector3.up * (hauteur - r), r, ~0, QueryTriggerInteraction.Ignore))
            if (!c.transform.IsChildOf(v.transform) && !c.transform.IsChildOf(transform)) return false;
        return true;
    }

    // ------------------------------------------------------------------
    // À pied
    // ------------------------------------------------------------------

    private void Update()
    {
        if (joueur == null) joueur = FindAnyObjectByType<PlayerVehicleInteraction>();
        switch (Etat)
        {
            case Humeur.Dehors: Marcher(0f); Suivre(); break;
            case Humeur.Marche: Approcher(); break;
            case Humeur.Monte: if (!entree.Occupe) { if (corps.Assis) SInstaller(); else Etat = Humeur.Dehors; } break;
            case Humeur.Assis: SurveillerLeConducteur(); break;
        }
    }

    // Le joueur conduit une voiture tout près : il le rejoint
    private void Suivre()
    {
        if (!Automatique || suitLeJoueur <= 0f || joueur == null || !joueur.IsInVehicle || joueur.CurrentVehicle == null) return;
        var v = joueur.CurrentVehicle;
        if (v.Car.HasDriver && v.Car.SpeedKmh < 1f && Vector3.Distance(v.transform.position, transform.position) < suitLeJoueur) Monter(v);
    }

    // Plus personne au volant, voiture arrêtée : il descend
    private void SurveillerLeConducteur()
    {
        if (voiture == null) { DescendreToutDeSuite(); return; }
        bool seul = !voiture.Car.HasDriver && voiture.Car.SpeedKmh < 1f;
        vide = seul ? vide + Time.deltaTime : 0f;
        if (vide < 1.2f || suitLeJoueur <= 0f || !Automatique) return;
        // Retournée ou portière bloquée : il se retrouve dehors, faute de mieux
        if (Vector3.Angle(voiture.transform.up, Vector3.up) > 50f) DescendreToutDeSuite();
        else if (!Descendre()) vide = 0f;
    }

    private void Approcher()
    {
        if (voiture == null || voiture.Car.SpeedKmh > 5f) { Etat = Humeur.Dehors; voiture = null; h = null; return; }
        Transform v = voiture.transform;
        Vector3 ici = v.InverseTransformPoint(transform.position);
        entree.PointPour(h, 1, out Vector3 porte, out Quaternion face);
        Vector3 but = v.InverseTransformPoint(porte);
        // De l'autre côté : il fait le tour par l'arrière ou par l'avant, au plus court
        if (ici.x < 1.0f)
        {
            float bout = ici.z < 0f ? -2.9f : 2.9f;
            but = Mathf.Abs(ici.z) < 2.7f ? new Vector3(Mathf.Min(ici.x, -1.4f), 0f, bout) : new Vector3(1.5f, 0f, bout);
        }
        Vector3 vers = v.TransformPoint(but) - transform.position;
        vers.y = 0f;
        float reste = vers.magnitude;
        bool arrive = but.x > 1f && Mathf.Abs(but.z) < 2f;
        if (arrive && reste < 0.06f)
        {
            Marcher(0f);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, face, 420f * Time.deltaTime);
            if (Quaternion.Angle(transform.rotation, face) < 6f) { if (!entree.MonterADroite(voiture)) { Etat = Humeur.Dehors; voiture = null; h = null; } }
            return;
        }
        float vitesse = Mathf.Min(marche, arrive ? reste * 3f + 0.25f : marche);
        Vector3 pas = vers.normalized * Mathf.Min(vitesse * Time.deltaTime, reste);
        Vector3 p = transform.position + pas;
        if (SolSous(p, voiture, out float y)) p.y = Mathf.MoveTowards(p.y, y, 2f * Time.deltaTime);
        transform.position = p;
        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(vers), 300f * Time.deltaTime);
        Marcher(vitesse);
    }

    private static readonly int Speed = Animator.StringToHash("Speed"), Grounded = Animator.StringToHash("Grounded");
    private bool? aVitesse;
    private void Marcher(float vitesse)
    {
        if (animator == null || !animator.enabled || animator.runtimeAnimatorController == null) return;
        if (!aVitesse.HasValue)
        {
            aVitesse = false;
            animator.applyRootMotion = false;
            foreach (var p in animator.parameters) { if (p.nameHash == Speed) aVitesse = true; if (p.nameHash == Grounded) animator.SetBool(Grounded, true); }
        }
        if (aVitesse.Value) animator.SetFloat(Speed, vitesse, 0.1f, Time.deltaTime);
    }

    // ------------------------------------------------------------------
    // Assis
    // ------------------------------------------------------------------

    private void LateUpdate()
    {
        if (Etat != Humeur.Assis || !corps.Assis || corps.Libre.HasValue || entree.Occupe) return;
        float dt = Time.deltaTime;
        if (dt <= 0f || h == null) return;
        var c = h.Conduite;
        lateral = Mathf.Lerp(lateral, c.AccelerationLaterale, 1f - Mathf.Exp(-dt / 0.10f));
        freine = Mathf.Lerp(freine, -c.AccelerationAvant, 1f - Mathf.Exp(-dt / 0.06f));

        // En virage : la poignée du toit, qu'il garde un peu après
        if (Mathf.Abs(lateral) > virage) { calmeVirage = 0f; tientPoignee = true; }
        else if (Mathf.Abs(lateral) < virage * 0.5f) { calmeVirage += dt; if (calmeVirage > 1.1f) tientPoignee = false; }
        // Au freinage : les bras vers le tableau de bord
        if (freine > freinage && c.VitesseKmh > 8f) { calmeFrein = 0f; tendLesBras = true; }
        else if (freine < freinage * 0.4f) { calmeFrein += dt; if (calmeFrein > 0.35f) tendLesBras = false; }

        if (attache > 0f && Time.time > attache) { attache = -1f; SAttacher(); }
        if (Automatique && changeLaStation.x > 0f && Time.time > prochaineStation)
        {
            prochaineStation = Time.time + UnityEngine.Random.Range(changeLaStation.x, changeLaStation.y);
            ChangerLaStation();
        }

        // La vitre est embuée : il dessine du bout du doigt, une fois par buée
        if (buee == null || buee.gameObject != h.gameObject) h.TryGetComponent(out buee);
        if (buee != null) { if (buee.Valeur < 0.2f) aDessine = false; else if (Automatique && !aDessine && buee.Valeur > 0.45f && c.Acceleration.magnitude < 2f) DessinerSurLaVitre(); }

        Vector3 penche = Vector3.zero;
        for (int i = 0; i < 2; i++)
        {
            bool poigneeDuToit = i == 1 && tientPoignee;
            if ((tendLesBras || poigneeDuToit) && gestes[i] != null) Lacher(i);
            if (gestes[i] != null) { penche += gestes[i].etapes[gestes[i].etape].buste; Avancer(i, dt); }
            else if (poigneeDuToit) TenirLaPoignee();
            else if (tendLesBras) TendreLeBras(i);
            else if (repousse > 0f && i == 0 && Time.time < repousse) RetirerLaMain();
            else SeReposer(i);
        }
        // Les épaules suivent les bras : sans cela, ses mains s'arrêtent avant le tableau de bord
        if (tendLesBras && !tientPoignee) penche += new Vector3(Mathf.Max(11f, corps.Dossier - 14f), 0f, 0f);
        buste = Vector3.SmoothDamp(buste, penche, ref elanBuste, 0.13f, 300f, dt);
        corps.BusteGeste = buste.sqrMagnitude > 1e-4f ? buste : Vector3.zero;
        Regarder();
    }

    private void SeReposer(int i)
    {
        corps.Mains[i].Viser("cuisse", corps.SurLaCuisse(i), 0.42f, Vector3.up, 0.05f);
        corps.Coudes[i] = Vector3.zero;
    }

    private void TenirLaPoignee()
    {
        Prise p = Prise.Sur(1, poignee.Barre, new Vector3(0.45f, 0.85f, 0.1f), new Vector3(0.75f, 0.65f, -0.1f), 0.024f, corps.Corps.Doigts[1].LongueurPaume * 0.95f, Doigts.Volant);
        corps.Mains[1].Viser("poignée du toit", p, 0.26f, new Vector3(-0.2f, 0f, 0.8f), 0.05f);
        corps.Coudes[1] = new Vector3(0.75f, -0.75f, 0.35f);
    }

    private void TendreLeBras(int i)
    {
        h.Trouver(ContactVehicule.TableauPassager, out var p, out var n, out _);
        float s = i == 0 ? -1f : 1f;
        Vector3 l = corps.Local(p) + new Vector3(s * 0.15f, 0f, 0f), normale = h.VersLeMonde.inverse.MultiplyVector(n).normalized;
        corps.Mains[i].Viser("tableau de bord", Prise.Sur(i, l, -normale, new Vector3(-s * 0.15f, 0.9f, 0.45f), 0.022f, corps.Corps.Doigts[i].LongueurPaume * 0.55f, Doigts.Plats), 0.17f, Vector3.up, 0.03f);
        corps.Coudes[i] = Vector3.zero;
    }

    // ------------------------------------------------------------------
    // Regard
    // ------------------------------------------------------------------

    private void Regarder()
    {
        if (Time.time < prochainRegard) return;
        float x = UnityEngine.Random.value;
        var conducteur = joueur != null && joueur.IsInVehicle && joueur.CurrentVehicle == voiture ? joueur.GetComponent<Squelette>() : null;
        if (x < 0.4f && conducteur != null && conducteur.Valide)
        {
            float duree = UnityEngine.Random.Range(1.2f, 3.2f);
            regard.Attirer(conducteur.Tete.position + Vector3.up * 0.08f, duree, conducteur.Tete);
            (Regarde, prochainRegard) = ("le conducteur", Time.time + duree + UnityEngine.Random.Range(3f, 9f));
        }
        else if (x < 0.55f && radio != null && radio.Marche)
        {
            regard.Attirer(h.Point(ContactVehicule.RadioEcran), 0.9f, h.transform);
            (Regarde, prochainRegard) = ("la radio", Time.time + 0.9f + UnityEngine.Random.Range(3f, 9f));
        }
        else (Regarde, prochainRegard) = ("dehors", Time.time + UnityEngine.Random.Range(4f, 10f));
    }

    // ------------------------------------------------------------------
    // Gestes
    // ------------------------------------------------------------------

    /// <summary>Il tend la main gauche vers le bouton de la radio. La station change au contact.</summary>
    public bool ChangerLaStation()
    {
        if (!Assis || radio == null || !radio.Marche || radio.EnPanne || gestes[0] != null || gestes[1] != null || tendLesBras || tientPoignee) return false;
        gestes[0] = new Geste
        {
            nom = "station", main = 0,
            etapes = new[] { new Etape
            {
                cible = "bouton : station", aller = 0.52f, ecart = 0.03f, detour = new Vector3(0f, 0.4f, -0.8f), buste = new Vector3(14f, 6f, -8f), yeux = () => h.PointAuRepos(ContactVehicule.RadioStation),
                prise = () => Pincer(0, Local(ContactVehicule.RadioStation), new Vector3(-0.35f, -0.12f, 1f), new Vector3(0.6f, 0.75f, 0f)),
                contact = () => { Changements++; radio.ChangerDeStation(1); },
                reste = t => t < 0.9f,
            } },
        };
        return true;
    }

    private Buee buee;
    private bool aDessine;

    /// <summary>Du bout de l'index, un visage qui sourit dans la buée de sa vitre (docs/METEO.md, partie 6).</summary>
    public bool DessinerSurLaVitre()
    {
        if (!Assis || buee == null && !h.TryGetComponent(out buee) || gestes[1] != null || tendLesBras || tientPoignee || h.Valeur(PieceVehicule.VitreDroite) > 0.05f) return false;
        const float Rayon = 0.055f;
        // Le tour, un œil, l'autre, puis le sourire. x vers l'avant de la voiture ; vu de l'intérieur, l'avant est à gauche
        static Vector2 Tour(float a, float r) => new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * r;
        (float duree, Func<float, Vector2> ou)[] traits =
        {
            (1.5f, k => Tour(k * Mathf.PI * 2f, Rayon)), (0.12f, k => new Vector2(0.018f, 0.020f - 0.008f * k)), (0.12f, k => new Vector2(-0.018f, 0.020f - 0.008f * k)),
            (0.6f, k => Tour(Mathf.Lerp(0.62f, 1.38f, k) * Mathf.PI, Rayon * 0.55f)),
        };
        if (!buee.Point(Buee.Place.Droite, 0f, 0f, Vector2.zero, out var milieu, out _)) return false;
        float avance = h.PointAuRepos(ContactVehicule.TableauPassager).z - 0.30f - milieu.z;
        Vector3 Ici(Vector2 d, out Vector3 dehors) { buee.Point(Buee.Place.Droite, 0f, -0.05f, new Vector2(Mathf.Min(avance, 0.2f), 0f) + d, out var p, out dehors); return p; }
        aDessine = true;
        var etapes = new Etape[traits.Length];
        for (int i = 0; i < traits.Length; i++)
        {
            var (duree, ou) = traits[i]; int n = i; float k = 0f; bool pose = false;
            etapes[i] = new Etape
            {
                cible = "vitre embuée " + i, aller = i == 0 ? 0.6f : 0.16f, ecart = i == 0 ? 0.04f : 0.012f, detour = Vector3.left, coude = new Vector3(0.1f, -1f, -0.2f), buste = new Vector3(4f, 6f, 3f), yeux = () => Ici(Vector2.zero, out _),
                prise = () => { Vector3 p = Ici(ou(k), out var dehors); return Prise.ParLeBout(p, (dehors * 0.8f + new Vector3(0f, 0.25f, 0.55f)).normalized, new Vector3(0f, 0.95f, -0.3f), corps.Corps.Doigts[1].PlaceDuBout(1, Doigts.Index), Doigts.Index); },
                reste = t =>
                {
                    if (!pose && n == 0) buee.Commencer(Buee.Place.Droite, true);
                    k = Mathf.Clamp01(t / duree); buee.Toucher(Buee.Place.Droite, Ici(ou(k), out _), 0.0065f * (n is 1 or 2 ? 1.3f : 1f), !pose, n switch { 0 => 3.1f, 3 => 1.5f, _ => 0.45f }); pose = true;
                    regard.Accompagner(Ici(Vector2.zero, out _), 0.12f);
                    return t < duree;
                },
            };
        }
        gestes[1] = new Geste { nom = "dessiner", main = 1, etapes = etapes };
        return true;
    }

    /// <summary>Le conducteur lui écarte la main de la radio : il la retire et le regarde. Où la pousser : son poignet, repère de la voiture.</summary>
    public bool Ecarter()
    {
        if (!ALaRadio) return false;
        Lacher(0);
        repousse = Time.time + 0.5f;
        prochaineStation = Mathf.Max(prochaineStation, Time.time + 30f);
        prochainRegard = Time.time + 2f;
        Regarde = "le conducteur";
        if (joueur != null && joueur.TryGetComponent(out Squelette s) && s.Valide) regard.Attirer(s.Tete.position + Vector3.up * 0.08f, 1.8f, s.Tete);
        return true;
    }

    public Vector3 PoignetGauche => corps.Mains[0].Actuelle.poignet;

    // Poussée de côté, la main part d'un coup vers lui, puis retombe
    private void RetirerLaMain()
    {
        Vector3 epaule = corps.Local(corps.Corps.Bras[0].haut.position);
        corps.Mains[0].Viser("retire", new Prise { poignet = epaule + new Vector3(0.02f, -0.20f, 0.24f), rotation = Quaternion.LookRotation(new Vector3(0.2f, 0.25f, 1f), new Vector3(-0.5f, 0.8f, 0f)), doigts = Doigts.Detendus }, 0.16f, new Vector3(0.4f, 0.5f, 0f), 0.04f);
        corps.Coudes[0] = Vector3.zero;
    }

    // La ceinture : le miroir du geste du conducteur
    private void SAttacher()
    {
        if (ceintures == null || !ceintures.Existe(1) || poids.Ceinture || equipement == null) return;
        bool relais = false;
        void Lache() { if (!poids.Ceinture && ceintures != null) ceintures.Lacher(1); }
        Vector3 Devant(float cote) => new Vector3(h.PointAuRepos(ContactVehicule.AssisePassager).x - 0.05f + 0.012f * cote, 0.74f, 0.05f);
        gestes[1] = new Geste
        {
            nom = "ceinture", main = 1, interrompu = Lache,
            etapes = new[]
            {
                new Etape
                {
                    cible = "languette", aller = 0.40f, detour = new Vector3(0.2f, 0.5f, 0.4f), yeux = () => ceintures.Languette(1) + new Vector3(0f, 0f, 0.35f),
                    coude = new Vector3(0.35f, -0.5f, 0.8f), buste = new Vector3(2f, 14f, 4f),
                    prise = () => Pincer(1, ceintures.Languette(1), new Vector3(0.25f, 0.15f, -0.95f), new Vector3(-0.5f, 0.85f, 0f)), contact = () => ceintures.Prendre(1, corps, 1), tient = 0.04f,
                },
                new Etape
                {
                    cible = "passer", aller = 0.36f, detour = new Vector3(0.1f, 0.3f, 1f), ecart = 0.10f, yeux = () => Devant(0f),
                    prise = () => Pincer(1, Devant(1f), new Vector3(-0.80f, -0.12f, 0.45f), new Vector3(-0.1f, 1f, 0f)),
                    trajet = u => { ceintures.Tirer(1, u * 0.5f); if (u > 0.12f && gestes[0] == null) Boucler(); },
                    reste = t => { if (!relais && t > 1.5f) Lache(); return !relais && t < 1.5f; },
                },
            },
        };
        void Boucler() => gestes[0] = new Geste
        {
            nom = "boucler", main = 0, interrompu = Lache,
            etapes = new[]
            {
                new Etape
                {
                    cible = "languette", aller = 0.32f, detour = new Vector3(-0.1f, 0.2f, 0.6f), ecart = 0.03f, yeux = () => Devant(0f),
                    prise = () => Pincer(0, Devant(-1f), new Vector3(0.80f, -0.12f, 0.45f), new Vector3(0.1f, 1f, 0f)), contact = () => { relais = true; ceintures.Passer(1, 0); }, tient = 0.03f,
                },
                new Etape
                {
                    cible = "boucle", aller = 0.38f, detour = new Vector3(-0.25f, 0.25f, 1f), ecart = 0.06f, yeux = () => h.PointAuRepos(ContactVehicule.BoucleDroite),
                    coude = new Vector3(-1f, 0.25f, 0.15f), buste = new Vector3(3f, -6f, -5f),
                    prise = () => Pincer(0, h.PointAuRepos(ContactVehicule.BoucleDroite) + new Vector3(0f, 0.035f, 0f), new Vector3(0.12f, -0.95f, 0.05f), new Vector3(0.25f, 0.05f, 1f)),
                    trajet = u => ceintures.Tirer(1, 0.5f + 0.5f * u),
                    contact = () => { ceintures.Attacher(1); poids.Ceinture = true; equipement.SonDeCeinture(true, h.Point(ContactVehicule.BoucleDroite)); }, tient = 0.09f,
                },
            },
        };
    }

    private Vector3 Local(ContactVehicule c) { h.Trouver(c, out var p, out var n, out _); return corps.Local(p) + h.VersLeMonde.inverse.MultiplyVector(n) * 0.006f; }

    private Prise Pincer(int main, Vector3 point, Vector3 doigts, Vector3 pouce) =>
        Prise.ParLeBout(point, doigts, pouce, corps.Corps.Doigts[main].PlaceDeLaPince(Doigts.Pince), Doigts.Pince);

    private void Avancer(int i, float dt)
    {
        var g = gestes[i];
        var e = g.etapes[g.etape];
        var main = corps.Mains[i];
        main.Viser(e.cible, e.prise(), e.aller, e.detour, e.ecart);
        corps.Coudes[i] = e.coude;
        g.depuis += dt;
        if (!g.touche)
        {
            if (e.yeux != null) regard.Accompagner(e.yeux(), 0.12f);
            e.trajet?.Invoke(main.Avancement);
            if (gestes[i] != g) return;
            if (!main.Posee) { g.depuis = 0f; return; }
            if (main.Manque > 0.012f && g.depuis < 0.35f) return; // le buste finit de se pencher
            g.touche = true;
            g.depuis = 0f;
            e.contact?.Invoke();
            return;
        }
        if (e.reste != null ? e.reste(g.depuis) : g.depuis < e.tient) return;
        g.touche = false;
        g.depuis = 0f;
        if (++g.etape >= g.etapes.Length && gestes[i] == g) gestes[i] = null;
    }

    private void Lacher(int i)
    {
        var g = gestes[i];
        gestes[i] = null;
        g?.interrompu?.Invoke();
    }

    /// <summary>Un choc, une descente : il lâche tout.</summary>
    public void Arreter()
    {
        Lacher(0); Lacher(1);
        tientPoignee = tendLesBras = false;
        repousse = -1f;
        buste = elanBuste = Vector3.zero;
        corps.BusteGeste = Vector3.zero;
    }
}
