using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Le chemin d'une sangle tendue sur un corps : elle va d'un point à un autre en s'appuyant sur la vraie surface de la peau et des vêtements,
/// comme un élastique. Calculé une fois, puis chaque point suit les os. Marche avec tout personnage.
/// </summary>
public sealed class SangleSurLeCorps
{
    private struct Appui
    {
        public Transform[] os;
        public Vector3[] place, normale;     // dans le repère de chaque os
        public float[] poids;
        public Vector3 Point(out Vector3 n)
        {
            Vector3 p = Vector3.zero; n = Vector3.zero;
            for (int i = 0; i < os.Length; i++) { p += os[i].TransformPoint(place[i]) * poids[i]; n += os[i].TransformDirection(normale[i]) * poids[i]; }
            return p;
        }
    }

    private struct Sommet { public Vector3 p; public BoneWeight poids; public Peau peau; }
    private sealed class Peau { public Transform[] os; public Matrix4x4[] poses; public Mesh maillage; }

    private readonly List<Appui> appuis = new List<Appui>();
    /// <summary>Nombre d'endroits où elle touche le corps.</summary>
    public int Nombre => appuis.Count;

    /// <summary>
    /// a, b : les deux bouts ; par : un point du corps au-dessus duquel elle passe. Tout dans le monde.
    /// aussi : un second point (l'épaule, puis le sternum). garder : quels os comptent (pas les bras, par exemple). epaisseur : distance à la peau.
    /// </summary>
    public static SangleSurLeCorps Tendre(Transform corps, Vector3 a, Vector3 b, Vector3 par, System.Func<Transform, bool> garder, float epaisseur, Vector3? aussi = null)
    {
        var s = new SangleSurLeCorps();
        // Un second point de passage : la sangle reste dans le plan de ces deux points et de l'arrivée, le départ y est ramené
        if (aussi.HasValue) a -= Vector3.Project(a - b, Vector3.Cross(par - b, aussi.Value - b));
        Vector3 x = (b - a).normalized, y = Vector3.ProjectOnPlane(par - a, x).normalized, z = Vector3.Cross(x, y);
        var points = new List<(Vector2 q, Vector3 n, BoneWeight w, Peau peau)>();
        foreach (var r in corps.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            var m = r.sharedMesh;
            if (m == null || !r.enabled || !m.isReadable) continue;
            var peau = new Peau { os = r.bones, maillage = m };
            var compte = new bool[peau.os.Length];
            for (int i = 0; i < compte.Length; i++) compte[i] = peau.os[i] != null && garder(peau.os[i]);
            var binds = m.bindposes;
            var mat = new Matrix4x4[peau.os.Length];
            for (int i = 0; i < mat.Length; i++) mat[i] = peau.os[i] != null ? peau.os[i].localToWorldMatrix * binds[i] : Matrix4x4.identity;
            var v = m.vertices; var w = m.boneWeights;
            if (w.Length != v.Length) continue;
            var monde = new Vector3[v.Length]; var cote = new float[v.Length]; var bon = new bool[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                var k = w[i];
                bon[i] = compte[k.boneIndex0] && (k.weight1 < 0.3f || compte[k.boneIndex1]);
                if (!bon[i]) continue;
                monde[i] = mat[k.boneIndex0].MultiplyPoint3x4(v[i]) * k.weight0;
                if (k.weight1 > 0f) monde[i] += mat[k.boneIndex1].MultiplyPoint3x4(v[i]) * k.weight1;
                if (k.weight2 > 0f) monde[i] += mat[k.boneIndex2].MultiplyPoint3x4(v[i]) * k.weight2;
                if (k.weight3 > 0f) monde[i] += mat[k.boneIndex3].MultiplyPoint3x4(v[i]) * k.weight3;
                cote[i] = Vector3.Dot(monde[i] - a, z);
            }
            var t = m.triangles;
            for (int i = 0; i < t.Length; i += 3)
            {
                int i0 = t[i], i1 = t[i + 1], i2 = t[i + 2];
                if (!bon[i0] || !bon[i1] || !bon[i2]) continue;
                bool c0 = cote[i0] > 0f, c1 = cote[i1] > 0f, c2 = cote[i2] > 0f;
                if (c0 == c1 && c1 == c2) continue;
                Vector3 n = Vector3.Cross(monde[i1] - monde[i0], monde[i2] - monde[i0]).normalized;
                void Couper(int p, int q)
                {
                    if (cote[p] > 0f == cote[q] > 0f) return;
                    Vector3 e = Vector3.Lerp(monde[p], monde[q], cote[p] / (cote[p] - cote[q])) - a;
                    var deux = new Vector2(Vector3.Dot(e, x), Vector3.Dot(e, y));
                    if (deux.y > 0.004f) points.Add((deux, n, w[p], peau));
                }
                Couper(i0, i1); Couper(i1, i2); Couper(i2, i0);
            }
        }
        if (points.Count == 0) return s;

        // Enveloppe de ces points, du départ à l'arrivée : c'est là que passe une sangle tendue
        float longueur = (b - a).magnitude;
        var chemin = new List<int>();
        Vector2 ici = Vector2.zero, direction = Vector2.up, fin = new Vector2(longueur, 0f);
        for (int garde = 0; garde < 200; garde++)
        {
            int meilleur = -1; float angle = float.PositiveInfinity, loin = 0f;
            void Essayer(Vector2 q, int k)
            {
                Vector2 d = q - ici;
                if (d.sqrMagnitude < 1e-7f) return;
                float g = -Vector2.SignedAngle(direction, d);
                if (g < -0.05f) g += 360f;
                if (g < angle - 0.01f || (g < angle + 0.01f && d.sqrMagnitude > loin)) (angle, meilleur, loin) = (g, k, d.sqrMagnitude);
            }
            for (int k = 0; k < points.Count; k++) Essayer(points[k].q, k);
            Essayer(fin, -2);
            if (meilleur < 0) break;
            chemin.Add(meilleur);
            Vector2 suivant = points[meilleur].q;
            direction = (suivant - ici).normalized;
            ici = suivant;
        }
        Vector2 avant = Vector2.zero;
        for (int k = 0; k < chemin.Count; k++)
        {
            var (q, n, w, peau) = points[chemin[k]];
            Vector2 apres = k + 1 < chemin.Count ? points[chemin[k + 1]].q : fin;
            Vector2 tangente = (apres - avant).normalized, dehors = new Vector2(-tangente.y, tangente.x);
            avant = q;
            Vector3 vers = x * dehors.x + y * dehors.y;
            // Elle se pose à plat sur le tissu, sans jamais se mettre de travers
            Vector3 long_ = x * tangente.x + y * tangente.y;
            n = Vector3.ProjectOnPlane(n, long_);
            n = Vector3.Dot(n, vers) > 0.35f * n.magnitude ? Vector3.Slerp(vers, n.normalized, 0.6f) : vers;
            Vector3 p = a + x * q.x + y * q.y + vers * epaisseur;
            int nb = w.weight1 <= 0f ? 1 : w.weight2 <= 0f ? 2 : w.weight3 <= 0f ? 3 : 4;
            var ap = new Appui { os = new Transform[nb], place = new Vector3[nb], normale = new Vector3[nb], poids = new float[nb] };
            for (int i = 0; i < nb; i++)
            {
                int os = i == 0 ? w.boneIndex0 : i == 1 ? w.boneIndex1 : i == 2 ? w.boneIndex2 : w.boneIndex3;
                ap.os[i] = peau.os[os];
                ap.poids[i] = i == 0 ? w.weight0 : i == 1 ? w.weight1 : i == 2 ? w.weight2 : w.weight3;
                ap.place[i] = ap.os[i].InverseTransformPoint(p);
                ap.normale[i] = ap.os[i].InverseTransformDirection(n);
            }
            s.appuis.Add(ap);
        }
        return s;
    }

    /// <summary>Ajoute ses points d'appui, là où ils sont maintenant, dans le repère donné.</summary>
    public void Suivre(Matrix4x4 versLocal, List<Vector3> points, List<Vector3> normales)
    {
        foreach (var a in appuis)
        {
            if (a.os[0] == null) return;
            points.Add(versLocal.MultiplyPoint3x4(a.Point(out Vector3 n)));
            normales.Add(versLocal.MultiplyVector(n).normalized);
        }
    }
}
