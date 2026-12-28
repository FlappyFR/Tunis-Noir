using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// L'objet parapluie (docs/METEO.md, partie 9), pliant : manche, tige, huit baleines, toile. Origine au milieu de la poignée, la tige vers +Y.
/// Il s'ouvre et se retourne par des formes calculées une seule fois, partagées par tous les parapluies.
/// </summary>
[DisallowMultipleComponent]
public class ModeleParapluie : MonoBehaviour
{
    public const float Rayon = 0.52f, Tige = 0.76f, Epaisseur = 0.016f;
    /// <summary>Hauteur du milieu de la toile ouverte au-dessus de la poignée, en mètres.</summary>
    public const float MilieuDeLaToile = Tige - 0.12f;
    /// <summary>Noir, bleu marine, rouge vif.</summary>
    public static readonly Color[] Couleurs = { new Color(0.035f, 0.035f, 0.04f), new Color(0.05f, 0.09f, 0.20f), new Color(0.72f, 0.06f, 0.05f) };
    private const int Pas = 12;

    private static readonly Mesh[] ouvre = new Mesh[Pas + 1], retourne = new Mesh[Pas + 1];
    private static Material[] toiles;
    private static Material metal, bois;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Vider() { System.Array.Clear(ouvre, 0, ouvre.Length); System.Array.Clear(retourne, 0, retourne.Length); toiles = null; metal = bois = null; }

    /// <summary>0 = plié, 1 = ouvert.</summary>
    public float Ouverture { get; private set; }
    /// <summary>0 = normal, 1 = la toile est passée de l'autre côté.</summary>
    public float Retourne { get; private set; }
    public int Couleur { get; private set; }
    /// <summary>Milieu de la toile, dans le monde.</summary>
    public Vector3 Toile => transform.position + transform.up * Mathf.Lerp(0.2f, MilieuDeLaToile, Ouverture);

    private MeshFilter filtre;
    private Mesh montre;

    public static ModeleParapluie Creer(int couleur)
    {
        if (toiles == null)
        {
            toiles = System.Array.ConvertAll(Couleurs, c => Matiere(c, 0.3f, 0f));
            metal = Matiere(new Color(0.55f, 0.56f, 0.58f), 0.6f, 0.8f); bois = Matiere(new Color(0.06f, 0.05f, 0.05f), 0.35f, 0f);
        }
        var m = new GameObject("Parapluie").AddComponent<ModeleParapluie>();
        m.Couleur = Mathf.Clamp(couleur, 0, Couleurs.Length - 1);
        m.filtre = m.gameObject.AddComponent<MeshFilter>();
        m.gameObject.AddComponent<MeshRenderer>().sharedMaterials = new[] { toiles[m.Couleur], metal, bois };
        m.Former(0f, 0f);
        return m;
    }
    private static Material Matiere(Color c, float lisse, float metallique)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = c, hideFlags = HideFlags.HideAndDontSave };
        m.SetFloat("_Smoothness", lisse); m.SetFloat("_Metallic", metallique);
        return m;
    }

    public void Former(float ouverture, float retour)
    {
        (Ouverture, Retourne) = (Mathf.Clamp01(ouverture), Mathf.Clamp01(retour));
        int i = Mathf.RoundToInt((Retourne > 0f ? Retourne : Ouverture) * Pas);
        var liste = Retourne > 0f ? retourne : ouvre;
        if (liste[i] == null) liste[i] = Batir(Retourne > 0f ? 1f : i / (float)Pas, Retourne > 0f ? i / (float)Pas : 0f);
        if (montre != liste[i]) filtre.sharedMesh = montre = liste[i];
    }

    // ------------------------------------------------------------------
    // La forme
    // ------------------------------------------------------------------

    private const int Baleines = 8, Colonnes = 32, Anneaux = 7;

    // Un point de la toile. s : 0 au sommet, 1 au bord ; k : la colonne (une sur quatre suit une baleine)
    private static Vector3 Point(int k, float s, float o, float r, float haut)
    {
        const float Arc = 0.78f;
        float a = k * Mathf.PI * 2f / Colonnes, creux = Mathf.Sin((k % 4) * Mathf.PI / 4f);
        float loin = Rayon * Mathf.Sin(s * Arc) / Mathf.Sin(Arc) * (1f - 0.075f * creux * s), bas = Rayon * (1f - Mathf.Cos(s * Arc)) / Mathf.Sin(Arc) - 0.018f * creux * s;
        float serre = (0.013f + 0.014f * Mathf.Sin(s * Mathf.PI * 0.8f)) * (1f - 0.35f * creux), long_ = 0.17f * s;
        (loin, bas) = (Mathf.Lerp(serre, loin, o), Mathf.Lerp(long_, bas, o));
        // Retourné : en corolle, les baleines tordues chacune à sa façon
        float tordu = Mathf.Sin((k / 4 % Baleines) * 2.4f + 1f);
        (loin, bas) = (Mathf.Lerp(loin, Rayon * (0.80f + 0.08f * tordu) * Mathf.Pow(s, 0.8f) * (1f - 0.12f * creux * s), r), Mathf.Lerp(bas, -(0.30f + 0.06f * tordu) * Mathf.Pow(s, 1.5f) + 0.03f * creux * s, r));
        return new Vector3(Mathf.Sin(a) * loin, haut - bas, Mathf.Cos(a) * loin);
    }

    private static Mesh Batir(float o, float r)
    {
        float haut = Mathf.Lerp(0.24f, Tige, o);
        var p = new List<Vector3>(); var toile = new List<int>(); var fer = new List<int>(); var manche = new List<int>();
        // La toile, dessus puis dessous
        for (int face = 0; face < 2; face++)
        {
            int debut = p.Count;
            for (int i = 0; i <= Anneaux; i++) for (int k = 0; k < Colonnes; k++) p.Add(Point(k, i / (float)Anneaux, o, r, haut) - Vector3.up * (face * 0.0015f));
            for (int i = 0; i < Anneaux; i++)
                for (int k = 0; k < Colonnes; k++)
                {
                    int a = debut + i * Colonnes + k, b = debut + i * Colonnes + (k + 1) % Colonnes, c = a + Colonnes, d = b + Colonnes;
                    if (face == 0) toile.AddRange(new[] { a, d, b, a, c, d }); else toile.AddRange(new[] { a, b, d, a, d, c });
                }
        }
        // La tige, la pointe, les baleines et leurs bras
        Tube(p, fer, new Vector3(0f, 0.05f, 0f), new Vector3(0f, haut, 0f), 0.0048f, 6);
        Tube(p, fer, new Vector3(0f, haut - 0.004f, 0f), new Vector3(0f, haut + 0.035f, 0f), 0.0042f, 6);
        float curseur = haut - Mathf.Lerp(0.16f, 0.21f, o) + 0.12f * r;
        for (int b = 0; b < Baleines; b++)
        {
            Vector3 avant = Point(b * 4, 0f, o, r, haut) + Vector3.down * 0.005f;
            for (int i = 1; i <= 4; i++) { Vector3 ici = Point(b * 4, i / 4f, o, r, haut) + Vector3.down * 0.005f; Tube(p, fer, avant, ici, 0.0017f, 3); avant = ici; }
            Tube(p, fer, new Vector3(0f, curseur, 0f), Point(b * 4, 0.48f, o, r, haut) + Vector3.down * 0.006f, 0.0015f, 3);
        }
        Tube(p, fer, new Vector3(0f, curseur - 0.02f, 0f), new Vector3(0f, curseur + 0.012f, 0f), 0.009f, 8);
        // La poignée
        Tube(p, manche, new Vector3(0f, -0.056f, 0f), new Vector3(0f, 0.056f, 0f), Epaisseur, 12);
        Tube(p, manche, new Vector3(0f, -0.066f, 0f), new Vector3(0f, -0.054f, 0f), Epaisseur + 0.003f, 12);
        var m = new Mesh { name = "Parapluie", hideFlags = HideFlags.HideAndDontSave, subMeshCount = 3 };
        m.SetVertices(p); m.SetTriangles(toile, 0); m.SetTriangles(fer, 1); m.SetTriangles(manche, 2);
        m.RecalculateNormals(); m.RecalculateBounds();
        return m;
    }

    private static void Tube(List<Vector3> p, List<int> t, Vector3 a, Vector3 b, float rayon, int cotes)
    {
        Vector3 axe = (b - a).normalized, x = Vector3.Cross(axe, Mathf.Abs(axe.y) > 0.9f ? Vector3.right : Vector3.up).normalized, y = Vector3.Cross(axe, x);
        int n = p.Count;
        for (int bout = 0; bout < 2; bout++) for (int i = 0; i < cotes; i++) { float g = i * Mathf.PI * 2f / cotes; p.Add((bout == 0 ? a : b) + (x * Mathf.Cos(g) + y * Mathf.Sin(g)) * rayon); }
        for (int i = 0; i < cotes; i++) { int j = (i + 1) % cotes; t.AddRange(new[] { n + i, n + j, n + cotes + i, n + j, n + cotes + j, n + cotes + i }); }
        for (int i = 1; i < cotes - 1; i++) { t.AddRange(new[] { n, n + i + 1, n + i }); t.AddRange(new[] { n + cotes, n + cotes + i, n + cotes + i + 1 }); }
    }
}
