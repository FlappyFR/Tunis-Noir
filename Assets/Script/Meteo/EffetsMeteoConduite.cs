using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// La seule porte entre la météo et la conduite (docs/METEO.md, partie 4) : l'adhérence de chaque roue, la résistance de l'eau, la poussée du vent.
/// CarController multiplie son adhérence par celle d'ici, une seule fois, à partir de ses valeurs d'origine. Par temps sec tout vaut exactement 1, 0 et 0 : la conduite ne change pas.
/// </summary>
[DefaultExecutionOrder(-5)] // avant CarController
[RequireComponent(typeof(CarController))]
[DisallowMultipleComponent]
public class EffetsMeteoConduite : MonoBehaviour
{
    // ------------------------------------------------------------------
    // Les calculs, sans Unity
    // ------------------------------------------------------------------

    public const float Aquaplaning = 0.15f;
    /// <summary>La plus petite valeur du tableau, jamais un produit.</summary>
    public static float Adherence(float humidite, float sable, bool savon, float grele, float neige = 0f)
    {
        float a = 1f - 0.3f * Mathf.Clamp01(humidite);
        a = Mathf.Min(a, 1f - 0.25f * Mathf.Clamp01(sable));
        if (savon) a = Mathf.Min(a, 0.6f);
        a = Mathf.Min(a, 1f - 0.5f * Mathf.Clamp01(grele));
        return Mathf.Min(a, neige <= 0f ? 1f : neige);
    }
    /// <summary>De 0 à 1 : le pneu flotte. Profondeur en mm.</summary>
    public static float Flottement(float profondeur, float kmh)
    {
        if (profondeur < 3f) return 0f;
        float seuil = Mathf.Clamp(95f - 5f * (profondeur - 3f), 55f, 95f);
        return EtatMeteo.Passage(seuil, seuil + 15f, kmh);
    }
    public static float AvecFlottement(float adherence, float flottement) => adherence + (Mathf.Min(adherence, Aquaplaning) - adherence) * flottement;
    /// <summary>Poussée de côté, en m/s². angle : entre la route et le vent.</summary>
    public static float Poussee(float vent, float kmh, float angle) => vent < 50f ? 0f : 0.4f * (vent / 70f) * (vent / 70f) * EtatMeteo.Passage(60f, 120f, kmh) * Mathf.Sin(angle * Mathf.Deg2Rad);
    /// <summary>Ralentissement donné par l'eau, en m/s², pour toute la voiture.</summary>
    public static float Resistance(float profondeur, float kmh) => profondeur <= 1f ? 0f : 5.2f * Mathf.Pow((Mathf.Min(profondeur, 15f) - 1f) / 14f, 1.3f) * (kmh / 80f) * (kmh / 80f);

    // ------------------------------------------------------------------
    // Ce que font les conducteurs du quartier
    // ------------------------------------------------------------------

    /// <summary>Vitesse des conducteurs par rapport à d'habitude : 0,85 sous la pluie, 0,65 sous l'orage, 0,5 dans le sable.</summary>
    public static float Allure(in EtatMeteo e)
    {
        float a = e.pluie <= 10f ? Mathf.Lerp(1f, 0.85f, e.pluie / 10f) : Mathf.Lerp(0.85f, 0.65f, (e.pluie - 10f) / 30f);
        return Mathf.Min(a, Mathf.Lerp(1f, 0.5f, e.poussiere / 0.9f), Mathf.Lerp(1f, 0.6f, e.neige));
    }
    private static int imageAllure = -1; private static float allure = 1f;
    public static float AllureDesGens { get { if (!Meteo.Actif) return 1f; if (imageAllure != Time.frameCount) (imageAllure, allure) = (Time.frameCount, Allure(Meteo.Etat)); return allure; } }
    /// <summary>Les distances s'allongent de moitié quand la route est mauvaise.</summary>
    public static float EcartDesGens => AllureDesGens < 0.98f ? 1.5f : 1f;

    // Un accrochage au plus par temps spectaculaire et par quartier : ensuite, tout le monde fait attention
    private static readonly Dictionary<string, int> accrochages = new Dictionary<string, int>();
    public static bool Imprudents(Vector3 p) => !accrochages.TryGetValue(Quartier.De(p), out int j) || j != HeureJeu.Jour;
    public static void Accrochage(Vector3 p) => accrochages[Quartier.De(p)] = HeureJeu.Jour;
    /// <summary>La voiture du joueur a trempé quelqu'un : qui, et son quartier.</summary>
    public static event System.Action<CorpsPNJ> Eclabousse;
    internal static void Annoncer(CorpsPNJ p) => Eclabousse?.Invoke(p);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() { accrochages.Clear(); imageAllure = -1; Eclabousse = null; }

    // ------------------------------------------------------------------
    // Une voiture
    // ------------------------------------------------------------------

    private CarController c;
    private Rigidbody corps;
    private TrafficCar circulation;
    private float[] adherences = new float[0], profondeurs = new float[0], flottements = new float[0], mouilles = new float[0];
    private bool touche;
    private float prochainVent, abriVent = 1f, abriVoulu = 1f;

    public float AdherenceDe(int i) => i < adherences.Length ? adherences[i] : 1f;
    /// <summary>Eau sous cette roue, en mm.</summary>
    public float ProfondeurDe(int i) => i < profondeurs.Length ? profondeurs[i] : 0f;
    public float FlottementDe(int i) => i < flottements.Length ? flottements[i] : 0f;
    /// <summary>Humidité du sol sous cette roue, de 0 à 1.</summary>
    public float MouilleDe(int i) => i < mouilles.Length ? mouilles[i] : 0f;
    /// <summary>Part des roues qui flottent, de 0 à 1.</summary>
    public float Flotte { get; private set; }
    /// <summary>Poussée du vent en ce moment, en m/s², vers la droite de la voiture.</summary>
    public float PousseeVent { get; private set; }
    /// <summary>Quelque chose change la conduite en ce moment.</summary>
    public bool Agit => touche;

    private void Awake() { c = GetComponent<CarController>(); corps = GetComponent<Rigidbody>(); TryGetComponent(out circulation); }
    private void OnDisable() => Neutre();

    private void Neutre()
    {
        if (!touche) return;
        for (int i = 0; i < adherences.Length; i++) { adherences[i] = 1f; profondeurs[i] = flottements[i] = mouilles[i] = 0f; c.SetWheelAdherence(i, 1f); }
        Flotte = PousseeVent = 0f;
        touche = false;
    }

    private void FixedUpdate()
    {
        int n = c.WheelCount;
        if (adherences.Length != n) { adherences = new float[n]; profondeurs = new float[n]; flottements = new float[n]; mouilles = new float[n]; for (int i = 0; i < n; i++) adherences[i] = 1f; }
        bool sol = Meteo.Actif && (SolMouille.Humidite > 0f || SolMouille.Sable > 0f || SolMouille.Grele > 0f || CarteFlaques.Eau || NuitDeNeige.Adherence < 1f), vent = Meteo.Actif && Meteo.Etat.vent >= 50f;
        if (!sol && !vent) { Neutre(); return; }
        touche = true;
        float kmh = corps.linearVelocity.magnitude * 3.6f, dt = Time.fixedDeltaTime;
        Flotte = 0f;
        for (int i = 0; i < n; i++)
        {
            var w = c.GetWheelCollider(i);
            float but = 1f; profondeurs[i] = flottements[i] = mouilles[i] = 0f;
            if (sol && w != null && w.GetGroundHit(out var h))
            {
                bool abri = CarteAbri.Abrite(h.point + Vector3.up * 0.3f);
                mouilles[i] = abri ? 0f : SolMouille.Humidite;
                profondeurs[i] = abri ? 0f : CarteFlaques.Profondeur(h.point);
                flottements[i] = Flottement(profondeurs[i], kmh);
                but = AvecFlottement(abri ? 1f : Adherence(Mathf.Max(mouilles[i], Mathf.Clamp01(profondeurs[i])), SolMouille.Sable, SolMouille.Savonneux, SolMouille.Grele, NuitDeNeige.Adherence), flottements[i]);
                Flotte += flottements[i] / n;
                float r = Resistance(profondeurs[i], kmh);
                // Au contact de la roue : deux roues dans l'eau, et la voiture tire de ce côté
                if (r > 0f) corps.AddForceAtPosition(-Vector3.ProjectOnPlane(corps.linearVelocity, h.normal).normalized * (r * corps.mass / n), h.point + Vector3.up * 0.15f);
            }
            // En un dixième de seconde : le pneu retrouve la route avec une petite secousse, sans à-coup de calcul
            adherences[i] = Mathf.MoveTowards(adherences[i], but, 9f * dt);
            c.SetWheelAdherence(i, adherences[i]);
        }
        Vent(vent, kmh, dt);
    }

    private void Vent(bool souffle, float kmh, float dt)
    {
        if (!souffle || kmh < 55f) { PousseeVent = 0f; return; }
        var e = Meteo.Etat;
        Vector3 vers = e.VersOu;
        // Un immeuble coupe le vent ; il revient d'un coup au bout de la rue
        if (Time.time >= prochainVent) { prochainVent = Time.time + 0.15f; abriVoulu = Physics.Raycast(transform.position + Vector3.up * 1.4f, -vers, 16f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? 0f : 1f; }
        abriVent = Mathf.MoveTowards(abriVent, abriVoulu, dt / 0.35f);
        PousseeVent = Poussee(e.vent, kmh, Vector3.SignedAngle(transform.forward, vers, Vector3.up)) * abriVent * SonMeteo.VentDuMoment;
        corps.AddForce(Vector3.ProjectOnPlane(transform.right, Vector3.up).normalized * PousseeVent, ForceMode.Acceleration);
    }

    private void OnCollisionEnter(Collision x)
    {
        if (circulation == null && !TryGetComponent(out circulation) || !circulation.enabled || AllureDesGens > 0.9f || x.rigidbody == null || !x.rigidbody.TryGetComponent<CarController>(out _)) return;
        if (x.relativeVelocity.magnitude > 2f) Accrochage(transform.position);
    }
}
