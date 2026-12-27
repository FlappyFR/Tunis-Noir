// Image d'interface qui ignore la transparence de sa texture : l'écran du téléphone, vu en grand.
Shader "Tunis Noir/Image opaque"
{
    Properties
    {
        [PerRendererData] _MainTex ("Image", 2D) = "white" {}
        _Rayon ("Rayon des coins, en pixels", Float) = 74
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" "CanUseSpriteAtlas"="False" }
        Stencil { Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp] ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask] }
        Cull Off Lighting Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Sommet
            #pragma fragment Pixel
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float _Rayon;
            struct Entree { float4 place : POSITION; fixed4 couleur : COLOR; float2 uv : TEXCOORD0; };
            struct Sortie { float4 place : SV_POSITION; fixed4 couleur : COLOR; float2 uv : TEXCOORD0; };
            Sortie Sommet(Entree e) { Sortie s; s.place = UnityObjectToClipPos(e.place); s.couleur = e.couleur; s.uv = e.uv; return s; }
            // Coins arrondis de l'écran, en pixels de l'image
            float Arrondi(float2 uv)
            {
                float2 taille = _MainTex_TexelSize.zw, d = abs(uv - 0.5) * taille - taille * 0.5 + _Rayon;
                float loin = length(max(d, 0)) - _Rayon;
                return saturate(0.5 - loin / max(fwidth(loin), 0.0001));
            }
            fixed4 Pixel(Sortie s) : SV_Target { return fixed4(tex2D(_MainTex, s.uv).rgb * s.couleur.rgb, s.couleur.a * Arrondi(s.uv)); }
            ENDHLSL
        }
    }
}
