// Peinture abîmée, dessinée par-dessus la peinture d'origine (qui n'est pas modifiée).
// Le script DeformableMesh écrit l'usure de chaque sommet dans sa couleur :
//   rouge = choc (peinture écaillée jusqu'au métal), vert = frottement (rayures), bleu = traces sombres.
// uv3 contient la position d'origine du sommet dans la voiture : le motif ne glisse pas quand la tôle se froisse.
Shader "Tunis Noir/Paint Damage"
{
    Properties
    {
        [NoScaleOffset] _DamageMap("Rayures (R), écailles (G), traces (B)", 2D) = "black" {}
        _BaseColor("Teinte (assombrie quand la voiture brûle)", Color) = (1,1,1,1)
        _UnderColor("Matière sous la peinture", Color) = (0.42,0.42,0.43,1)
        _UnderMetallic("Métal", Range(0,1)) = 0.85
        _UnderSmoothness("Brillance de la matière", Range(0,1)) = 0.42
        _PrimerColor("Apprêt", Color) = (0.20,0.205,0.21,1)
        _GrimeColor("Traces sombres", Color) = (0.055,0.052,0.048,1)
        _Tiling("Répétitions du motif par mètre", Float) = 1.6
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-100" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForwardOnly" }
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Offset -1, -1
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_DamageMap); SAMPLER(sampler_DamageMap);
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor, _UnderColor, _PrimerColor, _GrimeColor;
                half _UnderMetallic, _UnderSmoothness;
                float _Tiling;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; float3 rest : TEXCOORD3; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 rest : TEXCOORD2;
                float3 normalOS : TEXCOORD3;
                half4 color : COLOR;
                float fog : TEXCOORD4;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.normalOS = v.normalOS;
                o.rest = v.rest;
                o.color = v.color;
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half3 SampleDamage(float2 uv) { return SAMPLE_TEXTURE2D(_DamageMap, sampler_DamageMap, uv).rgb; }

            half4 Frag(Varyings i) : SV_Target
            {
                half3 wear = i.color.rgb;
                clip(max(wear.r, max(wear.g, wear.b)) - 0.01);

                // Motif projeté selon la face de la voiture ; les rayures suivent la longueur (flancs, capot) ou la largeur (avant, arrière)
                half3 w = pow(abs(normalize(i.normalOS)), 4);
                w /= w.x + w.y + w.z;
                float3 p = i.rest * _Tiling;
                half3 m = SampleDamage(p.zy) * w.x + SampleDamage(p.zx) * w.y + SampleDamage(p.xy) * w.z;
                // Deuxième lecture plus fine, pour que le motif ne se répète pas à l'œil
                half3 fine = SampleDamage(p.zy * 2.7 + 0.37) * w.x + SampleDamage(p.zx * 2.7 + 0.37) * w.y + SampleDamage(p.xy * 2.7 + 0.37) * w.z;

                // Écailles : le choc fait sauter la peinture par plaques, de plus en plus larges. Autour, l'apprêt apparaît.
                half chip = m.g * 0.72 + fine.g * 0.28;
                half level = wear.r * 0.62;
                half bare = smoothstep(0.0, 0.025, level - chip) * step(0.02, wear.r);
                half primer = smoothstep(0.0, 0.025, level + 0.05 * saturate(wear.r * 3) - chip) * step(0.02, wear.r);

                // Rayures : les plus profondes apparaissent d'abord
                half depth = max(m.r, fine.r * 0.7);
                half rub = saturate(wear.g + wear.r * 0.45);
                half scratch = smoothstep(1.0 - rub, 1.15 - rub * 0.75, depth + 0.12) * saturate(rub * 4);

                // Traces : caoutchouc, béton, peinture de l'autre
                half grime = saturate(wear.b * 1.35 - m.b * 0.95) * 0.8;

                half alpha = max(max(primer, scratch * 0.85), grime);
                clip(alpha - 0.004);

                half3 scratchColor = lerp(half3(0.62, 0.62, 0.62), _PrimerColor.rgb, saturate(rub * 1.3 - 0.45));
                half3 albedo = lerp(scratchColor, _PrimerColor.rgb, primer);
                albedo = lerp(albedo, _UnderColor.rgb * (0.75 + 0.5 * fine.g), bare);
                albedo = lerp(albedo, _GrimeColor.rgb, grime * 0.85);

                SurfaceData s = (SurfaceData)0;
                s.albedo = albedo * _BaseColor.rgb;
                s.metallic = _UnderMetallic * bare * (1 - grime);
                s.smoothness = lerp(0.25, _UnderSmoothness, bare) * (1 - 0.6 * grime);
                s.occlusion = 1;
                s.alpha = alpha;
                s.normalTS = half3(0, 0, 1);

                InputData d = (InputData)0;
                d.positionWS = i.positionWS;
                d.positionCS = i.positionCS;
                d.normalWS = NormalizeNormalPerPixel(i.normalWS);
                d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
                #if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                d.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                #endif
                d.fogCoord = InitializeInputDataFog(float4(i.positionWS, 1), i.fog);
                d.bakedGI = SampleSH(d.normalWS);
                d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                d.shadowMask = half4(1, 1, 1, 1);

                half4 color = UniversalFragmentPBR(d, s);
                color.rgb = MixFog(color.rgb, d.fogCoord);
                return half4(color.rgb, alpha);
            }
            ENDHLSL
        }
    }
}
