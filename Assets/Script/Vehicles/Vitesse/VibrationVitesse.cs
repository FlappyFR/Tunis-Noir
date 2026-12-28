using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Une vibration presque invisible au-dessus de 60 km/h (docs/FLOU_DE_VITESSE.md, partie 8) : la caméra tremble d'un pixel au plus, la manette d'un souffle,
/// et une bosse donne une petite impulsion à la manette. Ajouté à la caméra par PlayerVehicleInteraction.
/// </summary>
[DefaultExecutionOrder(-9)] // avant CarCamera
[RequireComponent(typeof(CarCamera))]
[DisallowMultipleComponent]
public class VibrationVitesse : MonoBehaviour
{
    public static bool Actif { get; set; } = true;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Remettre() => Actif = true;

    /// <summary>Écart de la caméra à cette image, en degrés.</summary>
    public Vector2 Angle { get; private set; }
    /// <summary>Force envoyée à la manette, de 0 à 1 : gros moteur, petit moteur.</summary>
    public Vector2 Manette { get; private set; }

    private CarCamera voiture;
    private CarController derniere;
    private LectureConduite conduite;
    private Gamepad tenue;
    private readonly float[] charges = new float[8], bosses = new float[8], forces = new float[8];
    private float phase, graine, chemin, prochainSol;
    private TypeSol sol;

    private void Awake() { voiture = GetComponent<CarCamera>(); graine = Random.value * 100f; }
    private void OnDisable() => Arreter();
    private void OnApplicationFocus(bool devant) { if (!devant) Arreter(); }
    private void OnApplicationPause(bool pause) { if (pause) Arreter(); }

    private void Arreter()
    {
        Angle = Manette = Vector2.zero;
        if (voiture != null) voiture.Tremble = Vector2.zero;
        System.Array.Clear(bosses, 0, bosses.Length);
        if (tenue != null) { tenue.ResetHaptics(); tenue = null; }
    }

    /// <summary>Rien, puis la valeur à 90 km/h, puis la plus grande à 130 km/h.</summary>
    private static float Selon(Vector2 v, float kmh) => kmh <= 60f ? 0f : kmh < 90f ? v.x * (kmh - 60f) / 30f : Mathf.Lerp(v.x, v.y, (kmh - 90f) / 40f);

    private void LateUpdate()
    {
        float dt = Time.deltaTime, part = Mathf.Clamp01(OptionsDuJoueur.Actuelles.vibration * 0.01f);
        if (voiture.Car != derniere) { derniere = voiture.Car; conduite = derniere != null ? derniere.GetComponent<LectureConduite>() : null; for (int i = 0; i < charges.Length; i++) charges[i] = -1f; Arreter(); }
        if (!Actif || part <= 0f || conduite == null || !voiture.enabled || dt <= 0f) { if (tenue != null || voiture.Tremble != Vector2.zero) Arreter(); return; }
        var r = ReglagesVitesse.ParDefaut;
        float v = conduite.VitesseKmh;

        // Doux et irrégulier : une oscillation dont le rythme, la force et la direction dérivent lentement
        float t = Time.time;
        phase = Mathf.Repeat(phase + dt * r.vibrationsParSeconde * Mathf.Lerp(0.8f, 1.2f, Mathf.PerlinNoise(t * 1.7f, graine)), 1f);
        float sens = Mathf.PerlinNoise(graine, t * 1.1f) * Mathf.PI * 2f, onde = Mathf.Sin(phase * Mathf.PI * 2f) * Mathf.Lerp(0.45f, 1f, Mathf.PerlinNoise(t * 2.3f, graine + 7f));
        Angle = Selon(r.vibrationDeLaCamera, v) * part * onde * new Vector2(Mathf.Cos(sens), Mathf.Sin(sens));
        voiture.Tremble = Angle;

        // Une bosse : la charge d'une roue saute d'un coup. Un virage ou un freinage la change lentement
        float bosse = 0f;
        for (int i = 0; i < Mathf.Min(conduite.NombreDeRoues, charges.Length); i++)
        {
            float c = conduite.Roue(i).charge;
            if (charges[i] < 0f) charges[i] = c;
            float saut = c - charges[i];
            charges[i] += saut * (1f - Mathf.Exp(-dt / 0.25f));
            if (saut > r.bosse.x && bosses[i] <= -0.1f && v > 5f) { bosses[i] = 0.06f; forces[i] = Mathf.Lerp(0.4f, 1f, Mathf.InverseLerp(r.bosse.x, r.bosse.y, saut)); }
            else bosses[i] = Mathf.Max(-0.1f, bosses[i] - dt);
            if (bosses[i] > 0f) bosse = Mathf.Max(bosse, forces[i]);
        }
        float route = Selon(r.vibrationDeLaManette, v) * part;
        // Les yeux fermés, on sent la rue : bitume, dalles, terre (docs/TERRAIN.md). L'adhérence, elle, ne change jamais
        chemin = Mathf.Repeat(chemin + v / 3.6f * dt, 3000f);
        if (t >= prochainSol || t < prochainSol - 1f) { prochainSol = t + 0.1f; sol = TypeSol.Sous(voiture.Car.transform.position); }
        if (sol != null) route = Mathf.Max(route, sol.Secousse(chemin, v) * part);
        Manette = new Vector2(route, bosse * r.bosseDansLaManette * part);

        // Seulement si c'est elle qui conduit : une manette posée sur le bureau ne doit pas ronfler
        var m = Gamepad.current;
        if (m != null && Keyboard.current != null && Keyboard.current.lastUpdateTime > m.lastUpdateTime) m = null;
        if (m != tenue && tenue != null) tenue.ResetHaptics();
        tenue = m;
        tenue?.SetMotorSpeeds(Manette.x, Manette.y);
    }
}
