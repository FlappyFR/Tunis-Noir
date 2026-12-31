#ifndef TUNISNOIR_CIELCOMMUN
#define TUNISNOIR_CIELCOMMUN
// Ce que tout ce qui est dans le ciel lit : le ciel lui-même, le soleil, la lune, les étoiles (docs/CIEL.md).
#include "Atmosphere.hlsl"
#include "Nuages.hlsl"
float4 _CielAstre;      // vers le soleil, même couché
float4 _CielNuit;       // couleur de la nuit au-dessus de la tête, clair de lune
float4 _CielAir;        // couleur de l'air sous les nuages ou dans la poussière, sa part
float4 _CielVoile;      // jusqu'où monte la brume (radians), épaisseur de l'air, éclat des lampes de la ville, voile haut
float4 _CielVille;      // vers le centre (x, z), rien
float4 _CielTrous[8], _CielTrousSens; // quartiers éteints : sens (x, z), largeur, part ; combien
TEXTURE2D(_CielAvant); TEXTURE2D(_CielApres); float4 _CielFondu; // part de la nouvelle image, chemin fait par chacune (m)
float4 _CielGlisse;     // chemin fait depuis : avant (x, z), après (x, z)
float4 _CielNuages;     // hauteur du dessous, présence
#define ORANGE float3(1.0, 0.52, 0.20)

float DuSoleil(float3 d) { float2 a = normalize(_CielAstre.xz + 1e-6), b = normalize(d.xz + 1e-6); float c = clamp(dot(a, b), -1, 1), s = a.x * b.y - a.y * b.x; return atan2(s, c); }
float3 Lueur(float3 d)
{
    float e = asin(clamp(d.y, -1, 1)); float2 v = normalize(d.xz + 1e-6); float f = lerp(0.45, 1, 0.5 + 0.5 * dot(v, _CielVille.xy));
    for (int i = 0; i < (int)_CielTrousSens.x; i++) f *= 1 - _CielTrous[i].w * smoothstep(cos(_CielTrous[i].z), cos(_CielTrous[i].z * 0.4), dot(v, _CielTrous[i].xy));
    return ORANGE * (f * _CielVoile.z * (0.75 * exp(-max(0, e) * 6.5) + 0.25 * exp(-max(0, e) * 1.6)));
}
float3 CielClair(float3 d)
{
    float e = max(0.0045, asin(clamp(d.y, -1, 1))); float az = DuSoleil(d); float2 uv = UvCiel(az, e); uv.y = max(uv.y, 0.5 + 0.75 / 108);
    float3 c = SAMPLE_TEXTURE2D_LOD(_AirCielAvant, sampler_LinearRepeatU_ClampV_Ciel, uv, 0).rgb * _AirGain.x + SAMPLE_TEXTURE2D_LOD(_AirCiel, sampler_LinearRepeatU_ClampV_Ciel, uv, 0).rgb * _AirGain.y;
    return c + _CielNuit.rgb * (1 + 1.6 * exp(-e * 5));
}
float3 Horizon(float3 d) { d = normalize(float3(d.x, 0, d.z) + 1e-5); d.y = 0.017; return lerp(CielClair(normalize(d)) + Lueur(d), _CielAir.rgb, _CielAir.w); }
// Le voile de brume, de 1 à l'horizon à 0 là-haut
float VoileBas(float3 d) { return d.y <= 0 ? 1 : 1 - smoothstep(0, _CielVoile.x, asin(d.y)); }

float2 Recule(float3 d, float2 chemin) { float h = _CielNuages.x; float t = JusquA(d.y, h); float2 p = d.xz * t - chemin; float y = h - dot(p, p) / (2 * TERRE); return VersImage(normalize(float3(p.x, max(y, 0.0001 * length(p)), p.y))); }
/// Lumière de l'astre, lumière du ciel, dessous, transparence
float4 LireNuages(float3 d)
{
    if (_CielNuages.y <= 0 || d.y <= 0) return float4(0, 0, 0, 1);
    float4 b = SAMPLE_TEXTURE2D_LOD(_CielApres, sampler_LinearClamp_Ciel, Recule(d, _CielGlisse.zw), 0);
    [branch] if (_CielFondu.x < 0.999) b = lerp(SAMPLE_TEXTURE2D_LOD(_CielAvant, sampler_LinearClamp_Ciel, Recule(d, _CielGlisse.xy), 0), b, _CielFondu.x);
    return b;
}
/// Ce qui passe d'un astre à travers les nuages et la brume
float Passe(float3 d) { return LireNuages(d).a * (1 - VoileBas(d) * _CielVoile.y); }
#endif
