using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Aide pour les essais : dessine par-dessus l'image les zones du corps, le cœur, le foie et le trajet des 5 dernières balles.
/// S'allume dans le panneau de test (F4). Éteint, il ne coûte rien.
/// </summary>
[AddComponentMenu("")] // créé tout seul
public class DessinBlessures : MonoBehaviour
{
    private const int Trajets = 5;
    private static DessinBlessures instance;
    private static readonly List<(Vector3 depart, Vector3 point, Vector3 fin)> balles = new List<(Vector3, Vector3, Vector3)>();
    private Material trait;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Vider() { instance = null; balles.Clear(); }

    public static bool Actif
    {
        get => instance != null && instance.enabled;
        set
        {
            if (instance == null) { if (!value) return; instance = new GameObject("Dessin des blessures").AddComponent<DessinBlessures>(); }
            instance.enabled = value;
        }
    }

    /// <summary>Garde le trajet d'une balle : départ, point d'entrée, et 30 cm plus loin dans le corps.</summary>
    public static void Noter(in ImpactBalle i)
    {
        if (balles.Count >= Trajets) balles.RemoveAt(0);
        balles.Add((i.point - i.direction.normalized * Mathf.Min(i.distance, 30f), i.point, i.point + i.direction.normalized * ReglagesZones.ParDefaut.formes.profondeur));
    }

    private void OnEnable() => RenderPipelineManager.endCameraRendering += Dessiner;
    private void OnDisable() => RenderPipelineManager.endCameraRendering -= Dessiner;
    private void OnDestroy() { if (trait != null) Destroy(trait); }

    private static Color Couleur(ZoneDuCorps z) => CalculImpact.Rang(z) switch
    {
        <= 2 => new Color(1f, 0.15f, 0.1f), 3 or 4 => new Color(1f, 0.5f, 0.1f), 5 => new Color(1f, 0.8f, 0.2f), 6 or 7 => new Color(0.8f, 1f, 0.3f), 8 or 9 => new Color(0.3f, 1f, 0.5f), 10 => new Color(1f, 0.3f, 1f), _ => new Color(0.3f, 0.8f, 1f),
    };

    private void Dessiner(ScriptableRenderContext contexte, Camera cam)
    {
        if (cam.cameraType is not (CameraType.Game or CameraType.SceneView)) return;
        if (trait == null)
        {
            var s = Shader.Find("Hidden/Internal-Colored");
            if (s == null) { enabled = false; return; }
            trait = new Material(s) { hideFlags = HideFlags.HideAndDontSave };
            trait.SetInt("_ZTest", (int)CompareFunction.Always);
            trait.SetInt("_ZWrite", 0);
            trait.SetInt("_Cull", 0);
        }
        // La caméra dessine peut-être dans une image (photo) et pas à l'écran
        var avant = RenderTexture.active;
        if (cam.targetTexture != null) Graphics.SetRenderTarget(cam.targetTexture);
        trait.SetPass(0);
        GL.PushMatrix();
        GL.LoadProjectionMatrix(cam.projectionMatrix);
        GL.modelview = cam.worldToCameraMatrix;
        GL.Begin(GL.LINES);
        Vector3 oeil = cam.transform.position;
        foreach (var c in ZonesDuCorps.Tous)
        {
            if (c == null || (c.transform.position - oeil).sqrMagnitude > 900f) continue;
            foreach (var z in c.Zones)
            {
                if (z == null) continue;
                z.Forme(out Vector3 a, out Vector3 b, out float r);
                GL.Color(Couleur(z.zone));
                Capsule(a, b, r, oeil);
            }
            if (!c.TryGetComponent<Organes>(out var o)) continue;
            GL.Color(Color.red);
            var (coeur, rayon) = o.Coeur();
            Ellipse(coeur, cam.transform.right * rayon, cam.transform.up * rayon);
            GL.Color(new Color(0.6f, 0.2f, 0.1f));
            var (foie, q, demi) = o.Foie();
            Ellipse(foie, q * Vector3.right * demi.x, q * Vector3.up * demi.y);
            Ellipse(foie, q * Vector3.forward * demi.z, q * Vector3.up * demi.y);
        }
        // Son pied va là, sa main ici : le point de rattrapage, la plaie pressée, l'appui trouvé
        foreach (var c in ZonesDuCorps.Tous)
        {
            if (c == null || (c.transform.position - oeil).sqrMagnitude > 900f) continue;
            if (c.TryGetComponent<Rattrapage>(out var pas) && pas.EnCours)
            {
                GL.Color(Color.cyan);
                Ellipse(pas.Point + Vector3.up * 0.02f, Vector3.right * 0.12f, Vector3.forward * 0.12f);
                GL.Vertex(c.transform.position + Vector3.up * 0.02f); GL.Vertex(pas.Point + Vector3.up * 0.02f);
            }
            if (c.TryGetComponent<MainPlaie>(out var main) && main.Plaie != null) { GL.Color(Color.magenta); Ellipse(main.Plaie.Point, cam.transform.right * 0.04f, cam.transform.up * 0.04f); }
            if (c.TryGetComponent<AppuiDecor>(out var appui) && appui.Main >= 0)
            {
                GL.Color(appui.Tient ? Color.green : Color.white);
                Ellipse(appui.Point, cam.transform.right * 0.06f, cam.transform.up * 0.06f);
                GL.Vertex(appui.Point); GL.Vertex(appui.Point + appui.Normale * 0.25f);
            }
        }
        foreach (var (depart, point, fin) in balles)
        {
            GL.Color(new Color(1f, 1f, 0.4f)); GL.Vertex(depart); GL.Vertex(point);
            GL.Color(Color.red); GL.Vertex(point); GL.Vertex(fin);
        }
        GL.End();
        GL.PopMatrix();
        if (cam.targetTexture != null) RenderTexture.active = avant;
    }

    // Le contour d'une capsule vu de la caméra : deux ronds et deux traits
    private static void Capsule(Vector3 a, Vector3 b, float r, Vector3 oeil)
    {
        Vector3 vue = ((a + b) * 0.5f - oeil).normalized, axe = b - a;
        Vector3 cote = Vector3.Cross(vue, axe.sqrMagnitude > 1e-6f ? axe.normalized : Vector3.up);
        cote = cote.sqrMagnitude > 1e-4f ? cote.normalized : Vector3.right;
        Vector3 haut = Vector3.Cross(cote, vue).normalized;
        Ellipse(a, cote * r, haut * r);
        if (axe.sqrMagnitude < 1e-6f) return;
        Ellipse(b, cote * r, haut * r);
        GL.Vertex(a + cote * r); GL.Vertex(b + cote * r);
        GL.Vertex(a - cote * r); GL.Vertex(b - cote * r);
    }

    private static void Ellipse(Vector3 centre, Vector3 x, Vector3 y)
    {
        const int n = 20;
        for (int i = 0; i < n; i++)
            for (int k = 0; k < 2; k++)
            {
                float t = (i + k) * Mathf.PI * 2f / n;
                GL.Vertex(centre + x * Mathf.Cos(t) + y * Mathf.Sin(t));
            }
    }
}
