using UnityEngine;

/// <summary>Le jour qui entre par une fenêtre, une porte ou un trou dans une tôle, ou entre les planches d'un souk (docs/LUMIERE.md, partie 7). À poser au milieu de l'ouverture, l'avant vers l'intérieur.</summary>
public class RayonDeJour : MonoBehaviour
{
    [Tooltip("Rayon de l'ouverture, en mètres.")] public float ouverture = 0.35f;
    public float longueur = 3.5f;
    [Range(0.05f, 0.15f)] public float force = 0.1f;
    /// <summary>Le soleil passe par ici en ce moment.</summary>
    public bool Passe { get; private set; }
    private float prochain, part;
    private ParticleSystem poussiere;
    private static Material grains;

    private void LateUpdate()
    {
        var s = RenderSettings.sun;
        bool jour = s != null && s.isActiveAndEnabled && (JourEtNuit.DeLaScene == null || !JourEtNuit.Actif || JourEtNuit.DeLaScene.Hauteur > 3f);
        if (Time.time >= prochain)
        {
            prochain = Time.time + 0.5f;
            Passe = jour && Vector3.Dot(s.transform.forward, transform.forward) > 0.12f && OeilDuJoueur.Pres(transform.position, 40f)
                && !Physics.Raycast(transform.position - transform.forward * 0.25f, -s.transform.forward, 60f, ~0, QueryTriggerInteraction.Ignore);
        }
        part = Mathf.MoveTowards(part, Passe ? 1f : 0f, Time.deltaTime);
        bool grain = part > 0.2f && OeilDuJoueur.Pres(transform.position, 12f);
        if (grain && poussiere == null) Semer();
        if (poussiere != null) { var e = poussiere.emission; if (e.enabled != grain) e.enabled = grain; if (grain) poussiere.transform.rotation = Quaternion.LookRotation(s.transform.forward); }
        if (part <= 0f || s == null) return;
        ConesDeLumiere.Ajouter(transform.position, Quaternion.LookRotation(s.transform.forward), longueur, ouverture, ouverture * 1.25f, Color.Lerp(Color.white, new Color(1f, 0.85f, 0.65f), 0.6f), force * part * Mathf.Clamp01(s.intensity), 3f);
    }

    // Une dizaine de grains de poussière, jamais plus
    private void Semer()
    {
        poussiere = new GameObject("Poussière").AddComponent<ParticleSystem>(); poussiere.transform.SetParent(transform, false); poussiere.Stop();
        var m = poussiere.main; (m.maxParticles, m.startLifetime, m.startSpeed, m.startSize, m.simulationSpace, m.startColor) = (12, 7f, 0.03f, new ParticleSystem.MinMaxCurve(0.004f, 0.009f), ParticleSystemSimulationSpace.World, new Color(1f, 0.93f, 0.8f, 0.7f));
        var e = poussiere.emission; e.rateOverTime = 1.8f;
        var f = poussiere.shape; (f.shapeType, f.scale, f.position) = (ParticleSystemShapeType.Box, new Vector3(ouverture * 1.4f, ouverture * 1.4f, longueur * 0.7f), Vector3.forward * longueur * 0.45f);
        var b = poussiere.noise; (b.enabled, b.strength, b.frequency) = (true, 0.05f, 0.4f);
        if (grains == null) grains = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { hideFlags = HideFlags.HideAndDontSave };
        poussiere.GetComponent<ParticleSystemRenderer>().sharedMaterial = grains; poussiere.Play();
    }
}
