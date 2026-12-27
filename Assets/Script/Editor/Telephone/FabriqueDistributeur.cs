using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Construit le prefab du distributeur à partir de son modèle, et la liasse de billets. Peut être relancé.</summary>
public static class FabriqueDistributeur
{
    private const string D = "Assets/Environment/Distributeur/";

    [MenuItem("Tunis Noir/Téléphone/Préparer le distributeur")]
    public static string Preparer()
    {
        AssetDatabase.Refresh();
        var modele = AssetDatabase.LoadAssetAtPath<GameObject>(D + "Distributeur.fbx");
        if (modele == null) return "distributeur : modèle absent";
        foreach (string n in new[] { "Acier_normale", "Peinture_normale" })
        {
            var i = (TextureImporter)AssetImporter.GetAtPath(D + n + ".jpg");
            if (i.textureType != TextureImporterType.NormalMap) { i.textureType = TextureImporterType.NormalMap; i.SaveAndReimport(); }
        }
        var o = (GameObject)PrefabUtility.InstantiatePrefab(modele);
        PrefabUtility.UnpackPrefabInstance(o, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        o.name = "Distributeur";
        foreach (var r in o.GetComponentsInChildren<Renderer>())
        {
            var m = r.sharedMaterials;
            for (int i = 0; i < m.Length; i++) m[i] = Matiere(m[i].name);
            r.sharedMaterials = m;
        }
        Transform P(string nom) { foreach (var t in o.GetComponentsInChildren<Transform>()) if (t.name == nom) return t; return null; }
        var d = o.AddComponent<Distributeur>();
        (d.ecran, d.clavier, d.fente, d.carte, d.debout, d.volet) = (P("PointEcran"), P("PointClavier"), P("PointFente"), P("PointCarte"), P("PointDebout"), P("Volet"));
        Vector3 face = Vector3.ProjectOnPlane(d.fente.position - d.debout.position, Vector3.up).normalized;

        // Collisions : le coffre, puis les joues au-dessus de la tablette
        void Boite(Vector3 centre, Vector3 taille) { var c = o.AddComponent<BoxCollider>(); (c.center, c.size) = (o.transform.InverseTransformPoint(centre), Abs(o.transform.InverseTransformVector(taille))); }
        Vector3 milieu = d.debout.position + face * 0.72f;
        Boite(milieu + Vector3.up * 0.5f, new Vector3(0.665f, 1f, 0.62f));
        Boite(milieu + face * 0.10f + Vector3.up * 1.33f, new Vector3(0.665f, 0.66f, 0.40f));

        // L'écran et le nom de la banque : de vrais textes, éclairés la nuit
        d.texte = Ecrit(o.transform, "Texte de l'écran", d.ecran.position - face * 0.004f, Quaternion.LookRotation(Quaternion.AngleAxis(6.25f, Vector3.Cross(Vector3.up, face)) * face, Vector3.up), new Vector2(560f, 420f), 0.0005f, 42, ThemeTelephone.Hexa(0xBFF3E2), ThemeTelephone.Hexa(0x0B3B36));
        d.texte.text = "DAR FLOUS\n\nInsérez votre carte";
        var nom = Ecrit(o.transform, "Nom de la banque", P("PointBandeau").position - face * 0.002f, Quaternion.LookRotation(face, Vector3.up), new Vector2(1060f, 240f), 0.0005f, 130, ThemeTelephone.Hexa(0xF2C66D), ThemeTelephone.Hexa(0x0B3B36));
        nom.text = "DAR FLOUS";

        foreach (var t in o.GetComponentsInChildren<Transform>()) t.gameObject.isStatic = false;
        PrefabUtility.SaveAsPrefabAsset(o, D + "Distributeur.prefab");
        Object.DestroyImmediate(o);

        var liasse = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Object.DestroyImmediate(liasse.GetComponent<Collider>());
        var racine = new GameObject("Liasse");
        liasse.transform.SetParent(racine.transform, false);
        liasse.transform.localScale = new Vector3(0.068f, 0.004f, 0.135f);
        liasse.GetComponent<Renderer>().sharedMaterial = Matiere("Billets");
        PrefabUtility.SaveAsPrefabAsset(racine, D + "Liasse.prefab");
        Object.DestroyImmediate(racine);

        var g = Resources.Load<ReglagesTelephone>("Reglages/ReglagesTelephone");
        SonVarie S(string f, float volume) => new SonVarie { fichiers = new[] { AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Telephone/" + f + ".ogg") }, volume = volume, variation = 0.02f };
        (g.dabTouche, g.dabCarte, g.dabBillets, g.dabPrise) = (S("dab_touche", 0.35f), S("dab_carte", 0.6f), S("dab_billets", 0.7f), S("dab_prise", 0.5f));
        g.liasse = AssetDatabase.LoadAssetAtPath<GameObject>(D + "Liasse.prefab");
        EditorUtility.SetDirty(g);
        AssetDatabase.SaveAssets();
        return "distributeur prêt";
    }

    private static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

    internal static Text Ecrit(Transform parent, string nom, Vector3 place, Quaternion sens, Vector2 taille, float echelle, int corps, Color couleur, Color fond)
    {
        var c = new GameObject(nom).AddComponent<Canvas>();
        c.renderMode = RenderMode.WorldSpace;
        var r = (RectTransform)c.transform;
        r.SetParent(parent, true);
        r.SetPositionAndRotation(place, sens);
        r.sizeDelta = taille;
        r.localScale = Vector3.one * (echelle / parent.lossyScale.x);
        RectTransform Enfant(string n) { var e = new GameObject(n).AddComponent<RectTransform>(); e.SetParent(r, false); (e.anchorMin, e.anchorMax, e.offsetMin, e.offsetMax) = (Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero); return e; }
        Enfant("Fond").gameObject.AddComponent<Image>().color = fond;
        var t = Enfant("Texte").gameObject.AddComponent<Text>();
        (t.font, t.fontSize, t.alignment, t.color) = (ReglagesTelephone.ParDefaut.Police(3), corps, TextAnchor.MiddleCenter, couleur);
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        return t;
    }

    private static Material Matiere(string nom)
    {
        string chemin = D + nom + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(chemin);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, chemin); }
        (Color c, float metal, float lisse, string image) = nom switch
        {
            "Peinture" => (new Color(0.13f, 0.42f, 0.38f), 0f, 0.5f, "Peinture"),
            "Acier" => (new Color(0.85f, 0.85f, 0.87f), 0.85f, 0.58f, "Acier"),
            "Touche" => (new Color(0.72f, 0.73f, 0.75f), 0.75f, 0.55f, "Acier"),
            "Noir" => (new Color(0.035f, 0.035f, 0.04f), 0f, 0.42f, null),
            "Ecran" => (new Color(0.02f, 0.05f, 0.06f), 0f, 0.85f, null),
            "Vert" => (new Color(0.12f, 0.6f, 0.28f), 0f, 0.5f, null),
            "Rouge" => (new Color(0.62f, 0.09f, 0.08f), 0f, 0.5f, null),
            "Jaune" => (new Color(0.8f, 0.6f, 0.1f), 0f, 0.5f, null),
            _ => (new Color(0.45f, 0.58f, 0.55f), 0f, 0.15f, null),
        };
        m.SetColor("_BaseColor", c);
        m.SetFloat("_Metallic", metal);
        m.SetFloat("_Smoothness", lisse);
        if (nom == "Vert") { m.EnableKeyword("_EMISSION"); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive; m.SetColor("_EmissionColor", c * 1.2f); }
        if (image != null)
        {
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(D + image + "_couleur.jpg"));
            m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(D + image + "_normale.jpg"));
            m.EnableKeyword("_NORMALMAP");
            m.SetTextureScale("_BaseMap", Vector2.one * 1.5f);
        }
        EditorUtility.SetDirty(m);
        return m;
    }
}
