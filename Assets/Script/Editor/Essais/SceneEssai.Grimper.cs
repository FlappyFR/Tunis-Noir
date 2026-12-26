using UnityEngine;

public static partial class SceneEssai
{
    /// <summary>Grimper : murs, vides, toits à sauter, balcons et échelle. L'arête de chaque mur est en z = 0 de sa rangée, il arrive du côté -z.</summary>
    private static void ElementGrimper()
    {
        var beton = Matiere("Beton", new Color(0.55f, 0.54f, 0.52f), 2f);
        var metal = Matiere("Metal", new Color(0.32f, 0.33f, 0.35f));
        var murs = Groupe("Murs à grimper", new Vector3(40f, 0f, 100f));
        (float h, float e, float plafond)[] liste = { (0.3f, 3f, 0f), (0.5f, 0.3f, 0f), (0.9f, 0.4f, 0f), (0.9f, 3f, 0f), (1.4f, 3f, 0f), (2.2f, 3f, 0f), (2.8f, 3f, 0f), (1.4f, 3f, 1.3f), (1.4f, 3f, 0.6f), (2.2f, 0.25f, 0f) };
        for (int i = 0; i < liste.Length; i++)
        {
            var m = liste[i];
            Poser($"Mur de {m.h} m, épais de {m.e} m" + (m.plafond > 0f ? $", plafond à {m.plafond} m" : ""), murs, new Vector3(i * 8f, 0f, m.e * 0.5f), new Vector3(4f, m.h, m.e), beton);
            if (m.plafond > 0f) Poser("Plafond", murs, new Vector3(i * 8f, m.h + m.plafond, 1.7f), new Vector3(4f, 2f, 3f), beton);
        }
        // Vides : le bord est en z = 0 et le toit s'étend vers +z. Celui de 3 m est long de 24 m, pour le longer.
        var vides = Groupe("Bords à descendre", new Vector3(40f, 0f, 130f));
        (float h, float x, float l)[] bords = { (0.3f, 0f, 5f), (0.8f, 8f, 5f), (1.4f, 16f, 5f), (3f, 36f, 24f), (5f, 54f, 5f), (7f, 62f, 5f) };
        foreach (var b in bords) Poser($"Toit de {b.h} m", vides, new Vector3(b.x, 0f, 4f), new Vector3(b.l, b.h, 8f), beton);
        // Toits de 5 m séparés par une rue
        var toits = Groupe("Toits à sauter", new Vector3(40f, 0f, 165f));
        float[] rues = { 3f, 5f, 6f, 8f };
        for (int i = 0; i < rues.Length; i++)
        {
            Poser($"Départ, rue de {rues[i]} m", toits, new Vector3(i * 10f, 0f, -8f), new Vector3(5f, 5f, 16f), beton); // le bord est en z = 0
            Poser($"Arrivée, rue de {rues[i]} m", toits, new Vector3(i * 10f, 0f, rues[i] + 4f), new Vector3(5f, 5f, 8f), beton);
        }
        // Façade à trois balcons : le bord des balcons est en z = 0
        var facade = Groupe("Balcons", new Vector3(130f, 0f, 100f));
        Poser("Façade", facade, new Vector3(0f, 0f, 2.2f), new Vector3(8f, 11f, 2f), beton);
        for (int i = 1; i <= 3; i++) Bloc($"Balcon {i}", facade, new Vector3(0f, i * 3f - 0.1f, 0.6f), new Vector3(4f, 0.2f, 1.2f), beton);
        // Échelle le long d'un bâtiment de 5 m
        var maison = Groupe("Bâtiment à échelle", new Vector3(150f, 0f, 100f));
        Poser("Bâtiment de 5 m", maison, new Vector3(0f, 0f, 3f), new Vector3(6f, 5f, 6f), beton);
        PoserEchelle(maison, new Vector3(0f, 0f, -0.16f), 5f, metal);
    }

    /// <summary>Une échelle avec ses vrais barreaux. L'axe bleu regarde vers -z.</summary>
    private static Echelle PoserEchelle(Transform parent, Vector3 bas, float hauteur, Material metal)
    {
        var o = new GameObject("Échelle").transform;
        o.SetParent(parent, false);
        o.localPosition = bas;
        o.localRotation = Quaternion.Euler(0f, 180f, 0f);
        var e = o.gameObject.AddComponent<Echelle>();
        e.premier = 0.3f;
        e.espacement = 0.3f;
        e.largeur = 0.44f;
        e.hauteur = Mathf.Floor((hauteur - e.premier) / e.espacement + 0.001f) * e.espacement + e.premier;
        for (int i = 0; i < e.Barreaux; i++)
        {
            var b = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            b.name = $"Barreau {i + 1}";
            Object.DestroyImmediate(b.GetComponent<Collider>());
            b.transform.SetParent(o, false);
            b.transform.localPosition = Vector3.up * (e.premier + i * e.espacement);
            b.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            b.transform.localScale = new Vector3(0.03f, e.largeur * 0.5f, 0.03f);
            b.GetComponent<Renderer>().sharedMaterial = metal;
        }
        for (int c = -1; c <= 1; c += 2)
            Object.DestroyImmediate(Bloc("Montant", o, new Vector3(c * e.largeur * 0.5f, e.hauteur * 0.5f, 0f), new Vector3(0.04f, e.hauteur, 0.04f), metal).GetComponent<Collider>());
        var boite = o.gameObject.AddComponent<BoxCollider>();
        boite.center = Vector3.up * (e.hauteur * 0.5f);
        boite.size = new Vector3(e.largeur, e.hauteur, 0.05f);
        return e;
    }
}
