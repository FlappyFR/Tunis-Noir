using UnityEngine;

/// <summary>
/// Le sol tremble : des ronds dans les flaques deux secondes avant d'entendre le train, plus faibles pour un camion (docs/TERRAIN.md, partie 6.1).
/// Celui qui passe appelle Passer à chaque image, avec l'endroit où il sera dans deux secondes. Sans passage, rien ne bouge jamais.
/// </summary>
public static class OndeDuSol
{
    public const float Avance = 2f, Portee = 25f; private const int Maximum = 4;
    private static readonly Vector4[] ondes = new Vector4[Maximum]; private static readonly float[] vues = new float[Maximum]; private static readonly int Id = Shader.PropertyToID("_OndesDuSol"), NombreId = Shader.PropertyToID("_OndesDuSolNombre");
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() { System.Array.Clear(ondes, 0, Maximum); Envoyer(0); }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)] private static void Demarrer() { Application.onBeforeRender -= Regler; Application.onBeforeRender += Regler; }

    /// <summary>numero : toujours le même pour le même engin, de 0 à 3. force : 1 pour un train, 0,3 pour un camion.</summary>
    public static void Passer(int numero, Vector3 place, Vector3 vitesse, float force) { if ((uint)numero >= Maximum) return; Vector3 p = place + vitesse * Avance; ondes[numero] = new Vector4(p.x, p.y, p.z, Mathf.Clamp01(force)); vues[numero] = Time.time; }
    /// <summary>Force du tremblement ici, de 0 à 1 : pour les vitres et les verres.</summary>
    public static float En(Vector3 p) { float r = 0f; for (int i = 0; i < Maximum; i++) if (ondes[i].w > 0f) r = Mathf.Max(r, ondes[i].w * (1f - Mathf.SmoothStep(0f, 1f, Vector3.Distance(p, ondes[i]) / Portee))); return r; }
    private static int envoyees; private static void Envoyer(int n) { if (n == 0 && envoyees == 0 && Time.frameCount > 2) return; envoyees = n; Shader.SetGlobalVectorArray(Id, ondes); Shader.SetGlobalInteger(NombreId, n); }
    private static void Regler() { int n = 0; for (int i = 0; i < Maximum; i++) { if (ondes[i].w <= 0f) continue; if (Time.time - vues[i] > 0.2f) ondes[i].w = Mathf.MoveTowards(ondes[i].w, 0f, Time.deltaTime * 0.7f); if (ondes[i].w > 0f) n = i + 1; } Envoyer(n); }
}
