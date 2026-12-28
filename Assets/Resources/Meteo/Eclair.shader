// Le trait de l'éclair : il brille plus que le ciel et ne craint pas le brouillard.
Shader "Hidden/Meteo/Eclair"
{
    Properties { _Force ("Force", Float) = 1 }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+20" "RenderType" = "Transparent" }
        Pass
        {
            Blend One One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Sommet
            #pragma fragment Pixel
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float _Force;
            struct E { float4 p : POSITION; float2 uv : TEXCOORD0; };
            struct S { float4 p : SV_POSITION; float2 uv : TEXCOORD0; };
            S Sommet(E e) { S s; s.p = TransformObjectToHClip(e.p.xyz); s.uv = e.uv; return s; }
            half4 Pixel(S s) : SV_Target
            {
                float d = abs(s.uv.y * 2 - 1), coeur = 1 - smoothstep(0.12, 0.3, d), halo = pow(saturate(1 - d), 2.5) * 0.35;
                return half4((half3(1, 1, 1) * coeur * 7 + half3(0.45, 0.55, 1) * halo * 2) * _Force, 1);
            }
            ENDHLSL
        }
    }
}
