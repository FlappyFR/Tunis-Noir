// Suie d'une voiture qui brûle, dessinée par-dessus elle par VehicleFire. Le noir part du moteur et gagne toute la voiture.
Shader "Tunis Noir/Soot"
{
    Properties
    {
        _SootColor("Suie", Color) = (0.022,0.020,0.019,1)
        _AshColor("Cendre", Color) = (0.13,0.115,0.10,1)
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-10" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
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

            CBUFFER_START(UnityPerMaterial)
                half4 _SootColor, _AshColor;
                float4x4 _ToCar;
                float4 _FireOrigin;
                float _FireReach;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 carPosition : TEXCOORD2; // place sur la voiture, en mètres
                float3 grain : TEXCOORD3;       // place sur la pièce : le motif tourne avec les roues
                float fog : TEXCOORD4;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.carPosition = mul(_ToCar, float4(v.positionOS.xyz, 1)).xyz;
                float4x4 m = GetObjectToWorldMatrix();
                o.grain = v.positionOS.xyz * float3(length(m._m00_m10_m20), length(m._m01_m11_m21), length(m._m02_m12_m22));
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            float Hash(float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
            float Noise(float3 x)
            {
                float3 i = floor(x), f = frac(x);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(lerp(Hash(i), Hash(i + float3(1,0,0)), f.x), lerp(Hash(i + float3(0,1,0)), Hash(i + float3(1,1,0)), f.x), f.y),
                            lerp(lerp(Hash(i + float3(0,0,1)), Hash(i + float3(1,0,1)), f.x), lerp(Hash(i + float3(0,1,1)), Hash(i + float3(1,1,1)), f.x), f.y), f.z);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float large = Noise(i.grain * 2.3 + 7.0), fine = Noise(i.grain * 9.0) * 0.6 + Noise(i.grain * 23.0) * 0.4;
                // Le feu part du moteur ; la chaleur monte : le haut noircit avant le bas
                float3 away = i.carPosition - _FireOrigin.xyz;
                float dist = length(away) - away.y * 0.35 + (large - 0.5) * 0.7 + (fine - 0.5) * 0.25;
                half burned = smoothstep(0.0, 0.75, _FireReach - dist) * saturate(_FireReach * 4);
                half alpha = burned * 0.96;
                clip(alpha - 0.004);

                SurfaceData s = (SurfaceData)0;
                // Peinture entièrement brûlée depuis un moment : cendre plus claire par plaques
                half ash = smoothstep(0.55, 0.8, large) * smoothstep(0.8, 2.2, _FireReach - dist) * (0.4 + 0.6 * fine);
                s.albedo = lerp(_SootColor.rgb * (0.7 + 0.6 * fine), _AshColor.rgb, ash * 0.6);
                s.smoothness = 0.12;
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
