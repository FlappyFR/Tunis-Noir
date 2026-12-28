using System;

/// <summary>La saison, décidée par l'histoire.</summary>
public enum Saison { Hiver, Printemps, Ete, Automne }

/// <summary>Les dates du jeu, à partir de HeureJeu : le jour 1 est un lundi d'octobre. L'année n'est jamais affichée.</summary>
public static class Calendrier
{
    private static readonly DateTime Depart = new DateTime(2029, 10, 15);
    private static readonly string[] jours = { "dimanche", "lundi", "mardi", "mercredi", "jeudi", "vendredi", "samedi" };
    private static readonly string[] mois = { "janvier", "février", "mars", "avril", "mai", "juin", "juillet", "août", "septembre", "octobre", "novembre", "décembre" };

    public static DateTime Date(int jour) => Depart.AddDays(jour - 1);
    /// <summary>0 = dimanche.</summary>
    public static int JourDeSemaine(int jour) => (int)Date(jour).DayOfWeek;
    public static string NomDuJour(int jour) => jours[JourDeSemaine(jour)];
    /// <summary>« 15 octobre ».</summary>
    public static string Court(int jour) { var d = Date(jour); return $"{(d.Day == 1 ? "1er" : d.Day.ToString())} {mois[d.Month - 1]}"; }
    /// <summary>« Lundi 15 octobre ».</summary>
    public static string Long(int jour) { string s = $"{NomDuJour(jour)} {Court(jour)}"; return char.ToUpper(s[0]) + s.Substring(1); }
    public static string Aujourdhui => Long(HeureJeu.Jour);

    /// <summary>« 14:05 » aujourd'hui, « hier », « mardi », puis « 15 octobre ».</summary>
    public static string Relatif(double total)
    {
        int jour = (int)Math.Floor(total / 24d), ecart = HeureJeu.Jour - jour;
        return ecart <= 0 ? HeureJeu.Ecrire((float)(total - jour * 24d)) : ecart == 1 ? "hier" : ecart < 7 ? NomDuJour(jour) : Court(jour);
    }

    /// <summary>La saison ne suit pas la date : c'est l'histoire qui en décide (Climat.ChangerSaison).</summary>
    public static Saison SaisonDe(int jour) => Climat.SaisonDu(jour);
}
