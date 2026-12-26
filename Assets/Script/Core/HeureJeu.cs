using System;
using UnityEngine;

/// <summary>Les quatre moments de la journée (docs/TELEPHONE.md, Réveil).</summary>
public enum MomentDuJour { Nuit, Matin, Jour, Soir }

/// <summary>
/// L'horloge unique du jeu : 1 minute réelle = 24 minutes de jeu, une journée dure une heure (docs/TELEPHONE.md).
/// Tout ce qui parle d'« heures de jeu » ou de « lendemain » la lit. Elle s'arrête avec le jeu (pause).
/// </summary>
public static class HeureJeu
{
    private const double Depart = 24d + 10d; // jour 1, 10 h

    /// <summary>Minutes de jeu dans une minute réelle.</summary>
    public static float Vitesse { get; set; } = 24f;
    /// <summary>Heures écoulées depuis le jour 0 à minuit.</summary>
    public static double Total { get; private set; } = Depart;
    public static int Jour => (int)Math.Floor(Total / 24d);
    /// <summary>De 0 à 24.</summary>
    public static float Heure => (float)(Total - Jour * 24d);
    public static MomentDuJour Moment => MomentDe(Heure);
    /// <summary>« 07:05 ».</summary>
    public static string Texte => Ecrire(Heure);

    /// <summary>Un nouveau jour commence. Envoyé une fois par jour passé, même pendant un saut.</summary>
    public static event Action<int> NouveauJour;
    /// <summary>Le temps vient de sauter (réveil, trajet passé) : nombre d'heures.</summary>
    public static event Action<double> Saute;

    public static MomentDuJour MomentDe(float heure) => heure < 6f || heure >= 22f ? MomentDuJour.Nuit : heure < 11f ? MomentDuJour.Matin : heure < 18f ? MomentDuJour.Jour : MomentDuJour.Soir;

    public static string Ecrire(float heure)
    {
        int m = Mathf.FloorToInt(Mathf.Repeat(heure, 24f) * 60f + 0.001f) % 1440;
        return $"{m / 60:00}:{m % 60:00}";
    }

    /// <summary>Fait passer le temps d'un coup.</summary>
    public static void Avancer(double heures)
    {
        if (!(heures > 0d)) return;
        Ajouter(heures);
        Saute?.Invoke(heures);
    }

    /// <summary>Fait passer le temps jusqu'à cette heure, aujourd'hui ou demain. Renvoie le nombre d'heures passées.</summary>
    public static double AvancerJusqua(float heure)
    {
        double h = Attente(heure);
        Avancer(h);
        return h;
    }

    /// <summary>Heures à attendre jusqu'à cette heure-là : (voulue − actuelle + 24) modulo 24.</summary>
    public static double Attente(float heure) => ((heure - (Total - Jour * 24d)) % 24d + 24d) % 24d;

    /// <summary>Règle l'horloge (sauvegarde, essais). N'envoie aucun événement.</summary>
    public static void Regler(int jour, float heure) => Total = jour * 24d + heure;

    private static void Ajouter(double heures)
    {
        int avant = Jour;
        Total += heures;
        for (int j = avant + 1; j <= Jour; j++) NouveauJour?.Invoke(j);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Vider() { NouveauJour = null; Saute = null; Total = Depart; Vitesse = 24f; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Lancer()
    {
        var g = new GameObject("Heure du jeu");
        UnityEngine.Object.DontDestroyOnLoad(g);
        g.AddComponent<Battement>();
    }

    [DefaultExecutionOrder(-1000)]
    private class Battement : MonoBehaviour { private void Update() => Ajouter(Time.deltaTime * Vitesse / 3600d); }
}
