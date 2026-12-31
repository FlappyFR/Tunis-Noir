// Le disque du soleil (docs/CIEL.md, partie 3) : vraie taille, 0,53°. À part du ciel, jamais dans une sonde de reflet.
Shader "Hidden/TunisNoir/Astre"
{
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-450" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One One Cull Off ZWrite Off ZTest LEqual
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Astre.hlsl"
            half4 frag(V i) : SV_Target
            {
                float3 d = normalize(i.d); float r = length(i.q), bord = max(fwidth(r), 0.02), disque = 1 - smoothstep(1 - bord, 1 + bord, r); if (d.y < -0.004) discard;
                float ombre = lerp(0.62, 1, sqrt(saturate(1 - r * r))); // plus sombre sur les bords
                float4 n = LireNuages(d); float brume = VoileBas(d) * _CielVoile.y;
                float large = 3 + 1.6 * _AstreForme.w, halo = 0.16 * sqrt(_AstreForme.w) / (1 + r * r / (large * large)); halo *= smoothstep(_AstreForme.z, _AstreForme.z * 0.15, r); // petit et net par temps clair, large et blanc sous la canicule
                float3 c = _AstreCouleur.rgb * (disque * ombre * _AstreCouleur.w * (1 - brume) * saturate(1 - _AstreSens.w * 2) + halo * (1 - brume)) * pow(max(0, n.a), 1.5);
                return half4(c + _AstreSens.w * disque * float3(0.60, 0.66, 0.72), 0); // derrière le sable : pâle, un peu bleu, on le regarde en face
            }
            ENDHLSL
        }
    }
}
