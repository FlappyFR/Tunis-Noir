// Store, rideau, linge, feuille : le soleil derrière les illumine (docs/LUMIERE.md, partie 13). Le soleil et une seule lampe, pas plus.
Shader "Tunis Noir/Tissu"
{
    Properties
    {
        [MainTexture] _BaseMap("Image", 2D) = "white" {}
        [MainColor] _BaseColor("Teinte", Color) = (1,1,1,1)
        _Passage("Passage : rideau 0.5, linge 0.4, store 0.35, feuille 0.3", Range(0, 0.6)) = 0.35
        _Recul("Épaisseur ignorée par sa propre ombre, en mètres", Range(0.02, 0.6)) = 0.2
        _Cutoff("Découpe", Range(0, 1)) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Faces cachées", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        CBUFFER_START(UnityPerMaterial)
        float4 _BaseMap_ST; half4 _BaseColor; half _Passage, _Recul, _Cutoff, _Cull;
        CBUFFER_END
        struct A { float3 p : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
        struct V { float4 p : SV_POSITION; float2 uv : TEXCOORD0; float3 w : TEXCOORD1; float3 n : TEXCOORD2; UNITY_VERTEX_INPUT_INSTANCE_ID };
        V vert(A i) { V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_TRANSFER_INSTANCE_ID(i, o); o.w = TransformObjectToWorld(i.p); o.p = TransformWorldToHClip(o.w); o.n = TransformObjectToWorldNormal(i.n); o.uv = TRANSFORM_TEX(i.uv, _BaseMap); return o; }
        half4 Image(float2 uv) { half4 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv) * _BaseColor; clip(c.a - _Cutoff); return c; }
        ENDHLSL
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            half3 Eclairer(half3 n, Light l) { half d = dot(n, l.direction); return l.color * l.distanceAttenuation * l.shadowAttenuation * (saturate(d) * (1 - _Passage) + _Passage * saturate(-d)); }
            half4 frag(V i, bool face : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                half4 c = Image(i.uv); half3 n = normalize(i.n) * (face ? 1 : -1), s = SampleSH(n);
                InputData inputData = (InputData)0; inputData.positionWS = i.w; inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.p);
                // Lue un peu plus près du soleil : son propre tissu ne compte pas, un mur ou une personne derrière lui, si
                float3 w = i.w + _MainLightPosition.xyz * _Recul;
                Light soleil = GetMainLight(TransformWorldToShadowCoord(w), w, half4(1, 1, 1, 1));
                #if defined(_LIGHT_LAYERS)
                uint couche = GetMeshRenderingLayer(); if (!IsMatchingLightLayer(soleil.layerMask, couche)) soleil.color = 0;
                #endif
                s += Eclairer(n, soleil);
                #if defined(_ADDITIONAL_LIGHTS)
                half3 forte = 0; uint nombre = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(nombre)
                    Light l = GetAdditionalLight(lightIndex, i.w, half4(1, 1, 1, 1));
                    #if defined(_LIGHT_LAYERS)
                    if (IsMatchingLightLayer(l.layerMask, couche))
                    #endif
                    { half3 e = Eclairer(n, l); if (dot(e, 1) > dot(forte, 1)) forte = e; }
                LIGHT_LOOP_END
                s += forte;
                #endif
                return half4(MixFog(c.rgb * s, ComputeFogFactor(TransformWorldToHClip(i.w).z)), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="ShadowCaster" } ZWrite On ColorMask 0 Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex ombre
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection, _LightPosition;
            V ombre(A i)
            {
                V o = vert(i);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 d = normalize(_LightPosition - o.w);
                #else
                float3 d = _LightDirection;
                #endif
                o.p = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(o.w, o.n, d))); return o;
            }
            half4 frag(V i) : SV_Target { Image(i.uv); return 0; }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="DepthOnly" } ZWrite On ColorMask R Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            half frag(V i) : SV_Target { Image(i.uv); return i.p.z; }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="DepthNormals" } ZWrite On Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            half4 frag(V i, bool face : SV_IsFrontFace) : SV_Target { Image(i.uv); return half4(normalize(i.n) * (face ? 1 : -1), 0); }
            ENDHLSL
        }
    }
}
