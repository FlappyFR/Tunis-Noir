using System;
using UnityEngine;

/// <summary>
/// Seul lien entre la conduite existante et tout le reste (corps, habitacle, radio, chocs). Lecture seule : ne change jamais la conduite.
/// Ce que CarController ne donne pas est calculé d'après le mouvement de la voiture : accélérations, rapport engagé, régime.
/// </summary>
[DefaultExecutionOrder(5)]
[RequireComponent(typeof(CarController))]
[DisallowMultipleComponent]
public class LectureConduite : MonoBehaviour
{
    public CarController Voiture { get; private set; }
    public Rigidbody Corps { get; private set; }

    /// <summary>Vitesse vers l'avant, en m/s (négative en marche arrière).</summary>
    public float Vitesse { get; private set; }
    public float VitesseKmh { get; private set; }
    /// <summary>Accélérations ressenties dans la voiture, en m/s² : droite, haut (sans la pesanteur), avant.</summary>
    public Vector3 Acceleration { get; private set; }
    public float AccelerationAvant => Acceleration.z;
    public float AccelerationLaterale => Acceleration.x;
    /// <summary>Angle des roues avant, en degrés (positif = à droite).</summary>
    public float AngleRoues { get; private set; }
    public float Accelerateur { get; private set; }
    public float Frein { get; private set; }
    public bool FreinAMain { get; private set; }
    /// <summary>-1 = marche arrière, 0 = point mort, 1 à 5.</summary>
    public int Rapport { get; private set; }
    /// <summary>Tours par minute.</summary>
    public float Regime { get; private set; }
    public int RouesAuSol { get; private set; }
    public bool Conduite => Voiture.HasDriver || Voiture.AIControlled;
    /// <summary>Contact mis. Suit la présence d'un conducteur tant que personne ne tourne la clé (voir PrendreLeContact).</summary>
    public bool MoteurAllume => !Voiture.EngineBroken && !Voiture.EngineStalled && (contactManuel ?? Conduite);

    /// <summary>Quelqu'un est parti en laissant tourner le moteur.</summary>
    public bool ContactLaisse => contactManuel == true && !Voiture.EngineBroken && !Voiture.EngineStalled;

    /// <summary>
    /// Ce que fait une roue, tel qu'on doit le voir et l'entendre. La conduite fait patiner les roues motrices dès qu'on accélère et bloque les quatre au moindre
    /// coup de frein : pris tels quels, les pneus hurleraient sans arrêt. Ici, une roue suit le sol, et ne patine ou ne se bloque que quand une vraie voiture le ferait.
    /// </summary>
    public struct EtatRoue
    {
        /// <summary>Rotation, en degrés par seconde (positif = vers l'avant).</summary>
        public float rotation;
        /// <summary>1 = la limite : au-delà, le pneu glisse.</summary>
        public float glissement;
        /// <summary>Part du poids de la voiture sur cette roue : 1 = sa part normale.</summary>
        public float charge;
        public bool auSol, bloquee, patine;
        /// <summary>Météo : eau sous le pneu en mm, sol mouillé de 0 à 1, part de flottement (EffetsMeteoConduite).</summary>
        public float eau, mouille, flottement;
        /// <summary>Le point de contact, et la vitesse de la roue par rapport au sol.</summary>
        public Vector3 point, normale, vitesse;
    }
    private EtatRoue[] etats = new EtatRoue[0];
    private float freinAFond, coince;
    private EffetsMeteoConduite meteo;
    /// <summary>Part des roues qui flottent sur l'eau : le volant est léger, le moteur monte dans les tours.</summary>
    public float Flotte => meteo != null || TryGetComponent(out meteo) ? meteo.Flotte : 0f;
    public int NombreDeRoues => etats.Length;
    public EtatRoue Roue(int i) => i >= 0 && i < etats.Length ? etats[i] : default;

    /// <summary>Le rapport change : ancien, nouveau.</summary>
    public event Action<int, int> RapportChange;

    private bool? contactManuel;
    private Vector3 vitesseAvant, lissee;
    private bool aUneVitesse;
    private float dernierChangement = float.NegativeInfinity, arretDepuis;
    private FicheVehicule fiche;

    /// <summary>Tous les véhicules présents.</summary>
    public static readonly System.Collections.Generic.List<LectureConduite> Toutes = new System.Collections.Generic.List<LectureConduite>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() => Toutes.Clear();
    private void OnEnable() => Toutes.Add(this);
    private void OnDisable() => Toutes.Remove(this);

    private void Awake()
    {
        Voiture = GetComponent<CarController>();
        Corps = GetComponent<Rigidbody>();
    }

    private void Start()
    {
        fiche = TryGetComponent<Habitacle>(out var h) && h.Fiche != null ? h.Fiche : ScriptableObject.CreateInstance<FicheVehicule>();
        Regime = fiche.ralenti;
    }

    /// <summary>Quelqu'un tourne la clé. null = de nouveau automatique.</summary>
    public void PrendreLeContact(bool? allume) => contactManuel = allume;

    /// <summary>À l'arrêt, il met lui-même le point mort. N'a aucun effet sur la conduite, qui n'a pas de rapports.</summary>
    public void PasserAuPointMort()
    {
        if (Rapport == 0 || Mathf.Abs(Vitesse) > 0.5f) return;
        int ancien = Rapport;
        Rapport = 0;
        dernierChangement = Time.time;
        RapportChange?.Invoke(ancien, 0);
    }

    /// <summary>Au rythme actuel, il changera encore de rapport dans moins de tant de secondes.</summary>
    public bool ChangeraDans(float secondes)
    {
        if (fiche == null || Rapport < 1 || !MoteurAllume) return false;
        float vmax = Voiture.MaxSpeedKmh / 3.6f, v = Mathf.Max(0f, Vitesse + AccelerationAvant * secondes), regime = RegimeA(Rapport, v, vmax);
        if (AccelerationAvant > 0.5f && Accelerateur > 0.05f) return Rapport < fiche.vitesseParRapport.Length && regime > Mathf.Lerp(2500f, fiche.regimeMaximum * 0.92f, Accelerateur);
        return AccelerationAvant < -0.5f && Rapport > 1 && regime < Mathf.Lerp(1250f, 2900f, Accelerateur);
    }

    /// <summary>Oublie la vitesse précédente (voiture déplacée d'un coup).</summary>
    public void Remettre() => aUneVitesse = false;

    private void FixedUpdate()
    {
        // Variation de vitesse depuis le pas précédent : c'est l'accélération, virages et bosses compris
        float dt = Time.fixedDeltaTime;
        Vector3 v = Corps.linearVelocity;
        Vector3 a = aUneVitesse ? (v - vitesseAvant) / dt : Vector3.zero;
        vitesseAvant = v;
        aUneVitesse = true;
        a = Vector3.ClampMagnitude(transform.InverseTransformDirection(a), 60f);
        lissee = Vector3.Lerp(lissee, a, 1f - Mathf.Exp(-dt / 0.05f));
        Acceleration = lissee;
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f || fiche == null) return;
        Vitesse = Voiture.ForwardSpeed;
        VitesseKmh = Voiture.SpeedKmh;

        // Roues
        float angle = 0f, freinAvant = 0f, freinArriere = 0f;
        int directrices = 0, autres = 0, sol = 0;
        for (int i = 0; i < Voiture.WheelCount; i++)
        {
            var w = Voiture.GetWheelCollider(i);
            if (w == null) continue;
            if (w.isGrounded) sol++;
            if (Voiture.IsSteerWheel(i)) { angle += w.steerAngle; freinAvant += w.brakeTorque; directrices++; }
            else { freinArriere += w.brakeTorque; autres++; }
        }
        RouesAuSol = sol;
        AngleRoues = directrices > 0 ? angle / directrices : 0f;

        // Pédales : dans la conduite, appuyer à l'opposé du mouvement freine
        float gaz = Voiture.ThrottleInput;
        bool freine = Mathf.Abs(Vitesse) > 0.5f && Mathf.Abs(gaz) > 0.01f && Mathf.Sign(gaz) != Mathf.Sign(Vitesse);
        Frein = Conduite && freine ? Mathf.Abs(gaz) : 0f;
        Accelerateur = Conduite && !freine ? Mathf.Abs(gaz) : 0f;
        // Le frein à main serre bien plus fort l'arrière que l'avant
        FreinAMain = Conduite && autres > 0 && directrices > 0 && freinArriere / autres - freinAvant / directrices > 1500f;

        Boite(dt, gaz);
        Roues(dt);
    }

    private void Roues(float dt)
    {
        int n = Voiture.WheelCount;
        if (etats.Length != n) etats = new EtatRoue[n];
        float v = Corps.linearVelocity.magnitude;
        freinAFond = Frein > 0.9f && v > 5f ? freinAFond + dt : Mathf.MoveTowards(freinAFond, 0f, 4f * dt);
        // Pleins gaz sans avancer : contre un mur, ou frein à main serré
        coince = Accelerateur > 0.6f && MoteurAllume && v < 1.5f ? coince + dt : 0f;
        for (int i = 0; i < n; i++)
        {
            var w = Voiture.GetWheelCollider(i);
            if (w == null) { etats[i] = default; continue; }
            ref var e = ref etats[i];
            float avant = e.rotation;
            bool directrice = Voiture.IsSteerWheel(i), motrice = Mathf.Abs(w.motorTorque) > 1f;
            e.auSol = w.GetGroundHit(out var sol);
            (e.bloquee, e.patine) = (false, false);
            float adherence = 1f; e.eau = e.mouille = e.flottement = 0f;
            if ((meteo != null || TryGetComponent(out meteo)) && meteo.Agit) (adherence, e.eau, e.mouille, e.flottement) = (Mathf.Max(0.2f, meteo.AdherenceDe(i)), meteo.ProfondeurDe(i), meteo.MouilleDe(i), meteo.FlottementDe(i));
            if (!e.auSol)
            {
                // En l'air : elle continue sur sa lancée
                e.glissement = e.charge = 0f;
                e.rotation = Mathf.MoveTowards(avant, 0f, (Frein > 0.1f || (FreinAMain && !directrice) ? 6000f : 200f) * dt);
                continue;
            }
            (e.point, e.normale, e.vitesse) = (sol.point, sol.normal, Corps.GetPointVelocity(sol.point));
            e.charge = Mathf.Clamp(sol.force * n / (Corps.mass * 9.81f), 0f, 3f);
            float roule = Vector3.Dot(e.vitesse, sol.forwardDir) / w.radius * Mathf.Rad2Deg;
            // En travers : la part de la limite déjà utilisée par le virage
            float travers = Mathf.Abs(sol.sidewaysSlip) / Mathf.Max(0.05f, w.sidewaysFriction.extremumSlip) * Mathf.InverseLerp(1f, 4f, v);
            float long_ = 0f;
            if (FreinAMain && !directrice) { long_ = 1.5f * Mathf.InverseLerp(1f, 6f, v); e.bloquee = true; }
            else if (Frein > 0f)
            {
                // Une vraie roue ne se bloque qu'à fond, et pas tout de suite
                long_ = Mathf.Lerp(0.5f * Frein, 1.2f, Mathf.InverseLerp(0.45f, 1f, freinAFond));
                e.bloquee = long_ >= 1f;
            }
            else if (motrice)
            {
                long_ = Mathf.Clamp01(Mathf.Abs(AccelerationAvant) / 6f) * Accelerateur;
                if (coince > 0.35f) { long_ = Mathf.Min(1.6f, 1f + coince - 0.35f); e.patine = true; }
            }
            // Sur un sol glissant, la même poussée arrive plus vite à la limite : le murmure prévient plus tôt
            if (!e.bloquee && !e.patine) long_ = Mathf.Min(1.6f, long_ / adherence);
            e.glissement = Mathf.Sqrt(travers * travers + long_ * long_);
            float but = e.bloquee ? 0f : e.patine ? Mathf.Sign(w.motorTorque) * 2200f * Mathf.Min(1f, (coince - 0.35f) * 2f) : roule;
            // Une roue lancée ne s'arrête pas dans l'instant
            e.rotation = Mathf.MoveTowards(avant, but, 14000f * dt);
        }
    }

    // La conduite n'a pas de rapports : ceux-ci servent seulement au levier, au régime et au son
    private void Boite(float dt, float gaz)
    {
        float vmax = Voiture.MaxSpeedKmh / 3.6f, v = Mathf.Abs(Vitesse);
        arretDepuis = v < 0.4f && Mathf.Abs(gaz) < 0.05f ? arretDepuis + dt : 0f;
        int voulu = Rapport;
        if (!MoteurAllume) voulu = 0;
        else if (Vitesse < -0.5f || (gaz < -0.05f && Vitesse < 0.5f)) voulu = -1;
        else if (Rapport <= 0) { if (Vitesse > 0.5f || gaz > 0.05f) voulu = Adapte(vmax); }
        else if (arretDepuis > 3f) voulu = 0;
        else if (Time.time - dernierChangement > (Frein > 0.1f ? 0.35f : 0.6f))
        {
            float monter = Mathf.Lerp(2500f, fiche.regimeMaximum * 0.92f, Accelerateur), descendre = Mathf.Lerp(1250f, 2900f, Accelerateur);
            float regime = RegimeA(Rapport, v, vmax);
            if (regime > monter && Rapport < fiche.vitesseParRapport.Length && RegimeA(Rapport + 1, v, vmax) > 1150f) voulu = Rapport + 1;
            else if (Rapport > 1 && regime < descendre && RegimeA(Rapport - 1, v, vmax) < monter * 0.9f) voulu = Rapport - 1;
        }
        if (arretDepuis > 3f && Rapport < 0) voulu = 0;
        if (voulu != Rapport)
        {
            int ancien = Rapport;
            Rapport = voulu;
            dernierChangement = Time.time;
            RapportChange?.Invoke(ancien, voulu);
        }

        float cible = !MoteurAllume ? 0f : Rapport == 0 ? fiche.ralenti + Accelerateur * 3500f : Mathf.Max(RegimeA(Rapport, v, vmax), fiche.ralenti + Accelerateur * 1100f * Mathf.InverseLerp(5f, 0f, v));
        if (MoteurAllume) cible += Flotte * Accelerateur * 1800f; // les roues flottent : plus rien ne le retient
        Regime = Mathf.MoveTowards(Regime, Mathf.Min(cible, fiche.regimeMaximum), 9000f * dt);
    }

    private int Adapte(float vmax)
    {
        float v = Mathf.Abs(Vitesse);
        for (int r = 1; r < fiche.vitesseParRapport.Length; r++) if (RegimeA(r, v, vmax) < 3500f) return r;
        return fiche.vitesseParRapport.Length;
    }

    private float RegimeA(int rapport, float v, float vmax)
    {
        if (rapport == 0) return fiche.ralenti;
        float part = rapport < 0 ? fiche.vitesseMarcheArriere : fiche.vitesseParRapport[Mathf.Clamp(rapport, 1, fiche.vitesseParRapport.Length) - 1];
        return v / (part * vmax) * fiche.regimeMaximum;
    }
}
