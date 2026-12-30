using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Un objet de moins de 30 cm ne projette plus d'ombre au-delà de 25 m (docs/LUMIERE.md, partie 3) : elle ne ferait qu'un point. La liste se fait au chargement de la scène ; ensuite, quelques objets relus par image.
/// </summary>
[DefaultExecutionOrder(200)]
[AddComponentMenu("")] // créé tout seul
public class PetitesOmbres : MonoBehaviour
{
    public const float Taille = 0.3f, Distance = 25f, Marge = 2f;
    private const int ParImage = 64;
    /// <summary>Faux : chacun retrouve son ombre.</summary>
    public static bool Actif { get; set; } = true;
    private static PetitesOmbres instance;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() { instance = null; Actif = true; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)] private static void Creer() { instance = new GameObject("Petites ombres").AddComponent<PetitesOmbres>(); DontDestroyOnLoad(instance.gameObject); }

    private struct Petit { public Renderer r; public ShadowCastingMode mode; public bool cachee; }
    private readonly List<Petit> petits = new List<Petit>();
    private int suivant;

    public static int Nombre => instance != null ? instance.petits.Count : 0;
    public static int Cachees { get { int n = 0; if (instance != null) foreach (var p in instance.petits) if (p.cachee && p.r != null) n++; return n; } }

    private void Awake() { SceneManager.sceneLoaded += Nouvelle; Lire(); }
    private void OnDestroy() => SceneManager.sceneLoaded -= Nouvelle;
    private void Nouvelle(Scene s, LoadSceneMode m) => Lire();

    /// <summary>Relit les objets de la scène.</summary>
    public void Lire()
    {
        for (int i = 0; i < petits.Count; i++) Montrer(i, true);
        petits.Clear();
        foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude))
        {
            if (r.shadowCastingMode is ShadowCastingMode.Off or ShadowCastingMode.ShadowsOnly) continue;
            Vector3 t = r.bounds.size;
            if (Mathf.Max(t.x, t.y, t.z) < Taille) petits.Add(new Petit { r = r, mode = r.shadowCastingMode });
        }
    }

    private void Update()
    {
        var cam = OeilDuJoueur.Camera;
        if (petits.Count == 0 || cam == null) return;
        Vector3 o = cam.transform.position;
        for (int n = Mathf.Min(ParImage, petits.Count); n > 0; n--)
        {
            suivant = (suivant + 1) % petits.Count;
            var p = petits[suivant];
            if (p.r == null) { petits[suivant] = petits[petits.Count - 1]; petits.RemoveAt(petits.Count - 1); if (petits.Count == 0) return; continue; }
            float d = Actif ? (p.r.transform.position - o).magnitude : 0f;
            if (!p.cachee && d > Distance + Marge) Montrer(suivant, false); else if (p.cachee && d < Distance) Montrer(suivant, true);
        }
    }

    private void Montrer(int i, bool oui)
    {
        var p = petits[i];
        if (p.r == null || p.cachee == !oui) return;
        p.cachee = !oui;
        p.r.shadowCastingMode = oui ? p.mode : ShadowCastingMode.Off;
        petits[i] = p;
    }
}
