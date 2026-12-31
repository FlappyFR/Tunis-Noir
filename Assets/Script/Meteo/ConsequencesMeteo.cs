using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Ce qu'un temps laisse derrière lui.</summary>
public enum SuiteMeteo { Boue, Sable, MerForte, Fournaise, PluieAttendue, Rachat, Visite, Neige }

/// <summary>Une chose que la météo vient de changer pour un quartier. Le futur journal du monde et les forces du quartier la liront.</summary>
public struct Consequence
{
    public string quoi, quartier;
    /// <summary>À ajouter aux forces du quartier.</summary>
    public float argentLocal, entraide, pressionImmobiliere;
}

/// <summary>
/// Le lendemain, on en parle (docs/METEO.md, partie 7) : suites, commerces inondés, prix, réseau, taxis, souvenirs. JournalMonde et les forces du quartier n'existent pas encore :
/// tout part dans l'événement ConsequenceMeteo. Calculé au rythme du sol mouillé : attendre ou laisser passer le temps donne les mêmes suites.
/// </summary>
public static class ConsequencesMeteo
{
    public enum Genre { Aucun, VentFort, VentDeSable, Orage, Deluge, Canicule, Neige }

    public const float EauDansLaBoutique = 25f, EauDeCrue = 5f;
    public const int SouvenirsGardes = 5;
    public const float PoissonRare = 1.5f, EauChere = 1.5f;

    [Serializable] public class UneSuite { public SuiteMeteo quoi; public string quartier = ""; public double debut, fin; public float pic; }
    [Serializable] public class Souvenir { public Genre genre; public string nom = ""; public float force; }
    [Serializable] public class Crue { public string quartier = ""; public float pic; public bool rachat; }
    [Serializable] public class Fermeture { public string boutique = ""; public double fin; }
    [Serializable] public class Donnees
    {
        public Genre enCours; public double debut, vu = -1000d, dernierChaud = -1000d, derniereAttendue = -1000d; public int joursChauds, jourChaud = int.MinValue;
        public float pire;
        public List<UneSuite> suites = new List<UneSuite>();
        public List<Souvenir> souvenirs = new List<Souvenir>();
        public List<Crue> crues = new List<Crue>();
        public List<Fermeture> fermetures = new List<Fermeture>();
    }
    public static Donnees D { get; private set; } = new Donnees();

    /// <summary>Quelque chose a changé pour un quartier. JournalMonde et les forces du quartier s'y brancheront.</summary>
    public static event Action<Consequence> ConsequenceMeteo;
    internal static void Annoncer(string quoi, string quartier, float argent = 0f, float entraide = 0f, float pression = 0f) =>
        ConsequenceMeteo?.Invoke(new Consequence { quoi = quoi, quartier = quartier, argentLocal = argent, entraide = entraide, pressionImmobiliere = pression });

    // ------------------------------------------------------------------
    // Suivre le temps, pas après pas
    // ------------------------------------------------------------------

    /// <summary>Le temps spectaculaire que décrivent ces valeurs.</summary>
    public static Genre De(in EtatMeteo e) => e.neige > 0.2f ? Genre.Neige : e.poussiere > 0.5f ? Genre.VentDeSable : e.pluie > 60f ? Genre.Deluge : e.orage ? Genre.Orage : e.vent >= 55f ? Genre.VentFort : Genre.Aucun;

    internal static void Avancer(double t, EtatMeteo e)
    {
        var g = De(e);
        if (g != Genre.Aucun)
        {
            if (D.enCours == Genre.Aucun) (D.debut, D.pire) = (t, 0f);
            // Un orage qui devient un déluge reste un seul événement : le pire des deux
            if (g > D.enCours) D.enCours = g;
            D.vu = t;
        }
        Eaux(t);
        if (D.enCours != Genre.Aucun && t - D.vu > 0.5d) Finir(t);

        // La chaleur dure des jours : un seul souvenir, et les prix montent jusqu'au soir
        if (e.temperature >= 38f)
        {
            int jour = (int)Math.Floor(t / 24d);
            if (jour != D.jourChaud) { D.joursChauds = jour == D.jourChaud + 1 ? D.joursChauds + 1 : 1; D.jourChaud = jour; Annoncer("canicule", ""); }
            D.dernierChaud = t;
            Durer(SuiteMeteo.Fournaise, "", t, t + 6d);
            Retenir(Genre.Canicule, D.joursChauds > 1 ? "les nuits où tout le monde dormait sur les toits" : "le jour où le goudron collait aux semelles", 1.5f + D.joursChauds);
        }
        // La première pluie depuis cinq jours, si elle est douce
        if (e.pluie > 0.5f && !e.orage && e.pluie < 30f && SolMouille.D.savon > 0f && t - D.derniereAttendue > 24d) { D.derniereAttendue = t; Durer(SuiteMeteo.PluieAttendue, "", t, t + 1d); Annoncer("première pluie", "", 0f, 1f); }
        D.suites.RemoveAll(s => s.fin <= t);
        D.fermetures.RemoveAll(f => f.fin <= t);
    }

    private static void Eaux(double t)
    {
        foreach (var q in Inondation.Tous)
        {
            var c = D.crues.Find(x => x.quartier == q.quartier);
            if (q.eau >= EauDeCrue && c == null) D.crues.Add(c = new Crue { quartier = q.quartier });
            if (c == null) continue;
            c.pic = Mathf.Max(c.pic, q.eau); D.pire = Mathf.Max(D.pire, c.pic);
            foreach (var b in Commerce.Tous)
            {
                if (b.Quartier != q.quartier || b.EauDedans(c.pic) <= EauDansLaBoutique) continue;
                var f = D.fermetures.Find(x => x.boutique == b.Cle);
                if (f == null)
                {
                    D.fermetures.Add(f = new Fermeture { boutique = b.Cle });
                    // Un promoteur passe derrière, avec son carnet
                    Annoncer("commerce inondé", q.quartier, -3f, 0f, c.rachat ? 0f : 5f);
                    c.rachat = true;
                }
                // Il sèche et compte ses pertes un jour entier après l'eau
                f.fin = Math.Max(f.fin, q.eau > 1f ? t + 24d : f.fin);
            }
            if (q.eau > 1f) continue;
            // L'eau est partie : la boue reste d'un à trois jours, selon la hauteur
            var boue = Durer(SuiteMeteo.Boue, q.quartier, t, t + 24d * Jours(c.pic)); boue.pic = Mathf.Max(boue.pic, c.pic);
            if (c.pic > EauDansLaBoutique)
            {
                double demain = (Math.Floor(t / 24d) + 1d) * 24d;
                Durer(SuiteMeteo.Visite, q.quartier, demain, demain + 24d);
                if (c.rachat) Durer(SuiteMeteo.Rachat, q.quartier, demain + 24d, demain + 24d * 5d);
            }
            Annoncer("rue inondée", q.quartier);
            D.crues.Remove(c);
        }
    }
    /// <summary>Jours de boue après une eau montée jusque-là, en cm.</summary>
    public static int Jours(float pic) => pic > 50f ? 3 : pic > EauDansLaBoutique ? 2 : 1;

    private static void Finir(double t)
    {
        var g = D.enCours; D.enCours = Genre.Aucun;
        bool nuit = (D.debut + D.vu) * 0.5d % 24d is < 6d or >= 20d;
        switch (g)
        {
            case Genre.VentFort: Durer(SuiteMeteo.MerForte, "", t, t + 24d); Retenir(g, nuit ? "la nuit du grand vent" : "le jour du grand vent", 2f); break;
            case Genre.VentDeSable: Durer(SuiteMeteo.Sable, "", t, t + 24d); Retenir(g, nuit ? "la nuit où le sable est entré partout" : "le jour où le ciel est devenu rouge", 4f); break;
            case Genre.Orage: if (D.pire < EauDeCrue) Durer(SuiteMeteo.Boue, "", t, t + 24d); Retenir(g, nuit ? "la nuit des éclairs" : "le jour où il a fait nuit à midi", 3f); break;
            case Genre.Deluge: Durer(SuiteMeteo.Boue, "", t, t + 24d); Retenir(g, (nuit ? "la nuit" : "le jour") + (D.pire > EauDansLaBoutique ? " de l'inondation" : " du déluge"), 4f + D.pire / 20f); break;
            case Genre.Neige: Durer(SuiteMeteo.Neige, "", t, t + 72d); Retenir(g, "la nuit de la neige", 100f); break;
        }
        Annoncer(g switch { Genre.VentFort => "vent fort", Genre.VentDeSable => "vent de sable", Genre.Orage => "orage", Genre.Deluge => "déluge", _ => "neige" }, "");
        D.pire = 0f;
    }

    private static UneSuite Durer(SuiteMeteo quoi, string quartier, double debut, double fin)
    {
        var s = D.suites.Find(x => x.quoi == quoi && x.quartier == quartier);
        if (s == null) D.suites.Add(s = new UneSuite { quoi = quoi, quartier = quartier, debut = debut, fin = fin });
        else s.fin = Math.Max(s.fin, fin);
        return s;
    }

    // ------------------------------------------------------------------
    // Les souvenirs : cinq au plus, un nom, jamais une date
    // ------------------------------------------------------------------

    /// <summary>Les cinq temps les plus marquants de la partie, le plus fort d'abord.</summary>
    public static IReadOnlyList<Souvenir> Souvenirs => D.souvenirs;
    private static void Retenir(Genre g, string nom, float force)
    {
        // Le même genre de temps ne laisse qu'un souvenir : le pire
        var s = D.souvenirs.Find(x => x.genre == g);
        if (s == null) D.souvenirs.Add(s = new Souvenir { genre = g });
        else if (s.force >= force) return;
        (s.nom, s.force) = (nom, force);
        D.souvenirs.Sort((a, b) => b.force.CompareTo(a.force));
        if (D.souvenirs.Count > SouvenirsGardes) D.souvenirs.RemoveRange(SouvenirsGardes, D.souvenirs.Count - SouvenirsGardes);
    }

    // ------------------------------------------------------------------
    // Ce que les autres lisent
    // ------------------------------------------------------------------

    /// <summary>Cette suite est en cours dans ce quartier. depuis : heures de jeu écoulées.</summary>
    public static bool EnCours(SuiteMeteo quoi, string quartier, out double depuis)
    {
        depuis = 0d;
        if (!Meteo.Actif || D.suites.Count == 0) return false;
        double t = HeureJeu.Total;
        foreach (var s in D.suites) if (s.quoi == quoi && (s.quartier == "" || s.quartier == quartier) && s.debut <= t && t < s.fin) { depuis = Math.Max(depuis, t - s.debut); return true; }
        return false;
    }
    public static bool EnCours(SuiteMeteo quoi, string quartier = "") => EnCours(quoi, quartier, out _);
    /// <summary>Ce qu'il reste de la boue d'une inondation dans ce quartier, de 0 à 1, et jusqu'où l'eau était montée, en cm.</summary>
    public static float BoueDe(string quartier, out float pic)
    {
        pic = 0f;
        if (!Meteo.Actif) return 0f;
        double t = HeureJeu.Total;
        foreach (var s in D.suites) if (s.quoi == SuiteMeteo.Boue && s.quartier == quartier && s.pic > 0f && s.debut <= t) { pic = s.pic; return Mathf.Clamp01((float)(s.fin - t) / 18f); }
        return 0f;
    }
    public static bool Ferme(string boutique) { if (Meteo.Actif) foreach (var f in D.fermetures) if (f.boutique == boutique) return true; return false; }

    /// <summary>Le prix du jour : le poisson quand personne n'a pu sortir en mer, l'eau pendant la canicule. En millimes, arrondi à 50.</summary>
    public static int Prix(string quoi, int prix)
    {
        if (!Meteo.Actif || D.suites.Count == 0) return prix;
        float x = quoi.Contains("poisson") && EnCours(SuiteMeteo.MerForte) ? PoissonRare : quoi.Contains("d'eau") && EnCours(SuiteMeteo.Fournaise) ? EauChere : 1f;
        return x == 1f ? prix : Mathf.CeilToInt(prix * x / 50f - 0.01f) * 50;
    }
    /// <summary>Plus un glaçon dans toute la ville.</summary>
    public static bool Introuvable(string quoi) => (quoi.Contains("glace") || quoi.Contains("glaçon")) && EnCours(SuiteMeteo.Fournaise);

    /// <summary>La première pluie, ou le quartier sans courant depuis longtemps : tout le monde est dehors.</summary>
    public static float MondeDehors { get; private set; } = 1f;

    private static long houleVue = long.MinValue; private static float houle;
    /// <summary>De 0 à 1, d'après le vent moyen des six dernières heures. La mer visible la lira.</summary>
    public static float Houle
    {
        get
        {
            if (!Meteo.Actif) return 0f;
            long ici = (long)(HeureJeu.Total * 10d);
            if (ici != houleVue) { houleVue = ici; float v = 0f; for (int i = 0; i <= 12; i++) v += Meteo.A(ici * 0.1d - i * 0.5d).vent; houle = HouleDe(v / 13f); }
            return houle;
        }
    }
    public static float HouleDe(float ventMoyen) => EtatMeteo.Passage(15f, 70f, ventMoyen);
    public static bool BaigneursDehors => Houle > 0.3f;
    public static bool PecheursAQuai => Houle > 0.5f;

    private static bool Violent(in EtatMeteo e) => e.orage || e.pluie > 60f || e.poussiere > 0.5f;
    /// <summary>Barres de réseau en moins : une sous l'orage, le déluge et le vent de sable, deux la nuit de la neige : tout le monde appelle tout le monde.</summary>
    public static int BarresEnMoins => !Meteo.Actif ? 0 : NuitDeNeige.EnCours ? 2 : Violent(Meteo.Etat) ? 1 : 0;
    /// <summary>À multiplier par l'attente d'un taxi. Infini : aucun ne vient (voir ExcuseDuTaxi).</summary>
    public static float AttenteTaxi(in EtatMeteo e) => e.pluie > 60f || e.poussiere > 0.5f ? float.PositiveInfinity : e.orage ? 2f : e.pluie > 0.5f ? 1.5f : 1f;
    /// <summary>Le chauffeur appelle pour s'excuser. Vide : il ne s'excuse pas.</summary>
    public static string ExcuseDuTaxi(int jour) => new[] { "Mon ami, la rue est devenue un fleuve. Moi j'ai un taxi, pas une barque.", "", "Je suis désolé. Enfin, je suis surtout chez moi.", "" }[Hasard.Entier("excuse du taxi", 4, jour)];
    /// <summary>À multiplier par le délai d'une livraison.</summary>
    public static float DelaiLivraison(in EtatMeteo e) => e.pluie > 0.5f || e.poussiere > 0.5f ? 1.5f : 1f;
    /// <summary>Le livreur arrive trempé et attend clairement un pourboire.</summary>
    public static bool LivreurTrempe(in EtatMeteo e) => e.orage || e.pluie > 30f;

    /// <summary>Le joueur a aidé à dénoncer, réparer ou forcer les travaux : l'état des égouts change de tant (+20 au plus par affaire). L'orage suivant montre le résultat, sans aucun texte.</summary>
    public static void ChangerDrainage(string quartier, float combien, string raison)
    {
        var e = Inondation.De(quartier);
        e.drainage = Mathf.Clamp((e.drainage >= 0f ? e.drainage : Quartier.DrainageDe(quartier)) + Mathf.Clamp(combien, -20f, 20f), 0f, 100f);
        Annoncer("égouts : " + raison, quartier);
    }

    // ------------------------------------------------------------------
    // Ce que les gens en disent
    // ------------------------------------------------------------------

    /// <summary>De quoi parle-t-on aujourd'hui ? Un sujet de RepliquesDeRue, ou null. Textes provisoires, à réécrire par l'équipe.</summary>
    public static string Sujet(string quartier)
    {
        if (!Meteo.Actif) return null;
        if (NuitDeNeige.EnCours) return "neige";
        if (EnCours(SuiteMeteo.Neige)) return "apres la neige";
        if (EnCours(SuiteMeteo.PluieAttendue)) return "premiere pluie";
        if (EnCours(SuiteMeteo.Visite, quartier) && HeureJeu.Heure < 20f) return "visite";
        if (EnCours(SuiteMeteo.Rachat, quartier)) return "rachat";
        if (D.suites.Exists(s => s.quoi == SuiteMeteo.Boue && s.quartier == quartier) && EnCours(SuiteMeteo.Boue, quartier)) return "apres l'eau";
        if (EnCours(SuiteMeteo.Sable)) return "apres le sable";
        if (EnCours(SuiteMeteo.Fournaise)) return "fournaise";
        if (EnCours(SuiteMeteo.MerForte)) return "apres le vent";
        if (EnCours(SuiteMeteo.Boue, quartier)) return "apres l'orage";
        // Un jour ordinaire, un vieux souvenir remonte une fois sur quatre
        if (D.souvenirs.Count == 0 || Hasard.De("souvenir " + quartier, HeureJeu.Jour) > 0.25f) return null;
        // La nuit de la neige passe avant tous les autres
        string n = D.souvenirs[D.souvenirs[0].genre == Genre.Neige && Hasard.De("neige d'abord", HeureJeu.Jour) < 0.7f ? 0 : Hasard.Entier("lequel " + quartier, D.souvenirs.Count, HeureJeu.Jour)].nom;
        RepliquesDeRue.Apprendre("souvenir", $"Mon petit-fils ? Il est né {Dans(n)}.", $"Ça, c'était avant {n}. Une autre époque.", $"Je l'ai vu pour la dernière fois {Dans(n)}.");
        return "souvenir";
    }
    // « né la nuit de… », « né le jour où… », « né pendant les nuits où… »
    private static string Dans(string n) => n.StartsWith("les ") ? "pendant " + n : n;

    private static void Apprendre()
    {
        RepliquesDeRue.Apprendre("apres l'eau", "Le canapé est sur le toit. Le toit est dans la cuisine.", "Les tuyaux neufs, ils les ont payés. Il paraît qu'ils sont très beaux, sur le papier.", "J'ai retrouvé une chaussure. Pas la mienne.", "On a mis les matelas dehors. Le chat a déjà choisi le sien.");
        RepliquesDeRue.Apprendre("apres l'orage", "T'as entendu, cette nuit ? Ma télé aussi. C'est la dernière chose qu'elle a entendue.", "Il a plu trois heures, et la rue en parle comme d'un cousin.");
        RepliquesDeRue.Apprendre("apres le sable", "J'ai balayé quatre fois. Le désert, lui, il a balayé une fois.", "Le laveur du coin, il a souri. Première fois que je vois ses dents.", "Même le sucre, il croque.");
        RepliquesDeRue.Apprendre("apres le vent", "Aucune barque n'est sortie. Le poisson, aujourd'hui, faut lui parler avec respect.", "Mon linge ? Demande à la rue d'à côté.");
        RepliquesDeRue.Apprendre("fournaise", "La glace, y en a plus. Un type a proposé sa montre pour un glaçon.", "L'eau a pris la moitié en plus depuis ce matin. Elle a pas changé de goût.", "Le courant saute toujours de ce côté de l'avenue. En face, ils ont froid.");
        RepliquesDeRue.Apprendre("premiere pluie", "Respire. Non, vraiment, respire.", "Cinq jours que je l'attendais. J'ai sorti la chaise exprès.", "Laisse, laisse. Celle-là, on la prend sur la tête.");
        RepliquesDeRue.Apprendre("visite", "Ils ont repeint le trottoir cette nuit. Marche pas dessus, c'est pour ce matin.", "Une seule rue débouchée. Devine laquelle.", "Il est venu avec des bottes neuves. Y avait encore l'étiquette.");
        RepliquesDeRue.Apprendre("rachat", "Un monsieur a acheté trois boutiques, au prix de la serpillière.", "Il est très gentil, le nouveau propriétaire. Il arrive toujours après l'eau.");
        RepliquesDeRue.Apprendre("neige", "Ouvre la main. Non, garde-la ouverte.", "J'ai réveillé ma mère. Elle a mis son manteau sur sa robe de chambre et elle est descendue avant moi.", "Prends un thé. Non, tu paies rien. Pas cette nuit.", "Mon téléphone passe plus. Ils appellent tous leur cousin pour lui dire qu'il neige. Il le voit, le cousin.");
        RepliquesDeRue.Apprendre("apres la neige", "Tu l'as vue aussi, hein ? Dis-moi que tu l'as vue.", "Mon voisin, je lui parlais plus depuis deux ans. Il m'a lancé une boule de neige.", "J'en ai gardé un peu au congélateur. Rigole.");
    }

    // ------------------------------------------------------------------
    // Une fois par seconde, ce qui demande du temps réel
    // ------------------------------------------------------------------

    private static readonly HashSet<string> longues = new HashSet<string>();
    /// <summary>Le quartier est sans courant depuis plus de cinq minutes : tout le monde est dehors.</summary>
    public static bool LongueCoupure(string quartier) => longues.Contains(quartier);

    private static void Regarder()
    {
        double t = HeureJeu.Total;
        foreach (var p in ReseauElectrique.Pannes) if (p.de <= t && t - p.de >= 5d * 60d / 150d && longues.Add(p.quartier)) Annoncer("longue coupure", p.quartier, 0f, 2f);
        if (longues.Count > 0) longues.RemoveWhere(q => !ReseauElectrique.Coupee(q));
        var j = JoueurDansLaRue.Lire();
        bool dehors = Meteo.Actif && (EnCours(SuiteMeteo.PluieAttendue) || longues.Count > 0 && j.existe && longues.Contains(Quartier.De(j.tete)) && !FrequentationMeteo.SeGate(Meteo.Etat));
        MondeDehors = dehors ? 1.2f : 1f;
        int barres = BarresEnMoins;
        if (barres < barresAvant) Reseau.Revenir();
        barresAvant = barres;
    }
    private static int barresAvant;

    /// <summary>Rien ne s'est jamais passé (essais, nouvelle partie).</summary>
    public static void Oublier() { D = new Donnees(); longues.Clear(); MondeDehors = 1f; houleVue = long.MinValue; barresAvant = 0; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() { ConsequenceMeteo = null; Oublier(); }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
    private static void Brancher()
    {
        EtatTelephone.AvantDEnregistrer += () => EtatTelephone.Actuel.Ecrire("consequences meteo", D);
        EtatTelephone.Charge += () => D = EtatTelephone.Actuel.Lire<Donnees>("consequences meteo");
        D = EtatTelephone.Actuel.Lire<Donnees>("consequences meteo");
        SolMouille.APas += Avancer;
        // Déboucher un égout avec des voisins, ça rapproche
        Inondation.Debouchee += (b, voisins) => Annoncer("égout débouché", b.Quartier, 0f, 2f);
        Apprendre();
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)] private static void Creer() => UnityEngine.Object.DontDestroyOnLoad(new GameObject("Conséquences de la météo").AddComponent<Battement>().gameObject);
    private class Battement : MonoBehaviour { private float prochain; private void Update() { if (Time.unscaledTime < prochain) return; prochain = Time.unscaledTime + 1f; Regarder(); } }
}
