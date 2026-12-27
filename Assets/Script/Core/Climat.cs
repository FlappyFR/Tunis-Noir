using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Le ciel, du plus sec au plus mouillé. Un cran d'écart = la case d'à côté. Le vent de sable est à part.</summary>
public enum Ciel { Canicule, GrandSoleil, Eclaircies, Nuages, Averses, Pluie, Orage, VentDeSable }

/// <summary>Le temps à une heure précise.</summary>
public struct Releve
{
    public Ciel ciel;
    /// <summary>Température et ressenti en degrés, vent en km/h, humidité de 0 à 1.</summary>
    public float temperature, ressenti, vent, humidite;
    public Mer mer;
}

public enum Mer { Calme, Belle, PeuAgitee, Agitee, Forte }

/// <summary>Une journée : ciel dominant, minimum de la nuit, maximum de l'après-midi.</summary>
public struct Journee { public int jour; public Ciel ciel; public float minimum, maximum, vent; }

/// <summary>
/// Le temps qu'il fait à Tunis, pour tous ceux qui veulent en parler : le téléphone, les missions, les marchands (docs/TELEPHONE.md, partie 10).
/// Des chiffres seulement : ni ciel, ni pluie à l'image. Tout se calcule depuis le jour et la graine de la partie : même partie, même jour, même temps.
/// Quand les effets visuels existeront : mettre VisibleDehors à vrai, et le corps du joueur réagira aussi (Meteo.Actuel).
/// </summary>
public static class Climat
{
    /// <summary>La pluie et la chaleur se voient à l'écran : les personnages peuvent y réagir. Faux tant que rien n'est dessiné.</summary>
    public static bool VisibleDehors { get; set; }
    /// <summary>Ce qui arrive, et à quelle heure (voir HeureJeu.Total). Trois heures avant.</summary>
    public static event Action<Evenement> Alerte;
    /// <summary>Heures de jeu entre l'alerte et l'événement.</summary>
    public const float Avance = 3f;

    public enum Genre { Canicule, Orage, VentDeSable, MerAgitee }
    public readonly struct Evenement
    {
        public readonly Genre Quoi;
        public readonly double Debut, Fin;
        public Evenement(Genre quoi, double debut, double fin) => (Quoi, Debut, Fin) = (quoi, debut, fin);
    }

    [Serializable] private class Donnees { public List<int> jours = new List<int>(); public List<Ciel> ciels = new List<Ciel>(); }
    private static Donnees d = new Donnees();
    private static HeureJeu.RendezVous prochaine;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() { d = new Donnees(); Alerte = null; prochaine = null; VisibleDehors = false; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
    private static void Brancher()
    {
        EtatTelephone.AvantDEnregistrer += () => EtatTelephone.Actuel.Ecrire("climat", d);
        EtatTelephone.Charge += Relire;
        Relire();
    }
    private static void Relire() { d = EtatTelephone.Actuel.Lire<Donnees>("climat"); Recaler(); }

    // ------------------------------------------------------------------
    // Le vrai temps
    // ------------------------------------------------------------------

    // Chances de chaque ciel, dans l'ordre de l'énumération
    private static readonly float[][] chances =
    {
        //          canicule soleil éclaircies nuages averses pluie orage sable
        new[] { 0f,    0.10f, 0.26f, 0.20f, 0.12f, 0.29f, 0.03f, 0f },    // hiver
        new[] { 0f,    0.45f, 0.20f, 0.10f, 0.20f, 0.02f, 0.01f, 0.02f }, // printemps
        new[] { 0.15f, 0.68f, 0.06f, 0f,    0f,    0f,    0.02f, 0.09f }, // été
        new[] { 0f,    0.28f, 0.25f, 0.17f, 0.12f, 0.04f, 0.14f, 0f },    // automne
    };
    // Nuit et jour de chaque saison, au milieu de la saison
    private static readonly Vector2[] saisons = { new Vector2(8f, 16f), new Vector2(12f, 22f), new Vector2(22f, 33f), new Vector2(16f, 26f) };

    /// <summary>Le ciel dominant de ce jour-là. Le vrai, pas la prévision.</summary>
    public static Ciel CielDu(int jour)
    {
        int i = d.jours.IndexOf(jour);
        if (i >= 0) return d.ciels[i];
        var c = chances[(int)Calendrier.SaisonDe(jour)];
        float t = Hasard.De("ciel", jour);
        for (int k = 0; k < c.Length; k++) { t -= c[k]; if (t < 0f) return (Ciel)k; }
        return Ciel.Eclaircies;
    }

    /// <summary>Une mission ou un essai décide du temps d'un jour. Sauvegardé.</summary>
    public static void Imposer(int jour, Ciel ciel)
    {
        int i = d.jours.IndexOf(jour);
        if (i >= 0) d.ciels[i] = ciel; else { d.jours.Add(jour); d.ciels.Add(ciel); }
        Recaler();
    }

    // Les saisons se suivent en douceur : on mélange les deux dont on est le plus proche
    private static Vector2 Normale(int jour)
    {
        var date = Calendrier.Date(jour);
        float m = date.Month - 1 + (date.Day - 1) / 31f; // 0 = 1er janvier ; le milieu de l'hiver est à 0,5
        float s = Mathf.Repeat((m - 0.5f) / 3f, 4f);
        int a = Mathf.FloorToInt(s) % 4;
        // Le cœur de chaque saison reste à sa valeur : le passage se fait surtout entre deux
        return Vector2.Lerp(saisons[a], saisons[(a + 1) % 4], Mathf.SmoothStep(0f, 1f, s - Mathf.Floor(s)));
    }

    private static float Minimum(int jour) => Mathf.Round((Normale(jour).x + (Hasard.De("nuit", jour) - 0.5f) * 5f + (CielDu(jour) == Ciel.Canicule ? 4f : 0f)) * 10f) / 10f;
    private static float Maximum(int jour)
    {
        float ecart = CielDu(jour) switch { Ciel.Canicule => 8.5f, Ciel.GrandSoleil => 0.8f, Ciel.Nuages => -1f, Ciel.Averses => -1.2f, Ciel.Pluie => -2f, Ciel.Orage => 0.5f, Ciel.VentDeSable => 3f, _ => 0f };
        return Mathf.Round(Mathf.Max(Normale(jour).y + ecart + (Hasard.De("journee", jour) - 0.5f) * 5f, Minimum(jour) + 3f) * 10f) / 10f;
    }
    // Vent moyen de la journée : l'hiver souffle plus
    private static float VentDu(int jour)
    {
        float v = 6f + 16f * Hasard.De("vent", jour);
        if (Calendrier.SaisonDe(jour) == Saison.Hiver) v = 10f + 34f * Mathf.Pow(Hasard.De("vent", jour), 1.5f);
        return CielDu(jour) switch { Ciel.VentDeSable => 38f + v * 0.5f, Ciel.Canicule => v * 0.5f, _ => v };
    }

    public static Journee Jour(int jour) => new Journee { jour = jour, ciel = CielDu(jour), minimum = Minimum(jour), maximum = Maximum(jour), vent = VentDu(jour) };

    // Quand ça commence, et combien de temps
    private static (float debut, float duree) Fenetre(int jour) => CielDu(jour) switch
    {
        Ciel.Canicule => (11f, 8f),
        Ciel.Orage => (13f + Hasard.Entier("orage", 6, jour), 2f + Hasard.Entier("orage duree", 2, jour)),
        Ciel.VentDeSable => (10f + Hasard.Entier("sable", 4, jour), 6f + Hasard.Entier("sable duree", 3, jour)),
        Ciel.Pluie => (4f + Hasard.Entier("pluie", 7, jour), 8f + Hasard.Entier("pluie duree", 5, jour)),
        Ciel.Averses => (9f + Hasard.Entier("averse", 6, jour), 3f),
        _ => (0f, 24f),
    };

    private static Ciel CielA(int jour, float h)
    {
        var c = CielDu(jour);
        var (debut, duree) = Fenetre(jour);
        bool dedans = h >= debut && h < debut + duree;
        switch (c)
        {
            case Ciel.Canicule: return dedans ? c : Ciel.GrandSoleil;
            case Ciel.VentDeSable: return dedans ? c : Ciel.Eclaircies;
            case Ciel.Orage: return dedans ? c : h >= debut - 2f && h < debut ? Ciel.Nuages : h >= debut + duree && h < debut + duree + 2f ? Ciel.Averses : Ciel.Eclaircies;
            case Ciel.Pluie: return dedans ? c : Ciel.Nuages;
            // Trois averses d'une heure, entre des éclaircies
            case Ciel.Averses: { float t = h - debut; return t >= 0f && t < 9f && (int)t % 4 == 0 ? c : (int)t % 4 == 3 ? Ciel.Nuages : Ciel.Eclaircies; }
            default: return c;
        }
    }

    /// <summary>Le vrai temps à ce moment-là (voir HeureJeu.Total).</summary>
    public static Releve A(double total)
    {
        int jour = (int)Math.Floor(total / 24d);
        float h = (float)(total - jour * 24d);
        // Minimum vers 5 h, maximum vers 15 h ; la soirée descend vers la nuit suivante
        float t = h < 5f ? Mathf.Lerp(Maximum(jour - 1), Minimum(jour), Descente((h + 9f) / 14f)) : h < 15f ? Mathf.Lerp(Minimum(jour), Maximum(jour), Mathf.SmoothStep(0f, 1f, (h - 5f) / 10f)) : Mathf.Lerp(Maximum(jour), Minimum(jour + 1), Descente((h - 15f) / 14f));
        var r = new Releve { ciel = CielA(jour, h) };
        // La brise de mer se lève l'après-midi et tombe la nuit
        float brise = 0.65f + 0.5f * Mathf.Clamp01(1f - Mathf.Abs(h - 15f) / 8f);
        var (debut, duree) = Fenetre(jour);
        r.vent = Mathf.Lerp(VentDu(jour - 1), VentDu(jour), h / 3f) * brise; // il change dans la nuit, pas à minuit pile
        if (r.ciel == Ciel.Orage) { r.vent = Mathf.Max(r.vent, 44f + 14f * Hasard.De("rafale", jour)); t -= 5f; }
        else if (CielDu(jour) == Ciel.Orage && h >= debut + duree) t -= Mathf.Lerp(5f, 0f, (h - debut - duree) / (24f - debut - duree)); // l'air reste frais jusqu'à minuit
        else if (CielDu(jour) == Ciel.VentDeSable && r.ciel != Ciel.VentDeSable) r.vent *= 0.5f;
        r.humidite = r.ciel switch { Ciel.Canicule => 0.25f, Ciel.VentDeSable => 0.18f, Ciel.GrandSoleil => 0.5f, Ciel.Eclaircies => 0.6f, Ciel.Nuages => 0.68f, _ => 0.88f };
        r.temperature = t;
        r.ressenti = Ressenti(t, r.vent, r.humidite);
        r.mer = r.vent < 10f ? Mer.Calme : r.vent < 18f ? Mer.Belle : r.vent < 28f ? Mer.PeuAgitee : r.vent < 45f ? Mer.Agitee : Mer.Forte;
        return r;
    }
    private static float Descente(float u) => 1f - Mathf.Pow(1f - Mathf.Clamp01(u), 1.7f);

    // Température ressentie : le vent refroidit, l'humidité pèse (formule de Steadman)
    private static float Ressenti(float t, float vent, float humidite) => t + 0.33f * (humidite * 6.105f * Mathf.Exp(17.27f * t / (237.7f + t))) - 0.7f * Mathf.Min(vent, 40f) / 3.6f * 0.6f - 4f;

    public static Releve Maintenant => A(HeureJeu.Total);

    // ------------------------------------------------------------------
    // Les prévisions : 95, 85, 75, 65 et 55 % de chances d'être justes
    // ------------------------------------------------------------------

    private static readonly float[] justesse = { 0.95f, 0.85f, 0.75f, 0.65f, 0.55f };

    /// <summary>Ce qu'on annonce, depuis ce jour, pour dans « dans » jours (0 à 4). Fausse, elle se trompe d'un cran.</summary>
    public static Journee Prevision(int depuis, int dans)
    {
        dans = Mathf.Clamp(dans, 0, 4);
        var j = Jour(depuis + dans);
        if (Hasard.De("prevision", j.jour, dans) < justesse[dans]) return j;
        bool haut = Hasard.De("prevision cote", j.jour, dans) < 0.5f;
        j.ciel = Voisin(j.ciel, haut, Calendrier.SaisonDe(j.jour));
        float e = (haut ? 1f : -1f) * (1f + dans * 0.5f);
        (j.minimum, j.maximum) = (j.minimum + e, j.maximum + e);
        return j;
    }

    /// <summary>Le cran d'à côté.</summary>
    public static Ciel Voisin(Ciel c, bool haut, Saison s) => c switch
    {
        Ciel.Canicule => Ciel.GrandSoleil,
        Ciel.VentDeSable => haut ? Ciel.GrandSoleil : Ciel.Nuages,
        Ciel.Orage => Ciel.Pluie,
        Ciel.GrandSoleil => haut && s == Saison.Ete ? Ciel.Canicule : Ciel.Eclaircies,
        _ => (Ciel)((int)c + (haut ? 1 : -1)),
    };

    // ------------------------------------------------------------------
    // Les alertes
    // ------------------------------------------------------------------

    /// <summary>L'événement de ce jour, s'il y en a un. Une journée n'en a jamais deux.</summary>
    public static Evenement? EvenementDu(int jour)
    {
        var (debut, duree) = Fenetre(jour);
        double a = jour * 24d + debut;
        switch (CielDu(jour))
        {
            case Ciel.Canicule: return new Evenement(Genre.Canicule, a, a + duree);
            case Ciel.Orage: return new Evenement(Genre.Orage, a, a + duree);
            case Ciel.VentDeSable: return new Evenement(Genre.VentDeSable, a, a + duree);
        }
        // La mer se lève quand le vent passe 28 km/h
        double premier = -1d, dernier = -1d;
        for (int h = 0; h < 24; h++) if (A(jour * 24d + h).mer >= Mer.Agitee) { if (premier < 0d) premier = jour * 24d + h; dernier = jour * 24d + h + 1; }
        return premier < 0d ? null : new Evenement(Genre.MerAgitee, premier, dernier);
    }

    /// <summary>Prévoit la prochaine alerte. À rappeler si l'heure est changée à la main.</summary>
    public static void Recaler()
    {
        HeureJeu.Annuler(prochaine);
        prochaine = null;
        double ici = HeureJeu.Total;
        for (int j = HeureJeu.Jour; j < HeureJeu.Jour + 40; j++)
        {
            var e = EvenementDu(j);
            if (e == null || e.Value.Debut - Avance <= ici) continue;
            // La mer déjà agitée la veille au soir : pas de deuxième alerte
            if (e.Value.Quoi == Genre.MerAgitee && EvenementDu(j - 1) is { Quoi: Genre.MerAgitee } hier && e.Value.Debut - hier.Fin < 6d) continue;
            var a = e.Value;
            prochaine = HeureJeu.Prevoir(a.Debut - Avance, () => { prochaine = null; Alerte?.Invoke(a); Recaler(); });
            return;
        }
        // Rien avant longtemps : on regardera plus tard
        prochaine = HeureJeu.Prevoir(ici + 24d * 30d, () => { prochaine = null; Recaler(); });
    }

    // ------------------------------------------------------------------
    // Des mots
    // ------------------------------------------------------------------

    public static string Nom(Ciel c) => c switch
    {
        Ciel.Canicule => "Canicule", Ciel.GrandSoleil => "Grand soleil", Ciel.Eclaircies => "Éclaircies", Ciel.Nuages => "Nuages", Ciel.Averses => "Averses",
        Ciel.Pluie => "Pluie", Ciel.Orage => "Orage", _ => "Vent de sable",
    };
    public static string Nom(Mer m) => m switch { Mer.Calme => "Calme", Mer.Belle => "Belle", Mer.PeuAgitee => "Peu agitée", Mer.Agitee => "Agitée", _ => "Forte" };
    public static string Nom(Genre g) => g switch { Genre.Canicule => "Canicule", Genre.Orage => "Orage", Genre.VentDeSable => "Vent de sable", _ => "Mer agitée" };

    /// <summary>Pour le corps du joueur, seulement quand le temps se voit.</summary>
    internal static void AppliquerAuCorps()
    {
        if (!VisibleDehors) return;
        var r = Maintenant;
        Meteo.Actuel = r.ciel switch { Ciel.Averses or Ciel.Pluie or Ciel.Orage => Temps.Pluie, Ciel.Canicule => Temps.Canicule, Ciel.GrandSoleil => Temps.Soleil, _ => Temps.Doux };
    }
}
