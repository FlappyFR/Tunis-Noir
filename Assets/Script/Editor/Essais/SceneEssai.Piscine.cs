using UnityEditor;
using UnityEngine;

public static partial class SceneEssai
{
    /// <summary>
    /// Bassin d'essai : 25 m sur 10 m, pente douce de 0 à 1,3 m sur 10 m, puis 4 m de fond. L'eau est à 4 m au-dessus du sol, on y monte par la rampe.
    /// z = 0 est le bord de la plage, z = 25 le mur des plongeoirs.
    /// </summary>
    private static void ElementPiscine()
    {
        const float eau = 4f, bord = 4.3f;
        var dalle = Matiere("Dalle", new Color(0.66f, 0.64f, 0.6f));
        var carrelage = Matiere("Carrelage", new Color(0.62f, 0.78f, 0.82f));
        var ligne = Matiere("Ligne", new Color(0.08f, 0.12f, 0.2f));
        var metal = Matiere("Metal", new Color(0.32f, 0.33f, 0.35f));
        var g = Groupe("Bassin", new Vector3(-40f, 0f, -130f));

        // Les quatre côtés
        Poser("Plage", g, new Vector3(5f, 0f, -3f), new Vector3(10f, eau, 6f), dalle);
        Poser("Bord gauche", g, new Vector3(-1.5f, 0f, 9.5f), new Vector3(3f, bord, 31f), dalle);
        Poser("Bord droit", g, new Vector3(11.5f, 0f, 9.5f), new Vector3(3f, bord, 31f), dalle);
        Poser("Bord des plongeoirs", g, new Vector3(5f, 0f, 29f), new Vector3(16f, bord, 8f), dalle);
        var rampe = Bloc("Rampe d'accès", g, Vector3.zero, new Vector3(4f, 0.3f, Mathf.Sqrt(12f * 12f + eau * eau)), dalle);
        rampe.transform.localRotation = Quaternion.Euler(-Mathf.Atan2(eau, 12f) * Mathf.Rad2Deg, 0f, 0f);
        rampe.transform.localPosition = new Vector3(5f, eau * 0.5f, -12f) - rampe.transform.localRotation * Vector3.up * 0.15f;

        // Le fond : une pente, puis le grand bain (le sol de la scène, recouvert de carrelage)
        float angle = Mathf.Atan2(1.3f, 10f) * Mathf.Rad2Deg;
        var pente = Bloc("Pente", g, Vector3.zero, new Vector3(10f, 0.3f, 10f / Mathf.Cos(angle * Mathf.Deg2Rad)), carrelage);
        pente.transform.localRotation = Quaternion.Euler(angle, 0f, 0f);
        pente.transform.localPosition = new Vector3(5f, eau - 0.65f, 5f) - pente.transform.localRotation * Vector3.up * 0.15f;
        Poser("Marche du grand bain", g, new Vector3(5f, 0f, 9.75f), new Vector3(10f, eau - 1.28f, 0.5f), carrelage);
        Poser("Fond du grand bain", g, new Vector3(5f, -0.095f, 17.5f), new Vector3(10f, 0.1f, 15f), carrelage);
        for (int i = 1; i <= 3; i++) SansContact(Poser("Ligne", g, new Vector3(i * 2.5f, 0f, 17.5f), new Vector3(0.25f, 0.008f, 14f), ligne));

        // Tunnel : 5 m de long, 1 m sur 1 m à l'intérieur, à 3 m de fond
        var tunnel = Groupe("Tunnel", new Vector3(-38f, 0.5f, -116.5f));
        tunnel.SetParent(g, true);
        Bloc("Dessous", tunnel, new Vector3(0f, -0.05f, 0f), new Vector3(1.2f, 0.1f, 5f), metal);
        Bloc("Dessus", tunnel, new Vector3(0f, 1.05f, 0f), new Vector3(1.2f, 0.1f, 5f), metal);
        Bloc("Côté", tunnel, new Vector3(-0.55f, 0.5f, 0f), new Vector3(0.1f, 1f, 5f), metal);
        Bloc("Côté", tunnel, new Vector3(0.55f, 0.5f, 0f), new Vector3(0.1f, 1f, 5f), metal);

        // Un petit objet au fond
        var medaille = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        medaille.name = "Médaille";
        medaille.transform.SetParent(g, false);
        medaille.transform.localPosition = new Vector3(7.5f, 0.02f, 18f);
        medaille.transform.localScale = new Vector3(0.09f, 0.006f, 0.09f);
        medaille.GetComponent<Renderer>().sharedMaterial = Matiere("Laiton", new Color(0.72f, 0.58f, 0.25f));
        medaille.AddComponent<ObjetARamasser>().nom = "Médaille";

        // Plongeoirs, avec une échelle derrière chacun
        float[] hauteurs = { 1f, 3f, 5f, 12f };
        for (int i = 0; i < hauteurs.Length; i++)
        {
            float x = 1.4f + i * 2.4f, haut = eau + hauteurs[i];
            Bloc($"Plongeoir de {hauteurs[i]} m", g, new Vector3(x, haut - 0.1f, 27f), new Vector3(1.6f, 0.2f, 6f), dalle);
            Poser("Pied du plongeoir", g, new Vector3(x, bord, 28f), new Vector3(1.2f, haut - 0.2f - bord, 3.4f), dalle);
            PoserEchelle(g, new Vector3(x, bord, 30.16f), haut - bord, metal).transform.localRotation = Quaternion.identity;
        }
        // L'échelle du bassin
        PoserEchelle(g, new Vector3(9.84f, 2.2f, 20f), bord - 2.2f, metal).transform.localRotation = Quaternion.Euler(0f, -90f, 0f);

        // L'eau : une simple surface transparente, visible des deux côtés
        var zone = new GameObject("Eau").AddComponent<ZoneEau>();
        zone.transform.SetParent(g, false);
        zone.transform.localPosition = new Vector3(5f, eau, 12.5f);
        zone.taille = new Vector2(10f, 25f);
        zone.profondeurMaximum = 4.1f;
        var surface = GameObject.CreatePrimitive(PrimitiveType.Quad);
        surface.name = "Surface";
        Object.DestroyImmediate(surface.GetComponent<Collider>());
        surface.transform.SetParent(zone.transform, false);
        surface.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        surface.transform.localScale = new Vector3(10f, 25f, 1f);
        var r = surface.GetComponent<Renderer>();
        r.sharedMaterial = MatiereEau();
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    private static void SansContact(GameObject o) => Object.DestroyImmediate(o.GetComponent<Collider>());

    private static Material MatiereEau()
    {
        string chemin = $"{Dossier}/Eau.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(chemin);
        if (m != null) return m;
        m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.10f, 0.36f, 0.42f, 0.5f) };
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 0f);
        m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off);
        m.SetFloat("_Smoothness", 0.93f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.SetOverrideTag("RenderType", "Transparent");
        m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        m.doubleSidedGI = true;
        AssetDatabase.CreateAsset(m, chemin);
        return m;
    }
}
