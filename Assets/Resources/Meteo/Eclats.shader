// La goutte qui touche : une petite couronne là où le ciel voit une surface, toit compris (docs/METEO.md, partie 10).
Shader "Hidden/TunisNoir/Eclats"
{
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+15" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Abri.hlsl"
            #include "Lampes.hlsl"
            float4 _Volume, _Forme, _Teinte;
            float4x4 _Voitures[4]; int _NombreDeVoitures;
            struct A { float3 p : POSITION; float3 c : TEXCOORD0; };
            struct V { float4 p : SV_POSITION; float3 uv : TEXCOORD0; float4 c : TEXCOORD1; float brume : TEXCOORD2; };
            float2 Hasard(float2 p) { float3 q = frac(p.xyx * float3(0.1031, 0.1030, 0.0973)); q += dot(q, q.yzx + 33.33); return frac((q.xx + q.yz) * q.zy); }
            V vert(A i)
            {
                V o = (V)0; o.p = float4(2, 2, 2, 1);
                if (i.c.z > _Volume.w) return o;
                float vie = 0.16 + 0.10 * i.p.y, t = _Time.y / vie + i.p.x * 7, tour = floor(t), age = t - tour;
                // Une nouvelle place à chaque goutte, fixe au sol tant qu'elle vit
                float2 cam = _WorldSpaceCameraPos.xz, h = Hasard(i.p.xz * 917 + fmod(tour, 517) * float2(1.7, 3.1)) * _Volume.xz;
                float2 xz = cam + (frac((h - cam) / _Volume.xz) - 0.5) * _Volume.xz;
                float y = Sommet(xz);
                float3 w = float3(xz.x, y, xz.y);
                if (y < -9000 || abs(y - _WorldSpaceCameraPos.y) > 9) return o;
                for (int k = 0; k < _NombreDeVoitures; k++) { float3 b = mul(_Voitures[k], float4(w, 1)).xyz; if (abs(b.x) < 1.05 && abs(b.z) < 1.05) return o; }
                float3 vers = _WorldSpaceCameraPos - w; float d = length(vers);
                float3 cote = normalize(cross(float3(0, 1, 0), vers));
                float taille = (0.5 + 0.8 * i.p.z) * lerp(0.35, 1, age);
                w += cote * i.c.x * _Forme.x * taille + float3(0, 1, 0) * (i.c.y * _Forme.y * taille + 0.004);
                o.p = TransformWorldToHClip(w);
                o.uv = float3(i.c.x, i.c.y, age);
                o.c = float4(_Teinte.rgb * 1.15 + Lampes(w), _Teinte.a * (1 - age) * (1 - smoothstep(6, 11.5, d)));
                o.brume = ComputeFogFactor(o.p.z);
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                // Des gouttelettes qui s'écartent, dans une couronne basse
                float x = i.uv.x, y = i.uv.y, arc = 1 - x * x, haut = lerp(0.2, 0.75, i.uv.z);
                float c = smoothstep(0.22, 0.0, abs(y - arc * haut)) * (0.45 + 0.55 * step(0.35, frac(x * 3.5 + i.uv.z))) * smoothstep(1.0, 0.8, abs(x));
                return half4(MixFog(i.c.rgb, i.brume), saturate(c + 0.6 * smoothstep(0.35, 0.0, length(float2(x * 0.7, y * 2)))) * i.c.a);
            }
            ENDHLSL
        }
    }
}
