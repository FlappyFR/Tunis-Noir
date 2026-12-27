using System;
using System.Collections.Generic;
using UnityEngine;

[Flags] public enum Moments { Aucun = 0, Matin = 1, Jour = 2, Soir = 4, Nuit = 8, Tous = 15 }
[Flags] public enum JoursDeSemaine { Aucun = 0, Lundi = 1, Mardi = 2, Mercredi = 4, Jeudi = 8, Vendredi = 16, Samedi = 32, Dimanche = 64, Tous = 127 }

/// <summary>
/// Quand une mission peut commencer : moments, jours, et météo si besoin (docs/TELEPHONE.md, partie 13). Aucun système de mission n'existe encore :
/// il lira Ouvert, Raison et FermeEnCours. Hors créneau, le point de départ reste visible, avec la raison.
/// </summary>
[Serializable]
public class CreneauMission
{
    public Moments moments = Moments.Tous;
    public JoursDeSemaine jours = JoursDeSemaine.Tous;
    [Tooltip("Commencée à temps, elle s'arrête quand même à la fin du créneau. D'habitude : non.")] public bool sArreteALaFin;
    /// <summary>Temps qu'il doit faire (branché sur Meteo). null = peu importe.</summary>
    [NonSerialized] public Func<bool> meteo;
    /// <summary>« Par temps de pluie seulement ».</summary>
    [NonSerialized] public string raisonMeteo = "";

    /// <summary>Peut-elle commencer à cette heure ? (voir HeureJeu.Total)</summary>
    public bool OuvertA(double total)
    {
        int jour = (int)Math.Floor(total / 24d);
        float heure = (float)(total - jour * 24d);
        // La nuit de vendredi à samedi appartient à vendredi, même à 3 h du matin
        int soir = heure < 6f ? jour - 1 : jour;
        return (moments & De(HeureJeu.MomentDe(heure))) != 0 && (jours & Du(soir)) != 0;
    }

    public bool Ouvert => OuvertA(HeureJeu.Total) && (meteo == null || meteo());

    /// <summary>Pourquoi elle ne peut pas commencer. Vide : elle peut.</summary>
    public string Raison
    {
        get
        {
            if (Ouvert) return "";
            if (OuvertA(HeureJeu.Total)) return raisonMeteo;
            string quand = moments == Moments.Tous ? "" : Lister(moments);
            string quels = jours == JoursDeSemaine.Tous ? "" : Lister(jours);
            string tout = quand != "" && quels != "" ? quels + ", " + quand : quels + quand;
            return tout == "" ? "" : char.ToUpper(tout[0]) + tout.Substring(1) + " seulement";
        }
    }

    /// <summary>Une mission commencée doit-elle s'arrêter maintenant ? Jamais, sauf si c'est voulu.</summary>
    public bool FermeEnCours => sArreteALaFin && !OuvertA(HeureJeu.Total);

    private static readonly float[] bords = { 0f, 6f, 11f, 18f, 22f };
    /// <summary>Prochaine heure où elle ouvre, à partir de celle-ci. -1 : jamais.</summary>
    public double ProchaineOuverture(double depuis)
    {
        if (OuvertA(depuis)) return depuis;
        int jour = (int)Math.Floor(depuis / 24d);
        for (int j = jour; j < jour + 9; j++)
            foreach (float b in bords) { double t = j * 24d + b; if (t > depuis && OuvertA(t)) return t; }
        return -1d;
    }

    private static Moments De(MomentDuJour m) => m switch { MomentDuJour.Matin => Moments.Matin, MomentDuJour.Jour => Moments.Jour, MomentDuJour.Soir => Moments.Soir, _ => Moments.Nuit };
    private static JoursDeSemaine Du(int jour) => (JoursDeSemaine)(1 << ((((int)Calendrier.Date(jour).DayOfWeek) + 6) % 7));

    private static string Lister(Moments m) => Joindre(m, (Moments.Matin, "le matin"), (Moments.Jour, "la journée"), (Moments.Soir, "le soir"), (Moments.Nuit, "la nuit"));
    private static string Lister(JoursDeSemaine j) => Joindre(j, (JoursDeSemaine.Lundi, "lundi"), (JoursDeSemaine.Mardi, "mardi"), (JoursDeSemaine.Mercredi, "mercredi"), (JoursDeSemaine.Jeudi, "jeudi"), (JoursDeSemaine.Vendredi, "vendredi"), (JoursDeSemaine.Samedi, "samedi"), (JoursDeSemaine.Dimanche, "dimanche"));
    private static string Joindre<T>(T valeur, params (T quoi, string nom)[] noms) where T : Enum
    {
        var l = new List<string>();
        foreach (var (q, n) in noms) if (valeur.HasFlag(q)) l.Add(n);
        return l.Count <= 1 ? string.Concat(l) : string.Join(", ", l.GetRange(0, l.Count - 1)) + " ou " + l[l.Count - 1];
    }

    // ------------------------------------------------------------------
    // Les missions qui attendent leur moment : Réveil les propose en premier
    // ------------------------------------------------------------------

    /// <summary>Une mission acceptée qui attend son heure.</summary>
    public sealed class Attendue { public string phrase; public CreneauMission creneau; }
    private static readonly List<Attendue> attendues = new List<Attendue>();
    public static IReadOnlyList<Attendue> Attendues => attendues;
    /// <summary>phrase : « Rendez-vous au port ». Rappeler avec Oublier quand elle commence ou s'annule.</summary>
    public static Attendue Attendre(string phrase, CreneauMission creneau) { var a = new Attendue { phrase = phrase, creneau = creneau }; attendues.Add(a); return a; }
    public static void Oublier(Attendue a) => attendues.Remove(a);
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() => attendues.Clear();
}
