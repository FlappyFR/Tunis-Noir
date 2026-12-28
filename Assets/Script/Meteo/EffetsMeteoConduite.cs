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

    // --- Dans une rue inondée (partie 5) : profondeurs en mètres ---
    public const float GrandesGerbes = 0.10f, Hesite = 0.25f, Noie = 0.40f, VitesseDansLEau = 15f;
    /// <summary>Ralentissement dans l'eau d'une inondation, en m/s². puissance : ce que le moteur peut donner à cette vitesse. Au-delà de 25 cm, 15 km/h au maximum.</summary>
    public static float ResistanceCrue(float metres, float kmh, float puissance)
    {
        if (metres <= 0.001f) return 0f;
        float bas = Resistance(metres * 1000f, kmh);
        if (metres <= GrandesGerbes) return bas;
        // À 25 cm, elle ne dépasse plus 25 km/h ; au-delà, 15
        float limite = metres <= Hesite ? Mathf.Lerp(60f, 25f, (metres - GrandesGerbes) / (Hesite - GrandesGerbes)) : Mathf.Lerp(25f, VitesseDansLEau, (metres - Hesite) / 0.04f);
        return Mathf.Max(bas, Mathf.Min(9f, puissance * Mathf.Pow(kmh / limite, 4f)));
    }
    /// <summary>Le moteur se noie : plus de 40 cm pendant 5 s. Il redémarre 60 s après être sorti de l'eau.</summary>
    public const float AvantDeCaler = 5f, AvantDeRedemarrer = 60f;

    // ------------------------------------------------------------------
    // Ce que font les conducteurs du quartier
    // ------------------------------------------------------------------

    /// <summary>Vitesse des conducteurs par rapport à d'habitude : 0,85 sous la pluie, 0,65 sous l'orage, 0,5 dans le sable.</summary>
    public static float Allure(in EtatMeteo e)
    {
        float a = e.pluie <= 10f ? Mathf.Lerp(1f, 0.85f, e.pluie / 10f) : Mathf.Lerp(0.85f, 0.65f, (e.pluie - 10f) / 30f);
        return Mathf.Min(a, Mathf.Lerp(1f, 0.5f, e.poussiere / 0.9f), Mathf.Lerp(1f, 0.4f, e.neige));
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

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() { accrochages.Clear(); imageAllure = -1; Eclabousse = null; Vagues = null; jourDesCris = -1; }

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
    /// <summary>Eau d'une inondation autour des roues, en mètres (moyenne).</summary>
    public float EauAuxRoues { get; private set; }
    /// <summary>Secondes avant de pouvoir redémarrer, une fois sortie de l'eau. Zéro : le moteur n'a rien.</summary>
    public float Redemarrage { get; private set; }
    private float noye, prochaineVague;
    private ZoneInondable zone;
    /// <summary>Quelque chose change la conduite en ce moment.</summary>
    public bool Agit => touche;

    private void Awake() { c = GetComponent<CarController>(); corps = GetComponent<Rigidbody>(); TryGetComponent(out circulation); }
    private void OnDisable() => Neutre();

    private void Neutre()
    {
        if (!touche) return;
        for (int i = 0; i < adherences.Length; i++) { adherences[i] = 1f; profondeurs[i] = flottements[i] = mouilles[i] = 0f; c.SetWheelAdherence(i, 1f); }
        Flotte = PousseeVent = EauAuxRoues = noye = 0f;
        touche = false;
    }

    // Deux traits dans la neige, tous les 50 cm
    private readonly Vector3[] marques = new Vector3[8];
    private void Marquer(int i, Vector3 p)
    {
        if (i >= marques.Length) return;
        Vector3 d = p - marques[i];
        if (d.sqrMagnitude < 0.25f) return;
        if (d.sqrMagnitude < 4f) EmpreintesNeige.Rouler(p, d);
        marques[i] = p;
    }

    private void FixedUpdate()
    {
        int n = c.WheelCount;
        if (adherences.Length != n) { adherences = new float[n]; profondeurs = new float[n]; flottements = new float[n]; mouilles = new float[n]; for (int i = 0; i < n; i++) adherences[i] = 1f; }
        bool sol = Meteo.Actif && (SolMouille.Humidite > 0f || SolMouille.Sable > 0f || SolMouille.Grele > 0f || CarteFlaques.Eau || Inondation.Active || NuitDeNeige.Adherence < 1f), vent = Meteo.Actif && Meteo.Etat.vent >= 50f;
        if (c.EngineStalled) Secher(Time.fixedDeltaTime);
        if (!sol && !vent) { Neutre(); return; }
        touche = true;
        float kmh = corps.linearVelocity.magnitude * 3.6f, dt = Time.fixedDeltaTime;
        Flotte = 0f;
        float crues = 0f, puissance = Inondation.Active ? c.MaxAccelerationAt(corps.linearVelocity.magnitude) : 0f; ZoneInondable ou = null;
        for (int i = 0; i < n; i++)
        {
            var w = c.GetWheelCollider(i);
            float but = 1f; profondeurs[i] = flottements[i] = mouilles[i] = 0f;
            if (sol && w != null && w.GetGroundHit(out var h))
            {
                bool abri = CarteAbri.Abrite(h.point + Vector3.up * 0.3f);
                mouilles[i] = abri ? 0f : SolMouille.Humidite;
                profondeurs[i] = abri ? 0f : CarteFlaques.Profondeur(h.point);
                float crue = 0f;
                if (Inondation.Active && (crue = ZoneInondable.A(h.point, out var z)) > 0f) { crues += crue / n; ou = z; mouilles[i] = 1f; profondeurs[i] = Mathf.Max(profondeurs[i], crue * 1000f); }
                flottements[i] = Flottement(profondeurs[i], kmh);
                but = AvecFlottement(abri ? 1f : Adherence(Mathf.Max(mouilles[i], Mathf.Clamp01(profondeurs[i])), SolMouille.Sable, SolMouille.Savonneux, SolMouille.Grele, NuitDeNeige.Adherence), flottements[i]);
                Flotte += flottements[i] / n;
                if (NuitDeNeige.Adherence < 0.8f && !abri) Marquer(i, h.point);
                float r = crue > 0f ? ResistanceCrue(crue, kmh, puissance) : Resistance(profondeurs[i], kmh);
                // Au contact de la roue : deux roues dans l'eau, et la voiture tire de ce côté
                if (r > 0f) corps.AddForceAtPosition(-Vector3.ProjectOnPlane(corps.linearVelocity, h.normal).normalized * (r * corps.mass / n), h.point + Vector3.up * 0.15f);
            }
            // En un dixième de seconde : le pneu retrouve la route avec une petite secousse, sans à-coup de calcul
            adherences[i] = Mathf.MoveTowards(adherences[i], but, 9f * dt);
            c.SetWheelAdherence(i, adherences[i]);
        }
        DansLEau(crues, ou, kmh, dt);
        Vent(vent, kmh, dt);
    }

    private void DansLEau(float crue, ZoneInondable ou, float kmh, float dt)
    {
        // Ressortie sans caler : ceux qui attendaient osent
        if (zone != null && ou == null && !c.EngineStalled) zone.DernierPassage = Time.time;
        zone = ou; EauAuxRoues = crue;
        if (crue <= 0f) { noye = 0f; return; }
        // Le moteur hésite, puis se noie
        noye = crue > Noie ? noye + dt : 0f;
        if (noye > AvantDeCaler && !c.EngineStalled) { c.EngineStalled = true; Redemarrage = AvantDeRedemarrer; if (!TryGetComponent<VoitureCalee>(out _)) gameObject.AddComponent<VoitureCalee>(); }
        if (kmh < 4f || Time.time < prochaineVague) return;
        prochaineVague = Time.time + 0.3f;
        float force = Mathf.Clamp01(crue / 0.25f) * Mathf.InverseLerp(4f, 40f, kmh);
        ZoneInondable.Onde(transform.position + transform.forward * 1.8f, 0.25f + 0.75f * force);
        // Des vagues contre les vitrines : les riverains hurlent, une fois par jour
        if (crue > GrandesGerbes && kmh > 18f && c.HasDriver) Riverains();
    }

    private static int jourDesCris = -1;
    /// <summary>Quelqu'un crie après cette voiture qui fait des vagues.</summary>
    public static event System.Action<CorpsPNJ> Vagues;
    private void Riverains()
    {
        foreach (var p in CorpsPNJ.Tous)
        {
            if (p == null || !p.Debout || (p.transform.position - transform.position).sqrMagnitude > 14f * 14f) continue;
            p.Regard.Attirer(2, transform.position + Vector3.up, 1.5f);
            if (jourDesCris == HeureJeu.Jour) continue;
            jourDesCris = HeureJeu.Jour;
            LaRue.Ajouter(Quartier.De(p.transform.position), -2f, 0f);
            SousTitres.Dire("Un riverain", "Doucement ! Tu mets l'eau dans les maisons !", 0f, p.transform);
            Vagues?.Invoke(p);
        }
    }

    private void Secher(float dt)
    {
        if (EauAuxRoues > 0.1f) { Redemarrage = AvantDeRedemarrer; return; }
        if ((Redemarrage -= dt) > 0f) return;
        Redemarrage = 0f; c.EngineStalled = false;
        if (TryGetComponent<VoitureCalee>(out var v)) Destroy(v);
    }

    private void Vent(bool souffle, float kmh, float dt)
    {
        if (!souffle || kmh < 55f) { PousseeVent = 0f; return; }
        var e = Meteo.Etat;
        Vector3 vers = e.VersOu;
        // Un immeuble coupe le vent ; il revient d'un coup au bout de la rue
        if (Time.time >= prochainVent) { prochainVent = Time.time + 0.15f; abriVoulu = VentMeteo.Coupe(transform.position + Vector3.up * 1.4f) ? 0f : 1f; }
        abriVent = Mathf.MoveTowards(abriVent, abriVoulu, dt / 0.35f);
        PousseeVent = Poussee(e.vent, kmh, Vector3.SignedAngle(transform.forward, vers, Vector3.up)) * abriVent * VentMeteo.Moment;
        corps.AddForce(Vector3.ProjectOnPlane(transform.right, Vector3.up).normalized * PousseeVent, ForceMode.Acceleration);
    }

    private void OnCollisionEnter(Collision x)
    {
        if (circulation == null && !TryGetComponent(out circulation) || !circulation.enabled || AllureDesGens > 0.9f || x.rigidbody == null || !x.rigidbody.TryGetComponent<CarController>(out _)) return;
        if (x.relativeVelocity.magnitude > 2f) Accrochage(transform.position);
    }
}
