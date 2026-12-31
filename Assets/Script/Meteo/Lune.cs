using System;
using UnityEngine;

/// <summary>
/// L'âge de la lune (docs/CIEL.md, partie 3) : il avance avec HeureJeu et se sauvegarde. Une mission peut demander une pleine lune ou une nuit noire. Jamais affiché au joueur.
/// </summary>
public static class Lune
{
    // decalage : âge à l'heure zéro du jeu. voulu : ce qu'une mission attend, posé en plein jour
    [Serializable] private class Donnees { public double decalage = 8.0; public double voulu = -1.0; public string raison = ""; }
    private static Donnees d = new Donnees();
    private static double? imposee;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() { d = new Donnees(); imposee = null; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
    private static void Brancher()
    {
        EtatTelephone.AvantDEnregistrer += () => EtatTelephone.Actuel.Ecrire("lune", d);
        EtatTelephone.Charge += () => d = EtatTelephone.Actuel.Lire<Donnees>("lune");
        d = EtatTelephone.Actuel.Lire<Donnees>("lune");
    }

    private static double Reste(double x) => (x % Astres.Lunaison + Astres.Lunaison) % Astres.Lunaison;
    /// <summary>Jours depuis la nouvelle lune, de 0 à 29,5.</summary>
    public static double Age => AgeA(HeureJeu.Total);
    public static double AgeA(double total) => imposee ?? Reste(d.decalage + total / 24d);
    public static float PartEclairee => (float)Astres.PartEclairee(Age);
    /// <summary>L'étoile du berger brille à l'ouest un cycle de lune sur deux.</summary>
    public static bool Venus => ((long)Math.Floor((d.decalage + HeureJeu.Total / 24d) / Astres.Lunaison) & 1) == 0;

    /// <summary>Une mission a besoin de cette lune. Elle change en plein jour, quand personne ne la regarde.</summary>
    public static void Verrouiller(double age, string raison) => (d.voulu, d.raison) = (Reste(age), raison);
    /// <summary>Panneau et essais : cet âge, tout de suite, sans rien sauvegarder. null : la vraie lune.</summary>
    public static void Imposer(double? age) => imposee = age;

    /// <summary>À chaque image, par CielMeteo.</summary>
    internal static void Suivre(float hauteurSoleil)
    {
        if (d.voulu < 0.0 || hauteurSoleil < 20f) return;
        // À cet âge-là la nuit prochaine
        double soir = Math.Floor(HeureJeu.Total / 24d) * 24d + 23d;
        d.decalage = Reste(d.voulu - soir / 24d); d.voulu = -1.0;
    }
}
