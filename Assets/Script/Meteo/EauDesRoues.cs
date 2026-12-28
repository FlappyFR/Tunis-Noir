using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Les pneus sur l'eau : le chuintement, qui s'arrête quand la voiture flotte ; les gerbes dans les flaques, qui trempent les passants ; l'eau envoyée sur le pare-brise de celui qui suit de trop près (docs/METEO.md, partie 4).
/// Lit la conduite, ne la change jamais. Ajouté à toutes les voitures par EnterableVehicle.
/// </summary>
[DefaultExecutionOrder(18)]
[DisallowMultipleComponent]
public class EauDesRoues : MonoBehaviour
{
    private LectureConduite c;
    private EffetsMeteoConduite m;
    private SonHabitacle habitacle;
    private AudioSource chuinte;
    private float reste, prochaineGerbe;
    private static readonly Dictionary<int, int> fachees = new Dictionary<int, int>(); // une fois par personne et par jour
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() => fachees.Clear();

    /// <summary>Volume du chuintement et hauteur de la dernière gerbe, en mètres (essais).</summary>
    public float Chuintement { get; private set; }
    public float Gerbe { get; private set; }

    private void Awake() { c = GetComponent<LectureConduite>(); m = GetComponent<EffetsMeteoConduite>(); }
    private void Start() => TryGetComponent(out habitacle);
    private void OnDisable() { if (chuinte != null) chuinte.Stop(); Chuintement = 0f; }

    /// <summary>Hauteur de la gerbe, en mètres : rien sous 30 km/h.</summary>
    public static float HauteurDe(float profondeur, float kmh) => profondeur < 2f || kmh < 30f ? 0f : Mathf.Min(2.4f, 0.35f + 1.6f * Mathf.InverseLerp(30f, 100f, kmh)) * Mathf.Sqrt(Mathf.Clamp01(profondeur / 15f));

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f || m == null) return;
        bool pres = m.Agit && OeilDuJoueur.Pres(transform.position, 90f);
        float kmh = c.VitesseKmh, mouille = 0f, sec = 0f;
        Gerbe = 0f;
        if (pres)
        {
            int n = Mathf.Max(1, c.NombreDeRoues);
            for (int i = 0; i < c.NombreDeRoues; i++)
            {
                var e = c.Roue(i);
                if (!e.auSol) continue;
                mouille += Mathf.Max(e.mouille, Mathf.Clamp01(e.eau)) * (1f - e.flottement) / n;
                sec += 1f / n;
                Jaillir(i, e, kmh, dt);
            }
        }
        float but = pres ? 0.55f * mouille * ReglagesVitesse.Passage(8f, 90f, kmh) * (habitacle != null && habitacle.JoueurDedans ? 0.6f : 1f) * SonMeteo.Reglage : 0f;
        // Le silence vient d'un coup : c'est lui qui prévient
        Chuintement = Mathf.MoveTowards(Chuintement, but, dt / 0.12f);
        if (Chuintement <= 0f) { if (chuinte != null && chuinte.isPlaying) chuinte.Stop(); return; }
        if (chuinte == null)
        {
            if (SonsDeMeteo.ParDefaut.Pneu_eau == null) return;
            chuinte = SonsDuJeu.Boucle(transform, new Vector3(0f, 0.2f, 0f), SonsDeMeteo.ParDefaut.Pneu_eau, 3f, 45f, "Pneus sur l'eau", RangSon.Pneus);
        }
        chuinte.volume = Chuintement;
        chuinte.pitch = Mathf.Lerp(0.75f, 1.25f, Mathf.InverseLerp(10f, 120f, kmh));
        if (!chuinte.isPlaying) { chuinte.time = Random.value * 3f; chuinte.Play(); }
    }

    private void Jaillir(int i, in LectureConduite.EtatRoue e, float kmh, float dt)
    {
        float haut = HauteurDe(e.eau, kmh);
        Vector3 cote = transform.right * Mathf.Sign(transform.InverseTransformPoint(e.point).x);
        if (haut <= 0f)
        {
            // Sur une route seulement mouillée : une brume derrière les roues
            if (e.mouille > 0.4f && kmh > 45f && (reste += dt * 14f) >= 1f) { reste = 0f; VehicleFx.Eau(e.point + Vector3.up * 0.15f, c.Corps.linearVelocity * 0.55f + Vector3.up * 0.7f + cote * 0.3f, 0.16f, 0.55f); }
            return;
        }
        Gerbe = Mathf.Max(Gerbe, haut);
        int combien = Mathf.Clamp(Mathf.CeilToInt(haut * 170f * dt), 1, 6);
        float monte = Mathf.Sqrt(2f * 9.81f * haut);
        for (int k = 0; k < combien; k++)
            VehicleFx.Eau(e.point + Vector3.up * 0.05f + c.Corps.linearVelocity * (Random.value * dt), c.Corps.linearVelocity * Random.Range(0.35f, 0.7f) + Vector3.up * (monte * Random.Range(0.45f, 1f)) + cote * (Random.Range(0.5f, 1.4f) * monte * 0.8f), Mathf.Clamp01(0.35f + haut * 0.4f), 0.35f + haut * 0.3f);
        if (e.eau < 4f || Time.time < prochaineGerbe) return;
        prochaineGerbe = Time.time + 0.25f;
        SonsDuJeu.Jouer(SonsDeMeteo.ParDefaut.gerbe, e.point, 2.5f, 45f, Mathf.Clamp01(0.4f + haut * 0.4f) * SonMeteo.Reglage, null, 1f, RangSon.Pneus);
        Tremper(e.point, cote, haut);
    }

    // Tout ce qui se tient du côté de la gerbe, à portée
    private void Tremper(Vector3 ou, Vector3 cote, float haut)
    {
        float portee = 1.2f + haut * 1.5f;
        bool Touche(Vector3 p) { Vector3 d = p - ou; return Mathf.Abs(d.y) < 1.5f && d.x * d.x + d.z * d.z < portee * portee && Vector3.Dot(d, cote) > 0f; }
        var j = JoueurDansLaRue.Lire();
        if (j.existe && !j.enVoiture && Touche(j.racine.position) && j.racine.TryGetComponent<Mouille>(out var corps)) corps.Eclabousser(0.15f + haut * 0.25f);
        foreach (var p in CorpsPNJ.Tous)
        {
            if (p == null || !Touche(p.transform.position)) continue;
            int qui = p.GetEntityId().GetHashCode();
            if (fachees.TryGetValue(qui, out int jour) && jour == HeureJeu.Jour) continue;
            fachees[qui] = HeureJeu.Jour;
            if (TryGetComponent<SillageVehicule>(out var s)) PassantFrole.De(p).Eclabousser(s);
            if (c.Voiture.HasDriver) { LaRue.Ajouter(Quartier.De(p.transform.position), -2f, 0f); EffetsMeteoConduite.Annoncer(p); }
        }
        // Le pare-brise de celui qui suit
        foreach (var autre in LectureConduite.Toutes)
            if (autre != null && autre != c && Vector3.Distance(autre.transform.position, transform.position) < 14f && Vector3.Dot(autre.transform.position - transform.position, transform.forward) < 0f && autre.TryGetComponent<PareBriseMouille>(out var v)) v.Asperger(0.35f);
    }
}
