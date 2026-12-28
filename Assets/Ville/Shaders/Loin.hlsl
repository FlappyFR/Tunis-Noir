#ifndef TUNISNOIR_LOIN
#define TUNISNOIR_LOIN
float4 _HorizonAir;    // couleur de l'air ; w : part perdue par mètre
float4 _HorizonSommet; // le sommet : x, z, hauteur ; w : nuage accroché
float4 _VilleTemps;    // heure, nuit, courant, match
float H1L(float2 p) { float3 q = frac(p.xyx * 0.1031); q += dot(q, q.yzx + 33.33); return frac((q.x + q.y) * q.z); }
float BruitL(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f); return lerp(lerp(H1L(i), H1L(i + float2(1, 0)), f.x), lerp(H1L(i + float2(0, 1)), H1L(i + 1), f.x), f.y); }
float NuagesLoin(float2 p) { return BruitL(p) * 0.55 + BruitL(p * 2.7 + 11) * 0.3 + BruitL(p * 6.9 + 37) * 0.15; }
float Air(float d) { return exp(-d * _HorizonAir.w); }
// Au-delà de ce que voit la caméra, chaque point est ramené vers elle le long du même rayon : même place et même taille à l'écran, dans le bon ordre
// recul : l'eau, faite de grandes mailles, passe toujours juste derrière ce qui est posé dessus
float3 Rapprocher(float3 w, float recul = 0)
{
    float3 v = w - _WorldSpaceCameraPos; float d = length(v), a = _ProjectionParams.z * 0.45, b = _ProjectionParams.z * 0.97; if (d < a) return w; float x = d - a, r = (a + (b - a) * x / (x + (b - a))) * (1 + recul * saturate(x / a)); return _WorldSpaceCameraPos + v * (r / d);
}
#endif
