using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>Sons, voyants et lampes d'une voiture. Appelé par « Préparer l'habitacle de la Carthago ».</summary>
public static class PreparerEquipement
{
    private const string Sons = "Assets/Audio/Voiture", FicheSons = Sons + "/SonsVoiture.asset";

    [MenuItem("Tunis Noir/Voitures/Préparer les sons et les lampes", priority = 81)]
    public static void Preparer()
    {
        foreach (var g in AssetDatabase.FindAssets("t:FicheVehicule")) Equiper(AssetDatabase.LoadAssetAtPath<FicheVehicule>(AssetDatabase.GUIDToAssetPath(g)));
        AssetDatabase.SaveAssets();
    }

    public static void Equiper(FicheVehicule f)
    {
        string dossier = Path.GetDirectoryName(AssetDatabase.GetAssetPath(f)).Replace('\\', '/');
        f.sons = LesSons();
        f.voyants = LesVoyants(dossier);
        f.placeDesVoyants = new Vector3(-0.37f, 0.897f, 0.4585f);
        // L'écran du haut, au-dessus de l'autoradio : le texte dessiné dans la texture est recouvert quand la radio marche
        if (f.tailleDeLEcran == Vector2.zero) (f.placeDeLEcran, f.tailleDeLEcran, f.inclinaisonDeLEcran) = (new Vector3(0f, 0.7666f, 0.4658f), new Vector2(0.1202f, 0.0340f), -7f);
        AllumerLesMatieres(dossier);
        EditorUtility.SetDirty(f);
    }

    // ------------------------------------------------------------------
    // Sons
    // ------------------------------------------------------------------

    private static SonsVehicule LesSons()
    {
        foreach (var g in AssetDatabase.FindAssets("t:AudioClip", new[] { Sons }))
        {
            var i = (AudioImporter)AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(g));
            bool boucle = new FileInfo(i.assetPath).Length > 400000;
            var r = i.defaultSampleSettings;
            var type = boucle ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
            var format = boucle ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.ADPCM;
            if (i.forceToMono && r.loadType == type && r.compressionFormat == format) continue;
            i.forceToMono = true;
            r.loadType = type; r.compressionFormat = format; r.quality = 0.7f;
            i.defaultSampleSettings = r;
            i.SaveAndReimport();
        }
        var s = AssetDatabase.LoadAssetAtPath<SonsVehicule>(FicheSons);
        if (s != null) return s; // déjà réglée : on n'y touche plus
        s = ScriptableObject.CreateInstance<SonsVehicule>();
        AudioClip[] Trouver(string nom) => AssetDatabase.FindAssets("t:AudioClip", new[] { Sons }).Select(AssetDatabase.GUIDToAssetPath)
            .Where(p => { string n = Path.GetFileNameWithoutExtension(p); return n == nom || (n.StartsWith(nom + "_") && char.IsDigit(n[^1]) && n.Length == nom.Length + 2); })
            .OrderBy(p => p).Select(AssetDatabase.LoadAssetAtPath<AudioClip>).ToArray();
        SonVarie Son(string nom, float volume, float variation = 0.03f) => new SonVarie { fichiers = Trouver(nom), volume = volume, variation = variation };
        s.portiereOuvre = Son("Portiere_ouvre", 0.6f);
        s.portiereClaque = Son("Portiere_claque", 0.9f);
        s.portiereClaqueDedans = Son("Portiere_claque_dedans", 0.9f);
        s.clef = Son("Clef", 0.35f);
        s.demarrage = Son("Demarrage", 0.8f, 0.015f);
        s.tousse = Son("Demarreur_tousse", 0.7f, 0.015f);
        s.ralenti = Trouver("Moteur_ralenti").FirstOrDefault();
        s.route = Trouver("Route_dedans").FirstOrDefault();
        s.klaxon = Trouver("Klaxon").FirstOrDefault();
        s.ceintureClic = Son("Ceinture_clic", 0.5f);
        s.ceintureEnroule = Son("Ceinture_enleve", 0.35f);
        s.clignotantTic = Son("Clignotant_tic", 0.3f, 0f);
        s.clignotantTac = Son("Clignotant_tac", 0.3f, 0f);
        s.manette = Son("Manette", 0.4f);
        s.bouton = Son("Bouton", 0.4f);
        s.freinSerre = Son("FreinAMain_serre", 0.6f);
        s.freinRelache = Son("FreinAMain_relache", 0.4f);
        s.essuieGlace = Son("Essuie_glace", 0.3f, 0.05f);
        s.vitreDebut = Son("Vitre_debut", 0.35f);
        s.vitre = Trouver("Vitre").FirstOrDefault(c => c.name == "Vitre");
        s.vitreFin = Son("Vitre_fin", 0.4f);
        AssetDatabase.CreateAsset(s, FicheSons);
        return s;
    }

    // ------------------------------------------------------------------
    // Lampes
    // ------------------------------------------------------------------

    // Une matière de lampe doit pouvoir s'allumer : presque noire tant qu'elle est éteinte (tout à fait noire, Unity couperait l'effet)
    private static void AllumerLesMatieres(string dossier)
    {
        foreach (var g in AssetDatabase.FindAssets("t:Material", new[] { dossier }))
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g));
            if (!(m.name.Contains("Light_") || m.name.Contains("LensRed")) || m.IsKeywordEnabled("_EMISSION") || !m.HasProperty("_EmissionColor")) continue;
            m.SetColor("_EmissionColor", new Color(0.003f, 0.003f, 0.003f));
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            m.EnableKeyword("_EMISSION");
            EditorUtility.SetDirty(m);
        }
    }

    // ------------------------------------------------------------------
    // Voyants : huit petits dessins blancs sur une ligne
    // ------------------------------------------------------------------

    private const int Taille = 96;

    private static Material LesVoyants(string dossier)
    {
        string image = dossier + "/T_Voyants.png", chemin = dossier + "/C406_Voyants.mat";
        if (!File.Exists(image))
        {
            var t = new Texture2D(Taille * 8, Taille, TextureFormat.RGBA32, false);
            var p = new Color32[Taille * 8 * Taille];
            for (int k = 0; k < 8; k++)
                for (int y = 0; y < Taille; y++)
                    for (int x = 0; x < Taille; x++)
                    {
                        // Distance signée au dessin, de -1 à 1 dans la case ; un pixel de flou au bord
                        float d = Dessin(k, new Vector2((x + 0.5f) / Taille * 2f - 1f, (y + 0.5f) / Taille * 2f - 1f));
                        p[y * Taille * 8 + k * Taille + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(0.5f - d * Taille * 0.5f) * 255f));
                    }
            t.SetPixels32(p);
            File.WriteAllBytes(image, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(image);
            var i = (TextureImporter)AssetImporter.GetAtPath(image);
            i.alphaIsTransparency = true; i.wrapMode = TextureWrapMode.Clamp; i.mipmapEnabled = true; i.textureCompression = TextureImporterCompression.Uncompressed;
            i.SaveAndReimport();
        }
        var m = AssetDatabase.LoadAssetAtPath<Material>(chemin);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(m, chemin); }
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(image));
        m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f);
        m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.SetOverrideTag("RenderType", "Transparent");
        m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        EditorUtility.SetDirty(m);
        return m;
    }

    private static float Trait(Vector2 p, float ax, float ay, float bx, float by, float r)
    {
        Vector2 a = new Vector2(ax, ay), ab = new Vector2(bx, by) - a;
        return (p - a - ab * Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude)).magnitude - r;
    }
    private static float Boite(Vector2 p, float x, float y, float l, float h) { Vector2 d = new Vector2(Mathf.Abs(p.x - x) - l, Mathf.Abs(p.y - y) - h); return Mathf.Max(d.x, d.y); }
    private static float Rond(Vector2 p, float x, float y, float r) => (p - new Vector2(x, y)).magnitude - r;
    private static float Anneau(Vector2 p, float x, float y, float r, float e) => Mathf.Abs(Rond(p, x, y, r)) - e;

    private static float Dessin(int k, Vector2 p)
    {
        float M(params float[] d) => Mathf.Min(d);
        switch (k)
        {
            case 0: p.x = -p.x; goto case 1;
            case 1: // flèche
                return M(Mathf.Max(Mathf.Abs(p.y) * 0.8f + p.x * 0.6f - 0.50f, -p.x + 0.05f), Boite(p, -0.38f, 0f, 0.45f, 0.26f));
            case 2: // phares : demi-lune et rayons
                return M(Mathf.Max(Mathf.Max(Rond(p, 0f, 0f, 0.55f), -p.x + 0f), -1f), Trait(p, -0.15f, 0.42f, -0.80f, 0.30f, 0.06f), Trait(p, -0.15f, 0.14f, -0.80f, 0.02f, 0.06f), Trait(p, -0.15f, -0.14f, -0.80f, -0.26f, 0.06f), Trait(p, -0.15f, -0.42f, -0.80f, -0.54f, 0.06f));
            case 3: // ceinture : un buste et sa sangle
                return M(Rond(p, 0f, 0.62f, 0.20f), Mathf.Max(M(Boite(p, 0f, -0.25f, 0.34f, 0.55f), Rond(p, 0f, 0.05f, 0.36f)), -(Trait(p, -0.36f, 0.30f, 0.30f, -0.60f, 0.10f))), Trait(p, -0.42f, 0.38f, 0.36f, -0.68f, 0.045f), Trait(p, 0.40f, -0.72f, 0.62f, -0.72f, 0.09f));
            case 4: // frein : point d'exclamation dans un cercle, entre deux arcs
                return M(Anneau(p, 0f, 0f, 0.50f, 0.055f), Trait(p, 0f, 0.26f, 0f, -0.04f, 0.075f), Rond(p, 0f, -0.27f, 0.085f), Mathf.Max(Anneau(p, 0f, 0f, 0.78f, 0.055f), 0.45f - Mathf.Abs(p.x)));
            case 5: // batterie
                return M(Mathf.Max(Boite(p, 0f, -0.10f, 0.70f, 0.45f), -Boite(p, 0f, -0.10f, 0.60f, 0.35f)), Boite(p, -0.40f, 0.42f, 0.13f, 0.08f), Boite(p, 0.40f, 0.42f, 0.13f, 0.08f), Boite(p, -0.34f, -0.10f, 0.16f, 0.04f), Boite(p, 0.34f, -0.10f, 0.16f, 0.04f), Boite(p, 0.34f, -0.10f, 0.04f, 0.16f));
            case 6: // huile : une burette et sa goutte
                return M(Boite(p, -0.12f, -0.15f, 0.36f, 0.24f), Trait(p, 0.20f, -0.05f, 0.68f, 0.28f, 0.065f), Trait(p, -0.45f, 0.02f, -0.78f, 0.20f, 0.055f), Boite(p, -0.12f, 0.20f, 0.10f, 0.10f), Trait(p, -0.30f, 0.32f, 0.06f, 0.32f, 0.045f), Rond(p, 0.74f, -0.06f, 0.095f));
            default: // moteur
                return M(Mathf.Max(Boite(p, 0f, -0.05f, 0.50f, 0.36f), -Boite(p, 0f, -0.05f, 0.39f, 0.25f)), Boite(p, 0f, 0.48f, 0.26f, 0.06f), Boite(p, 0f, 0.38f, 0.055f, 0.08f), Boite(p, -0.62f, -0.05f, 0.12f, 0.055f), Boite(p, -0.74f, -0.05f, 0.05f, 0.22f), Boite(p, 0.62f, -0.05f, 0.12f, 0.055f), Boite(p, 0.72f, -0.05f, 0.06f, 0.26f));
        }
    }
}
