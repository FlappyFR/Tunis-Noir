// L'eau d'une rue inondée : brune, trouble, qui s'efface au bord, avec les ronds de la pluie et les vagues des voitures (docs/METEO.md, partie 5).
Shader "Hidden/Meteo/Crue"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-50" "RenderType" = "Transparent" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha, Zero One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Sommet
            #pragma fragment Pixel
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "Reflet.hlsl"
            float4 _Ondes[12], _Temps, _CielCrue;
            struct S { float4 p : SV_POSITION; float3 w : TEXCOORD0; };
            S Sommet(float4 p : POSITION) { S s; s.w = TransformObjectToWorld(p.xyz); s.p = TransformWorldToHClip(s.w); return s; }
            float H(float2 p) { float3 q = frac(p.xyx * 0.1031); q += dot(q, q.yzx + 33.33); return frac((q.x + q.y) * q.z); }
            float Bruit(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f); return lerp(lerp(H(i), H(i + float2(1, 0)), f.x), lerp(H(i + float2(0, 1)), H(i + 1), f.x), f.y); }
            float2 Ronds(float2 p, float force)
            {
                float2 n = 0;
                for (int k = 0; k < 2; k++)
                {
                    float2 q = p * (k == 0 ? 4.5 : 7.3) + k * 13.7, i = floor(q), f = frac(q) - 0.5; float t = _Time.y * 1.5 + H(i + k * 7) * 9, tour = floor(t), a = t - tour;
                    if (H(i + tour * 3.1) > force) continue;
                    float2 c = (float2(H(i + tour), H(i + tour + 50)) - 0.5) * 0.4, d = f - c; float r = length(d);
                    n += d / max(r, 1e-3) * sin((r - a * 0.42) * 48) * smoothstep(0.10, 0.0, abs(r - a * 0.42)) * (1 - a) * smoothstep(0.5, 0.35, max(abs(f.x), abs(f.y)));
                }
                return n;
            }
            half4 Pixel(S s) : SV_Target
            {
                float2 uv = s.p.xy / _ScaledScreenParams.xy;
                float3 v = _WorldSpaceCameraPos - s.w; float loin = length(v); v /= loin;
                // Le petit clapot, poussé par le courant
                float2 q = s.w.xz - _Temps.zw * _Temps.x;
                float2 n = float2(Bruit(q * 1.7 + _Temps.x * 0.35) - Bruit(q * 1.7 + 11.3 - _Temps.x * 0.3), Bruit(q * 1.7 + 23.1 + _Temps.x * 0.3) - Bruit(q * 1.7 + 37.7 - _Temps.x * 0.35)) * 0.045 * saturate(9 / loin);
                n += (float2(Bruit(q * 6.1), Bruit(q * 6.1 + 5.2)) - 0.5) * 0.03 * saturate(12 / loin);
                if (loin < 25 && _Temps.y > 0.01) n += Ronds(s.w.xz, _Temps.y) * 0.16 * smoothstep(25, 14, loin);
                float ecume = 0;
                for (int i = 0; i < 12; i++)
                {
                    float a = _Temps.x - _Ondes[i].z;
                    if (_Ondes[i].w <= 0 || a > 3.5) continue;
                    float2 d = s.w.xz - _Ondes[i].xy; float r = length(d), o = r - a * 2.4, force = _Ondes[i].w * (1 - a / 3.5);
                    float forme = exp(-o * o * 2.2);
                    n += d / max(r, 0.01) * sin(o * 3.2) * forme * force * 0.55;
                    ecume += exp(-o * o * 9) * force * smoothstep(1.6, 0, a);
                }
                float3 m = normalize(float3(-n.x, 1, -n.y));
                // Ce qu'il y a dessous
                float fond = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams), ici = s.p.w;
                float2 uv2 = uv + n * 0.05 * saturate((fond - ici) * 3) / max(1, loin * 0.25);
                float fond2 = LinearEyeDepth(SampleSceneDepth(uv2), _ZBufferParams);
                if (fond2 < ici) { uv2 = uv; fond2 = fond; }
                float cosinus = max(0.08, abs(v.y)), epais = max(0, (fond2 - ici) / max(1e-3, ici) * loin), bas = max(0, (fond - ici) / max(1e-3, ici) * loin * cosinus);
                float3 lum = max(0, SampleSH(half3(0, 1, 0)));
                Light soleil = GetMainLight();
                lum += soleil.color * saturate(soleil.direction.y) * 0.8;
                #if defined(_ADDITIONAL_LIGHTS)
                float3 eclats = 0;
                InputData inputData = (InputData)0; inputData.positionWS = s.w; inputData.normalizedScreenSpaceUV = uv;
                uint nombre = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(nombre)
                    Light l = GetAdditionalLight(lightIndex, s.w);
                    lum += l.color * l.distanceAttenuation * saturate(l.direction.y) * 0.6;
                    float3 h = normalize(l.direction + v);
                    eclats += l.color * l.distanceAttenuation * pow(saturate(dot(m, h)), 180) * 2.5;
                LIGHT_LOOP_END
                #else
                float3 eclats = 0;
                #endif
                float3 boue = float3(0.165, 0.125, 0.075) * (0.85 + 0.3 * Bruit(q * 0.35));
                float trouble = 1 - exp(-epais * 6.5);
                float3 c = lerp(SampleSceneColor(uv2), boue * lum, trouble);
                float F = 0.02 + 0.98 * pow(1 - saturate(dot(m, v)), 5);
                // Le pont, les façades, les phares ; sinon le ciel
                float3 dir = reflect(-v, normalize(lerp(m, float3(0, 1, 0), 0.75))); dir.y = max(dir.y, 0.02);
                float4 vu = Reflet(s.w, dir);
                c = lerp(c, lerp(_CielCrue.rgb, vu.rgb, vu.a), F * 0.8) + eclats;
                float dessus = saturate(ecume) * (0.5 + 0.5 * step(0.45, Bruit(s.w.xz * 9 + _Temps.x)));
                // Un liseré d'écume et de déchets au bord
                dessus = max(dessus, smoothstep(0.035, 0.012, bas) * step(0.52, Bruit(s.w.xz * 5)) * 0.35);
                c = lerp(c, float3(0.62, 0.57, 0.48) * lum, dessus);
                #if defined(FOG_LINEAR) || defined(FOG_EXP) || defined(FOG_EXP2)
                c = lerp(unity_FogColor.rgb, c, ComputeFogIntensity(ComputeFogFactor(TransformWorldToHClip(s.w).z)));
                #endif
                float bord = smoothstep(0.002, 0.03, bas);
                return half4(c, bord);
            }
            ENDHLSL
        }
    }
}
