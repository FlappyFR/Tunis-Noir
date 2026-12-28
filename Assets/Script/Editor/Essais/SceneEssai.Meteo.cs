using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public static partial class SceneEssai
{
    /// <summary>Le faux quartier de la météo (docs/METEO.md, « Ordre de création ») : une rue droite de 260 m vers +z, trois flaques, un abri, un point bas sous un pont. On roule à droite, à x = 2.</summary>
    public static readonly Vector3 RueMeteo = new Vector3(300f, 0f, -80f);
    /// <summary>Milieu des trois flaques, le long de la rue : toute la largeur (8 mm), moitié droite (15 mm), grande et profonde (40 mm).</summary>
    public static readonly float[] Flaques = { 60f, 100f, 140f };
    /// <summary>Le fond du point bas, sous le pont : 1,2 m plus bas que la rue.</summary>
    public const float PointBas = 205f;
    /// <summary>Les abris : l'arrêt de bus, l'auvent en toile et l'appentis en tôle, sur le trottoir de droite.</summary>
    public static readonly Vector3 ArretDeBus = new Vector3(5.8f, 0.14f, 20f), AuventDeToile = new Vector3(-6.2f, 0.14f, 30f), Appentis = new Vector3(-6.2f, 0.14f, 46f);

    // Hauteur de la rue : plate, avec un passage noyable
    private static float Pente(float z) { float d = Mathf.Abs(z - PointBas); return -1.2f * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(6f, 24f, d))); }
    private static float Bosse(float d, float dedans, float dehors) => 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(dedans, dehors, d));
    // Les creux, en mètres. Le premier est plat au fond : une profondeur sûre sous les quatre roues
    private static float Creuse(float x, float z) =>
        0.008f * Bosse(Mathf.Abs(z - Flaques[0]), 9f, 10.5f) * Bosse(Mathf.Abs(x), 3.4f, 3.95f)
        + 0.015f * Bosse(Mathf.Abs(z - Flaques[1]), 11f, 13f) * Bosse(Mathf.Abs(x - 2.95f), 0.75f, 1.0f)
        + 0.040f * Bosse(Mathf.Sqrt((x + 0.5f) * (x + 0.5f) + (z - Flaques[2]) * (z - Flaques[2]) * 0.35f), 0.6f, 3.3f);

    private static void ElementMeteo()
    {
        const float L = 260f;
        var g = Groupe("Quartier de la météo", RueMeteo);
        var bitume = MatiereRue("Rue bitume", "Bitume", 4f, new Color(0.8f, 0.8f, 0.8f), 0.18f);
        var trottoir = MatiereRue("Rue trottoir", "Trottoir", 2.4f, new Color(0.95f, 0.93f, 0.9f));
        var beton = MatiereRue("Rue béton", "Beton", 4f, new Color(0.85f, 0.85f, 0.85f));
        var metal = Matiere("Poteau", new Color(0.3f, 0.3f, 0.32f));
        var toile = Matiere("Volet", new Color(0.13f, 0.32f, 0.5f));

        // Route, trottoirs et terrain : une seule bande qui suit la pente
        Bande("Bitume", g, bitume, -4f, 4f, L, 0.25f, (x, z) => Pente(z) - Creuse(x, z), 4f);
        foreach (int c in new[] { -1, 1 })
        {
            Bande("Trottoir", g, trottoir, c < 0 ? -7f : 4f, c < 0 ? -4f : 7f, L, 1.5f, (x, z) => Pente(z) + 0.14f, 2.4f);
            Mur("Bordure", g, beton, c * 4f, L, z => Pente(z) - 0.05f, z => Pente(z) + 0.14f, -c);
            Bande("Terrain", g, Matiere("Sol", new Color(0.42f, 0.41f, 0.39f)), c < 0 ? -24f : 7f, c < 0 ? -7f : 24f, L, 17f, (x, z) => Pente(z) * Bosse(Mathf.Abs(x), 7f, 24f) + 0.13f, 4f);
        }
        // Deux immeubles à gauche, une ruelle de 3 m entre les deux ; un à droite
        Material[] murs = { MatiereRue("Façade ocre", "EnduitUse", 3f, new Color(1f, 0.86f, 0.66f)), MatiereRue("Façade blanche", "Enduit", 3f, new Color(1f, 0.98f, 0.94f)), MatiereRue("Façade usée", "EnduitUse", 3f, Color.white) };
        new Maconnerie().Bloc(-16f, -7.6f, 0f, 9f, 24f, 40f).Finir("Immeuble 1", g, murs[0]);
        new Maconnerie().Bloc(-16f, -7.6f, 0f, 8f, 43f, 56f).Finir("Immeuble 2", g, murs[1]);
        new Maconnerie().Bloc(7.6f, 16f, 0f, 10f, 34f, 54f).Finir("Immeuble 3", g, murs[2]);
        // Une pièce ouverte sur la rue : dedans, on n'entend que les vitres
        new Maconnerie().Bloc(7.6f, 7.9f, 0f, 3f, 8f, 10.8f).Bloc(7.6f, 7.9f, 0f, 3f, 12.2f, 15f).Bloc(7.6f, 7.9f, 2.4f, 3f, 10.8f, 12.2f).Bloc(14.7f, 15f, 0f, 3f, 8f, 15f).Bloc(7.9f, 14.7f, 0f, 3f, 8f, 8.3f).Bloc(7.9f, 14.7f, 0f, 3f, 14.7f, 15f)
            .Bloc(7.6f, 15f, 3f, 3.25f, 8f, 15f).Bloc(7.6f, 15f, 0f, 0.15f, 8f, 15f).Finir("Maison", g, murs[1]);

        // Les abris
        Son(new Maconnerie().Bloc(4.9f, 6.9f, 2.5f, 2.58f, 17.5f, 22.5f).Finir("Toit de l'arrêt", g, metal), SurfacePluie.Genre.Tole);
        new Maconnerie().Bloc(6.75f, 6.85f, 0.14f, 2.5f, 17.5f, 22.5f).Bloc(4.95f, 5.03f, 0.14f, 2.5f, 17.5f, 17.58f).Bloc(4.95f, 5.03f, 0.14f, 2.5f, 22.42f, 22.5f).Bloc(6.2f, 6.6f, 0.5f, 0.58f, 18.5f, 21.5f).Finir("Arrêt de bus", g, metal);
        Son(new Maconnerie().Bloc(-7.6f, -5.4f, 2.62f, 2.68f, 27f, 33f).Finir("Auvent en toile", g, toile), SurfacePluie.Genre.Bache);
        Son(new Maconnerie().Bloc(-7.6f, -5.2f, 2.7f, 2.74f, 44f, 48f).Finir("Appentis en tôle", g, metal), SurfacePluie.Genre.Tole);
        // Le pont, au-dessus du point bas
        new Maconnerie().Bloc(-12f, 12f, 2.6f, 3.3f, PointBas - 7f, PointBas + 7f).Bloc(-8.2f, -7.4f, -1.3f, 2.6f, PointBas - 7f, PointBas + 7f).Bloc(7.4f, 8.2f, -1.3f, 2.6f, PointBas - 7f, PointBas + 7f).Finir("Pont", g, beton);
        for (float z = 12f; z < 180f; z += 28f) Lampadaire(g, new Vector3(4.6f, 0.14f, z), metal);

        // Les creux, mesurés avec des rayons
        var carte = new GameObject("Creux de la route").AddComponent<CarteFlaques>();
        carte.transform.SetParent(g, false);
        // Un trottoir de chaque côté : l'eau ne sort pas par la bordure
        carte.transform.localPosition = new Vector3(-5f, 0f, 0f);
        carte.cases = new Vector2Int(20, 520);
        Physics.SyncTransforms();
        FabriqueMeteo.Mesurer(carte);
        GensDuQuartier(g, metal, toile);
        EauDuQuartier(g);
        VentDuQuartier(g);
        CorpsDuQuartier(g);
        ParapluiesDuQuartier(g);
        SuitesDuQuartier(g);
        NeigeDuQuartier(g);
    }
    static partial void EauDuQuartier(Transform g);
    static partial void VentDuQuartier(Transform g);
    static partial void CorpsDuQuartier(Transform g);
    static partial void ParapluiesDuQuartier(Transform g);
    static partial void SuitesDuQuartier(Transform g);
    static partial void NeigeDuQuartier(Transform g);

    private static void Son(GameObject o, SurfacePluie.Genre genre) => o.AddComponent<SurfacePluie>().genre = genre;

    // Une bande de sol, en grille, de x1 à x2 et de 0 à longueur
    private static void Bande(string nom, Transform g, Material m, float x1, float x2, float longueur, float pas, System.Func<float, float, float> hauteur, float metres)
    {
        int nx = Mathf.Max(1, Mathf.RoundToInt((x2 - x1) / pas)), nz = Mathf.RoundToInt(longueur / Mathf.Min(0.5f, pas));
        var points = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
        for (int j = 0; j <= nz; j++)
            for (int i = 0; i <= nx; i++)
            {
                float x = Mathf.Lerp(x1, x2, i / (float)nx), z = longueur * j / nz;
                points.Add(new Vector3(x, hauteur(x, z), z)); uv.Add(new Vector2(x, z));
            }
        for (int j = 0; j < nz; j++) for (int i = 0; i < nx; i++) { int a = j * (nx + 1) + i; t.AddRange(new[] { a, a + nx + 1, a + 1, a + 1, a + nx + 1, a + nx + 2 }); }
        Poser(nom, g, m, points, uv, t);
    }

    private static void Mur(string nom, Transform g, Material m, float x, float longueur, System.Func<float, float> bas, System.Func<float, float> haut, int vers)
    {
        var points = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
        for (int j = 0; j <= longueur; j++) { points.Add(new Vector3(x, bas(j), j)); points.Add(new Vector3(x, haut(j), j)); uv.Add(new Vector2(j, 0f)); uv.Add(new Vector2(j, 0.19f)); }
        for (int j = 0; j < longueur; j++) { int a = j * 2; t.AddRange(vers < 0 ? new[] { a, a + 2, a + 1, a + 1, a + 2, a + 3 } : new[] { a, a + 1, a + 2, a + 1, a + 3, a + 2 }); }
        Poser(nom, g, m, points, uv, t);
    }

    private static void Poser(string nom, Transform g, Material m, List<Vector3> points, List<Vector2> uv, List<int> t)
    {
        var o = new GameObject(nom);
        o.transform.SetParent(g, false);
        var mesh = new Mesh { name = nom, indexFormat = points.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
        mesh.SetVertices(points); mesh.SetUVs(0, uv); mesh.SetTriangles(t, 0); mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds();
        // Rangé à part : la scène reste légère
        string chemin = $"{Dossier}/Meteo {nom} {g.childCount}.asset";
        AssetDatabase.DeleteAsset(chemin);
        AssetDatabase.CreateAsset(mesh, chemin);
        o.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = o.AddComponent<MeshRenderer>();
        (r.sharedMaterial, r.motionVectorGenerationMode) = (m, MotionVectorGenerationMode.Camera);
        o.AddComponent<MeshCollider>().sharedMesh = mesh;
        o.isStatic = true;
    }
}
