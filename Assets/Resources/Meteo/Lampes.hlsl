#ifndef TUNISNOIR_LAMPES
#define TUNISNOIR_LAMPES
// Les seize lampes les plus proches, données par CielMeteo
float4 _LampesMeteo[16];         // place, portée
float4 _LampesMeteoCouleur[16];
int _LampesMeteoNombre;
float3 Lampes(float3 p)
{
    float3 c = 0;
    for (int n = 0; n < _LampesMeteoNombre; n++)
    {
        float3 q = p - _LampesMeteo[n].xyz; float d = dot(q, q), r = _LampesMeteo[n].w;
        // Un lampadaire éclaire surtout sous lui
        c += _LampesMeteoCouleur[n].rgb * saturate(1 - d / (r * r)) * (q.y < 0.3 ? 1 : 0.15) / (0.6 + d * 0.12);
    }
    return c;
}
#endif
