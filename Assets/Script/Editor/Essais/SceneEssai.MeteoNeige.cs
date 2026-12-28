using UnityEditor;
using UnityEngine;

public static partial class SceneEssai
{
    /// <summary>La nuit de la neige (docs/METEO.md, partie 8) : le capot au bonhomme, la table du thé, le tas du lendemain, le cadre du café, et les fenêtres qui s'allument.</summary>
    public static readonly Vector3 Bonhomme = new Vector3(4.05f, 0.07f, 45f), TableDuThe = new Vector3(-5.2f, 0.14f, 38.4f), TasDuCoin = new Vector3(-6.7f, 0.14f, 24.2f), CadreDuMur = new Vector3(10f, 1.75f, 93.77f);

    static partial void NeigeDuQuartier(Transform g)
    {
        var s = Groupe("Nuit de la neige", Vector3.zero); s.SetParent(g, false); s.localPosition = Vector3.zero;
        var neige = Matiere("Neige tassée", new Color(0.86f, 0.90f, 0.95f)); var sale = Matiere("Neige sale", new Color(0.44f, 0.42f, 0.39f)); var noir = Matiere("Vitrine noire", new Color(0.05f, 0.05f, 0.06f)); var bois = Matiere("Bois", new Color(0.33f, 0.20f, 0.11f));
        var carotte = Matiere("Carotte", new Color(0.86f, 0.36f, 0.08f)); var metal = Matiere("Poteau", new Color(0.3f, 0.3f, 0.32f)); var verre = Matiere("Glace", new Color(0.86f, 0.92f, 0.95f)); var tole = Matiere("Tôle bleue", new Color(0.16f, 0.27f, 0.40f)); var caisse = Matiere("Caisse", new Color(0.62f, 0.47f, 0.28f));

        // Une vieille voiture garée à cheval sur le trottoir, hors de la voie, et un bonhomme sur son capot
        var auto = new GameObject("Voiture garée").transform; auto.SetParent(s, false); auto.SetLocalPositionAndRotation(Bonhomme, Quaternion.Euler(0f, 0f, 5.7f));
        Poser("Caisse de la voiture", auto, new Vector3(0f, 0.28f, 0f), new Vector3(1.6f, 0.55f, 3.9f), tole); Poser("Habitacle", auto, new Vector3(0f, 0.83f, -0.35f), new Vector3(1.4f, 0.5f, 1.9f), noir);
        foreach (float x in new[] { -0.7f, 0.7f }) foreach (float z in new[] { -1.2f, 1.2f }) Mobile(Rond("Roue", auto, new Vector3(x, 0.3f, z), 0.6f, 0.2f, Vector3.right, noir));
        var b = DeNeige("Bonhomme", s, Bonhomme + new Vector3(0f, 0.81f, 1.3f), 4f, 12f, true);
        Boule(b, new Vector3(0f, 0.17f, 0f), 0.42f, neige); Boule(b, new Vector3(0f, 0.46f, 0f), 0.30f, neige); Boule(b, new Vector3(0f, 0.68f, 0f), 0.21f, neige);
        foreach (float x in new[] { -0.04f, 0.04f }) Boule(b, new Vector3(x, 0.71f, 0.092f), 0.026f, noir);
        Mobile(Rond("Nez", b, new Vector3(0f, 0.675f, 0.13f), 0.025f, 0.09f, Vector3.forward, carotte)); Mobile(Rond("Chéchia", b, new Vector3(0f, 0.80f, 0f), 0.15f, 0.09f, Vector3.up, Matiere("Peinture rouge", new Color(0.70f, 0.07f, 0.06f))));

        // Le thé offert, de minuit au matin
        var t = DeNeige("Thé offert", s, TableDuThe, 3f, 8f, false);
        Mobile(Rond("Plateau", t, new Vector3(0f, 0.74f, 0f), 0.75f, 0.03f, Vector3.up, metal)); Mobile(Rond("Pied", t, new Vector3(0f, 0.36f, 0f), 0.06f, 0.72f, Vector3.up, metal));
        for (int i = 0; i < 7; i++) Mobile(Rond("Verre de thé", t, new Vector3(0.26f * Mathf.Cos(i * 0.9f), 0.80f, 0.26f * Mathf.Sin(i * 0.9f)), 0.05f, 0.08f, Vector3.up, i % 2 == 0 ? caisse : verre));
        Mobile(Rond("Théière", t, new Vector3(0f, 0.85f, 0f), 0.15f, 0.18f, Vector3.up, metal));
        var l = new GameObject("Lampe du café rouvert").AddComponent<Light>(); l.transform.SetParent(t, false); l.transform.localPosition = new Vector3(-0.9f, 2.2f, 0f);
        (l.type, l.range, l.intensity, l.color, l.shadows) = (LightType.Point, 7f, 7f, new Color(1f, 0.76f, 0.48f), LightShadows.None);

        // Le vendeur de poisson remplit ses caisses, très sérieusement
        var c = DeNeige("Caisses de neige", s, AuSol(6.2f, 181.4f), 1.5f, 11f, true);
        for (int i = 0; i < 3; i++) { Mobile(Poser("Caisse", c, new Vector3(0f, 0f, i * 0.6f), new Vector3(0.46f, 0.26f, 0.52f), caisse)); var n = Boule(c, new Vector3(0f, 0.25f, i * 0.6f), 0.42f, neige); n.localScale = new Vector3(0.42f, 0.16f, 0.48f); }

        // À midi, il ne reste que ça
        var tas = DeNeige("Tas sale", s, TasDuCoin, 11.5f, 14f, true);
        for (int i = 0; i < 6; i++) { var x = Boule(tas, new Vector3(0.28f * Mathf.Cos(i * 1.1f) * (i > 3 ? 0.4f : 1f), i > 3 ? 0.2f : 0.06f, 0.33f * Mathf.Sin(i * 1.1f)), 0.5f, i % 3 == 0 ? neige : sale); x.localScale = new Vector3(0.62f, 0.36f, 0.55f); }

        // Le mur du café
        var cadre = new GameObject("Cadre du café").AddComponent<CadreDuCafe>(); cadre.transform.SetParent(s, false); cadre.transform.localPosition = CadreDuMur;
        var tout = new GameObject("Cadre").transform; tout.SetParent(cadre.transform, false);
        Mobile(Bloc("Bois du cadre", tout, new Vector3(0f, 0f, 0.012f), new Vector3(0.68f, 0.88f, 0.03f), bois));
        var image = GameObject.CreatePrimitive(PrimitiveType.Quad); image.name = "Photo"; Mobile(image); image.transform.SetParent(tout, false); image.transform.localPosition = new Vector3(0f, 0f, -0.006f); image.transform.localScale = new Vector3(0.6f, 0.8f, 1f);
        image.GetComponent<Renderer>().sharedMaterial = Matiere("Papier photo", Color.white);
        (cadre.cadre, cadre.image) = (tout.gameObject, image.GetComponent<Renderer>()); EditorUtility.SetDirty(cadre);

        // Des chambres au-dessus de la rue : éteintes à 20 h 30 les autres nuits
        for (int i = 0; i < 12; i++)
        {
            bool gauche = i < 6; float z = gauche ? new[] { 26.5f, 32f, 37.5f }[i % 3] : new[] { 37f, 43f, 49f }[i % 3], y = i / 3 % 2 == 0 ? 4.6f : 7.1f;
            var f = Mobile(Bloc("Fenêtre de chambre", s, new Vector3(gauche ? -7.58f : 7.58f, y, z), new Vector3(0.05f, 1.2f, 0.95f), Chambre()));
            var n = f.gameObject.AddComponent<LumiereDeNuit>(); var so = new SerializedObject(n); so.FindProperty("eteintA").floatValue = 20.5f; so.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    private static Material Chambre()
    {
        var m = Matiere("Fenêtre de chambre", new Color(0.06f, 0.07f, 0.09f));
        if (!m.IsKeywordEnabled("_EMISSION")) { m.EnableKeyword("_EMISSION"); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive; m.SetColor("_EmissionColor", Color.black); EditorUtility.SetDirty(m); }
        return m;
    }

    private static Transform DeNeige(string nom, Transform g, Vector3 place, float apres, float jusqua, bool fond)
    {
        var d = new GameObject(nom).AddComponent<DecorDeNeige>(); d.transform.SetParent(g, false); d.transform.localPosition = place;
        (d.apres, d.jusqua, d.fond) = (apres, jusqua, fond); EditorUtility.SetDirty(d);
        return d.transform;
    }
    private static Transform Boule(Transform g, Vector3 place, float taille, Material m)
    {
        var o = GameObject.CreatePrimitive(PrimitiveType.Sphere); o.name = "Boule"; Mobile(o); o.transform.SetParent(g, false); o.transform.localPosition = place; o.transform.localScale = Vector3.one * taille; o.GetComponent<Renderer>().sharedMaterial = m;
        return o.transform;
    }
}
