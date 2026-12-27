// Limite la longueur du mouvement noté par URP, pour que le flou ne dépasse jamais la longueur choisie (voir FlouVitesse).
Shader "Hidden/Tunis Noir/Borne du flou"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZTest Always ZWrite Off Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            float4 _Limite; // x : longueur maximale, en largeurs d'écran ; y : hauteur / largeur
            float4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float4 m = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, i.texcoord);
                float l = length(m.xy * float2(1.0, _Limite.y));
                m.xy *= min(1.0, _Limite.x / max(l, 1e-6));
                return m;
            }
            ENDHLSL
        }
    }
}
