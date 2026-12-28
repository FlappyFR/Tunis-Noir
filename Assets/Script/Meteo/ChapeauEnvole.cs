using UnityEngine;

/// <summary>Le vent emporte un chapeau, et quelqu'un court après (docs/METEO.md, partie 2). Un seul à la fois, près du joueur. Ajouté tout seul.</summary>
[AddComponentMenu("")]
[DefaultExecutionOrder(-25)] // avant PedestrianAI
public class ChapeauEnvole : MonoBehaviour
{
    public static ChapeauEnvole EnCours { get; private set; }
    /// <summary>Chapeaux rattrapés (essais).</summary>
    public static int Rattrapes { get; private set; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() { EnCours = null; Rattrapes = 0; feutre = null; forme = null; }
    private static Material feutre;
    private static Mesh forme;

    private PedestrianAI ia;
    private CorpsPNJ corps;
    private Transform chapeau;
    private Vector3 vitesse;
    private float debut, tete, sol;
    private bool remis;
    public Vector3 Place => chapeau != null ? chapeau.position : transform.position;

    /// <summary>Un adulte, dehors, entre 5 et 25 m.</summary>
    public static bool Lancer(Vector3 joueur)
    {
        if (EnCours != null) return false;
        foreach (var a in PedestrianAI.All)
        {
            if (a == null || a.CurrentState is not (PedestrianAI.State.Walking or PedestrianAI.State.Idle) || a.TryGetComponent<Reconnaissance>(out _) || !a.TryGetComponent<CorpsPNJ>(out var c) || !c.Valide || !c.Debout || c.Squelette.Tete == null) continue;
            if (a.TryGetComponent<PassantMeteo>(out var p) && p.Actuelle is PassantMeteo.Phase.VaSAbriter or PassantMeteo.Phase.Abrite) continue;
            float d = (a.transform.position - joueur).sqrMagnitude;
            if (d is < 25f or > 625f || VentMeteo.Coupe(a.transform.position + Vector3.up * 1.6f)) continue;
            var x = a.gameObject.AddComponent<ChapeauEnvole>();
            (x.ia, x.corps) = (a, c);
            return true;
        }
        return false;
    }

    private void Awake() => EnCours = this; // tout de suite : jamais deux chapeaux dans la même image
    private void Start()
    {
        debut = Time.time;
        if (forme == null) forme = Tourner();
        if (feutre == null) feutre = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.24f, 0.19f, 0.15f), hideFlags = HideFlags.HideAndDontSave };
        feutre.SetFloat("_Smoothness", 0.05f);
        var o = new GameObject("Chapeau");
        o.AddComponent<MeshFilter>().sharedMesh = forme;
        o.AddComponent<MeshRenderer>().sharedMaterial = feutre;
        chapeau = o.transform;
        chapeau.position = corps.Squelette.Tete.position + Vector3.up * 0.2f;
        vitesse = VentMeteo.Souffle * 0.25f + Vector3.up * 1.8f;
    }
    private void OnDestroy() { if (EnCours == this) EnCours = null; if (chapeau != null) { if (remis) Destroy(chapeau.gameObject); else chapeau.gameObject.AddComponent<ObjetOublie>(); } }

    private void Update()
    {
        if (chapeau == null || ia.CurrentState is not (PedestrianAI.State.Walking or PedestrianAI.State.Idle) || Time.time - debut > 25f && !remis) { Destroy(this); return; }
        if (remis) { if (Time.time - debut > 30f && !PedestrianSpawner.VuParLeJoueur(chapeau.position, transform)) Destroy(this); return; } // il le garde sur la tête tant qu'on le voit
        Rouler();
        // Une seconde de surprise, puis il court
        if (Time.time - debut < 0.8f) { ia.Prendre(); return; }
        if (!ia.Aller(chapeau.position, 3.6f, 0.55f) || chapeau.position.y > transform.position.y + 1f) return;
        remis = true; debut = Time.time; Rattrapes++;
        chapeau.SetParent(corps.Squelette.Tete, true);
    }

    // Il vole, puis roule sur la tranche ; il s'arrête de lui-même : on finit toujours par le rattraper
    private void Rouler()
    {
        float dt = Time.deltaTime, t = Time.time - debut;
        Vector3 vent = VentMeteo.Coupe(chapeau.position + Vector3.up * 0.3f) ? Vector3.zero : VentMeteo.Souffle * Mathf.Lerp(0.22f, 0f, (t - 3f) / 5f);
        Vector3 p = chapeau.position, h = Vector3.MoveTowards(new Vector3(vitesse.x, 0f, vitesse.z), vent, 5f * dt);
        if (Physics.Raycast(p + Vector3.up * 0.5f, Vector3.down, out var s, 6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && s.collider.GetComponentInParent<PedestrianAI>() == null) sol = s.point.y;
        else if (t < 0.1f) sol = transform.position.y;
        bool pose = p.y <= sol + 0.13f && vitesse.y <= 0f;
        vitesse = new Vector3(h.x, pose ? 0f : vitesse.y - 5f * dt, h.z);
        Vector3 pas = vitesse * dt;
        if (h.sqrMagnitude > 0.01f && Physics.Raycast(p, h.normalized, h.magnitude * dt + 0.2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) pas.x = pas.z = 0f;
        p += pas; p.y = Mathf.Max(p.y, sol + (h.magnitude > 0.4f ? 0.13f : 0.02f));
        tete += h.magnitude * dt / 0.14f * Mathf.Rad2Deg;
        Quaternion voulu = h.magnitude > 0.4f ? Quaternion.LookRotation(h.normalized) * Quaternion.Euler(tete, 0f, 0f) * Quaternion.Euler(0f, 0f, 90f) : Quaternion.identity;
        chapeau.SetPositionAndRotation(p, h.magnitude > 0.4f && pose ? voulu : Quaternion.Slerp(chapeau.rotation, voulu, 6f * dt));
    }

    private void LateUpdate()
    {
        if (!remis || chapeau == null) return;
        var s = corps.Squelette;
        chapeau.rotation = s.Tete.rotation * Quaternion.Inverse(s.ReposTete);
        chapeau.position = Vector3.MoveTowards(chapeau.position, s.Tete.position + chapeau.up * 0.15f + chapeau.forward * 0.035f, 3f * Time.deltaTime);
    }

    // Un chapeau rond, tourné comme un pot : le bord, la bande, le dessus
    private static Mesh Tourner()
    {
        Vector2[] profil = { new Vector2(0.104f, 0f), new Vector2(0.16f, 0.006f), new Vector2(0.16f, 0.012f), new Vector2(0.108f, 0.012f), new Vector2(0.104f, 0.075f), new Vector2(0.086f, 0.11f), new Vector2(0.03f, 0.106f), new Vector2(0f, 0.105f) };
        const int N = 20;
        var p = new Vector3[profil.Length * (N + 1)]; var t = new int[(profil.Length - 1) * N * 6];
        for (int i = 0; i < profil.Length; i++) for (int k = 0; k <= N; k++) { float a = k * Mathf.PI * 2f / N; p[i * (N + 1) + k] = new Vector3(Mathf.Sin(a) * profil[i].x, profil[i].y, Mathf.Cos(a) * profil[i].x * 1.12f); }
        for (int i = 0, f = 0; i < profil.Length - 1; i++) for (int k = 0; k < N; k++, f += 6) { int a = i * (N + 1) + k, b = a + N + 1; (t[f], t[f + 1], t[f + 2], t[f + 3], t[f + 4], t[f + 5]) = (a, a + 1, b, a + 1, b + 1, b); }
        var m = new Mesh { name = "Chapeau", vertices = p, triangles = t, hideFlags = HideFlags.HideAndDontSave };
        m.RecalculateNormals();
        return m;
    }
}
