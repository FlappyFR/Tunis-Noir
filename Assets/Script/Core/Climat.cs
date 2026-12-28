using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Le temps à une heure précise, comme le dit le téléphone.</summary>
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
/// Le temps prévu à Tunis, à n'importe quelle heure : le téléphone, les missions, les marchands (docs/TELEPHONE.md, partie 10 ; docs/METEO.md, partie 1).
/// Tout vient du CalendrierMeteo et de l'heure : attendre ou laisser tourner donne donc exactement le même ciel. Le temps qu'on vit vraiment, avec les missions, est dans Meteo.
/// </summary>
public static class Climat
{
    /// <summary>Ce qui arrive, et à quelle heure (voir HeureJeu.Total). Trois heures avant.</summary>
    public static event Action<Evenement> Alerte;
    /// <summary>Heures de jeu entre l'alerte et l'événement.</summary>
    public const float Avance = 3f;
    /// <summary>Essais : que du beau temps, sauf les jours imposés.</summary>
    public static bool ToujoursCalme { get; set; }

    public enum Genre { Canicule, Orage, Deluge, VentDeSable, MerAgitee }
    public readonly struct Evenement
    {
        public readonly Genre Quoi;
        public readonly double Debut, Fin;
        public Evenement(Genre quoi, double debut, double fin) => (Quoi, Debut, Fin) = (quoi, debut, fin);
    }

    private static CalendrierMeteo calendrier;
    private static HeureJeu.RendezVous prochaine;
    private static ReglagesMeteo R => ReglagesMeteo.ParDefaut;
    public static CalendrierMeteo Calendrier => calendrier ??= new CalendrierMeteo(R.Regles(), new CalendrierMeteo.Donnees { graine = EtatTelephone.Actuel.graine });

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() { calendrier = null; Alerte = null; prochaine = null; ToujoursCalme = false; morceaux.Clear(); }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
    private static void Brancher()
    {
        EtatTelephone.AvantDEnregistrer += () => EtatTelephone.Actuel.Ecrire("calendrier meteo", Calendrier.D);
        EtatTelephone.Charge += Relire;
        HeureJeu.NouveauJour += Jour1;
        Relire();
    }
    private static void Relire()
    {
        var d = EtatTelephone.Actuel.Lire<CalendrierMeteo.Donnees>("calendrier meteo");
        if (d.graine == 0) d.graine = EtatTelephone.Actuel.graine;
        calendrier = new CalendrierMeteo(R.Regles(), d);
        Oublier();
        Recaler();
    }

    private static void Jour1(int jour)
    {
        Calendrier.Aujourdhui(jour);
        // Après la fin de l'histoire, les saisons se suivent toutes seules
        var d = Calendrier.D;
        if (d.histoireFinie && jour * 24d - (d.passages.Count > 0 ? d.passages[^1].debut - 48d : d.premierJour * 24d) >= R.dureeApresLHistoire * 24d) ChangerSaison((Saison)(((int)d.saison + 1) % 4), "les saisons se suivent");
        Oublier();
    }

    // ------------------------------------------------------------------
    // Les saisons et les jours choisis par l'histoire
    // ------------------------------------------------------------------

    /// <summary>Seule façon de changer de saison. Les gens le disent avant le ciel : aujourd'hui et demain ne changent pas.</summary>
    public static void ChangerSaison(Saison saison, string raison) { Calendrier.ChangerSaison(HeureJeu.Jour, saison, raison); Oublier(); Recaler(); }
    /// <summary>L'histoire est terminée : les saisons se suivent tous les dix jours.</summary>
    public static void HistoireTerminee() => Calendrier.D.histoireFinie = true;
    public static Saison SaisonDu(int jour) => Calendrier.SaisonDu(jour);
    private static double[] jourDeLAnnee;
    /// <summary>Jour de l'année, de 1 à 365 : la place du soleil suit la saison de l'histoire.</summary>
    public static int JourDeLAnnee(int jour) => (((int)Math.Round(Calendrier.Glisser(jour * 24d + 12d, jourDeLAnnee ??= Array.ConvertAll(R.jourDeLAnnee, x => (double)x), 365d)) - 1) % 365 + 365) % 365 + 1;

    /// <summary>Le ciel dominant de ce jour-là. Le vrai, pas la prévision.</summary>
    public static Ciel CielDu(int jour) => Journal(jour).ciel;
    private static CalendrierMeteo.JourMeteo Journal(int jour)
    {
        if (ToujoursCalme) { foreach (var x in Calendrier.D.imposes) if (x.jour == jour) return x; return new CalendrierMeteo.JourMeteo { jour = jour, ciel = Ciel.GrandSoleil }; }
        return Calendrier.Jour(jour);
    }

    /// <summary>Une mission ou un essai décide du temps d'un jour. Sauvegardé. debut et duree en heures : -1 = tirés au sort.</summary>
    public static void Imposer(int jour, Ciel ciel, float debut = -1f, float duree = -1f) { Calendrier.Imposer(jour, ciel, debut, duree); Oublier(); Recaler(); }

    // ------------------------------------------------------------------
    // Le temps à une heure précise
    // ------------------------------------------------------------------

    private static readonly Dictionary<int, List<CalendrierMeteo.Morceau>> morceaux = new Dictionary<int, List<CalendrierMeteo.Morceau>>();
    /// <summary>À appeler si le calendrier est changé à la main.</summary>
    public static void Oublier() => morceaux.Clear();
    private static List<CalendrierMeteo.Morceau> Morceaux(int jour)
    {
        if (morceaux.TryGetValue(jour, out var l)) return l;
        if (morceaux.Count > 200) morceaux.Clear();
        return morceaux[jour] = ToujoursCalme && !Calendrier.D.imposes.Exists(x => x.jour == jour) ? new List<CalendrierMeteo.Morceau> { new CalendrierMeteo.Morceau { debut = jour * 24d, ciel = Ciel.GrandSoleil } } : Calendrier.Morceaux(jour);
    }

    // Le vent garde à peu près sa direction dans la journée ; le chéhili vient toujours du sud
    private static float Direction(Ciel c, int jour) => c == Ciel.VentDeSable ? 180f + (Hasard.De("chehili", jour) - 0.5f) * 40f : Hasard.De("direction", jour) * 360f;

    private static EtatMeteo Vise(CalendrierMeteo.Morceau m, double total) => FicheMeteo.De(m.ciel).Etat(Direction(m.ciel, (int)Math.Floor(m.debut / 24d)), total);

    /// <summary>Heures de jeu que dure un passage, dans un sens comme dans l'autre : 60 s, 90 s pour un orage, 120 s pour le sable.</summary>
    public static double DureeDuPassage(Ciel de, Ciel vers) => Mathf.Max(60f, Mathf.Max(FicheMeteo.De(de).passage, FicheMeteo.De(vers).passage)) / 150d;

    private static EtatMeteo SansSaison(double total, int profondeur = 0)
    {
        int jour = (int)Math.Floor(total / 24d);
        var l = Morceaux(jour);
        int i = l.Count - 1;
        while (i > 0 && l[i].debut > total) i--;
        var m = l[i];
        CalendrierMeteo.Morceau avant;
        if (i > 0) avant = l[i - 1]; else { var hier = Morceaux(jour - 1); avant = hier[^1]; }
        var vise = Vise(m, total);
        double p = (total - m.debut) / DureeDuPassage(avant.ciel, m.ciel);
        if (p >= 1d) return vise;
        // Le passage part de l'état où on était vraiment, même si le précédent n'était pas fini
        var depart = profondeur < 4 ? SansSaison(m.debut - 0.0001d, profondeur + 1) : Vise(avant, total);
        return EtatMeteo.Entre(depart, vise, (float)p);
    }

    /// <summary>Toutes les valeurs du temps prévu à ce moment-là (voir HeureJeu.Total).</summary>
    public static EtatMeteo Etat(double total)
    {
        var e = SansSaison(total);
        e.temperature += DeSaison(total);
        return e;
    }

    private static double[] minimums, maximums;
    /// <summary>Température de la saison à cette heure, sans l'effet du temps qu'il fait.</summary>
    public static float DeSaison(double total)
    {
        minimums ??= Array.ConvertAll(R.temperatures, x => (double)x.x); maximums ??= Array.ConvertAll(R.temperatures, x => (double)x.y);
        return Courbe((float)Calendrier.Glisser(total, minimums), (float)Calendrier.Glisser(total, maximums), (float)(total - Math.Floor(total / 24d) * 24d));
    }
    /// <summary>Minimum à 6 h, maximum à 15 h.</summary>
    public static float Courbe(float min, float max, float heure)
    {
        float c = heure >= 6f && heure <= 15f ? 0.5f - 0.5f * Mathf.Cos(Mathf.PI * (heure - 6f) / 9f) : 0.5f + 0.5f * Mathf.Cos(Mathf.PI * Mathf.Repeat(heure - 15f, 24f) / 15f);
        return min + (max - min) * c;
    }

    public static Mer MerPour(float vent) => vent < 9f ? Mer.Calme : vent < 18f ? Mer.Belle : vent < 32f ? Mer.PeuAgitee : vent < 55f ? Mer.Agitee : Mer.Forte;
    public static Releve A(double total) => Relever(Etat(total));
    public static Releve Relever(in EtatMeteo e) => new Releve { ciel = e.ciel, temperature = e.temperature, ressenti = e.Ressenti, vent = e.vent, humidite = e.humidite / 100f, mer = MerPour(e.vent) };
    public static Releve Maintenant => Relever(Meteo.Present);

    public static Journee Jour(int jour)
    {
        var j = new Journee { jour = jour, ciel = CielDu(jour), minimum = 99f, maximum = -99f };
        for (int h = 0; h < 24; h += 3) { var e = Etat(jour * 24d + h); (j.minimum, j.maximum, j.vent) = (Mathf.Min(j.minimum, e.temperature), Mathf.Max(j.maximum, e.temperature), Mathf.Max(j.vent, e.vent)); }
        return j;
    }

    // ------------------------------------------------------------------
    // Les prévisions : 95, 85, 75, 65 et 55 % de chances d'être justes
    // ------------------------------------------------------------------

    private static readonly float[] justesse = { 0.95f, 0.85f, 0.75f, 0.65f, 0.55f };

    /// <summary>Ce qu'on annonce, depuis ce jour, pour dans « dans » jours (0 à 4). Fausse, elle se trompe d'un cran. C'est la prévision qui se trompe, jamais le ciel.</summary>
    public static Journee Prevision(int depuis, int dans)
    {
        dans = Mathf.Clamp(dans, 0, 4);
        var j = Jour(depuis + dans);
        if (Hasard.De("prevision", j.jour, dans) < justesse[dans]) return j;
        bool haut = Hasard.De("prevision cote", j.jour, dans) < 0.5f;
        j.ciel = Voisin(j.ciel, haut, SaisonDu(j.jour));
        float e = (haut ? 1f : -1f) * (1f + dans * 0.5f);
        (j.minimum, j.maximum) = (j.minimum + e, j.maximum + e);
        return j;
    }

    /// <summary>Le cran d'à côté. Un orage devient de la pluie, jamais un ciel bleu.</summary>
    public static Ciel Voisin(Ciel c, bool haut, Saison s) => c switch
    {
        Ciel.Canicule => Ciel.GrandSoleil,
        Ciel.GrandSoleil => haut && s == Saison.Ete ? Ciel.Canicule : Ciel.Nuageux,
        Ciel.Nuageux => haut ? Ciel.Couvert : Ciel.GrandSoleil,
        Ciel.Couvert => haut ? Ciel.PluieFine : Ciel.Nuageux,
        Ciel.PluieFine => haut ? Ciel.Pluie : Ciel.Couvert,
        Ciel.Pluie => haut ? Ciel.Orage : Ciel.PluieFine,
        Ciel.Orage => Ciel.Pluie,
        Ciel.Deluge => Ciel.Orage,
        Ciel.VentDeSable => haut ? Ciel.VentFort : Ciel.Nuageux,
        Ciel.Neige => Ciel.PluieFine,
        _ => haut ? Ciel.Couvert : Ciel.Nuageux, // brume, vent fort
    };

    // ------------------------------------------------------------------
    // Les alertes
    // ------------------------------------------------------------------

    /// <summary>L'événement de ce jour, s'il y en a un. Une journée n'en a jamais deux ; une canicule de deux jours n'en fait qu'un.</summary>
    public static Evenement? EvenementDu(int jour)
    {
        var j = Journal(jour);
        double a = jour * 24d + j.debut;
        switch (j.ciel)
        {
            case Ciel.Canicule:
                int de = jour, fin = jour;
                while (jour - de < 6 && CielDu(de - 1) == Ciel.Canicule) de--;
                while (fin - jour < 6 && CielDu(fin + 1) == Ciel.Canicule) fin++;
                return new Evenement(Genre.Canicule, de * 24d + 11d, fin * 24d + 19d);
            case Ciel.Orage: return new Evenement(Genre.Orage, a, a + j.duree);
            case Ciel.Deluge: return new Evenement(Genre.Deluge, a, a + j.duree);
            case Ciel.VentDeSable: return new Evenement(Genre.VentDeSable, a, a + j.duree);
            case Ciel.VentFort: return new Evenement(Genre.MerAgitee, a, a + (j.duree > 0f ? j.duree : 24f));
        }
        return null;
    }

    /// <summary>Prévoit la prochaine alerte. À rappeler si l'heure est changée à la main.</summary>
    public static void Recaler()
    {
        HeureJeu.Annuler(prochaine);
        prochaine = null;
        double ici = HeureJeu.Total;
        for (int j = HeureJeu.Jour; j < HeureJeu.Jour + CalendrierMeteo.DAvance; j++)
        {
            var e = EvenementDu(j);
            if (e == null || e.Value.Debut - Avance <= ici) continue;
            var a = e.Value;
            prochaine = HeureJeu.Prevoir(a.Debut - Avance, () => { prochaine = null; Alerte?.Invoke(a); Recaler(); });
            return;
        }
        // Rien avant longtemps : on regardera plus tard
        prochaine = HeureJeu.Prevoir(ici + 24d * 2d, () => { prochaine = null; Recaler(); });
    }

    // ------------------------------------------------------------------
    // Des mots
    // ------------------------------------------------------------------

    public static string Nom(Ciel c) => FicheMeteo.De(c).nom;
    public static string Nom(Mer m) => m switch { Mer.Calme => "Calme", Mer.Belle => "Belle", Mer.PeuAgitee => "Peu agitée", Mer.Agitee => "Agitée", _ => "Forte" };
    public static string Nom(Genre g) => g switch { Genre.Canicule => "Canicule", Genre.Orage => "Orage", Genre.Deluge => "Déluge", Genre.VentDeSable => "Vent de sable", _ => "Mer agitée" };
}
