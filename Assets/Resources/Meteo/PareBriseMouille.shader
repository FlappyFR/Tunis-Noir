// Les gouttes du pare-brise : elles renversent et brouillent ce qui est derrière. Les balais les chassent dans leur arc.
Shader "Hidden/TunisNoir/PareBriseMouille"
{
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+12" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off Offset -1, -1
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            float4x4 _VersPlan;
            float4 _Balai[2], _Angle[2], _Arcs[2]; // arcs : eau devant le balai, derrière lui, sa place en radians, 1 = il monte
            float _Eau, _Coulisse;
            struct A { float4 p : POSITION; };
            struct V { float4 p : SV_POSITION; float2 q : TEXCOORD0; float pres : TEXCOORD1; };
            // Vue de l'intérieur, l'eau brouille tout ; de dehors, elle ne fait que des perles
            V vert(A i) { V o; o.pres = smoothstep(3.2, 1.8, distance(TransformObjectToWorld(i.p.xyz), _WorldSpaceCameraPos)); o.p = TransformObjectToHClip(i.p.xyz); o.q = mul(_VersPlan, float4(i.p.xyz, 1)).xy; return o; }
            float3 H(float2 p) { float3 q = frac(p.xyx * float3(0.1031, 0.1030, 0.0973)); q += dot(q, q.yxz + 33.33); return frac((q.xxy + q.yzz) * q.zyx); }
            // Une couche de gouttes : pente de l'eau et présence
            float3 Gouttes(float2 q, float taille, float eau, float coule)
            {
                float2 g = q / taille; float3 col = H(float2(floor(g.x), 3)); g.y += coule * (0.4 + col.x) / taille;
                float2 c = floor(g), f = frac(g) - 0.5; float3 h = H(c);
                float2 d = (f - (h.xy - 0.5) * 0.5) * float2(1.0, 0.8);
                float r = 0.42 * smoothstep(h.z, h.z + 0.35, eau * 1.35) * (0.6 + 0.4 * h.x), l = length(d);
                float la = smoothstep(r, r * 0.75, l) * step(0.02, r);
                return float3(d / max(r, 1e-3) * la, la);
            }
            half4 frag(V i) : SV_Target
            {
                float eau = _Eau;
                for (int k = 0; k < 2; k++)
                {
                    if (_Balai[k].w <= 0) continue;
                    float2 d = i.q - _Balai[k].xy;
                    float r = length(d), t = saturate((r - _Balai[k].z) / (_Balai[k].w - _Balai[k].z));
                    float a = lerp(_Angle[k].x, _Angle[k].y, t) - atan2(d.y, d.x);
                    a = a < -PI ? a + TWO_PI : a > PI ? a - TWO_PI : a;
                    float dedans = smoothstep(-0.02, 0.03, a) * smoothstep(0.03, -0.02, a - _Angle[k].z) * smoothstep(-0.006, 0.01, r - _Balai[k].z) * smoothstep(0.01, -0.004, r - _Balai[k].w);
                    bool passe = (a - _Arcs[k].z) * _Arcs[k].w < 0;
                    eau = min(eau, lerp(eau, passe ? _Arcs[k].y : _Arcs[k].x, dedans));
                }
                if (eau < 0.004) discard;
                float3 g = Gouttes(i.q, 0.011, eau, 0);
                float3 m = Gouttes(i.q + 3.1, 0.021, eau * 0.8, 0); g = m.z > g.z ? m : g;
                float3 f = Gouttes(i.q * float2(1, 0.35) + 7.7, 0.017, max(0, eau - 0.35) * 1.3, _Coulisse); g = f.z > g.z ? f : g;
                float voile = smoothstep(0.25, 1.0, eau) * 0.8 * i.pres;
                float2 uv = i.p.xy / _ScaledScreenParams.xy, e = g.xy * 0.045;
                // Derrière l'eau : renversé dans la goutte, flou entre les gouttes
                float fl = 0.004 + 0.012 * voile; float2 rap = float2(_ScaledScreenParams.y / _ScaledScreenParams.x, 1);
                float3 c = SampleSceneColor(saturate(uv - e)) * 0.36;
                c += (SampleSceneColor(saturate(uv - e + float2(fl, fl * 0.6) * rap)) + SampleSceneColor(saturate(uv - e - float2(fl, fl * 0.6) * rap)) + SampleSceneColor(saturate(uv - e + float2(-fl * 0.6, fl) * rap)) + SampleSceneColor(saturate(uv - e - float2(-fl * 0.6, fl) * rap))) * 0.16;
                float lum = 1 + 0.35 * g.z * dot(g.xy, float2(0.3, 0.75));
                return half4(c * lum, saturate(max(g.z * lerp(0.3, 0.92, i.pres), voile)));
            }
            ENDHLSL
        }
    }
}
