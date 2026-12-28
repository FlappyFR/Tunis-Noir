// L'ombre des nuages qui glisse sur la rue (docs/METEO.md). À part du ciel : Unity dessine toutes les passes d'une matière de ciel.
Shader "Hidden/TunisNoir/OmbreDesNuages"
{
    Properties { _Epars ("Nuages épars", 2D) = "black" {} }
    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "Nuage.hlsl"
    TEXTURE2D(_Epars);
    SAMPLER(sampler_LinearRepeatU_ClampV);
    float _Seuil;
    ENDHLSL
    SubShader
    {
        Cull Off ZWrite Off
        Pass
        {
            Name "Ombre"
            ZTest Always
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float _Force;
            struct V { float4 p : SV_POSITION; float2 uv : TEXCOORD0; };
            V vert(uint id : SV_VertexID) { V o; o.uv = float2((id << 1) & 2, id & 2); o.p = float4(o.uv * 2 - 1, 0.5, 1); return o; }
            half4 frag(V i) : SV_Target
            {
                float s = 0;
                [unroll] for (int k = 0; k < 9; k++) s += Nuage(SAMPLE_TEXTURE2D_LOD(_Epars, sampler_LinearRepeatU_ClampV, float2(0.02 + i.uv.x * 0.3, 0.35 + i.uv.y * 0.6) + float2(k % 3 - 1, k / 3 - 1) * 0.004, 0).rgb, _Seuil);
                float v = 1 - _Force * s / 9;
                return half4(v, v, v, v);
            }
            ENDHLSL
        }
    }
}
