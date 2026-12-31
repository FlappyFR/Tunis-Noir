// Les petites choses du ciel (docs/CIEL.md, partie 7) : avions, traînées, étoile filante, Vénus. Des traits d'une direction à une autre, tous en un seul dessin.
Shader "Hidden/TunisNoir/TraitsCiel"
{
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-440" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One OneMinusSrcAlpha Cull Off ZWrite Off ZTest LEqual
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "CielCommun.hlsl"
            float4 _TraitsA[24], _TraitsB[24], _TraitsC[24]; // d'ici (demi-largeur, rad) ; à là (cache la lumière : 1, l'ajoute : 0) ; couleur (sous les nuages : 1)
            struct A { float3 p : POSITION; }; struct V { float4 p : SV_POSITION; float4 c : TEXCOORD0; float3 q : TEXCOORD1; };
            V vert(A i)
            {
                V o; int n = (int)i.p.z; float4 a = _TraitsA[n], b = _TraitsB[n], c = _TraitsC[n]; float3 d = lerp(a.xyz, b.xyz, i.p.x * 0.5 + 0.5), m = normalize(a.xyz + b.xyz + 1e-6), l = b.xyz - a.xyz;
                float px = 0.9 / (abs(UNITY_MATRIX_P._m11) * _ScreenParams.y * 0.5), w = max(a.w, px); float3 s = dot(l, l) > 1e-10 ? normalize(l) : normalize(cross(float3(0, 1, 0), m)), t = normalize(cross(s, m)); // jamais moins d'un point à l'écran
                d += s * i.p.x * w + t * i.p.y * w; o.q = float3(i.p.xy, saturate(length(l) / w * 0.2)); o.c = float4(c.rgb * min(1, pow(a.w / w, 1.0)), b.w * min(1, a.w / w)); if (a.w <= 0) { o.p = 0; return o; }
                o.c *= lerp(Passe(normalize(d)), 1 - VoileBas(normalize(d)) * _CielVoile.y, c.w);
                o.p = mul(UNITY_MATRIX_VP, float4(_WorldSpaceCameraPos + d * 100, 1));
                #if UNITY_REVERSED_Z
                o.p.z = 1e-7 * o.p.w;
                #else
                o.p.z = o.p.w * 0.999999;
                #endif
                return o;
            }
            half4 frag(V i) : SV_Target { float x = lerp(length(i.q.xy), abs(i.q.y), i.q.z), f = exp(-x * x * 3) * smoothstep(1, 0.85, x) * lerp(1, smoothstep(1, 0.9, abs(i.q.x)), i.q.z); return half4(i.c.rgb * f, i.c.a * f); }
            ENDHLSL
        }
    }
}
