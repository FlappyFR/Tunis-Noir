// La lune (docs/CIEL.md, partie 3) : vraie photo de la NASA, vraie phase, son côté éclairé regarde toujours le soleil. Jamais dans une sonde de reflet.
Shader "Hidden/TunisNoir/Lune"
{
    Properties { _LuneImage ("Lune (NASA)", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-450" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One OneMinusSrcAlpha Cull Off ZWrite Off ZTest LEqual
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Astre.hlsl"
            TEXTURE2D(_LuneImage); float4 _AstreEclaire; // vers le soleil, dans le repère du disque ; éclat
            half4 frag(V i) : SV_Target
            {
                float3 d = normalize(i.d); if (d.y < -0.004) discard; float r2 = dot(i.q, i.q), r = sqrt(r2), bord = max(fwidth(r), 0.02), la = 1 - smoothstep(1 - bord, 1 + bord, r), p = LireNuages(d).a * (1 - VoileBas(d) * _CielVoile.y); float3 c = 0;
                if (r2 < 1)
                {
                    float3 m = float3(i.q, sqrt(1 - r2)); float2 uv = float2(0.5 + atan2(m.x, m.z) / TWO_PI, 0.5 + asin(clamp(m.y, -1, 1)) / PI);
                    // Le côté éclairé regarde le soleil ; l'autre reste à peine visible, éclairé par la Terre
                    float l = saturate(dot(float3(m.xy, -m.z), _AstreEclaire.xyz) * 1.4); c = SAMPLE_TEXTURE2D_LOD(_LuneImage, sampler_LinearRepeatU_ClampV_Ciel, uv, 0).rgb * (l + 0.006 * _AstreForme.w) * _AstreEclaire.w * _AstreCouleur.rgb;
                }
                float halo = exp(-r * 0.45) * 0.05 * _AstreCouleur.w * smoothstep(_AstreForme.z, _AstreForme.z * 0.5, r);
                return half4((c * la + float3(0.75, 0.85, 1) * halo * _AstreCouleur.rgb) * p, la * p * _AstreForme.w);
            }
            ENDHLSL
        }
    }
}
