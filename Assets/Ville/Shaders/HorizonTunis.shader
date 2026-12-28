// Les montagnes et les côtes lointaines (docs/TERRAIN.md, partie 5) : à leur vraie place et à leur vraie taille, effacées par l'air qui nous en sépare
Shader "TunisNoir/HorizonTunis"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+400" }
        HLSLINCLUDE
        #pragma target 4.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Loin.hlsl"
        struct E { float3 p : POSITION; float3 n : NORMAL; float4 c : COLOR; };
        struct P { float4 p : SV_POSITION; float3 w : TEXCOORD0; float3 n : TEXCOORD1; float4 c : TEXCOORD2; };
        P Sommets(E i) { P o; o.w = TransformObjectToWorld(i.p); o.p = TransformWorldToHClip(Rapprocher(o.w)); o.n = i.n; o.c = i.c; return o; }
        ENDHLSL
        Pass
        {
            Name "ForwardLit" Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Sommets
            #pragma fragment Montagne
            half4 Montagne(P i) : SV_Target
            {
                float3 n = normalize(i.n); float d = distance(i.w, _WorldSpaceCameraPos), taches = NuagesLoin(i.w.xz * 0.011), fin = NuagesLoin(i.w.xz * 0.07);
                float3 pin = lerp(float3(0.045, 0.065, 0.032), float3(0.085, 0.10, 0.05), fin), roche = lerp(float3(0.27, 0.24, 0.20), float3(0.36, 0.33, 0.28), fin), champ = lerp(float3(0.16, 0.16, 0.08), float3(0.26, 0.22, 0.13), taches), maison = lerp(float3(0.24, 0.23, 0.21), float3(0.42, 0.40, 0.37), step(0.5, H1L(floor(i.w.xz / 18))));
                float3 c = lerp(champ, pin, i.c.r * smoothstep(0.25, 0.5, taches + 0.15)); c = lerp(c, roche, saturate(i.c.b * 1.2 - 0.1) * smoothstep(0.35, 0.65, fin + 0.1)); c = lerp(c, maison, i.c.g * smoothstep(0.35, 0.6, fin));
                Light l = GetMainLight(); float3 r = c * (l.color * saturate(dot(n, l.direction)) + SampleSH(n));
                // La nuit : une ligne de villes au pied de la montagne, et quelques feux au sommet
                float2 k = floor(i.w.xz / 42); float g = H1L(k), ville = max(i.c.g, smoothstep(0.35, 0.7, NuagesLoin(i.w.xz * 0.0012 + 3)) * smoothstep(90, 40, i.w.y) * 0.5); float feu = step(g, ville * 0.16) * smoothstep(0.5, 0.15, length(frac(i.w.xz / 42) - 0.5)); if (distance(i.w.xz, _HorizonSommet.xy) < 160) feu = max(feu, step(0.9, H1L(floor(i.w.xz / 25))));
                r += lerp(float3(1, 0.62, 0.28), float3(0.9, 0.95, 1), step(0.8, frac(g * 57))) * feu * _VilleTemps.y * 1.6 * smoothstep(300, 1500, d);
                return half4(lerp(_HorizonAir.rgb, r, Air(d)), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags { "LightMode"="DepthOnly" } ColorMask R
            HLSLPROGRAM
            #pragma vertex Sommets
            #pragma fragment F
            half F(P i) : SV_Target { return i.p.z; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals" Tags { "LightMode"="DepthNormals" }
            HLSLPROGRAM
            #pragma vertex Sommets
            #pragma fragment F
            half4 F(P i) : SV_Target { return half4(normalize(i.n), 0); }
            ENDHLSL
        }
    }
}
