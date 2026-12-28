// Le sol sous la pluie, le sable et la neige (docs/METEO.md, parties 4 et 10). Dessiné une fois sur tout l'écran, après le décor : résultat = lumière ajoutée + image × ce qu'il en reste.
Shader "Hidden/TunisNoir/SolMouille"
{
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-100" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One SrcAlpha, Zero One ZWrite Off ZTest Always Cull Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "Abri.hlsl"
            float _HumiditeSol, _SableSol, _PluieSol; float4 _NeigeSol, _CielSol;
            TEXTURE2D(_CarteFlaques); SAMPLER(sampler_CarteFlaques);
            float4 _CarteFlaquesInfo, _NiveauFlaques;
            struct V { float4 p : SV_POSITION; };
            V vert(float4 p : POSITION) { V o; o.p = float4(p.xy, UNITY_NEAR_CLIP_VALUE, 1); return o; }
            float H(float2 p) { float3 q = frac(p.xyx * 0.1031); q += dot(q, q.yzx + 33.33); return frac((q.x + q.y) * q.z); }
            float Bruit(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f); return lerp(lerp(H(i), H(i + float2(1, 0)), f.x), lerp(H(i + float2(0, 1)), H(i + 1), f.x), f.y); }
            // Les ronds des gouttes dans l'eau
            float2 Ronds(float2 p, float force)
            {
                float2 n = 0;
                for (int k = 0; k < 2; k++)
                {
                    float2 q = p * (k == 0 ? 5.5 : 8.7) + k * 13.7, i = floor(q), f = frac(q) - 0.5; float t = _Time.y * 1.5 + H(i + k * 7) * 9, tour = floor(t), a = t - tour;
                    if (H(i + tour * 3.1) > force) continue;
                    float2 c = (float2(H(i + tour), H(i + tour + 50)) - 0.5) * 0.4, d = f - c; float r = length(d), o = r - a * 0.42;
                    n += d / max(r, 1e-3) * sin(o * 48) * smoothstep(0.10, 0.0, abs(o)) * (1 - a) * smoothstep(0.5, 0.35, max(abs(f.x), abs(f.y)));
                }
                return n;
            }
            // Ce que l'eau reflète, pris dans l'image
            float4 Reflet(float3 w, float3 r)
            {
                // Tout droit à l'écran aussi : un seul produit de matrice, puis des additions
                float pas = 0.4;
                float4 c = TransformWorldToHClip(w + r * 0.12), dc = mul(UNITY_MATRIX_VP, float4(r, 0));
                for (int i = 0; i < 12; i++)
                {
                    c += dc * pas; pas *= 1.42;
                    if (c.w <= 0) break;
                    float2 uv = c.xy / c.w * 0.5 + 0.5;
                    #if UNITY_UV_STARTS_AT_TOP
                    uv.y = 1 - uv.y;
                    #endif
                    if (any(uv < 0) || any(uv > 1)) break;
                    float z = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams), e = c.w - z;
                    if (e > 0 && e < pas * 1.3 + 0.15)
                    {
                        float2 b = smoothstep(0, 0.12, uv) * smoothstep(0, 0.12, 1 - uv);
                        return float4(SampleSceneColor(uv), b.x * b.y);
                    }
                }
                return 0;
            }
            float Eclat(float3 n, float3 v, float3 l, float rug)
            {
                float3 h = normalize(l + v); float nh = saturate(dot(n, h)), a = rug * rug, d = nh * nh * (a * a - 1) + 1;
                return a * a / (d * d * 4 * max(0.1, dot(l, h) * dot(l, h)) * (rug * 4 + 2)) * saturate(dot(n, l));
            }
            half4 frag(V i) : SV_Target
            {
                float2 uv = i.p.xy / _ScaledScreenParams.xy;
                float z = SampleSceneDepth(uv);
                #if UNITY_REVERSED_Z
                if (z <= 0) discard;
                #else
                if (z >= 1) discard;
                #endif
                float3 w = ComputeWorldSpacePosition(uv, z, UNITY_MATRIX_I_VP);
                // Vu du ciel, à la hauteur mesurée : ni un mur, ni quelqu'un, ni l'intérieur d'une maison
                float ecart = abs(w.y - Sommet(w.xz));
                float ciel = 1 - smoothstep(0.10, 0.22, ecart);
                // Au bord d'un abri, la pluie poussée par le vent mouille un peu : transition en 30 cm
                if (ciel <= 0) discard;
                // Le voisin le plus proche de chaque côté : pas de contour clair autour des gens
                float2 px = 1 / _ScaledScreenParams.xy;
                float4 o = mul(UNITY_MATRIX_I_VP, ComputeClipSpacePosition(uv, 0)), dx = mul(UNITY_MATRIX_I_VP, ComputeClipSpacePosition(uv + float2(px.x, 0), 0)) - o, dy = mul(UNITY_MATRIX_I_VP, ComputeClipSpacePosition(uv + float2(0, px.y), 0)) - o;
                float4 dz = float4(UNITY_MATRIX_I_VP._m02, UNITY_MATRIX_I_VP._m12, UNITY_MATRIX_I_VP._m22, UNITY_MATRIX_I_VP._m32), q;
                q = o - dx + dz * SampleSceneDepth(uv - float2(px.x, 0)); float3 g0 = w - q.xyz / q.w;
                q = o + dx + dz * SampleSceneDepth(uv + float2(px.x, 0)); float3 g1 = q.xyz / q.w - w;
                q = o - dy + dz * SampleSceneDepth(uv - float2(0, px.y)); float3 h0 = w - q.xyz / q.w;
                q = o + dy + dz * SampleSceneDepth(uv + float2(0, px.y)); float3 h1 = q.xyz / q.w - w;
                float3 n = normalize(cross(dot(h0, h0) < dot(h1, h1) ? h0 : h1, dot(g0, g0) < dot(g1, g1) ? g0 : g1) + float3(0, 1e-9, 0)); n *= sign(n.y + 1e-5);
                ciel *= smoothstep(0.55, 0.85, n.y);
                float3 v = _WorldSpaceCameraPos - w; float loin = length(v); v /= loin;
                ciel *= 1 - smoothstep(38, 48, max(abs(w.x - _CarteAbriInfo.y), abs(w.z - _CarteAbriInfo.z)) * 48 / max(1, _CarteAbriInfo.w));

                // D'abord des taches, puis tout
                float g = Bruit(w.xz * 1.3) * 0.6 + Bruit(w.xz * 5.1) * 0.4;
                float mouille = smoothstep(g - 0.3, g + 0.15, _HumiditeSol * 1.35 - 0.2) * saturate(_HumiditeSol * 8) * ciel;
                float eau = 0;
                if (_CarteFlaquesInfo.z > 0)
                {
                    float2 c = (w.xz - _CarteFlaquesInfo.xy) * _CarteFlaquesInfo.zw;
                    if (all(c > 0) && all(c < 1)) eau = max(0, min(SAMPLE_TEXTURE2D_LOD(_CarteFlaques, sampler_CarteFlaques, c, 0).r, _NiveauFlaques.x) - _NiveauFlaques.y);
                }
                // 3 mm et plus : toujours visible
                float flaque = smoothstep(0.4, 2.6, eau + (g - 0.5) * 0.8) * ciel;
                mouille = max(mouille, flaque);

                float neige = 0, gadoue = 0, grele = 0, sable = 0;
                [branch] if (_NeigeSol.x + _NeigeSol.y + _NeigeSol.z + _SableSol > 0.003)
                {
                neige = smoothstep(g * 0.9 - 0.05, g * 0.9 + 0.25, _NeigeSol.x * 1.25) * saturate(_NeigeSol.x * 6) * ciel;
                gadoue = saturate(_NeigeSol.y * 1.6 - g * 0.6) * ciel; grele = step(0.72, H(floor(w.xz * 55))) * step(H(floor(w.xz * 55) + 9), _NeigeSol.z * 1.1) * ciel * (1 - smoothstep(9, 16, loin)) + _NeigeSol.z * 0.22 * smoothstep(9, 16, loin) * ciel;
                grele *= step(0.003, _NeigeSol.z);
                float ligne = Bruit(float2(w.x * 0.7 + w.z * 0.25, w.z * 2.6)); // le vent le dépose en rubans
                sable = saturate(_SableSol * 1.5 - 0.55 * ligne - 0.2 * g) * ciel * (1 - mouille * 0.7) * 0.85;
                }

                // Ce qui reste de l'image : le mouillé fonce
                float reste = lerp(1, 0.60, mouille) * lerp(1, 0.72, flaque);
                float3 plus = 0;

                Light soleil = GetMainLight();
                float ombre = 0;
                // Sous un ciel bouché, le soleil n'a ni reflet ni ombre
                [branch] if (dot(soleil.color, 1) > 0.25) ombre = MainLightRealtimeShadow(TransformWorldToShadowCoord(w));
                [branch] if (mouille > 0.01)
                {
                    float2 r = 0;
                    [branch] if (flaque > 0.05 && _PluieSol > 0 && loin < 22) r = Ronds(w.xz, _PluieSol) * 0.10 * flaque * smoothstep(22, 15, loin);
                    float grain = (1 - flaque) * 0.05;
                    float hasard = H(floor(w.xz * 90)); float3 m = normalize(float3(r.x + (hasard - 0.5) * grain, 1, r.y + (frac(hasard * 37) - 0.5) * grain));
                    m = normalize(lerp(n, m, 0.9));
                    float nv = saturate(dot(m, v)), F = 0.02 + 0.98 * pow(1 - nv, 5);
                    float3 dir = reflect(-v, m); dir.y = max(dir.y, 0.02);
                    float rug = lerp(0.42, 0.07, flaque);
                    float3 vu = _CielSol.rgb;
                    [branch] if (F > 0.035 && (flaque > 0.05 || (mouille > 0.6 && nv < 0.2))) { float4 e = Reflet(w, dir); vu = lerp(vu, e.rgb, e.a * lerp(0.55, 1, flaque)); }
                    plus += vu * F * lerp(0.42, 1, flaque) * mouille;
                    plus += min(4, Eclat(m, v, soleil.direction, max(rug, 0.12))) * soleil.color * ombre * 0.35 * mouille;
                    #if defined(_ADDITIONAL_LIGHTS)
                    InputData inputData = (InputData)0; inputData.positionWS = w; inputData.normalizedScreenSpaceUV = uv;
                    uint nombre = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(nombre)
                        Light l = GetAdditionalLight(lightIndex, w);
                        plus += min(3, Eclat(m, v, l.direction, max(rug, 0.2))) * l.color * l.distanceAttenuation * 0.30 * mouille;
                    LIGHT_LOOP_END
                    #endif
                }
                float blanc = saturate(neige + grele * (1 - neige));
                float couvre = saturate(max(max(sable, blanc), gadoue * 0.55));
                [branch] if (couvre > 0.003)
                {
                    float grainNeige = 0.94 + 0.1 * Bruit(w.xz * 22) + 0.05 * Bruit(w.xz * 3);
                    float3 a = sable * float3(0.52, 0.36, 0.19) * (0.85 + 0.3 * g) + blanc * float3(0.80, 0.84, 0.90) * grainNeige * (1 - sable) + gadoue * (1 - blanc) * (1 - sable) * float3(0.17, 0.17, 0.18);
                    a /= max(1e-3, sable + blanc * (1 - sable) + gadoue * (1 - blanc) * (1 - sable));
                    float3 lum = SampleSH(half3(0, 1, 0)) + soleil.color * ombre * saturate(soleil.direction.y);
                    #if defined(_ADDITIONAL_LIGHTS)
                    InputData inputData = (InputData)0; inputData.positionWS = w; inputData.normalizedScreenSpaceUV = uv;
                    uint nombre = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(nombre)
                        Light l = GetAdditionalLight(lightIndex, w);
                        lum += l.color * l.distanceAttenuation * saturate(l.direction.y);
                    LIGHT_LOOP_END
                    #endif
                    reste *= 1 - couvre;
                    plus = plus * (1 - couvre * 0.85) + a * lum * couvre;
                }
                // Le brouillard a déjà été mis sur le décor : la lumière ajoutée s'efface avec la distance, et ce qui est couvert reprend le sien
                float brume = ComputeFogIntensity(ComputeFogFactor(TransformWorldToHClip(w).z));
                #if !defined(FOG_LINEAR) && !defined(FOG_EXP) && !defined(FOG_EXP2)
                brume = 1;
                #endif
                float garde = lerp(1, reste, brume);
                return half4(plus * brume, garde);
            }
            ENDHLSL
        }
    }
}
