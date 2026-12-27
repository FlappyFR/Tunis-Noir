// Trace de pneu : assombrit la route sans la cacher. Elle garde donc son grain, ses fissures et sa lumière.
Shader "Hidden/TunisNoir/TracePneu"
{
    Properties { _Grain ("Grain de la route", 2D) = "gray" {} }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-60" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend DstColor Zero ZWrite Off Cull Off Offset -2, -2
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_Grain); SAMPLER(sampler_Grain);
            float _Heure; float2 _Duree;
            struct A { float4 p : POSITION; float4 uv : TEXCOORD0; };          // uv : travers, noirceur, heure de naissance, largeur
            struct V { float4 p : SV_POSITION; float4 uv : TEXCOORD0; float3 monde : TEXCOORD1; };
            V vert(A i) { V o; o.monde = TransformObjectToWorld(i.p.xyz); o.p = TransformWorldToHClip(o.monde); o.uv = i.uv; return o; }
            half4 frag(V i) : SV_Target
            {
                float age = _Heure - i.uv.z;
                float reste = 1 - saturate((age - _Duree.x) / max(0.01, _Duree.y));
                // Les épaules du pneu marquent plus que le milieu ; les bords ne sont jamais nets
                float x = abs(i.uv.x * 2 - 1);
                float bord = smoothstep(1.0, 0.82, x);
                float epaules = lerp(0.78, 1.0, smoothstep(0.25, 0.75, x));
                // La gomme se pose sur le haut du grain
                float g = SAMPLE_TEXTURE2D(_Grain, sampler_Grain, i.monde.xz * 0.9).r;
                float grain = lerp(0.55, 1.15, saturate(g * 2.2));
                float n = saturate(i.uv.y * bord * epaules * grain) * reste;
                return half4(lerp(half3(1, 1, 1), half3(0.16, 0.155, 0.15), n), 1);
            }
            ENDHLSL
        }
    }
}
