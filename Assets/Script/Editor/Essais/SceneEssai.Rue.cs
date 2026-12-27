using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public static partial class SceneEssai
{
    /// <summary>Assemble des blocs en un seul objet, avec des textures à la bonne taille (en mètres).</summary>
    private class Maconnerie
    {
        private readonly List<Vector3> points = new List<Vector3>(), normales = new List<Vector3>();
        private readonly List<Vector2> uv = new List<Vector2>();
        private readonly List<int> faces = new List<int>();
        private readonly List<(Vector3 centre, Vector3 taille)> boites = new List<(Vector3, Vector3)>();

        /// <summary>Un bloc entre deux coins. solide : on s'y cogne.</summary>
        public Maconnerie Bloc(float x1, float x2, float y1, float y2, float z1, float z2, bool solide = true)
        {
            Vector3 c = new Vector3(x1 + x2, y1 + y2, z1 + z2) * 0.5f, t = new Vector3(Mathf.Abs(x2 - x1), Mathf.Abs(y2 - y1), Mathf.Abs(z2 - z1));
            foreach (var (n, h) in new[] { (Vector3.right, Vector3.up), (Vector3.left, Vector3.up), (Vector3.forward, Vector3.up), (Vector3.back, Vector3.up), (Vector3.up, Vector3.forward), (Vector3.down, Vector3.forward) })
            {
                Vector3 d = Vector3.Cross(h, n); // la droite de la face, vue de dehors : h × n pointe à gauche de l'image
                int b = points.Count;
                foreach (var (i, j) in new[] { (-1f, -1f), (-1f, 1f), (1f, 1f), (1f, -1f) })
                {
                    Vector3 p = c + Vector3.Scale(t * 0.5f, n + d * i + h * j);
                    points.Add(p); normales.Add(n);
                    uv.Add(new Vector2(Vector3.Dot(p, new Vector3(Mathf.Abs(d.x), Mathf.Abs(d.y), Mathf.Abs(d.z))), Vector3.Dot(p, h)));
                }
                faces.AddRange(new[] { b, b + 2, b + 1, b, b + 3, b + 2 });
            }
            if (solide) boites.Add((c, t));
            return this;
        }

        public GameObject Finir(string nom, Transform parent, Material matiere)
        {
            var o = new GameObject(nom);
            o.transform.SetParent(parent, false);
            var m = new Mesh { name = nom, indexFormat = points.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            m.SetVertices(points); m.SetNormals(normales); m.SetUVs(0, uv); m.SetTriangles(faces, 0);
            // Le bon sens des faces, quel que soit l'ordre des coins
            Vector3 a = points[faces[0]], b = points[faces[1]], c = points[faces[2]];
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), normales[faces[0]]) < 0f) { faces.Reverse(); m.SetTriangles(faces, 0); }
            m.RecalculateTangents(); m.RecalculateBounds();
            o.AddComponent<MeshFilter>().sharedMesh = m;
            var rendu = o.AddComponent<MeshRenderer>();
            (rendu.sharedMaterial, rendu.motionVectorGenerationMode) = (matiere, MotionVectorGenerationMode.Camera); // un décor ne bouge jamais
            foreach (var x in boites) { var k = o.AddComponent<BoxCollider>(); (k.center, k.size) = (x.centre, x.taille); }
            return o;
        }
    }

    /// <summary>Matière avec une texture de Assets/Textures/Rue, répétée tous les « metres ».</summary>
    private static Material MatiereRue(string nom, string texture, float metres, Color teinte, float brillance = 0.1f)
    {
        string chemin = $"{Dossier}/{nom}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(chemin);
        if (m != null) return m;
        string relief = $"Assets/Textures/Rue/{texture}_relief.jpg";
        if (AssetImporter.GetAtPath(relief) is TextureImporter i && i.textureType != TextureImporterType.NormalMap) { i.textureType = TextureImporterType.NormalMap; i.SaveAndReimport(); }
        m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = teinte };
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Textures/Rue/{texture}_couleur.jpg"));
        m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(relief));
        m.EnableKeyword("_NORMALMAP");
        m.SetFloat("_Smoothness", brillance);
        m.SetTextureScale("_BaseMap", Vector2.one / metres);
        AssetDatabase.CreateAsset(m, chemin);
        return m;
    }

    private static Material MatiereAmpoule()
    {
        string chemin = $"{Dossier}/Ampoule.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(chemin);
        if (m != null) return m;
        m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.85f, 0.82f, 0.75f), globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive };
        m.EnableKeyword("_EMISSION");
        AssetDatabase.CreateAsset(m, chemin);
        return m;
    }

    /// <summary>Longueur de la rue, et où commence chaque partie.</summary>
    public const float LongueurRue = 420f, Poteaux = 50f, Facades = 150f, Souterrain = 250f, Etroite = 340f;

    /// <summary>
    /// Une rue droite de 420 m vers l'avant (+z), pour tout ce qui se passe en roulant. On roule à droite, à x = 2.
    /// Dans l'ordre : dégagé, poteaux fins à 5 m de la voiture, rue entre deux façades, tunnel, ruelle étroite. Un lampadaire tous les 25 m.
    /// </summary>
    public static GameObject Rue(Vector3 origine)
    {
        var g = Groupe("Rue", origine);
        var bitume = MatiereRue("Rue bitume", "Bitume", 4f, new Color(0.8f, 0.8f, 0.8f), 0.18f);
        var trottoir = MatiereRue("Rue trottoir", "Trottoir", 2.4f, new Color(0.95f, 0.93f, 0.9f));
        var beton = MatiereRue("Rue béton", "Beton", 4f, new Color(0.85f, 0.85f, 0.85f));
        var peinture = Matiere("Peinture", new Color(0.78f, 0.77f, 0.72f));
        var metal = Matiere("Poteau", new Color(0.3f, 0.3f, 0.32f));
        Material[] murs = { MatiereRue("Façade blanche", "Enduit", 3f, new Color(1f, 0.98f, 0.94f)), MatiereRue("Façade ocre", "EnduitUse", 3f, new Color(1f, 0.86f, 0.66f)), MatiereRue("Façade usée", "EnduitUse", 3f, Color.white) };
        var volet = Matiere("Volet", new Color(0.13f, 0.32f, 0.5f));
        var vitre = Matiere("Fenêtre", new Color(0.05f, 0.06f, 0.07f));

        new Maconnerie().Bloc(-4f, 4f, 0f, 0.012f, 0f, LongueurRue, false).Finir("Bitume", g, bitume);
        new Maconnerie().Bloc(4f, 7f, 0f, 0.14f, 0f, Souterrain - 5f).Bloc(-7f, -4f, 0f, 0.14f, 0f, Souterrain - 5f).Finir("Trottoirs", g, trottoir);
        var lignes = new Maconnerie();
        for (float z = 2f; z < Etroite - 4f; z += 7f) lignes.Bloc(-0.06f, 0.06f, 0f, 0.016f, z, z + 3f, false);
        lignes.Finir("Lignes", g, peinture);

        // Une rangée de poteaux fins, à 5 m de la voiture
        var fins = new Maconnerie();
        for (float z = Poteaux; z < Poteaux + 90f; z += 4f) fins.Bloc(6.96f, 7.04f, 0f, 2.6f, z - 0.04f, z + 0.04f);
        fins.Finir("Poteaux fins", g, metal);

        // Des façades des deux côtés, au bord du trottoir
        var (bois, vitres) = (new Maconnerie(), new Maconnerie());
        for (int cote = -1; cote <= 1; cote += 2)
        {
            float z = Facades;
            for (int i = 0; z < Facades + 80f - 0.1f; i++)
            {
                float l = 8f + (i * 5 + cote) % 3 * 2f, h = 6.5f + (i * 7 + cote + 1) % 4 * 1.3f, x = cote * 7f;
                l = Mathf.Min(l, Facades + 80f - z);
                new Maconnerie().Bloc(x, cote * 15f, 0f, h, z, z + l).Finir("Façade", g, murs[(i + cote + 1) % 3]);
                for (float f = z + 1.2f; f + 1f < z + l; f += 2.6f)
                    for (float y = 0.9f; y + 1.6f < h; y += 3f)
                    {
                        vitres.Bloc(x - cote * 0.01f, x, y, y + 1.4f, f, f + 0.9f, false);
                        bois.Bloc(x - cote * 0.05f, x, y, y + 1.4f, f - 0.46f, f - 0.02f, false).Bloc(x - cote * 0.05f, x, y, y + 1.4f, f + 0.92f, f + 1.36f, false);
                    }
                z += l;
            }
        }
        bois.Finir("Volets", g, volet);
        vitres.Finir("Fenêtres", g, vitre);

        // Un tunnel de 70 m
        float t = Souterrain, u = Souterrain + 70f;
        new Maconnerie().Bloc(5f, 6f, 0f, 5.5f, t, u).Bloc(-6f, -5f, 0f, 5.5f, t, u).Bloc(-6f, 6f, 5f, 5.8f, t, u).Finir("Tunnel", g, beton);
        // Une ruelle étroite de 60 m : 4,4 m entre les murs
        new Maconnerie().Bloc(2.2f, 8f, 0f, 7f, Etroite, Etroite + 60f).Finir("Ruelle, à droite", g, murs[1]);
        new Maconnerie().Bloc(-8f, -2.2f, 0f, 7f, Etroite, Etroite + 60f).Finir("Ruelle, à gauche", g, murs[0]);

        // Les lampadaires, à droite ; dans le tunnel, des lampes au plafond, toujours allumées
        for (float z = 12.5f; z < Etroite; z += 25f)
            if (z < t - 2f || z > u + 2f) Lampadaire(g, new Vector3(4.6f, 0.14f, z), metal);
        for (float z = t + 5f; z < u; z += 10f)
        {
            var l = Bloc("Lampe du tunnel", g, new Vector3(0f, 4.95f, z), new Vector3(0.3f, 0.08f, 1.2f), MatiereAmpoule());
            Object.DestroyImmediate(l.GetComponent<Collider>());
            var s = new GameObject("Lumière").AddComponent<Light>();
            s.transform.SetParent(g, false);
            s.transform.localPosition = new Vector3(0f, 4.6f, z);
            (s.type, s.range, s.intensity, s.color, s.shadows) = (LightType.Point, 11f, 5f, new Color(1f, 0.78f, 0.5f), LightShadows.None);
        }
        return g.gameObject;
    }

    private static void Lampadaire(Transform parent, Vector3 pied, Material metal)
    {
        var o = new GameObject("Lampadaire").transform;
        o.SetParent(parent, false);
        o.localPosition = pied;
        new Maconnerie().Bloc(-0.06f, 0.06f, 0f, 6f, -0.06f, 0.06f).Bloc(-1.6f, 0.06f, 5.95f, 6.03f, -0.04f, 0.04f, false).Finir("Mât", o, metal);
        var tete = Bloc("Lanterne", o, new Vector3(-1.5f, 5.9f, 0f), new Vector3(0.5f, 0.1f, 0.22f), MatiereAmpoule());
        Object.DestroyImmediate(tete.GetComponent<Collider>());
        var l = new GameObject("Lumière").AddComponent<Light>();
        l.transform.SetParent(o, false);
        l.transform.localPosition = new Vector3(-1.5f, 5.8f, 0f);
        l.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        (l.type, l.range, l.spotAngle, l.innerSpotAngle, l.intensity, l.color, l.shadows) = (LightType.Spot, 13f, 125f, 60f, 26f, new Color(1f, 0.72f, 0.42f), LightShadows.None);
        o.gameObject.AddComponent<LumiereDeNuit>();
    }
}
