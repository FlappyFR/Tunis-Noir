using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Un bandage enroulé autour d'un bras, d'une main ou d'une jambe. Il est taillé sur le vêtement ou la peau de la personne, puis suit ses os :
/// quel que soit le modèle, il ne traverse pas et ne flotte pas.
/// </summary>
public static class Bandage
{
    private const string Nom = "Bandage";
    private const int Tours = 28, Anneaux = 18;
    private static readonly Dictionary<(Mesh, Transform, ZoneDuCorps), Mesh> tailles = new Dictionary<(Mesh, Transform, ZoneDuCorps), Mesh>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Vider() => tailles.Clear();

    /// <summary>Enroule un bandage sur cette partie du corps. Faux : elle ne se bande pas (torse, tête) ou le modèle ne s'y prête pas.</summary>
    public static bool Poser(EtatBlesse e, ZoneDuCorps zone, int cote)
    {
        var s = e.Corps.Squelette;
        if (cote is not (0 or 1) || !s.Valide) return false;
        var bras = s.Bras[cote];
        var jambe = s.Jambes[cote];
        (Transform de, Transform a, Vector2 part) = zone switch
        {
            ZoneDuCorps.Main => (bras.bas, bras.pointe, new Vector2(0.12f, 0.92f)), ZoneDuCorps.AvantBras => (bras.milieu, bras.bas, new Vector2(0.38f, 0.8f)),
            ZoneDuCorps.Bras or ZoneDuCorps.Epaule => (bras.haut, bras.milieu, new Vector2(0.42f, 0.8f)), ZoneDuCorps.Cuisse => (jambe.haut, jambe.milieu, new Vector2(0.45f, 0.75f)),
            ZoneDuCorps.Genou => (jambe.milieu, jambe.bas, new Vector2(0.03f, 0.27f)), ZoneDuCorps.Mollet => (jambe.milieu, jambe.bas, new Vector2(0.25f, 0.6f)), _ => (null, null, Vector2.zero),
        };
        if (de == null || a == null) return false;
        string nom = $"{Nom} {de.name}";
        foreach (Transform t in s.Animator.transform) if (t.name == nom) return true; // déjà bandé là
        Mesh mieux = null;
        SkinnedMeshRenderer peau = null;
        float large = 0f;
        foreach (var r in s.Animator.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            if (r.name is "Gilet" || r.name.StartsWith(Nom) || r.sharedMesh == null || !r.sharedMesh.isReadable) continue;
            var m = Tailler(r, de, a, part, zone, out float rayon);
            if (m != null && rayon > large) (mieux, peau, large) = (m, r, rayon); // le plus à l'extérieur : la manche plutôt que la peau
        }
        if (mieux == null) return false;
        var g = new GameObject(nom) { layer = peau.gameObject.layer };
        g.transform.SetParent(s.Animator.transform, false);
        var b = g.AddComponent<SkinnedMeshRenderer>();
        (b.sharedMesh, b.bones, b.rootBone, b.sharedMaterial) = (mieux, peau.bones, peau.rootBone, ReglagesProtections.ParDefaut.matiereBandage);
        (b.localBounds, b.updateWhenOffscreen) = (peau.localBounds, peau.updateWhenOffscreen);
        return true;
    }

    /// <summary>Nombre de bandages portés (essais).</summary>
    public static int Nombre(EtatBlesse e) { int n = 0; foreach (Transform t in e.Corps.Squelette.Animator.transform) if (t.name.StartsWith(Nom)) n++; return n; }

    /// <summary>Retire tous les bandages de cette personne.</summary>
    public static void Retirer(EtatBlesse e)
    {
        var s = e.Corps.Squelette;
        if (s == null || s.Animator == null) return;
        for (int i = s.Animator.transform.childCount - 1; i >= 0; i--)
        {
            var t = s.Animator.transform.GetChild(i);
            if (!t.name.StartsWith(Nom)) continue;
            t.name = "Ancien pansement";
            Object.Destroy(t.gameObject);
        }
    }

    // Des rayons partent de l'os vers dehors : on garde le dernier point touché, dans la forme d'origine du vêtement
    private static Mesh Tailler(SkinnedMeshRenderer r, Transform de, Transform a, Vector2 part, ZoneDuCorps zone, out float rayon)
    {
        rayon = 0f;
        int numero = System.Array.IndexOf(r.bones, de);
        if (numero < 0) return null;
        var cle = (r.sharedMesh, (Transform)null, zone);
        cle.Item2 = de;
        if (tailles.TryGetValue(cle, out var fait)) { if (fait != null) rayon = fait.bounds.extents.magnitude; return fait; }
        var liens = r.sharedMesh.bindposes;
        Vector3[] p = r.sharedMesh.vertices;
        var poids = r.sharedMesh.boneWeights;
        var tri = r.sharedMesh.triangles;
        Matrix4x4 os = liens[numero].inverse;
        Vector3 debut = os.MultiplyPoint3x4(Vector3.zero), fin = os.MultiplyPoint3x4(de.InverseTransformPoint(a.position)), axe = fin - debut;
        float echelle = 1f / Mathf.Max(1e-5f, axe.magnitude) * Vector3.Distance(de.position, a.position); // forme d'origine → mètres
        axe.Normalize();
        Vector3 u = Vector3.Cross(axe, Mathf.Abs(axe.y) < 0.8f ? Vector3.up : Vector3.right).normalized, v = Vector3.Cross(axe, u);
        var pris = new List<int>();
        bool Suit(int k) => poids[k].boneIndex0 == numero || poids[k].boneIndex1 == numero && poids[k].weight1 > 0.25f;
        for (int t = 0; t < tri.Length; t += 3) if (Suit(tri[t]) && Suit(tri[t + 1]) && Suit(tri[t + 2])) pris.Add(t);
        tailles[cle] = null;
        if (pris.Count < 12) return null;

        var loin = new float[Anneaux + 1, Tours];
        var suit = new BoneWeight[Anneaux + 1, Tours];
        int rates = 0;
        float longueur = Vector3.Distance(debut, fin);
        for (int i = 0; i <= Anneaux; i++)
            for (int k = 0; k < Tours; k++)
            {
                Vector3 c = debut + axe * (longueur * Mathf.Lerp(part.x, part.y, i / (float)Anneaux));
                float angle = k * Mathf.PI * 2f / Tours;
                Vector3 d = u * Mathf.Cos(angle) + v * Mathf.Sin(angle);
                foreach (int t in pris)
                {
                    if (!Coupe(c, d, p[tri[t]], p[tri[t + 1]], p[tri[t + 2]], out float l, out Vector3 b) || l * echelle > 0.2f || l <= loin[i, k]) continue;
                    loin[i, k] = l;
                    suit[i, k] = poids[tri[t + (b.x > b.y ? b.x > b.z ? 0 : 2 : b.y > b.z ? 1 : 2)]];
                }
                if (loin[i, k] <= 0f) rates++;
            }
        if (rates > (Anneaux + 1) * Tours * 0.3f) return null;
        // Les trous prennent la valeur de leurs voisins, puis on tend le tissu
        for (int passe = 0; passe < 8; passe++)
        {
            var avant = (float[,])loin.Clone();
            for (int i = 0; i <= Anneaux; i++)
                for (int k = 0; k < Tours; k++)
                {
                    int g = (k + Tours - 1) % Tours, h = (k + 1) % Tours, haut = Mathf.Min(Anneaux, i + 1), bas = Mathf.Max(0, i - 1);
                    float m = 0f;
                    int n = 0;
                    foreach (float x in new[] { avant[i, g], avant[i, h], avant[haut, k], avant[bas, k] }) if (x > 0f) { m += x; n++; }
                    if (n == 0) continue;
                    if (avant[i, k] <= 0f) { loin[i, k] = m / n; suit[i, k] = avant[i, g] > 0f ? suit[i, g] : avant[i, h] > 0f ? suit[i, h] : avant[haut, k] > 0f ? suit[haut, k] : suit[bas, k]; }
                    else loin[i, k] = Mathf.Max(avant[i, k], m / n * 0.998f);
                }
        }
        var points = new Vector3[(Anneaux + 3) * (Tours + 1)];
        var uv = new Vector2[points.Length];
        var w = new BoneWeight[points.Length];
        var faces = new List<int>();
        float large = longueur * echelle * (part.y - part.x);
        for (int i = -1; i <= Anneaux + 1; i++)
            for (int k = 0; k <= Tours; k++)
            {
                int q = Mathf.Clamp(i, 0, Anneaux), kk = k % Tours, n = (i + 1) * (Tours + 1) + k;
                float s = q / (float)Anneaux, tour = k / (float)Tours;
                // Les tours de bande se recouvrent en biais, un peu en relief
                float bande = Mathf.Repeat(s * large / 0.022f + tour, 1f), e = i != q ? 0f : 0.0028f + 0.0016f * bande;
                Vector3 d = u * Mathf.Cos(tour * Mathf.PI * 2f) + v * Mathf.Sin(tour * Mathf.PI * 2f);
                points[n] = debut + axe * (longueur * Mathf.Lerp(part.x, part.y, s)) + d * (loin[q, kk] + e / echelle);
                uv[n] = new Vector2(tour * 1.4f, s * large / 0.2f);
                w[n] = suit[q, kk];
                rayon += loin[q, kk] * echelle;
                if (i > Anneaux || k == Tours) continue;
                faces.AddRange(new[] { n, n + 1, n + Tours + 2, n, n + Tours + 2, n + Tours + 1 });
            }
        rayon /= points.Length;
        var forme = new Mesh { name = $"{Nom} {zone}", vertices = points, uv = uv, triangles = faces.ToArray(), boneWeights = w, bindposes = liens };
        forme.RecalculateNormals();
        var normales = forme.normals;
        // Vers dehors, quel que soit le sens du repère ; la couture se referme
        int milieu = (Anneaux / 2 + 1) * (Tours + 1);
        if (Vector3.Dot(normales[milieu], points[milieu] - (debut + axe * Vector3.Dot(points[milieu] - debut, axe))) < 0f)
        {
            for (int t = 0; t < faces.Count; t += 3) (faces[t + 1], faces[t + 2]) = (faces[t + 2], faces[t + 1]);
            forme.triangles = faces.ToArray();
            forme.RecalculateNormals();
            normales = forme.normals;
        }
        for (int i = 0; i < Anneaux + 3; i++) { int x = i * (Tours + 1), y = x + Tours; normales[x] = normales[y] = (normales[x] + normales[y]).normalized; }
        forme.normals = normales;
        forme.RecalculateTangents();
        forme.RecalculateBounds();
        tailles[cle] = forme;
        return forme;
    }

    private static bool Coupe(Vector3 o, Vector3 d, Vector3 a, Vector3 b, Vector3 c, out float loin, out Vector3 part)
    {
        (loin, part) = (0f, default);
        Vector3 e1 = b - a, e2 = c - a, h = Vector3.Cross(d, e2);
        float det = Vector3.Dot(e1, h);
        if (Mathf.Abs(det) < 1e-14f) return false;
        Vector3 s = o - a, q = Vector3.Cross(s, e1);
        float x = Vector3.Dot(s, h) / det, y = Vector3.Dot(d, q) / det;
        if (x < 0f || y < 0f || x + y > 1f) return false;
        loin = Vector3.Dot(e2, q) / det;
        part = new Vector3(1f - x - y, x, y);
        return loin > 0f;
    }
}
