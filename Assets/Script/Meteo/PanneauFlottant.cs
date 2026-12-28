using UnityEngine;

/// <summary>
/// Le panneau de chantier qui annonce la fin des travaux depuis trois ans (docs/METEO.md, partie 7). Quand la rue est inondée, il se couche et flotte, à un mètre ou deux de là où il a été planté.
/// L'eau partie, il reste où elle l'a laissé, puis quelqu'un le replante quand le joueur ne regarde pas.
/// </summary>
[DisallowMultipleComponent]
public class PanneauFlottant : MonoBehaviour
{
    [Tooltip("Eau nécessaire pour l'arracher, en mètres.")] public float arrache = 0.18f;
    [Tooltip("Jusqu'où il dérive, en mètres.")] public float derive = 2.5f;
    public bool Flotte { get; private set; }
    public bool Couche => couche > 0.9f;

    private Vector3 place, ici, cible;
    private Quaternion debout;
    private float couche, prochain, temps;
    private void Awake() { place = ici = transform.position; debout = transform.rotation; }

    private void Update()
    {
        if (!Flotte && Time.time < prochain) return;
        prochain = Time.time + 0.5f;
        float eau = Inondation.Profondeur(ici);
        Flotte = eau > (couche > 0f ? 0.03f : arrache);
        if (!Flotte)
        {
            if (couche <= 0f) return;
            // Posé dans la boue, à plat, là où l'eau l'a laissé
            transform.SetPositionAndRotation(ici + Vector3.up * 0.03f, A(1f, 0f, 0f));
            if (ConsequencesMeteo.EnCours(SuiteMeteo.Boue, Quartier.De(place + Vector3.up)) || OeilDuJoueur.Pres(ici, 40f) && PedestrianSpawner.VuParLeJoueur(ici + Vector3.up * 0.3f, transform)) return;
            couche = 0f; ici = place; transform.SetPositionAndRotation(place, debout);
            return;
        }
        float dt = Time.deltaTime; temps += dt;
        couche = Mathf.MoveTowards(couche, 1f, dt / 2.5f);
        cible = place + new Vector3(Mathf.Sin(temps * 0.05f), 0f, Mathf.Sin(temps * 0.031f + 1f)) * derive;
        Vector3 pas = Vector3.MoveTowards(ici, new Vector3(cible.x, ici.y, cible.z), dt * 0.12f);
        // Il ne traverse pas un mur, et suit le fond
        if (!Physics.Raycast(ici + Vector3.up * 0.4f, (pas - ici).normalized, 0.8f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && Physics.Raycast(pas + Vector3.up * 1.5f, Vector3.down, out var sol, 3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) ici = sol.point;
        eau = Inondation.Profondeur(ici);
        transform.SetPositionAndRotation(ici + Vector3.up * (eau * Mathf.SmoothStep(0f, 1f, couche) + Mathf.Sin(temps * 1.4f) * 0.012f), A(couche, Mathf.Sin(temps * 1.1f) * 3f, Mathf.Sin(temps * 0.8f + 2f) * 3f));
    }
    private Quaternion A(float x, float tangue, float roule) => Quaternion.Euler(0f, temps * 1.5f, 0f) * debout * Quaternion.Euler(-88f * Mathf.SmoothStep(0f, 1f, x) + tangue, 0f, roule);
}
