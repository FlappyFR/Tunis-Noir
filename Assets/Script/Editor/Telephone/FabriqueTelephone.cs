using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Fabrique le téléphone : une forme inventée, sans marque (menu Tunis Noir > Téléphone).
/// Repère : x vers la droite de celui qui regarde l'écran, y vers le haut, z vers le dos. L'écran regarde donc vers -z.
/// </summary>
public static class FabriqueTelephone
{
    private const string Dossier = "Assets/Characters/Telephone";
    // En mètres. L'écran garde exactement le format 540 × 1170.
    private const float L = 0.0718f, H = 0.1502f, E = 0.0082f, Coin = 0.0112f, EcranL = 0.0676f, EcranH = EcranL * 1170f / 540f;

    private class Forme
    {
        public readonly List<Vector3> points = new List<Vector3>();
        public readonly List<Vector3> normales = new List<Vector3>();
        public readonly List<Vector2> uv = new List<Vector2>();
        public readonly List<List<int>> faces = new List<List<int>>();
        public int Point(Vector3 p, Vector3 n, Vector2 u = default) { points.Add(p); normales.Add(n.normalized); uv.Add(u); return points.Count - 1; }
        public void Triangle(int sous, int a, int b, int c)
        {
            while (faces.Count <= sous) faces.Add(new List<int>());
            // Le sens des triangles se déduit des normales : jamais de face à l'envers
            Vector3 n = Vector3.Cross(points[b] - points[a], points[c] - points[a]);
            if (Vector3.Dot(n, normales[a] + normales[b] + normales[c]) < 0f) (b, c) = (c, b);
            faces[sous].Add(a); faces[sous].Add(b); faces[sous].Add(c);
        }
        public Mesh Finir()
        {
            var m = new Mesh { subMeshCount = faces.Count };
            m.SetVertices(points); m.SetNormals(normales); m.SetUVs(0, uv);
            for (int i = 0; i < faces.Count; i++) m.SetTriangles(faces[i], i);
            m.RecalculateTangents(); m.RecalculateBounds();
            return m;
        }
    }

    // Contour d'un rectangle aux coins ronds : place et direction vers l'extérieur
    private static List<(Vector2 p, Vector2 n)> Contour(float l, float h, float rayon, int parCoin = 9)
    {
        var c = new List<(Vector2, Vector2)>();
        for (int k = 0; k < 4; k++)
        {
            Vector2 centre = new Vector2((k is 0 or 3 ? 1f : -1f) * (l * 0.5f - rayon), (k < 2 ? 1f : -1f) * (h * 0.5f - rayon));
            for (int i = 0; i <= parCoin; i++)
            {
                float a = (k * 90f + 90f * i / parCoin) * Mathf.Deg2Rad;
                var n = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                c.Add((centre + n * rayon, n));
            }
        }
        return c;
    }

    // Une plaque arrondie de z0 (devant) à z1 (derrière), aux bords adoucis. Sous-objets : tranche, face avant, face arrière.
    private static void Plaque(Forme f, Vector2 centre, float l, float h, float rayon, float z0, float z1, float bord, int tranche, int avant, int arriere)
    {
        const int Pas = 4;
        var contour = Contour(l, h, rayon);
        int n = contour.Count;
        var profil = new List<(float retrait, float z, float dehors, float versZ)>();
        for (int i = 0; i <= Pas; i++) { float a = Mathf.PI * 0.5f * i / Pas; profil.Add((bord * (1f - Mathf.Sin(a)), z0 + bord * (1f - Mathf.Cos(a)), Mathf.Sin(a), -Mathf.Cos(a))); }
        for (int i = 0; i <= Pas; i++) { float a = Mathf.PI * 0.5f * i / Pas; profil.Add((bord * (1f - Mathf.Cos(a)), z1 - bord * (1f - Mathf.Sin(a)), Mathf.Cos(a), Mathf.Sin(a))); }
        int debut = f.points.Count;
        foreach (var (retrait, z, dehors, versZ) in profil)
            foreach (var (p, d) in contour) f.Point((Vector3)(centre + p - d * retrait) + Vector3.forward * z, (Vector3)(d * dehors) + Vector3.forward * versZ);
        for (int r = 0; r + 1 < profil.Count; r++)
            for (int i = 0; i < n; i++)
            {
                int a = debut + r * n + i, b = debut + r * n + (i + 1) % n;
                f.Triangle(tranche, a, b, a + n); f.Triangle(tranche, b, b + n, a + n);
            }
        if (avant >= 0) Fond(f, centre, l - 2f * bord, h - 2f * bord, rayon - bord, z0, -1f, avant);
        if (arriere >= 0) Fond(f, centre, l - 2f * bord, h - 2f * bord, rayon - bord, z1, 1f, arriere);
    }

    private static void Fond(Forme f, Vector2 centre, float l, float h, float rayon, float z, float sens, int sous)
    {
        var contour = Contour(l, h, Mathf.Max(0.0002f, rayon));
        Vector2 Uv(Vector2 p) => new Vector2(p.x / l + 0.5f, p.y / h + 0.5f);
        int milieu = f.Point((Vector3)centre + Vector3.forward * z, Vector3.forward * sens, new Vector2(0.5f, 0.5f)), debut = f.points.Count;
        foreach (var (p, _) in contour) f.Point((Vector3)(centre + p) + Vector3.forward * z, Vector3.forward * sens, Uv(p));
        for (int i = 0; i < contour.Count; i++) f.Triangle(sous, milieu, debut + i, debut + (i + 1) % contour.Count);
    }

    [MenuItem("Tunis Noir/Téléphone/Fabriquer le téléphone")]
    public static string Fabriquer()
    {
        System.IO.Directory.CreateDirectory(Dossier);
        AssetDatabase.Refresh();
        // Sous-objets : 0 cadre, 1 verre noir, 2 dos, 3 objectifs, 4 flash
        var f = new Forme();
        float avant = -E * 0.5f, dos = E * 0.5f;
        Plaque(f, Vector2.zero, L, H, Coin, avant, dos, 0.0019f, 0, 1, 2);
        // Bloc des objectifs : en haut à gauche vu de dos, donc à droite vu de l'écran
        var bloc = new Vector2(L * 0.5f - 0.0205f, H * 0.5f - 0.0205f);
        Plaque(f, bloc, 0.031f, 0.031f, 0.0085f, dos - 0.0002f, dos + 0.0016f, 0.0007f, 0, -1, 2);
        foreach (var d in new[] { new Vector2(0.0065f, 0.0065f), new Vector2(-0.0065f, -0.0065f) })
        {
            Plaque(f, bloc + d, 0.0132f, 0.0132f, 0.0066f, dos, dos + 0.003f, 0.0005f, 0, -1, 0);
            Fond(f, bloc + d, 0.0104f, 0.0104f, 0.0052f, dos + 0.00305f, 1f, 3);
        }
        Vector2 led = bloc + new Vector2(-0.0068f, 0.0068f);
        Fond(f, led, 0.0052f, 0.0052f, 0.0026f, dos + 0.00165f, 1f, 4);
        Fond(f, bloc + new Vector2(0.0068f, -0.0068f), 0.0022f, 0.0022f, 0.0011f, dos + 0.00165f, 1f, 3); // micro
        // Boutons, sur la tranche droite
        Bouton(f, new Vector2(L * 0.5f, 0.022f), 0.0108f);
        Bouton(f, new Vector2(L * 0.5f, 0.0385f), 0.0142f);
        // Port de charge et petits trous du haut-parleur, sur la tranche du bas
        var noir = 1;
        Trou(f, 0f, 0.0088f, 0.0028f, noir);
        for (int i = 0; i < 5; i++) Trou(f, 0.0125f + i * 0.0032f, 0.0015f, 0.0015f, noir);
        var corps = Garder(f.Finir(), "Telephone_corps");

        var e = new Forme();
        Fond(e, Vector2.zero, EcranL, EcranH, 0.0094f, avant - 0.00006f, -1f, 0);
        var ecran = Garder(e.Finir(), "Telephone_ecran");
        // Objectif de devant et écouteur, posés sur l'écran
        var o = new Forme();
        Fond(o, new Vector2(0f, EcranH * 0.5f - 0.0048f), 0.0038f, 0.0038f, 0.0019f, avant - 0.00012f, -1f, 0);
        var objectif = Garder(o.Finir(), "Telephone_objectif");

        Material cadre = Matiere("Telephone_cadre", new Color(0.17f, 0.18f, 0.2f), 0.92f, 0.62f), verre = Matiere("Telephone_verre", new Color(0.006f, 0.006f, 0.008f), 0f, 0.93f),
                 arriere = Matiere("Telephone_dos", new Color(0.035f, 0.05f, 0.075f), 0.15f, 0.7f), lentille = Matiere("Telephone_lentille", new Color(0.01f, 0.012f, 0.03f), 0.3f, 0.97f),
                 flash = Matiere("Telephone_flash", new Color(0.9f, 0.86f, 0.72f), 0f, 0.8f), image = Matiere("Telephone_ecran", Color.black, 0f, 0.93f);
        image.EnableKeyword("_EMISSION");
        // Blanc dans la matière, sinon Unity coupe l'émission ; TelephoneEnMain règle la vraie lumière
        image.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        image.SetColor("_EmissionColor", Color.white);

        flash.EnableKeyword("_EMISSION");
        flash.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        flash.SetColor("_EmissionColor", Color.white);

        var g = new GameObject("Telephone");
        g.AddComponent<MeshFilter>().sharedMesh = corps;
        g.AddComponent<MeshRenderer>().sharedMaterials = new[] { cadre, verre, arriere, lentille, flash };
        Enfant(g, "Ecran", ecran, image);
        Enfant(g, "Objectif", objectif, verre);
        var lueur = new GameObject("Lueur").AddComponent<Light>();
        lueur.transform.SetParent(g.transform, false);
        lueur.transform.SetLocalPositionAndRotation(new Vector3(0f, 0f, avant - 0.004f), Quaternion.Euler(0f, 180f, 0f));
        (lueur.type, lueur.spotAngle, lueur.innerSpotAngle, lueur.range, lueur.intensity, lueur.shadows, lueur.color) = (LightType.Spot, 140f, 40f, 0.8f, 0f, LightShadows.None, new Color(0.78f, 0.87f, 1f));
        lueur.enabled = false;
        var led0 = new GameObject("Flash");
        led0.transform.SetParent(g.transform, false);
        led0.transform.localPosition = (Vector3)led + Vector3.forward * (dos + 0.004f); // regarde vers l'arrière du téléphone
        var prefab = PrefabUtility.SaveAsPrefabAsset(g, Dossier + "/Telephone.prefab");
        Object.DestroyImmediate(g);

        var r = Resources.Load<ReglagesTelephone>("Reglages/ReglagesTelephone");
        if (r == null) { r = ScriptableObject.CreateInstance<ReglagesTelephone>(); AssetDatabase.CreateAsset(r, "Assets/Resources/Reglages/ReglagesTelephone.asset"); }
        r.modele = prefab;
        EditorUtility.SetDirty(r);
        AssetDatabase.SaveAssets();
        return $"téléphone fabriqué : {corps.vertexCount + ecran.vertexCount} sommets";
    }

    private static void Bouton(Forme f, Vector2 place, float longueur)
    {
        // Une petite barre arrondie qui dépasse de 0,6 mm
        const int N = 6;
        int debut = f.points.Count;
        for (int k = 0; k < 2; k++)
            for (int i = 0; i <= N; i++)
            {
                float a = Mathf.PI * i / N;
                var n = new Vector3(Mathf.Sin(a), 0f, -Mathf.Cos(a));
                f.Point(new Vector3(place.x - 0.0004f + n.x * 0.001f, place.y + (k == 0 ? -0.5f : 0.5f) * longueur, n.z * 0.0013f), n);
            }
        for (int i = 0; i < N; i++) { int a = debut + i, b = a + N + 1; f.Triangle(0, a, a + 1, b); f.Triangle(0, a + 1, b + 1, b); }
    }

    private static void Trou(Forme f, float x, float largeur, float haut, int sous)
    {
        var contour = Contour(largeur, haut, Mathf.Min(largeur, haut) * 0.49f, 4);
        float y = -H * 0.5f - 0.00004f;
        int milieu = f.Point(new Vector3(x, y, 0f), Vector3.down), debut = f.points.Count;
        foreach (var (p, _) in contour) f.Point(new Vector3(x + p.x, y, p.y), Vector3.down);
        for (int i = 0; i < contour.Count; i++) f.Triangle(sous, milieu, debut + i, debut + (i + 1) % contour.Count);
    }

    private static void Enfant(GameObject g, string nom, Mesh m, Material mat)
    {
        var e = new GameObject(nom);
        e.transform.SetParent(g.transform, false);
        e.AddComponent<MeshFilter>().sharedMesh = m;
        var r = e.AddComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    private static Mesh Garder(Mesh m, string nom)
    {
        string chemin = $"{Dossier}/{nom}.asset";
        m.name = nom;
        var ancien = AssetDatabase.LoadAssetAtPath<Mesh>(chemin);
        if (ancien == null) { AssetDatabase.CreateAsset(m, chemin); return m; }
        EditorUtility.CopySerialized(m, ancien);
        Object.DestroyImmediate(m);
        return ancien;
    }

    private static Material Matiere(string nom, Color couleur, float metal, float lisse)
    {
        string chemin = $"{Dossier}/{nom}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(chemin);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, chemin); }
        m.SetColor("_BaseColor", couleur);
        m.SetFloat("_Metallic", metal);
        m.SetFloat("_Smoothness", lisse);
        EditorUtility.SetDirty(m);
        return m;
    }
}
