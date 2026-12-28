// Une marque d'eau au sol : elle assombrit ce qu'il y a dessous, donc on la voit de jour comme de nuit. Rouge = 1 : une semelle ; 0 : une flaque d'arrosage.
Shader "Hidden/Meteo/TraceMouillee"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-10" "RenderType" = "Transparent" }
        Pass
        {
            Blend DstColor Zero
            ZWrite Off
            Cull Off
            Offset -1, -1
            HLSLPROGRAM
            #pragma vertex Sommet
            #pragma fragment Pixel
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct E { float4 p : POSITION; float4 c : COLOR; float2 uv : TEXCOORD0; };
            struct S { float4 p : SV_POSITION; float4 c : COLOR; float2 uv : TEXCOORD0; float2 sol : TEXCOORD1; };
            S Sommet(E e) { S s; float3 m = TransformObjectToWorld(e.p.xyz); s.p = TransformWorldToHClip(m); s.c = e.c; s.uv = e.uv * 2 - 1; s.sol = m.xz; return s; }
            float Bruit(float2 p) { return sin(p.x * 37.1 + sin(p.y * 29.3) * 1.7) * sin(p.y * 41.7 + sin(p.x * 23.9) * 1.3); }
            float Rond(float2 uv, float2 c, float2 r) { return 1 - smoothstep(0.78, 1.0, length((uv - c) / r)); }
            half4 Pixel(S s) : SV_Target
            {
                float b = Bruit(s.sol), pas = max(Rond(s.uv, float2(0, 0.3), float2(0.62, 0.6)), Rond(s.uv, float2(0, -0.62), float2(0.48, 0.33))) * (0.82 + 0.18 * b);
                float eau = 1 - smoothstep(0.55, 0.95, length(s.uv) + b * 0.12 + 0.1 * Bruit(s.sol * 0.31));
                float f = lerp(eau, pas, step(0.5, s.c.r)) * s.c.a;
                return half4(lerp(1.0, half3(0.42, 0.43, 0.46), f), 1);
            }
            ENDHLSL
        }
    }
}
