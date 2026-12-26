using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Fracture d'une vitre plate rectangulaire, calculée au moment du choc : fentes en rayons depuis le point touché,
/// reliées par des fentes en cercle. Chaque choc donne donc un motif différent, mais le même choc redonne le même.
/// </summary>
public static class WindowFracture
{
    public struct Piece
    {
        public Mesh mesh;       // centré sur "center"
        public Vector3 center;  // repère de la vitre
        public float distance;  // au point du choc, en mètres
        public bool touchesFrame;
    }

    private const float FirstRing = 0.05f, RingGrowth = 1.75f;

    public static List<Piece> Build(Bounds bounds, Vector3 scale, Vector3 impact, int seed)
    {
        var random = new System.Random(seed);
        float Range(float min, float max) => min + (max - min) * (float)random.NextDouble();

        // La vitre est plate : son épaisseur est le plus petit côté de sa boîte
        Vector3 size = Vector3.Scale(bounds.size, scale);
        int n = size.x <= size.y && size.x <= size.z ? 0 : size.y <= size.z ? 1 : 2;
        int a = (n + 1) % 3, b = (n + 2) % 3;
        var half = new Vector2(size[a] * 0.5f, size[b] * 0.5f);
        float thickness = Mathf.Max(size[n], 0.004f) * 0.5f;
        Vector3 rel = Vector3.Scale(impact - bounds.center, scale);
        var origin = new Vector2(Mathf.Clamp(rel[a], -half.x, half.x), Mathf.Clamp(rel[b], -half.y, half.y));

        int spokes = random.Next(11, 17);
        float reach = (half + new Vector2(Mathf.Abs(origin.x), Mathf.Abs(origin.y))).magnitude;
        int rings = 1 + Mathf.CeilToInt(Mathf.Log(Mathf.Max(reach / FirstRing, 1.1f)) / Mathf.Log(RingGrowth)) + 1;
        var points = new Vector2[spokes, rings + 1];
        for (int i = 0; i < spokes; i++)
        {
            float angle = (i + Range(-0.35f, 0.35f)) / spokes * 2f * Mathf.PI, r = FirstRing;
            points[i, 0] = origin;
            for (int k = 1; k <= rings; k++, r *= RingGrowth)
            {
                float radius = k == rings ? reach * 1.6f : r * Range(0.8f, 1.2f), turn = angle + Range(-0.09f, 0.09f);
                points[i, k] = origin + new Vector2(Mathf.Cos(turn), Mathf.Sin(turn)) * radius;
            }
        }

        var pieces = new List<Piece>();
        var polygon = new List<Vector2>();
        for (int i = 0; i < spokes; i++)
            for (int k = 0; k < rings; k++)
            {
                int j = (i + 1) % spokes;
                polygon.Clear();
                polygon.Add(points[i, k]);
                polygon.Add(points[i, k + 1]);
                polygon.Add(points[j, k + 1]);
                if (k > 0) polygon.Add(points[j, k]);
                bool cut = Clip(polygon, half);
                if (polygon.Count < 3) continue;

                Vector2 middle = Vector2.zero;
                foreach (var p in polygon) middle += p;
                middle /= polygon.Count;
                var center = Vector3.zero;
                center[a] = middle.x;
                center[b] = middle.y;
                pieces.Add(new Piece
                {
                    mesh = BuildMesh(polygon, middle, half, thickness, n, a, b, scale),
                    center = bounds.center + Divide(center, scale), distance = (middle - origin).magnitude, touchesFrame = cut
                });
            }
        return pieces;
    }

    private static Vector3 Divide(Vector3 v, Vector3 s) => new Vector3(v.x / s.x, v.y / s.y, v.z / s.z);

    private static readonly List<Vector2> clipped = new List<Vector2>();

    // Coupe le polygone au bord de la vitre. Vrai s'il touchait le bord.
    private static bool Clip(List<Vector2> polygon, Vector2 half)
    {
        bool cut = false;
        for (int side = 0; side < 4 && polygon.Count > 0; side++)
        {
            float Inside(Vector2 p) => side == 0 ? half.x - p.x : side == 1 ? half.x + p.x : side == 2 ? half.y - p.y : half.y + p.y;
            clipped.Clear();
            for (int i = 0; i < polygon.Count; i++)
            {
                Vector2 p = polygon[i], q = polygon[(i + 1) % polygon.Count];
                float dp = Inside(p), dq = Inside(q);
                if (dp >= 0f) clipped.Add(p); else cut = true;
                if (dp >= 0f != dq >= 0f) clipped.Add(Vector2.Lerp(p, q, dp / (dp - dq)));
            }
            polygon.Clear();
            polygon.AddRange(clipped);
        }
        return cut;
    }

    // Plaque de verre : deux faces et la tranche
    private static Mesh BuildMesh(List<Vector2> polygon, Vector2 middle, Vector2 half, float thickness, int n, int a, int b, Vector3 scale)
    {
        int count = polygon.Count;
        var vertices = new List<Vector3>();
        var uvs = new List<Vector2>();
        var triangles = new List<int>();
        void Add(Vector2 p, float depth)
        {
            var v = Vector3.zero;
            v[a] = p.x - middle.x;
            v[b] = p.y - middle.y;
            v[n] = depth;
            vertices.Add(Divide(v, scale));
            uvs.Add(new Vector2(p.x / (2f * half.x) + 0.5f, p.y / (2f * half.y) + 0.5f));
        }
        for (int face = 0; face < 2; face++)
        {
            int start = vertices.Count;
            foreach (var p in polygon) Add(p, face == 0 ? thickness : -thickness);
            for (int i = 1; i < count - 1; i++)
            {
                triangles.Add(start);
                triangles.Add(start + (face == 0 ? i : i + 1));
                triangles.Add(start + (face == 0 ? i + 1 : i));
            }
        }
        for (int i = 0; i < count; i++)
        {
            int start = vertices.Count;
            Vector2 p = polygon[i], q = polygon[(i + 1) % count];
            Add(p, thickness); Add(p, -thickness); Add(q, -thickness); Add(q, thickness);
            triangles.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
        }
        var mesh = new Mesh { name = "Morceau de vitre" };
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }
}
