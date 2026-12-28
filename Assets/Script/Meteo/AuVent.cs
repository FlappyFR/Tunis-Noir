using UnityEngine;

/// <summary>
/// Ce qui est accroché et que le vent secoue (docs/METEO.md, partie 2) : une enseigne qui se balance et grince, un palmier qui plie, un volet qui claque. L'axe bleu regarde la rue.
/// Le linge, les auvents, les papiers et les sacs sont dans ReagitAuSillage. Rien au-dessous de 25 km/h, ni à plus de 60 m.
/// </summary>
[DisallowMultipleComponent]
public class AuVent : MonoBehaviour
{
    public enum Genre { Enseigne, Palmier, Volet }
    public Genre genre;
    [Tooltip("Palmier : la touffe, qui bat plus vite que le tronc.")] public Transform touffe;

    /// <summary>De combien il s'écarte de sa place, en degrés.</summary>
    public float Ecart { get; private set; }
    /// <summary>Volets claqués, enseignes qui ont grincé (essais).</summary>
    public int Bruits { get; private set; }

    private Quaternion repos, reposTouffe;
    private float vitesse, graine, prochainRegard, expose = 1f, prochainBruit;

    private void Awake() { repos = transform.localRotation; if (touffe != null) reposTouffe = touffe.localRotation; graine = Mathf.Repeat(transform.position.x * 7.3f + transform.position.z * 3.1f, 50f); }

    private void Update()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.04f), force = VentMeteo.Force;
        if (dt <= 0f || force < 25f && Mathf.Abs(Ecart) < 0.05f && Mathf.Abs(vitesse) < 0.5f) { if (Ecart != 0f) { Ecart = vitesse = 0f; Poser(); } return; }
        if (!OeilDuJoueur.Pres(transform.position, 60f)) return;
        if (Time.time >= prochainRegard) { prochainRegard = Time.time + 1.5f + graine * 0.02f; expose = VentMeteo.Coupe(transform.position + transform.forward * 0.5f) ? 0.45f : 1f; }
        // Chacun reçoit la rafale à son heure
        float v = force < 25f ? 0f : force * expose / 70f * (0.55f + 0.9f * Mathf.PerlinNoise(Time.time * 0.9f, graine));
        float cote = Vector3.Dot(Meteo.Etat.VersOu, transform.forward);
        float raideur = genre switch { Genre.Enseigne => 4.2f, Genre.Palmier => 1.9f, _ => 2.6f }, amorti = genre switch { Genre.Enseigne => 0.10f, Genre.Palmier => 0.22f, _ => 0.16f };
        float but = genre switch { Genre.Enseigne => 26f * cote * v * v, Genre.Palmier => 9f * v * v, _ => 55f * v * (0.5f + 0.5f * Mathf.Sin(Time.time * 0.7f + graine)) };
        vitesse += (raideur * raideur * (but - Ecart) - 2f * amorti * raideur * vitesse) * dt;
        float avant = Ecart;
        Ecart += vitesse * dt;
        if (genre == Genre.Volet && Ecart <= 0f)
        {
            // Il revient taper contre le mur
            if (vitesse < -14f) Sonner(SonsDeMeteo.ParDefaut.volet, Mathf.Clamp01(-vitesse / 90f), 40f, 0.25f);
            Ecart = 0f; vitesse = -vitesse * 0.25f;
        }
        else if (genre == Genre.Enseigne)
        {
            Ecart = Mathf.Clamp(Ecart, -38f, 38f);
            if (avant * Ecart < 0f && Mathf.Abs(vitesse) > 25f) Sonner(SonsDeMeteo.ParDefaut.grincement, Mathf.Clamp01(Mathf.Abs(vitesse) / 160f) * 0.6f, 22f, 2.5f);
        }
        Ecart = Mathf.Min(Ecart, 95f);
        Poser();
    }

    private void Sonner(SonVarie son, float force, float portee, float attente)
    {
        if (Time.time < prochainBruit) return;
        prochainBruit = Time.time + attente;
        Bruits++;
        if (force > 0.05f) SonsDuJeu.Jouer(son, transform.position, 2f, portee, force * SonMeteo.Reglage, transform, 1f, RangSon.Vent);
    }

    private void Poser()
    {
        switch (genre)
        {
            case Genre.Enseigne: transform.localRotation = repos * Quaternion.Euler(-Ecart, 0f, 0f); break; // pendue par le haut
            case Genre.Volet: transform.localRotation = repos * Quaternion.Euler(0f, Ecart, 0f); break;
            default:
                Vector3 axe = transform.parent != null ? transform.parent.InverseTransformDirection(Vector3.Cross(Vector3.up, Meteo.Etat.VersOu)) : Vector3.Cross(Vector3.up, Meteo.Etat.VersOu);
                transform.localRotation = Quaternion.AngleAxis(Ecart, axe) * repos;
                if (touffe != null) touffe.localRotation = reposTouffe * Quaternion.Euler(Ecart * 0.9f + Mathf.Sin(Time.time * 7f + graine) * Ecart * 0.25f, Mathf.Sin(Time.time * 4.3f + graine) * Ecart * 0.5f, 0f);
                break;
        }
    }
}
