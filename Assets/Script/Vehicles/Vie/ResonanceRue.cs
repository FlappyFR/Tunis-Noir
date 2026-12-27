using UnityEngine;

/// <summary>
/// À quel point l'endroit renvoie le son : rien sur une avenue, un peu entre deux façades, beaucoup sous un tunnel. Mesuré une fois pour tout le monde, autour
/// de la voiture du joueur ou de sa caméra, et donné au mixeur : moteurs, pneus et klaxons résonnent ensemble.
/// </summary>
[AddComponentMenu("")] // créé tout seul
public class ResonanceRue : MonoBehaviour
{
    public static bool Actif { get; set; } = true;
    /// <summary>De 0 à 0,35.</summary>
    public static float Valeur { get; private set; }
    /// <summary>Ce que les rayons viennent de mesurer, avant l'adoucissement (tests).</summary>
    public static float Mesure { get; private set; }
    /// <summary>Un toit au-dessus.</summary>
    public static bool Couvert { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Remettre() { Actif = true; Valeur = Mesure = 0f; Couvert = false; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Creer() => DontDestroyOnLoad(new GameObject("Résonance de la rue").AddComponent<ResonanceRue>().gameObject);

    private static readonly RaycastHit[] touches = new RaycastHit[16];
    private float prochaine, duree;

    private void Update()
    {
        var r = ReglagesVieVoiture.ParDefaut;
        if (Time.time >= prochaine) { prochaine = Time.time + 0.1f; Mesure = Mesurer(r); }
        float but = Actif ? Mesure : 0f;
        Valeur = Mathf.MoveTowards(Valeur, but, r.resonances.z / Mathf.Max(0.05f, r.passageDeResonance) * Time.deltaTime);
        // Un tunnel tient le son plus longtemps qu'une rue
        duree = Mathf.MoveTowards(duree, Couvert ? 1.7f : 0.55f, 4f * Time.deltaTime);
        var m = Mixage.Mixeur;
        if (m == null) return;
        m.SetFloat("Resonance", Valeur < 0.004f ? -10000f : 2000f * Mathf.Log10(Valeur));
        m.SetFloat("Duree", Mathf.Max(0.5f, duree));
    }

    private static float Mesurer(ReglagesVieVoiture r)
    {
        var oeil = OeilDuJoueur.Camera;
        if (oeil == null) return 0f;
        Transform t = oeil.transform;
        if (oeil.TryGetComponent<CarCamera>(out var c) && c.isActiveAndEnabled && c.Car != null) t = c.Car.transform;
        return Mesurer(t.position + Vector3.up * (t == oeil.transform ? 0f : 1.3f), Vector3.ProjectOnPlane(t.forward, Vector3.up).normalized, r);
    }

    /// <summary>Résonance à cet endroit, pour quelqu'un tourné dans cette direction.</summary>
    public static float Mesurer(Vector3 ici, Vector3 avant, ReglagesVieVoiture r)
    {
        if (avant.sqrMagnitude < 0.5f) avant = Vector3.forward;
        float L = r.rayonDeResonance;
        float Cote(float signe)
        {
            // Deux rayons par côté, un peu vers l'avant et un peu vers l'arrière : une porte ouverte ne suffit pas à changer la rue
            float a = Mur(ici, Quaternion.AngleAxis(signe * 65f, Vector3.up) * avant, L), b = Mur(ici, Quaternion.AngleAxis(signe * 115f, Vector3.up) * avant, L);
            return (a + b) * 0.5f * Mathf.Sin(65f * Mathf.Deg2Rad); // L partout : aucun mur
        }
        float gauche = Cote(-1f), droite = Cote(1f), ouvert = L * Mathf.Sin(65f * Mathf.Deg2Rad) * 0.98f;
        Couvert = Mur(ici, Vector3.up, L) < L * 0.99f;
        bool murG = gauche < ouvert, murD = droite < ouvert;
        if (Couvert && (murG || murD)) return r.resonances.z;
        if (Couvert) return r.resonances.y; // un pont, un auvent
        if (!murG || !murD) return 0f;
        return Mathf.Lerp(r.resonances.y, r.resonances.x, Mathf.InverseLerp(r.largeurs.x, r.largeurs.y, gauche + droite));
    }

    private static float Mur(Vector3 ici, Vector3 vers, float longueur)
    {
        float d = longueur;
        int n = Physics.RaycastNonAlloc(ici, vers, touches, longueur, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var c = touches[i].collider;
            // Voitures et passants ne renvoient rien
            if (touches[i].rigidbody != null || c is CharacterController || c.GetComponentInParent<CarController>() != null || c.GetComponentInParent<PedestrianAI>() != null) continue;
            d = Mathf.Min(d, touches[i].distance);
        }
        return d;
    }
}
