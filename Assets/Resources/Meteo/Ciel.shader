// Le ciel de Tunis à toute heure et par tous les temps (docs/METEO.md, partie 10). Les nuages viennent de vraies photos de ciel ; la lumière, l'heure et la quantité viennent du jeu.
Shader "Hidden/TunisNoir/Ciel"
{
    Properties
    {
        _Epars ("Nuages épars", 2D) = "black" {}
        _Couvert ("Ciel couvert", 2D) = "gray" {}
        _Orage ("Ciel d'orage", 2D) = "gray" {}
        _LuneImage ("Lune", 2D) = "white" {}
    }
    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    TEXTURE2D(_Epars); TEXTURE2D(_Couvert); TEXTURE2D(_Orage); TEXTURE2D(_LuneImage);
    SAMPLER(sampler_LinearRepeatU_ClampV);
    #include "Nuage.hlsl"
    ENDHLSL
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            float4 _Astre;      // vers le soleil, hauteur en degrés
            float4 _Lune;       // vers la lune, force
            float4 _Brouillard; // couleur de l'horizon, épaisseur (1 = on voit loin)
            float4 _Nuages;     // épars, couvert, noirceur, éclair
            float4 _Reglage;    // tour du ciel, clarté, sable, arc-en-ciel
            float4 _Teinte;     // couleur ajoutée au ciel couvert
            struct A { float4 p : POSITION; };
            struct V { float4 p : SV_POSITION; float3 d : TEXCOORD0; };
            V vert(A i) { V o; o.p = TransformObjectToHClip(i.p.xyz); o.d = i.p.xyz; return o; }
            float Point3(float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }

            half4 frag(V i) : SV_Target
            {
                float3 d = normalize(i.d);
                float y = max(d.y, 0), h = _Astre.w;
                float jour = smoothstep(-5, 14, h), soir = smoothstep(-11, -1, h) * (1 - smoothstep(4, 20, h)), nuit = 1 - smoothstep(-13, -3, h);
                float devant = saturate(dot(normalize(float3(d.x, 0.0001, d.z)), normalize(float3(_Astre.x, 0.0001, _Astre.z))) * 0.5 + 0.5);
                // Ciel clair : profond en haut, pâle à l'horizon, chaud du côté du soleil quand il est bas
                float3 zenith = lerp(float3(0.0035, 0.006, 0.015), float3(0.07, 0.19, 0.47), jour) + soir * float3(0.02, 0.025, 0.06);
                float3 horizon = lerp(float3(0.011, 0.017, 0.033), float3(0.46, 0.62, 0.80), jour);
                horizon = lerp(horizon, lerp(float3(0.24, 0.19, 0.27), float3(0.98, 0.45, 0.17), devant * devant) * lerp(0.35, 1, smoothstep(-9, 2, h)), soir * 0.85);
                float3 c = lerp(zenith, horizon, pow(1 - y, 5));
                c = lerp(c, horizon, 0.35 * exp(-y * 9));
                float s = dot(d, _Astre.xyz);
                float3 feu = lerp(float3(1, 0.42, 0.14), float3(1, 0.95, 0.85), smoothstep(-1, 18, h));
                float leve = smoothstep(-2.5, 0.5, h);
                c += feu * leve * (0.22 * pow(saturate(s), 24) + 0.35 * pow(saturate(s), 400));
                float disque = smoothstep(0.99992, 0.99997, s) * leve;

                // La lune et les étoiles
                float dehors = 0; float3 astres = 0;
                if (nuit > 0.01 && d.y > 0)
                {
                    float3 g = floor(d * 210); float n = Point3(g);
                    float3 cg = normalize((g + 0.5) / 210);
                    float e = smoothstep(0.0016, 0.0002, length(d - cg)) * step(0.988, n);
                    astres = e * lerp(float3(0.75, 0.82, 1), float3(1, 0.9, 0.75), frac(n * 917)) * lerp(0.15, 0.9, frac(n * 4801)) * smoothstep(0.02, 0.3, y) * nuit;
                }
                float lm = dot(d, _Lune.xyz);
                if (_Lune.w > 0 && lm > 0.99)
                {
                    float3 cote = normalize(cross(float3(0, 1, 0), _Lune.xyz)), haut = cross(_Lune.xyz, cote);
                    float2 q = float2(dot(d, cote), dot(d, haut)) / 0.0125; float r2 = dot(q, q);
                    astres *= step(1, r2);
                    if (r2 < 1) { float3 m = float3(q, sqrt(1 - r2)); float2 uv = float2(0.5 + atan2(m.x, m.z) / TWO_PI, 0.5 + asin(m.y) / PI); dehors = smoothstep(1, 0.93, r2); astres += SAMPLE_TEXTURE2D_LOD(_LuneImage, sampler_LinearRepeatU_ClampV, uv, 0).rgb * 1.7 * dehors * _Lune.w; }
                    astres += float3(0.5, 0.6, 0.8) * 0.12 * pow(saturate((lm - 0.99) * 100), 6) * _Lune.w;
                }

                // Les nuages, sur la voûte
                float2 uv = float2(atan2(d.x, d.z) / TWO_PI + _Reglage.x, asin(saturate(y)) / HALF_PI);
                float3 eclaire = lerp(lerp(float3(0.02, 0.026, 0.045), float3(0.95, 0.95, 0.96), jour), lerp(float3(0.32, 0.25, 0.33), float3(1.05, 0.55, 0.32), devant), soir * 0.75);
                float3 ombre = lerp(float3(0.008, 0.011, 0.02), float3(0.42, 0.47, 0.55), jour) + soir * float3(0.06, 0.04, 0.07);
                float3 e1 = SAMPLE_TEXTURE2D_LOD(_Epars, sampler_LinearRepeatU_ClampV, uv, 0).rgb;
                float masque = Nuage(e1, _Nuages.x) * smoothstep(0.0, 0.06, y);
                c = lerp(c, lerp(ombre, eclaire, smoothstep(0.12, 0.85, dot(e1, 0.333))), masque * 0.96);
                float couvre = _Nuages.y;
                float2 uv2 = float2(uv.x * 1.0 + _Reglage.x * 0.7, uv.y);
                float g1 = dot(SAMPLE_TEXTURE2D_LOD(_Couvert, sampler_LinearRepeatU_ClampV, uv2, 0).rgb, 0.333), g2 = dot(SAMPLE_TEXTURE2D_LOD(_Orage, sampler_LinearRepeatU_ClampV, uv2 + float2(0.31, 0), 0).rgb, 0.333);
                float gris = lerp(g1, g2 * 0.8, _Nuages.z);
                float3 plafond = lerp(ombre, eclaire, saturate(gris * 1.05)) * lerp(0.86, 0.5, _Nuages.z) * _Teinte.rgb;
                plafond += _Nuages.w * float3(0.75, 0.8, 1) * (0.35 + 0.9 * gris);
                c = lerp(c, plafond, couvre);
                c *= _Reglage.y;
                float cache = saturate(max(masque, couvre) * 1.02);
                c += (astres + disque * feu * 12 * (1 - _Reglage.z)) * (1 - cache);

                // Arc-en-ciel : 42° autour du point opposé au soleil
                if (_Reglage.w > 0) { float a = degrees(acos(clamp(dot(d, -_Astre.xyz), -1, 1))); float t = (a - 40.2) / 2.3; if (t > 0 && t < 1) c += _Reglage.w * sin(PI * t) * saturate(float3(smoothstep(0.5, 0.95, t), 1 - abs(t - 0.5) * 3, smoothstep(0.55, 0.05, t))) * 0.35; }

                // L'air entre nous et le ciel
                float voile = exp(-max(d.y, 0) * _Brouillard.w);
                voile = max(voile, saturate(1 - _Brouillard.w * 0.9));
                c = lerp(c, _Brouillard.rgb, voile * (d.y < 0 ? 1 : smoothstep(14, 5, _Brouillard.w) * 0.35 + 0.65));
                // Le soleil pâle derrière le sable ou la brume : un disque qu'on regarde en face
                c += disque * _Reglage.z * float3(0.28, 0.25, 0.2) * leve;
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
