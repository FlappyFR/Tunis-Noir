#ifndef TUNISNOIR_NUAGES
#define TUNISNOIR_NUAGES
// La seule carte des nuages (docs/CIEL.md, partie 4). Le ciel, l'ombre de la rue et la part cachée du soleil passent tous par Densite : ils ne peuvent pas se contredire. Distances en mètres.
#define COTE_CARTE 16000.0
#define TERRE 6360000.0
TEXTURE2D(_CarteNuages); TEXTURE3D(_FormeNuages); SAMPLER(sampler_LinearRepeat_Nuages);
float4 _NuagesA, _NuagesB;    // le temps qu'on quitte et celui qui arrive : base, épaisseur, couverture, densité
float4 _NuagesA2, _NuagesB2;  // relief, tours, déchiré, pluie dessous
float4 _NuagesFront;          // sens du vent (x, z), place du front, largeur
float4 _NuagesGlisse;         // chemin fait par la carte (x, z), place du joueur (x, z)
float4 _Enclume;              // l'orage qui approche : place (x, z), rayon, force

struct Temps { float4 a, b; };
Temps LeTemps(float2 p)
{
    float w = 1 - smoothstep(_NuagesFront.z - _NuagesFront.w, _NuagesFront.z + _NuagesFront.w, dot(p - _NuagesGlisse.zw, _NuagesFront.xy));
    Temps t; t.a = lerp(_NuagesA, _NuagesB, w); t.b = lerp(_NuagesA2, _NuagesB2, w); return t;
}
// La carte à cet endroit : épaisseur (0 : rien), tour d'orage
float2 Carte(float2 p, Temps t, float haut, out float4 m)
{
    m = SAMPLE_TEXTURE2D_LOD(_CarteNuages, sampler_LinearRepeat_Nuages, (p - _NuagesGlisse.xy) / COTE_CARTE, 0);
    float c = t.a.z, n = lerp(m.r, m.r * 0.6 + m.a * 0.4, 1 - t.b.x), d = saturate((n - (1 - c)) / max(0.10, c * 0.5));
    d = max(d, smoothstep(0.82, 0.97, c));
    float seuil = lerp(1.05, 0.52, t.b.y) - 0.14 * smoothstep(0.72, 0.95, haut), tour = t.b.y <= 0.01 ? 0 : smoothstep(seuil, seuil + 0.10, m.g);
    if (_Enclume.w > 0) { float r = length(p - _Enclume.xy) / (_Enclume.z * lerp(0.55, 1.25, smoothstep(0.70, 0.92, haut))); tour = max(tour, _Enclume.w * smoothstep(1.0, 0.72, r + (m.r - 0.5) * 0.35)); }
    return float2(max(d, tour), tour);
}
float Densite(float3 q, bool detail)
{
    Temps t = LeTemps(q.xz); float haut = saturate((q.y - 800) / 9000); float4 m; float2 k = Carte(q.xz, t, haut, m);
    if (k.x <= 0.001) return 0;
    float ep = lerp(t.a.y * lerp(1, lerp(0.30, 1, k.x), t.b.x), 9000, k.y), x = (q.y - lerp(t.a.x, 800, k.y)) / ep;
    if (x <= 0 || x >= 1) return 0;
    float relief = max(t.b.x, k.y), pied = smoothstep(0, lerp(0.22, 0.05, relief) + t.b.z * 0.10, x), tete = 1 - smoothstep(lerp(0.65, 0.30, relief), 1, x);
    tete = lerp(tete, 1 - smoothstep(0.90, 1, x), k.y);
    float2 p = q.xz - _NuagesGlisse.xy; float3 u = float3(p.x, q.y, p.y);
    float4 f = SAMPLE_TEXTURE3D_LOD(_FormeNuages, sampler_LinearRepeat_Nuages, u / 3200, 0);
    float v = k.x * pied * tete - (1 - f.r) * lerp(0.22 + 0.25 * t.b.z, 0.70, relief);
    if (v <= 0) return 0;
    if (detail) { float g = SAMPLE_TEXTURE3D_LOD(_FormeNuages, sampler_LinearRepeat_Nuages, u / 800, 0).g; v -= (1 - g) * lerp(0.10, 0.55, relief) * (1 - v * v); }
    return saturate(v * lerp(3.0, 4.5, relief)) * lerp(t.a.w, 0.030, k.y);
}
// Distance jusqu'à cette hauteur : la Terre est ronde, le lointain descend sous l'horizon
float JusquA(float y, float h) { float b = TERRE * y; return -b + sqrt(b * b + 2 * TERRE * h + h * h); }
// L'image ronde du ciel : le haut au milieu, l'horizon au bord, plus fine près de l'horizon
float2 VersImage(float3 d) { float e = asin(saturate(d.y)) / HALF_PI, r = 1 - pow(e, 1 / 1.4); float2 v = normalize(d.xz + 1e-6); return 0.5 + 0.496 * r * v; }
bool DepuisImage(float2 uv, out float3 d) { float2 v = (uv - 0.5) / 0.496; float r = length(v), e = pow(saturate(1 - r), 1.4) * HALF_PI; d = float3(v / max(r, 1e-5) * cos(e), sin(e)).xzy; return r < 1.012; }
// Où ce regard traverse les nuages, vu du joueur
float2 Traversee(float3 d, float h) { return d.xz * JusquA(max(d.y, 0.0), h); }
#endif
