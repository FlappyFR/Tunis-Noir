// Derrière chaque vitre, une fausse pièce en profondeur et quelqu'un qui allume ou non (docs/BATIMENTS.md, partie 12). Aucun script ne tourne par fenêtre.
Shader "TunisNoir/VitreTunis"
{
    Properties
    {
        [NoScaleOffset] _Palette("Palette", 2D) = "white" {}
        [Toggle(_FONDU)] _Fondu("Fondu selon la distance", Float) = 0
        _Distances("Apparaît de x à y, disparaît de z à w (m)", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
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
            #pragma fragment Vitre
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #include "Ville.hlsl"
            float3 Tissu(float h) { return h < 0.35 ? float3(0.80, 0.77, 0.70) : h < 0.5 ? float3(0.62, 0.33, 0.24) : h < 0.65 ? float3(0.35, 0.45, 0.52) : h < 0.8 ? float3(0.72, 0.60, 0.38) : float3(0.45, 0.50, 0.36); }
            half4 Vitre(Passage i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i); Fondre(i.w, i.p.xy); uint genre = i.m.x, val = i.valeur; if (i.m.y == 1) { uint4 k = (uint4)round(i.c * 255); val = k.x | k.y << 8 | k.z << 16 | k.w << 24; }
                float foyer = (val >> 8 & 255) / 255.0, seul = (val >> 24) / 255.0; uint piece = val >> 16 & 15, rideau = val >> 20 & 15; float loin = distance(i.w, _WorldSpaceCameraPos); float3 v = (_WorldSpaceCameraPos - i.w) / loin, n = normalize(i.n);
                bool boutique = piece == 7, vide = rideau == 15 || piece == 0;
                // La pièce : un peu plus large que la fenêtre, 3,6 m de fond
                float3 T = normalize(cross(float3(0, 1, 0), n)), d = float3(dot(-v, T), -v.y, dot(v, n)); d.z = max(d.z, 0.02); float bas = genre == 1 ? -1.6 : genre >= 5 ? 0 : -0.9; float3 q = float3(i.uv, 0); float2 x = genre >= 6 ? float2(-1.2, 4) : float2(-0.9 - foyer * 0.6, 2.1 + frac(foyer * 7.7) * 0.8); if (genre == 4) x.y += 0.8; float2 y = float2(bas, bas + 2.75); float fond = boutique ? 5.5 : 3.6;
                float3 tt = float3((d.x > 0 ? x.y - q.x : x.x - q.x) / (abs(d.x) < 1e-4 ? 1e-4 : d.x), (d.y > 0 ? y.y - q.y : y.x - q.y) / (abs(d.y) < 1e-4 ? 1e-4 : d.y), fond / d.z); float t = min(tt.x, min(tt.y, tt.z)); float3 h = q + d * max(t, 0);
                float3 murs = lerp(float3(0.78, 0.74, 0.66), Tissu(frac(foyer * 5.3)), 0.35 + 0.3 * frac(foyer * 11.1)); if (piece == 3 || piece == 4) murs = float3(0.75, 0.80, 0.82); float3 c = murs; float ombre = 1;
                if (t == tt.y) { c = d.y > 0 ? float3(0.85, 0.84, 0.80) : lerp(float3(0.42, 0.30, 0.20), float3(0.62, 0.58, 0.52), step(0.5, frac(foyer * 3.7))); if (d.y < 0) c *= 0.85 + 0.15 * step(0.04, min(frac(h.x * 2.5), frac(h.z * 2.5))); }
                else if (t == tt.z)
                {
                    // Des meubles en silhouette sur le mur du fond : chacun a les siens
                    float2 f = float2(h.x, h.y - y.x); float a = frac(foyer * 17.3) * 1.4 + x.x + 0.2, l = 0.9 + frac(foyer * 23.1); float3 bois = lerp(float3(0.30, 0.19, 0.11), float3(0.55, 0.43, 0.30), frac(foyer * 29.7)); if (vide && !boutique) l = 0;
                    if (boutique) { float e = frac(f.y / 0.42); c = e < 0.07 ? 0.30 : f.y < 2.1 ? 0.25 + 0.6 * float3(H1(floor(float2(f.x * 7, f.y / 0.42))), H1(floor(float2(f.x * 7, f.y / 0.42)) + 3), H1(floor(float2(f.x * 7, f.y / 0.42)) + 5)) : murs; }
                    else if (f.x > a && f.x < a + l && f.y < (piece == 2 ? 2.0 : piece == 1 ? 0.8 : 0.9)) { c = bois * (abs(frac((f.x - a) / 0.5) - 0.5) > 0.47 ? 0.6 : 1); ombre = 0.9; }
                    else if (!vide && abs(f.x - a - l - 0.45) < 0.25 && abs(f.y - 1.6) < 0.18) c = abs(f.x - a - l - 0.45) > 0.21 || abs(f.y - 1.6) > 0.145 ? 0.12 : lerp(float3(0.5, 0.45, 0.3), float3(0.3, 0.45, 0.55), step(1.6, f.y));
                }
                ombre *= lerp(1, 0.55, saturate(h.z / fond)) * (0.75 + 0.25 * saturate(min(h.x - x.x, x.y - h.x) * 2));
                // Le rideau
                float voile = 0, bord = 0; float3 tissu = Tissu(frac(foyer * 41.3)); float larg = genre == 1 ? 0.6 : genre == 2 ? 0.8 : genre == 3 ? 1.4 : genre == 4 ? 2.4 : 1.4; if (!boutique && !vide && piece != 5 && piece != 6) { float pl = 0.75 + 0.25 * sin(i.uv.x * 55 + sin(i.uv.x * 13) * 2); tissu *= pl; if (rideau >= 11) voile = 0.97; else if (rideau >= 7) { voile = 0.62; tissu = lerp(tissu, 0.9 * pl, 0.8); } else if (rideau >= 3) { bord = min(i.uv.x, larg - i.uv.x); voile = 0.97 * smoothstep(0.24 + 0.05 * sin(i.uv.y * 4 + foyer * 9), 0.20, bord); } }
                float dedans = 1 - voile; c = lerp(c * ombre, tissu, voile); if (i.m.z > 0) { c = lerp(c, 0.7, 0.7); dedans *= 0.5; } // verre dépoli

                // Qui est là ? Un même logement s'allume ensemble, chacun à sa minute
                float quand = _VilleTemps.x + (frac(seul * 7.3) - 0.5) * 1.1, seuil = frac(foyer + (seul - 0.5) * 0.45), part = PartAllumee(quand); float allume;
                if (boutique) allume = step(8 + foyer, _VilleTemps.x) * step(_VilleTemps.x, 20.5 + foyer * 2); else if (piece == 5 || piece == 6) allume = step(frac(seul * 3.1), 0.35); else if (piece == 8 || vide) allume = 0; else allume = step(seuil, part);
                allume *= Courant(i.w); float3 lampe = foyer < 0.55 ? float3(1, 0.70, 0.38) : foyer < 0.85 ? float3(1, 0.90, 0.74) : float3(0.78, 0.90, 1);
                // La télé : un bleu qui bouge. Pendant un match, toutes bougent ensemble
                float tele = piece == 1 && frac(foyer * 53.1) < 0.45 ? step(17, _VilleTemps.x) * step(frac(seul * 5.7), 0.75) : 0; [branch] if (tele * allume > 0) { float g = _VilleTemps.w > 0.5 ? 1 : foyer * 77 + 1; float f = Bruit(float2(_Time.y * 1.7 + g * 13, g)) * 0.6 + Bruit(float2(_Time.y * 6.1 + g * 5, g + 9)) * 0.4; if (_VilleTemps.w > 0.5 && _TeleMatch >= 0) f = _TeleMatch; lampe = lerp(float3(0.30, 0.45, 1), float3(0.65, 0.80, 1), f) * (0.25 + 0.8 * f); }
                float force = allume * lerp(0.10, 1, _VilleTemps.y); float3 jour = SampleSH(-n) * 0.10 + SampleSH(n) * lerp(0.05, 0.35, voile); float3 lumiere = c * (jour + lampe * force * (boutique ? 1.5 : 1.15) * lerp(1, 0.7, voile));

                float sale = Nuages(i.w.xy * 1.9 + i.w.z) * 0.08; float nv = saturate(dot(n, v)), F = 0.04 + 0.96 * pow(1 - nv, 5); lumiere *= 1 - F;
                float ondule = (Bruit(i.uv * 1.3 + seul * 40) - 0.5) * 0.02; float3 n2 = normalize(n + T * ondule);
                return Eclairer(i, n2, 0.02 + sale * 0.35, 0, 0.93 - sale, 1, lumiere);
            }
            ENDHLSL
        }
        UsePass "TunisNoir/FacadeTunis/ShadowCaster"
        UsePass "TunisNoir/FacadeTunis/DepthOnly"
        UsePass "TunisNoir/FacadeTunis/DepthNormals"
    }
}
