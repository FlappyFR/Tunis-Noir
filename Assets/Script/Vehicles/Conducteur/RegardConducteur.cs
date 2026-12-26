using UnityEngine;

/// <summary>
/// Où regarde le conducteur : loin devant, dans la sortie du virage avant de tourner, dans le rétroviseur de temps en temps, au compteur,
/// derrière lui en marche arrière, vers un bruit, ou là où le joueur tourne la caméra. Il ne quitte jamais la route longtemps en roulant.
/// </summary>
[DefaultExecutionOrder(65)]
[RequireComponent(typeof(CorpsConducteur), typeof(MainsVolant))]
[DisallowMultipleComponent]
public class RegardConducteur : MonoBehaviour
{
    [Header("Virage")]
    [Tooltip("Il regarde là où sera la voiture dans tant de secondes.")] [SerializeField] private float anticipation = 1.5f;
    [SerializeField] private float virageMaximum = 42f;

    [Header("Coups d'œil")]
    [SerializeField] private Vector2 chaque = new Vector2(6f, 12f);
    [SerializeField] private float dureeRetroviseur = 0.4f;
    [SerializeField] private float dureeCompteur = 0.35f;
    [Tooltip("Pour un coup d'œil, la tête ne fait qu'une part du chemin : les yeux font le reste.")] [Range(0f, 1f)] [SerializeField] private float partDeLaTete = 0.62f;

    [Header("Caméra du joueur")]
    [SerializeField] private float vitesseMaximum = 60f;
    [SerializeField] private float teteMaximum = 70f;
    [Tooltip("Il suit la caméra tant que le joueur l'a bougée depuis moins de tant de secondes.")] [SerializeField] private float memoireCamera = 1.6f;

    [Header("Sécurité")]
    [Tooltip("Au-dessus de cette vitesse, jamais plus de 1,5 s sans regarder la route.")] [SerializeField] private float vitesseSerieuse = 30f;
    [SerializeField] private float horsRouteMaximum = 1.5f;

    [Header("Marche arrière")]
    [SerializeField] private float arriereTete = 78f;
    [SerializeField] private float arriereBuste = 34f;

    public enum Cible { Route, Virage, Retroviseur, Compteur, Cote, Arriere, Camera, Bruit, Geste }

    private CorpsConducteur corps;
    private MainsVolant mains;
    private CarCamera vue;
    private Vector2 regard, elan, dernier;
    private float buste, elanBuste, prochain, jusquA, horsRoute, repos, recule, arrete, vitessePasse, prochainCompteur;
    private Cible coupDOeil;
    private int coteVise;
    private Vector3 point;
    private float finDuPoint, finDuGeste, chercheVue;
    private Transform source;
    private Vector3 pointDuGeste;
    private static readonly object Dossier = "dossier";

    /// <summary>Ce qu'il regarde en ce moment.</summary>
    public Cible Vise { get; private set; }
    /// <summary>Depuis combien de temps il ne regarde plus la route, en secondes.</summary>
    public float HorsDeLaRoute => horsRoute;
    public bool SeRetourne { get; private set; }

    private void Awake()
    {
        corps = GetComponent<CorpsConducteur>();
        mains = GetComponent<MainsVolant>();
    }

    /// <summary>Un bruit, un choc, quelqu'un : il tourne la tête vers ce point (repère du monde).</summary>
    public void Attirer(Vector3 pointDuMonde, float duree, Transform suivre = null)
    {
        source = suivre;
        point = suivre != null ? suivre.InverseTransformPoint(pointDuMonde) : pointDuMonde;
        finDuPoint = Time.time + duree;
    }

    /// <summary>Les yeux accompagnent un geste (bouton, levier...). Point dans le repère de la voiture.</summary>
    public void Accompagner(Vector3 pointDansLaVoiture, float duree)
    {
        pointDuGeste = pointDansLaVoiture;
        finDuGeste = Time.time + duree;
    }

    /// <summary>Avant de changer de file : rétroviseur de ce côté, puis angle mort.</summary>
    public void ChangerDeFile(int cote)
    {
        coteVise = cote;
        Lancer(Cible.Cote, 0.95f);
    }

    /// <summary>Un coup d'œil dans le rétroviseur, tout de suite.</summary>
    public void RegarderLeRetroviseur(float duree) => Lancer(Cible.Retroviseur, duree);

    /// <summary>Il vient de s'asseoir : son regard part de là où il est.</summary>
    public void Partir(Vector2 actuel) => regard = actuel;

    private void Lancer(Cible quoi, float duree)
    {
        coupDOeil = quoi;
        jusquA = Time.time + duree;
        prochain = Time.time + duree + Random.Range(chaque.x, chaque.y);
    }

    private void OnDisable() => Oublier();

    private void Oublier()
    {
        if (SeRetourne && mains != null) mains.Rendre(1, Dossier);
        SeRetourne = false;
        regard = elan = Vector2.zero;
        buste = elanBuste = horsRoute = repos = recule = arrete = 0f;
        jusquA = finDuPoint = finDuGeste = 0f;
        prochain = Time.time + Random.Range(2f, 5f);
    }

    private void LateUpdate()
    {
        if (!corps.Assis || corps.Libre.HasValue) { if (regard != Vector2.zero || SeRetourne) Oublier(); return; }
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        var l = corps.Voiture.Conduite;
        Vector2 cible = corps.Conduit ? Conducteur(l, dt) : Passager();
        bool loin = Vise is Cible.Camera or Cible.Bruit or Cible.Geste or Cible.Retroviseur or Cible.Compteur or Cible.Cote && Mathf.Abs(cible.x) + Mathf.Abs(cible.y) > 12f;

        // Jamais longtemps hors de la route en roulant
        if (corps.Conduit && l.VitesseKmh > vitesseSerieuse && l.Vitesse > 0f)
        {
            repos -= dt;
            if (loin && repos <= 0f)
            {
                horsRoute += dt;
                if (horsRoute > horsRouteMaximum - 0.25f) { repos = 1.2f; jusquA = finDuPoint = 0f; } // le temps de ramener la tête compte aussi
            }
            else if (!loin) horsRoute = Mathf.Max(0f, horsRoute - dt * 2f);
            if (repos > 0f) { cible = Route(l); horsRoute = Mathf.Max(0f, horsRoute - dt * 2f); }
        }
        else horsRoute = 0f;

        // La tête va vite sur les grands écarts, doucement sur les petits
        float ecart = (cible - regard).magnitude;
        float duree = SeRetourne ? 0.17f : Mathf.Lerp(0.16f, 0.085f, Mathf.InverseLerp(4f, 30f, ecart));
        regard = Vector2.SmoothDamp(regard, cible, ref elan, duree, 420f, dt);
        corps.Regard = regard;

        float voulu = SeRetourne ? arriereBuste : Mathf.Abs(regard.x) > 45f ? Mathf.Sign(regard.x) * (Mathf.Abs(regard.x) - 45f) * 0.35f : 0f;
        buste = Mathf.SmoothDamp(buste, voulu, ref elanBuste, 0.2f, 200f, dt);
        corps.BusteRegard = new Vector3(SeRetourne ? 4f * buste / arriereBuste : 0f, buste, 0f);
    }

    // ------------------------------------------------------------------

    private Vector2 Conducteur(LectureConduite l, float dt)
    {
        // Marche arrière : il se retourne, main droite sur le siège passager
        bool arriere = l.Rapport < 0 && l.VitesseKmh < 35f && (l.Vitesse < -0.3f || l.Accelerateur > 0.05f);
        recule = arriere ? recule + dt : Mathf.Max(0f, Mathf.Min(recule, 0.5f) - dt);
        if (!SeRetourne && recule > 0.3f && mains.Preter(1, Dossier)) SeRetourne = true;
        else if (SeRetourne && recule <= 0f) { SeRetourne = false; mains.Rendre(1, Dossier); }
        if (SeRetourne)
        {
            Vise = Cible.Arriere;
            corps.Voiture.Trouver(ContactVehicule.DossierPassager, out Vector3 p, out _, out _);
            Vector3 haut = corps.Local(p) + new Vector3(-0.15f, 0f, 0.02f); // le bord le plus proche
            corps.Mains[1].Viser(Dossier, Prise.Sur(1, haut, Vector3.down, new Vector3(-0.15f, -0.25f, -1f), 0.02f, 0.05f, Doigts.Detendus), 0.45f, new Vector3(0.2f, 0.8f, 0.2f), 0.07f);
            return new Vector2(arriereTete + arriereBuste, -4f);
        }

        if (Time.time < finDuPoint)
        {
            Vise = Cible.Bruit;
            return Borner(Vers(corps.Local(source != null ? source.TransformPoint(point) : point)), teteMaximum + 12f);
        }
        if (Time.time < finDuGeste) { Vise = Cible.Geste; return Borner(Vers(pointDuGeste) * partDeLaTete, 55f); }

        // Le joueur tourne la caméra : il regarde par là
        if (vue == null && Time.time > chercheVue) { chercheVue = Time.time + 1f; vue = FindAnyObjectByType<CarCamera>(); }
        if (vue != null && vue.isActiveAndEnabled && vue.Car == l.Voiture && l.VitesseKmh < vitesseMaximum && !vue.IsLookingBack
            && Time.time - vue.DernierRegard < memoireCamera && Mathf.Abs(vue.EcartRegard.x) > 14f && Mathf.Abs(vue.EcartRegard.x) < 135f)
        {
            Vise = Cible.Camera;
            return new Vector2(Mathf.Clamp(vue.EcartRegard.x, -teteMaximum, teteMaximum), Mathf.Clamp(-vue.EcartRegard.y * 0.5f, -14f, 18f));
        }

        Habitudes(l, dt);
        if (Time.time < jusquA)
        {
            Vise = coupDOeil;
            switch (coupDOeil)
            {
                case Cible.Retroviseur: return Vers(corps.Local(corps.Voiture.Point(ContactVehicule.Retroviseur))) * partDeLaTete;
                case Cible.Compteur: return Vers(corps.Local(corps.Voiture.Point(ContactVehicule.Klaxon)) + new Vector3(0f, 0.16f, 0.22f)) * partDeLaTete;
                case Cible.Cote:
                    // Un temps dans le rétroviseur extérieur, puis par-dessus l'épaule
                    bool angleMort = jusquA - Time.time < 0.45f;
                    return new Vector2(coteVise * (angleMort ? 72f : coteVise < 0 ? 40f : 52f), -5f);
            }
        }
        return Route(l);
    }

    private Vector2 Route(LectureConduite l)
    {
        // D'après le volant demandé, pas d'après les roues : le regard part avant la voiture
        var car = l.Voiture;
        float roues = Mathf.Lerp(l.AngleRoues, car.SteerInput * car.CurrentMaxSteerAngle, 0.75f);
        float lacet = l.Vitesse * Mathf.Tan(roues * Mathf.Deg2Rad) / 2.7f * Mathf.Rad2Deg;
        // Les pneus ne tiennent pas plus que ça
        float tenue = 8f / Mathf.Max(1f, Mathf.Abs(l.Vitesse)) * Mathf.Rad2Deg;
        float x = Mathf.Clamp(lacet, -tenue, tenue) * anticipation * 0.5f;
        if (Mathf.Abs(l.Vitesse) < 4f) x = Mathf.Lerp(roues * 0.8f, x, Mathf.Abs(l.Vitesse) / 4f); // en manœuvre : du côté où il braque
        x = Mathf.Clamp(x, -virageMaximum, virageMaximum);
        Vise = Mathf.Abs(x) > 6f ? Cible.Virage : Cible.Route;
        float t = Time.time;
        // Petits mouvements, comme quelqu'un qui surveille la route
        Vector2 vie = new Vector2(Mathf.PerlinNoise(t * 0.35f, 3f) - 0.5f, (Mathf.PerlinNoise(7f, t * 0.27f) - 0.5f) * 0.4f) * Mathf.Lerp(9f, 4f, l.VitesseKmh / 60f);
        return new Vector2(x, Mathf.Lerp(-3f, -1f, l.VitesseKmh / 50f)) + vie;
    }

    // Les réflexes d'un conducteur : rétroviseur, compteur, un œil à gauche puis à droite avant de partir
    private void Habitudes(LectureConduite l, float dt)
    {
        if (l.VitesseKmh < 2f) arrete += dt;
        else
        {
            if (arrete > 2f && l.Vitesse > 0f && Time.time > jusquA) { coteVise = -1; Lancer(Cible.Cote, 0.01f); depart = Time.time; }
            arrete = 0f;
        }
        float t = Time.time - depart;
        if (depart > 0f && t < 0.9f && l.VitesseKmh < 25f)
        {
            coteVise = t < 0.42f ? -1 : 1;
            coupDOeil = Cible.Cote;
            jusquA = Time.time + 0.5f; // au-delà de 0,45 s restantes : la tête seule, sans se retourner
        }
        else if (depart > 0f && coupDOeil == Cible.Cote) { depart = 0f; jusquA = 0f; }

        // Un palier de vitesse vient d'être passé
        float v = l.VitesseKmh;
        bool palier = (v > 50f && vitessePasse <= 50f) || (v > 90f && vitessePasse <= 90f) || (v > 130f && vitessePasse <= 130f);
        vitessePasse = v;
        if (palier && Time.time > prochainCompteur && Time.time > jusquA && Mathf.Abs(l.AccelerationLaterale) < 3f)
        {
            Lancer(Cible.Compteur, dureeCompteur);
            prochainCompteur = Time.time + 8f;
        }
        if (Time.time > prochain && Time.time > jusquA)
        {
            // Pas au milieu d'un virage ni d'un freinage
            if (Mathf.Abs(l.AccelerationLaterale) > 2f || l.Frein > 0.1f || v < 5f) prochain = Time.time + 1f;
            else Lancer(Cible.Retroviseur, dureeRetroviseur);
        }
    }
    private float depart;

    private Vector2 Passager()
    {
        if (Time.time < finDuPoint) { Vise = Cible.Bruit; return Borner(Vers(corps.Local(source != null ? source.TransformPoint(point) : point)), teteMaximum + 12f); }
        if (Time.time < finDuGeste) { Vise = Cible.Geste; return Borner(Vers(pointDuGeste) * partDeLaTete, 55f); }
        Vise = Cible.Route;
        // Il regarde passer la rue, surtout par sa vitre
        float t = Time.time * 0.12f;
        float x = Mathf.PerlinNoise(t, 11f);
        return new Vector2(x > 0.55f ? Mathf.Lerp(0f, 58f, (x - 0.55f) * 5f) : (x - 0.5f) * 20f, (Mathf.PerlinNoise(5f, t * 1.3f) - 0.6f) * 8f);
    }

    // Direction d'un point vu depuis les yeux, en degrés
    private Vector2 Vers(Vector3 pointLocal)
    {
        Vector3 d = pointLocal - (corps.Local(corps.Corps.Tete.position) + new Vector3(0f, 0.09f, 0.08f));
        return new Vector2(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg);
    }

    private static Vector2 Borner(Vector2 v, float cote) => new Vector2(Mathf.Clamp(v.x, -cote, cote), Mathf.Clamp(v.y, -38f, 25f));
}
