using UnityEngine;

/// <summary>
/// Les pas et les pneus dans la neige (docs/METEO.md, partie 8). Ils restent toute la nuit, ceux du joueur aussi : 500 pas au plus, les plus anciens s'effacent d'abord. On peut suivre quelqu'un.
/// </summary>
public static class EmpreintesNeige
{
    public const int Maximum = 500, MaximumPneus = 900;
    public const float Loin = 45f;
    private static ParticleSystem pas, pneus;
    private static Material matiere;
    private static readonly int ForceId = Shader.PropertyToID("_Force");
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() { pas = pneus = null; matiere = null; Total = 0; }

    /// <summary>Pas posés depuis le début (essais), et ceux qu'on voit encore.</summary>
    public static int Total { get; private set; }
    public static int Nombre => pas != null ? pas.particleCount : 0;
    public static int NombreDePneus => pneus != null ? pneus.particleCount : 0;

    private static ParticleSystem Creer(string nom, int combien)
    {
        if (matiere == null) matiere = new Material(Resources.Load<Shader>("Meteo/EmpreinteNeige")) { hideFlags = HideFlags.HideAndDontSave };
        var p = EffetsEau.Creer(nom, combien, ParticleSystemRenderMode.HorizontalBillboard, 0f);
        var m = p.main; m.ringBufferMode = ParticleSystemRingBufferMode.PauseUntilReplaced;
        p.GetComponent<ParticleSystemRenderer>().sharedMaterial = matiere;
        return p;
    }

    /// <summary>Un pied se pose. Vrai s'il laisse une empreinte.</summary>
    public static bool Marcher(MoteurDeplacement moteur, Vector3 pied, Vector3 vers)
    {
        if (!OeilDuJoueur.Pres(pied, Loin) || !NuitDeNeige.Sous(pied) || !moteur.Rayon(pied + Vector3.up * 0.25f, Vector3.down, 0.6f, out var sol) || sol.normal.y < 0.8f) return false;
        if (pas == null) pas = Creer("Pas dans la neige", Maximum);
        Poser(pas, sol.point, vers, new Vector2(0.17f, 0.36f), 1f);
        Total++;
        return true;
    }
    /// <summary>Une roue roule ici.</summary>
    internal static void Rouler(Vector3 p, Vector3 vers)
    {
        if (!OeilDuJoueur.Pres(p, Loin)) return;
        if (pneus == null) pneus = Creer("Pneus dans la neige", MaximumPneus);
        Poser(pneus, p, vers, new Vector2(0.24f, 0.62f), 0f);
    }

    private static void Poser(ParticleSystem ps, Vector3 p, Vector3 vers, Vector2 taille, float semelle)
    {
        vers = Vector3.ProjectOnPlane(vers, Vector3.up);
        if (vers.sqrMagnitude < 0.0001f) vers = Vector3.forward;
        ps.Emit(new ParticleSystem.EmitParams { position = p + Vector3.up * 0.014f + vers.normalized * (semelle > 0f ? 0.07f : 0f), startSize3D = new Vector3(taille.x, taille.y, 1f), rotation3D = new Vector3(0f, 0f, Quaternion.LookRotation(vers).eulerAngles.y), startLifetime = 30f, startColor = new Color(semelle, 1f, 1f, 1f) }, 1);
        Fondre();
    }
    /// <summary>Elles s'en vont avec la neige.</summary>
    internal static void Fondre()
    {
        if (matiere == null) return;
        float n = NuitDeNeige.Neige;
        matiere.SetFloat(ForceId, Mathf.Clamp01(n * 3f));
        if (n > 0f) return;
        if (pas != null) pas.Clear(); if (pneus != null) pneus.Clear();
    }
}
