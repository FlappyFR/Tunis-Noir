using UnityEngine;

public static partial class SceneEssai
{
    /// <summary>La lumière : une ruelle blanche, un store rouge, une pièce sans fenêtre avec sa porte et son ampoule. La rue est du côté -z.</summary>
    public static readonly Vector3 CoinLumiere = new Vector3(-60f, 0f, 95f);
    public static readonly Vector3 PieceSombre = CoinLumiere + new Vector3(10f, 0f, 0f), RuelleBlanche = CoinLumiere + new Vector3(-8f, 0f, 0f), StoreRouge = CoinLumiere;

    private static void ElementLumiere()
    {
        var g = Groupe("Coin lumière", CoinLumiere);
        var chaux = Matiere("Chaux", new Color(0.86f, 0.85f, 0.81f));
        var rouge = Matiere("Store rouge", new Color(0.6f, 0.10f, 0.08f));
        var platre = Matiere("Plâtre", new Color(0.74f, 0.70f, 0.62f));
        var beton = Matiere("Beton", new Color(0.55f, 0.54f, 0.52f), 2f);

        // La ruelle : 2,6 m entre deux murs blancs de 6 m
        Poser("Mur blanc", g, new Vector3(-9.45f, 0f, 6f), new Vector3(0.3f, 6f, 12f), chaux);
        Poser("Mur blanc", g, new Vector3(-6.55f, 0f, 6f), new Vector3(0.3f, 6f, 12f), chaux);
        // Le store
        Poser("Mur du store", g, new Vector3(0f, 0f, 0.15f), new Vector3(5f, 4f, 0.3f), chaux);
        var toile = Bloc("Toile", g, new Vector3(0f, 2.6f, -0.8f), new Vector3(3.6f, 0.03f, 1.7f), rouge);
        toile.transform.localRotation = Quaternion.Euler(-15f, 0f, 0f);
        var tissu = Matiere("Toile du store", new Color(0.6f, 0.10f, 0.08f));
        tissu.shader = Shader.Find("Tunis Noir/Tissu");
        tissu.SetFloat("_Passage", 0.35f);
        UnityEditor.EditorUtility.SetDirty(tissu);
        toile.GetComponent<Renderer>().sharedMaterial = tissu;
        var reflet = new GameObject("Reflet de la rue").AddComponent<SondeFixe>();
        reflet.transform.SetParent(g, false);
        reflet.transform.localPosition = new Vector3(0f, 2.5f, -6f);
        reflet.taille = new Vector3(40f, 9f, 18f);

        // La pièce : murs de 20 cm dehors, plâtre dedans
        var p = new GameObject("Pièce sombre").transform;
        p.SetParent(g, false);
        p.localPosition = PieceSombre - CoinLumiere;
        Encadrer(p, 0f, 0.9f, beton);
        for (int c = -1; c <= 1; c += 2) Poser("Mur", p, new Vector3(c * 2.6f, 0f, 2.6f), new Vector3(0.2f, 3f, 5.4f), beton);
        Poser("Mur", p, new Vector3(0f, 0f, 5.2f), new Vector3(5.4f, 3f, 0.2f), beton);
        Bloc("Toit", p, new Vector3(0f, 3.1f, 2.6f), new Vector3(5.4f, 0.2f, 5.4f), beton);
        for (int c = -1; c <= 1; c += 2)
        {
            Poser("Plâtre", p, new Vector3(c * 2.48f, 0f, 2.6f), new Vector3(0.04f, 3f, 5f), platre);
            Poser("Plâtre", p, new Vector3(c * 1.48f, 0f, 0.11f), new Vector3(2.04f, 3f, 0.04f), platre);
        }
        Poser("Plâtre", p, new Vector3(0f, 0f, 5.08f), new Vector3(5f, 3f, 0.04f), platre);
        Bloc("Plâtre", p, new Vector3(0f, 2.98f, 2.6f), new Vector3(5f, 0.04f, 5f), platre);
        Poser("Dalle", p, new Vector3(0f, 0f, 2.6f), new Vector3(5f, 0.015f, 5f), beton);
        Poser("Table", p, new Vector3(1.5f, 0f, 4f), new Vector3(1.2f, 0.75f, 0.7f), Matiere("Bois", new Color(0.36f, 0.23f, 0.14f)));
        var porte = PoserPorte("Porte de la pièce", p, -0.45f, true, Porte.Verrou.Aucun);
        var seuil = new GameObject("Seuil").transform;
        seuil.SetParent(p, false);
        seuil.localPosition = new Vector3(0f, 1f, 0.09f); // au bord de la boîte
        var ampoule = Bloc("Ampoule", p, new Vector3(0f, 2.6f, 2.6f), Vector3.one * 0.09f, MatiereAmpoule());
        Object.DestroyImmediate(ampoule.GetComponent<Collider>());
        ampoule.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var l = new GameObject("Lumière").AddComponent<Light>();
        l.transform.SetParent(p, false);
        l.transform.localPosition = new Vector3(0f, 2.5f, 2.6f);
        (l.type, l.range, l.intensity, l.color, l.shadows, l.enabled) = (LightType.Point, 8f, 4f, new Color(1f, 0.75f, 0.45f), LightShadows.None, false);
        var z = new GameObject("Intérieur").AddComponent<ZoneInterieure>();
        z.transform.SetParent(p, false);
        z.transform.localPosition = new Vector3(0f, 1.5f, 2.6f);
        (z.taille, z.ouvertures, z.portes) = (new Vector3(5.02f, 3.04f, 5.02f), new[] { seuil }, new[] { porte });
    }
}
