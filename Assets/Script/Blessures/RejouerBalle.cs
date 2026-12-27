using System.Collections;
using UnityEngine;

/// <summary>
/// Refait la dernière balle, sur la même personne ou sur la suivante, pour comparer les réactions (boutons du panneau F4).
/// Même zone, même force, même côté du corps ; seul le hasard et la personne changent.
/// </summary>
public static class RejouerBalle
{
    private static ImpactBalle derniere;
    private static Quaternion cap;
    private static Blessures victime;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Oublier() { derniere = default; victime = null; }

    public static bool Possible => derniere.degatsImpact > 0f && derniere.touche.zone != ZoneDuCorps.Aucune;

    /// <summary>Retient cette balle et le sens où la personne regardait.</summary>
    public static void Noter(Blessures qui, in ImpactBalle i)
    {
        if (i.type is not (TypeDeDegats.Balle or TypeDeDegats.BalleCaoutchouc) || i.touche.arme) return;
        (derniere, cap, victime) = (i, qui.transform.rotation, qui);
    }

    /// <summary>La même personne, remise à neuf et debout.</summary>
    public static Blessures MemePersonne() => victime == null ? null : Sur(victime);

    /// <summary>La personne suivante parmi celles qui sont là. Un appui après l'autre, tout le monde y passe.</summary>
    public static Blessures PersonneSuivante()
    {
        var tous = ZonesDuCorps.Tous;
        int ici = victime != null ? tous.IndexOf(victime.Zones) : -1;
        for (int k = 1; k <= tous.Count; k++)
        {
            var z = tous[(ici + k + tous.Count) % tous.Count];
            if (z != null && z.Touchable && z.TryGetComponent<EtatBlesse>(out _) && z.TryGetComponent<Blessures>(out var b) && b != victime) return Sur(b);
        }
        return null;
    }

    private static Blessures Sur(Blessures qui)
    {
        if (!Possible) return null;
        victime = qui; // un deuxième appui passe déjà à la suivante
        if (qui.TryGetComponent<EtatBlesse>(out var e)) e.RemettreANeuf();
        qui.StartCoroutine(Tirer(qui, derniere, cap));
        return qui;
    }

    // Deux images plus tard au moins : l'animation l'a vraiment remis debout
    private static IEnumerator Tirer(Blessures qui, ImpactBalle i, Quaternion avant)
    {
        yield return null;
        yield return null;
        if (qui.TryGetComponent<CorpsPNJ>(out var corps) && corps.Squelette.Valide)
            for (float t = 0f; t < 0.8f && corps.Squelette.Bassin.position.y - qui.transform.position.y < 0.8f; t += Time.deltaTime) yield return null;
        Vector3 d = qui.transform.rotation * Quaternion.Inverse(avant) * i.direction;
        qui.Recevoir(Construire(qui, i.touche.zone, i.touche.cote, i.degatsImpact, d, i.tireur, i.arme, i.distance, i.poussee, i.type));
    }

    /// <summary>Une balle au milieu d'une zone, comme si elle venait d'être tirée.</summary>
    public static ImpactBalle Construire(Blessures qui, ZoneDuCorps zone, int cote, float degats, Vector3 direction, GameObject tireur = null, FicheArme arme = null, float distance = 10f, float poussee = 6f, TypeDeDegats type = TypeDeDegats.Balle)
    {
        Vector3 d = direction.normalized;
        ZoneDuCorps peau = zone is ZoneDuCorps.Coeur ? ZoneDuCorps.Poumons : zone is ZoneDuCorps.Foie ? ZoneDuCorps.Ventre : zone;
        Vector3 point = qui.transform.position + Vector3.up;
        Transform os = null;
        Vector3 organe = zone == ZoneDuCorps.Coeur ? qui.GetComponent<Organes>().Coeur().centre : zone == ZoneDuCorps.Foie ? qui.GetComponent<Organes>().Foie().centre : default;
        float mieux = float.PositiveInfinity;
        foreach (var z in qui.Zones.Zones)
        {
            if (z.zone != peau || (cote >= 0 && z.cote >= 0 && z.cote != cote)) continue;
            z.Forme(out Vector3 a, out Vector3 c, out float r);
            Vector3 m = (a + c) * 0.5f, vers = organe != default ? organe : m;
            float ecart = (m - vers).sqrMagnitude;
            if (ecart >= mieux) continue;
            (mieux, os) = (ecart, z.os);
            point = z.Traverse(vers - d, d, out float loin, out _) ? vers - d * (1f - loin) : vers - d * r;
        }
        return new ImpactBalle
        {
            degats = degats, zone = CalculImpact.EstLaTete(zone) ? ZoneTouchee.Tete : ZoneTouchee.Corps, distance = distance, point = point, direction = d, poussee = poussee, tireur = tireur, degatsImpact = degats, arme = arme, type = type,
            touche = new ZonesDuCorps.Touche { corps = qui.Zones, distance = distance, point = point, normale = -d, zone = zone, peau = peau, cote = cote, os = os, derriere = ZoneDuCorps.Aucune, coteDerriere = -1, direction = d },
        };
    }
}
