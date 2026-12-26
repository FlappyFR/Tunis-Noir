using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// Taille les casques sur la tête et les gilets sur la veste du modèle des passants (menu Tunis Noir > Personnage).
/// Chaque point est cherché avec un rayon sur le corps : rien ne traverse, et le gilet suit les mêmes os que la veste.
/// </summary>
public static class FabriqueProtections
{
    private const string Dossier = "Assets/Characters/Protections", Tissu = Dossier + "/Textures/";

    private static GameObject modele;
    private static SkinnedMeshRenderer veste;
    private static MeshCollider torse, tete;
    private static Vector3[] sommets;
    private static BoneWeight[] poids;
    private static int[] triangles;
    private static Matrix4x4[] os;
    private static Transform osTete;
    private static readonly List<Object> jetables = new List<Object>();

    [MenuItem("Tunis Noir/Personnage/Fabriquer les casques et les gilets")]
    public static string Fabriquer()
    {
        System.IO.Directory.CreateDirectory(Dossier);
        AssetDatabase.Refresh();
        try
        {
            Preparer();
            var r = Resources.Load<ReglagesProtections>("Reglages/ReglagesProtections");
            if (r == null) { r = ScriptableObject.CreateInstance<ReglagesProtections>(); AssetDatabase.CreateAsset(r, "Assets/Resources/Reglages/ReglagesProtections.asset"); }
            r.casquePareBalles = Garder(Coque(Balistique, 0.007f, true), "Casque_pare_balles");
            r.casqueMoto = Garder(Coque(Moto, 0.02f, false), "Casque_moto");
            r.casqueChantier = Garder(Coque(Chantier, 0.004f, false), "Casque_chantier");
            r.visiere = Garder(Visiere(), "Visiere");
            r.giletLeger = Garder(Gilet(false), "Gilet_leger");
            r.giletLourd = Garder(Gilet(true), "Gilet_lourd");

            Material noir = Matiere("Mousse_noire", new Color(0.035f, 0.035f, 0.037f), 0.12f, "Fabric049", 0.6f), sangle = Matiere("Sangle", new Color(0.05f, 0.05f, 0.055f), 0.18f, "Fabric049", 1f);
            Material coque = Matiere("Coque_bleu_nuit", new Color(0.045f, 0.055f, 0.08f), 0.32f, "Plastic013A", 0.8f), lisse = Matiere("Coque_lisse", Color.white, 0.86f, null, 0f), chantier = Matiere("Coque_chantier", Color.white, 0.58f, "Plastic013A", 0.25f);
            Material ecran = Matiere("Ecran_fume", new Color(0.012f, 0.014f, 0.018f), 0.95f, null, 0f), tissuBleu = Matiere("Gilet_bleu_nuit", new Color(0.055f, 0.085f, 0.19f), 0.1f, "Fabric049", 1f, sansImage: true), tissuNoir = Matiere("Gilet_noir", new Color(0.13f, 0.13f, 0.135f), 0.1f, "Fabric049", 1f);
            Material clair = Matiere("Visiere", new Color(0.75f, 0.82f, 0.85f, 0.16f), 0.94f, null, 0f, true);
            r.matieresPareBalles = new[] { coque, noir, sangle };
            r.matieresMoto = new[] { lisse, noir, ecran };
            r.matieresChantier = new[] { chantier, noir };
            r.matieresVisiere = new[] { clair };
            r.matieresLeger = new[] { tissuBleu };
            r.matieresLourd = new[] { tissuNoir };
            r.matiereBandage = Matiere("Bandage", new Color(0.8f, 0.77f, 0.69f), 0.04f, "Fabric049", 0.6f, sansImage: true);
            foreach (var n in new[] { "_BaseMap", "_BumpMap" }) r.matiereBandage.SetTextureScale(n, Vector2.one * 7f); // une gaze : une trame fine
            EditorUtility.SetDirty(r);
            AssetDatabase.SaveAssets();
            return $"casque {r.casquePareBalles.vertexCount}, moto {r.casqueMoto.vertexCount}, chantier {r.casqueChantier.vertexCount}, léger {r.giletLeger.vertexCount}, lourd {r.giletLourd.vertexCount} sommets";
        }
        finally { foreach (var o in jetables) if (o != null) Object.DestroyImmediate(o); jetables.Clear(); }
    }

    // ------------------------------------------------------------------
    // Le corps, dans sa pose d'origine
    // ------------------------------------------------------------------

    private static void Preparer()
    {
        modele = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Characters/Pedestrian.prefab"), Vector3.zero, Quaternion.identity);
        jetables.Add(modele);
        foreach (var c in modele.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c, true);
        var formes = new List<CombineInstance>();
        foreach (var s in modele.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            var m = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            jetables.Add(m);
            s.BakeMesh(m, true);
            if (s.name == "Tops") { veste = s; torse = Surface(m, s.transform); }
            if (s.name is "Body" or "Beards" or "Eyewear") formes.Add(new CombineInstance { mesh = m, transform = s.transform.localToWorldMatrix });
        }
        var t = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        jetables.Add(t);
        t.CombineMeshes(formes.ToArray(), true, true);
        tete = Surface(t, null);
        osTete = modele.GetComponentInChildren<Animator>().GetBoneTransform(HumanBodyBones.Head);
        (sommets, poids, triangles) = (veste.sharedMesh.vertices, veste.sharedMesh.boneWeights, veste.sharedMesh.triangles);
        var liens = veste.sharedMesh.bindposes;
        os = new Matrix4x4[liens.Length];
        for (int i = 0; i < os.Length; i++) os[i] = veste.bones[i].localToWorldMatrix * liens[i];
        Physics.SyncTransforms();
    }

    private static MeshCollider Surface(Mesh m, Transform place)
    {
        var g = new GameObject("Surface") { hideFlags = HideFlags.HideAndDontSave };
        jetables.Add(g);
        if (place != null) { g.transform.SetPositionAndRotation(place.position, place.rotation); g.transform.localScale = place.lossyScale; }
        var c = g.AddComponent<MeshCollider>();
        c.sharedMesh = m;
        return c;
    }

    private static float Doux(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3f - 2f * t); }
    // 1 à l'intérieur du rectangle, 0 dehors, avec un bord arrondi
    private static float Boite(float x, float y, float cx, float cy, float lx, float ly, float bord) =>
        (1f - Doux(lx - bord, lx + bord, Mathf.Abs(x - cx))) * (1f - Doux(ly - bord, ly + bord, Mathf.Abs(y - cy)));

    // ------------------------------------------------------------------
    // Une surface : grille de points, bord arrondi, dessous
    // ------------------------------------------------------------------

    private class Fabrique
    {
        public readonly List<Vector3> points = new List<Vector3>();
        public readonly List<Vector2> uv = new List<Vector2>();
        public readonly List<BoneWeight> os = new List<BoneWeight>();
        public readonly List<List<int>> faces = new List<List<int>>();

        public int Point(Vector3 p, Vector2 u, BoneWeight w = default) { points.Add(p); uv.Add(u); os.Add(w); return points.Count - 1; }
        public void Face(int sous, int a, int b, int c, int d)
        {
            while (faces.Count <= sous) faces.Add(new List<int>());
            var f = faces[sous];
            f.Add(a); f.Add(b); f.Add(c);
            f.Add(a); f.Add(c); f.Add(d);
        }

        public Mesh Finir(bool suitLesOs)
        {
            var m = new Mesh { subMeshCount = faces.Count };
            m.SetVertices(points);
            m.SetUVs(0, uv);
            for (int i = 0; i < faces.Count; i++) m.SetTriangles(faces[i], i);
            if (suitLesOs) { m.boneWeights = os.ToArray(); m.bindposes = veste.sharedMesh.bindposes; }
            m.RecalculateNormals();
            m.RecalculateTangents();
            m.RecalculateBounds();
            return m;
        }
    }

    // Points d'une couture en double : la même normale des deux côtés, sinon on voit un trait
    private static void Coudre(Mesh m, List<(int a, int b)> paires)
    {
        var n = m.normals;
        foreach (var (a, b) in paires) { Vector3 v = (n[a] + n[b]).normalized; n[a] = n[b] = v; }
        m.normals = n;
        m.RecalculateTangents();
    }

    // ------------------------------------------------------------------
    // Gilets
    // ------------------------------------------------------------------

    // Le premier point de la veste vu de dehors, ses os, et sa distance au centre. Faux : rien
    private static bool Veste(Vector3 centre, Vector3 dehors, out float r, out BoneWeight w)
    {
        (r, w) = (0f, default);
        if (!torse.Raycast(new Ray(centre + dehors * 0.6f, -dehors), out var t, 0.6f)) return false;
        r = 0.6f - t.distance;
        w = Melanger(t.triangleIndex, t.barycentricCoordinate);
        return true;
    }

    private static BoneWeight Melanger(int triangle, Vector3 part)
    {
        var somme = new Dictionary<int, float>();
        for (int k = 0; k < 3; k++)
        {
            var b = poids[triangles[triangle * 3 + k]];
            foreach (var (i, p) in new[] { (b.boneIndex0, b.weight0), (b.boneIndex1, b.weight1), (b.boneIndex2, b.weight2), (b.boneIndex3, b.weight3) })
            {
                if (p <= 0f) continue;
                string nom = veste.bones[i].name;
                // Le gilet est raide : les bras l'entraînent beaucoup moins que la veste
                float f = nom.Contains("Arm") || nom.Contains("arm") ? 0.12f : nom.Contains("Shoulder") || nom.Contains("shoulder") || nom.Contains("lavicle") ? 0.55f : 1f;
                somme[i] = (somme.TryGetValue(i, out float v) ? v : 0f) + p * part[k] * f;
            }
        }
        var l = new List<KeyValuePair<int, float>>(somme);
        l.Sort((a, b) => b.Value.CompareTo(a.Value));
        float total = 0f;
        for (int i = 0; i < Mathf.Min(4, l.Count); i++) total += l[i].Value;
        var w = new BoneWeight();
        if (l.Count > 0) (w.boneIndex0, w.weight0) = (l[0].Key, l[0].Value / total);
        if (l.Count > 1) (w.boneIndex1, w.weight1) = (l[1].Key, l[1].Value / total);
        if (l.Count > 2) (w.boneIndex2, w.weight2) = (l[2].Key, l[2].Value / total);
        if (l.Count > 3) (w.boneIndex3, w.weight3) = (l[3].Key, l[3].Value / total);
        return w;
    }

    // De la place dans le monde à la place dans la forme d'origine de la veste
    private static Vector3 Origine(Vector3 monde, in BoneWeight w)
    {
        var m = new Matrix4x4();
        for (int k = 0; k < 16; k++) m[k] = os[w.boneIndex0][k] * w.weight0 + os[w.boneIndex1][k] * w.weight1 + os[w.boneIndex2][k] * w.weight2 + os[w.boneIndex3][k] * w.weight3;
        return m.inverse.MultiplyPoint3x4(monde);
    }

    private static Mesh Gilet(bool lourd)
    {
        var f = new Fabrique();
        var coutures = new List<(int, int)>();
        Tronc(f, lourd, coutures);
        foreach (float s in new[] { -1f, 1f }) Bretelle(f, lourd, s);
        var m = f.Finir(true);
        Coudre(m, coutures);
        return m;
    }

    private static float Haut(float angle, bool lourd)
    {
        float a = Mathf.Abs(Mathf.DeltaAngle(angle, 0f)), x = Mathf.Abs(Mathf.Sin(angle * Mathf.Deg2Rad)) * 0.17f;
        bool devant = a < 90f;
        float centre = devant ? 1.385f : 1.445f, bout = devant ? 1.435f : 1.46f, cote = 1.255f;
        float bord = devant ? a : 180f - a;
        float haut = Mathf.Lerp(centre, bout, Doux(0.02f, 0.085f, x));
        return Mathf.Lerp(haut, cote, Doux(38f, 74f, bord)) + (lourd ? 0.008f : 0f);
    }

    private static void Tronc(Fabrique f, bool lourd, List<(int, int)> coutures)
    {
        const int N = 120, M = 72;
        const float bas = 1.015f;
        var axe = new Vector3(0f, 0f, 0.005f);
        var r = new float[N, M + 1];
        var w = new BoneWeight[N, M + 1];
        for (int i = 0; i < N; i++)
        {
            float a = i * 360f / N, haut = Haut(a, lourd);
            Vector3 d = Quaternion.Euler(0f, a, 0f) * Vector3.forward;
            for (int j = 0; j <= M; j++)
            {
                float y = Mathf.Lerp(bas, haut, j / (float)M);
                if (!Veste(new Vector3(0f, y, 0f) + axe, d, out r[i, j], out w[i, j])) { r[i, j] = j > 0 ? r[i, j - 1] : 0.13f; if (j > 0) w[i, j] = w[i, j - 1]; }
            }
        }
        // Un gilet est tendu : il ne descend pas dans les plis de la veste
        var brut = (float[,])r.Clone();
        for (int passe = 0; passe < 26; passe++)
        {
            var avant = (float[,])r.Clone();
            for (int i = 0; i < N; i++)
                for (int j = 0; j <= M; j++)
                {
                    float m = (avant[(i + 1) % N, j] + avant[(i + N - 1) % N, j] + avant[i, Mathf.Min(M, j + 1)] + avant[i, Mathf.Max(0, j - 1)]) * 0.25f;
                    r[i, j] = Mathf.Max(brut[i, j], Mathf.Lerp(avant[i, j], m, 0.8f));
                }
        }
        float epais = lourd ? 0.024f : 0.013f;
        var dessus = new int[N + 1, M + 3];
        var tour = new float[M + 1];
        for (int i = 0; i <= N; i++)
        {
            int k = i % N;
            float a = k * 360f / N, haut = Haut(a, lourd);
            Vector3 d = Quaternion.Euler(0f, a, 0f) * Vector3.forward;
            for (int j = -1; j <= M + 1; j++)
            {
                int q = Mathf.Clamp(j, 0, M);
                float y = Mathf.Lerp(bas, haut, q / (float)M), x = d.x * r[k, q];
                bool rabat = j < 0 || j > M;
                float e = rabat ? 0.0025f : epais + Relief(x, y, a, lourd);
                // Le bord est arrondi, pas coupé net
                float versBord = Mathf.Min(y - bas, haut - y);
                if (!rabat) e *= Mathf.Lerp(0.72f, 1f, Doux(0f, 0.012f, versBord));
                Vector3 p = new Vector3(0f, y + (j < 0 ? 0.004f : j > M ? -0.004f : 0f), 0f) + axe + d * (r[k, q] + e);
                dessus[i, j + 1] = f.Point(Origine(p, w[k, q]), new Vector2(i / (float)N * 0.95f / 0.22f, y / 0.22f), w[k, q]);
            }
        }
        for (int i = 0; i < N; i++) for (int j = 0; j < M + 2; j++) f.Face(0, dessus[i, j], dessus[i + 1, j], dessus[i + 1, j + 1], dessus[i, j + 1]);
        for (int j = 0; j < M + 3; j++) coutures.Add((dessus[0, j], dessus[N, j]));
    }

    // Plaques, sangles, poches : en vraie épaisseur
    private static float Relief(float x, float y, float angle, bool lourd)
    {
        float a = Mathf.Abs(Mathf.DeltaAngle(angle, 0f)), e = 0f;
        bool devant = a < 90f;
        float flanc = Doux(54f, 58f, a) * (1f - Doux(122f, 126f, a));
        // Les flancs sont plus fins, avec deux bandes à scratch qui viennent se fermer devant
        e -= flanc * (lourd ? 0.011f : 0.005f);
        foreach (float cy in lourd ? new[] { 1.075f, 1.165f } : new[] { 1.085f, 1.185f }) e += Boite(a, y, 78f, cy, 38f, 0.024f, 0.0025f * 1f) * (a < 40f || a > 116f ? 0f : 0.0045f);
        if (!lourd)
        {
            // Une étiquette sur la poitrine, une couture sous l'encolure
            if (devant) e += Boite(x, y, 0.062f, 1.325f, 0.045f, 0.016f, 0.0015f) * 0.0022f;
            e -= Boite(x, y, 0f, 1.235f, 0.13f, 0.0012f, 0.0012f) * 0.0018f;
            return e;
        }
        // La plaque dure
        e += Boite(x, y, 0f, 1.255f, 0.118f, 0.115f, 0.008f) * 0.011f;
        // Les rangées de sangles
        if (y is > 1.15f and < 1.36f && Mathf.Abs(x) < 0.112f) e += Mathf.Clamp01(Mathf.Sin((y - 1.15f) * Mathf.PI * 2f / 0.038f) * 3f) * 0.0017f;
        // Trois poches à chargeurs devant, avec leur rabat
        if (devant)
            foreach (float cx in new[] { -0.082f, 0f, 0.082f })
            {
                e += Boite(x, y, cx, 1.095f, 0.034f, 0.058f, 0.004f) * 0.024f;
                e += Boite(x, y, cx, 1.133f, 0.0355f, 0.021f, 0.002f) * 0.0035f;
            }
        return e;
    }

    // Par-dessus l'épaule, de la poitrine au dos
    private static void Bretelle(Fabrique f, bool lourd, float s)
    {
        const int N = 44, L = 10;
        float demi = lourd ? 0.037f : 0.029f, epais = lourd ? 0.019f : 0.011f, cx = s * 0.098f;
        var g = new int[N + 1, L + 3];
        var r = new float[N + 1, L + 1];
        var w = new BoneWeight[N + 1, L + 1];
        Vector3 pivot = new Vector3(0f, 1.36f, -0.035f);
        Vector3 Dir(int i) { float a = Mathf.Lerp(-62f, 66f, i / (float)N) * Mathf.Deg2Rad; return new Vector3(0f, Mathf.Cos(a), -Mathf.Sin(a)); }
        for (int i = 0; i <= N; i++)
            for (int l = 0; l <= L; l++)
            {
                float x = cx + Mathf.Lerp(-demi, demi, l / (float)L);
                if (!Veste(pivot + Vector3.right * x, Dir(i), out r[i, l], out w[i, l])) { r[i, l] = l > 0 ? r[i, l - 1] : i > 0 ? r[i - 1, l] : 0.1f; w[i, l] = l > 0 ? w[i, l - 1] : i > 0 ? w[i - 1, l] : default; }
            }
        for (int passe = 0; passe < 10; passe++)
        {
            var avant = (float[,])r.Clone();
            for (int i = 0; i <= N; i++) for (int l = 0; l <= L; l++)
                r[i, l] = Mathf.Max(avant[i, l], (avant[Mathf.Min(N, i + 1), l] + avant[Mathf.Max(0, i - 1), l] + avant[i, Mathf.Min(L, l + 1)] + avant[i, Mathf.Max(0, l - 1)]) * 0.25f);
        }
        for (int i = 0; i <= N; i++)
        {
            float bout = Mathf.Min(i, N - i) / 4f; // les bouts rentrent sous les panneaux
            for (int l = -1; l <= L + 1; l++)
            {
                int q = Mathf.Clamp(l, 0, L);
                bool rabat = l < 0 || l > L;
                float x = cx + Mathf.Lerp(-demi, demi, q / (float)L), e = rabat ? 0.002f : epais * Mathf.Lerp(0.55f, 1f, Mathf.Clamp01(bout)) * (q == 0 || q == L ? 0.7f : 1f);
                Vector3 p = pivot + Vector3.right * x + Dir(i) * (r[i, q] + e);
                g[i, l + 1] = f.Point(Origine(p, w[i, q]), new Vector2(x / 0.22f, i * 0.0075f / 0.22f), w[i, q]);
            }
        }
        for (int i = 0; i < N; i++) for (int l = 0; l < L + 2; l++) f.Face(0, g[i, l], g[i, l + 1], g[i + 1, l + 1], g[i + 1, l]);
    }

    // ------------------------------------------------------------------
    // Casques : une coque autour de la tête, dans le repère de l'os de la tête
    // ------------------------------------------------------------------

    private struct Forme
    {
        public Vector3 centre, rayons;
        public Func<float, float> bord;                 // hauteur du bord selon l'angle (0 = devant)
        public Func<float, float, float, float> relief; // angle, hauteur, part du haut vers le bord : épaisseur en plus
        public bool ecran;                              // casque de moto : un écran devant les yeux
        public float resserre;                          // sous le milieu : 1 = suit la boule, 0 = tout droit
    }

    private static readonly Forme Balistique = new Forme
    {
        centre = new Vector3(0f, 0.122f, 0.026f), rayons = new Vector3(0.121f, 0.143f, 0.139f), resserre = 0.12f,
        bord = a => { a = Mathf.Abs(a); return Mathf.Lerp(Mathf.Lerp(0.152f, 0.048f, Doux(42f, 74f, a)), 0.038f, Doux(105f, 150f, a)); },
        relief = (a, y, t) => 0.010f * Doux(0.82f, 1f, t) - Mathf.Exp(-Mathf.Pow((t - 0.9f) / 0.02f, 2f)) * 0.0012f,
    };

    private static readonly Forme Chantier = new Forme
    {
        centre = new Vector3(0f, 0.135f, 0.028f), rayons = new Vector3(0.123f, 0.142f, 0.142f), resserre = 1f,
        bord = a => 0.142f - 0.012f * Doux(100f, 170f, Mathf.Abs(a)),
        // Une visière devant, une gouttière tout autour, trois nervures sur le dessus
        relief = (a, y, t) =>
        {
            float x = Mathf.Sin(a * Mathf.Deg2Rad) * t, devant = 1f - Doux(28f, 62f, Mathf.Abs(a));
            float n = 0f;
            foreach (float c in new[] { -0.3f, 0f, 0.3f }) n = Mathf.Max(n, 1f - Doux(0.05f, 0.09f, Mathf.Abs(x - c)));
            return Doux(0.93f, 1f, t) * (0.012f + 0.036f * devant) + n * 0.005f * (1f - Doux(0.72f, 0.86f, t));
        },
    };

    private static readonly Forme Moto = new Forme
    {
        centre = new Vector3(0f, 0.105f, 0.036f), rayons = new Vector3(0.134f, 0.165f, 0.166f), resserre = 0.34f,
        bord = a => Mathf.Lerp(-0.052f, -0.03f, Doux(90f, 160f, Mathf.Abs(a))),
        relief = (a, y, t) => 0.006f * Doux(0.94f, 1f, t) + 0.006f * (1f - Doux(38f, 70f, Mathf.Abs(a))) * Doux(-0.045f, -0.01f, -y),
        ecran = true,
    };

    // L'écran recouvre l'ouverture, comme un vrai : bord net et arrondi, un joint noir autour
    private static void Ecran(Fabrique f, Forme q, Vector3 origine, Matrix4x4 versLOs)
    {
        const int N = 72, M = 20;
        while (f.faces.Count < 3) f.faces.Add(new List<int>());
        foreach (var (matiere, large, sortie) in new[] { (1, 1f, 0.0025f), (2, 0.95f, 0.0055f) })
        {
            var g = new int[N + 1, M + 3];
            for (int i = 0; i <= N; i++)
            {
                float l = Mathf.Lerp(-1f, 1f, i / (float)N), a = l * 77f * large, demi = 0.059f * Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Pow(Mathf.Abs(l), 5f)), 0.5f) * (matiere == 2 ? 0.92f : 1f), milieu = 0.113f + 0.006f * l * l;
                for (int j = -1; j <= M + 1; j++)
                {
                    float y = milieu + demi * Mathf.Lerp(-1f, 1f, Mathf.Clamp01(j / (float)M));
                    bool rabat = j < 0 || j > M || i == 0 || i == N;
                    g[i, j + 1] = f.Point(versLOs.MultiplyPoint3x4(origine + Surface(q, a, y, rabat ? -0.002f : sortie)), new Vector2(i / (float)N, j / (float)M));
                }
            }
            for (int i = 0; i < N; i++) for (int j = 0; j < M + 2; j++) f.Face(matiere, g[i, j], g[i + 1, j], g[i + 1, j + 1], g[i, j + 1]);
        }
    }

    // Un point de la coque à cet angle et à cette hauteur
    private static Vector3 Surface(Forme q, float angle, float y, float decale)
    {
        float c = Mathf.Clamp((y - q.centre.y) / q.rayons.y, -1f, 1f), s = Mathf.Sqrt(1f - c * c);
        if (c < 0f) s = Mathf.Lerp(1f, s, q.resserre);
        Vector3 d = Quaternion.Euler(0f, angle, 0f) * Vector3.forward, n = new Vector3(d.x * s / q.rayons.x, c / q.rayons.y, d.z * s / q.rayons.z).normalized;
        return new Vector3(d.x * s * q.rayons.x, y, q.centre.z + d.z * s * q.rayons.z) + n * decale;
    }

    private static Mesh Coque(Forme q, float epaisseur, bool jugulaire)
    {
        const int N = 112, M = 56;
        var f = new Fabrique();
        var coutures = new List<(int, int)>();
        var dehors = new int[N + 1, M + 1];
        var dedans = new int[N + 1, M + 1];
        Matrix4x4 versLOs = osTete.worldToLocalMatrix;
        Vector3 origine = osTete.position;
        // La tête elle-même, vue dans chaque direction : la coque ne la touche jamais
        Vector3 P(int i, int j, float decale)
        {
            float a = (i % N) * 360f / N, angle = Mathf.DeltaAngle(0f, a), t = j / (float)M, yBord = q.bord(angle);
            float bout = Mathf.Acos(Mathf.Clamp((yBord - q.centre.y) / q.rayons.y, -1f, 1f)), phi = bout * t, c = Mathf.Cos(phi), s = Mathf.Sin(phi);
            if (phi > Mathf.PI * 0.5f) s = Mathf.Lerp(1f, s, q.resserre);
            Vector3 d = Quaternion.Euler(0f, a, 0f) * Vector3.forward;
            float y = q.centre.y + c * q.rayons.y;
            Vector3 p = new Vector3(d.x * s * q.rayons.x, y, q.centre.z + d.z * s * q.rayons.z);
            Vector3 n = new Vector3(d.x * s / q.rayons.x, c / q.rayons.y, d.z * s / q.rayons.z).normalized;
            float r = decale < 0f ? Mathf.Min(0f, q.relief(angle, y, t)) : q.relief(angle, y, t);
            if (decale < 0f && t > 0.9f) r = q.relief(angle, y, t);
            return p + (n + d * Doux(0.85f, 1f, t)).normalized * (r + decale);
        }
        for (int i = 0; i <= N; i++)
            for (int j = 0; j <= M; j++)
            {
                Vector3 p = origine + P(i, j, 0f), e = origine + P(i, j, -epaisseur);
                Vector2 u = new Vector2(i / (float)N * 4f, j / (float)M * 1.6f);
                dehors[i, j] = f.Point(versLOs.MultiplyPoint3x4(p), u);
                dedans[i, j] = f.Point(versLOs.MultiplyPoint3x4(e), u);
            }
        f.faces.Add(new List<int>());
        f.faces.Add(new List<int>());
        for (int i = 0; i < N; i++)
        {
            for (int j = 0; j < M; j++)
            {
                f.Face(0, dehors[i, j], dehors[i, j + 1], dehors[i + 1, j + 1], dehors[i + 1, j]);
                f.Face(1, dedans[i, j], dedans[i + 1, j], dedans[i + 1, j + 1], dedans[i, j + 1]);
            }
            f.Face(1, dehors[i, M], dedans[i, M], dedans[i + 1, M], dehors[i + 1, M]);
        }
        for (int j = 0; j <= M; j++) { coutures.Add((dehors[0, j], dehors[N, j])); coutures.Add((dedans[0, j], dedans[N, j])); }
        if (q.ecran) Ecran(f, q, origine, versLOs);
        if (jugulaire) Jugulaire(f, origine, versLOs);
        var m = f.Finir(false);
        Coudre(m, coutures);
        return m;
    }

    // Une sangle d'une oreille à l'autre, sous le menton, posée sur la peau
    private static void Jugulaire(Fabrique f, Vector3 origine, Matrix4x4 versLOs)
    {
        const int N = 60;
        Vector3 c = origine + new Vector3(0f, 0.06f, 0.045f);
        var g = new int[N + 1, 4];
        var r = new float[N + 1];
        Vector3 Dir(int i) { float a = Mathf.Lerp(-6f, 186f, i / (float)N) * Mathf.Deg2Rad; return new Vector3(Mathf.Cos(a), -Mathf.Sin(a), Mathf.Max(0f, Mathf.Sin(a)) * 0.42f).normalized; }
        for (int i = 0; i <= N; i++) r[i] = tete.Raycast(new Ray(c + Dir(i) * 0.4f, -Dir(i)), out var t, 0.4f) ? 0.4f - t.distance : 0.1f;
        for (int passe = 0; passe < 14; passe++) { var avant = (float[])r.Clone(); for (int i = 1; i < N; i++) r[i] = Mathf.Max(avant[i], (avant[i - 1] + avant[i + 1]) * 0.5f); }
        for (int i = 0; i <= N; i++)
        {
            Vector3 d = Dir(i), le = Vector3.Cross(Dir(Mathf.Min(N, i + 1)) - Dir(Mathf.Max(0, i - 1)), d).normalized;
            for (int k = 0; k < 4; k++)
            {
                Vector3 p = c + d * (r[i] + (k is 0 or 3 ? 0.001f : 0.0045f)) + le * (k < 2 ? -0.0085f : 0.0085f);
                g[i, k] = f.Point(versLOs.MultiplyPoint3x4(p), new Vector2(k * 0.03f, i * 0.02f));
            }
        }
        f.faces.Add(new List<int>());
        for (int i = 0; i < N; i++) for (int k = 0; k < 3; k++) { f.Face(2, g[i, k], g[i, k + 1], g[i + 1, k + 1], g[i + 1, k]); f.Face(2, g[i, k], g[i + 1, k], g[i + 1, k + 1], g[i, k + 1]); }
    }

    // Un écran transparent devant le visage, accroché au casque
    private static Mesh Visiere()
    {
        const int N = 48, M = 20;
        var f = new Fabrique();
        Matrix4x4 versLOs = osTete.worldToLocalMatrix;
        for (int face = 0; face < 2; face++)
        {
            var g = new int[N + 1, M + 1];
            for (int i = 0; i <= N; i++)
                for (int j = 0; j <= M; j++)
                {
                    float a = Mathf.Lerp(-78f, 78f, i / (float)N), t = j / (float)M, l = Mathf.Abs(a) / 78f, y = Mathf.Lerp(0.185f, Mathf.Lerp(-0.035f, 0.05f, l * l), t);
                    float r = 0.166f + 0.028f * Mathf.Sin(t * Mathf.PI * 0.6f) - face * 0.003f;
                    Vector3 d = Quaternion.Euler(0f, a, 0f) * Vector3.forward;
                    g[i, j] = f.Point(versLOs.MultiplyPoint3x4(osTete.position + new Vector3(d.x * r * 0.86f, y, 0.022f + d.z * r)), new Vector2(i / (float)N, t));
                }
            for (int i = 0; i < N; i++) for (int j = 0; j < M; j++)
                if (face == 0) f.Face(0, g[i, j], g[i, j + 1], g[i + 1, j + 1], g[i + 1, j]); else f.Face(0, g[i, j], g[i + 1, j], g[i + 1, j + 1], g[i, j + 1]);
        }
        return f.Finir(false);
    }

    // ------------------------------------------------------------------
    // Fichiers
    // ------------------------------------------------------------------

    private static Mesh Garder(Mesh m, string nom)
    {
        string chemin = $"{Dossier}/{nom}.asset";
        m.name = nom;
        MeshUtility.Optimize(m);
        var ancien = AssetDatabase.LoadAssetAtPath<Mesh>(chemin);
        if (ancien == null) { AssetDatabase.CreateAsset(m, chemin); return m; }
        EditorUtility.CopySerialized(m, ancien); // le même fichier : les liens restent bons
        ancien.name = nom;
        EditorUtility.SetDirty(ancien);
        Object.DestroyImmediate(m);
        return ancien;
    }

    private static Texture2D Image(string nom, bool normale)
    {
        string chemin = Tissu + nom + ".jpg";
        if (AssetImporter.GetAtPath(chemin) is not TextureImporter i) return null;
        if (i.textureType != (normale ? TextureImporterType.NormalMap : TextureImporterType.Default) || i.maxTextureSize != 2048) { i.textureType = normale ? TextureImporterType.NormalMap : TextureImporterType.Default; i.maxTextureSize = 2048; i.SaveAndReimport(); }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(chemin);
    }

    private static Material Matiere(string nom, Color couleur, float lisse, string texture, float relief, bool transparent = false, bool sansImage = false)
    {
        string chemin = $"{Dossier}/{nom}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(chemin);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, chemin); }
        m.SetColor("_BaseColor", couleur);
        m.SetFloat("_Smoothness", lisse);
        m.SetFloat("_Metallic", 0f);
        if (texture != null)
        {
            m.SetTexture("_BaseMap", sansImage ? null : Image(texture + "_2K-JPG_Color", false));
            var n = Image(texture + "_2K-JPG_NormalGL", true);
            m.SetTexture("_BumpMap", n);
            m.SetFloat("_BumpScale", relief);
            if (n != null) m.EnableKeyword("_NORMALMAP");
        }
        if (transparent)
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_BlendModePreserveSpecular", 1f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        }
        EditorUtility.SetDirty(m);
        return m;
    }
}
