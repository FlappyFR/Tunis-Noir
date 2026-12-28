using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Les pneus préviennent avant de lâcher : ils murmurent, chantent, crissent, puis hurlent. Un son par roue, à sa place. Lit la conduite, ne la change jamais.
/// </summary>
[DefaultExecutionOrder(17)]
[RequireComponent(typeof(LectureConduite))]
[DisallowMultipleComponent]
public class SonPneus : MonoBehaviour
{
    public static bool Actif { get; set; } = true;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Remettre() { Actif = true; boucles = null; }

    private static List<FicheSonMoteur.Boucle> boucles;
    private class Roue { public VoixMoteur voix; public Vilebrequin rythme; public float volume, hurle, graine, fort; }

    private LectureConduite c;
    private SonHabitacle habitacle;
    private Roue[] roues = new Roue[0];

    /// <summary>Volume d'une roue, de 0 à 1.</summary>
    public float Volume(int i) => i < roues.Length && roues[i] != null ? roues[i].volume : 0f;
    /// <summary>Force vraiment envoyée au haut-parleur de cette roue, selon ce qu'elle porte.</summary>
    public float Force(int i) => Volume(i) > 0f ? roues[i].fort : 0f;
    /// <summary>Hauteur d'une roue : 1 = normale.</summary>
    public float Hauteur(int i) => i < roues.Length && roues[i] != null ? roues[i].rythme.tours / 40f : 1f;
    public AudioSource Son(int i) => i < roues.Length && roues[i]?.voix != null ? roues[i].voix.Son : null;

    private void Awake() => c = GetComponent<LectureConduite>();
    private void Start() => TryGetComponent(out habitacle);
    private void OnDisable() { foreach (var r in roues) if (r?.voix != null) { r.voix.Arreter(); r.volume = 0f; } }

    private static List<FicheSonMoteur.Boucle> Boucles()
    {
        if (boucles != null) return boucles;
        var r = ReglagesVieVoiture.ParDefaut;
        boucles = new List<FicheSonMoteur.Boucle>();
        foreach (var f in new[] { r.pneuMurmure, r.pneuChante, r.pneuCrisse }) boucles.Add(new FicheSonMoteur.Boucle { fichier = f, cycles = 1 });
        return boucles;
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f || c.NombreDeRoues == 0) return;
        var r = ReglagesVieVoiture.ParDefaut;
        if (r.pneuCrisse == null) return;
        if (roues.Length != c.NombreDeRoues) roues = new Roue[c.NombreDeRoues];
        bool entendu = Actif && OeilDuJoueur.Pres(transform.position, r.porteeDesPneus);
        bool duJoueur = habitacle != null && habitacle.JoueurDedans;
        float kmh = c.Corps.linearVelocity.magnitude * 3.6f, plusFort = 0f;
        for (int i = 0; i < roues.Length; i++)
        {
            var e = c.Roue(i);
            float g = entendu && e.auSol ? e.glissement * (1f - e.flottement) : 0f; // le pneu flotte : le silence
            // Une roue qui patine crisse même à l'arrêt
            float but = g <= 0f ? 0f : ReglagesVitesse.Passage(r.glissementDuSon.x, r.glissementDuSon.y, g) * (e.patine ? 1f : ReglagesVitesse.Passage(r.vitesseDesPneus.x, r.vitesseDesPneus.y, kmh));
            var w = roues[i];
            if (w == null) { if (but <= 0f) continue; w = roues[i] = new Roue { rythme = new Vilebrequin(), graine = Random.value * 90f }; }
            w.volume = Mathf.MoveTowards(w.volume, but, dt / 0.08f);
            if (w.volume <= 0f) { if (w.voix != null) w.voix.Arreter(); w.hurle = 0f; continue; }
            var roue = c.Voiture.GetWheelCollider(i);
            if (w.voix == null) w.voix = VoixMoteur.Creer(transform, transform.InverseTransformPoint(roue.transform.TransformPoint(roue.center)) + Vector3.down * roue.radius * 0.9f, "Pneu " + (i + 1), 2.6f, r.porteeDesPneus, w.rythme, Boucles(), RangSon.Pneus);
            w.hurle = g > r.glissementDeLaFumee ? w.hurle + dt : Mathf.MoveTowards(w.hurle, 0f, 3f * dt);
            float hurle = Mathf.Clamp01((w.hurle - r.attenteDeLaFumee) / 0.3f);
            // Murmure jusqu'à 0,8, chant jusqu'à 1, crissement au-delà : chacun se fond dans le suivant
            float chante = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.72f, 0.88f, g)), crisse = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.92f, 1.1f, g));
            // Sur l'eau, il ne crisse pas : il murmure, et chuinte (EauDesRoues)
            float sec = 1f - Mathf.Max(e.mouille, Mathf.Clamp01(e.eau)); (chante, crisse) = (chante * sec, crisse * sec);
            // Le murmure ne suit pas la même pente : c'est un avertissement, il doit s'entendre tout de suite
            float fort = Mathf.Max(w.volume, 0.30f * Mathf.InverseLerp(0f, 0.06f, w.volume)) * r.volumeDesPneus * (1f + 0.3f * hurle);
            // Une vraie voiture se couche sur ses roues extérieures ; la conduite du jeu, très peu. On le rend au son seulement
            float cote = Mathf.Sign(transform.InverseTransformPoint(roue.transform.TransformPoint(roue.center)).x - (c.Corps.centerOfMass.x));
            float porte = e.charge - 0.55f * cote * Mathf.Clamp(c.AccelerationLaterale / 7f, -1f, 1f);
            // Une roue soulagée ne crie presque pas : un virage à gauche s'entend surtout à droite
            fort *= Mathf.Lerp(0.12f, 1f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 1.05f, porte)));
            w.fort = fort;
            w.voix.Volume(0, fort * Mathf.Cos(chante * Mathf.PI * 0.5f));
            w.voix.Volume(1, fort * Mathf.Sin(chante * Mathf.PI * 0.5f) * Mathf.Cos(crisse * Mathf.PI * 0.5f));
            w.voix.Volume(2, fort * Mathf.Sin(crisse * Mathf.PI * 0.5f));
            // Plus la roue porte, plus le son est grave ; et il n'est jamais tout à fait stable
            float ton = 1f - r.hauteurSelonCharge * Mathf.Clamp(porte - 1f, -1f, 1f) + 0.05f * hurle + 0.03f * (Mathf.PerlinNoise(Time.time * 5.5f, w.graine) - 0.5f);
            w.rythme.tours = 40f * ton; // des boucles de 3 secondes : un tour de boucle = un cycle
            w.voix.Suivre();
            if (g > 0.85f) plusFort = Mathf.Max(plusFort, w.volume);
        }
        if (plusFort > 0f && (duJoueur || OeilDuJoueur.Pres(transform.position, 25f))) Mixage.Crisser(plusFort);
    }
}
