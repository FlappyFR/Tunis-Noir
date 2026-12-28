using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Le souffle visible par temps froid (docs/METEO.md, partie 6) : un petit nuage à chaque expiration, au rythme de Respiration, coupé pendant une phrase. Le joueur et les gens à moins de 15 m ; le vent l'emporte.
/// Accroupi et immobile depuis 3 s, on ne le voit presque plus. Ne coûte rien au-dessus de 12°.
/// </summary>
[AddComponentMenu("")] // créé tout seul
public class VapeurBouche : MonoBehaviour
{
    /// <summary>0 à 12° et plus, 1 à 4° et moins.</summary>
    public static float Force(float temperature) => 1f - EtatMeteo.Passage(4f, 12f, temperature);
    public const float Portee = 15f, SeCacher = 3f, VueParUnGarde = 6f;

    public static bool Actif { get; set; } = true;
    private static VapeurBouche instance;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() { instance = null; Actif = true; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)] private static void Creer() { instance = new GameObject("Vapeur des bouches").AddComponent<VapeurBouche>(); DontDestroyOnLoad(instance.gameObject); }

    private class Bouche { public Respiration souffle; public Squelette corps; public MoteurDeplacement moteur; public float avant, calme, reste; public int nuages; public bool expire; }
    private readonly List<Bouche> bouches = new List<Bouche>();
    private ParticleSystem nuages;
    private float prochain;

    /// <summary>Nuages soufflés par cette personne depuis qu'elle est là (essais).</summary>
    public static int Nuages(Component qui) { var b = De(qui); return b != null ? b.nuages : 0; }
    public static int Suivies => instance != null ? instance.bouches.Count : 0;
    /// <summary>Ce qu'on voit de son souffle, de 0 à 1.</summary>
    public static float Visible(Component qui) { var b = De(qui); return b == null || !Meteo.Actif || !Actif ? 0f : Force(Meteo.Etat.temperature) * Discret(b); }
    private static Bouche De(Component qui) { if (instance != null && qui != null) foreach (var b in instance.bouches) if (b.souffle != null && b.souffle.gameObject == qui.gameObject) return b; return null; }
    private static float Discret(Bouche b) => b.calme >= SeCacher ? 0.08f : 1f;

    /// <summary>Ce garde voit la vapeur au-dessus du couvert : à moins de 6 m, éclairée, rien entre les deux.</summary>
    public static bool Trahit(Component qui, Vector3 yeux, bool eclaire)
    {
        var b = De(qui);
        if (b == null || !eclaire || Visible(qui) < 0.3f) return false;
        Vector3 p = Place(b, out _) + Vector3.up * 0.35f, d = p - yeux;
        return d.magnitude < VueParUnGarde && !Physics.Raycast(yeux, d.normalized, d.magnitude - 0.2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
    }

    private static Vector3 Place(Bouche b, out Vector3 devant)
    {
        var t = b.corps.Tete; Quaternion q = t.rotation * Quaternion.Inverse(b.corps.ReposTete);
        devant = q * Vector3.forward;
        return t.position + q * new Vector3(0f, 0.015f, 0.12f);
    }

    private void LateUpdate()
    {
        float dt = Time.deltaTime, force = Meteo.Actif && Actif ? Force(Meteo.Etat.temperature) : 0f;
        if (dt <= 0f) return;
        if (force <= 0f) { if (bouches.Count > 0) bouches.Clear(); return; }
        if (Time.time >= prochain) { prochain = Time.time + 1f; Compter(); }
        foreach (var b in bouches)
        {
            if (b.souffle == null || !b.souffle.isActiveAndEnabled || !b.corps.Valide) continue;
            bool bouge = b.moteur != null && b.moteur.enabled && (b.moteur.VitesseSol > 0.15f || !b.moteur.EstAccroupi);
            b.calme = b.moteur == null || bouge || !b.moteur.enabled ? 0f : b.calme + dt;
            float p = b.souffle.Poumons; bool expire = p < b.avant - 1e-5f; b.avant = p;
            if (expire && !b.expire) { b.nuages++; b.reste = 0f; }
            b.expire = expire;
            // Le gros du souffle sort au début
            if (!expire || p < -0.35f || SousTitres.Parle(b.souffle.transform)) continue;
            b.reste += dt * Mathf.Lerp(16f, 30f, b.souffle.Effort);
            Vector3 devant = default, bouche = default;
            for (; b.reste >= 1f; b.reste -= 1f)
            {
                if (bouche == default) bouche = Place(b, out devant);
                Souffler(bouche, devant, force * Discret(b), b.souffle.Effort, b.moteur != null && b.moteur.enabled ? b.moteur.Vitesse : Vector3.zero);
            }
        }
    }

    private void Compter()
    {
        bouches.RemoveAll(b => b.souffle == null || !OeilDuJoueur.Pres(b.souffle.transform.position, Portee + 3f));
        var j = JoueurDansLaRue.Lire();
        if (j.existe) Suivre(j.racine);
        foreach (var c in CorpsPNJ.Tous) if (c != null && c.Valide && OeilDuJoueur.Pres(c.transform.position, Portee)) Suivre(c.transform);
    }
    private void Suivre(Transform t)
    {
        foreach (var b in bouches) if (b.souffle.transform == t) return;
        if (t.TryGetComponent<Respiration>(out var r) && t.TryGetComponent<Squelette>(out var s) && s.Valide && s.Tete != null) bouches.Add(new Bouche { souffle = r, corps = s, moteur = t.GetComponent<MoteurDeplacement>(), avant = r.Poumons });
    }

    private void Souffler(Vector3 bouche, Vector3 devant, float force, float effort, Vector3 elan)
    {
        if (nuages == null)
        {
            nuages = EffetsEau.Creer("Vapeur", 400, ParticleSystemRenderMode.Billboard, 0f);
            nuages.transform.SetParent(transform, false);
            nuages.GetComponent<ParticleSystemRenderer>().sharedMaterial = new Material(Resources.Load<Shader>("Meteo/Vapeur")) { hideFlags = HideFlags.HideAndDontSave };
            var taille = nuages.sizeOverLifetime; taille.enabled = true; taille.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.22f), new Keyframe(0.4f, 0.7f), new Keyframe(1f, 1f)));
            var freine = nuages.limitVelocityOverLifetime; freine.enabled = true; freine.limit = 0.15f; freine.dampen = 0.08f;
            EffetsEau.Disparaitre(nuages, 0.15f);
            nuages.Play();
        }
        Vector3 vent = VentMeteo.Souffle * (VentMeteo.Force > 5f && !SonMeteo.Interieur ? 0.12f : 0f);
        nuages.Emit(new ParticleSystem.EmitParams
        {
            position = bouche + Random.insideUnitSphere * 0.012f, velocity = devant * Random.Range(0.55f, 0.95f) * (1f + 0.6f * effort) + Random.insideUnitSphere * 0.10f + Vector3.up * 0.06f + elan * 0.55f + vent,
            startSize = Random.Range(0.16f, 0.30f) * (1f + 0.35f * effort), startLifetime = Random.Range(0.9f, 1.6f), rotation = Random.Range(0f, 360f), startColor = new Color(1f, 1f, 1f, 0.27f * force),
        }, 1);
    }
}
