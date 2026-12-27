using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Il cligne des yeux toutes les 3 à 6 s, et presque toujours quand la tête tourne vite (docs/DEPLACEMENT.md, partie 13).
/// Trouve seul les paupières du modèle : os (« Blink », « Eyelid ») ou formes du maillage (« blink »). Sans paupières, il compte seulement les clignements.
/// </summary>
[DefaultExecutionOrder(56)] // après le regard
[RequireComponent(typeof(Squelette))]
[DisallowMultipleComponent]
public class Clignement : MonoBehaviour
{
    public Vector2 intervalle = new Vector2(3f, 6f);
    [Tooltip("La tête tourne plus vite que cela, en degrés par seconde : il cligne.")] [SerializeField] private float rotationRapide = 160f;
    [SerializeField] private float duree = 0.16f;
    [Tooltip("Rotation des os des paupières du haut et du bas pour fermer l'œil, en degrés.")] [SerializeField] private Vector2 angles = new Vector2(24f, 7f);

    /// <summary>Il plisse les yeux (lumière en face) : de 0 à 1.</summary>
    public float Plisse { get; set; }
    /// <summary>0 = ouverts, 1 = fermés.</summary>
    public float Fermeture { get; private set; }
    public int Nombre { get; private set; }
    /// <summary>Le modèle a des paupières qui bougent.</summary>
    public bool APaupieres => os.Count > 0 || formes.Count > 0;

    private readonly List<(Transform t, Quaternion repos, float angle)> os = new List<(Transform, Quaternion, float)>();
    private readonly List<(SkinnedMeshRenderer r, int i)> formes = new List<(SkinnedMeshRenderer, int)>();
    private Squelette corps;
    private Animator cherche;
    private float prochain, debut = -10f, repos;
    private Quaternion teteAvant = Quaternion.identity;

    private void Awake() => corps = GetComponent<Squelette>();

    private void Chercher()
    {
        cherche = corps.Animator;
        os.Clear();
        formes.Clear();
        if (cherche == null) return;
        foreach (var t in cherche.GetComponentsInChildren<Transform>(true))
        {
            string n = t.name.ToLowerInvariant();
            if (!n.Contains("blink") && !n.Contains("eyelid")) continue;
            os.Add((t, t.localRotation, n.Contains("bottom") || n.Contains("lower") ? -angles.y : angles.x));
        }
        foreach (var r in cherche.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            for (int i = 0; r.sharedMesh != null && i < r.sharedMesh.blendShapeCount; i++)
                if (r.sharedMesh.GetBlendShapeName(i).ToLowerInvariant().Contains("blink")) formes.Add((r, i));
    }

    public void Cligner()
    {
        if (Time.time - debut < duree + 0.12f) return;
        debut = Time.time;
        Nombre++;
        prochain = Time.time + Random.Range(intervalle.x, intervalle.y);
    }

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (!corps.Valide || corps.Tete == null || dt <= 0f) return;
        if (cherche != corps.Animator) { Chercher(); prochain = Time.time + Random.Range(intervalle.x, intervalle.y); teteAvant = corps.Tete.rotation; }
        float vite = Quaternion.Angle(teteAvant, corps.Tete.rotation) / dt;
        teteAvant = corps.Tete.rotation;
        // Presque toujours : une fois sur dix, il garde les yeux ouverts
        if (vite > rotationRapide && vite < 4000f && Time.time > repos) { repos = Time.time + 0.7f; if (Random.value < 0.9f) Cligner(); }
        if (Time.time >= prochain) Cligner();
        float t = (Time.time - debut) / duree;
        // Il ferme plus vite qu'il n'ouvre
        Fermeture = t < 0f || t > 1f ? 0f : t < 0.4f ? Mathf.SmoothStep(0f, 1f, t / 0.4f) : Mathf.SmoothStep(1f, 0f, (t - 0.4f) / 0.6f);
        Fermeture = Mathf.Max(Fermeture, Plisse);
        foreach (var (p, r, a) in os) if (p != null) p.rotation = Quaternion.AngleAxis(a * Fermeture, corps.Tete.rotation * Quaternion.Inverse(corps.ReposTete) * Vector3.right) * (p.parent.rotation * r);
        foreach (var (r, i) in formes) if (r != null) r.SetBlendShapeWeight(i, Fermeture * 100f);
    }
}
