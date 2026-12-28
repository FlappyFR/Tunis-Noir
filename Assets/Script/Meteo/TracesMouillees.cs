using System;
using UnityEngine;

/// <summary>Les pas mouillés de tout le monde (docs/METEO.md, partie 3). Sur un sol sec et couvert, ils restent visibles 60 s ; au soleil, une vingtaine ; sur un sol déjà mouillé, on ne voit rien.</summary>
public static class TracesMouillees
{
    /// <summary>Où, dans quel sens il allait, et combien de secondes la trace restera.</summary>
    public static event Action<Vector3, Vector3, float> Pose;
    private static ParticleSystem traces;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() { traces = null; Pose = null; }

    /// <summary>Un pied mouillé touche le sol. Vrai s'il laisse une trace.</summary>
    public static bool Marcher(MoteurDeplacement moteur, Vector3 pied, Vector3 vers, float mouille)
    {
        if (mouille < 0.08f || !moteur.AuSol || !moteur.Rayon(pied + Vector3.up * 0.25f, Vector3.down, 0.6f, out var sol) || sol.normal.y < 0.9f) return false;
        bool couvert = CarteAbri.Abrite(sol.point + Vector3.up * 1.5f);
        if (!couvert && Meteo.Actif && (SolMouille.Humidite > 0.35f || Meteo.Etat.pluie > 0.1f)) return false;
        Poser(sol.point, vers, mouille, couvert ? 60f : UnityEngine.Random.Range(18f, 28f), new Vector2(0.15f, 0.36f));
        return true;
    }

    /// <summary>Une marque d'eau au sol, de cette taille.</summary>
    public static void Poser(Vector3 p, Vector3 vers, float force, float duree, Vector2 taille)
    {
        if (traces == null) { traces = EffetsEau.Creer("Traces mouillées", 700, ParticleSystemRenderMode.HorizontalBillboard, 0f); EffetsEau.Disparaitre(traces, 0.85f); traces.GetComponent<ParticleSystemRenderer>().sharedMaterial = new Material(Resources.Load<Shader>("Meteo/TraceMouillee")) { hideFlags = HideFlags.HideAndDontSave }; }
        vers = Vector3.ProjectOnPlane(vers, Vector3.up);
        if (vers.sqrMagnitude < 0.0001f) vers = Vector3.forward;
        float cap = Quaternion.LookRotation(vers).eulerAngles.y;
        traces.Emit(new ParticleSystem.EmitParams { position = p + Vector3.up * 0.012f + vers.normalized * 0.07f, startSize3D = new Vector3(taille.x, taille.y, 1f), rotation3D = new Vector3(0f, 0f, cap), startLifetime = duree, startColor = new Color(taille.x < 0.3f ? 1f : 0f, 1f, 1f, Mathf.Clamp01(force * 1.3f)) }, 1);
        Pose?.Invoke(p, vers, duree);
    }
}
