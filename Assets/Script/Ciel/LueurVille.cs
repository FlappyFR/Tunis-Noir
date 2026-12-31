using UnityEngine;

/// <summary>La nuit, la ville éclaire son propre ciel (docs/CIEL.md, partie 5) : un dôme orangé, plus fort vers le centre. Un quartier sans courant y fait un trou noir, dans sa direction. Écoute ReseauElectrique, n'éteint jamais rien.</summary>
[AddComponentMenu("Tunis Noir/Lueur de la ville")]
public class LueurVille : MonoBehaviour
{
    [Tooltip("Vers le centre de la ville, en degrés depuis le nord de la carte. La Goulette voit Tunis à l'ouest-sud-ouest.")] [SerializeField] private float versLeCentre = 255f;
    [Tooltip("Éclat par ciel clair.")] [Range(0f, 0.2f)] [SerializeField] private float eclat = 0.030f;

    /// <summary>Panneau : multiplie la lueur.</summary>
    public static float Reglage { get; set; } = 1f;
    /// <summary>L'éclat de cet instant, avant les trous.</summary>
    public static float Force { get; private set; }
    /// <summary>Part de ville encore allumée, de 0 à 1, tout autour.</summary>
    public static float Reste { get; private set; } = 1f;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() { Reglage = Reste = 1f; Force = 0f; }

    private readonly Vector4[] trous = new Vector4[8]; private readonly float[] vifs = new float[8]; private readonly string[] noms = new string[8]; private int nombre;
    private Vector2 centre;
    private static readonly int VilleId = Shader.PropertyToID("_CielVille"), TrousId = Shader.PropertyToID("_CielTrous"), SensId = Shader.PropertyToID("_CielTrousSens");

    /// <summary>nuit : de 0 à 1. renvoi : ce que les nuages renvoient (FicheCiel).</summary>
    internal float Suivre(Vector3 ici, float nuit, float renvoi, float nord)
    {
        float a = (versLeCentre + nord) * Mathf.Deg2Rad, dt = Time.deltaTime; centre = new Vector2(Mathf.Sin(a), Mathf.Cos(a));
        Force = eclat * nuit * renvoi * Reglage * (CouchesCiel.Lueur ? 1f : 0f);
        // Chaque quartier coupé retire sa part ; il la retrouve en dix secondes
        foreach (var p in ReseauElectrique.Pannes) if (ReseauElectrique.Coupee(p.quartier) && Case(p.quartier) < 0 && nombre < trous.Length) { noms[nombre] = p.quartier; vifs[nombre++] = 0f; }
        float ville = 0f;
        for (int i = nombre - 1; i >= 0; i--)
        {
            bool coupe = ReseauElectrique.Coupee(noms[i]); vifs[i] = Mathf.MoveTowards(vifs[i], coupe ? 1f : 0f, dt / (coupe ? 1.5f : 10f));
            if (!coupe && vifs[i] <= 0f) { nombre--; (noms[i], vifs[i], trous[i]) = (noms[nombre], vifs[nombre], trous[nombre]); continue; }
            var (sens, large) = Ou(noms[i], ici); trous[i] = new Vector4(sens.x, sens.y, large, 0.85f * vifs[i]); if (large > 3f) ville = Mathf.Max(ville, vifs[i]);
        }
        Reste = 1f - 0.85f * ville;
        Shader.SetGlobalVector(VilleId, new Vector4(centre.x, centre.y, 0f, 0f)); Shader.SetGlobalVectorArray(TrousId, trous); Shader.SetGlobalVector(SensId, new Vector4(nombre, 0f, 0f, 0f));
        return Force;
    }
    private int Case(string q) { for (int i = 0; i < nombre; i++) if (noms[i] == q) return i; return -1; }

    // Dans le quartier coupé, le noir est partout ; dehors, il n'est que de son côté
    private (Vector2, float) Ou(string nom, Vector3 ici)
    {
        foreach (var q in Quartier.Tous)
        {
            if (q == null || q.Nom != nom) continue;
            var b = q.Boite; Vector2 v = new Vector2(b.center.x - ici.x, b.center.z - ici.z); float r = Mathf.Max(b.extents.x, b.extents.z), l = v.magnitude;
            return l <= r ? (centre, Mathf.PI) : (v / l, Mathf.Clamp(Mathf.Atan2(r, l) * 1.6f, 0.2f, 1.4f));
        }
        return (centre, Quartier.De(ici) == nom ? Mathf.PI : 0.5f);
    }

    /// <summary>La lueur dans cette direction, à la hauteur sin(hauteur) = y : le même calcul que CielCommun.hlsl.</summary>
    internal Color Lire(Vector3 sens)
    {
        Vector2 v = new Vector2(sens.x, sens.z).normalized; float f = Mathf.Lerp(0.45f, 1f, 0.5f + 0.5f * Vector2.Dot(v, centre)), e = Mathf.Max(0f, Mathf.Asin(Mathf.Clamp(sens.y, -1f, 1f)));
        for (int i = 0; i < nombre; i++) f *= 1f - trous[i].w * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(Mathf.Cos(trous[i].z), Mathf.Cos(trous[i].z * 0.4f), v.x * trous[i].x + v.y * trous[i].y));
        return new Color(1f, 0.52f, 0.20f) * (f * Force * (0.75f * Mathf.Exp(-e * 6.5f) + 0.25f * Mathf.Exp(-e * 1.6f)));
    }
}

/// <summary>Chaque couche du ciel, à couper seule (panneau, essais, mesures).</summary>
public static class CouchesCiel
{
    public static bool Nuages, Ombre, VoileHaut, Soleil, Lune, Etoiles, Lueur, Brume, Details, Signes;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] public static void Toutes() => Nuages = Ombre = VoileHaut = Soleil = Lune = Etoiles = Lueur = Brume = Details = Signes = true;
}
