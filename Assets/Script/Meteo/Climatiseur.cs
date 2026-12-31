using UnityEngine;

/// <summary>Un climatiseur qui goutte sur le trottoir par grosse chaleur (docs/METEO.md, partie 2). Il s'arrête avec le courant. À poser sur le bloc accroché à la façade.</summary>
[DisallowMultipleComponent]
public class Climatiseur : MonoBehaviour
{
    /// <summary>Gouttes tombées (essais).</summary>
    public int Gouttes { get; private set; }
    private float prochaine;
    private void Update()
    {
        if (Time.time < prochaine) return;
        prochaine = Time.time + Random.Range(0.9f, 1.8f);
        if (!Meteo.Actif || Meteo.Etat.temperature < 34f || !OeilDuJoueur.Pres(transform.position, 20f) || ReseauElectrique.Coupe(transform.position)) return;
        if (!Physics.Raycast(transform.position + Vector3.down * 0.3f, Vector3.down, out var sol, 8f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return;
        Gouttes++;
        Vector2 a = Random.insideUnitCircle * 0.05f;
        TracesMouillees.Poser(sol.point + new Vector3(a.x, 0f, a.y), Vector3.forward, 0.7f, 25f, Vector2.one * Random.Range(0.10f, 0.22f));
        SonsDuJeu.Jouer(SonsDuCorps.ParDefaut.goutte, sol.point, 0.6f, 7f, 0.35f);
    }
}
