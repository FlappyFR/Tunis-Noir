// Une lampe trop loin pour avoir une vraie lumière éclaircit le sol sous elle : la formule d'URP, multipliée par ce qui est déjà à l'écran.
Shader "Hidden/TunisNoir/TacheDeLampe"
{
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-60" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend DstColor One ZWrite Off Cull Off Offset -2, -2
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct A { float4 p : POSITION; float4 coin : TEXCOORD0; float4 forme : TEXCOORD1; float4 teinte : TEXCOORD2; }; // forme : hauteur, portée, cosinus du bord, cosinus du plein
            struct V { float4 p : SV_POSITION; float2 q : TEXCOORD0; float4 forme : TEXCOORD1; float3 c : TEXCOORD2; float d : TEXCOORD3; };
            float4 _BrumeDensite; // x : densité du brouillard
            V vert(A i)
            {
                V o; float3 w = i.p.xyz; o.p = TransformWorldToHClip(w); o.q = i.coin.xy; o.forme = i.forme; o.c = i.teinte.rgb; o.d = length(w - GetCameraPositionWS()); return o;
            }
            half4 frag(V i) : SV_Target
            {
                float h = i.forme.x, d2 = h * h + dot(i.q, i.q), c = h / sqrt(d2);
                float f = d2 / (i.forme.y * i.forme.y), fen = saturate(1 - f * f), bord = saturate((c - i.forme.z) / max(1e-3, i.forme.w - i.forme.z));
                float b = _BrumeDensite.x * i.d;
                return half4(i.c * (c / d2 * fen * fen * bord * bord * exp(-b * b)), 0);
            }
            ENDHLSL
        }
    }
}
