using System;
using UnityEngine;

/// <summary>Ce que le corps du joueur en retient : voir CorpsEtMeteo.</summary>
public enum Temps { Doux, Soleil, Canicule, Pluie }

/// <summary>
/// Le temps qu'il fait vraiment, maintenant (docs/METEO.md). Une cause, dix effets : la route, les gens, les sons et la police lisent tous Meteo.Etat, et lisent des valeurs, jamais le nom du temps.
/// Il suit Climat (le calendrier), sauf quand une mission l'a verrouillé.
/// </summary>
public static class Meteo
{
    /// <summary>Faux : un beau temps neutre pour tout le monde, comme avant la météo. Les essais des autres systèmes le coupent.</summary>
    public static bool Actif { get => actif; set { if (value == actif) return; actif = value; if (!value) { Etat = Neutre; coupee = true; Actuel = Temps.Doux; } } }
    private static bool actif = true;
    public static EtatMeteo Etat { get; private set; } = Neutre;
    /// <summary>Le temps change de nom. Les gros systèmes lisent plutôt Etat à chaque instant.</summary>
    public static event Action<EtatMeteo> MeteoChangee;

    private static Temps actuel;
    public static event Action<Temps> Change;
    public static Temps Actuel { get => actuel; set { if (value == actuel) return; actuel = value; Change?.Invoke(value); } }

    [Serializable] private class Verrou { public bool pris, libere; public Ciel ciel; public string raison; public double debut; public EtatMeteo depart; }
    private static Verrou verrou = new Verrou();
    private static bool coupee;

    /// <summary>Le beau temps d'avant la météo.</summary>
    public static EtatMeteo Neutre => FicheNeutre();
    private static EtatMeteo FicheNeutre() => new EtatMeteo { ciel = Ciel.GrandSoleil, de = Ciel.GrandSoleil, vers = Ciel.GrandSoleil, passage = 1f, nuages = 5f, vent = 10f, direction = 90f, temperature = 24f, humidite = 50f, visibilite = 10000f, lumiere = 1f, pietons = 1f, voitures = 1f, vue = 1f, ouie = 1f };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Vider() { actuel = Temps.Doux; Change = null; MeteoChangee = null; actif = true; Etat = Neutre; verrou = new Verrou(); coupee = false; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
    private static void Brancher()
    {
        EtatTelephone.AvantDEnregistrer += () => EtatTelephone.Actuel.Ecrire("meteo", verrou);
        EtatTelephone.Charge += () => verrou = EtatTelephone.Actuel.Lire<Verrou>("meteo");
        verrou = EtatTelephone.Actuel.Lire<Verrou>("meteo");
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Lancer()
    {
        var g = new GameObject("Météo");
        UnityEngine.Object.DontDestroyOnLoad(g);
        g.AddComponent<Battement>();
    }

    // ------------------------------------------------------------------
    // Missions
    // ------------------------------------------------------------------

    public static bool Verrouillee => verrou.pris && !verrou.libere;
    public static string RaisonDuVerrou => Verrouillee ? verrou.raison : "";

    /// <summary>Une mission a besoin de ce temps : il arrive en 60 s et reste jusqu'à LibererMeteo.</summary>
    public static void VerrouillerMeteo(Ciel ciel, string raison) => verrou = new Verrou { depart = A(HeureJeu.Total), pris = true, ciel = ciel, raison = raison, debut = HeureJeu.Total };
    /// <summary>Rend la main au calendrier, en 60 s aussi.</summary>
    public static void LibererMeteo() { if (Verrouillee) verrou = new Verrou { depart = A(HeureJeu.Total), pris = true, libere = true, ciel = verrou.ciel, debut = HeureJeu.Total }; }

    /// <summary>Le temps qu'il fait à cette heure-là, verrou compris.</summary>
    public static EtatMeteo A(double total) => Verrouillee && total >= verrou.debut ? SansNeige(total) : NuitDeNeige.Appliquer(total, SansNeige(total));
    private static EtatMeteo SansNeige(double total)
    {
        var e = Climat.Etat(total);
        if (!verrou.pris || total < verrou.debut) return e;
        double p = (total - verrou.debut) / Climat.DureeDuPassage(verrou.depart.ciel, verrou.libere ? e.ciel : verrou.ciel);
        if (verrou.libere) { if (p >= 1d) return e; }
        else { float saison = Climat.DeSaison(total); e = FicheMeteo.De(verrou.ciel).Etat(verrou.ciel == Ciel.VentDeSable ? 180f : e.direction, total); e.temperature += saison; }
        return EtatMeteo.Entre(verrou.depart, e, (float)p);
    }

    /// <summary>L'état de cette image, recalculé si l'heure vient d'être changée.</summary>
    public static EtatMeteo Present => A(HeureJeu.Total);

    internal static void Rafraichir()
    {
        var avant = Etat.ciel;
        Etat = Actif ? Present : Neutre;
        if (!Actif) { if (coupee) return; coupee = true; Actuel = Temps.Doux; return; }
        coupee = false;
        if (Etat.ciel != avant) MeteoChangee?.Invoke(Etat);
        Actuel = Etat.pluie > 0.5f ? Temps.Pluie : Etat.temperature >= 35f ? Temps.Canicule : Etat.nuages < 30f && Etat.poussiere < 0.2f && Etat.brume < 0.3f && Etat.temperature > 20f ? Temps.Soleil : Temps.Doux;
    }

    [DefaultExecutionOrder(-995)] // juste après l'horloge, avant le soleil
    private class Battement : MonoBehaviour { private void Update() => Rafraichir(); }
}
