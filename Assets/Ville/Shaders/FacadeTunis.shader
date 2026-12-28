// Les façades de la ville : une seule matière pour les murs, les toits et toutes les pièces (docs/BATIMENTS.md, partie 11)
Shader "TunisNoir/FacadeTunis"
{
    Properties
    {
        [NoScaleOffset] _Couleurs("Couleurs", 2DArray) = "" {}
        [NoScaleOffset] _Reliefs("Reliefs", 2DArray) = "" {}
        [NoScaleOffset] _Reglages("Réglages des matières", 2D) = "black" {}
        [NoScaleOffset] _Palette("Palette", 2D) = "white" {}
        _Relief("Force du relief", Range(0, 1.5)) = 0.7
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
            #pragma fragment Facade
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
            half4 Facade(Passage i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i); Fondre(i.w, i.p.xy); uint tranche = i.m.x, code = i.m.y; float loin = distance(i.w, _WorldSpaceCameraPos); float3 n = normalize(i.n), v = (_WorldSpaceCameraPos - i.w) / loin;
                float usure = (i.valeur >> 8 & 63) / 63.0, sale = (i.valeur >> 14 & 63) / 63.0; if (i.m.z > 0) { usure = 0.45; sale = 0.45; } // une fenêtre garde ses 32 bits pour ce qu'il y a derrière
                float decale = (i.valeur >> 24) / 255.0;
                float4 r0 = LOAD_TEXTURE2D(_Reglages, int2(tranche & 63, 0)), r1 = LOAD_TEXTURE2D(_Reglages, int2(tranche & 63, 1)); float2 uv = i.uv * r0.x + float2(decale * 7.3, decale * 3.1) * step(tranche, 15);
                [branch] if (r0.w > 0 && loin < 8 && _VilleReglages.x > 0) { float h = SAMPLE_TEXTURE2D_ARRAY(_Couleurs, sampler_Couleurs, uv, tranche).a; uv -= VersLImage(n, i.w, i.uv, v) * (1 - h) * r0.w * r0.x * smoothstep(8, 5, loin); }
                float4 c = SAMPLE_TEXTURE2D_ARRAY(_Couleurs, sampler_Couleurs, uv, tranche), m = SAMPLE_TEXTURE2D_ARRAY(_Reliefs, sampler_Reliefs, uv, tranche); bool mur = tranche <= 12;
                // Deux versions de la même matière, mêlées par un masque large : le motif ne se répète jamais à l'œil
                float2 la = float2(dot(i.w.xz, float2(0.83, 0.56)), i.w.y); if (n.y > 0.7) la = i.w.xz; float large = Nuages(la * 0.13 + decale * 40);
                [branch] if (mur && loin < 60) { float2 u2 = float2(uv.y, -uv.x) * 0.83 + 0.37; if (tranche >= 4 && tranche <= 7) u2 = uv + float2(0.37, 0.5); float k = smoothstep(0.42, 0.58, large); c = lerp(c, SAMPLE_TEXTURE2D_ARRAY(_Couleurs, sampler_Couleurs, u2, tranche), k); float4 m2 = SAMPLE_TEXTURE2D_ARRAY(_Reliefs, sampler_Reliefs, u2, tranche); if (tranche < 4 || tranche > 7) m2.ga = float2(1 - m2.a, m2.g); m = lerp(m, m2, k); }
                float3 teinte = r1.yzw; float melange = 0;
                if (code == 252) { teinte = LOAD_TEXTURE2D(_Palette, int2(round(i.c.r * 255), 0)).rgb; melange = 1; i.c = 0; }
                if (code < 201) { teinte = LOAD_TEXTURE2D(_Palette, int2(code, 0)).rgb; melange = 1; } else if (code == 254) { teinte = LOAD_TEXTURE2D(_Palette, int2(i.valeur & 127, 0)).rgb; melange = 1; } else if (code == 253) { teinte = LOAD_TEXTURE2D(_Palette, int2(128 + (i.valeur & 127), 0)).rgb; melange = 1; }
                float contraste = tranche == 3 ? 0.2 : tranche == 2 ? 0.7 : 1; // la chaux et l'enduit projeté : des nuances, pas des taches
                float3 couleur = melange > 0 ? teinte * lerp(1, dot(c.rgb, float3(0.2126, 0.7152, 0.0722)) / max(0.05, r1.x), contraste) : c.rgb * teinte; float rugueux = m.r, occ = m.b; float2 t = float2(m.a, m.g) * 2 - 1; float3 lumiere = 0; float metal = r0.y;
                t *= r0.z * _Relief * smoothstep(120, 40, loin);

                // L'usure suit l'eau et la main, jamais le hasard
                float grain = Bruit(i.uv * 9 + decale * 31), fin = Bruit(i.uv * 31 + 7);
                float3 clair = lerp(dot(couleur, float3(0.3, 0.6, 0.1)).xxx, float3(1, 0.97, 0.9), 0.12); float soleil = saturate(dot(n, normalize(float3(-0.5, 0.25, -0.83)))); // délavé au sud et à l'ouest
                couleur = lerp(couleur, clair * 1.04, soleil * usure * 0.28 * melange); couleur *= 1 + (large - 0.5) * (mur ? 0.16 : 0.05) * (0.4 + usure);
                float coule = i.c.r * smoothstep(0.35, 0.8, Bruit(float2(i.uv.x * 11 + decale * 17, i.uv.y * 0.55)) * 0.75 + grain * 0.35) * saturate(sale * 1.5); couleur *= lerp(1, float3(0.42, 0.40, 0.37), coule * 0.75);
                float bas = saturate(i.c.g * 1.25 - 0.25 + (grain - 0.5) * 0.7) * saturate(usure * 1.6); couleur *= lerp(1, float3(0.62, 0.60, 0.52), bas * 0.8); couleur = lerp(couleur, float3(0.82, 0.81, 0.77), smoothstep(0.62, 0.75, fin * 0.5 + grain * 0.5) * bas * 0.35); // l'humidité, puis le sel
                float mousse = saturate(n.z) * i.c.g * smoothstep(0.5, 0.8, large) * usure; couleur = lerp(couleur, float3(0.22, 0.26, 0.15), mousse * 0.5);
                float arete = smoothstep(1.28 - usure * 0.6, 1.4 - usure * 0.6, i.c.b + (fin - 0.5) * 0.5); couleur = lerp(couleur, mur ? float3(0.62, 0.59, 0.54) : couleur * 0.6, arete * 0.6); couleur *= lerp(1, 0.72, i.c.a * smoothstep(0.5, 0.75, grain));
                // L'enduit tombé montre la brique ou le ciment ; les réparations n'ont jamais la bonne couleur
                [branch] if (tranche < 4 && usure > 0.45 && loin < 160)
                {
                    float trou = Nuages(la * 0.42 + decale * 91 + 5) - 0.18 * i.c.g; float ouvert = smoothstep(0.23, 0.21, trou + (1 - usure) * 0.22), bord = smoothstep(0.27, 0.22, trou + (1 - usure) * 0.22) - ouvert;
                    [branch] if (ouvert + bord > 0.001) { float4 b0 = LOAD_TEXTURE2D(_Reglages, int2(4, 0)); float3 q = SAMPLE_TEXTURE2D_ARRAY(_Couleurs, sampler_Couleurs, i.uv * b0.x, usure > 0.72 ? 4 : 5).rgb; float4 q2 = SAMPLE_TEXTURE2D_ARRAY(_Reliefs, sampler_Reliefs, i.uv * b0.x, usure > 0.72 ? 4 : 5); couleur = lerp(couleur, q * (usure > 0.72 ? 0.9 : 1), ouvert) * (1 - bord * 0.45); t = lerp(t, (q2.ag * 2 - 1) * _Relief, ouvert); rugueux = lerp(rugueux, q2.r, ouvert); }
                    float repare = smoothstep(0.80, 0.815, Nuages(la * 0.31 + decale * 57 + 21)); couleur = lerp(couleur, couleur * float3(0.86, 0.88, 0.9) + 0.05, repare * 0.55);
                }
                if (tranche == 30) lumiere = float3(1, 0.78, 0.5) * 3 * _VilleTemps.y * Courant(i.w);
                if (code == 250) // une fenêtre vue de loin
                {
                    float g = H1(floor(i.w.xz * 0.7) + floor(i.w.y * 0.5) * 7.1 + decale * 91); couleur = float3(0.05, 0.06, 0.07); rugueux = 0.12; metal = 0; float jour = PartAllumee(_VilleTemps.x + (H1(g * 91) - 0.5)); lumiere = lerp(float3(1, 0.72, 0.42), float3(0.8, 0.9, 1), step(0.75, frac(g * 13.7))) * step(g, jour) * _VilleTemps.y * Courant(i.w) * 0.8;
                }
                if (code == 251) couleur = 0.08;
                if (code == 252 && n.y < 0.5) // une silhouette lointaine : les rangées de fenêtres sont dessinées, jamais sous le toit
                {
                    float2 q = float2(i.uv.x / 3.1, i.uv.y / 3.1), k = floor(q), f = frac(q); float g = H1(k + floor(decale * 255)); float dedans = step(abs(f.x - 0.5), 0.2) * step(abs(f.y - 0.5), 0.22) * step(0.2, g) * step(0, i.uv.y); dedans *= smoothstep(1.2, 0.5, max(fwidth(q.x), fwidth(q.y)));
                    couleur = lerp(couleur, float3(0.07, 0.08, 0.09), dedans); g = H1(k * 1.7 + 5); lumiere = lerp(float3(1, 0.72, 0.42), float3(0.8, 0.9, 1), step(0.75, frac(g * 13.7))) * step(g, PartAllumee(_VilleTemps.x + (frac(g * 91) - 0.5))) * dedans * _VilleTemps.y * Courant(i.w) * 0.8;
                }
                // Un mur mouillé fonce d'abord en haut, là où le ciel le voit
                float mouille = 0; [branch] if (_HumiditeSol > 0.01) { float2 devant = i.w.xz + n.xz * 0.4; float ciel = _CarteAbriInfo.w > 0 ? smoothstep(0.6, 0.1, Sommet(devant) - i.w.y) : 1; float haut = n.y > 0.5 ? 1 : 0.35 + 0.65 * smoothstep(0.65, 0.35, Bruit(float2(i.uv.x * 3.1, i.uv.y * 0.35)) + 0.25 - i.c.r * 0.6); mouille = saturate(_HumiditeSol * 1.4) * ciel * haut * (1 - metal); }
                couleur *= lerp(1, 0.62, mouille * smoothstep(0.15, 0.5, rugueux)); rugueux = lerp(rugueux, 0.28, mouille * 0.8);
                couleur = lerp(couleur, float3(0.72, 0.58, 0.40), saturate(_SableSol) * saturate(n.y * 0.8 + 0.15) * 0.6);
                n = Tordre(n, i.w, i.uv, t);
                return Eclairer(i, n, saturate(couleur), metal, saturate(1 - rugueux), occ * lerp(1, 0.75, bas), lumiere);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster" Tags { "LightMode"="ShadowCaster" } ZWrite On ColorMask 0
            HLSLPROGRAM
            #pragma vertex Ombre
            #pragma fragment Rien
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #include "Ville.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection, _LightPosition;
            Passage Ombre(Entree i)
            {
                Passage o = Sommets(i);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 l = normalize(_LightPosition - o.w);
                #else
                float3 l = _LightDirection;
                #endif
                o.p = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(o.w, o.n, l))); return o;
            }
            half4 Rien(Passage i) : SV_Target { Fondre(i.w, i.p.xy); return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags { "LightMode"="DepthOnly" } ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex Sommets
            #pragma fragment Fond
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #include "Ville.hlsl"
            half Fond(Passage i) : SV_Target { Fondre(i.w, i.p.xy); return i.p.z; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals" Tags { "LightMode"="DepthNormals" } ZWrite On
            HLSLPROGRAM
            #pragma vertex Sommets
            #pragma fragment Normales
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #include "Ville.hlsl"
            half4 Normales(Passage i) : SV_Target { Fondre(i.w, i.p.xy); return half4(NormalizeNormalPerPixel(i.n), 0); }
            ENDHLSL
        }
    }
}
