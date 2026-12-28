// Les blocs gris de la ville : aucune image, juste la forme, la lumière et la pluie. Le détail viendra avec la génération modulaire.
Shader "TunisNoir/BlocGris"
{
    Properties
    {
        _Mur("Mur", Color) = (0.46, 0.46, 0.45, 1)
        _Toit("Toit", Color) = (0.56, 0.56, 0.55, 1)
        [Toggle(_FONDU)] _Fondu("Fondu selon la distance", Float) = 0
        _Distances("Apparaît de x à y, disparaît de z à w (m)", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        HLSLINCLUDE
        #pragma target 4.5
        #pragma multi_compile_instancing
        #pragma shader_feature_local_fragment _FONDU
        #define VILLE_MATIERE float4 _Mur, _Toit;
        ENDHLSL
        Pass
        {
            Name "ForwardLit" Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Sommets
            #pragma fragment Bloc
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _DBUFFER_MRT1 _DBUFFER_MRT2 _DBUFFER_MRT3
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #include "Ville.hlsl"
            half4 Bloc(Passage i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i); Fondre(i.w, i.p.xy); float3 n = normalize(i.n); uint code = i.m.y, gris = code == 254 ? i.valeur & 127 : code; bool toit = n.y > 0.7;
                // Deux voisins n'ont pas tout à fait le même gris : on voit où l'un finit
                float3 couleur = toit ? _Toit.rgb : _Mur.rgb * (0.86 + 0.28 * frac(gris * 0.618 + 0.11));
                float mouille = 0; [branch] if (_HumiditeSol > 0.01) { float2 devant = i.w.xz + n.xz * 0.4; float ciel = _CarteAbriInfo.w > 0 ? smoothstep(0.6, 0.1, Sommet(devant) - i.w.y) : 1; mouille = saturate(_HumiditeSol * 1.4) * ciel * (toit ? 1 : 0.6); }
                couleur *= lerp(1, 0.66, mouille); couleur = lerp(couleur, float3(0.72, 0.58, 0.40), saturate(_SableSol) * saturate(n.y * 0.8 + 0.15) * 0.6);
                return Eclairer(i, n, couleur, 0, lerp(0.12, 0.6, mouille), 1, 0);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster" Tags { "LightMode"="ShadowCaster" } ZWrite On ColorMask 0
            HLSLPROGRAM
            #pragma vertex Ombre
            #pragma fragment Rien
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #include "Ville.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection, _LightPosition;
            Passage Ombre(Entree i)
            {
                Passage o = Sommets(i);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 l = normalize(_LightPosition - o.w);
                #else
                float3 l = _LightDirection;
                #endif
                o.p = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(o.w, o.n, l))); return o;
            }
            half4 Rien(Passage i) : SV_Target { Fondre(i.w, i.p.xy); return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags { "LightMode"="DepthOnly" } ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex Sommets
            #pragma fragment Fond
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #include "Ville.hlsl"
            half Fond(Passage i) : SV_Target { Fondre(i.w, i.p.xy); return i.p.z; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals" Tags { "LightMode"="DepthNormals" } ZWrite On
            HLSLPROGRAM
            #pragma vertex Sommets
            #pragma fragment Normales
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #include "Ville.hlsl"
            half4 Normales(Passage i) : SV_Target { Fondre(i.w, i.p.xy); return half4(NormalizeNormalPerPixel(i.n), 0); }
            ENDHLSL
        }
    }
}
