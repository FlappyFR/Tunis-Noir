// L'air qui tremble : quelques pixels de décalage, jamais devant ce qui est proche. Voir AirChaud.
Shader "Hidden/TunisNoir/AirChaud"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZTest Always ZWrite Off Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            float4 _AirRoute;      // pixels, début, fin, hauteur du sol
            float4 _AirNappe[2];   // capot, échappement : place à l'écran (0 à 1), distance, pixels
            float4 _AirTaille[2];  // demi-largeur, demi-hauteur à l'écran
            float _AirTemps;

            float Hash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float Bruit(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), f.x), f.y) * 2 - 1;
            }
            // Entre -1 et 1 : des vagues qui montent lentement
            float2 Onde(float2 px, float taille)
            {
                float2 p = px / taille;
                float a = Bruit(float2(p.x * 0.45, p.y - _AirTemps * 1.5)), b = Bruit(float2(p.x * 0.9 + 17, p.y * 2.1 - _AirTemps * 2.3));
                return float2(0.45 * b, a * 0.7 + b * 0.3);
            }
            float Loin(float2 uv) { return LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams); }

            float4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 uv = i.texcoord, px = uv * _ScreenParams.xy * (1080.0 / _ScreenParams.y);
                float profondeur = SampleSceneDepth(uv), z = LinearEyeDepth(profondeur, _ZBufferParams);
                float2 decale = 0; float proche = 0;
                if (_AirRoute.x > 0 && z > _AirRoute.y * 0.6 && z < _AirRoute.z * 1.2)
                {
                    float3 w = ComputeWorldSpacePosition(uv, profondeur, UNITY_MATRIX_I_VP);
                    float d = distance(w, GetCameraPositionWS()), h = abs(w.y - _AirRoute.w);
                    float force = smoothstep(_AirRoute.y, _AirRoute.y + 15, d) * (1 - smoothstep(_AirRoute.z - 25, _AirRoute.z, d)) * (1 - smoothstep(0.5, 1.6, h - d * 0.01));
                    decale = Onde(px, 11) * _AirRoute.x * force; proche = _AirRoute.y * 0.75;
                }
                for (int k = 0; k < 2; k++)
                {
                    if (_AirNappe[k].w <= 0 || z < _AirNappe[k].z) continue;
                    float2 q = (uv - _AirNappe[k].xy) / _AirTaille[k].xy;
                    float force = saturate(1 - dot(q, q));
                    if (force <= 0) continue;
                    decale += Onde(px, 16) * _AirNappe[k].w * force; proche = max(proche, _AirNappe[k].z);
                }
                if (all(decale == 0)) return SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, uv);
                float2 autre = saturate(uv + decale / _ScreenParams.xy * (_ScreenParams.y / 1080.0));
                // Ce qui est devant ne déborde pas dans l'air qui tremble derrière
                if (Loin(autre) < proche) return SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, uv);
                return SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, autre);
            }
            ENDHLSL
        }
    }
}
