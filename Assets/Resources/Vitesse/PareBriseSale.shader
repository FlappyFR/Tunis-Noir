// La poussière du pare-brise, par-dessus la vitre : presque invisible, sauf à contre-jour. Les balais n'essuient que leur arc.
Shader "Hidden/TunisNoir/PareBriseSale"
{
    Properties { _Poussiere ("Poussière", 2D) = "black" {} }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+10" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One OneMinusSrcAlpha ZWrite Off Cull Off Offset -1, -1
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_Poussiere); SAMPLER(sampler_Poussiere);
            float4x4 _VersPlan;            // de la vitre à son plan : x à droite, y vers le haut de la vitre, en mètres
            float4 _Balai[2];              // axe.xy, rayon intérieur, rayon extérieur
            float4 _Angle[2];              // angle du balai à chaque bout, course, où il en est (radians)
            float4 _Propre[2];             // déjà essuyé, essuyé par ce passage
            float4 _Bords;                 // la vitre : milieu, moitié de sa taille
            float _Visible;                // saleté × (0,15 + 0,85 × contre-jour)
            float _Sable;                  // le sable du chéhili, de 0 à 1
            float _Mot;                    // écrit du doigt, de 0 à 1
            // Deux lignes, en cases de 1 : LAVE / MOI
            static const float4 Traits[21] = {
                float4(0,1,0,0), float4(0,0,.55,0),  float4(.85,0,1.15,1), float4(1.15,1,1.45,0), float4(.97,.4,1.33,.4),  float4(1.7,1,2,0), float4(2,0,2.3,1),
                float4(2.6,0,2.6,1), float4(2.6,1,3.15,1), float4(2.6,.5,3.05,.5), float4(2.6,0,3.15,0),
                float4(.3,-1.5,.3,-.5), float4(.3,-.5,.65,-1.1), float4(.65,-1.1,1,-.5), float4(1,-.5,1,-1.5),
                float4(1.35,-1.5,1.35,-.5), float4(1.35,-.5,1.95,-.5), float4(1.95,-.5,1.95,-1.5), float4(1.95,-1.5,1.35,-1.5),  float4(2.35,-.5,2.35,-1.5), float4(2.35,-.5,2.35,-1.5) };
            float Doigt(float2 p)
            {
                float d = 9;
                for (int k = 0; k < 21; k++) { float2 a = Traits[k].xy, b = Traits[k].zw - a, q = p - a; d = min(d, length(q - b * saturate(dot(q, b) / dot(b, b)))); }
                return smoothstep(0.085, 0.05, d);
            }
            struct A { float4 p : POSITION; };
            struct V { float4 p : SV_POSITION; float2 q : TEXCOORD0; float3 w : TEXCOORD1; };
            V vert(A i) { V o; o.w = TransformObjectToWorld(i.p.xyz); o.p = TransformWorldToHClip(o.w); o.q = mul(_VersPlan, float4(i.p.xyz, 1)).xy; return o; }
            half4 frag(V i) : SV_Target
            {
                float propre = 0;
                for (int k = 0; k < 2; k++)
                {
                    if (_Balai[k].w <= 0) continue;
                    float2 d = i.q - _Balai[k].xy;
                    float r = length(d), t = saturate((r - _Balai[k].z) / (_Balai[k].w - _Balai[k].z));
                    // Angle déjà parcouru par le balai quand il arrive sur ce point
                    float a = lerp(_Angle[k].x, _Angle[k].y, t) - atan2(d.y, d.x);
                    a = a < -PI ? a + TWO_PI : a > PI ? a - TWO_PI : a;
                    float dedans = smoothstep(-0.02, 0.03, a) * smoothstep(0.03, -0.02, a - _Angle[k].z) * smoothstep(-0.006, 0.01, r - _Balai[k].z) * smoothstep(0.01, -0.004, r - _Balai[k].w);
                    propre = max(propre, dedans * (a < _Angle[k].w ? _Propre[k].y : _Propre[k].x));
                }
                // Lu de l'extérieur : la droite de la vitre est à gauche de celui qui écrit
                [branch] if (_Mot > 0) { float2 e = (i.q - _Bords.xy) / 0.125; e.x = 1.55 - e.x; e.y += 0.25; e.x += e.y * 0.08; if (all(abs(e - float2(1.5, -.25)) < float2(2.2, 1.7))) propre = max(propre, Doigt(e) * 0.92 * _Mot); }
                float fin = SAMPLE_TEXTURE2D(_Poussiere, sampler_Poussiere, i.q * 1.35).r, gros = SAMPLE_TEXTURE2D(_Poussiere, sampler_Poussiere, i.q * 0.31 + 0.37).r;
                float2 b = abs(i.q - _Bords.xy) / _Bords.zw;
                float coins = 0.75 + 0.55 * smoothstep(0.55, 1.0, max(b.x, b.y)); // elle s'accumule au bord
                float a = saturate(_Visible * (0.25 + 0.95 * fin) * (0.55 + 0.9 * gros) * coins * (1 - propre)) * 0.8;
                float voile = _Sable * min(0.93, (0.66 + 0.35 * gros + 0.3 * fin) * coins) * (1 - propre);
                // De l'intérieur, on devine toujours la route
                voile *= mul(_VersPlan, mul(UNITY_MATRIX_I_M, float4(_WorldSpaceCameraPos, 1))).z > 0 ? 1 : 0.5; a = max(a, voile);
                Light l = GetMainLight(TransformWorldToShadowCoord(i.w));
                float3 v = normalize(GetWorldSpaceViewDir(i.w));
                // Traversée par le soleil, elle s'allume : la lumière continue presque tout droit
                float traverse = pow(saturate(dot(-v, l.direction)), 6);
                float3 c = lerp(half3(0.76, 0.69, 0.57), half3(0.74, 0.56, 0.34), saturate(_Sable * 1.5)) * (SampleSH(half3(0, 1, 0)) + l.color * l.shadowAttenuation * (0.22 + 0.9 * traverse));
                return half4(c * a, a);
            }
            ENDHLSL
        }
    }
}
