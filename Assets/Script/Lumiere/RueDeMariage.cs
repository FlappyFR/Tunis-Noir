using System.Collections.Generic;
using UnityEngine;

/// <summary>Une rue de mariage (docs/LUMIERE.md, partie 10) : des guirlandes au-dessus de la chaussée, et une seule vraie lumière chaude tous les dix mètres. À poser au milieu de la rue, l'avant le long d'elle.</summary>
public class RueDeMariage : MonoBehaviour
{
    public float longueur = 40f, largeur = 9f, hauteur = 5f;
    [Tooltip("Vide : une lumière chaude, du soir au matin.")] public FicheLampe lampe;
    private FicheLampe aElle;
    private readonly List<LampeVille> lampes = new List<LampeVille>(); private Mesh mesh; private Material matiere; private GameObject fil;
    public int Lampes => lampes.Count;

    private void OnEnable()
    {
        if (lampe == null) { lampe = aElle = ScriptableObject.CreateInstance<FicheLampe>(); aElle.Regler(GenreDeLampe.Cafe); aElle.horaire = new Vector2(18f, 6f); }
        // Toutes les ampoules en un seul maillage, qui brille sans éclairer
        var p = new List<Vector3>(); var t = new List<int>(); const int n = 14;
        for (float z = 0f; z <= longueur; z += 2.5f) for (int i = 0; i <= n; i++)
        {
            float x = (i / (float)n - 0.5f) * largeur, u = i / (float)n * 2f - 1f; Vector3 c = new Vector3(x, hauteur - (1f - u * u) * 0.7f, z - longueur * 0.5f); int k = p.Count; const float r = 0.045f;
            p.Add(c + Vector3.up * r); p.Add(c + Vector3.down * r); p.Add(c + Vector3.right * r); p.Add(c + Vector3.forward * r); p.Add(c + Vector3.left * r); p.Add(c + Vector3.back * r);
            for (int f = 0; f < 4; f++) { int a = k + 2 + f, b = k + 2 + (f + 1) % 4; t.Add(k); t.Add(b); t.Add(a); t.Add(k + 1); t.Add(a); t.Add(b); }
        }
        mesh = new Mesh { name = "Guirlandes", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; mesh.SetVertices(p); mesh.SetTriangles(t, 0); mesh.RecalculateBounds();
        matiere = new Material(Shader.Find("Universal Render Pipeline/Unlit")); matiere.SetColor("_BaseColor", new Color(3f, 1.9f, 0.8f));
        fil = new GameObject("Guirlandes"); fil.transform.SetParent(transform, false); fil.AddComponent<MeshFilter>().sharedMesh = mesh; var m = fil.AddComponent<MeshRenderer>(); (m.sharedMaterial, m.shadowCastingMode) = (matiere, UnityEngine.Rendering.ShadowCastingMode.Off);
        for (float z = 5f; z < longueur; z += 10f)
        {
            var o = new GameObject("Lampe de mariage"); o.SetActive(false); o.transform.SetParent(transform, false); o.transform.SetLocalPositionAndRotation(new Vector3(0f, hauteur - 0.75f, z - longueur * 0.5f), Quaternion.Euler(90f, 0f, 0f));
            var l = o.AddComponent<LampeVille>(); l.fiche = lampe; o.SetActive(true); lampes.Add(l);
        }
    }
    private void OnDestroy() { if (aElle != null) Destroy(aElle); }
    private void OnDisable() { foreach (var l in lampes) if (l != null) Destroy(l.gameObject); lampes.Clear(); Destroy(fil); Destroy(mesh); Destroy(matiere); }
}
