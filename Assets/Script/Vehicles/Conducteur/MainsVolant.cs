using UnityEngine;

/// <summary>
/// Les mains du conducteur sur le volant. Elles sont attachées au cercle et tournent avec lui. Chacune a une zone confortable :
/// quand elle en sort, elle lâche et reprend le volant plus loin pendant que l'autre tient bon. Les bras ne se croisent jamais.
/// Quand le volant revient tout seul, il glisse entre les doigts.
/// </summary>
[DefaultExecutionOrder(67)]
[RequireComponent(typeof(CorpsConducteur))]
[DisallowMultipleComponent]
public class MainsVolant : MonoBehaviour
{
    [Header("Zones confortables, en degrés sur le cadran (0 = midi, 90 = 3 h)")]
    [Tooltip("De 6 h 30 à 12 h 30.")] [SerializeField] private Vector2 zoneGauche = new Vector2(-165f, 15f);
    [Tooltip("De 11 h 30 à 5 h 30.")] [SerializeField] private Vector2 zoneDroite = new Vector2(-15f, 165f);
    [Tooltip("Position de repos : 9 h 15.")] [SerializeField] private float repos = 90f;
    [Tooltip("Écart minimal entre les deux mains sur le cercle.")] [SerializeField] private float ecartMinimal = 34f;

    [Header("Reprise")]
    [Tooltip("Durée d'une reprise quand le volant tourne vite, puis lentement.")] [SerializeField] private Vector2 dureeReprise = new Vector2(0.18f, 0.30f);
    [Tooltip("La main s'écarte du cercle de cette distance.")] [SerializeField] private float ecartement = 0.04f;

    [Header("Une seule main")]
    [Tooltip("Conduite tranquille depuis ce temps, en secondes.")] [SerializeField] private float tranquilleDepuis = 10f;
    [Tooltip("11 heures.")] [SerializeField] private float uneMain = -32f;

    [Header("Prise")]
    [Tooltip("Profondeur de la paume : de l'os à la peau, en mètres.")] [SerializeField] private float profondeurPaume = 0.014f;
    [Tooltip("Endroit de la main où passe le cercle, en part de la paume.")] [SerializeField] private float creux = 0.86f;
    [Tooltip("Le volant passe en biais dans la main, en degrés.")] [SerializeField] private float biais = 24f;

    public enum EtatMain { Tient, Reprend, Glisse, Ailleurs }

    private class Main
    {
        public EtatMain etat;
        /// <summary>Place sur le cercle, dans le repère du volant (tourne avec lui) : cadran = place + angle du volant.</summary>
        public float place;
        public float cadran, t, duree, depart, arrivee, relache, loin;
        public float[] serres, melange = new float[16];
        public object prete; // autre script qui utilise cette main
    }

    private readonly Main[] mains = { new Main(), new Main() };
    private static readonly float[] Pouce = { 14f, 16f, 22f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 24f };
    /// <summary>Cible d'une main posée sur le volant.</summary>
    public static readonly object Cercle = "volant";

    private CorpsConducteur corps;
    private Habitacle connu;
    private float tranquille, malPlace, tirage;
    private Vector2 allure;

    /// <summary>Où est chaque main sur le cadran, en degrés.</summary>
    public float Cadran(int cote) => mains[cote].cadran;
    public EtatMain Etat(int cote) => mains[cote].etat;
    /// <summary>Conduite d'une seule main, la gauche à 11 h.</summary>
    public bool UneSeuleMain { get; private set; }
    /// <summary>Rien ne presse : route droite, allure régulière.</summary>
    public bool EstCalme { get; private set; }
    /// <summary>Reprises faites depuis qu'il est assis.</summary>
    public int Reprises { get; private set; }

    private void Awake() => corps = GetComponent<CorpsConducteur>();

    // ------------------------------------------------------------------
    // Prêter une main (radio, levier, klaxon...)
    // ------------------------------------------------------------------

    /// <summary>Un geste prend cette main. Faux si l'autre ne tient pas le volant (sauf voiture arrêtée) ou si elle est déjà prise.</summary>
    public bool Preter(int cote, object qui, bool deuxMains = false)
    {
        var m = mains[cote];
        if (m.prete != null && m.prete != qui) return false;
        if (mains[1 - cote].etat is EtatMain.Reprend or EtatMain.Ailleurs && m.prete == null && !ALArret && !(deuxMains && ToutDroit)) return false;
        m.prete = qui;
        m.etat = EtatMain.Ailleurs;
        return true;
    }

    /// <summary>Comme Preter, mais prend aussi une main qui se repose sur la cuisse.</summary>
    public bool Emprunter(int cote, object qui, bool deuxMains = false)
    {
        var m = mains[cote];
        if (m.prete != Cuisse) return Preter(cote, qui, deuxMains);
        m.prete = null;
        if (Preter(cote, qui, deuxMains)) return true;
        m.prete = Cuisse;
        return false;
    }

    /// <summary>Un choc : les deux mains lâchent tout de suite, quoi qu'elles tiennent.</summary>
    public void Arracher(object qui)
    {
        UneSeuleMain = false;
        foreach (var m in mains) { m.prete = qui; m.etat = EtatMain.Ailleurs; }
    }

    private bool ToutDroit => corps.Voiture != null && Mathf.Abs(corps.Voiture.AngleVolant) < 12f && Mathf.Abs(corps.Voiture.Conduite.Voiture.SteerInput) < 0.05f;
    // Voiture arrêtée, volant immobile : il peut lâcher des deux mains
    private bool ALArret => corps.Voiture != null && corps.Voiture.Conduite.VitesseKmh < 3f && Mathf.Abs(corps.Voiture.Conduite.Voiture.SteerInput) < 0.05f && Mathf.Abs(corps.Voiture.VitesseVolant) < 20f;

    /// <summary>Le geste est fini : la main revient au volant.</summary>
    public void Rendre(int cote, object qui)
    {
        var m = mains[cote];
        if (m.prete == qui) m.prete = null;
    }

    public bool Libre(int cote) => mains[cote].prete == null;

    // ------------------------------------------------------------------
    // Chaque image
    // ------------------------------------------------------------------

    private void LateUpdate()
    {
        if (!corps.Assis || !corps.Conduit || corps.Libre.HasValue)
        {
            // Pas « connu != null » : une voiture détruite sous lui compte aussi, sinon une main resterait prêtée pour toujours
            if (connu is not null) mains[0].prete = mains[1].prete = null;
            connu = null;
            return;
        }
        var h = corps.Voiture;
        float dt = Time.deltaTime, angle = h.AngleVolant, vitesse = h.VitesseVolant;
        if (h != connu)
        {
            connu = h;
            Serrer(h);
            tranquille = malPlace = tirage = 0f;
            UneSeuleMain = false;
            Reprises = 0;
            for (int c = 0; c < 2; c++)
            {
                var m = mains[c];
                // Une main peut être prêtée avant même qu'il soit au volant : il s'assoit en tenant la portière
                m.loin = m.relache = 0f;
                m.etat = m.prete != null ? EtatMain.Ailleurs : EtatMain.Tient;
                m.cadran = c == 0 ? -repos : repos;
                m.place = m.cadran - angle;
                // Assis d'un coup : mains déjà posées. Sinon, elles y vont par un vrai trajet
                if (corps.Mains[c].Cible == null && m.prete == null) corps.Mains[c].Placer(Cercle, SurLeVolant(c, m.cadran, m.serres));
            }
        }

        bool seul = Mathf.Abs(h.Conduite.Voiture.SteerInput) < 0.05f && angle * vitesse < -1f; // le volant revient tout seul
        Tranquille(dt, angle, vitesse);

        for (int c = 0; c < 2; c++)
        {
            var m = mains[c];
            switch (m.etat)
            {
                case EtatMain.Tient:
                    m.cadran = m.place + angle;
                    if (seul && Mathf.Abs(vitesse) > 40f) m.etat = EtatMain.Glisse;
                    break;
                case EtatMain.Glisse:
                    // La main reste sur place, revient vers sa position de repos et referme les doigts quand le volant s'arrête
                    m.cadran = Mathf.MoveTowards(m.cadran, Repos(c), 170f * dt);
                    m.place = m.cadran - angle;
                    if (!seul || Mathf.Abs(vitesse) < 20f) m.etat = EtatMain.Tient;
                    break;
                case EtatMain.Reprend:
                    if (seul && Mathf.Abs(vitesse) > 40f) { m.etat = EtatMain.Glisse; m.place = m.cadran - angle; break; }
                    m.t += dt / m.duree;
                    // Le point visé tourne avec le volant une fois calculé ; la fin du trajet le rejoint exactement
                    m.cadran = Mathf.Lerp(m.depart, m.arrivee, Mathf.SmoothStep(0f, 1f, m.t));
                    if (m.t >= 1f) { m.etat = EtatMain.Tient; m.place = m.arrivee - angle; m.cadran = m.arrivee; }
                    break;
            }
            m.relache = Mathf.MoveTowards(m.relache, m.etat == EtatMain.Glisse ? 1f : 0f, dt / 0.09f);
        }

        Reprendre(angle, vitesse, dt);
        Retenir(h, vitesse);
        Rappeler(angle);
        Placer(h, dt);
        Epaules(angle, dt);
    }

    private float Repos(int c) => c == 0 ? (UneSeuleMain ? uneMain : -repos) : repos;
    private Vector2 Zone(int c) => c == 0 ? zoneGauche : zoneDroite;

    // Choisit la main qui doit lâcher, avant que l'autre soit en difficulté
    private void Reprendre(float angle, float vitesse, float dt)
    {
        if (mains[0].etat != EtatMain.Tient || mains[1].etat != EtatMain.Tient)
        {
            // Une main occupée ailleurs : l'autre doit tenir seule, elle glisse un peu si elle sort vraiment de sa zone
            for (int c = 0; c < 2; c++)
                if (mains[1 - c].etat == EtatMain.Ailleurs && mains[c].etat == EtatMain.Tient)
                {
                    var z = Zone(c);
                    float borne = Mathf.Clamp(mains[c].cadran, z.x - 10f, z.y + 10f);
                    if (borne != mains[c].cadran) { mains[c].cadran = borne; mains[c].place = borne - angle; mains[c].relache = Mathf.Min(1f, mains[c].relache + dt / 0.05f); }
                }
            return;
        }

        float v = Mathf.Abs(vitesse);
        if (v > 15f)
        {
            float sens = Mathf.Sign(vitesse);
            // Il tourne à fond et sait que le volant va filer : il prend de l'avance
            var car = connu.Conduite.Voiture;
            float butee = car.CurrentMaxSteerAngle * connu.Fiche.rapportDeDirection;
            if (car.SteerInput * sens > 0.5f && butee - angle * sens > 70f && Mathf.Abs(connu.Conduite.AngleRoues * connu.Fiche.rapportDeDirection - angle) > 25f)
                v = Mathf.Max(v, connu.Fiche.vitesseDuVolant * Mathf.Abs(car.SteerInput));
            float duree = Mathf.Lerp(dureeReprise.y, dureeReprise.x, Mathf.InverseLerp(120f, 420f, v));
            // Ce qu'il reste à chaque main avant de sortir de sa zone
            float Reste(int c) => sens > 0f ? Zone(c).y - mains[c].cadran : mains[c].cadran - Zone(c).x;
            int presse = Reste(0) < Reste(1) ? 0 : 1;
            // Elle ne peut pas attendre que l'autre fasse une reprise entière : elle part maintenant
            if (Reste(presse) < v * duree + 4f)
            {
                // Où sera l'autre main à la fin du geste, volant encore en train de prendre de l'élan compris
                float lance = v - vitesse * sens;
                float autre = mains[1 - presse].cadran + sens * Mathf.Max(0f, v * duree - lance * lance / (2f * connu.Fiche.elanDuVolant));
                float debut = sens > 0f ? Zone(presse).x : Zone(presse).y, marge = Mathf.Lerp(45f, 20f, Mathf.InverseLerp(120f, 420f, v));
                float but = debut + sens * marge;
                // Un point libre : pas sur l'autre main
                if (presse == 1) but = Mathf.Max(but, autre + ecartMinimal); else but = Mathf.Min(but, autre - ecartMinimal);
                but = Mathf.Clamp(but, Zone(presse).x, Zone(presse).y);
                if (Mathf.Abs(but - mains[presse].cadran) > 25f || Reste(presse) < 0f) Lancer(presse, but, duree);
            }
            malPlace = 0f;
            return;
        }

        // Volant immobile : une main mal placée revient tranquillement à 9 h 15, l'une après l'autre
        bool droit = Mathf.Abs(angle) < 40f;
        int pire = -1;
        float ecart = droit ? 14f : 40f;
        for (int c = 0; c < 2; c++)
        {
            float e = Mathf.Abs(mains[c].cadran - Repos(c) - (droit ? angle : 0f));
            if (e > ecart) { ecart = e; pire = c; }
        }
        malPlace = pire >= 0 ? malPlace + dt : 0f;
        if (malPlace > 0.45f) { Lancer(pire, Repos(pire) + (droit ? angle : 0f), 0.34f); malPlace = 0f; }
    }

    // La main qui tient seule arrive au bout de sa zone : elle ralentit le volant le temps que l'autre reprenne (les roues, elles, n'attendent pas)
    private void Retenir(Habitacle h, float vitesse)
    {
        for (int c = 0; c < 2; c++)
        {
            var autre = mains[1 - c];
            if (mains[c].etat != EtatMain.Tient || autre.etat != EtatMain.Reprend || Mathf.Abs(vitesse) < 15f) continue;
            float reste = vitesse > 0f ? Zone(c).y - mains[c].cadran : mains[c].cadran - Zone(c).x;
            h.VitessePossible = Mathf.Max(90f, (reste + 6f) / Mathf.Max(0.02f, (1f - autre.t) * autre.duree));
        }
    }

    private void Lancer(int c, float but, float duree)
    {
        var m = mains[c];
        (m.etat, m.t, m.duree, m.depart, m.arrivee) = (EtatMain.Reprend, 0f, duree, m.cadran, but);
        Reprises++;
    }

    // ------------------------------------------------------------------
    // Une seule main au volant
    // ------------------------------------------------------------------

    private static readonly object Cuisse = "cuisse";

    private void Tranquille(float dt, float angle, float vitesse)
    {
        var l = connu.Conduite;
        // Au clavier, on dose par petits coups : c'est la moyenne qui compte
        allure = Vector2.Lerp(allure, new Vector2(l.AccelerationLaterale, l.AccelerationAvant), 1f - Mathf.Exp(-dt / 0.4f));
        bool calme = Mathf.Abs(angle) < 14f && Mathf.Abs(vitesse) < 60f && allure.y is > -2.8f and < 3.6f && Mathf.Abs(allure.x) < 1.5f
                     && l.VitesseKmh is > 15f and < 95f && !l.FreinAMain && l.Frein < 0.05f && mains[0].prete == null && (mains[1].prete == null || mains[1].prete == Cuisse || mains[1].prete is ChangementVitesse); // changer de vitesse reste une conduite tranquille
        EstCalme = calme;
        tranquille = calme ? tranquille + dt : 0f;
        if (!UneSeuleMain && tranquille > tranquilleDepuis && mains[0].etat == EtatMain.Tient && mains[1].etat == EtatMain.Tient)
        {
            UneSeuleMain = true; // la gauche va d'abord à 11 h, puis la droite lâche
            malPlace = 0.3f;
        }
        else if (UneSeuleMain && calme && mains[1].prete == null && mains[0].etat == EtatMain.Tient && Mathf.Abs(mains[0].cadran - uneMain - angle) < 15f) Preter(1, Cuisse);
        else if (UneSeuleMain && !calme)
        {
            UneSeuleMain = false;
            Rendre(1, Cuisse);
        }
    }

    /// <summary>Il se met à l'aise tout de suite : une seule main sur le volant. Faux si la conduite ne s'y prête pas.</summary>
    public bool SeMettreALAise()
    {
        if (UneSeuleMain || !EstCalme || mains[0].etat != EtatMain.Tient || mains[1].etat != EtatMain.Tient) return false;
        UneSeuleMain = true;
        malPlace = 0.3f;
        return true;
    }

    /// <summary>La conduite devient sérieuse : les deux mains reviennent.</summary>
    public void DeuxMains()
    {
        tranquille = 0f;
        if (!UneSeuleMain) return;
        UneSeuleMain = false;
        Rendre(1, Cuisse);
    }

    // Une main rendue par un geste retourne au volant, à sa place de repos ou à côté si l'autre y est
    private void Rappeler(float angle)
    {
        for (int c = 0; c < 2; c++)
        {
            var m = mains[c];
            if (m.etat != EtatMain.Ailleurs || m.prete != null) continue;
            var autre = mains[1 - c];
            float but = Mathf.Clamp(Repos(c) + angle, Zone(c).x + 10f, Zone(c).y - 10f);
            if (autre.etat != EtatMain.Ailleurs) but = c == 1 ? Mathf.Max(but, autre.cadran + ecartMinimal) : Mathf.Min(but, autre.cadran - ecartMinimal);
            m.cadran = Mathf.Clamp(but, Zone(c).x, Zone(c).y);
            m.place = m.cadran - angle;
            m.etat = EtatMain.Tient;
        }
    }

    // ------------------------------------------------------------------
    // Placer
    // ------------------------------------------------------------------

    private void Placer(Habitacle h, float dt)
    {
        for (int c = 0; c < 2; c++)
        {
            var m = mains[c];
            if (m.etat == EtatMain.Ailleurs) { if (m.prete == Cuisse) SurLaCuisse(c); continue; }
            float ouvre = m.relache * 0.45f;
            m.loin = m.etat == EtatMain.Reprend ? Mathf.Sin(Mathf.Clamp01(m.t) * Mathf.PI) : Mathf.MoveTowards(m.loin, 0f, dt / 0.08f);
            if (m.etat == EtatMain.Reprend)
            {
                ouvre = Mathf.Max(ouvre, Mathf.Clamp01(Mathf.Min(m.t / 0.22f, (1f - m.t) / 0.28f)));
            }
            for (int i = 0; i < 16; i++) m.melange[i] = Mathf.Lerp(m.serres[i], Doigts.Ouverts[i] * 1.4f, ouvre);
            // Il bat la mesure : l'index, le majeur et l'annulaire se lèvent, le reste tient le volant
            if (leves[c] > 0f && m.etat == EtatMain.Tient) for (int i = 3; i < 12; i++) m.melange[i] = Mathf.Lerp(m.melange[i], Doigts.Ouverts[i], leves[c] * (i < 6 ? 0.55f : i < 9 ? 0.5f : 0.38f));
            var prise = SurLeVolant(c, m.cadran, m.melange, m.loin * ecartement);
            var main = corps.Mains[c];
            // Elle revient d'ailleurs : un vrai trajet, par-dessus le bord du volant. Sinon elle est collée au cercle.
            if (Equals(main.Cible, Cercle) && main.Posee) main.Placer(Cercle, prise);
            else main.Viser(Cercle, prise, 0.24f, new Vector3(c == 0 ? -0.3f : 0.3f, 0.4f, -0.85f), 0.05f);
            // Vitre baissée, une seule main : le coude sort par la fenêtre
            corps.Coudes[c] = c == 0 && UneSeuleMain && h.Valeur(PieceVehicule.VitreGauche) > 0.25f ? new Vector3(-1f, 0.05f, 0.05f) : Vector3.zero;
        }
    }

    /// <summary>Lève les doigts de chaque main sans lâcher le volant, de 0 à 1 (voir RythmeConducteur).</summary>
    public void LeverLesDoigts(float gauche, float droite) => (leves[0], leves[1]) = (gauche, droite);
    private readonly float[] leves = new float[2];

    private void SurLaCuisse(int c) => corps.Mains[c].Viser(Cuisse, corps.SurLaCuisse(c), 0.55f, new Vector3(c == 0 ? -0.2f : 0.2f, 0.3f, -0.9f), 0.05f);

    /// <summary>Doigts fermés sur le volant de cette voiture.</summary>
    public float[] Serres(int cote, Habitacle h)
    {
        if (mesure != h || mains[cote].serres == null) Serrer(h);
        return mains[cote].serres;
    }
    private Habitacle mesure;

    // Virage serré : l'épaule extérieure avance et le dos décolle du siège
    private void Epaules(float angle, float dt)
    {
        // Dès qu'il braque à fond, avant même que le volant ait tourné
        float braque = connu.Conduite.AngleRoues * connu.Fiche.rapportDeDirection;
        tirage = Mathf.MoveTowards(tirage, Mathf.Clamp((angle + (braque - angle) * 0.7f) / 300f, -1f, 1f), dt / 0.28f);
        float fort = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.2f, 1f, Mathf.Abs(tirage)));
        corps.BusteVolant = new Vector3(5f * fort, 7f * fort * Mathf.Sign(tirage), 3f * fort * Mathf.Sign(tirage));
        corps.Epaules = new Vector2(tirage > 0f ? 9f * fort : 0f, tirage < 0f ? 9f * fort : 0f);
    }

    // Les doigts se ferment sur la vraie épaisseur du volant, en biais dans la main
    private void Serrer(Habitacle h)
    {
        mesure = h;
        for (int c = 0; c < 2; c++)
        {
            var d = corps.Corps.Doigts[c];
            float cote = c == 0 ? 1f : -1f, a = biais * Mathf.Deg2Rad;
            mains[c].serres = d.Entourer(corps.Corps.Bras[c].bas, new Vector3(cote * (profondeurPaume + h.Fiche.rayonDuBoudin), 0f, d.LongueurPaume * creux),
                                         new Vector3(0f, Mathf.Cos(a), Mathf.Sin(a)), h.Fiche.rayonDuBoudin, Pouce);
        }
    }

    /// <summary>Place la main à cet endroit du cercle, dans le repère de la voiture. ecart : distance au cercle, vers le conducteur.</summary>
    public Prise SurLeVolant(int cote, float angle, float[] doigts, float ecart = 0f)
    {
        var h = corps.Voiture;
        h.PointDuVolant(angle, out var point, out var dehors, out var tangente, out var vers);
        Transform v = h.transform;
        Vector3 pouce = cote == 0 ? tangente : -tangente;
        float a = biais * Mathf.Deg2Rad;
        Vector3 versLesDoigts = -vers * Mathf.Cos(a) + pouce * Mathf.Sin(a);
        // La paume pousse surtout de l'extérieur, et un peu depuis le conducteur
        Vector3 paume = -dehors - vers * 0.35f;
        float avance = corps.Corps.Doigts[cote].LongueurPaume * creux;
        point += (vers * 0.85f + dehors * 0.55f) * ecart;
        return Prise.Sur(cote, v.InverseTransformPoint(point), v.InverseTransformDirection(paume), v.InverseTransformDirection(versLesDoigts),
                         profondeurPaume + h.Fiche.rayonDuBoudin, avance, doigts);
    }
}
