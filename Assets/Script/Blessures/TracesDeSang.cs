using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Un blessé qui saigne laisse une trace tous les 2 à 4 mètres, et une flaque là où il agonise. On peut le suivre (docs/ZONES_DU_CORPS.md, partie 3) :
/// la piste reste en mémoire même si le sang n'est pas montré.
/// </summary>
[RequireComponent(typeof(EtatBlesse), typeof(Blessures))]
[DisallowMultipleComponent]
public class TracesDeSang : MonoBehaviour
{
    [Tooltip("Distance entre deux traces (min, max), en mètres. Plus il saigne, plus elles sont proches.")] [SerializeField] private Vector2 ecart = new Vector2(2f, 4f);

    public struct Trace { public Vector3 place; public float quand; public Transform qui; }

    private const int Memoire = 200;
    private static readonly List<Trace> piste = new List<Trace>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Oublier() => piste.Clear();

    /// <summary>Toutes les traces encore en mémoire, de la plus vieille à la plus fraîche.</summary>
    public static IReadOnlyList<Trace> Piste => piste;

    /// <summary>La trace suivante en partant d'ici : la plus proche parmi celles qui sont plus fraîches. Pour un policier ou un rival.</summary>
    public static bool Suivante(Vector3 ici, float plusFraicheQue, float loin, out Trace trace)
    {
        trace = default;
        float mieux = loin * loin;
        foreach (var t in piste)
        {
            float d = (t.place - ici).sqrMagnitude;
            if (t.quand <= plusFraicheQue || d >= mieux) continue;
            (mieux, trace) = (d, t);
        }
        return mieux < loin * loin;
    }

    /// <summary>Traces laissées par lui depuis le début (essais).</summary>
    public int Nombre { get; private set; }

    private EtatBlesse etat;
    private Blessures blessures;
    private Vector3 derniere;
    private float prochain, flaqueA = -1f;
    private bool flaque;

    private void Awake() { etat = GetComponent<EtatBlesse>(); blessures = GetComponent<Blessures>(); }

    private void Update()
    {
        float s = blessures.Saignement;
        var plaie = blessures.DernierePlaie;
        if (plaie == null) { (prochain, flaque, flaqueA) = (0f, false, -1f); return; }
        Vector3 bassin = etat.Corps.Squelette.Bassin.position;
        if (etat.Actuel >= EtatDuCorps.Agonie) { Etaler(); return; }
        flaqueA = -1f;
        if (s <= 0f) return;
        if (prochain <= 0f) { (derniere, prochain) = (bassin, 0.8f); return; } // la première, tout près
        Vector3 v = bassin - derniere;
        v.y = 0f;
        if (v.magnitude < prochain) return;
        derniere = bassin;
        prochain = Mathf.Lerp(ecart.y, ecart.x, Mathf.Clamp01(s / 2f)) * Random.Range(0.85f, 1.15f);
        prochain = Mathf.Clamp(prochain, ecart.x, ecart.y);
        Vector3 p = plaie.Point;
        Sang.Goutter(p, 0.1f + 0.07f * Mathf.Sqrt(s));
        Nombre++;
        if (piste.Count >= Memoire) piste.RemoveAt(0);
        piste.Add(new Trace { place = etat.Corps.Sol(p, out float y, out _) ? new Vector3(p.x, y, p.z) : bassin, quand = Time.time, qui = transform });
    }

    // Une fois immobile, une flaque lente sous une plaie du tronc ou de la tête
    private void Etaler()
    {
        if (flaque) return;
        if (flaqueA < 0f) { flaqueA = Time.time + 1.5f; return; }
        if (Time.time < flaqueA || !etat.Corps.AuRepos) return;
        flaque = true;
        Blessures.Plaie pire = null;
        foreach (var p in blessures.Plaies) if (CalculImpact.Rang(p.zone) <= 8 && (pire == null || CalculImpact.Rang(p.zone) < CalculImpact.Rang(pire.zone))) pire = p;
        if (pire != null) Sang.Flaque(pire.Point, CalculImpact.Rang(pire.zone) <= 4 ? 0.75f : 0.5f, 28f);
    }
}
