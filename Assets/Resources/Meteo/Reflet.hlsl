// Ce que l'eau reflète, pris dans l'image
float4 Reflet(float3 w, float3 r)
{
    // Tout droit à l'écran aussi : un seul produit de matrice, puis des additions
    float pas = 0.4;
    float4 c = TransformWorldToHClip(w + r * 0.12), dc = mul(UNITY_MATRIX_VP, float4(r, 0));
    for (int i = 0; i < 12; i++)
    {
        c += dc * pas; pas *= 1.42;
        if (c.w <= 0) break;
        float2 uv = c.xy / c.w * 0.5 + 0.5;
        #if UNITY_UV_STARTS_AT_TOP
        uv.y = 1 - uv.y;
        #endif
        if (any(uv < 0) || any(uv > 1)) break;
        float z = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams), e = c.w - z;
        if (e > 0 && e < pas * 1.3 + 0.15)
        {
            float2 b = smoothstep(0, 0.12, uv) * smoothstep(0, 0.12, 1 - uv);
            return float4(SampleSceneColor(uv), b.x * b.y);
        }
    }
    return 0;
}
