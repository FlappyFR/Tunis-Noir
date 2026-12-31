// Ce que l'œil voit autour d'une lampe allumée. Ne descend jamais sous quelques pixels : un feu stop se voit à 150 m, même de jour.
Shader "Hidden/TunisNoir/HaloFeu"
{
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+40" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One OneMinusSrcAlpha ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float2 _Portee;     // fondu : début, fin
            float _Minimum;     // rayon le plus petit, en pixels pour 1080 lignes
            // Traînées (LumieresNuit) : la vue de cette image et celle d'avant, la part du mouvement étirée ; longueur maximale, part des feux rouges
            float4x4 _HaloVue, _HaloVueAvant; float _HaloEtire; float4 _HaloBornes;
            struct A { float4 p : POSITION; float4 coin : TEXCOORD0; float4 sens : TEXCOORD1; float4 teinte : TEXCOORD2; float4 elan : TEXCOORD3; }; // coin.xy, rayon ; sens.xyz, faisceau
            struct V { float4 p : SV_POSITION; float4 uv : TEXCOORD0; float4 c : TEXCOORD1; };
            V vert(A i)
            {
                V o;
                float3 c = i.p.xyz, v = GetCameraPositionWS() - c;
                float d = max(0.01, length(v)); v /= d;
                float face = dot(i.sens.xyz, v);
                // Un phare éblouit surtout dans son axe ; un feu rouge se voit de tous les côtés arrière
                face = i.sens.w < 0 ? 1 : lerp(smoothstep(0.02, 0.35, face), 0.12 * smoothstep(0.02, 0.3, face) + 0.88 * pow(saturate(face), 24), i.sens.w);
                float4 clip = TransformWorldToHClip(c + v * min(0.22, d * 0.2)); // devant sa propre vitre
                float px = i.coin.z * abs(UNITY_MATRIX_P._m11) * _ScreenParams.y * 0.5 / d;
                float mini = _Minimum * _ScreenParams.y / 1080.0, taille = max(px, mini);
                float reste = lerp(0.7, 1.0, saturate(px / taille)) * (i.sens.w < 0 ? 1 : 1 - smoothstep(_Portee.x, _Portee.y, d)); /* une lampe de la rue se voit de très loin */
                // Étiré dans le sens de son mouvement à l'écran, comme le flou étale une lampe opaque
                float2 dir = float2(1, 0); float demi = 0;
                if (_HaloEtire > 0)
                {
                    float4 ici = mul(_HaloVue, float4(c, 1)), avant = mul(_HaloVueAvant, float4(c - i.elan.xyz, 1));
                    float2 m = ici.w > 0.05 && avant.w > 0.05 ? (ici.xy / ici.w - avant.xy / avant.w) * 0.5 * _ScreenParams.xy : 0;
                    float l = length(m);
                    if (l > 0.01) { dir = m / l; demi = 0.5 * min(l * _HaloEtire * (i.sens.w > 0.5 || i.sens.w < 0 ? 1 : _HaloBornes.y), _HaloBornes.x * _ScreenParams.y / 1080.0); }
                }
                float2 coin = float2(i.coin.x * (taille + demi), i.coin.y * taille);
                reste *= lerp(1, taille / (taille + demi), 0.45); /* la même lumière, étalée */
                clip.xy += (dir * coin.x + float2(-dir.y, dir.x) * coin.y) * 2 / _ScreenParams.xy * clip.w * float2(1, _ProjectionParams.x < 0 ? -1 : 1);
                o.p = face * reste > 0.002 ? clip : float4(0, 0, -10, 1);
                o.uv = float4(coin / taille, lerp(2.5, 30, saturate(px / taille)), demi / taille); /* au loin : un point plein */
                // De loin, la lampe est plus petite qu'un pixel : son point cache la tôle claire derrière elle, sinon du rouge ajouté à du blanc reste blanc
                o.c = float4(i.teinte.rgb * face * reste, saturate(1.3 - px / mini) * saturate(face * 1.5) * saturate(max(i.teinte.r, i.teinte.g)));
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                float2 q = float2(i.uv.x - clamp(i.uv.x, -i.uv.w, i.uv.w), i.uv.y); float r = length(q), bord = saturate(1 - r);
                float coeur = exp(-r * r * i.uv.z);
                return half4(i.c.rgb * (coeur + 0.13 * bord * bord * bord), i.c.a * coeur * bord);
            }
            ENDHLSL
        }
    }
}
