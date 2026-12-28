using UnityEngine;

/// <summary>
/// Ce qui pend dans l'habitacle : le pendentif du rétroviseur et les clés sur le contact. Des pendules simples,
/// poussés par les mêmes accélérations que le corps du conducteur.
/// </summary>
[DefaultExecutionOrder(11)] // après Habitacle
[RequireComponent(typeof(Habitacle))]
[DisallowMultipleComponent]
public class ObjetsSuspendus : MonoBehaviour
{
    [Tooltip("Au-delà de cette distance de la voiture, le joueur n'y voit rien : rien ne bouge.")] [SerializeField] private float distance = 14f;

    private class Pendule
    {
        public PieceVehicule piece;
        public float longueur, frottement, angleMaximum;
        public Vector3 direction = Vector3.down, vitesse;
    }

    private readonly Pendule[] pendules =
    {
        new Pendule { piece = PieceVehicule.Pendentif, longueur = 0.11f, frottement = 1.7f, angleMaximum = 65f },
        new Pendule { piece = PieceVehicule.PorteClefs, longueur = 0.05f, frottement = 2.2f, angleMaximum = 30f },
    };
    private Habitacle habitacle;
    private ReponseCaisse caisse;
    private Transform joueur;
    private float cherche;

    /// <summary>La poussée ressentie dans l'habitacle, pesanteur comprise, dans le repère de la voiture (m/s²).</summary>
    public Vector3 Poussee { get; private set; } = Vector3.down * 9.81f;
    /// <summary>Angles du pendentif avec la verticale de la voiture : vers la droite, vers l'avant (degrés).</summary>
    public Vector2 Pendentif => Angles(pendules[0]);
    public Vector2 Clefs => Angles(pendules[1]);

    private void Awake()
    {
        habitacle = GetComponent<Habitacle>();
        caisse = ReponseCaisse.De(habitacle);
    }

    private static Vector2 Angles(Pendule p) => new Vector2(Mathf.Asin(Mathf.Clamp(p.direction.x, -1f, 1f)), Mathf.Asin(Mathf.Clamp(p.direction.z, -1f, 1f))) * Mathf.Rad2Deg;

    private void Update()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        if (dt <= 0f) return;
        if (joueur == null && Time.unscaledTime > cherche)
        {
            cherche = Time.unscaledTime + 1f;
            var m = FindAnyObjectByType<ThirdPersonController>(FindObjectsInactive.Include); // les passants ont aussi un MoteurDeplacement
            if (m != null) joueur = m.transform;
        }
        if (joueur == null || (joueur.position - transform.position).sqrMagnitude > distance * distance) return;

        // La pesanteur et l'accélération de la voiture, vues de l'intérieur
        var c = habitacle.Conduite;
        Vector3 force = transform.InverseTransformDirection(Physics.gravity) - c.Acceleration;
        // Le balancement de la caisse et le moteur qui tremble les remuent aussi
        force += new Vector3(-caisse.Vitesse.z * 0.25f, 0f, caisse.Vitesse.y * 0.25f);
        if (c.MoteurAllume) force += new Vector3(Mathf.PerlinNoise(Time.time * 13f, 0f) - 0.5f, 0f, Mathf.PerlinNoise(0f, Time.time * 11f) - 0.5f) * 0.15f;
        Poussee = force;
        int pas = Mathf.CeilToInt(dt / 0.008f);
        float h = dt / pas;
        foreach (var p in pendules)
        {
            if (!habitacle.A(p.piece)) continue;
            for (int i = 0; i < pas; i++)
            {
                Vector3 a = Vector3.ProjectOnPlane(force, p.direction) / p.longueur - p.frottement * p.vitesse;
                p.vitesse = Vector3.ProjectOnPlane(p.vitesse + a * h, p.direction);
                p.direction = (p.direction + p.vitesse * h).normalized;
                if (Vector3.Angle(Vector3.down, p.direction) <= p.angleMaximum) continue;
                // Il touche le pare-brise ou la colonne : il rebondit mollement
                p.direction = Vector3.RotateTowards(Vector3.down, p.direction, p.angleMaximum * Mathf.Deg2Rad, 0f);
                p.vitesse *= -0.25f;
            }
            Vector2 t = Angles(p);
            habitacle.Tourner(p.piece, -t.y, t.x); // autour de x : vers l'avant ; autour de z : vers la droite
        }
    }
}
