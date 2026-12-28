using UnityEngine;

/// <summary>Un tissu noué sur le nez et la bouche, tant que dure le vent de sable (docs/METEO.md, partie 2). Joueur et passants à moins de 30 m. Ajouté et retiré tout seul.</summary>
[AddComponentMenu("")]
[DefaultExecutionOrder(60)]
public class TissuVisage : MonoBehaviour
{
    /// <summary>Combien de personnes en portent un.</summary>
    public static int Portes { get; private set; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() { Portes = 0; forme = null; tissus = null; prochain = 0f; }
    private static readonly Color[] teintes = { new Color(0.82f, 0.78f, 0.70f), new Color(0.52f, 0.12f, 0.10f), new Color(0.16f, 0.22f, 0.34f), new Color(0.20f, 0.20f, 0.20f), new Color(0.42f, 0.36f, 0.22f) };
    private static Material[] tissus;
    private static Mesh forme;
    private static float prochain;

    private Squelette os;
    private Transform tissu;

    internal static void Distribuer(bool oui)
    {
        if (Time.time < prochain) return;
        prochain = Time.time + 0.5f;
        var j = JoueurDansLaRue.Lire();
        if (j.existe) Mettre(j.racine.gameObject, oui && !j.enVoiture && !SonMeteo.Interieur, 3);
        foreach (var c in CorpsPNJ.Tous) if (c != null && c.Valide) Mettre(c.gameObject, oui && OeilDuJoueur.Pres(c.transform.position, 30f), c.GetEntityId().GetHashCode());
    }
    private static void Mettre(GameObject o, bool oui, int graine)
    {
        bool deja = o.TryGetComponent<TissuVisage>(out var t);
        if (deja == oui) return;
        if (!oui) { Destroy(t); return; }
        t = o.AddComponent<TissuVisage>();
        t.Nouer(Mathf.Abs(graine % teintes.Length));
    }

    private void Nouer(int teinte)
    {
        os = GetComponentInChildren<Squelette>();
        if (os == null || !os.Valide || os.Tete == null) return;
        if (forme == null) forme = Tisser();
        if (tissus == null) tissus = System.Array.ConvertAll(teintes, c => { var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = c, hideFlags = HideFlags.HideAndDontSave }; m.SetFloat("_Smoothness", 0.02f); m.SetFloat("_Cull", 0f); m.doubleSidedGI = true; return m; });
        tissu = new GameObject("Tissu").transform;
        tissu.SetParent(os.Tete, false);
        tissu.gameObject.AddComponent<MeshFilter>().sharedMesh = forme;
        tissu.gameObject.AddComponent<MeshRenderer>().sharedMaterial = tissus[teinte];
        // Droit devant en pose en T, puis il suit la tête
        tissu.localRotation = Quaternion.Inverse(os.ReposTete);
        Vector3 s = os.Tete.lossyScale; tissu.localScale = new Vector3(1f / s.x, 1f / s.y, 1f / s.z);
    }
    private void OnEnable() => Portes++;
    private void OnDisable() { Portes--; if (tissu != null) Destroy(tissu.gameObject); }

    // Une bande plus haute devant que derrière, qui descend en pointe sur la gorge
    private static Mesh Tisser()
    {
        const int N = 32, L = 5;
        var p = new Vector3[(N + 1) * (L + 1)]; var t = new int[N * L * 6];
        for (int k = 0; k <= N; k++)
        {
            float a = k * Mathf.PI * 2f / N, devant = Mathf.Cos(a) * 0.5f + 0.5f;
            float haut = Mathf.Lerp(0.085f, 0.128f, devant * devant), bas = Mathf.Lerp(0.015f, -0.055f, Mathf.Pow(devant, 3f));
            for (int l = 0; l <= L; l++)
            {
                float v = l / (float)L, y = Mathf.Lerp(haut, bas, v), serre = Mathf.Lerp(1f, 0.80f, v * v) + 0.02f * Mathf.Sin(a * 9f + v * 5f) * v;
                p[k * (L + 1) + l] = new Vector3(Mathf.Sin(a) * 0.094f * Mathf.Lerp(serre, 1f, devant * 0.7f), y, 0.030f + Mathf.Cos(a) * (0.122f + 0.022f * Mathf.Pow(devant, 6f)) * Mathf.Lerp(serre, 1f, devant * 0.7f));
            }
        }
        for (int k = 0, f = 0; k < N; k++) for (int l = 0; l < L; l++, f += 6) { int a = k * (L + 1) + l, b = a + L + 1; (t[f], t[f + 1], t[f + 2], t[f + 3], t[f + 4], t[f + 5]) = (a, a + 1, b, b, a + 1, b + 1); }
        var m = new Mesh { name = "Tissu", vertices = p, triangles = t, hideFlags = HideFlags.HideAndDontSave };
        m.RecalculateNormals();
        return m;
    }
}
