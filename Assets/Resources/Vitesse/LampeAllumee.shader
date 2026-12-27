// Allume une partie d'une vitre de feu, par-dessus le modèle : chaque lampe est une boîte dans le repère de la voiture.
Shader "Hidden/TunisNoir/LampeAllumee"
{
    Properties { _Verre ("Vitre", 2D) = "gray" {} }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+20" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One One ZWrite Off Cull Back Offset -1, -1
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_Verre); SAMPLER(sampler_Verre);
            float4x4 _VersVoiture;
            float4 _Centre[12], _Demi[12], _Teinte[12];
            float _Nombre;
            struct A { float4 p : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 p : SV_POSITION; float2 uv : TEXCOORD0; float3 v : TEXCOORD1; };
            V vert(A i) { V o; o.p = TransformObjectToHClip(i.p.xyz); o.uv = i.uv; o.v = mul(_VersVoiture, float4(i.p.xyz, 1)).xyz; return o; }
            half4 frag(V i) : SV_Target
            {
                float3 total = 0;
                for (int k = 0; k < (int)_Nombre; k++)
                {
                    float3 q = (i.v - _Centre[k].xyz) / _Demi[k].xyz;
                    float3 a = abs(q);
                    // L'ampoule est au milieu : la vitre est plus claire autour d'elle
                    float dedans = smoothstep(1.0, 0.8, pow(dot(pow(a.xy, 4), 1), 0.25)) * step(a.z, 1.0); // coins arrondis
                    total += _Teinte[k].rgb * dedans * lerp(0.38, 1.0, exp(-dot(q.xy, q.xy) * 2.4));
                }
                // Les stries de la vitre restent visibles
                float verre = dot(SAMPLE_TEXTURE2D(_Verre, sampler_Verre, i.uv).rgb, 0.3333);
                return half4(total * lerp(0.6, 1.25, saturate(verre * 1.6)), 0);
            }
            ENDHLSL
        }
    }
}
