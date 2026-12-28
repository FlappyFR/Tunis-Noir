#ifndef TUNISNOIR_ABRI
#define TUNISNOIR_ABRI
// Hauteur du premier obstacle vu du ciel (CarteAbri). La carte s'enroule sur elle-même.
TEXTURE2D(_CarteAbri); SAMPLER(sampler_CarteAbri);
float4 _CarteAbriInfo; // 1 / taille, milieu x, milieu z, demi-taille valable (0 : pas de carte)
float Sommet(float2 xz)
{
    float2 d = abs(xz - _CarteAbriInfo.yz);
    return max(d.x, d.y) > _CarteAbriInfo.w ? -10000 : SAMPLE_TEXTURE2D_LOD(_CarteAbri, sampler_CarteAbri, xz * _CarteAbriInfo.x, 0).r;
}
#endif
