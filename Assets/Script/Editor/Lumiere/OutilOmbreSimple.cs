using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Donne à un modèle une version simple qui ne sert qu'à son ombre (docs/LUMIERE.md, partie 12), prise dans sa version la plus légère. Balcons, stores et escaliers gardent la leur.
/// Les bâtiments de La Goulette n'en ont pas besoin : AffichageVille se sert déjà de leur volume.
/// </summary>
public static class OutilOmbreSimple
{
    public const int TrianglesMaximum = 500;
    public const float EcartMaximum = 0.15f;
    private const string Nom = "Ombre simple";
    private static readonly string[] gardent = { "balcon", "balcony", "store", "awning", "auvent", "escalier", "stair" };

    [MenuItem("Tunis Noir/Lumière/Créer l'ombre simple de la sélection")]
    private static void DeLaSelection() { foreach (var o in Selection.gameObjects) Debug.Log(Creer(o), o); }

    /// <summary>Rend une phrase : ce qui a été fait, ou pourquoi rien n'a été fait.</summary>
    public static string Creer(GameObject racine)
    {
        if (racine.transform.Find(Nom) != null) return racine.name + " : elle existe déjà";
        var tous = racine.GetComponentsInChildren<MeshRenderer>().Where(r => r.shadowCastingMode != ShadowCastingMode.Off && r.TryGetComponent<MeshFilter>(out var f) && f.sharedMesh != null && !gardent.Any(g => r.name.ToLowerInvariant().Contains(g))).ToArray();
        IEnumerable<Renderer> legers = tous;
        if (racine.TryGetComponent<LODGroup>(out var g)) { var l = g.GetLODs(); if (l.Length > 0) legers = l[l.Length - 1].renderers.Where(r => tous.Contains(r)); }
        var pieces = legers.Select(r => (r, m: r.GetComponent<MeshFilter>().sharedMesh)).ToArray();
        if (pieces.Length == 0) return racine.name + " : rien ne projette d'ombre";
        long triangles = pieces.Sum(p => Enumerable.Range(0, p.m.subMeshCount).Sum(i => (long)p.m.GetIndexCount(i)) / 3);
        if (triangles > TrianglesMaximum) return $"{racine.name} : la version la plus légère a {triangles} triangles, il en faut {TrianglesMaximum} au plus";
        float ecart = Ecart(tous.Select(r => (r.GetComponent<MeshFilter>().sharedMesh, r.localToWorldMatrix)), pieces.Select(p => (p.m, p.r.localToWorldMatrix)));
        if (ecart > EcartMaximum) return $"{racine.name} : la silhouette s'écarte de {ecart * 100f:0} cm, il en faut {EcartMaximum * 100f:0} au plus";
        var parent = new GameObject(Nom); Undo.RegisterCreatedObjectUndo(parent, "Ombre simple");
        parent.transform.SetParent(racine.transform, false);
        foreach (var (r, m) in pieces)
        {
            var o = new GameObject(r.name); o.transform.SetParent(parent.transform, false);
            o.transform.SetPositionAndRotation(r.transform.position, r.transform.rotation); o.transform.localScale = r.transform.lossyScale;
            o.AddComponent<MeshFilter>().sharedMesh = m;
            var q = o.AddComponent<MeshRenderer>(); q.sharedMaterials = r.sharedMaterials; q.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
        }
        Undo.RecordObjects(tous, "Ombre simple");
        foreach (var r in tous) r.shadowCastingMode = ShadowCastingMode.Off;
        return $"{racine.name} : ombre de {triangles} triangles, silhouette à {ecart * 100f:0} cm près";
    }

    /// <summary>De combien le bord des deux formes s'écarte au pire, en mètres, vu de seize côtés et sous deux hauteurs de soleil. Les creux ne comptent pas.</summary>
    public static float Ecart(IEnumerable<(Mesh m, Matrix4x4 ou)> vrai, IEnumerable<(Mesh m, Matrix4x4 ou)> simple)
    {
        var a = Points(vrai); var b = Points(simple); float pire = 0f;
        for (int i = 0; i < 16; i++) foreach (float h in new[] { 0f, 0.6f, 5f })
            {
                Vector3 d = new Vector3(Mathf.Cos(i * Mathf.PI / 8f), h, Mathf.Sin(i * Mathf.PI / 8f)).normalized;
                pire = Mathf.Max(pire, Mathf.Abs(Loin(a, d) - Loin(b, d)));
            }
        return pire;
    }
    private static List<Vector3> Points(IEnumerable<(Mesh m, Matrix4x4 ou)> l) { var r = new List<Vector3>(); foreach (var (m, ou) in l) foreach (var p in Sommets(m)) r.Add(ou.MultiplyPoint3x4(p)); return r; }
    // Par l'éditeur : marche aussi pour un maillage que le jeu ne peut pas lire
    private static Vector3[] Sommets(Mesh m)
    {
        using var d = MeshUtility.AcquireReadOnlyMeshData(m);
        using var v = new Unity.Collections.NativeArray<Vector3>(d[0].vertexCount, Unity.Collections.Allocator.Temp);
        d[0].GetVertices(v); return v.ToArray();
    }
    private static float Loin(List<Vector3> l, Vector3 d) { float x = float.MinValue; foreach (var p in l) x = Mathf.Max(x, Vector3.Dot(p, d)); return x; }
}
