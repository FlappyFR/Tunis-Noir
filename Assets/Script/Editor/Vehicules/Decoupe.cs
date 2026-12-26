using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Sépare des morceaux d'un maillage sans toucher au fichier d'origine : chaque morceau d'un seul tenant (« îlot ») est reconnu à la
/// place de son centre et à son matériau. Sert à détacher les pédales, le levier, les boutons... d'un habitacle fait d'un bloc.
/// </summary>
public sealed class Decoupe
{
    public class Ilot
    {
        public Bounds boite;                     // repère de la voiture
        public readonly HashSet<string> matieres = new HashSet<string>();
        public readonly List<int>[] triangles;   // par sous-maillage
        public bool pris;
        public Ilot(int n) { triangles = new List<int>[n]; for (int i = 0; i < n; i++) triangles[i] = new List<int>(); }
    }

    public readonly Mesh source;
    public readonly Material[] matieres;
    public readonly List<Ilot> ilots;
    private readonly Vector3[] sommets;          // repère de la voiture
    private readonly Matrix4x4 versVoiture;

    public Decoupe(Transform voiture, Transform objet)
    {
        source = objet.GetComponent<MeshFilter>().sharedMesh;
        matieres = objet.GetComponent<MeshRenderer>().sharedMaterials;
        versVoiture = voiture.worldToLocalMatrix * objet.localToWorldMatrix;
        var v = source.vertices;
        sommets = v.Select(p => versVoiture.MultiplyPoint3x4(p)).ToArray();

        // Sommets au même endroit = soudés
        var indices = new Dictionary<Vector3Int, int>();
        var id = new int[v.Length];
        for (int i = 0; i < v.Length; i++)
        {
            var k = Vector3Int.RoundToInt(v[i] * 20000f);
            if (!indices.TryGetValue(k, out int j)) indices[k] = j = indices.Count;
            id[i] = j;
        }
        var parent = Enumerable.Range(0, indices.Count).ToArray();
        int Racine(int a) { while (parent[a] != a) a = parent[a] = parent[parent[a]]; return a; }
        int n = source.subMeshCount;
        var tous = Enumerable.Range(0, n).Select(s => source.GetTriangles(s)).ToArray();
        foreach (var t in tous)
            for (int i = 0; i < t.Length; i += 3)
            {
                parent[Racine(id[t[i + 1]])] = Racine(id[t[i]]);
                parent[Racine(id[t[i + 2]])] = Racine(id[t[i]]);
            }
        var par = new Dictionary<int, Ilot>();
        for (int s = 0; s < n; s++)
            for (int i = 0; i < tous[s].Length; i += 3)
            {
                int r = Racine(id[tous[s][i]]);
                if (!par.TryGetValue(r, out var il)) par[r] = il = new Ilot(n) { boite = new Bounds(sommets[tous[s][i]], Vector3.zero) };
                for (int k = 0; k < 3; k++) { il.triangles[s].Add(tous[s][i + k]); il.boite.Encapsulate(sommets[tous[s][i + k]]); }
                il.matieres.Add(matieres[s] != null ? matieres[s].name : "");
            }
        ilots = par.Values.ToList();
    }

    /// <summary>Prend les îlots dont le centre est à moins de 6 mm de ces points.</summary>
    public List<Ilot> Prendre(string matiere, params Vector3[] centres)
    {
        var l = new List<Ilot>();
        foreach (var c in centres)
        {
            var i = ilots.Where(x => !x.pris && (matiere == null || x.matieres.Any(m => m.EndsWith(matiere)))).OrderBy(x => (x.boite.center - c).sqrMagnitude).FirstOrDefault();
            if (i == null || (i.boite.center - c).magnitude > 0.006f) { Debug.LogError($"Découpe : pas de morceau en {c:F3} dans {source.name}"); continue; }
            i.pris = true;
            l.Add(i);
        }
        return l;
    }

    /// <summary>
    /// Bouche les trous dont le tour est entièrement dans la zone (repère de la voiture) : le modèle n'a pas de surface là où une pièce
    /// fixe la cachait. Renvoie le nombre de trous bouchés.
    /// </summary>
    public int Boucher(string matiere, Bounds zone)
    {
        int s = System.Array.FindIndex(matieres, m => m != null && m.name.EndsWith(matiere));
        if (s < 0) return 0;
        int trous = 0;
        foreach (var il in ilots.Where(i => !i.pris && i.triangles[s].Count > 30))
        {
            Vector3Int Lieu(int i) => Vector3Int.RoundToInt(sommets[i] * 20000f);
            var aretes = new Dictionary<(Vector3Int, Vector3Int), (int a, int b)>();
            var t = il.triangles[s];
            for (int i = 0; i < t.Count; i += 3)
                for (int k = 0; k < 3; k++)
                {
                    int a = t[i + k], b = t[i + (k + 1) % 3];
                    if (!aretes.Remove((Lieu(b), Lieu(a)))) aretes[(Lieu(a), Lieu(b))] = (a, b);
                }
            var suite = new Dictionary<Vector3Int, (int a, int b)>();
            foreach (var e in aretes.Values) if (zone.Contains(sommets[e.a]) && zone.Contains(sommets[e.b])) suite[Lieu(e.a)] = e;
            while (suite.Count > 0)
            {
                var (debut, e) = suite.First();
                var tour = new List<int>();
                var ici = debut;
                while (suite.TryGetValue(ici, out e)) { suite.Remove(ici); tour.Add(e.a); ici = Lieu(e.b); }
                if (ici != debut || tour.Count < 3) continue;
                for (int i = 1; i < tour.Count - 1; i++) { t.Add(tour[0]); t.Add(tour[i + 1]); t.Add(tour[i]); }
                trous++;
            }
        }
        return trous;
    }

    /// <summary>Maillage de ces îlots, autour de « pivot » (repère de la voiture), axes de la voiture.</summary>
    public Mesh Construire(string nom, IEnumerable<Ilot> choix, Vector3 pivot, out Material[] mats)
    {
        Matrix4x4 m = Matrix4x4.Translate(-pivot) * versVoiture;
        return Construire(nom, choix, m, out mats);
    }

    /// <summary>Tout ce qui n'a pas été pris, à la place et avec le nombre de sous-maillages d'origine.</summary>
    public Mesh Reste(string nom)
    {
        var mesh = Construire(nom, ilots.Where(i => !i.pris), Matrix4x4.identity, out _, true);
        return mesh;
    }

    private Mesh Construire(string nom, IEnumerable<Ilot> choix, Matrix4x4 m, out Material[] mats, bool garderLesVides = false)
    {
        var liste = choix.ToList();
        Vector3[] p = source.vertices, nor = source.normals;
        Vector4[] tan = source.tangents;
        var uv = new List<Vector2>(); var uv2 = new List<Vector2>();
        source.GetUVs(0, uv); source.GetUVs(1, uv2);
        var nouveau = new Dictionary<int, int>();
        var ordre = new List<int>();
        var subs = new List<List<int>>(); var lm = new List<Material>();
        for (int s = 0; s < source.subMeshCount; s++)
        {
            var t = new List<int>();
            foreach (var il in liste)
                foreach (int i in il.triangles[s])
                {
                    if (!nouveau.TryGetValue(i, out int j)) { nouveau[i] = j = ordre.Count; ordre.Add(i); }
                    t.Add(j);
                }
            if (t.Count == 0 && !garderLesVides) continue;
            subs.Add(t); lm.Add(matieres[s]);
        }
        var mesh = new Mesh { name = nom, indexFormat = ordre.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
        mesh.SetVertices(ordre.Select(i => m.MultiplyPoint3x4(p[i])).ToList());
        mesh.SetNormals(ordre.Select(i => m.MultiplyVector(nor[i]).normalized).ToList());
        if (tan.Length == p.Length) mesh.SetTangents(ordre.Select(i => { Vector3 d = m.MultiplyVector(tan[i]).normalized; return new Vector4(d.x, d.y, d.z, tan[i].w); }).ToList());
        if (uv.Count == p.Length) mesh.SetUVs(0, ordre.Select(i => uv[i]).ToList());
        if (uv2.Count == p.Length) mesh.SetUVs(1, ordre.Select(i => uv2[i]).ToList());
        mesh.subMeshCount = subs.Count;
        for (int s = 0; s < subs.Count; s++) mesh.SetTriangles(subs[s], s);
        mesh.RecalculateBounds();
        mats = lm.ToArray();
        return mesh;
    }

    // ------------------------------------------------------------------
    // Toucher la surface de la voiture
    // ------------------------------------------------------------------

    /// <summary>Tous les triangles visibles de près, dans le repère de la voiture.</summary>
    public static List<(Vector3 a, Vector3 b, Vector3 c)> Surface(Transform voiture, System.Func<Renderer, bool> garder)
    {
        var l = new List<(Vector3, Vector3, Vector3)>();
        foreach (var f in voiture.GetComponentsInChildren<MeshFilter>(true))
        {
            var r = f.GetComponent<MeshRenderer>();
            if (r == null || f.sharedMesh == null || !f.name.EndsWith("_LOD0") || !garder(r)) continue;
            Matrix4x4 m = voiture.worldToLocalMatrix * f.transform.localToWorldMatrix;
            var v = f.sharedMesh.vertices.Select(p => m.MultiplyPoint3x4(p)).ToArray();
            var t = f.sharedMesh.triangles;
            for (int i = 0; i < t.Length; i += 3) l.Add((v[t[i]], v[t[i + 1]], v[t[i + 2]]));
        }
        return l;
    }

    /// <summary>Premier triangle touché. normale : tournée vers l'origine du rayon.</summary>
    public static bool Toucher(List<(Vector3 a, Vector3 b, Vector3 c)> surface, Vector3 o, Vector3 d, float max, out Vector3 point, out Vector3 normale)
    {
        d.Normalize();
        float mieux = max;
        point = o; normale = -d;
        bool trouve = false;
        foreach (var (a, b, c) in surface)
        {
            Vector3 e1 = b - a, e2 = c - a, h = Vector3.Cross(d, e2);
            float det = Vector3.Dot(e1, h);
            if (Mathf.Abs(det) < 1e-12f) continue;
            float f = 1f / det;
            Vector3 s = o - a;
            float u = f * Vector3.Dot(s, h);
            if (u < 0f || u > 1f) continue;
            Vector3 q = Vector3.Cross(s, e1);
            float v = f * Vector3.Dot(d, q);
            if (v < 0f || u + v > 1f) continue;
            float t = f * Vector3.Dot(e2, q);
            if (t <= 0f || t >= mieux) continue;
            mieux = t;
            trouve = true;
            point = o + d * t;
            normale = Vector3.Cross(e1, e2).normalized;
            if (Vector3.Dot(normale, d) > 0f) normale = -normale;
        }
        return trouve;
    }
}
