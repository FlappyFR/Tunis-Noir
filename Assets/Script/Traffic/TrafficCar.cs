using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// IA d'une voiture de circulation. Elle conduit le CarController comme un conducteur prudent :
///  - suit sa voie (côté droit de la route) sur le réseau du RoadNetwork, en braquant comme un vrai conducteur (poursuite d'un point devant) ;
///  - ralentit avant les virages pour ne pas dépasser une accélération latérale confortable ;
///  - garde ses distances avec la voiture de devant (modèle « IDM » : temps de sécurité, freinage doux) ;
///  - s'arrête pour les piétons et le joueur qui sont sur sa trajectoire ;
///  - aux carrefours, attend son tour (premier arrivé, premier servi ; deux voitures qui ne se croisent pas passent ensemble) ;
///  - fait demi-tour lentement dans un cul-de-sac ;
///  - si elle est coincée, recule un peu puis repart.
/// Le joueur peut lui voler la voiture (E quand elle est arrêtée) : l'IA rend alors la main.
///
/// ROAD RAGE : quand le joueur vise la voiture (ou par hasard à l'apparition), le conducteur pète les plombs :
/// la voiture devient une voiture de course, roule à fond, prend les virages trop vite, zigzague,
/// grille les carrefours et ne s'arrête pour personne (elle peut renverser des passants, sans le faire exprès).
///
/// Ajoutée automatiquement par TrafficSpawner : rien à mettre sur le prefab.
/// </summary>
[RequireComponent(typeof(CarController))]
public class TrafficCar : MonoBehaviour
{
    [Header("Vitesse")]
    [Tooltip("Vitesse de croisière, en km/h : chaque conducteur tire la sienne entre ces deux valeurs.")]
    [SerializeField] private Vector2 cruiseSpeedKmh = new Vector2(35f, 50f);
    [Tooltip("Vitesse maximale pour traverser un carrefour tout droit, en km/h.")]
    [SerializeField] private float junctionSpeedKmh = 30f;
    [Tooltip("Accélération latérale maximale en virage, en m/s² (2 = conduite calme, 4 = sportive).")]
    [SerializeField] private float lateralAcceleration = 2f;

    [Header("Accélération / freinage")]
    [Tooltip("Accélération habituelle, en m/s².")]
    [SerializeField] private float comfortableAcceleration = 1.6f;
    [Tooltip("Freinage habituel, en m/s². En cas d'urgence, la voiture freine plus fort.")]
    [SerializeField] private float comfortableBraking = 2.5f;

    [Header("Distances")]
    [Tooltip("Temps de sécurité avec la voiture de devant, en secondes (tiré au hasard entre les deux valeurs).")]
    [SerializeField] private Vector2 timeHeadway = new Vector2(1.4f, 2f);
    [Tooltip("Distance gardée à l'arrêt derrière un obstacle, en mètres.")]
    [SerializeField] private float minGap = 2.5f;
    [Tooltip("Marge latérale autour des piétons, en mètres.")]
    [SerializeField] private float pedestrianMargin = 0.8f;

    [Header("Road Rage")]
    [Tooltip("Vitesse maximale de la voiture en Road Rage, en km/h.")]
    [SerializeField] private float rageMaxSpeedKmh = 170f;
    [Tooltip("0 à 100 km/h en Road Rage, en secondes.")]
    [SerializeField] private float rageZeroTo100 = 4.5f;
    [Tooltip("Vitesse visée en ligne droite en Road Rage, en km/h (tirée au hasard entre les deux).")]
    [SerializeField] private Vector2 rageCruiseKmh = new Vector2(110f, 150f);
    [Tooltip("Accélération latérale visée en virage, en m/s². Au-delà de l'adhérence des pneus (≈ 7-8), la voiture part en glisse ou sort de la route.")]
    [SerializeField] private Vector2 rageLateralAcceleration = new Vector2(5.5f, 9f);
    [Tooltip("Freinage en Road Rage, en m/s² : freine tard et fort.")]
    [SerializeField] private float rageBraking = 6.5f;
    [Tooltip("Zigzags du conducteur (0 = trajectoire propre).")]
    [Range(0f, 0.5f)]
    [SerializeField] private float rageSteerNoise = 0.15f;
    [Tooltip("Distance maximale à laquelle viser une voiture déclenche le Road Rage, en mètres.")]
    [SerializeField] private float rageAimDistance = 120f;

    [Header("Debug")]
    [SerializeField] private bool showDebug = false;

    // ------------------------------------------------------------------
    // Passage d'un carrefour (pour la priorité)
    // ------------------------------------------------------------------

    public class Passage
    {
        public TrafficCar car;
        public RoadNetwork.Node node;
        public RoadNetwork.Lane inLane, outLane;
        public Vector3 inDir;
        public float turnAngle;      // > 0 = à droite
        public float entryS, exitS;  // début et fin de la courbe dans le carrefour, le long de l'itinéraire
        public float requestTime = -1f;
        public float distanceToEntry = float.MaxValue;
        public bool granted;
        /// <summary>Elle a marqué l'arrêt au stop.</summary>
        public bool stopped;
        public bool Yields => inLane.RuleAtEnd != RegleCarrefour.Priorite;
    }

    /// <summary>Vrai si la voiture est bloquée depuis longtemps ou a perdu sa route (le spawner peut la retirer).</summary>
    public bool IsStuck => stoppedTime > 25f || lost;
    /// <summary>Vrai si le joueur a pris le volant : l'IA ne conduit plus cette voiture.</summary>
    public bool Hijacked { get; private set; }
    /// <summary>Vrai quand la voiture est cassée (plus de vie) : l'IA ne conduit plus, il reste une épave.</summary>
    public bool IsBroken { get; private set; }
    /// <summary>Vrai quand le conducteur est en Road Rage.</summary>
    public bool RoadRage { get; private set; }

    private CarController car;
    private Rigidbody rb;
    private RoadNetwork network;
    private float halfLength = 2.2f, halfWidth = 0.9f, wheelbase = 2.6f;
    private float cruise, headway;
    private float rageLateral, noiseSeed;
    private float nextReroute;
    private VehicleDamage damage;

    // Itinéraire : suite de points avec leur distance depuis le début (s)
    private readonly List<Vector3> route = new List<Vector3>();
    private readonly List<float> routeS = new List<float>();
    private readonly List<Passage> passages = new List<Passage>();
    private RoadNetwork.Lane lastLane;
    private int segment;
    private float s;            // position actuelle le long de l'itinéraire (centre de la voiture)
    private float lateral;      // écart à l'itinéraire, en mètres
    private bool lost;

    // Perception (mise à jour 10 fois par seconde)
    private float senseTimer;
    private float obstacleGap = float.MaxValue, obstacleSpeed;
    private float speedLimit;

    // Déblocage
    private float stoppedTime, blockedTime, reverseTime;
    private int reverseAttempts;

    private static readonly List<TrafficCar> all = new List<TrafficCar>();
    public static IReadOnlyList<TrafficCar> All => all;

    /// <summary>Côté du prochain virage, à moins de tant de mètres ou en train d'être pris : -1 = gauche, 0 = tout droit, 1 = droite. En Road Rage, il ne prévient personne.</summary>
    public int CoteDuVirage(float metres)
    {
        if (RoadRage || !enabled) return 0;
        foreach (var p in passages)
        {
            if (s - halfLength > p.exitS) continue;
            return p.entryS - (s + halfLength) < metres && Mathf.Abs(p.turnAngle) > 25f ? (p.turnAngle > 0f ? 1 : -1) : 0;
        }
        return 0;
    }

    private void Awake()
    {
        car = GetComponent<CarController>();
        rb = GetComponent<Rigidbody>();
        cruise = Random.Range(cruiseSpeedKmh.x, cruiseSpeedKmh.y) / 3.6f;
        headway = Random.Range(timeHeadway.x, timeHeadway.y);
        noiseSeed = Random.Range(0f, 1000f);
        senseTimer = Random.Range(0f, 0.1f); // les voitures ne réfléchissent pas toutes à la même image
        damage = GetComponent<VehicleDamage>();
        if (damage == null) return;
        damage.Broken += OnBroken;
        damage.Repaired += OnRepaired;
    }

    private void OnDestroy()
    {
        if (damage == null) return;
        damage.Broken -= OnBroken;
        damage.Repaired -= OnRepaired;
    }

    private void OnRepaired()
    {
        if (!IsBroken) return;
        IsBroken = false;
        if (!Hijacked) enabled = true;
    }

    // Plus de vie : l'IA lâche tout, il reste une épave
    private void OnBroken()
    {
        IsBroken = true;
        enabled = false;
    }

    /// <summary>Le conducteur pète les plombs : voiture de course, conduite dangereuse, ne respecte plus personne.</summary>
    public void EnterRoadRage()
    {
        if (RoadRage || IsBroken || Hijacked) return;
        RoadRage = true;
        ReleaseAllPassages();      // les carrefours ne le concernent plus
        car.MaxSpeedKmh = Mathf.Max(car.MaxSpeedKmh, rageMaxSpeedKmh);
        car.ZeroTo100Time = Mathf.Min(car.ZeroTo100Time, rageZeroTo100);
        cruise = Random.Range(rageCruiseKmh.x, rageCruiseKmh.y) / 3.6f;
        rageLateral = Random.Range(rageLateralAcceleration.x, rageLateralAcceleration.y);
    }

    private void OnEnable() => all.Add(this);

    private void OnDisable()
    {
        all.Remove(this);
        ReleaseAllPassages();
        if (car != null) car.AIControlled = false;
    }

    /// <summary>Démarre l'IA sur une voie, à "distance" mètres de son début.</summary>
    public void Init(RoadNetwork roads, RoadNetwork.Lane lane, float distance)
    {
        network = roads;
        car.HasDriver = false;
        car.AIControlled = true;

        var box = GetComponent<BoxCollider>();
        if (box != null)
        {
            Vector3 size = Vector3.Scale(box.size, transform.lossyScale);
            halfLength = size.z * 0.5f;
            halfWidth = size.x * 0.5f;
        }
        wheelbase = car.Wheelbase;

        route.Clear();
        routeS.Clear();
        ReleaseAllPassages();
        segment = 0;
        AppendLane(lane, Mathf.Max(0f, distance - 10f));
        lastLane = lane;
        ExtendRoute();
        UpdateProgress();
        speedLimit = cruise;
    }

    // ------------------------------------------------------------------
    // Boucle principale
    // ------------------------------------------------------------------

    private void FixedUpdate()
    {
        if (network == null || route.Count < 2) return;

        // Le joueur a pris le volant : on rend la main pour de bon
        if (car.HasDriver)
        {
            Hijacked = true;
            enabled = false;
            return;
        }

        // Le joueur braque son arme sur la voiture : Road Rage
        if (!RoadRage && GetAimedCar(rageAimDistance) == this) EnterRoadRage();

        float dt = Time.fixedDeltaTime;
        UpdateProgress();

        // Sortie de route (choc, glisse, poussée) : on repart de la voie la plus proche
        if (lateral > (RoadRage ? 5f : 8f) && Time.time >= nextReroute)
        {
            nextReroute = Time.time + 1f;
            Reroute();
        }
        ExtendRoute();
        TrimRoute();

        senseTimer -= dt;
        if (senseTimer <= 0f)
        {
            senseTimer = 0.1f;
            Sense();
        }

        float v = Mathf.Max(0f, car.ForwardSpeed);
        float steer = ComputeSteering(v, out float headingError);

        // --- Vitesse voulue (modèle IDM) ---
        // Le temps qu'il fait : un conducteur sur dix ne ralentit pas
        bool imprudent = noiseSeed > 900f && EffetsMeteoConduite.Imprudents(transform.position);
        float v0 = speedLimit * (RoadRage || imprudent ? 1f : EffetsMeteoConduite.AllureDesGens), ecart = RoadRage || imprudent ? headway : headway * EffetsMeteoConduite.EcartDesGens;
        if (Meteo.Actif && !RoadRage) v0 = Mathf.Min(v0, NuitDeNeige.LimiteDesGens); // sur la neige, même le plus pressé
        if (headingError > 40f) v0 = Mathf.Min(v0, 3f);   // mal orientée (après un choc) : on se remet doucement
        float a = RoadRage ? car.MaxAccelerationAt(0f) : comfortableAcceleration;
        float b = RoadRage ? rageBraking : comfortableBraking;
        float acc = a * (1f - Mathf.Pow(v / Mathf.Max(v0, 0.1f), 4f));
        if (v0 < 0.2f) acc = Mathf.Min(acc, -b);
        if (obstacleGap < float.MaxValue)
        {
            float gap = Mathf.Max(obstacleGap, 0.05f);
            float sStar = minGap + Mathf.Max(0f, v * ecart + v * (v - obstacleSpeed) / (2f * Mathf.Sqrt(a * b)));
            acc -= a * (sStar / gap) * (sStar / gap);
            if (obstacleGap < 0.5f) acc = -car.MaxBrakeDeceleration;
        }
        acc = Mathf.Clamp(acc, -car.MaxBrakeDeceleration, a);

        // --- Déblocage : la voiture veut avancer mais ne bouge pas (contre un mur, une autre voiture...) ---
        if (v < 0.3f) stoppedTime += dt; else stoppedTime = 0f;
        if (v < 0.3f && acc > 0.3f && reverseTime <= 0f) blockedTime += dt; else blockedTime = 0f;
        if (v > 3f) reverseAttempts = 0;
        if (blockedTime > (RoadRage ? 1.2f : 3f) && reverseAttempts < (RoadRage ? 10 : 3))
        {
            reverseTime = 2f;
            reverseAttempts++;
            blockedTime = 0f;
        }
        if (reverseTime > 0f)
        {
            reverseTime -= dt;
            car.SetAIInput(-0.4f, -steer);
            return;
        }

        // Road Rage : il zigzague, de plus en plus à haute vitesse
        if (RoadRage)
        {
            float noise = Mathf.PerlinNoise(Time.time * 0.8f, noiseSeed) - 0.5f;
            steer = Mathf.Clamp(steer + noise * 2f * rageSteerNoise * Mathf.Clamp01(v / 15f), -1f, 1f);
        }

        car.SetAIInput(AccelerationToThrottle(acc, v), steer);
    }

    // Accélération voulue → pédale d'accélérateur ou de frein
    private float AccelerationToThrottle(float acc, float v)
    {
        // Pente : la gravité aide ou freine
        float slope = -Vector3.Dot(Physics.gravity, transform.forward);
        float coastAccel = -(0.7f + slope); // ce que fait la voiture pied levé (frein moteur, roulement, pente)
        float throttle;
        if (acc > 0.05f && acc > coastAccel)
            throttle = (acc + slope + 0.2f) / car.MaxAccelerationAt(v);
        else if (acc > coastAccel)
            throttle = 0f;   // pied levé : le frein moteur suffit
        else
            throttle = (acc - coastAccel) / car.MaxBrakeDeceleration;

        // À l'arrêt, une pédale négative ferait reculer : on lâche tout, la voiture se tient immobile toute seule
        if (throttle < 0f && car.ForwardSpeed < 0.6f) throttle = 0f;
        return Mathf.Clamp(throttle, -1f, 1f);
    }

    // Poursuite d'un point situé devant sur la trajectoire (comme un conducteur qui regarde loin devant)
    private float ComputeSteering(float v, out float headingError)
    {
        float lookAhead = Mathf.Clamp(3.5f + 0.6f * v, 5f, 15f);
        Vector3 rearAxle = transform.position - transform.forward * (wheelbase * 0.5f);
        Vector3 target = PointAt(s + lookAhead);
        Vector3 local = transform.InverseTransformPoint(target) + new Vector3(0f, 0f, wheelbase * 0.5f);
        local.y = 0f;
        float alpha = Mathf.Atan2(local.x, local.z);
        headingError = Mathf.Abs(alpha) * Mathf.Rad2Deg;
        float distance = Mathf.Max(local.magnitude, 1f);
        float steerAngle = Mathf.Atan(2f * wheelbase * Mathf.Sin(alpha) / distance) * Mathf.Rad2Deg;
        if (showDebug) Debug.DrawLine(rearAxle + Vector3.up, target + Vector3.up, Color.green);
        return Mathf.Clamp(steerAngle / Mathf.Max(car.CurrentMaxSteerAngle, 1f), -1f, 1f);
    }

    // ------------------------------------------------------------------
    // Perception
    // ------------------------------------------------------------------

    private void Sense()
    {
        float v = Mathf.Max(0f, car.ForwardSpeed);
        float b = comfortableBraking;
        obstacleGap = float.MaxValue;
        obstacleSpeed = 0f;

        // Road Rage : il ne regarde que la route, pas les autres
        if (RoadRage)
        {
            speedLimit = SpeedLimitAhead(v);
            return;
        }

        float lookAhead = Mathf.Clamp(v * v / (2f * b) + 25f, 25f, 70f);
        float front = s + halfLength;

        // Autres voitures (IA ou celle du joueur)
        foreach (var other in EnterableVehicle.All)
        {
            if (other == null || other.Car == car) continue;
            Vector3 p = other.transform.position;
            if ((p - transform.position).sqrMagnitude > (lookAhead + 10f) * (lookAhead + 10f)) continue;
            if (!ProjectAhead(p, lookAhead, out float along, out float lat, out Vector3 tangent)) continue;

            float hl = 2.2f, hw = 0.9f;
            if (other.BodyCollider is BoxCollider box)
            {
                Vector3 size = Vector3.Scale(box.size, other.transform.lossyScale);
                hl = size.z * 0.5f;
                hw = size.x * 0.5f;
            }
            Vector3 normal = new Vector3(tangent.z, 0f, -tangent.x);
            Vector3 f = other.transform.forward, r = other.transform.right;
            float latExtent = Mathf.Abs(Vector3.Dot(r, normal)) * hw + Mathf.Abs(Vector3.Dot(f, normal)) * hl;
            float alongExtent = Mathf.Abs(Vector3.Dot(f, tangent)) * hl + Mathf.Abs(Vector3.Dot(r, tangent)) * hw;
            if (Mathf.Abs(lat) > halfWidth + latExtent + 0.3f) continue;

            // Voiture qui arrive en face, dans sa voie : on la croise
            float oncomingSide = network.DriveOnRight ? -1f : 1f;
            if (Vector3.Dot(f, tangent) < -0.5f && lat * oncomingSide > 0.8f) continue;

            float gap = along - front - alongExtent;
            float leadSpeed = other.Car != null && other.Car.Body != null
                ? Mathf.Max(0f, Vector3.Dot(other.Car.Body.linearVelocity, tangent)) : 0f;
            Consider(gap, leadSpeed);
        }

        // Piétons
        foreach (var ped in PedestrianAI.All)
        {
            if (ped == null) continue;
            Vector3 p = ped.IsDead || ped.CurrentState == PedestrianAI.State.Ragdoll ? ped.BodyPosition : ped.transform.position;
            ConsiderPerson(p, lookAhead, front);
        }

        // Le joueur à pied
        // Le joueur à pied, debout ou au sol
        var player = ThirdPersonControllerCache.Get();
        if (player != null && player.enabled)
            ConsiderPerson(player.transform.position, lookAhead, front);
        else if (PlayerRagdoll.Instance != null && PlayerRagdoll.Instance.IsDown)
            ConsiderPerson(PlayerRagdoll.Instance.BodyPosition, lookAhead, front);

        Crue(lookAhead);

        // Carrefours : on demande le passage, et sans autorisation on s'arrête avant
        speedLimit = SpeedLimitAhead(v);
        foreach (var p in passages)
        {
            p.distanceToEntry = p.entryS - front;
            if (p.granted) continue;
            float requestDistance = Mathf.Max(30f, v * v / (2f * b) + 15f);
            if (p.distanceToEntry > requestDistance) break;
            if (p.requestTime < 0f)
            {
                p.requestTime = Time.time;
                p.node.waiting.Add(p);
            }
            // On ne réserve le carrefour qu'au dernier moment, pour ne pas bloquer les autres en restant loin
            float decisionDistance = Mathf.Max(8f, v * v / (2f * b) + 4f);
            if (p.distanceToEntry <= decisionDistance) TryGrant(p);
            if (!p.granted)
            {
                Consider(p.distanceToEntry + minGap - 1f, 0f); // s'arrêter à la ligne
                break;
            }
        }
    }

    // Une rue inondée devant : il s'arrête et regarde. Quelqu'un est ressorti de l'autre côté : il ose. Sinon, au bout d'un moment, demi-tour
    private float attendEau;
    /// <summary>Arrêté devant l'eau, et nombre de demi-tours faits (essais).</summary>
    public bool DevantLEau { get; private set; }
    public int DemiTours { get; private set; }
    private void Crue(float lookAhead)
    {
        DevantLEau = false;
        if (!Inondation.Active) { attendEau = 0f; return; }
        ZoneInondable zone = null; float loin = 0f, pire = 0f;
        for (float d = halfLength; d < lookAhead + 30f; d += 2f)
        {
            float eau = ZoneInondable.A(PointAt(s + d), out var z);
            if (eau > Inondation.Refus && zone == null) { if (d > lookAhead) break; (zone, loin) = (z, d - halfLength); }
            pire = Mathf.Max(pire, eau);
        }
        if (zone == null || ZoneInondable.A(transform.position, out _) > 0.1f) { attendEau = 0f; return; }
        if (pire < 0.35f && Time.time - zone.DernierPassage < 25f) return;
        Consider(Mathf.Max(0f, loin - 1.5f), 0f);
        if (loin > 9f || car.SpeedKmh > 2f) return;
        DevantLEau = true;
        if ((attendEau += 0.1f) < 6f + noiseSeed * 0.006f || reverseTime > 0f) return;
        attendEau = 0f; DemiTours++;
        Reroute(true);
    }

    private void ConsiderPerson(Vector3 p, float lookAhead, float front)
    {
        if ((p - transform.position).sqrMagnitude > (lookAhead + 5f) * (lookAhead + 5f)) return;
        if (!ProjectAhead(p, lookAhead, out float along, out float lat, out _)) return;
        if (Mathf.Abs(lat) > halfWidth + 0.4f + pedestrianMargin) return;
        Consider(along - front - 0.4f, 0f);
    }

    private void Consider(float gap, float speed)
    {
        if (gap < obstacleGap)
        {
            obstacleGap = gap;
            obstacleSpeed = speed;
        }
    }

    // Vitesse permise maintenant pour pouvoir ralentir à temps avant chaque virage et carrefour
    private float SpeedLimitAhead(float v)
    {
        float b = RoadRage ? rageBraking : comfortableBraking;
        // En Road Rage, il surestime ce que la voiture peut tenir en virage, plus ou moins selon le moment
        float latAcc = RoadRage ? rageLateral * Mathf.Lerp(0.85f, 1.3f, Mathf.PerlinNoise(noiseSeed, Time.time * 0.15f))
                                : lateralAcceleration;
        float limit = cruise;
        float horizon = Mathf.Max(30f, v * v / (2f * b) + 20f);
        float end = routeS[routeS.Count - 1] - 4f;
        // Les points sont lus dans l'ordre le long de l'itinéraire : on reprend la recherche là où elle s'était arrêtée
        int hintA = segment, hintM = segment, hintC = segment;
        for (float d = 0f; d <= horizon && s + d < end; d += 2f)
        {
            float k = CurvatureAt(s + d, ref hintA, ref hintM, ref hintC);
            float vc = Mathf.Max(Mathf.Sqrt(latAcc / Mathf.Max(k, 1e-4f)), 2.5f);
            float ahead = Mathf.Max(0f, d - halfLength);
            limit = Mathf.Min(limit, Mathf.Sqrt(vc * vc + 2f * b * ahead));
        }
        if (RoadRage) return limit; // les carrefours, il s'en fiche
        float vj = junctionSpeedKmh / 3.6f;
        foreach (var p in passages)
        {
            float ahead = p.entryS - (s + halfLength);
            if (ahead > horizon) break;
            if (s - halfLength > p.exitS) continue;
            limit = Mathf.Min(limit, Mathf.Sqrt(vj * vj + 2f * b * Mathf.Max(0f, ahead)));
        }
        return limit;
    }

    private float CurvatureAt(float sq, ref int hintA, ref int hintM, ref int hintC)
    {
        Vector3 a = PointAt(sq - 3f, ref hintA), m = PointAt(sq, ref hintM), c = PointAt(sq + 3f, ref hintC);
        Vector3 d1 = m - a, d2 = c - m;
        d1.y = 0f;
        d2.y = 0f;
        if (d1.sqrMagnitude < 0.01f || d2.sqrMagnitude < 0.01f) return 0f;
        float angle = Vector3.Angle(d1, d2) * Mathf.Deg2Rad;
        return angle / ((d1.magnitude + d2.magnitude) * 0.5f);
    }

    // Projette un point sur l'itinéraire devant la voiture : distance le long de l'itinéraire et écart latéral (> 0 = à droite)
    private bool ProjectAhead(Vector3 p, float maxAhead, out float along, out float lat, out Vector3 tangent)
    {
        along = 0f;
        lat = float.MaxValue;
        tangent = transform.forward;
        float best = float.MaxValue;
        bool found = false;
        for (int i = segment; i < route.Count - 1; i++)
        {
            if (routeS[i] > s + maxAhead) break;
            Vector3 a = route[i], c = route[i + 1];
            if (Mathf.Abs(p.y - (a.y + c.y) * 0.5f) > 4f) continue;
            Vector3 ab = c - a;
            ab.y = 0f;
            float len = ab.magnitude;
            if (len < 1e-4f) continue;
            Vector3 dir = ab / len;
            Vector3 ap = p - a;
            ap.y = 0f;
            float t = Mathf.Clamp(Vector3.Dot(ap, dir), 0f, len);
            Vector3 closest = a + dir * t;
            Vector3 off = p - closest;
            off.y = 0f;
            float d2 = off.sqrMagnitude;
            if (d2 < best)
            {
                best = d2;
                along = routeS[i] + t;
                Vector3 right = new Vector3(dir.z, 0f, -dir.x);
                lat = Vector3.Dot(off, right);
                tangent = dir;
                found = true;
            }
        }
        return found && along > s;
    }

    // Reconstruit l'itinéraire depuis la voie la plus proche, dans le sens où la voiture roule
    private void Reroute(bool demiTour = false)
    {
        Vector3 heading = demiTour ? -transform.forward : rb.linearVelocity.sqrMagnitude > 4f ? rb.linearVelocity : transform.forward;
        if (!network.TryFindNearestLane(transform.position, heading, 25f, out var lane, out float d)) return;
        route.Clear();
        routeS.Clear();
        ReleaseAllPassages();
        segment = 0;
        AppendLane(lane, Mathf.Max(0f, d));
        lastLane = lane;
        ExtendRoute();
        UpdateProgress();
    }

    // La voiture que le joueur vise en ce moment (calculé une fois par image pour toutes les voitures)
    private static int aimFrame = -1;
    private static TrafficCar aimedCar;
    private static readonly RaycastHit[] aimHits = new RaycastHit[16];

    private static TrafficCar GetAimedCar(float maxDistance)
    {
        if (aimFrame == Time.frameCount) return aimedCar;
        aimFrame = Time.frameCount;
        aimedCar = null;
        foreach (var aimer in AimThreat.All)
        {
            if (aimer == null || !aimer.IsAiming) continue;
            int count = Physics.RaycastNonAlloc(aimer.AimOrigin, aimer.AimDirection, aimHits, maxDistance, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            Collider first = null;
            for (int i = 0; i < count; i++)
            {
                if (aimHits[i].collider.transform.IsChildOf(aimer.transform)) continue; // le tireur lui-même
                if (aimHits[i].distance < best) { best = aimHits[i].distance; first = aimHits[i].collider; }
            }
            if (first == null) continue;
            aimedCar = first.GetComponentInParent<TrafficCar>(); // le premier objet touché doit être la voiture (pas un mur devant)
            if (aimedCar != null) break;
        }
        return aimedCar;
    }

    // ------------------------------------------------------------------
    // Priorité aux carrefours
    // ------------------------------------------------------------------

    private void TryGrant(Passage p)
    {
        foreach (var q in p.node.inside)
            if (q != p && !Compatible(p, q)) return;
        // Un stop se marque, même si la rue est vide
        if (p.inLane.RuleAtEnd == RegleCarrefour.Stop && !p.stopped)
        {
            if (p.distanceToEntry < 6f && Mathf.Abs(car.SpeedKmh) < 2f) p.stopped = true;
            return;
        }
        // Celle qui a un stop ou un cédez le passage laisse passer l'autre rue. Sinon, premier arrivé, premier servi : une voiture déjà arrêtée à la ligne avant nous passe d'abord
        foreach (var q in p.node.waiting)
        {
            if (q == p || Compatible(p, q)) continue;
            if (p.Yields != q.Yields ? p.Yields && q.distanceToEntry < 25f : q.requestTime < p.requestTime && q.distanceToEntry < 10f) return;
        }
        p.granted = true;
        p.node.waiting.Remove(p);
        p.node.inside.Add(p);
    }

    // Deux trajectoires peuvent-elles traverser le carrefour en même temps ?
    private bool Compatible(Passage a, Passage b)
    {
        if (a.inLane == b.inLane) return true;          // à la file : la distance de sécurité suffit
        if (a.outLane == b.outLane) return false;       // elles iraient au même endroit
        bool right = network.DriveOnRight;
        bool aCrosses = right ? a.turnAngle < -30f : a.turnAngle > 30f;   // tourner en coupant la voie d'en face
        bool bCrosses = right ? b.turnAngle < -30f : b.turnAngle > 30f;
        bool aNear = right ? a.turnAngle > 30f : a.turnAngle < -30f;      // tourner du côté du trottoir
        bool bNear = right ? b.turnAngle > 30f : b.turnAngle < -30f;
        if (Vector3.Dot(a.inDir, b.inDir) < -0.7f) return !aCrosses && !bCrosses; // face à face
        return aNear && bNear;
    }

    private void ReleasePassage(Passage p)
    {
        p.node.inside.Remove(p);
        p.node.waiting.Remove(p);
    }

    private void ReleaseAllPassages()
    {
        foreach (var p in passages) ReleasePassage(p);
        passages.Clear();
    }

    // ------------------------------------------------------------------
    // Itinéraire
    // ------------------------------------------------------------------

    private void UpdateProgress()
    {
        Vector3 pos = transform.position;
        float best = float.MaxValue;
        int bestIndex = segment;
        float bestT = 0f;
        for (int i = Mathf.Max(0, segment - 3); i < Mathf.Min(route.Count - 1, segment + 25); i++)
        {
            Vector3 a = route[i], ab = route[i + 1] - a;
            ab.y = 0f;
            float len = ab.magnitude;
            if (len < 1e-4f) continue;
            Vector3 dir = ab / len;
            Vector3 ap = pos - a;
            ap.y = 0f;
            float t = Mathf.Clamp(Vector3.Dot(ap, dir), 0f, len);
            Vector3 off = ap - dir * t;
            float d2 = off.sqrMagnitude;
            if (d2 < best)
            {
                best = d2;
                bestIndex = i;
                bestT = t;
            }
        }
        segment = bestIndex;
        s = routeS[segment] + bestT;
        lateral = Mathf.Sqrt(best);
        lost = lateral > 15f;
    }

    // Garde toujours au moins 150 m d'itinéraire devant la voiture
    private void ExtendRoute()
    {
        for (int guard = 0; guard < 10 && routeS[routeS.Count - 1] - s < 150f; guard++)
        {
            var node = lastLane.EndNode;
            var next = ChooseNextLane(node, lastLane);
            if (next == null) return; // au bout d'un sens unique sans issue
            Vector3 inDir = RouteEndDirection();
            float entryS = routeS[routeS.Count - 1];
            float exitS = AppendLane(next, 0f);
            if (node.IsJunction)
            {
                Vector3 outDir = next.DirectionAt(Mathf.Min(1f, next.Length));
                passages.Add(new Passage
                {
                    car = this, node = node, inLane = lastLane, outLane = next, inDir = inDir,
                    turnAngle = Vector3.SignedAngle(inDir, outDir, Vector3.up),
                    entryS = entryS, exitS = exitS,
                });
            }
            lastLane = next;
        }
    }

    // Listes réutilisées par ChooseNextLane (évite des allocations à chaque carrefour)
    private static readonly List<RoadNetwork.Lane> laneOptions = new List<RoadNetwork.Lane>();
    private static readonly List<float> laneWeights = new List<float>();
    private static readonly HashSet<RoadNetwork.Edge> seenEdges = new HashSet<RoadNetwork.Edge>();

    // Choix de la route suivante au carrefour : de préférence tout droit, rarement vers un cul-de-sac, jamais demi-tour
    private RoadNetwork.Lane ChooseNextLane(RoadNetwork.Node node, RoadNetwork.Lane arriving)
    {
        if (node.Degree <= 1) return arriving.Opposite; // cul-de-sac : demi-tour

        Vector3 inDir = arriving.DirectionAt(arriving.Length - 0.5f);
        var options = laneOptions;
        var weights = laneWeights;
        var seen = seenEdges;
        options.Clear();
        weights.Clear();
        seen.Clear();
        foreach (var e in node.edges)
        {
            if (!seen.Add(e)) continue;
            if (e.IsLoop)
            {
                if (e == arriving.edge) AddOption(arriving);
                else { AddOption(e.forwardLane); AddOption(e.backwardLane); }
                continue;
            }
            if (e == arriving.edge) continue;
            AddOption(e.GetLane(e.a == node));
        }

        void AddOption(RoadNetwork.Lane lane)
        {
            if (lane == null) return; // sens interdit
            Vector3 start = lane.PointAt(0f);
            Vector3 outDir = lane.PointAt(Mathf.Min(8f, lane.Length * 0.5f)) - start;
            outDir.y = 0f;
            if (outDir.sqrMagnitude < 1e-4f) outDir = lane.DirectionAt(0f);
            float angle = Vector3.Angle(inDir, outDir);
            if (angle > 150f) return;
            float w = 1.2f + Mathf.Cos(angle * Mathf.Deg2Rad);
            if (lane.EndNode.IsDeadEnd) w *= 0.15f;
            options.Add(lane);
            weights.Add(w);
        }

        if (options.Count == 0)
        {
            foreach (var e in node.edges)
                if (e != arriving.edge && e.GetLane(e.a == node) is { } sortie) return sortie;
            return arriving.Opposite;
        }

        float total = 0f;
        foreach (float w in weights) total += w;
        float pick = Random.Range(0f, total);
        for (int i = 0; i < options.Count; i++)
        {
            pick -= weights[i];
            if (pick <= 0f) return options[i];
        }
        return options[options.Count - 1];
    }

    // Ajoute une voie à l'itinéraire (raccordée par une courbe) ; renvoie la position (s) où commence la voie
    private float AppendLane(RoadNetwork.Lane lane, float from)
    {
        float t0 = Mathf.Max(from, Trim(lane.StartNode, lane));
        float t1 = lane.Length - Trim(lane.EndNode, lane);
        if (t1 < t0)
        {
            float mid = Mathf.Clamp((t0 + t1) * 0.5f, 0f, lane.Length);
            t0 = t1 = mid;
        }

        Vector3 start = lane.PointAt(t0);
        if (route.Count > 0) AddConnector(start, lane.DirectionAt(t0));
        else AddPoint(start);
        float startS = routeS[routeS.Count - 1];

        for (int i = 0; i < lane.points.Count; i++)
            if (lane.distances[i] > t0 && lane.distances[i] < t1) AddPoint(lane.points[i]);
        AddPoint(lane.PointAt(t1));
        return startS;
    }

    // Distance coupée au bout d'une voie : on s'arrête au bord du carrefour, ou un peu avant le fond d'un cul-de-sac
    private static float Trim(RoadNetwork.Node node, RoadNetwork.Lane lane)
    {
        if (node.IsJunction) return node.radius;
        if (node.IsDeadEnd) return Mathf.Min(6f, lane.Length * 0.3f);
        return 0f;
    }

    // Courbe de Bézier entre la fin de l'itinéraire et le début de la voie suivante
    private void AddConnector(Vector3 p3, Vector3 t3)
    {
        Vector3 p0 = route[route.Count - 1];
        Vector3 t0 = RouteEndDirection();
        float dist = Vector3.Distance(p0, p3);
        if (dist < 0.3f) return;
        float k = dist * 0.45f;
        if (Vector3.Dot(t0, t3) < -0.5f) k = Mathf.Max(k, 6f); // demi-tour : boucle plus large
        Vector3 p1 = p0 + t0 * k, p2 = p3 - t3 * k;
        int n = Mathf.Max(2, Mathf.CeilToInt((dist + 2f * k) / 1.5f));
        for (int i = 1; i <= n; i++)
        {
            float t = (float)i / n, u = 1f - t;
            Vector3 p = u * u * u * p0 + 3f * u * u * t * p1 + 3f * u * t * t * p2 + t * t * t * p3;
            p.y = network.HeightAt(p);
            AddPoint(p);
        }
    }

    private Vector3 RouteEndDirection()
    {
        int c = route.Count;
        if (c < 2) return transform.forward;
        Vector3 d = route[c - 1] - route[c - 2];
        d.y = 0f;
        return d.sqrMagnitude > 1e-6f ? d.normalized : transform.forward;
    }

    private void AddPoint(Vector3 p)
    {
        if (route.Count == 0)
        {
            route.Add(p);
            routeS.Add(0f);
            return;
        }
        float d = Vector3.Distance(route[route.Count - 1], p);
        if (d < 0.05f) return;
        route.Add(p);
        routeS.Add(routeS[routeS.Count - 1] + d);
    }

    // Oublie la partie de l'itinéraire déjà parcourue
    private void TrimRoute()
    {
        for (int i = passages.Count - 1; i >= 0; i--)
        {
            var p = passages[i];
            if (s - halfLength > p.exitS + 1.5f)
            {
                ReleasePassage(p);
                passages.RemoveAt(i);
            }
        }
        if (segment > 40)
        {
            route.RemoveRange(0, 30);
            routeS.RemoveRange(0, 30);
            segment -= 30;
        }
    }

    private Vector3 PointAt(float sq)
    {
        int hint = segment;
        return PointAt(sq, ref hint);
    }

    // Point de l'itinéraire à la distance sq. "hint" : segment où commencer à chercher (mis à jour),
    // pour lire des points successifs sans tout reparcourir depuis la voiture à chaque fois.
    private Vector3 PointAt(float sq, ref int hint)
    {
        int last = route.Count - 1;
        if (sq <= routeS[0]) return route[0];
        if (sq >= routeS[last]) return route[last];
        int i = Mathf.Clamp(hint, 0, last - 1);
        while (i > 0 && routeS[i] > sq) i--;
        while (i < last - 1 && routeS[i + 1] < sq) i++;
        hint = i;
        float len = routeS[i + 1] - routeS[i];
        return Vector3.Lerp(route[i], route[i + 1], len > 1e-4f ? (sq - routeS[i]) / len : 0f);
    }

    private void OnDrawGizmosSelected()
    {
        if (route.Count < 2) return;
        Gizmos.color = Color.green;
        for (int i = Mathf.Max(1, segment); i < route.Count; i++)
            Gizmos.DrawLine(route[i - 1] + Vector3.up * 0.5f, route[i] + Vector3.up * 0.5f);
        foreach (var p in passages)
        {
            Gizmos.color = p.granted ? Color.green : p.requestTime >= 0f ? Color.red : Color.gray;
            Gizmos.DrawSphere(PointAt(p.entryS) + Vector3.up * 0.5f, 0.4f);
        }
        if (obstacleGap < float.MaxValue)
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(PointAt(s + halfLength + obstacleGap) + Vector3.up, 0.6f);
        }
    }
}

/// <summary>Accès rapide au personnage du joueur (cherché une seule fois).</summary>
public static class ThirdPersonControllerCache
{
    private static ThirdPersonController cached;
    private static float nextSearch;
    // Sans ça, l'heure de la partie précédente restait : au lancement suivant, personne ne voyait le joueur pendant plusieurs secondes
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() { cached = null; nextSearch = 0f; }

    public static ThirdPersonController Get()
    {
        if (cached == null && Time.time >= nextSearch)
        {
            cached = Object.FindAnyObjectByType<ThirdPersonController>();
            nextSearch = Time.time + 0.5f;
        }
        return cached;
    }
}
