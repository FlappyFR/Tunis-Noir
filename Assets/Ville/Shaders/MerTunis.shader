// La mer, le lac et le canal, au niveau zéro (docs/TERRAIN.md, parties 3 et 4). Une surface calme : les vraies vagues auront leur propre document
Shader "TunisNoir/MerTunis"
{
    Properties { _Fonce("Couleur au large", Color) = (0.010, 0.060, 0.075, 1) _Rides("Force des rides", Range(0, 1)) = 0.35 }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-60" }
        Pass
        {
            Name "ForwardLit" Tags { "LightMode"="UniversalForward" } ZWrite On Cull Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Sommets
            #pragma fragment Eau
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "Loin.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _Fonce; float _Rides;
            CBUFFER_END
            float4 _MerVent; // direction x, z ; force de 0 à 1 ; pluie de 0 à 1
            struct E { float3 p : POSITION; }; struct P { float4 p : SV_POSITION; float3 w : TEXCOORD0; float4 e : TEXCOORD1; };
            P Sommets(E i) { P o; o.w = TransformObjectToWorld(i.p); o.p = TransformWorldToHClip(Rapprocher(o.w, 0.025)); o.e = ComputeScreenPos(o.p); return o; }
            float2 Rides(float2 x, float t, float d)
            {
                float2 s = 0; float2 dir = normalize(_MerVent.xy + 1e-4); float taille[4] = { 9.0, 3.7, 1.3, 0.45 }, force[4] = { 0.30, 0.26, 0.20, 0.12 };
                for (int k = 0; k < 4; k++) { float vu = saturate(taille[k] * 260 / d - 0.3); if (vu <= 0) break; float2 q = x / taille[k] + dir * t * (0.22 + 0.14 * k) + k * 17.3; const float e = 0.08; float h = BruitL(q); s += float2(BruitL(q + float2(e, 0)) - h, BruitL(q + float2(0, e)) - h) / e * force[k] * vu; } return s;
            }
            half4 Eau(P i, bool face : SV_IsFrontFace) : SV_Target
            {
                float d = distance(i.w, _WorldSpaceCameraPos); float3 v = (_WorldSpaceCameraPos - i.w) / d; float2 e = i.e.xy / i.e.w; float2 pente = Rides(i.w.xz, _Time.y, d) * _Rides * (0.35 + _MerVent.z); pente += (float2(BruitL(i.w.xz * 9 + _Time.y * 5), BruitL(i.w.zx * 9 - _Time.y * 5)) - 0.5) * _MerVent.w * 0.5 * smoothstep(60, 10, d); float3 n = normalize(float3(-pente.x, 1, -pente.y));
                if (!face) { half3 dessus = SampleSceneColor(e + n.xz * 0.06); return half4(dessus * float3(0.75, 0.92, 0.95), 1); }
                float ici = i.e.w; float2 tordu = e + n.xz * 0.035 * saturate(4 / d + 0.1); float fond = LinearEyeDepth(SampleSceneDepth(tordu), _ZBufferParams); if (fond < ici) { tordu = e; fond = LinearEyeDepth(SampleSceneDepth(e), _ZBufferParams); } float epais = max(0, fond - ici) * d / max(ici, 0.01), profond = epais * saturate(v.y + 0.02);
                float3 passe = exp(-epais * float3(0.55, 0.16, 0.13)); if (d > _ProjectionParams.z * 0.4) passe = 0; Light l = GetMainLight(TransformWorldToShadowCoord(i.w)); float jour = saturate(dot(l.color, 0.33)); float3 ciel = SampleSH(float3(0, 1, 0));
                float3 trouble = _Fonce.rgb * (ciel + l.color * saturate(l.direction.y)) * 1.6; float3 sous = SampleSceneColor(tordu) * passe + trouble * (1 - passe.g);
                float f = 0.02 + 0.98 * pow(1 - saturate(dot(n, v)), 5); float3 r = reflect(-v, n); r.y = abs(r.y); float3 reflet = GlossyEnvironmentReflection(r, i.w, 0.12 + 0.25 * saturate(d / 4000), 1, e);
                float3 h = normalize(l.direction + v); float eclat = pow(saturate(dot(n, h)), lerp(900, 120, saturate(d / 1500))) * lerp(14, 3, saturate(d / 1500)) * l.shadowAttenuation; float3 c = lerp(sous, reflet, saturate(f)) + l.color * eclat * f * 8;
                float ecume = smoothstep(0.16, 0.02, profond + (NuagesLoin(i.w.xz * 1.7 + _Time.y * 0.12) - 0.5) * 0.18) * smoothstep(90, 30, d) * step(0.0001, epais); c = lerp(c, (ciel + l.color * 0.7) * 0.75, ecume * 0.55);
                return half4(lerp(_HorizonAir.rgb, c, Air(d)), saturate(profond * 18));
            }
            ENDHLSL
        }
    }
}
