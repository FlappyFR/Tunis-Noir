// La buée : elle part des bords et des coins et avance vers le milieu. Elle brouille ce qui est derrière ; une main ou un doigt y laisse un passage clair.
Shader "Hidden/TunisNoir/Buee"
{
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+9" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off Offset -1, -1
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            float4x4 _VersPlan;
            float4 _Bords;        // milieu, moitié de sa taille
            float4 _Trace[32];    // place, demi-largeur, relié au suivant
            float _Buee, _Clair, _Dehors;
            struct A { float4 p : POSITION; };
            struct V { float4 p : SV_POSITION; float2 q : TEXCOORD0; float3 w : TEXCOORD1; };
            V vert(A i) { V o; o.w = TransformObjectToWorld(i.p.xyz); o.p = TransformWorldToHClip(o.w); o.q = mul(_VersPlan, float4(i.p.xyz, 1)).xy; return o; }
            float H(float2 p) { float3 q = frac(p.xyx * 0.1031); q += dot(q, q.yzx + 33.33); return frac((q.x + q.y) * q.z); }
            float N(float2 p) { float2 c = floor(p), f = frac(p); f = f * f * (3 - 2 * f); return lerp(lerp(H(c), H(c + float2(1, 0)), f.x), lerp(H(c + float2(0, 1)), H(c + 1), f.x), f.y); }
            half4 frag(V i) : SV_Target
            {
                float2 b = saturate(abs(i.q - _Bords.xy) / _Bords.zw);
                float bord = sqrt(sqrt(b.x * b.x * b.x * b.x + b.y * b.y * b.y * b.y));     // 0 au milieu, 1 au bord, plus dans les coins
                float gros = N(i.q * 9) * 0.6 + N(i.q * 23) * 0.4, fin = N(i.q * 260);
                float d = (1 - bord) + (gros - 0.5) * 0.28;
                float k = saturate((_Buee * 1.42 - d) / 0.34) * saturate(_Buee * 9);
                // Là où la main est passée
                [branch] if (_Clair > 0)
                {
                    float clair = 0;
                    for (int n = 0; n < 31; n++)
                    {
                        if (_Trace[n].w <= 0) continue;
                        float2 a = _Trace[n].xy, v = _Trace[n + 1].xy - a, q = i.q - a;
                        float l = length(q - v * saturate(dot(q, v) / max(dot(v, v), 1e-6))) + (gros - 0.5) * _Trace[n].z * 0.35;
                        clair = max(clair, smoothstep(_Trace[n].z, _Trace[n].z * 0.7, l));
                    }
                    k *= 1 - clair * smoothstep(0, 0.5, _Clair) * 0.96;
                }
                if (k < 0.004) discard;
                // Vue de l'intérieur, la route reste lisible au milieu
                bool dedans = mul(_VersPlan, mul(UNITY_MATRIX_I_M, float4(_WorldSpaceCameraPos, 1))).z * _Dehors < 0;
                float a = k * (dedans ? lerp(0.42, 0.88, smoothstep(0.35, 1.0, bord)) : 0.94);
                float2 uv = i.p.xy / _ScaledScreenParams.xy, rap = float2(_ScaledScreenParams.y / _ScaledScreenParams.x, 1);
                float fl = clamp(0.03 / distance(i.w, _WorldSpaceCameraPos), 0.004, 0.022) * (0.4 + k), tour = H(i.p.xy) * 0.7;
                float3 c = SampleSceneColor(uv) * 0.12;
                for (int t = 0; t < 8; t++) { float s, o; sincos(t * 0.785 + tour, s, o); c += SampleSceneColor(saturate(uv + float2(o, s) * rap * fl * (t & 1 ? 1.0 : 0.55))) * 0.11; }
                Light l0 = GetMainLight();
                float3 blanc = (SampleSH(half3(0, 1, 0)) * 1.05 + l0.color * 0.22) * (0.88 + 0.24 * fin);
                c = lerp(c, blanc, (dedans ? 0.40 : 0.60) * k);
                return half4(c, a);
            }
            ENDHLSL
        }
    }
}
