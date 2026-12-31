#ifndef TUNISNOIR_ATMOSPHERE
#define TUNISNOIR_ATMOSPHERE
// L'air de docs/CIEL.md, partie 2 : méthode de Sébastien Hillaire (2020). Distances en kilomètres, lumière du soleil = 1.
#define SOLKM 6360.0
#define HAUTKM 6460.0
float4 _AirPoussiere, _AirNoir;   // ce que la poussière renvoie, ce qu'elle absorbe
TEXTURE2D(_AirTraverse); TEXTURE2D(_AirRebonds); TEXTURE2D(_AirCiel); TEXTURE2D(_AirCielAvant); float4 _AirGain; // éclat de la table d'avant et de la nouvelle, fondu compris
SAMPLER(sampler_LinearClamp_Ciel); SAMPLER(sampler_LinearRepeatU_ClampV_Ciel);

struct Air { float3 rayleigh, poussiere, perte; };
Air LireAir(float r)
{
    float h = max(0, r - SOLKM); Air a;
    a.rayleigh = float3(5.802, 13.558, 33.1) * 1e-3 * exp(-h / 8.0);
    float p = exp(-h / 1.2); a.poussiere = _AirPoussiere.rgb * p;
    // L'ozone, de 10 à 40 km : sans lui le crépuscule devient jaune. Le rouge est celui d'un écran, vers 610 nm : à 680 nm, il laisserait un ciel violet
    float3 ozone = float3(2.55, 1.881, 0.085) * 1e-3 * max(0, 1 - abs(h - 25.0) / 15.0);
    a.perte = a.rayleigh + a.poussiere + _AirNoir.rgb * p + ozone;
    return a;
}
float Sphere(float r, float mu, float R, bool loin) { float d = r * r * (mu * mu - 1) + R * R; if (d < 0) return -1; float s = sqrt(d); return loin ? -r * mu + s : -r * mu - s; }

// Table 1 : 256 x 64
float2 UvTraverse(float r, float mu)
{
    float H = sqrt(HAUTKM * HAUTKM - SOLKM * SOLKM), rho = sqrt(max(0, r * r - SOLKM * SOLKM)), d = max(0, Sphere(r, mu, HAUTKM, true));
    float a = HAUTKM - r, b = rho + H; return float2((d - a) / (b - a), rho / H);
}
void DeTraverse(float2 uv, out float r, out float mu)
{
    float H = sqrt(HAUTKM * HAUTKM - SOLKM * SOLKM), rho = H * uv.y; r = sqrt(rho * rho + SOLKM * SOLKM);
    float a = HAUTKM - r, d = a + uv.x * (rho + H - a); mu = d <= 0 ? 1 : clamp((H * H - rho * rho - d * d) / (2 * r * d), -1, 1);
}
/// Ce qu'il reste du soleil ici : 0 dans l'ombre de la Terre
float3 Traverse(float r, float mu)
{
    float bord = -sqrt(max(0, 1 - (SOLKM / r) * (SOLKM / r)));
    return SAMPLE_TEXTURE2D_LOD(_AirTraverse, sampler_LinearClamp_Ciel, UvTraverse(r, max(mu, bord)), 0).rgb * smoothstep(bord - 0.005, bord + 0.005, mu);
}
float3 Rebonds(float r, float mu) { return SAMPLE_TEXTURE2D_LOD(_AirRebonds, sampler_LinearClamp_Ciel, float2(0.5 + 0.5 * sign(mu) * sqrt(abs(mu)), (r - SOLKM) / (HAUTKM - SOLKM)), 0).rgb; }
float PhaseAir(float c) { return 3.0 / (16.0 * PI) * (1 + c * c); }
float PhasePoussiere(float c) { const float g = 0.62; /* large : l'éclat serré autour du disque est dessiné avec le soleil, la table est trop grosse pour lui */ return (1 - g * g) / (4 * PI * pow(max(1e-4, 1 + g * g - 2 * g * c), 1.5)); }

// Table 3 : 192 x 108. En large, l'angle depuis le soleil ; en haut, la hauteur, plus fine près de l'horizon
float2 UvCiel(float azimut, float hauteur) { float l = hauteur / HALF_PI; return float2(azimut / TWO_PI, 0.5 + 0.5 * sign(l) * sqrt(abs(l))); }
void DeCiel(float2 uv, out float azimut, out float hauteur) { azimut = uv.x * TWO_PI; float v = uv.y * 2 - 1; hauteur = v * abs(v) * HALF_PI; }
#endif
