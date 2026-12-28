// Un creux dans la neige : le fond est dans l'ombre, le bord relevé prend la lumière. Rouge = 1 : une semelle ; 0 : un pneu.
Shader "Hidden/Meteo/EmpreinteNeige"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-60" "RenderType" = "Transparent" }
        Pass
        {
            Blend DstColor SrcColor
            ZWrite Off
            Cull Off
            Offset -1, -1
            HLSLPROGRAM
            #pragma vertex Sommet
            #pragma fragment Pixel
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float _Force;
            struct E { float4 p : POSITION; float4 c : COLOR; float2 uv : TEXCOORD0; };
            struct S { float4 p : SV_POSITION; float4 c : COLOR; float2 uv : TEXCOORD0; float2 sol : TEXCOORD1; };
            S Sommet(E e) { S s; float3 m = TransformObjectToWorld(e.p.xyz); s.p = TransformWorldToHClip(m); s.c = e.c; s.uv = e.uv * 2 - 1; s.sol = m.xz; return s; }
            float Bruit(float2 p) { return sin(p.x * 37.1 + sin(p.y * 29.3) * 1.7) * sin(p.y * 41.7 + sin(p.x * 23.9) * 1.3); }
            float Ovale(float2 uv, float2 c, float2 r) { return length((uv - c) / r); }
            half4 Pixel(S s) : SV_Target
            {
                float b = Bruit(s.sol) * 0.09, d;
                if (s.c.r > 0.5) d = min(Ovale(s.uv, float2(0, 0.28), float2(0.60, 0.56)), Ovale(s.uv, float2(0, -0.58), float2(0.47, 0.32))) + b;
                else d = abs(s.uv.x) / 0.72 + b;
                float bout = s.c.r > 0.5 ? 1 : smoothstep(1.0, 0.8, abs(s.uv.y));
                float creux = 1 - smoothstep(0.80, 0.98, d), bord = smoothstep(0.9, 1.05, d) * (1 - smoothstep(1.08, 1.32, d));
                float dessin = s.c.r > 0.5 ? 0.9 + 0.1 * step(0.5, frac(s.uv.y * 5)) : 0.82 + 0.18 * step(0.45, frac(s.uv.y * 4 + abs(s.uv.x) * 1.5));
                half3 c = lerp(half3(0.5, 0.5, 0.5), half3(0.23, 0.245, 0.285) * dessin, creux) + bord * 0.055;
                return half4(lerp(half3(0.5, 0.5, 0.5), c, _Force * bout), 1);
            }
            ENDHLSL
        }
    }
}
