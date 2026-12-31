// Le ciel de Tunis à toute heure et par tous les temps (docs/CIEL.md). Le bleu, les couchers et l'heure bleue viennent des tables de l'air ; les nuages, de l'image calculée carreau par carreau.
// Ni disque du soleil, ni lune, ni étoiles ici : ils sont dessinés à part, pour ne pas être comptés deux fois dans les reflets.
Shader "Hidden/TunisNoir/Ciel"
{
    Properties { _VoieLactee ("Voie lactée (NASA)", 2D) = "black" {} _VoileHaut ("Voile haut (photo)", 2D) = "black" {} }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "CielCommun.hlsl"
            TEXTURE2D(_VoieLactee); TEXTURE2D(_VoileHaut); SAMPLER(sampler_LinearMirror_Voile);
            float versionCiel;
            float4 _CielSoleilNuages; // couleur de l'astre sur les nuages, éclairs réduits
            float4 _CielMoyen;        // couleur moyenne du ciel, noirceur
            float4 _CielLune;         // vers l'astre qui éclaire les nuages, arc-en-ciel
            float4 _CielEtoiles0, _CielEtoiles1, _CielEtoiles2; // du ciel de la scène à celui des étoiles ; w : Voie lactée
            float4 _CielEclair;       // où est l'éclair (x, z), force, rayon
            float4 _CielHaut;         // chemin du voile haut (x, z), étirement, halo
            float _CielRayons;        // rayons entre les nuages
            float4 _CielPluie;        // averse lointaine : sens (x, z), largeur, force
            struct A { float4 p : POSITION; }; struct V { float4 p : SV_POSITION; float3 d : TEXCOORD0; };
            V vert(A i) { V o; o.p = TransformObjectToHClip(i.p.xyz); o.d = i.p.xyz; return o; }

            half4 frag(V i) : SV_Target
            {
                float3 d = normalize(i.d), h = Horizon(d); float voile = VoileBas(d);
                if (voile >= 0.999) return half4(h, versionCiel * 0 + 1);
                float3 c = CielClair(d);
                // La Voie lactée, au fond
                if (_CielEtoiles0.w > 0.002 && d.y > 0)
                {
                    float3 e = float3(dot(_CielEtoiles0.xyz, d), dot(_CielEtoiles1.xyz, d), dot(_CielEtoiles2.xyz, d)); float2 uv = float2(0.5 - atan2(e.y, e.x) / TWO_PI, 0.5 + asin(clamp(e.z, -1, 1)) / PI);
                    float3 v = SAMPLE_TEXTURE2D_LOD(_VoieLactee, sampler_LinearRepeatU_ClampV_Ciel, uv, 0).rgb; c += max(0, v - 0.006) * _CielEtoiles0.w * smoothstep(0.02, 0.35, d.y);
                }
                c += Lueur(d);
                float3 a = _CielLune.xyz; float cs = dot(d, a);
                // Le voile haut : une vraie photo de cirrus, à 9 km, qui glisse
                if (_CielVoile.w > 0.003 && d.y > 0)
                {
                    float2 p0 = (Traversee(d, 9000) - _CielHaut.xy), plis = (SAMPLE_TEXTURE2D_LOD(_CarteNuages, sampler_LinearRepeat_Nuages, p0 / 48000, 2).ra - 0.5) * 0.35, p = p0 / 26000 + plis, p2 = float2(p0.x * 0.6 - p0.y * 0.8, p0.x * 0.8 + p0.y * 0.6) / 41000 - plis.yx; if (_CielHaut.z < 0.99) { float2 w = normalize(_CielHaut.xy + 1e-3); p = float2(dot(p, w) * _CielHaut.z, dot(p, float2(-w.y, w.x))); p2 = float2(dot(p2, w) * _CielHaut.z, dot(p2, float2(-w.y, w.x))); } float flou = 2.2 + 3 * saturate(0.16 - d.y) / 0.16;
                    float3 f = SAMPLE_TEXTURE2D_LOD(_VoileHaut, sampler_LinearMirror_Voile, p + 0.21, flou).rgb, f2 = SAMPLE_TEXTURE2D_LOD(_VoileHaut, sampler_LinearMirror_Voile, p2 + 0.63, flou + 1).rgb;
                    float k = saturate(1.05 - 1.7 * saturate((f.b - f.r) / max(f.b, 0.02))); k *= smoothstep(0.1, 0.9, saturate(1.05 - 1.7 * saturate((f2.b - f2.r) / max(f2.b, 0.02)))); k = pow(k, lerp(2, 0.8, _CielVoile.w)) * saturate(_CielVoile.w * 1.5) * smoothstep(0.02, 0.22, d.y); // la photo donne la finesse, le temps donne la quantité
                    c = lerp(c, _CielMoyen.rgb * 0.9 + _CielSoleilNuages.rgb * (0.30 + 0.35 * pow(saturate(cs), 6)), k * 0.75);
                }
                // Le halo de 22° : il annonce la pluie
                if (_CielHaut.w > 0) { float g = (degrees(acos(clamp(cs, -1, 1))) - 21.6) / 1.9; c += _CielSoleilNuages.rgb * (_CielHaut.w * 0.16 * (g < 0 ? exp(-g * g * 5) : exp(-g * 1.4))) * lerp(float3(1.2, 0.95, 0.8), 1, saturate(g + 0.5)); }
                // Les nuages : la forme a deux secondes, la lumière est de cette image
                float4 n = LireNuages(d);
                if (n.a < 0.999)
                {
                    float phase = 0.62 + 0.85 * pow(saturate(cs), 5) + 1.9 * pow(saturate(cs), 60), loin = JusquA(max(d.y, 0), _CielNuages.x);
                    float3 k = _CielSoleilNuages.rgb * n.r * phase + _CielMoyen.rgb * n.g * _CielMoyen.w + ORANGE * (_CielVoile.z * 0.55 * n.b);
                    // L'éclair allume le nuage de l'intérieur, dans sa zone seulement
                    if (_CielEclair.z > 0) { float2 q = Traversee(d, _CielNuages.x + 1500) - _CielEclair.xy; k += float3(0.72, 0.80, 1.0) * (_CielEclair.z * exp(-dot(q, q) / (_CielEclair.w * _CielEclair.w)) * (1 - n.a) * (0.5 + n.b)); }
                    float air = exp(-loin / 42000); c = lerp(c, h, (1 - n.a) * (1 - air)) * 1; c = c * lerp(1, n.a, air) + k * air;
                }
                // Les rideaux de pluie sous un nuage lointain
                if (_CielPluie.w > 0 && d.y > 0)
                {
                    float2 v = normalize(d.xz), t = _CielPluie.xy; float x = (t.x * v.y - t.y * v.x) / _CielPluie.z, y = degrees(asin(d.y)); 
                    if (dot(v, t) > 0 && abs(x) < 1) { float s = InterleavedGradientNoise(float2(0, 0), 0) * 0 + 0.72 + 0.28 * sin(x * 34 + y * 1.1) * sin(x * 13 + 2 - y * 0.5); c = lerp(c, h * 0.62, _CielPluie.w * s * smoothstep(1, 0.35, abs(x)) * smoothstep(7.5, 5, y)); }
                }
                // Les rayons entre les nuages, le soir : la part du chemin vers le soleil qui n'est pas cachée
                if (_CielRayons > 0 && cs > 0) { float r = 0; [unroll] for (int j = 1; j <= 8; j++) r += LireNuages(normalize(lerp(d, a, j / 9.0))).a; c += _CielSoleilNuages.rgb * (_CielRayons * pow(cs, 6) * 0.22 * smoothstep(0.1, 0.9, r / 8)); }
                // Arc-en-ciel : 42° autour du point opposé au soleil
                if (_CielLune.w > 0) { float g = degrees(acos(clamp(dot(d, -_CielAstre.xyz), -1, 1))), t = (g - 40.2) / 2.3; if (t > 0 && t < 1) c += _CielLune.w * sin(PI * t) * saturate(float3(smoothstep(0.5, 0.95, t), 1 - abs(t - 0.5) * 3, smoothstep(0.55, 0.05, t))) * 0.35; }
                c = lerp(c, h, voile);
                return half4(max(0, c), 1);
            }
            ENDHLSL
        }
    }
}
