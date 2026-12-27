using UnityEngine;

/// <summary>
/// L'air que déplace un véhicule : force et zone du sillage, voile de poussière derrière les roues. Prévient les objets légers, le linge, les pigeons et les passants.
/// Rien au-delà de 40 m de la caméra. Lit la conduite, ne la change jamais : rien de ce qui bouge ici n'a de corps physique.
/// </summary>
[DefaultExecutionOrder(19)]
[RequireComponent(typeof(LectureConduite))]
[DisallowMultipleComponent]
public class SillageVehicule : MonoBehaviour
{
    public static bool Actif { get; set; } = true;
    public static bool Poussiere { get; set; } = true;
    public static bool Passants { get; set; } = true;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Remettre() => Actif = Poussiere = Passants = true;

    [Tooltip("Voiture 1, camion 1,8, scooter 0,4. 0 = d'après le poids.")] [SerializeField] private float taille = 0f;

    private LectureConduite c;
    private Vector3 demi = new Vector3(0.9f, 0f, 2.2f), avant;
    private float chemin;
    private bool mesure;

    /// <summary>force = (vitesse / 80)² × taille.</summary>
    public float Force { get; private set; }
    public float Kmh { get; private set; }
    public Vector3 Vitesse => c.Corps.linearVelocity;
    public static float ForceA(float kmh, float taille) => kmh / 80f * (kmh / 80f) * taille;

    private void Awake() => c = GetComponent<LectureConduite>();

    private void Mesurer()
    {
        mesure = true;
        if (taille <= 0f) taille = c.Corps.mass > 3000f ? 1.8f : c.Corps.mass < 350f ? 0.4f : 1f;
        float x = 0.6f, z = 1.2f;
        for (int i = 0; i < c.Voiture.WheelCount; i++)
        {
            var w = c.Voiture.GetWheelCollider(i);
            if (w == null) continue;
            Vector3 p = transform.InverseTransformPoint(w.transform.position);
            (x, z) = (Mathf.Max(x, Mathf.Abs(p.x)), Mathf.Max(z, Mathf.Abs(p.z)));
        }
        demi = new Vector3(x + 0.13f, 0f, z + 0.85f);
        avant = transform.position;
    }

    /// <summary>Distance vue de dessus jusqu'à la carrosserie ; cote : de quel côté (-1, 1) ; derriere : mètres derrière le pare-chocs.</summary>
    public float Distance(Vector3 p, out float cote, out float derriere)
    {
        Vector3 l = transform.InverseTransformPoint(p);
        cote = l.x < 0f ? -1f : 1f;
        derriere = -demi.z - l.z;
        float dx = Mathf.Max(0f, Mathf.Abs(l.x) - demi.x), dz = Mathf.Max(0f, Mathf.Abs(l.z) - demi.z);
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    /// <summary>Force du sillage en ce point, et la vitesse de l'air qu'on y sent. 0 hors de la zone.</summary>
    public float Souffle(Vector3 p, out Vector3 air)
    {
        var r = ReglagesVitesse.ParDefaut;
        air = Vector3.zero;
        float haut = p.y - transform.position.y;
        if (haut < -1f || haut > 3.6f) return 0f;
        float d = Distance(p, out float cote, out float derriere);
        // Un peu plus longue derrière
        float zone = r.zoneDuSillage + (derriere > 0f ? r.traineeDuSillage : 0f);
        if (d >= zone) return 0f;
        float pres = 1f - d / zone, f = Force * pres;
        // Écarté devant, aspiré derrière la voiture
        Vector3 vers = transform.right * (cote * (derriere > 0f ? -0.5f : 1f));
        air = Vitesse * (0.42f * pres) + vers * (2.2f * Mathf.Min(1.6f, f)) + Vector3.up * (2.6f * Mathf.Min(1.5f, f));
        return f;
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f || c.NombreDeRoues == 0) return;
        if (!mesure) Mesurer();
        var r = ReglagesVitesse.ParDefaut;
        Vector3 ici = transform.position;
        float pas = (ici - avant).magnitude;
        avant = ici;
        Kmh = Vitesse.magnitude * 3.6f;
        Force = ForceA(Kmh, taille);
        if (!Actif || Kmh < 5f || !OeilDuJoueur.Pres(ici, r.porteeDuSillage + 15f)) { chemin = 0f; return; }
        ReagitAuSillage.Prevenir(this, r);
        if (Passants && Kmh > r.vitesseDesPassants)
            foreach (var p in CorpsPNJ.Tous)
                if (p != null && OeilDuJoueur.Pres(p.transform.position, r.porteeDuSillage) && Mathf.Abs(p.transform.position.y - ici.y) < 2f && Distance(p.transform.position, out _, out _) < r.distanceDesPassants) PassantFrole.De(p).Froler(this);

        // Un voile bas, derrière les roues : une bouffée tous les tant de mètres
        if (!Poussiere || Kmh < r.vitesseDeLaPoussiere || pas > 5f) return;
        chemin += pas;
        while (chemin > r.pasDeLaPoussiere)
        {
            chemin -= r.pasDeLaPoussiere;
            int i = Random.Range(0, c.NombreDeRoues);
            var e = c.Roue(i);
            if (e.auSol) VehicleFx.RoadDust(e.point - Vitesse * Random.Range(0f, dt), Vitesse, Mathf.InverseLerp(r.vitesseDeLaPoussiere - 10f, 110f, Kmh) * r.forceDeLaPoussiere, r.dureeDeLaPoussiere);
        }
    }
}
