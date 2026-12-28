// L'air épais : nappe de brume près du sol, et boules de lumière autour des lampes (docs/METEO.md). Dessiné une fois sur tout l'écran, seulement quand il y en a.
Shader "Hidden/TunisNoir/Air"
{
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+400" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One OneMinusSrcAlpha ZWrite Off ZTest Always Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            float4 _NappeCouleur;   // couleur, densité au sol
            float4 _Nappe;          // hauteur du sol, épaisseur, halo, 0
            float4 _Lampe[16];      // place, portée
            float4 _LampeCouleur[16];
            int _Lampes;
            struct V { float4 p : SV_POSITION; };
            V vert(float4 p : POSITION) { V o; o.p = float4(p.xy, UNITY_NEAR_CLIP_VALUE, 1); return o; }
            half4 frag(V i) : SV_Target
            {
                float2 uv = i.p.xy / _ScaledScreenParams.xy;
                float z = SampleSceneDepth(uv);
                float3 w = ComputeWorldSpacePosition(uv, z, UNITY_MATRIX_I_VP), o = _WorldSpaceCameraPos, d = w - o;
                float l = length(d); d /= max(l, 1e-4); l = min(l, 400);
                // Densité qui tombe avec la hauteur, additionnée le long du regard
                float k = 1 / _Nappe.y, a = exp(-max(0, o.y - _Nappe.x) * k), t = d.y * k;
                float epais = _NappeCouleur.w * a * (abs(t * l) < 1e-3 ? l : (1 - exp(-clamp(t * l, -30, 30))) / t);
                float f = 1 - exp(-clamp(epais, 0, 20));
                float3 c = _NappeCouleur.rgb * f;
                for (int n = 0; n < _Lampes; n++)
                {
                    float3 q = o - _Lampe[n].xyz; float b = dot(d, q), s = 1 / sqrt(max(0.02, dot(q, q) - b * b));
                    float lueur = s * (atan((l + b) * s) - atan(b * s));
                    float loin = saturate(1 - length(q) / 120);
                    c += _LampeCouleur[n].rgb * lueur * _Nappe.z * loin;
                }
                return half4(c, f);
            }
            ENDHLSL
        }
    }
}
