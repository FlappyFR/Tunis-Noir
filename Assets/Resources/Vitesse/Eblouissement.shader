// Le voile du soleil dans l'œil : plus clair autour du soleil, presque rien ailleurs. Sous l'horizon il s'affaiblit : la route reste lisible.
Shader "Hidden/TunisNoir/Eblouissement"
{
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+60" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One One ZWrite Off ZTest Always Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 _EbloSoleil;   // vers le soleil ; w : force
            float4 _EbloCouleur;
            struct V { float4 p : SV_POSITION; float3 vers : TEXCOORD0; };
            V vert(float4 p : POSITION)
            {
                V o;
                o.p = _EbloSoleil.w > 0 ? float4(p.xy, UNITY_NEAR_CLIP_VALUE, 1) : float4(0, 0, -10, 1);
                float2 n = float2(p.x, p.y * (_ProjectionParams.x < 0 ? -1 : 1));
                o.vers = mul((float3x3)UNITY_MATRIX_I_V, float3(n.x / unity_CameraProjection._m00, n.y / unity_CameraProjection._m11, -1));
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                float3 v = normalize(i.vers);
                float a = degrees(acos(clamp(dot(v, _EbloSoleil.xyz), -1, 1)));
                float voile = 0.62 * exp(-a / 2.6) + 0.26 * exp(-a / 8) + 0.09 * exp(-a / 28);
                voile *= lerp(1, 0.3, smoothstep(-0.12, 0.3, -v.y));
                // Un léger bruit : sinon le dégradé se voit en bandes
                float grain = frac(sin(dot(i.p.xy, float2(12.9898, 78.233))) * 43758.5453) - 0.5;
                return half4(max(0, _EbloCouleur.rgb * voile * _EbloSoleil.w + grain / 255.0), 0);
            }
            ENDHLSL
        }
    }
}
