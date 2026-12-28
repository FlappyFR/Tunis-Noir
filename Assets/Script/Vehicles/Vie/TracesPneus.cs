using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Les traces noires et la fumée de tous les pneus. Un seul maillage pour tout le jeu, 600 morceaux au plus : les plus anciens laissent leur place.
/// Une trace reste cinq minutes puis s'efface ; c'est la carte graphique qui l'efface, sans travail à chaque image.
/// </summary>
[AddComponentMenu("")] // créé tout seul
public class TracesPneus : MonoBehaviour
{
    public const int Maximum = 600;
    public static bool Actif { get; set; } = true;
    public static bool Fumee { get; set; } = true;
    private static TracesPneus instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Remettre() { instance = null; Actif = Fumee = true; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)] private static void Creer() { instance = new GameObject("Traces de pneus").AddComponent<TracesPneus>(); DontDestroyOnLoad(instance.gameObject); }

    private class Ruban { public bool ouvert; public Vector3 dernier, bordG, bordD; public float noir, attente, reste, largeur; public int morceau = -1; }
    private readonly Dictionary<LectureConduite, Ruban[]> rubans = new Dictionary<LectureConduite, Ruban[]>();
    private readonly List<LectureConduite> partis = new List<LectureConduite>();
    private readonly Vector3[] points = new Vector3[Maximum * 4];
    private readonly Vector4[] infos = new Vector4[Maximum * 4];
    private readonly bool[] pris = new bool[Maximum], abrites = new bool[Maximum];
    private float prochainLavage;
    private int suivant;
    private Mesh mesh;
    private Material matiere;
    private bool change;
    private Bounds zone;

    /// <summary>Morceaux posés et encore visibles.</summary>
    public static int Nombre { get { if (instance == null) return 0; int n = 0; for (int i = 0; i < Maximum; i++) if (instance.pris[i] && instance.Reste(i) > 0f) n++; return n; } }
    /// <summary>Largeur, noirceur et milieu d'un morceau (tests). Faux s'il n'existe pas.</summary>
    public static bool Lire(int i, out float largeur, out float noir, out Vector3 milieu)
    {
        largeur = noir = 0f; milieu = default;
        if (instance == null || !instance.pris[i]) return false;
        var p = instance.points; int k = i * 4;
        largeur = Vector3.Distance(p[k + 2], p[k + 3]); noir = Mathf.Max(instance.infos[k].y, instance.infos[k + 2].y) * instance.Reste(i); milieu = (p[k] + p[k + 1] + p[k + 2] + p[k + 3]) * 0.25f;
        return true;
    }
    public static void Effacer() { if (instance == null) return; System.Array.Clear(instance.pris, 0, Maximum); System.Array.Clear(instance.points, 0, Maximum * 4); instance.rubans.Clear(); instance.suivant = 0; instance.change = true; }
    /// <summary>Vieillit toutes les traces de tant de secondes (tests).</summary>
    public static void Vieillir(float s) { for (int i = 0; i < Maximum * 4; i++) instance.infos[i].z -= s; instance.change = true; }

    private float Reste(int i) { var r = ReglagesVieVoiture.ParDefaut; return 1f - Mathf.Clamp01((Time.time - infos[i * 4].z - r.dureeDesTraces.x) / Mathf.Max(0.01f, r.dureeDesTraces.y)); }

    private void Awake()
    {
        mesh = new Mesh { name = "Traces de pneus" };
        mesh.MarkDynamic();
        var t = new int[Maximum * 6];
        for (int i = 0; i < Maximum; i++) { int k = i * 4, j = i * 6; (t[j], t[j + 1], t[j + 2], t[j + 3], t[j + 4], t[j + 5]) = (k, k + 2, k + 1, k + 1, k + 2, k + 3); }
        mesh.SetVertices(points); mesh.SetUVs(0, infos); mesh.SetTriangles(t, 0, false);
        gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = gameObject.AddComponent<MeshRenderer>();
        matiere = new Material(Resources.Load<Shader>("Vitesse/TracePneu"));
        matiere.SetTexture("_Grain", ReglagesVieVoiture.ParDefaut.grainDesTraces);
        r.sharedMaterial = matiere;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.motionVectorGenerationMode = MotionVectorGenerationMode.Camera;
    }
    private void OnDestroy() { Destroy(mesh); Destroy(matiere); }

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        var r = ReglagesVieVoiture.ParDefaut;
        matiere.SetFloat("_Heure", Time.time);
        matiere.SetVector("_Duree", r.dureeDesTraces);
        if (dt <= 0f) return;
        Laver(r);
        foreach (var c in LectureConduite.Toutes)
        {
            if (c.NombreDeRoues == 0 || !OeilDuJoueur.Pres(c.transform.position, 120f)) continue;
            if (!rubans.TryGetValue(c, out var l) || l.Length != c.NombreDeRoues)
            {
                l = rubans[c] = new Ruban[c.NombreDeRoues];
                for (int i = 0; i < l.Length; i++) l[i] = new Ruban { largeur = Largeur(c, i) };
            }
            for (int i = 0; i < l.Length; i++) Roue(c, c.Roue(i), l[i], r, dt);
        }
        partis.Clear();
        foreach (var c in rubans.Keys) if (c == null) partis.Add(c);
        foreach (var c in partis) rubans.Remove(c);
        if (!change) return;
        change = false;
        mesh.SetVertices(points);
        mesh.SetUVs(0, infos);
        mesh.bounds = zone;
    }

    // La vraie largeur du pneu : celle du modèle, moins les flancs arrondis
    private static float Largeur(LectureConduite c, int i)
    {
        var m = c.Voiture.GetWheelMesh(i);
        float l = 0f;
        if (m != null)
            foreach (var f in m.GetComponentsInChildren<MeshFilter>())
            {
                if (f.sharedMesh == null) continue;
                Vector3 t = Vector3.Scale(f.sharedMesh.bounds.size, f.transform.lossyScale);
                l = Mathf.Max(l, Mathf.Min(Mathf.Abs(t.x), Mathf.Abs(t.y), Mathf.Abs(t.z)));
            }
        return Mathf.Clamp(l * 0.85f, 0.12f, 0.30f);
    }

    private void Roue(LectureConduite c, LectureConduite.EtatRoue e, Ruban b, ReglagesVieVoiture r, float dt)
    {
        bool sec = e.mouille < 0.3f && e.eau < 0.5f; // sur l'eau, ni fumée ni trace noire
        b.attente = sec && e.auSol && e.glissement > r.glissementDeLaFumee ? b.attente + dt : 0f;
        Vector3 sol = Vector3.ProjectOnPlane(e.vitesse, e.normale);
        float v = sol.magnitude;
        if (Fumee && b.attente > r.attenteDeLaFumee && (v > 2f || e.patine))
        {
            // Une dizaine de bouffées par roue : autant qu'il en meurt
            b.reste += r.bouffeesParRoue / r.dureeDeLaFumee * dt;
            for (; b.reste >= 1f; b.reste -= 1f) VehicleFx.TyreSmoke(e.point + e.normale * 0.06f, c.Corps.linearVelocity, Vector3.ProjectOnPlane(-c.transform.forward, e.normale), Mathf.InverseLerp(1.3f, 1.8f, e.glissement), r.dureeDeLaFumee);
        }
        bool marque = Actif && sec && e.auSol && e.glissement >= 1f && v > 0.5f;
        if (!marque) { Fermer(b); return; }
        Vector3 p = e.point + e.normale * 0.01f, sens = sol / v;
        if (b.ouvert && (p - b.dernier).sqrMagnitude > 9f) Fermer(b); // voiture déplacée d'un coup
        // En travers, c'est toute la longueur du contact qui frotte
        Vector3 cote = Vector3.Cross(e.normale, sens);
        float enTravers = Mathf.Abs(Vector3.Dot(sens, c.transform.right));
        float demi = Mathf.Lerp(b.largeur, Mathf.Max(b.largeur, 0.2f), enTravers) * 0.5f;
        float noir = Mathf.Lerp(0.35f, 0.95f, Mathf.InverseLerp(1f, 1.6f, e.glissement)) * Mathf.Clamp(0.55f + 0.45f * e.charge, 0.4f, 1.15f);
        Vector3 g = p - cote * demi, d = p + cote * demi;
        if (!b.ouvert)
        {
            (b.ouvert, b.dernier, b.bordG, b.bordD, b.noir) = (true, p, g, d, 0f); // commence en fondu
            b.morceau = -1;
            return;
        }
        if (b.morceau < 0) { if ((p - b.dernier).sqrMagnitude < 0.0004f) return; b.morceau = Prendre(); }
        Ecrire(b.morceau, b.bordG, b.bordD, g, d, b.noir, noir, b.largeur);
        if ((p - b.dernier).sqrMagnitude < r.pasDesTraces * r.pasDesTraces) return;
        (b.dernier, b.bordG, b.bordD, b.noir, b.morceau) = (p, g, d, noir, -1);
    }

    // La pluie et le sable les font vieillir plus vite, dehors seulement (docs/METEO.md, partie 6)
    private void Laver(ReglagesVieVoiture r)
    {
        if (Time.time < prochainLavage) return;
        float efface = TracesEffacees.Maintenant * 0.5f * (r.dureeDesTraces.x + r.dureeDesTraces.y);
        prochainLavage = Time.time + 0.5f;
        if (efface <= 0f) return;
        for (int i = 0; i < Maximum; i++)
        {
            if (!pris[i] || abrites[i] || Reste(i) <= 0f) continue;
            for (int k = i * 4; k < i * 4 + 4; k++) infos[k].z -= efface;
            change = true;
        }
    }

    // Finit en fondu
    private void Fermer(Ruban b)
    {
        if (!b.ouvert) return;
        b.ouvert = false;
        if (b.morceau >= 0) { infos[b.morceau * 4 + 2].y = infos[b.morceau * 4 + 3].y = 0f; change = true; }
        b.morceau = -1;
    }

    private int Prendre()
    {
        int i = suivant;
        suivant = (suivant + 1) % Maximum;
        // Quelqu'un écrivait encore ce morceau : il en prendra un autre
        foreach (var l in rubans.Values) foreach (var b in l) if (b.morceau == i) { b.morceau = -1; b.ouvert = false; }
        pris[i] = true;
        return i;
    }

    private void Ecrire(int i, Vector3 g0, Vector3 d0, Vector3 g1, Vector3 d1, float noir0, float noir1, float largeur)
    {
        int k = i * 4;
        abrites[i] = CarteAbri.Abrite(g0 + Vector3.up * 0.4f);
        if (zone.size == Vector3.zero) zone = new Bounds(g0, Vector3.one);
        zone.Encapsulate(g0); zone.Encapsulate(d1);
        (points[k], points[k + 1], points[k + 2], points[k + 3]) = (g0, d0, g1, d1);
        infos[k] = new Vector4(0f, noir0, Time.time, largeur); infos[k + 1] = new Vector4(1f, noir0, Time.time, largeur);
        infos[k + 2] = new Vector4(0f, noir1, Time.time, largeur); infos[k + 3] = new Vector4(1f, noir1, Time.time, largeur);
        change = true;
    }
}
