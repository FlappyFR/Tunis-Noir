using System.Collections.Generic;
using UnityEngine;

/// <summary>Ce qui est calculé pour une réaction, selon la distance de la caméra.</summary>
public enum Detail
{
    /// <summary>Moins de 25 m, 4 personnes au plus : pas, appuis, mains, regard.</summary>
    Complet,
    /// <summary>De 25 à 60 m : secousse, délai, choix de la chute, sans IK des mains.</summary>
    SansLesMains,
    /// <summary>Plus de 60 m, ou cinquième personne : secousse et délai, avec une animation simple.</summary>
    Simple,
}

/// <summary>Limite le nombre de réactions complètes en même temps (docs/REACTIONS_AUX_BALLES.md, partie 7) : la plus ancienne finit en version simple.</summary>
public static class DetailReaction
{
    public const float Pres = 25f, Loin = 60f;
    public const int Maximum = 4;

    private static readonly List<ReactionBalle> completes = new List<ReactionBalle>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Vider() { completes.Clear(); }

    /// <summary>Réactions complètes en cours.</summary>
    public static int Nombre { get { Purger(null); return completes.Count; } }

    /// <summary>Selon la distance seulement. Un peu de marge pour ne pas changer sans arrêt au bord.</summary>
    public static Detail SelonLaDistance(Vector3 place, Detail avant)
    {
        var oeil = OeilDuJoueur.Camera;
        if (oeil == null) return Detail.Complet;
        float d = Vector3.Distance(oeil.transform.position, place);
        return d < Pres + (avant == Detail.Complet ? 2f : 0f) ? Detail.Complet : d < Loin + (avant == Detail.SansLesMains ? 3f : 0f) ? Detail.SansLesMains : Detail.Simple;
    }

    /// <summary>Une réaction complète commence. S'il y en a trop, la plus ancienne devient simple.</summary>
    public static void Prendre(ReactionBalle qui)
    {
        Purger(qui);
        completes.Add(qui);
        while (completes.Count > Maximum) { var ancienne = completes[0]; completes.RemoveAt(0); ancienne.PasserEnSimple(); }
    }

    private static void Purger(ReactionBalle sauf)
    {
        for (int i = completes.Count - 1; i >= 0; i--) if (completes[i] == null || completes[i] == sauf || !completes[i].EnCours) completes.RemoveAt(i);
    }
}
