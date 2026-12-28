// Le nuage qui coiffe le Boukornine six heures avant la pluie (docs/TERRAIN.md, partie 6.12)
Shader "TunisNoir/NuageSommet"
{
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-70" }
        Pass
        {
            Name "Nuage" Tags { "LightMode"="UniversalForward" } ZWrite Off Cull Off Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex V
            #pragma fragment F
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Loin.hlsl"
            struct P { float4 p : SV_POSITION; float2 uv : TEXCOORD0; float d : TEXCOORD1; };
            // Un seul panneau, face à la caméra, posé sur le vrai sommet : 2 600 m de large, 700 m de haut
            P V(float3 p : POSITION) { P o; float3 c = float3(_HorizonSommet.x, _HorizonSommet.z + 60, _HorizonSommet.y), v = _WorldSpaceCameraPos - c; float3 x = normalize(cross(float3(0, 1, 0), v)); o.uv = p.xy; float3 w = c + x * p.x * 1300 + float3(0, p.y * 350, 0) + normalize(v) * 500; o.d = distance(w, _WorldSpaceCameraPos); o.p = TransformWorldToHClip(Rapprocher(w)); return o; }
            half4 F(P i) : SV_Target
            {
                float2 q = i.uv; float n = NuagesLoin(q * float2(3.1, 1.6) + float2(_Time.y * 0.012, 0)) * 0.65 + NuagesLoin(q * float2(9, 5) - float2(_Time.y * 0.02, 0)) * 0.35; float bord = 1 - length(q * float2(0.85, q.y < 0 ? 1.25 : 0.95)); float a = smoothstep(0.02, 0.42, bord + (n - 0.5) * 0.85) * _HorizonSommet.w;
                Light l = GetMainLight(); float3 c = (SampleSH(float3(0, 1, 0)) * 0.9 + l.color * lerp(0.35, 0.75, saturate(q.y * 0.5 + 0.5 + (n - 0.5)))) * 0.8; return half4(lerp(_HorizonAir.rgb, c, Air(i.d)), a * 0.95);
            }
            ENDHLSL
        }
    }
}
