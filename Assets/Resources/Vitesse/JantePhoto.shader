// Photographie une jante de face, une seule fois : sa couleur et son relief (voir RoueFloue).
Shader "Hidden/Tunis Noir/Photo de jante"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            ZTest LEqual ZWrite On Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_Image); SAMPLER(sampler_Image);
            float4 _Teinte; float4x4 _VersDisque, _VersPhoto; float _Profondeur;
            struct A { float4 p : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; };
            struct V { float4 p : SV_POSITION; float3 n : TEXCOORD0; float2 uv : TEXCOORD1; float fond : TEXCOORD2; };
            struct S { float4 couleur : SV_Target0; float4 relief : SV_Target1; };
            V vert(A i)
            {
                V o;
                float3 d = mul(_VersDisque, mul(UNITY_MATRIX_M, float4(i.p.xyz, 1))).xyz; // x, y dans le plan de la roue, z vers l'extérieur
                o.p = mul(_VersPhoto, float4(d, 1));
                o.n = mul((float3x3)_VersDisque, mul((float3x3)UNITY_MATRIX_M, i.n));
                o.uv = i.uv;
                o.fond = saturate(-d.z / _Profondeur);
                return o;
            }
            S frag(V i)
            {
                S s;
                float3 n = normalize(i.n);
                if (n.z < 0) n = -n;
                float4 c = SAMPLE_TEXTURE2D(_Image, sampler_Image, i.uv) * _Teinte;
                s.couleur = float4(c.rgb * lerp(1, 0.6, i.fond), 1); // le fond de la jante est dans l'ombre
                s.relief = float4(n.xy * 0.5 + 0.5, 0, 1);
                return s;
            }
            ENDHLSL
        }
    }
}
