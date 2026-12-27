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

    // ------------------------------------------------------------------
    // Ce qui est prévu à une heure précise
    // ------------------------------------------------------------------

    /// <summary>Quelque chose de prévu à une heure du jeu. Arrive à l'heure exacte, que le temps coule, défile ou saute.</summary>
    public sealed class RendezVous
    {
        public double Quand { get; internal set; }
        /// <summary>Ce que c'est, pour le joueur. Vide = discret : n'arrête pas une attente.</summary>
        public string Quoi { get; internal set; }
        public bool Prevu { get; internal set; }
        internal Action fait;
        internal long numero;
    }

    private static readonly System.Collections.Generic.List<RendezVous> agenda = new System.Collections.Generic.List<RendezVous>();
    private static long numeros;
    /// <summary>Quelque chose que le joueur ne doit pas rater vient d'arriver (un appel, un rappel) : arrête une attente.</summary>
    public static event Action<RendezVous> Arrive;

    /// <summary>Prévoit une action à cette heure (voir Total). quoi : à remplir si une attente doit s'arrêter à ce moment-là.</summary>
    public static RendezVous Prevoir(double quand, Action fait, string quoi = null)
    {
        var r = new RendezVous { Quand = Math.Max(quand, Total), Quoi = quoi, fait = fait, Prevu = true, numero = numeros++ };
        int i = agenda.Count;
        while (i > 0 && agenda[i - 1].Quand > r.Quand) i--;
        agenda.Insert(i, r);
        return r;
    }

    public static void Annuler(RendezVous r)
    {
        if (r == null || !r.Prevu) return;
        r.Prevu = false;
        agenda.Remove(r);
    }

    // Tout se passe dans l'ordre et à l'heure juste, quelle que soit la taille du pas. arreter : ne dépasse pas ce qui interrompt une attente.
    private static bool Ajouter(double heures, bool arreter = false)
    {
        double fin = Total + heures;
        for (int garde = 0; garde < 100000; garde++)
        {
            double minuit = (Jour + 1) * 24d;
            var r = agenda.Count > 0 ? agenda[0] : null;
            if (r != null && r.Quand <= fin && r.Quand < minuit)
            {
                agenda.RemoveAt(0);
                r.Prevu = false;
                Total = Math.Max(Total, r.Quand);
                try { r.fait?.Invoke(); } catch (Exception e) { Debug.LogException(e); }
                if (string.IsNullOrEmpty(r.Quoi)) continue;
                Arrive?.Invoke(r);
                if (arreter) return true;
            }
            else if (minuit <= fin) { Total = minuit; NouveauJour?.Invoke(Jour); }
            else break;
        }
        Total = Math.Max(Total, fin);
        return false;
    }

    /// <summary>Fait défiler le temps petit à petit (réveil). Renvoie vrai si quelque chose l'a arrêté, pile à l'heure prévue.</summary>
    public static bool Defiler(double heures) => heures > 0d && Ajouter(heures, true);
    /// <summary>Fin d'un défilement : ce qui vit en secondes réelles rattrape le temps passé.</summary>
    public static void FinDuDefilement(double heures) { if (heures > 0d) Saute?.Invoke(heures); }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Vider() { NouveauJour = null; Saute = null; Arrive = null; agenda.Clear(); numeros = 0; Total = Depart; Vitesse = 24f; }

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
