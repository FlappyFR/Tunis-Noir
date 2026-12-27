// Texte 3D des panneaux : comme le texte d'Unity, mais caché par ce qui passe devant.
Shader "Tunis Noir/Texte de panneau"
{
    Properties { _MainTex ("Lettres", 2D) = "white" {} _Color ("Couleur", Color) = (1,1,1,1) }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" }
        Pass
        {
            ZTest LEqual ZWrite Off Cull Back Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial) float4 _MainTex_ST; half4 _Color; CBUFFER_END
            struct A { float4 p : POSITION; float2 uv : TEXCOORD0; half4 c : COLOR; };
            struct V { float4 p : SV_POSITION; float2 uv : TEXCOORD0; half4 c : COLOR; };
            V vert(A i) { V o; o.p = TransformObjectToHClip(i.p.xyz); o.uv = i.uv; o.c = i.c * _Color; return o; }
            half4 frag(V i) : SV_Target { return half4(i.c.rgb, i.c.a * SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).a); }
            ENDHLSL
        }
    }
}
