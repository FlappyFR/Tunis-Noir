// Un cône de lumière dans l'air : plein au centre, invisible sur ses bords, près de l'œil et contre les murs.
Shader "Hidden/TunisNoir/Cone"
{
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+20" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One One ZWrite Off ZTest Always Cull Front
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            float4 _Couleur, _Forme; // x : part du rayon au début
            struct V { float4 p : SV_POSITION; float3 w : TEXCOORD0; };
            V vert(float3 p : POSITION) { V o; p.xy *= lerp(_Forme.x, 1, p.z); o.w = TransformObjectToWorld(p); o.p = TransformWorldToHClip(o.w); return o; }
            half4 frag(V i) : SV_Target
            {
                // Quelques pas dans le cône, entre l'œil et le décor
                float3 o = GetCameraPositionWS(), d = i.w - o; float fin = length(d); d /= fin;
                float2 uv = GetNormalizedScreenSpaceUV(i.p); float z = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams) / max(0.05, dot(d, -UNITY_MATRIX_V[2].xyz));
                float3 a = TransformWorldToObject(o), b = TransformWorldToObject(o + d); b -= a;
                // Rayon contre cône tronqué : |xy| = r0 + (1 - r0) z
                float k = 1 - _Forme.x, A = dot(b.xy, b.xy) - k * k * b.z * b.z, r = _Forme.x + k * a.z, B = dot(a.xy, b.xy) - k * b.z * r, C = dot(a.xy, a.xy) - r * r, D = B * B - A * C;
                if (D <= 0) return 0;
                D = sqrt(D); float t0 = (-B - D) / A, t1 = (-B + D) / A; if (t0 > t1) { float x = t0; t0 = t1; t1 = x; }
                float zA = (0 - a.z) / b.z, zB = (1 - a.z) / b.z, zmin = min(zA, zB), zmax = max(zA, zB);
                if (A < 0) { t0 = zmin; t1 = zmax; }
                t0 = max(max(t0, zmin), 0.6); t1 = min(min(t1, zmax), min(fin + 0.01, z));
                float l = t1 - t0; if (l <= 0) return 0;
                float s = 0, grain = InterleavedGradientNoise(i.p.xy, 0);
                for (int n = 0; n < 6; n++)
                {
                    float t = t0 + l * (n + grain) / 6; float3 q = a + b * t; float R = _Forme.x + k * q.z, bord = saturate(1 - dot(q.xy, q.xy) / max(1e-4, R * R));
                    s += bord * bord * (1 - q.z) * (1 - q.z) * saturate(q.z * 12) * smoothstep(0.6, 3, t);
                }
                float ici = max(0.4, length(TransformObjectToWorldDir(float3(1, 0, 0), false))); // plus on en traverse, plus il se voit
                return half4(_Couleur.rgb * (s / 6 * saturate(l / ici) * 2), 0);
            }
            ENDHLSL
        }
    }
}
