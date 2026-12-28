// Pluie, grêle, neige, sable : des petits carrés placés par la carte graphique autour de la caméra (docs/METEO.md, partie 10).
Shader "Hidden/TunisNoir/Precipitations"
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
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Abri.hlsl"
            #include "Lampes.hlsl"
            float4 _Decalage, _Volume, _Vitesse, _Forme, _Teinte; // volume.w : part montrée ; forme : demi-largeur, durée de la traînée, rond, balancement
            float4x4 _Voitures[4]; int _NombreDeVoitures;
            struct A { float3 p : POSITION; float3 c : TEXCOORD0; };
            struct V { float4 p : SV_POSITION; float2 uv : TEXCOORD0; float4 c : TEXCOORD1; float brume : TEXCOORD2; };
            V vert(A i)
            {
                V o = (V)0; o.p = float4(2, 2, 2, 1);
                if (i.c.z > _Volume.w) return o;
                float3 L = _Volume.xyz, cam = _WorldSpaceCameraPos;
                float3 q = i.p * L + _Decalage.xyz;
                if (_Forme.w > 0) q += _Forme.w * float3(sin(_Time.y * (0.7 + i.p.x) + i.p.y * 40), 0.3 * sin(_Time.y * (0.9 + i.p.y) + i.p.z * 40), cos(_Time.y * (0.8 + i.p.z) + i.p.x * 40));
                float3 r = frac((q - cam) / L) - 0.5, w = cam + r * L;
                // Sous un toit, rien
                if (w.y < Sommet(w.xz)) return o;
                for (int k = 0; k < _NombreDeVoitures; k++) { float3 b = mul(_Voitures[k], float4(w, 1)).xyz; if (abs(b.x) < 1 && abs(b.z) < 1 && b.y < 1 && b.y > -1.2) return o; }
                float3 vers = cam - w; float d = max(length(vers), 1e-3); vers /= d;
                // Une goutte n'est jamais plus fine qu'un demi-pixel : plus loin, elle pâlit
                float mini = d * 0.5 / (UNITY_MATRIX_P._m11 * _ScreenParams.y * 0.5), large = max(_Forme.x, mini);
                float3 bas = normalize(_Vitesse.xyz + 1e-4), cote, haut;
                float longue = length(_Vitesse.xyz) * _Forme.y;
                if (_Forme.z >= 1) { haut = UNITY_MATRIX_V[1].xyz; cote = UNITY_MATRIX_V[0].xyz; w += (cote * i.c.x + haut * (i.c.y * 2 - 1)) * large; }
                else { cote = normalize(cross(bas, vers)); w += cote * i.c.x * large - bas * (i.c.y - 0.5) * max(longue, large * 2); }
                o.p = TransformWorldToHClip(w);
                o.uv = float2(i.c.x, i.c.y * 2 - 1);
                float bord = 1 - smoothstep(0.75, 1.0, 2 * max(abs(r.x), max(abs(r.y), abs(r.z))));
                o.c = float4(_Teinte.rgb + Lampes(w) * (_Forme.z >= 1 ? 1.2 : 0.8), _Teinte.a * bord * smoothstep(0.25, 0.9, d) * min(1, _Forme.x / large * 1.6));
                o.brume = ComputeFogFactor(o.p.z);
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                float a = _Forme.z >= 1 ? smoothstep(1.0, 0.35, length(i.uv)) : (1 - i.uv.x * i.uv.x) * (1 - i.uv.y * i.uv.y);
                return half4(MixFog(i.c.rgb, i.brume), i.c.a * a);
            }
            ENDHLSL
        }
    }
}
