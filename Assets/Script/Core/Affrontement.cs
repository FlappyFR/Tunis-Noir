using UnityEngine;

/// <summary>
/// Le joueur est-il en train de se battre ? Quelqu'un qui tire sur lui, ses propres tirs et ses blessures le signalent ici.
/// Sert au téléphone (refusé en se battant), aux notifications (10 s de calme) et à l'attente.
/// </summary>
public static class Affrontement
{
    private static float dernier = float.NegativeInfinity;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] public static void Oublier() => dernier = float.NegativeInfinity;

    public static void Signaler() => dernier = Time.time;
    /// <summary>Temps passé depuis le dernier coup de feu ou la dernière blessure, en secondes.</summary>
    public static float Calme => Time.time - dernier;
    public static bool EnCours => Calme < 3f;
}
