using System.Collections.Generic;
using UnityEngine;

/// <summary>Il grêle : quelqu'un court poser un carton sur un pare-brise et l'y tient jusqu'à la fin (docs/METEO.md, partie 2). Trois personnes au plus. Ajouté tout seul.</summary>
[AddComponentMenu("")]
[DefaultExecutionOrder(-25)]
public class CartonPareBrise : MonoBehaviour
{
    private static readonly List<CartonPareBrise> tous = new List<CartonPareBrise>();
    public static IReadOnlyList<CartonPareBrise> Tous => tous;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() { tous.Clear(); prochaine = 0f; matiere = null; }
    private static float prochaine;
    private static Material matiere;

    public bool Pose { get; private set; }
    private PedestrianAI ia;
    private CorpsPNJ corps;
    private Transform voiture, carton;
    private MeshFilter vitre;
    private float cote, debut;

    internal static void Proteger(bool grele)
    {
        if (!grele) { for (int i = tous.Count - 1; i >= 0; i--) tous[i].Finir(); return; }
        if (tous.Count >= 3 || Time.time < prochaine) return;
        prochaine = Time.time + 1f;
        foreach (var v in LectureConduite.Toutes)
        {
            if (v == null || v.VitesseKmh > 1f || !v.TryGetComponent<CarController>(out var c) || c.HasDriver || !v.TryGetComponent<PareBriseSale>(out var p) || p.Source == null || !p.Montree
                || tous.Exists(x => x.voiture == v.transform) || CarteAbri.Abrite(v.transform.position + Vector3.up * 1.7f)) continue;
            PedestrianAI qui = null; float mieux = 15f * 15f;
            foreach (var a in PedestrianAI.All)
            {
                float d = a != null ? (a.transform.position - v.transform.position).sqrMagnitude : float.MaxValue;
                if (d < mieux && a.CurrentState is PedestrianAI.State.Walking or PedestrianAI.State.Idle && !a.TryGetComponent<Reconnaissance>(out _) && !a.TryGetComponent<CartonPareBrise>(out _)) (mieux, qui) = (d, a);
            }
            if (qui == null) continue;
            var k = qui.gameObject.AddComponent<CartonPareBrise>();
            (k.ia, k.voiture, k.vitre, k.debut) = (qui, v.transform, p.Source, Time.time);
            k.cote = Mathf.Sign(v.transform.InverseTransformPoint(qui.transform.position).x);
            return;
        }
    }

    private void OnEnable() => tous.Add(this);
    private void OnDisable() { tous.Remove(this); if (carton != null) Tomber(); }

    private void Finir() { enabled = false; Destroy(this); }

    private void Update()
    {
        if (voiture == null || vitre == null || !Pose && Time.time - debut > 15f || ia.CurrentState is not (PedestrianAI.State.Walking or PedestrianAI.State.Idle)) { Finir(); return; }
        Bounds b = vitre.GetComponent<Renderer>().localBounds; // dans le repère de la vitre
        Vector3 centre = voiture.InverseTransformPoint(vitre.transform.TransformPoint(b.center));
        Vector3 place = voiture.TransformPoint(new Vector3(cote * 1.2f, 0f, centre.z + 0.35f)); place.y = transform.position.y;
        Vector3 face = Vector3.ProjectOnPlane(voiture.TransformPoint(centre) - transform.position, Vector3.up);
        bool la = ia.Aller(place, Pose ? 1f : 3.2f, Pose ? 0.6f : 0.4f, face);
        if (la && !Pose) Poser(centre, b);
    }

    private void Poser(Vector3 centre, Bounds b)
    {
        Pose = true;
        // La pente de la vitre, lue sur ses propres mesures
        Vector3 t = Vector3.zero; for (int i = 0; i < 8; i++) { Vector3 c = voiture.InverseTransformPoint(vitre.transform.TransformPoint(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1)))) - centre; t = Vector3.Max(t, new Vector3(Mathf.Abs(c.x), Mathf.Abs(c.y), Mathf.Abs(c.z))); }
        var o = GameObject.CreatePrimitive(PrimitiveType.Cube);
        o.name = "Carton";
        o.GetComponent<Collider>().enabled = false;
        if (matiere == null) matiere = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.45f, 0.33f, 0.2f), hideFlags = HideFlags.HideAndDontSave };
        matiere.SetFloat("_Smoothness", 0.05f);
        o.GetComponent<Renderer>().sharedMaterial = matiere;
        carton = o.transform;
        carton.SetParent(voiture, false);
        Vector3 monte = new Vector3(0f, t.y, -t.z).normalized, normale = Vector3.Cross(monte, Vector3.right); if (normale.y < 0f) normale = -normale;
        carton.localRotation = Quaternion.LookRotation(monte, normale);
        carton.localPosition = centre + normale * 0.07f;
        carton.localScale = new Vector3(t.x * 1.6f, 0.012f, new Vector2(t.y, t.z).magnitude * 1.7f);
    }

    private void LateUpdate()
    {
        if (!Pose || carton == null) return;
        if (corps == null && !TryGetComponent(out corps) || !corps.Valide) return;
        // Une main de chaque côté, au bord du carton
        for (int c = 0; c < 2; c++) corps.Mains.Poser(c, carton.TransformPoint(new Vector3(cote * 0.42f, 0.5f, (c == 0 ? -0.18f : 0.18f) * -cote)), carton.up, Vector3.ProjectOnPlane(carton.position - transform.position, carton.up));
    }

    // Il le lâche : le carton glisse et tombe
    private void Tomber()
    {
        carton.SetParent(null, true);
        carton.GetComponent<Collider>().enabled = true;
        var r = carton.gameObject.AddComponent<Rigidbody>();
        (r.mass, r.linearDamping) = (0.4f, 1.2f);
        if (voiture != null) r.linearVelocity = (voiture.right * cote + Vector3.up * 0.6f) * 1.6f;
        carton.gameObject.AddComponent<ObjetOublie>();
        carton = null;
    }
}
