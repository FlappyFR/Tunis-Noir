// Les 5 000 étoiles les plus brillantes du catalogue Yale, chacune à sa place et de sa couleur (docs/CIEL.md, partie 3). Un seul dessin, des points toujours nets.
Shader "Hidden/TunisNoir/Etoiles"
{
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-460" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One One Cull Off ZWrite Off ZTest LEqual
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "CielCommun.hlsl"
            float4x4 _EtoilesTour; float4 _EtoilesForce; // combien (rang), éclat, scintillement, temps
            struct A { float3 p : POSITION; float4 c : TEXCOORD1; float4 q : TEXCOORD0; }; // place ; couleur, magnitude ; coin, rang, hasard
            struct V { float4 p : SV_POSITION; float3 c : TEXCOORD0; float2 q : TEXCOORD1; };
            V vert(A i)
            {
                V o; float3 d = mul((float3x3)_EtoilesTour, i.p); o.q = i.q.xy; float vue = i.q.z == 0 ? 1 : saturate((_EtoilesForce.x - i.q.z) / max(8, _EtoilesForce.x * 0.18));
                if (d.y < 0.005 || vue <= 0) { o.p = float4(0, 0, 0, 0) / 1; o.c = 0; return o; }
                o.p = mul(UNITY_MATRIX_VP, float4(_WorldSpaceCameraPos + d * 100, 1));
                #if UNITY_REVERSED_Z
                o.p.z = 1e-7 * o.p.w;
                #else
                o.p.z = o.p.w * 0.999999;
                #endif
                float m = i.c.a, e = pow(10, -0.4 * (m - 1.5) * 0.62), bas = 1 - smoothstep(0.05, 0.8, d.y);
                float s = 1 + _EtoilesForce.z * (0.08 + bas) * 0.45 * sin(_EtoilesForce.w * (7 + 5 * i.q.w) + i.q.w * 90) * sin(_EtoilesForce.w * (3.1 + i.q.w * 4) + i.q.w * 40);
                float px = lerp(1.05, 2.3, saturate(e * 0.55)) * max(1, _ScreenParams.y / 1080); o.p.xy += i.q.xy * px * 2 / _ScreenParams.xy * o.p.w;
                o.c = i.c.rgb * (min(e, 5) * vue * s * _EtoilesForce.y * smoothstep(0.0, 0.25, d.y)) * Passe(d); return o;
            }
            half4 frag(V i) : SV_Target { return half4(i.c * exp(-dot(i.q, i.q) * 2.6), 0); }
            ENDHLSL
        }
    }
}
