using UnityEngine;

/// <summary>Donne au shader l'heure, la nuit et les coupures de courant. C'est tout : aucune fenêtre n'a son propre script (docs/BATIMENTS.md, partie 12).</summary>
public static class NuitDeVille
{
    private static readonly int TempsId = Shader.PropertyToID("_VilleTemps"), ReglagesId = Shader.PropertyToID("_VilleReglages"), CoupureId = Shader.PropertyToID("_VilleCoupures"), SensId = Shader.PropertyToID("_VilleCoupuresSens"), NombreId = Shader.PropertyToID("_VilleCoupuresNombre");
    private static readonly Vector4[] coupures = new Vector4[8], sens = new Vector4[8];
    /// <summary>Un grand match passe à la télé : toutes les télés bougent ensemble.</summary>
    public static bool Match { get; set; }
    /// <summary>Le réglage du joueur : creux des briques et des pierres dessinés en profondeur.</summary>
    public static bool Creux { get; set; } = true;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() { Match = false; Shader.SetGlobalInt(NombreId, 0); }

    /// <summary>De 0 en plein jour à 1 la nuit.</summary>
    public static float Nuit(float heure) => heure < 12f ? 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(5.6f, 7.2f, heure)) : Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(17.2f, 19.2f, heure));

    public static void Regler(float heure)
    {
        Shader.SetGlobalVector(TempsId, new Vector4(heure, Nuit(heure), 1f, Match ? 1f : 0f)); Shader.SetGlobalVector(ReglagesId, new Vector4(Creux ? 1f : 0f, 0f, 0f, 0f)); int n = 0;
        if (Application.isPlaying) foreach (var q in Quartier.Tous)
            {
                if (n == coupures.Length) break; if (q == null || !Courant.Coupee(q.Nom)) continue; var b = q.Boite; var d = q.transform.right; float cote = 0f;
                if (q.DeuxCotes) { bool gauche = Courant.Coupe(q.Nom, b.center - d), droite = Courant.Coupe(q.Nom, b.center + d); if (!gauche && !droite) continue; cote = gauche && droite ? 0f : gauche ? -1f : 1f; }
                coupures[n] = new Vector4(b.center.x, b.center.z, b.extents.x, b.extents.z); sens[n++] = new Vector4(d.x, d.z, cote, 0f);
            }
        // Un immeuble dont on a coupé le compteur
        if (Application.isPlaying) foreach (var c in CompteurElectrique.Tous)
            {
                if (n == coupures.Length) break; if (!c.Coupe) continue; var b = c.Boite;
                coupures[n] = new Vector4(b.center.x, b.center.z, b.extents.x, b.extents.z); sens[n++] = new Vector4(1f, 0f, 0f, 0f);
            }
        Shader.SetGlobalInt(NombreId, n); if (n > 0) { Shader.SetGlobalVectorArray(CoupureId, coupures); Shader.SetGlobalVectorArray(SensId, sens); }
    }
}
