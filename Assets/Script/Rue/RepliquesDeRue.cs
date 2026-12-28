using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Les petites phrases de la rue, rangées par sujet. La même ne revient pas avant dix minutes ; s'il n'en reste aucune, on se tait.
/// {0} : le nom que cette personne donne au joueur. Textes provisoires, à réécrire par l'équipe.
/// </summary>
public static class RepliquesDeRue
{
    private static readonly Dictionary<string, string[]> phrases = new Dictionary<string, string[]>
    {
        ["politesse"] = new[] { "Bonjour {0}.", "Salut {0}.", "Ça va, {0} ?", "Bonne journée {0}." },
        ["grand salut"] = new[] { "Ahla {0} ! Ça fait plaisir.", "{0} ! Labes ?", "Ya marhba, {0} !", "Regarde qui passe ! Ça va, {0} ?" },
        ["poli"] = new[] { "Bonjour, {0}. Tout va bien.", "Mes respects, {0}." },
        ["yeux baisses"] = new[] { "Bonjour…", "…bonjour, {0}." },
        ["appel"] = new[] { "Hé, {0} ! Viens là deux minutes !", "{0} ! Attends-moi !" },
        ["premier"] = new[] { "Ah, bonjour !", "Salut, salut.", "Bonjour à toi." },
        ["ignore"] = new[] { "T'as pris la grosse tête ?", "Oh, je te parle, {0} !" },
        ["absence"] = new[] { "T'étais passé où, {0} ?", "Ça fait des jours qu'on t'a pas vu, {0}." },
        ["blessure"] = new[] { "Qu'est-ce qui t'est arrivé, {0} ? Tu saignes.", "T'as une sale tête, {0}. Va te faire soigner." },
        ["voiture"] = new[] { "C'est à toi, ça ? T'as changé de voiture !", "Attends… c'est toi, {0} ? Belle machine." },
        ["coupe"] = new[] { "T'es passé chez le coiffeur, toi.", "Ça te va bien, cette coupe." },
        ["passager"] = new[] { "C'est qui, avec toi ?", "T'es bien accompagné, {0}." },
        ["previent"] = new[] { "Fais attention, {0}. Quelqu'un te cherchait ce matin.", "Deux types ont posé des questions sur toi, {0}." },
        ["discute"] = new[] { "Le quartier change, tu trouves pas ?", "Mon fils passe le bac cette année. Je dors plus.", "Ils ont encore coupé l'eau hier soir.", "Tu manges, au moins ? T'as maigri.", "T'as vu le match ? Une honte.", "Passe à la maison un de ces jours." },
        ["au revoir"] = new[] { "Allez, je te retiens pas. Bonne route, {0}.", "Vas-y, vas-y. On se voit demain." },
        ["bavarder"] = new[] { "Doucement, doucement. Et toi ?", "On fait aller. Le travail, toujours le travail.", "Il fait bon aujourd'hui, non ?", "Rien de neuf, et tant mieux." },
        ["pas assez"] = new[] { "Tu me paieras demain, va.", "T'as pas la monnaie ? Laisse, c'est pas grave." },
    };

    private static readonly Dictionary<string, double> dites = new Dictionary<string, double>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] public static void Oublier() => dites.Clear();

    /// <summary>Le temps du jeu en secondes réelles : un saut dans le temps compte aussi.</summary>
    public static double Horloge => HeureJeu.Total * 150d; // une heure de jeu = 150 s

    /// <summary>D'autres sujets, propres à un métier ou à une mission.</summary>
    public static void Apprendre(string sujet, params string[] textes) => phrases[sujet] = textes;

    /// <summary>Une phrase de ce sujet qu'on n'a pas entendue depuis longtemps, ou null.</summary>
    public static string Choisir(string sujet, string nom)
    {
        if (!phrases.TryGetValue(sujet, out var l) || l.Length == 0) return null;
        for (int i = 0, k = Random.Range(0, l.Length); i < l.Length; i++, k = (k + 1) % l.Length)
        {
            if (dites.TryGetValue(l[k], out double quand) && Horloge >= quand && Horloge - quand < ReglagesRue.ParDefaut.memePhrase) continue;
            dites[l[k]] = Horloge;
            return Dire(l[k], nom);
        }
        return null;
    }

    /// <summary>Remplace le nom, et remet la majuscule au début d'une phrase.</summary>
    public static string Dire(string phrase, string nom)
    {
        string s = phrase.Replace("{0}", nom);
        return s.Length > 0 && phrase.StartsWith("{0}") ? char.ToUpper(s[0]) + s.Substring(1) : s;
    }
}
