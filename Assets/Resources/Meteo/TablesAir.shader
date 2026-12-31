// Les trois tables de l'air (docs/CIEL.md, partie 2) : ce qui traverse, ce qui rebondit, et le ciel autour du joueur.
Shader "Hidden/TunisNoir/TablesAir"
{
    HLSLINCLUDE
    #pragma target 4.5
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "Atmosphere.hlsl"
    float4 _AirSoleil; // sinus et cosinus de sa hauteur, clarté du sol
    struct V { float4 p : SV_POSITION; float2 uv : TEXCOORD0; };
    V vert(uint id : SV_VertexID) { V o; o.uv = float2((id << 1) & 2, id & 2); o.p = float4(o.uv * 2 - 1, 0.5, 1); 
    #if UNITY_UV_STARTS_AT_TOP
    o.uv.y = 1 - o.uv.y;
    #endif
    return o; }
    ENDHLSL
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            Name "Traverse"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 frag(V i) : SV_Target
            {
                float r, mu; DeTraverse((i.p.xy - 0.5) / float2(255, 63), r, mu); float t = Sphere(r, mu, HAUTKM, true), dt = t / 40; float3 od = 0;
                for (int k = 0; k < 40; k++) { float s = (k + 0.5) * dt; od += LireAir(sqrt(r * r + s * s + 2 * r * mu * s)).perte * dt; }
                return float4(exp(-od), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "Rebonds"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 frag(V i) : SV_Target
            {
                float2 uv = (i.p.xy - 0.5) / 31; float muS = uv.x * 2 - 1; muS *= abs(muS); /* serrée autour de l'horizon : sinon le rouge du couchant déborde dans l'heure bleue */ float r = lerp(SOLKM + 0.01, HAUTKM - 0.01, uv.y); float3 s = float3(sqrt(1 - muS * muS), muS, 0), L = 0, F = 0;
                for (int a = 0; a < 8; a++) for (int b = 0; b < 8; b++)
                {
                    float y = 1 - 2 * (b + 0.5) / 8, f = TWO_PI * (a + 0.5) / 8; float3 d = float3(sqrt(1 - y * y) * cos(f), y, sqrt(1 - y * y) * sin(f));
                    float sol = Sphere(r, y, SOLKM, false), fin = sol > 0 ? sol : Sphere(r, y, HAUTKM, true), dt = fin / 20; float3 T = 1;
                    for (int k = 0; k < 20; k++)
                    {
                        float3 p = float3(0, r, 0) + d * ((k + 0.3) * dt); float pr = length(p); Air q = LireAir(pr); float3 dif = q.rayleigh + q.poussiere, pas = exp(-q.perte * dt), part = (1 - pas) / max(q.perte, 1e-7);
                        L += T * dif * Traverse(pr, dot(p, s) / pr) * part / (4 * PI); F += T * dif * part; T *= pas;
                    }
                    if (sol > 0) { float3 p = float3(0, r, 0) + d * sol; float c = saturate(dot(p, s) / SOLKM); L += T * Traverse(SOLKM + 0.01, dot(p, s) / SOLKM) * c * 0.3 / PI; }
                }
                L /= 64; F /= 64; return float4(L / (1 - min(F, 0.95)), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "Ciel"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 frag(V i) : SV_Target
            {
                float az, h; DeCiel(i.p.xy / float2(192, 108), az, h); const float r = SOLKM + 0.05;
                float3 d = float3(cos(h) * cos(az), sin(h), cos(h) * sin(az)), s = float3(_AirSoleil.y, _AirSoleil.x, 0);
                float sol = Sphere(r, d.y, SOLKM, false), fin = sol > 0 ? sol : Sphere(r, d.y, HAUTKM, true), c = dot(d, s), pr1 = PhaseAir(c), pm = PhasePoussiere(c); float3 T = 1, L = 0; float t = 0;
                for (int k = 0; k < 32; k++)
                {
                    float t1 = fin * pow((k + 1) / 32.0, 2), dt = t1 - t, m = t + dt * 0.4; t = t1;
                    float3 p = float3(0, r, 0) + d * m; float pr = length(p), mu = dot(p, s) / pr; Air q = LireAir(pr);
                    float3 S = (q.rayleigh * pr1 + q.poussiere * pm) * Traverse(pr, mu) + (q.rayleigh + q.poussiere) * Rebonds(pr, mu), pas = exp(-q.perte * dt);
                    L += T * S * (1 - pas) / max(q.perte, 1e-7); T *= pas;
                }
                return float4(L, 1);
            }
            ENDHLSL
        }
    }
}
