using UnityEngine;

/// <summary>
/// Le chéhili qui arrive (docs/METEO.md, partie 2) : d'abord l'horizon qui jaunit au sud, puis un mur ocre qui avance rue par rue, puis on est dedans. Un seul rideau courbe, face au vent, dessiné derrière les immeubles.
/// </summary>
[AddComponentMenu("")] // créé tout seul
[DefaultExecutionOrder(340)]
public class MurDeSable : MonoBehaviour
{
    /// <summary>Le mur avance à cette vitesse, en m/s : environ 45 km/h.</summary>
    public const float Allure = 12.5f, Hauteur = 170f;
    /// <summary>Distance du mur, en mètres. Infini : aucun.</summary>
    public static float Distance { get; private set; } = float.PositiveInfinity;
    public static bool Montre => !float.IsInfinity(Distance);
    private static MurDeSable instance;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() { Distance = float.PositiveInfinity; instance = null; }

    internal static void Montrer()
    {
        if (instance == null) { instance = new GameObject("Mur de sable").AddComponent<MurDeSable>(); DontDestroyOnLoad(instance.gameObject); }
        instance.enabled = true;
    }

    private Material matiere;
    private MeshRenderer rendu;
    private static readonly int CouleurId = Shader.PropertyToID("_Couleur"), FormeId = Shader.PropertyToID("_Forme");
    private void OnDestroy() { if (matiere != null) Destroy(matiere); if (rendu != null) Destroy(rendu.GetComponent<MeshFilter>().sharedMesh); }

    private void LateUpdate()
    {
        float s = VentMeteo.SableDans;
        var cam = OeilDuJoueur.Camera;
        // Passé, il se fond dans la poussière en quelques secondes
        bool oui = Meteo.Actif && VentMeteo.Actif && cam != null && s > 0f && !float.IsInfinity(s) && s < 300f;
        Distance = oui ? s * Allure : float.PositiveInfinity;
        if (!oui) { if (rendu != null) rendu.enabled = false; enabled = false; return; }
        if (rendu == null) Preparer();
        rendu.enabled = true;
        // Au-delà de ce que voit la caméra, il est ramené plus près, à la même taille apparente
        float d = Mathf.Max(8f, Distance), montre = Mathf.Min(d, cam.farClipPlane * 0.7f), k = montre / d;
        Vector3 d0 = Meteo.Etat.poussiere > 0.02f ? Meteo.Etat.VersOu : Vector3.forward; // il vient toujours du sud
        transform.SetPositionAndRotation(new Vector3(cam.transform.position.x, cam.transform.position.y * (1f - k) - 6f * k, cam.transform.position.z), Quaternion.LookRotation(-d0));
        transform.localScale = new Vector3(montre, Hauteur * k, montre);
        Color c = Color.Lerp(new Color(0.030f, 0.019f, 0.010f), new Color(0.62f, 0.38f, 0.17f), CielMeteo.Actif && JourEtNuit.Actif ? CielMeteo.Clarte : 1f);
        c.a = VentMeteo.Annonce * EtatMeteo.Passage(6f, 60f, d);
        matiere.SetVector(CouleurId, c);
        matiere.SetVector(FormeId, new Vector4(d, Time.time, Hauteur, EtatMeteo.Passage(1000f, 2400f, d)));
    }

    private void Preparer()
    {
        const int N = 48; const float Moitie = 75f;
        var p = new Vector3[(N + 1) * 2]; var uv = new Vector2[p.Length]; var t = new int[N * 6];
        for (int i = 0; i <= N; i++)
        {
            float a = Mathf.Lerp(-Moitie, Moitie, i / (float)N) * Mathf.Deg2Rad;
            for (int j = 0; j < 2; j++) { p[i * 2 + j] = new Vector3(Mathf.Sin(a), j, Mathf.Cos(a)); uv[i * 2 + j] = new Vector2(a, j); }
        }
        for (int i = 0, f = 0; i < N; i++, f += 6) { int a = i * 2; (t[f], t[f + 1], t[f + 2], t[f + 3], t[f + 4], t[f + 5]) = (a, a + 1, a + 2, a + 2, a + 1, a + 3); }
        var m = new Mesh { name = "Mur de sable", vertices = p, uv = uv, triangles = t, bounds = new Bounds(Vector3.zero, Vector3.one * 4f) };
        matiere = new Material(Resources.Load<Shader>("Meteo/MurDeSable")) { hideFlags = HideFlags.HideAndDontSave };
        gameObject.AddComponent<MeshFilter>().sharedMesh = m;
        rendu = gameObject.AddComponent<MeshRenderer>();
        (rendu.sharedMaterial, rendu.shadowCastingMode, rendu.receiveShadows) = (matiere, UnityEngine.Rendering.ShadowCastingMode.Off, false);
    }
}
