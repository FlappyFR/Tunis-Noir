using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Les rayons visibles (docs/LUMIERE.md, partie 7) : des cônes transparents, douze au plus, qu'on doit deviner. Ils s'effacent près de l'œil et contre les murs, et grossissent dans la brume ou le sable.
/// </summary>
[DefaultExecutionOrder(180)] // après les lampes et les phares
[AddComponentMenu("")] // créé tout seul
public class ConesDeLumiere : MonoBehaviour
{
    public const float Plafond = 0.15f;
    public static bool Actif { get; set; } = true;
    public static int Nombre { get; private set; }
    /// <summary>Le plus fort à cette image (essais).</summary>
    public static float PlusFort { get; private set; }
    private static readonly List<Cone> demandes = new List<Cone>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() { Actif = true; demandes.Clear(); Nombre = 0; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)] private static void Creer() => DontDestroyOnLoad(new GameObject("Cônes de lumière").AddComponent<ConesDeLumiere>().gameObject);

    private struct Cone { public Matrix4x4 place; public Color couleur; public float force, note, bout; }
    private Mesh mesh; private Material matiere; private MaterialPropertyBlock bloc;
    private static readonly int CouleurId = Shader.PropertyToID("_Couleur"), FormeId = Shader.PropertyToID("_Forme");

    /// <summary>À redemander à chaque image. debut et fin : rayons aux deux bouts, en mètres. force : de 0,05 à 0,15.</summary>
    public static void Ajouter(Vector3 place, Quaternion sens, float longueur, float debut, float fin, Color couleur, float force, float interet = 1f, bool auLoin = false)
    {
        if (!Actif || force <= 0.002f) return;
        var cam = OeilDuJoueur.Camera; if (cam == null) return;
        float loin = Vector3.Distance(cam.transform.position, place); if (loin > 90f && !auLoin) return;
        demandes.Add(new Cone { place = Matrix4x4.TRS(place, sens, new Vector3(fin, fin, longueur)), couleur = couleur, force = Mathf.Min(force, Plafond), note = interet * force / (8f + loin), bout = debut / Mathf.Max(0.01f, fin) });
    }

    private void Awake()
    {
        bloc = new MaterialPropertyBlock(); matiere = new Material(Resources.Load<Shader>("Lumiere/Cone"));
        const int n = 28; var p = new Vector3[n * 2]; var t = new int[n * 6];
        for (int i = 0; i < n; i++)
        {
            float a = i * Mathf.PI * 2f / n; p[i] = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f); p[i + n] = p[i] + Vector3.forward;
            int j = (i + 1) % n, k = i * 6; (t[k], t[k + 1], t[k + 2], t[k + 3], t[k + 4], t[k + 5]) = (i, i + n, j, j, i + n, j + n);
        }
        mesh = new Mesh { name = "Cône", vertices = p, triangles = t, bounds = new Bounds(Vector3.forward * 0.5f, new Vector3(2f, 2f, 1f)) };
    }
    private void OnDestroy() { Destroy(mesh); Destroy(matiere); }

    private void LateUpdate()
    {
        demandes.Sort((a, b) => b.note.CompareTo(a.note));
        Nombre = Mathf.Min(demandes.Count, LumiereDuJeu.Qualite.cones); PlusFort = 0f;
        for (int i = 0; i < Nombre; i++)
        {
            var c = demandes[i]; PlusFort = Mathf.Max(PlusFort, c.force);
            bloc.SetVector(CouleurId, c.couleur.linear * c.force); bloc.SetVector(FormeId, new Vector4(c.bout, 0f, 0f, 0f));
            Graphics.RenderMesh(new RenderParams(matiere) { matProps = bloc, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false, worldBounds = new Bounds(c.place.GetPosition(), Vector3.one * Mathf.Max(100f, c.place.lossyScale.z * 2f)) }, mesh, 0, c.place);
        }
        demandes.Clear();
    }

    /// <summary>L'air chargé rend les rayons plus visibles : 1 par temps clair, jusqu'à 3.</summary>
    public static float Air { get { if (!Meteo.Actif) return 1f; var e = Meteo.Etat; return 1f + 2f * Mathf.Clamp01(Mathf.Max(e.brume, e.poussiere, e.pluie / 30f)); } }
}
