using UnityEngine;

/// <summary>
/// La poignée au-dessus de la portière passager. Le modèle n'en a pas : une petite anse en plastique est fabriquée ici, dans la couleur du plafond.
/// Placée une fois par PassagerVoiture. Remplaçable par un vrai objet : il suffit de donner ce contact dans la fiche du véhicule.
/// </summary>
[DisallowMultipleComponent]
public class PoigneeDuToit : MonoBehaviour
{
    // Milieu de l'anse, côté droit, repère de la voiture au repos
    private static readonly Vector3 Milieu = new Vector3(0.565f, 1.205f, -0.10f);
    private const float Longueur = 0.17f, Creux = 0.034f, Epaisseur = 0.0085f;
    private Transform anse;

    public static PoigneeDuToit De(Habitacle h) => h.TryGetComponent(out PoigneeDuToit p) ? p : h.gameObject.AddComponent<PoigneeDuToit>();

    /// <summary>Où passe la barre, dans le repère de la voiture.</summary>
    public Vector3 Barre => Milieu;

    private void Awake()
    {
        var o = new GameObject("Poignée du toit", typeof(MeshFilter), typeof(MeshRenderer));
        anse = o.transform;
        anse.SetParent(transform, false);
        anse.localPosition = Milieu;
        o.GetComponent<MeshFilter>().sharedMesh = Fabriquer();
        o.GetComponent<MeshRenderer>().sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Poignée du toit", color = new Color(0.36f, 0.35f, 0.33f) };
    }

    // Un tube qui part du plafond, longe la portière et y retourne
    private static Mesh Fabriquer()
    {
        const int pas = 22, tour = 8;
        var points = new Vector3[(pas + 1) * tour];
        var faces = new int[pas * tour * 6];
        for (int i = 0; i <= pas; i++)
        {
            float u = i / (float)pas * 2f - 1f;                             // -1 à 1, d'arrière en avant
            float monte = Mathf.Pow(Mathf.Abs(u), 5f);                      // droite au milieu, puis elle rejoint le plafond
            Vector3 c = new Vector3(monte * 0.016f, monte * Creux, u * Longueur * 0.5f);
            Vector3 suite = new Vector3(Mathf.Pow(Mathf.Abs(u + 0.02f), 5f) * 0.016f, Mathf.Pow(Mathf.Abs(u + 0.02f), 5f) * Creux, (u + 0.02f) * Longueur * 0.5f);
            Quaternion r = Quaternion.LookRotation(suite - c, Vector3.up);
            float e = Epaisseur * Mathf.Lerp(1f, 1.5f, monte);
            for (int k = 0; k < tour; k++)
            {
                float a = k * Mathf.PI * 2f / tour;
                points[i * tour + k] = c + r * new Vector3(Mathf.Cos(a) * e * 1.25f, Mathf.Sin(a) * e * 0.8f, 0f);
                if (i == pas) continue;
                int f = (i * tour + k) * 6, n = (k + 1) % tour;
                faces[f] = i * tour + k; faces[f + 1] = i * tour + n; faces[f + 2] = (i + 1) * tour + k;
                faces[f + 3] = i * tour + n; faces[f + 4] = (i + 1) * tour + n; faces[f + 5] = (i + 1) * tour + k;
            }
        }
        var m = new Mesh { name = "Poignée du toit", vertices = points, triangles = faces };
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }
}
