#ifndef TUNISNOIR_ASTRE
#define TUNISNOIR_ASTRE
// Un astre à sa vraie taille : un carré tourné vers lui, au fond du ciel (docs/CIEL.md, partie 3).
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "CielCommun.hlsl"
float4 _AstreSens, _AstreCouleur, _AstreForme; // vers lui ; couleur ; rayon (rad), aplati, taille du carré, crépuscule
struct A { float3 p : POSITION; }; struct V { float4 p : SV_POSITION; float2 q : TEXCOORD0; float3 d : TEXCOORD1; };
V vert(A i)
{
    V o; float3 z = _AstreSens.xyz, x = normalize(cross(float3(0, 1, 0), z)), y = cross(z, x); float k = _AstreForme.x * _AstreForme.z;
    o.q = i.p.xy * _AstreForme.z; o.d = z + (x * i.p.x + y * i.p.y * _AstreForme.y) * k; o.p = mul(UNITY_MATRIX_VP, float4(_WorldSpaceCameraPos + o.d * 100, 1));
    #if UNITY_REVERSED_Z
    o.p.z = 1e-7 * o.p.w;
    #else
    o.p.z = o.p.w * 0.999999;
    #endif
    return o;
}
#endif
