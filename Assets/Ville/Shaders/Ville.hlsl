#ifndef TUNISNOIR_VILLE
#define TUNISNOIR_VILLE
// Ce que partagent les façades, les vitres et le sol de la ville (docs/BATIMENTS.md, partie 11)
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#if defined(_DBUFFER)
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DBuffer.hlsl"
#endif

TEXTURE2D_ARRAY(_Couleurs); SAMPLER(sampler_Couleurs); // couleur neutre ; alpha : hauteur
TEXTURE2D_ARRAY(_Reliefs); SAMPLER(sampler_Reliefs);   // rugosité, normale y, occlusion, normale x
TEXTURE2D(_Reglages);                                  // 0 : répétitions par mètre, métal, relief, creux ; 1 : clarté moyenne, teinte propre
TEXTURE2D(_Palette);                                   // 0 à 127 les murs, 128 à 255 les menuiseries
TEXTURE2D(_CarteAbri); SAMPLER(sampler_CarteAbri); float4 _CarteAbriInfo;
float _HumiditeSol, _SableSol; float4 _NeigeSol;
#include "Loin.hlsl"
float _TeleMatch; float4 _VilleCoupures[8], _VilleCoupuresSens[8]; int _VilleCoupuresNombre;
float4 _VilleReglages;   // creux dessinés (0 ou 1)

CBUFFER_START(UnityPerMaterial)
float4 _Distances;       // apparaît de x à y, disparaît de z à w
float _Relief;
#if defined(VILLE_MATIERE)
VILLE_MATIERE
#endif
CBUFFER_END

struct Entree { float3 p : POSITION; float4 n : NORMAL; float4 c : COLOR; float2 uv : TEXCOORD0; float4 m : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
struct Passage
{
    float4 p : SV_POSITION; float3 w : TEXCOORD0; float3 n : TEXCOORD1; float2 uv : TEXCOORD2; float4 c : TEXCOORD3;
    nointerpolation uint3 m : TEXCOORD4; nointerpolation uint valeur : TEXCOORD5; float brume : TEXCOORD6; UNITY_VERTEX_INPUT_INSTANCE_ID UNITY_VERTEX_OUTPUT_STEREO
};
Passage Sommets(Entree i)
{
    Passage o = (Passage)0; UNITY_SETUP_INSTANCE_ID(i); UNITY_TRANSFER_INSTANCE_ID(i, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.w = TransformObjectToWorld(i.p); o.p = TransformWorldToHClip(Rapprocher(o.w)); o.n = TransformObjectToWorldNormal(i.n.xyz); o.uv = i.uv; o.c = i.c; o.m = (uint3)round(i.m.xyz * 255); o.valeur = unity_RendererUserValue; o.brume = ComputeFogFactor(TransformWorldToHClip(o.w).z); return o;
}

float H1(float2 p) { float3 q = frac(p.xyx * 0.1031); q += dot(q, q.yzx + 33.33); return frac((q.x + q.y) * q.z); }
float Bruit(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f); return lerp(lerp(H1(i), H1(i + float2(1, 0)), f.x), lerp(H1(i + float2(0, 1)), H1(i + 1), f.x), f.y); }
float Nuages(float2 p) { return Bruit(p) * 0.55 + Bruit(p * 2.7 + 11) * 0.3 + Bruit(p * 6.9 + 37) * 0.15; }
// Chaque version laisse la place à l'autre en fondu de points, au pixel près : les deux motifs se complètent
void Fondre(float3 w, float2 pixel)
{
    #if defined(_FONDU)
    float d = distance(w, _WorldSpaceCameraPos), g = InterleavedGradientNoise(floor(pixel), 0);
    if (_Distances.y > 0) clip((d - _Distances.x) / max(0.01, _Distances.y - _Distances.x) - g);
    if (_Distances.w > 0) clip(g - (d - _Distances.z) / max(0.01, _Distances.w - _Distances.z) - 1e-4);
    #endif
}
float Sommet(float2 xz) { float2 d = abs(xz - _CarteAbriInfo.yz); return max(d.x, d.y) > _CarteAbriInfo.w ? -10000 : SAMPLE_TEXTURE2D_LOD(_CarteAbri, sampler_CarteAbri, xz * _CarteAbriInfo.x, 0).r; }

// Le relief sans tangentes : on les retrouve par les variations à l'écran
float3 Tordre(float3 n, float3 w, float2 uv, float2 t)
{
    float3 a = ddx(w), b = ddy(w); float2 c = ddx(uv), d = ddy(uv); float3 bp = cross(b, n), ap = cross(n, a); float3 T = bp * c.x + ap * d.x, B = bp * c.y + ap * d.y; float k = max(dot(T, T), dot(B, B)); if (k < 1e-20) return n;
    k = rsqrt(k); return normalize(n + (T * k * t.x + B * k * t.y));
}
float2 VersLImage(float3 n, float3 w, float2 uv, float3 v)
{
    float3 a = ddx(w), b = ddy(w); float2 c = ddx(uv), d = ddy(uv); float3 bp = cross(b, n), ap = cross(n, a); float3 T = bp * c.x + ap * d.x, B = bp * c.y + ap * d.y; float k = max(dot(T, T), dot(B, B)); if (k < 1e-20) return 0; k = rsqrt(k); return float2(dot(v, T), dot(v, B)) * k / max(0.35, dot(v, n));
}

half4 Eclairer(Passage i, float3 n, float3 couleur, float metal, float lisse, float ombre, float3 lumiere)
{
    InputData d = (InputData)0; d.positionWS = i.w; d.positionCS = i.p; d.normalWS = n; d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.w); d.fogCoord = InitializeInputDataFog(float4(i.w, 1), i.brume); d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.p);
    #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
    d.shadowCoord = float4(d.normalizedScreenSpaceUV, 0, 1);
    #else
    d.shadowCoord = TransformWorldToShadowCoord(i.w);
    #endif
    d.bakedGI = SampleSH(n); d.shadowMask = half4(1, 1, 1, 1);
    SurfaceData s = (SurfaceData)0; s.albedo = couleur; s.metallic = metal; s.smoothness = lisse; s.occlusion = ombre; s.emission = lumiere; s.alpha = 1; s.normalTS = float3(0, 0, 1);
    #if defined(_DBUFFER)
    ApplyDecalToSurfaceData(i.p, s, d);
    #endif
    half4 r = UniversalFragmentPBR(d, s); r.rgb = MixFog(r.rgb, d.fogCoord); r.rgb = lerp(_HorizonAir.rgb, r.rgb, Air(distance(i.w, _WorldSpaceCameraPos))); return half4(r.rgb, 1);
}

// Le courant ici : un quartier, ou un seul côté de son avenue
float Courant(float3 w) { float c = _VilleTemps.z; for (int k = 0; k < _VilleCoupuresNombre; k++) { float2 d = w.xz - _VilleCoupures[k].xy; if (all(abs(d) < _VilleCoupures[k].zw) && dot(d, _VilleCoupuresSens[k].xy) * _VilleCoupuresSens[k].z >= 0) c = 0; } return c; }
// ----- La nuit : qui est chez soi (partie 12). Rien d'autre que l'heure et le numéro du logement -----
float PartAllumee(float h)
{
    h = frac(h / 24) * 24; if (h < 1) return lerp(0.25, 0.10, h); if (h < 4) return 0.10; if (h < 5) return lerp(0.10, 0.15, h - 4); if (h < 6.5) return lerp(0.15, 0.35, (h - 5) / 1.5); if (h < 7.5) return 0.35; if (h < 8.5) return lerp(0.35, 0.05, h - 7.5);
    if (h < 17) return 0.05; if (h < 19) return lerp(0.05, 0.60, (h - 17) * 0.5); if (h < 22.5) return 0.60; if (h < 23.5) return lerp(0.60, 0.25, h - 22.5); return 0.25;
}
#endif
