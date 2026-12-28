// Le mur de sable qui avance (docs/METEO.md, partie 2) : des bouffées qui montent, un haut déchiré, le bas fondu dans la rue.
Shader "Hidden/TunisNoir/MurDeSable"
{
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-120" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One OneMinusSrcAlpha ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            float4 _Couleur;   // rgb, présence
            float4 _Forme;     // distance réelle, temps, hauteur, lointain
            struct A { float4 p : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 p : SV_POSITION; float2 uv : TEXCOORD0; float z : TEXCOORD1; };
            V vert(A i) { V o; o.p = TransformObjectToHClip(i.p.xyz); o.uv = i.uv; o.z = o.p.w; return o; }
            float H(float2 p) { float3 q = frac(p.xyx * 0.1031); q += dot(q, q.yzx + 33.33); return frac((q.x + q.y) * q.z); }
            float B(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f); return lerp(lerp(H(i), H(i + float2(1, 0)), f.x), lerp(H(i + float2(0, 1)), H(i + 1), f.x), f.y); }
            float N(float2 p) { return B(p) * 0.5 + B(p * 2.1 + 17) * 0.27 + B(p * 4.3 + 5) * 0.15 + B(p * 8.9 + 31) * 0.08; }
            half4 frag(V i) : SV_Target
            {
                // En mètres sur le mur : les bouffées ne changent pas de taille quand il approche
                float2 m = float2(i.uv.x * _Forme.x, i.uv.y * _Forme.z);
                float t = _Forme.y;
                float2 q = m / 46 + float2(0, -t * 0.045); q += (N(q * 0.8 + t * 0.02) - 0.5) * 1.3;
                float n = N(q), haut = 0.62 + 0.5 * (N(float2(m.x / 90 + t * 0.01, t * 0.03)) - 0.5) + 0.35 * (n - 0.5);
                float a = smoothstep(haut + 0.10, haut - 0.22, i.uv.y);
                a = lerp(a, exp(-i.uv.y * 3.2) * 0.75, _Forme.w);          // de très loin : une bande jaune au ras du sol
                a *= smoothstep(1.30, 0.75, abs(i.uv.x));                    // les côtés se perdent
                #if UNITY_REVERSED_Z
                float fond = LinearEyeDepth(LoadSceneDepth(i.p.xy), _ZBufferParams);
                a *= saturate((fond - i.z) / (4 + 0.06 * i.z));              // pas de coupure nette contre les murs
                #endif
                a *= _Couleur.a;
                float relief = lerp(0.62, 1.18, smoothstep(0.3, 0.7, n)) * lerp(0.80, 1.12, i.uv.y);
                return half4(_Couleur.rgb * lerp(relief, 1, _Forme.w * 0.7) * a, a);
            }
            ENDHLSL
        }
    }
}
