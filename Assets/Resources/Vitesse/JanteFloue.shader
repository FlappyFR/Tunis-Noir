// Une jante qui tourne vite : 12 positions tournées de sa propre photo, mélangées (voir RoueFloue).
Shader "Hidden/Tunis Noir/Jante floue"
{
    Properties { _Couleur ("Couleur", 2D) = "black" {} _Relief ("Relief", 2D) = "bump" {} }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-50" "RenderType" = "Transparent" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            ZTest LEqual ZWrite Off Cull Off Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_Couleur); SAMPLER(sampler_Couleur); TEXTURE2D(_Relief); SAMPLER(sampler_Relief);
            CBUFFER_START(UnityPerMaterial) float _Angle, _Metal, _Lisse; CBUFFER_END
            struct A { float4 p : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 p : SV_POSITION; float2 uv : TEXCOORD0; float3 w : TEXCOORD1; };
            V vert(A i) { V o; o.w = TransformObjectToWorld(i.p.xyz); o.p = TransformWorldToHClip(o.w); o.uv = i.uv; return o; }
            half4 frag(V i) : SV_Target
            {
                float2 c = i.uv * 2 - 1;
                clip(1 - dot(c, c));
                float4 couleur = 0; float2 relief = 0;
                for (int k = 0; k < 12; k++)
                {
                    float a = (k / 11.0 - 0.5) * _Angle, s, r;
                    sincos(a, s, r);
                    float2 q = float2(r * c.x + s * c.y, -s * c.x + r * c.y);
                    float4 x = SAMPLE_TEXTURE2D(_Couleur, sampler_Couleur, q * 0.5 + 0.5);
                    float2 n = SAMPLE_TEXTURE2D(_Relief, sampler_Relief, q * 0.5 + 0.5).xy * 2 - 1;
                    couleur += float4(x.rgb * x.a, x.a);
                    relief += x.a * float2(r * n.x - s * n.y, s * n.x + r * n.y);
                }
                couleur /= 12; relief /= 12;
                clip(couleur.a - 0.004);
                relief /= couleur.a;
                float3 nl = normalize(float3(relief, sqrt(saturate(1 - dot(relief, relief)))));
                InputData d = (InputData)0;
                d.positionWS = i.w;
                d.normalWS = normalize(mul((float3x3)UNITY_MATRIX_M, nl));
                d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.w);
                if (dot(d.normalWS, d.viewDirectionWS) < 0) d.normalWS = reflect(d.normalWS, d.viewDirectionWS);
                d.shadowCoord = TransformWorldToShadowCoord(i.w);
                d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.p);
                d.bakedGI = SampleSH(d.normalWS);
                d.shadowMask = 1;
                SurfaceData m = (SurfaceData)0;
                (m.albedo) = couleur.rgb / couleur.a;
                m.metallic = _Metal; m.smoothness = _Lisse; m.occlusion = 1; m.alpha = 1;
                half4 o = UniversalFragmentPBR(d, m);
                return half4(o.rgb * couleur.a, couleur.a);
            }
            ENDHLSL
        }
    }
}
