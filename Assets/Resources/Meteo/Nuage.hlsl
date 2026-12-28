#ifndef TUNISNOIR_NUAGE
#define TUNISNOIR_NUAGE
// Un nuage est blanc ou gris, le ciel est bleu
float Nuage(float3 c, float a)
{
    float bleu = (c.b - c.r) / max(c.b, 0.02);
    return a <= 0 ? 0 : 1 - smoothstep(lerp(-0.12, 0.2, a), lerp(0.02, 0.5, a), bleu);
}
#endif
