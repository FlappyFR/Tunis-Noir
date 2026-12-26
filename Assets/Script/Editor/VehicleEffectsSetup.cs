using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Crée les matériaux des effets des véhicules et du verre dans Assets/Resources/VehicleFx, avec les textures de Assets/Textures/VehicleFx.
/// Dans Resources pour que le jeu compilé les contienne, même si aucune scène ne les utilise directement.
/// </summary>
public static class VehicleEffectsSetup
{
    private const string Textures = "Assets/Textures/VehicleFx/", Materials = "Assets/Resources/VehicleFx/";

    [MenuItem("Tools/Tunis Noir/Créer les effets des véhicules")]
    public static void CreateAll()
    {
        Import("T_SmokePuffs", TextureWrapMode.Clamp);
        Import("T_Flames", TextureWrapMode.Clamp);
        Import("T_GlassStar", TextureWrapMode.Clamp);
        Import("T_GlassNet", TextureWrapMode.Repeat);
        Import("T_PaintDamage", TextureWrapMode.Repeat, false);

        // Fumée et poussière : éclairées par le soleil, fondues au contact du sol et tout près de la caméra
        Smoke(Get("Smoke", "Universal Render Pipeline/Particles/Simple Lit"));
        Smoke(Get("Dust", "Universal Render Pipeline/Particles/Simple Lit"));

        var fire = Get("Fire", "Universal Render Pipeline/Particles/Unlit");
        Transparent(fire, BlendMode.One);
        fire.SetTexture("_BaseMap", Load("T_Flames"));
        fire.SetColor("_BaseColor", new Color(2.2f, 2f, 1.8f, 1f));
        // La base des flammes se fond dans la tôle au lieu d'être coupée net
        fire.SetFloat("_SoftParticlesEnabled", 1f);
        fire.SetFloat("_SoftParticlesNearFadeDistance", 0f);
        fire.SetFloat("_SoftParticlesFarFadeDistance", 0.25f);
        fire.SetVector("_SoftParticleFadeParams", new Vector4(0f, 4f, 0f, 0f));
        fire.EnableKeyword("_SOFTPARTICLES_ON");

        // Étincelles : simple trait de lumière, très lumineux pour le bloom
        var spark = Get("Spark", "Universal Render Pipeline/Particles/Unlit");
        Transparent(spark, BlendMode.One);
        spark.SetColor("_BaseColor", new Color(3f, 2.4f, 2f, 1f));

        Glass("GlassStar", "T_GlassStar", 1);
        Glass("GlassNet", "T_GlassNet", 2);

        var grain = Get("GlassGrain", "Universal Render Pipeline/Particles/Lit");
        Transparent(grain, BlendMode.OneMinusSrcAlpha);
        grain.SetColor("_BaseColor", new Color(0.78f, 0.90f, 0.87f, 0.62f));
        grain.SetFloat("_Metallic", 0f);
        grain.SetFloat("_Smoothness", 0.92f);

        var metal = Get("PaintDamage", "Tunis Noir/Paint Damage");
        metal.SetTexture("_DamageMap", Load("T_PaintDamage"));
        var plastic = Get("PaintDamagePlastic", "Tunis Noir/Paint Damage");
        plastic.SetTexture("_DamageMap", Load("T_PaintDamage"));
        plastic.SetColor("_UnderColor", new Color(0.045f, 0.045f, 0.048f, 1f));
        plastic.SetFloat("_UnderMetallic", 0f);
        plastic.SetFloat("_UnderSmoothness", 0.3f);

        Get("Soot", "Tunis Noir/Soot");

        AssetDatabase.SaveAssets();
        Debug.Log("Effets des véhicules : matériaux créés dans " + Materials);
    }

    private static void Import(string texture, TextureWrapMode wrap, bool isColor = true)
    {
        string path = Textures + texture + ".png";
        if (!(AssetImporter.GetAtPath(path) is TextureImporter importer)) { Debug.LogError("Texture absente : " + path); return; }
        importer.wrapMode = wrap;
        importer.sRGBTexture = isColor;
        importer.alphaIsTransparency = isColor;
        importer.maxTextureSize = 2048;
        importer.mipmapEnabled = true;
        importer.anisoLevel = 4;
        importer.SaveAndReimport();
    }

    private static Texture2D Load(string texture) => AssetDatabase.LoadAssetAtPath<Texture2D>(Textures + texture + ".png");

    private static Material Get(string materialName, string shaderName)
    {
        var shader = Shader.Find(shaderName);
        if (shader == null) throw new System.InvalidOperationException("Shader introuvable : " + shaderName);
        string path = Materials + materialName + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
        }
        material.shader = shader;
        EditorUtility.SetDirty(material);
        return material;
    }

    private static void Transparent(Material m, BlendMode destination)
    {
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", destination == BlendMode.One ? 2f : 0f); // 2 = additif
        m.SetFloat("_ZWrite", 0f);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)destination);
        m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_BlendModePreserveSpecular", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.SetOverrideTag("RenderType", "Transparent");
        m.SetShaderPassEnabled("ShadowCaster", false);
        m.SetShaderPassEnabled("DepthOnly", false);
        m.renderQueue = (int)RenderQueue.Transparent;
    }

    private static void Smoke(Material m)
    {
        Transparent(m, BlendMode.OneMinusSrcAlpha);
        m.SetTexture("_BaseMap", Load("T_SmokePuffs"));
        m.SetFloat("_SpecularHighlights", 0f);
        m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
        const float far = 0.6f;
        m.SetFloat("_SoftParticlesEnabled", 1f);
        m.SetFloat("_SoftParticlesNearFadeDistance", 0f);
        m.SetFloat("_SoftParticlesFarFadeDistance", far);
        m.SetVector("_SoftParticleFadeParams", new Vector4(0f, 1f / far, 0f, 0f));
        m.EnableKeyword("_SOFTPARTICLES_ON");
        m.SetFloat("_CameraFadingEnabled", 1f);
        m.SetFloat("_CameraNearFadeDistance", 0.4f);
        m.SetFloat("_CameraFarFadeDistance", 1.6f);
        m.SetVector("_CameraFadeParams", new Vector4(0.4f, 1f / 1.2f, 0f, 0f));
        m.EnableKeyword("_FADING_ON");
    }

    private static void Glass(string materialName, string texture, int order)
    {
        var m = Get(materialName, "Universal Render Pipeline/Lit");
        Transparent(m, BlendMode.OneMinusSrcAlpha);
        m.SetTexture("_BaseMap", Load(texture));
        m.SetFloat("_Smoothness", 0.35f);
        m.renderQueue = (int)RenderQueue.Transparent + order; // après la vitre
    }
}
