// Le sol de la ville : bitume rapiécé, trottoirs, sable, terre (docs/TERRAIN.md, parties 2 et 6)
Shader "TunisNoir/SolTunis"
{
    Properties
    {
        [NoScaleOffset] _Couleurs("Couleurs", 2DArray) = "" {}
        [NoScaleOffset] _Reliefs("Reliefs", 2DArray) = "" {}
        [NoScaleOffset] _Reglages("Réglages des matières", 2D) = "black" {}
        _Relief("Force du relief", Range(0, 1.5)) = 0.8
        [Toggle(_FONDU)] _Fondu("Fondu selon la distance", Float) = 0
        _Distances("Apparaît de x à y, disparaît de z à w (m)", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+1" }
        HLSLINCLUDE
        #pragma target 4.5
        #pragma multi_compile_instancing
        #pragma shader_feature_local_fragment _FONDU
        ENDHLSL
        Pass
        {
            Name "ForwardLit" Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Sommets
            #pragma fragment Sol
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _DBUFFER_MRT1 _DBUFFER_MRT2 _DBUFFER_MRT3
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #include "Ville.hlsl"
            // Une réparation : un rectangle un peu tourné, d'un autre âge que le reste
            float Rustine(float2 p, float graine, out float age, out float bord)
            {
                float2 c = floor(p); float r = 0; age = 0; bord = 0; for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++) { float2 k = c + float2(a, b); float h = H1(k + graine); if (h > 0.34) continue; float2 m = k + float2(H1(k + 3 + graine), H1(k + 7 + graine)); float s, o; sincos((H1(k + 11 + graine) - 0.5) * 0.35, s, o); float2 q = p - m; q = float2(q.x * o - q.y * s, q.x * s + q.y * o); float2 t = float2(0.12 + 0.30 * H1(k + 13), 0.10 + 0.22 * H1(k + 17)); float e = max(abs(q.x) - t.x, abs(q.y) - t.y); if (e < 0.006) { r = step(e, 0); age = H1(k + 23); bord = smoothstep(0.012, 0.0, abs(e)); } } return r;
            }
            half4 Sol(Passage i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i); Fondre(i.w, i.p.xy); uint tranche = i.m.x; float loin = distance(i.w, _WorldSpaceCameraPos); float3 n = normalize(i.n); float4 r0 = LOAD_TEXTURE2D(_Reglages, int2(tranche & 63, 0)), r1 = LOAD_TEXTURE2D(_Reglages, int2(tranche & 63, 1)); float2 uv = i.uv * r0.x; float large = Nuages(i.w.xz * 0.075), moyen = Nuages(i.w.xz * 0.41 + 19);
                float4 c = SAMPLE_TEXTURE2D_ARRAY(_Couleurs, sampler_Couleurs, uv, tranche), m = SAMPLE_TEXTURE2D_ARRAY(_Reliefs, sampler_Reliefs, uv, tranche);
                [branch] if (loin < 90 && tranche != 2 && tranche != 3 && tranche != 4 && tranche != 12) { float2 u2 = float2(uv.y, -uv.x) * 0.71 + 0.37; float k = smoothstep(0.4, 0.6, moyen); c = lerp(c, SAMPLE_TEXTURE2D_ARRAY(_Couleurs, sampler_Couleurs, u2, tranche), k); float4 m2 = SAMPLE_TEXTURE2D_ARRAY(_Reliefs, sampler_Reliefs, u2, tranche); m2.ga = float2(1 - m2.a, m2.g); m = lerp(m, m2, k); }
                float3 couleur = c.rgb * r1.yzw; float rugueux = m.r, occ = m.b; float2 t = (float2(m.a, m.g) * 2 - 1) * r0.z * _Relief * smoothstep(90, 25, loin); couleur *= 1 + (large - 0.5) * 0.35;
                if (tranche == 0 || tranche == 1)
                {
                    // Le bitume se souvient : tranchées, nids-de-poule bouchés, traces de pneus, taches d'huile
                    float age, bord, r = Rustine(i.w.xz * 0.11, 0, age, bord); couleur *= lerp(1, lerp(0.62, 1.22, age), r) * (1 - bord * 0.35 * smoothstep(60, 20, loin)); float a2, b2, s = Rustine(i.w.xz * 0.23 + 40, 5, a2, b2); couleur *= lerp(1, lerp(0.72, 1.12, a2), s * step(0.5, large)) * (1 - b2 * 0.25 * step(0.5, large) * smoothstep(40, 15, loin));
                    float f = abs(Nuages(i.w.xz * 0.55 + 3) - 0.5); float fissure = smoothstep(0.007, 0.001, f) * smoothstep(0.52, 0.68, large) * smoothstep(0.42, 0.6, Bruit(i.w.xz * 1.9 + 71)) * smoothstep(35, 12, loin); // par morceaux : jamais un trait continu couleur *= 1 - fissure * 0.55; rugueux = saturate(rugueux + fissure * 0.1);
                    couleur = lerp(couleur, couleur * 1.12 + float3(0.05, 0.04, 0.02), smoothstep(0.12, 0.0, i.c.b) * 0.9); // le sable s'amasse au bord
                }
                else if (tranche == 2) { couleur *= 1 - 0.25 * smoothstep(0.55, 0.75, moyen) - 0.12 * smoothstep(0.68, 0.72, Bruit(i.w.xz * 7)); }
                else if (tranche == 6) { float mouille = smoothstep(0.42, 0.12, i.c.b); couleur *= lerp(1, 0.55, mouille); rugueux = lerp(rugueux, 0.35, mouille); }
                else if (tranche == 5 || tranche == 9) couleur = lerp(couleur, couleur * float3(0.8, 0.85, 0.6), smoothstep(0.55, 0.7, moyen) * (tranche == 5 ? 0.7 : 0.25));
                n = Tordre(n, i.w, i.uv, t); return Eclairer(i, n, saturate(couleur), 0, saturate(1 - rugueux), occ, 0);
            }
            ENDHLSL
        }
        UsePass "TunisNoir/FacadeTunis/ShadowCaster"
        UsePass "TunisNoir/FacadeTunis/DepthOnly"
        UsePass "TunisNoir/FacadeTunis/DepthNormals"
    }
}
