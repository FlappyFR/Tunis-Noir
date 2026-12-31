// Les nuages en volume, vus d'en bas (docs/CIEL.md, partie 4) : la forme, la carte, l'image du ciel carreau par carreau, l'ombre sur la rue.
Shader "Hidden/TunisNoir/Nuages"
{
    HLSLINCLUDE
    #pragma target 4.5
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "Nuages.hlsl"
    struct V { float4 p : SV_POSITION; };
    V vert(uint id : SV_VertexID) { V o; o.p = float4(float2((id << 1) & 2, id & 2) * 2 - 1, 0.5, 1); return o; }
    // Des bruits qui se répètent sans couture : un calcul, pas une image dessinée
    float3 H3(float3 p) { uint3 q = uint3(int3(p) + 4096); q = q * 1664525u + 1013904223u; q.x += q.y * q.z; q.y += q.z * q.x; q.z += q.x * q.y; q ^= q >> 16; q.x += q.y * q.z; q.y += q.z * q.x; q.z += q.x * q.y; return float3(q & 0xffffu) / 65535.0; }
    float Cellules(float3 p, float n) { p *= n; float3 i = floor(p), f = p - i; float m = 1; for (int x = -1; x <= 1; x++) for (int y = -1; y <= 1; y++) for (int z = -1; z <= 1; z++) { float3 o = float3(x, y, z), c = fmod(i + o + n, n); float3 r = o + H3(c + n * 7) - f; m = min(m, dot(r, r)); } return 1 - saturate(sqrt(m)); }
    float Vagues(float3 p, float n)
    {
        p *= n; float3 i = floor(p), f = p - i, u = f * f * f * (f * (f * 6 - 15) + 10); float s = 0;
        for (int k = 0; k < 8; k++) { float3 o = float3(k & 1, (k >> 1) & 1, k >> 2), g = H3(fmod(i + o, n) + n * 13) * 2 - 1, w = lerp(1 - u, u, o); s += dot(g, f - o) * w.x * w.y * w.z; }
        return s;
    }
    float Houle(float3 p, float n) { return saturate(0.5 + 0.62 * (Vagues(p, n) + 0.5 * Vagues(p, n * 2) + 0.25 * Vagues(p, n * 4))); }
    ENDHLSL
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            Name "Forme"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float _Tranche;
            float4 frag(V i) : SV_Target
            {
                float3 p = float3(i.p.xy / 64, _Tranche);
                float w = Cellules(p, 4) * 0.62 + Cellules(p, 8) * 0.26 + Cellules(p, 16) * 0.12, v = Houle(p, 4), g = Cellules(p, 5) * 0.55 + Cellules(p, 10) * 0.30 + Cellules(p, 20) * 0.15;
                return float4(saturate((v - (1 - w)) / max(w, 0.05) * 0.75 + 0.35), saturate(g * 1.25), 0, 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "Carte"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 frag(V i) : SV_Target
            {
                float3 p = float3(i.p.xy / 512, 0.37); float boules = Cellules(p, 9) * 0.7 + Cellules(p, 19) * 0.3, large = Houle(p, 3), fin = Houle(p, 12);
                return float4(saturate(boules * 0.95 + (large - 0.5) * 0.55 + (fin - 0.5) * 0.25), saturate(Cellules(p, 3) * 1.05 + (fin - 0.5) * 0.2), fin, saturate((large - 0.5) * 1.7 + 0.5));
            }
            ENDHLSL
        }
        Pass
        {
            Name "Image du ciel"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 _NuagesImage; // taille, pas, plafond, socle
            float4 _NuagesAstre; // vers le soleil ou la lune
            float4 frag(V i) : SV_Target
            {
                float3 d; if (!DepuisImage(i.p.xy / _NuagesImage.x, d)) return float4(0, 0, 0, 1);
                float a = JusquA(d.y, _NuagesImage.w), z = min(JusquA(d.y, _NuagesImage.z), a + 26000); int n = (int)_NuagesImage.y; float dt = (z - a) / n;
                float t = a + dt * InterleavedGradientNoise(i.p.xy, 0), T = 1, sol = 0, ciel = 0, bas = 0; float3 s = _NuagesAstre.xyz; s.y = max(s.y, 0.03); s = normalize(s);
                [loop] for (int k = 0; k < n && T > 0.01; k++, t += dt)
                {
                    float3 q = float3(d.x * t + _NuagesGlisse.z, d.y * t + t * t * (1 - d.y * d.y) / (2 * TERRE), d.z * t + _NuagesGlisse.w); float q0 = q.y, e = Densite(q, true); if (e <= 0) continue;
                    // Ce qui reste de lumière après la traversée du nuage, vers l'astre
                    float od = 0, l = 60; [loop] for (int j = 0; j < 5; j++) { od += Densite(q + s * l * 0.6, false) * l; q += s * l; l *= 1.9; }
                    float x = saturate((q0 - _NuagesImage.w) / max(200, _NuagesImage.z - _NuagesImage.w)), pas = exp(-e * dt), pris = T * (1 - pas);
                    sol += pris * (0.70 * exp(-od) + 0.30 * exp(-od * 0.22)); ciel += pris * lerp(0.42, 1, x) * exp(-min(6, od) * 0.10); bas += pris * (1 - x); T *= pas;
                }
                return float4(sol, ciel, bas, T);
            }
            ENDHLSL
        }
        Pass
        {
            Name "Ombre sur la rue"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4x4 _OmbreRepere; float4 _OmbreForme; // côté en mètres, force, taille en points
            float4 frag(V i) : SV_Target
            {
                float2 uv = i.p.xy / _OmbreForme.z - 0.5; uv *= _OmbreForme.x; float3 o = mul(_OmbreRepere, float4(uv, 0, 1)).xyz, s = -normalize(mul((float3x3)_OmbreRepere, float3(0, 0, 1)));
                float base = min(_NuagesA.x, _NuagesB.x), haut = max(_NuagesA.x + _NuagesA.y, _NuagesB.x + _NuagesB.y), od = 0, y = max(s.y, 0.06), dt = (haut - base) / (6 * y); o += s * ((base - o.y) / y);
                for (int k = 0; k < 6; k++) od += Densite(o + s * (dt * (k + 0.5)), false) * dt;
                float v = lerp(1, lerp(0.10, 1, exp(-od * 0.7)), _OmbreForme.y); return v;
            }
            ENDHLSL
        }
        Pass
        {
            Name "Au joueur"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 _AuJoueur, _AuSoleil; // la tête ; vers l'astre
            float4 frag(V i) : SV_Target
            {
                float3 s = _AuSoleil.xyz; float base = min(_NuagesA.x, _NuagesB.x), haut = max(_NuagesA.x + _NuagesA.y, _NuagesB.x + _NuagesB.y), od = 0, y = max(s.y, 0.06), dt = (haut - base) / (12 * y); float3 o = _AuJoueur.xyz + s * ((base - _AuJoueur.y) / y);
                for (int k = 0; k < 12; k++) od += Densite(o + s * (dt * (k + 0.5)), true) * dt;
                return exp(-od * 0.7);
            }
            ENDHLSL
        }
    }
}
