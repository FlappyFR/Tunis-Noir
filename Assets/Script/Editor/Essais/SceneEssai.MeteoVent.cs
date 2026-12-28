using UnityEditor;
using UnityEngine;

public static partial class SceneEssai
{
    /// <summary>L'enseigne mal fixée et la branche du palmier : ce qui peut tomber dans le faux quartier.</summary>
    public static readonly Vector3 EnseigneMalFixee = new Vector3(-6.7f, 4.4f, 26.2f), PiedDuPalmier = new Vector3(9.5f, 0.13f, 66f);

    // Deux parasols, entre les tables de la terrasse
    private static Parasol[] Parasols(Transform g, Material metal)
    {
        var tissu = Matiere("Parasol", new Color(0.62f, 0.20f, 0.14f));
        var tous = new Parasol[2];
        for (int i = 0; i < 2; i++)
        {
            var o = new GameObject("Parasol " + (i + 1)).transform;
            o.SetParent(g, false); o.localPosition = new Vector3(-4.75f, 0.14f, 35.55f + i * 1.9f);
            Mobile(Rond("Mât", o, Vector3.up * 1.15f, 0.045f, 2.3f, Vector3.up, metal)); Mobile(Rond("Pied", o, Vector3.up * 0.04f, 0.45f, 0.08f, Vector3.up, metal));
            // Un cône à huit pans, l'origine en haut du mât
            var t = new GameObject("Toile"); t.transform.SetParent(o, false); t.transform.localPosition = Vector3.up * 2.32f;
            string chemin = $"{Dossier}/Meteo Parasol.asset";
            var m = AssetDatabase.LoadAssetAtPath<Mesh>(chemin);
            if (m == null) AssetDatabase.CreateAsset(m = Cone(1.05f, 0.34f), chemin);
            t.AddComponent<MeshFilter>().sharedMesh = m; t.AddComponent<MeshRenderer>().sharedMaterial = tissu;
            var c = t.AddComponent<MeshCollider>(); c.sharedMesh = m;
            t.AddComponent<SurfacePluie>().genre = SurfacePluie.Genre.Bache;
            tous[i] = o.gameObject.AddComponent<Parasol>(); tous[i].toile = t.transform;
        }
        return tous;
    }

    // Des deux côtés : il se voit aussi d'en dessous
    private static Mesh Cone(float rayon, float haut)
    {
        var p = new Vector3[48]; var f = new int[48];
        for (int k = 0; k < 8; k++)
        {
            Vector3 B(int i) => Quaternion.Euler(0f, i * 45f, 0f) * new Vector3(0f, -haut, rayon);
            (p[k * 6], p[k * 6 + 1], p[k * 6 + 2], p[k * 6 + 3], p[k * 6 + 4], p[k * 6 + 5]) = (Vector3.zero, B(k), B(k + 1), Vector3.down * 0.01f, B(k + 1), B(k));
        }
        for (int i = 0; i < 48; i++) f[i] = i;
        var m = new Mesh { name = "Parasol", vertices = p, triangles = f, uv = System.Array.ConvertAll(p, q => new Vector2(q.x, q.z)) };
        m.RecalculateNormals(); m.RecalculateBounds();
        return m;
    }

    // Tout ce que le vent fait bouger (docs/METEO.md, partie 2)
    static partial void VentDuQuartier(Transform g)
    {
        var metal = Matiere("Poteau", new Color(0.3f, 0.3f, 0.32f)); var bois = Matiere("Bois", new Color(0.33f, 0.20f, 0.11f)); var bleu = Matiere("Volet", new Color(0.13f, 0.32f, 0.5f));
        var feuille = Matiere("Palme", new Color(0.17f, 0.27f, 0.10f)); var peinte = Matiere("Enseigne", new Color(0.72f, 0.62f, 0.38f)); var gris = Matiere("Rideau", new Color(0.42f, 0.43f, 0.45f)); var noir = Matiere("Trou", new Color(0.015f, 0.015f, 0.015f));
        var v = new GameObject("Au vent").transform; v.SetParent(g, false);
        Transform Leger(string nom, Vector3 p, float yaw)
        {
            var o = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PreparerLeSillage.Dossier + nom + ".prefab"));
            o.transform.SetParent(v, false); o.transform.SetLocalPositionAndRotation(p, Quaternion.Euler(0f, yaw, 0f));
            return o.transform;
        }
        string[] petits = { "Feuille 1", "Papier à plat", "Sachet noir", "Feuille 2", "Papier froissé", "Sachet blanc", "Feuille 3", "Sachet bleu" };
        for (int i = 0; i < 24; i++) { float z = 14f + i * 3.7f + (i * 53 % 7) * 0.2f; Leger(petits[i % petits.Length], new Vector3((i % 2 == 0 ? 1f : -1f) * (3.7f - (i * 37 % 11) * 0.05f), Pente(z) + 0.012f, z), i * 77f); }
        // Le linge, sur un fil au bord du trottoir
        foreach (float z in new[] { 57.5f, 62.5f }) Mobile(Poser("Poteau à linge", v, new Vector3(6.6f, 0.14f, z), new Vector3(0.05f, 2.1f, 0.05f), metal));
        Mobile(Poser("Fil", v, new Vector3(6.6f, 2.19f, 60f), new Vector3(0.012f, 0.012f, 5f), metal));
        Leger("Linge blanc", new Vector3(6.6f, 2.19f, 58.5f), 90f); Leger("Linge rouge", new Vector3(6.6f, 2.19f, 59.6f), 90f); Leger("Linge bleu", new Vector3(6.6f, 2.19f, 60.6f), 90f); Leger("Linge blanc", new Vector3(6.6f, 2.19f, 61.6f), 90f);

        // Une enseigne pendue à sa potence
        Mobile(Poser("Potence", v, new Vector3(7f, 3.6f, 44f), new Vector3(1.2f, 0.04f, 0.04f), metal));
        var e = new GameObject("Enseigne").transform; e.SetParent(v, false); e.localPosition = new Vector3(6.95f, 3.6f, 44f);
        Mobile(Poser("Panneau", e, new Vector3(0f, -0.72f, 0f), new Vector3(0.95f, 0.62f, 0.04f), peinte)); foreach (float x in new[] { -0.35f, 0.35f }) Mobile(Poser("Chaînette", e, new Vector3(x, -0.12f, 0f), new Vector3(0.012f, 0.12f, 0.012f), metal));
        e.gameObject.AddComponent<AuVent>().genre = AuVent.Genre.Enseigne;
        // Un volet resté ouvert contre la façade d'en face
        var o1 = new GameObject("Volet").transform; o1.SetParent(v, false); o1.SetLocalPositionAndRotation(new Vector3(-7.55f, 1.5f, 52.4f), Quaternion.Euler(0f, 90f, 0f));
        Mobile(Poser("Battant", o1, new Vector3(-0.26f, 0f, 0.025f), new Vector3(0.5f, 1.2f, 0.035f), bleu));
        o1.gameObject.AddComponent<AuVent>().genre = AuVent.Genre.Volet;
        // La boutique fermée par un rideau
        Mobile(Poser("Vitrine", v, new Vector3(7.585f, 0.14f, 50f), new Vector3(0.02f, 2.35f, 2.5f), noir)); Mobile(Poser("Caisson", v, new Vector3(7.5f, 2.5f, 50f), new Vector3(0.24f, 0.26f, 2.7f), gris));
        var r = new GameObject("Rideau de fer").transform; r.SetParent(v, false); r.SetLocalPositionAndRotation(new Vector3(7.52f, 2.5f, 50f), Quaternion.Euler(0f, -90f, 0f));
        var rideau = r.gameObject.AddComponent<RideauDeFer>(); rideau.tablier = Mobile(Bloc("Tablier", r, new Vector3(0f, -1.17f, 0f), new Vector3(2.5f, 2.35f, 0.03f), gris));

        // Le palmier, et sa branche morte
        var p0 = new GameObject("Palmier").transform; p0.SetParent(v, false); p0.localPosition = PiedDuPalmier;
        for (int i = 0; i < 7; i++) Mobile(Rond("Tronc", p0, new Vector3(-0.02f * i * i * 0.5f, 0.45f + i * 0.88f, 0f), 0.36f - i * 0.018f, 0.92f, new Vector3(-0.02f * i, 1f, 0f), bois));
        var touffe = new GameObject("Touffe").transform; touffe.SetParent(p0, false); touffe.localPosition = new Vector3(-0.38f, 6.2f, 0f);
        for (int i = 0; i < 14; i++)
        {
            var palme = new GameObject("Palme").transform; palme.SetParent(touffe, false); palme.localRotation = Quaternion.Euler(-28f + (i * 5 % 7) * 9f, i * 360f / 14f, 0f);
            for (int k = 0; k < 4; k++) { var s = Mobile(Poser("Feuilles", palme, new Vector3(0f, 0.02f - 0.09f * k * k, 0.32f + k * 0.55f), new Vector3(0.46f - 0.09f * k, 0.015f, 0.62f), feuille)); s.localRotation = Quaternion.Euler(8f + k * 13f, 0f, 0f); }
        }
        var bat = p0.gameObject.AddComponent<AuVent>(); (bat.genre, bat.touffe) = (AuVent.Genre.Palmier, touffe);

        Chute("Enseigne mal fixée", v, EnseigneMalFixee, 14f, t => { Mobile(Poser("Planche", t, new Vector3(0f, -0.3f, 0f), new Vector3(1.3f, 0.6f, 0.05f), peinte)); });
        Chute("Branche morte", v, new Vector3(7.9f, 5.8f, 66f), 8f, t => { Mobile(Rond("Bois", t, Vector3.zero, 0.09f, 2.4f, Vector3.right, bois)); for (int k = 0; k < 5; k++) Mobile(Poser("Feuilles", t, new Vector3(-0.9f + k * 0.4f, 0.02f, k % 2 == 0 ? 0.25f : -0.25f), new Vector3(0.12f, 0.02f, 0.5f), feuille)); });
        Chute("Vieille antenne", v, new Vector3(7.2f, 9.6f, 37f), 6f, t => { Mobile(Rond("Tige", t, Vector3.zero, 0.04f, 1.8f, Vector3.right, metal)); for (int k = 0; k < 4; k++) Mobile(Rond("Brin", t, new Vector3(-0.7f + k * 0.45f, 0f, 0f), 0.02f, 0.7f, Vector3.forward, metal)); });
    }

    private static void Chute(string nom, Transform g, Vector3 place, float masse, System.Action<Transform> batir)
    {
        var t = new GameObject(nom).transform; t.SetParent(g, false); t.localPosition = place;
        batir(t);
        t.gameObject.AddComponent<PointDeChute>().masse = masse;
    }
}
