// La vapeur du souffle : un flocon doux, éclairé par le ciel, le soleil et les lampes. À contre-jour, elle s'allume.
Shader "Hidden/TunisNoir/Vapeur"
{
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+20" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            struct A { float4 p : POSITION; float4 c : COLOR; float2 uv : TEXCOORD0; };
            struct V { float4 p : SV_POSITION; float4 c : COLOR; float2 uv : TEXCOORD0; float3 w : TEXCOORD1; };
            V vert(A i) { V o; o.w = TransformObjectToWorld(i.p.xyz); o.p = TransformWorldToHClip(o.w); o.c = i.c; o.uv = i.uv; return o; }
            float H(float2 p) { float3 q = frac(p.xyx * 0.1031); q += dot(q, q.yzx + 33.33); return frac((q.x + q.y) * q.z); }
            float N(float2 p) { float2 c = floor(p), f = frac(p); f = f * f * (3 - 2 * f); return lerp(lerp(H(c), H(c + float2(1, 0)), f.x), lerp(H(c + float2(0, 1)), H(c + 1), f.x), f.y); }
            half4 frag(V i) : SV_Target
            {
                float r = length(i.uv - 0.5) * 2, n = N(i.uv * 3.5 + i.w.xz) * 0.65 + N(i.uv * 8 + i.w.xy * 2) * 0.35;
                float a = smoothstep(1, 0.1, r + (n - 0.5) * 0.7) * i.c.a;
                float2 uv = i.p.xy / _ScaledScreenParams.xy;
                a *= saturate((LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams) - i.p.w) / 0.08);
                clip(a - 0.002);
                Light s = GetMainLight();
                float3 v = normalize(_WorldSpaceCameraPos - i.w);
                float3 c = SampleSH(half3(0, 1, 0)) * 0.9 + s.color * (0.28 + 0.9 * pow(saturate(dot(-v, s.direction)), 5));
                #if defined(_ADDITIONAL_LIGHTS) || defined(_CLUSTER_LIGHT_LOOP)
                InputData inputData = (InputData)0; inputData.positionWS = i.w; inputData.normalizedScreenSpaceUV = uv;
                uint nombre = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(nombre)
                    Light l = GetAdditionalLight(lightIndex, i.w); c += l.color * (l.distanceAttenuation * 0.55);
                LIGHT_LOOP_END
                #endif
                return half4(min(c, 2.5), a);
            }
            ENDHLSL
        }
    }
}
