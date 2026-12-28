using System;
using UnityEngine;

/// <summary>
/// La nuit où il neige (docs/METEO.md, partie 8) : une seule fois dans toute la partie, lancée par l'histoire, en hiver, de 21 h à 8 h. Elle ne menace personne.
/// Rien au hasard : la neige au sol et la fonte se calculent d'après l'heure. Attendre, recharger ou laisser passer la nuit donne la même chose.
/// </summary>
public static partial class NuitDeNeige
{
    public const float Debut = 21f, Matin = 8f, Fondue = 12f, AuPlusTard = 2f;
    /// <summary>Quatre centimètres en dix minutes réelles, et l'adhérence de la route blanche.</summary>
    public const float Epaisseur = 4f, HeuresPourCouvrir = 4f, RouteBlanche = 0.35f, VitesseDesGens = 20f;

    [Serializable] private class Donnees
    {
        public bool demandee, tombee, rompue; public string raison = "";
        /// <summary>Heure des premiers flocons (voir HeureJeu.Total), et jour prévu tant qu'ils ne sont pas tombés.</summary>
        public double debut = -1d; public int jour = int.MinValue;
        /// <summary>La photo de cette nuit-là, pour le mur du café.</summary>
        public string photo = "";
    }
    private static Donnees d = new Donnees();
    private static HeureJeu.RendezVous prevu;

    /// <summary>Les premiers flocons tombent.</summary>
    public static event Action Commence;
    /// <summary>Le joueur a tiré pendant la trêve.</summary>
    public static event Action TreveRompue;

    /// <summary>L'histoire a choisi : la neige tombera la prochaine nuit d'hiver tranquille. Faux si elle est déjà tombée ou déjà demandée : elle ne revient jamais.</summary>
    public static bool LancerNeige(string raison)
    {
        if (d.tombee || d.demandee) return false;
        (d.demandee, d.raison) = (true, raison);
        Planifier();
        return true;
    }

    public static bool DejaTombee => d.tombee;
    /// <summary>Elle est prévue pour ce soir, et personne ne le sait. Même le pêcheur hésite.</summary>
    public static bool CeSoir => d.demandee && !d.tombee && d.jour == HeureJeu.Jour && HeureJeu.Heure >= 10f;
    private static double Aube => (Math.Floor((d.debut - Matin) / 24d) + 1d) * 24d + Matin;
    /// <summary>Des premiers flocons à 8 h.</summary>
    public static bool EnCours => Meteo.Actif && d.tombee && HeureJeu.Total >= d.debut && HeureJeu.Total < Aube;
    /// <summary>Heures depuis les premiers flocons.</summary>
    public static float Depuis => d.tombee ? (float)(HeureJeu.Total - d.debut) : -1f;
    /// <summary>Personne n'attaque personne. Le metteur en scène, quand il existera, reste au repos tant que c'est vrai.</summary>
    public static bool Treve => EnCours && !d.rompue;
    public static string Photo => d.photo;
    /// <summary>Quand elle est tombée. Négatif : pas encore.</summary>
    public static double Quand => d.tombee ? d.debut : -1d;

    // ------------------------------------------------------------------
    // Décider du soir
    // ------------------------------------------------------------------

    private static void Planifier()
    {
        HeureJeu.Annuler(prevu); prevu = null;
        if (!d.demandee || d.tombee) return;
        // Ce soir s'il est encore temps de l'annoncer, sinon demain
        int jour = HeureJeu.Heure < 18f || d.jour == HeureJeu.Jour ? HeureJeu.Jour : HeureJeu.Jour + 1;
        if (d.jour == HeureJeu.Jour - 1 && HeureJeu.Heure < AuPlusTard) jour = d.jour;
        if (Climat.SaisonDu(jour) != Saison.Hiver) { d.jour = int.MinValue; return; } // elle attendra l'hiver : NouveauJour redemande
        if (d.jour != jour)
        {
            d.jour = jour;
            // L'application annonce une pluie fine
            Climat.Imposer(jour, Ciel.PluieFine, Debut, 24f - Debut); Climat.Imposer(jour + 1, Ciel.PluieFine, 0f, Matin);
        }
        prevu = HeureJeu.Prevoir(jour * 24d + Debut, Essayer);
    }

    // Ni pendant une mission, ni pendant un combat : elle attend
    private static bool Occupe() => Meteo.Verrouillee || JoueurDansLaRue.Lire().combat;
    private static void Essayer()
    {
        prevu = null;
        if (!Occupe()) { Commencer(); return; }
        if (HeureJeu.Total + 0.1d < (d.jour + 1) * 24d + AuPlusTard) prevu = HeureJeu.Prevoir(HeureJeu.Total + 0.1d, Essayer);
        else { d.jour = int.MinValue; Planifier(); } // pas cette nuit : la suivante
    }

    private static void Commencer()
    {
        (d.tombee, d.debut) = (true, HeureJeu.Total);
        ConsequencesMeteo.Annoncer("nuit de la neige", "", 0f, 10f);
        Commence?.Invoke();
        // Une attente s'arrête aux premiers flocons
        HeureJeu.Prevoir(HeureJeu.Total, () => { }, "Il neige");
    }

    /// <summary>Le joueur a tiré : c'est fini, et la rue ne le lui pardonnera jamais.</summary>
    public static void Rompre() { if (!Treve) return; d.rompue = true; TreveRompue?.Invoke(); }
    private static void Entendre(Vector3 ou, float portee, GameObject qui) { if (Treve && LaRue.EstLeJoueur(qui)) Rompre(); }

    // ------------------------------------------------------------------
    // Le temps de cette nuit-là
    // ------------------------------------------------------------------

    /// <summary>Remplace la pluie fine annoncée. Appelé par Meteo.A.</summary>
    internal static EtatMeteo Appliquer(double total, EtatMeteo e)
    {
        if (!d.tombee || total < d.debut) return e;
        double aube = Aube;
        if (total >= aube + 6d) return e;
        var n = FicheMeteo.De(Ciel.Neige).Etat(e.direction, total);
        float h = (float)(total - d.debut);
        // Quelques flocons, puis beaucoup ; plus rien avant l'aube
        n.neige = Mathf.Lerp(0.15f, 1f, h / 1.5f) * (1f - EtatMeteo.Passage((float)(aube - 3.5d - d.debut), (float)(aube - 1.5d - d.debut), h));
        n.temperature = Mathf.Lerp(1f, -1f, h / 5f); n.pluie = 0f;
        // Plus claire la nuit ; au matin, un ciel blanc et bas, sans éblouir
        n.lumiere = Mathf.Lerp(n.lumiere, 0.95f, EtatMeteo.Passage((float)(aube - 2.5d - d.debut), (float)(aube - 0.8d - d.debut), h));
        if (total < aube) return EtatMeteo.Entre(e, n, Mathf.Clamp01(h / 0.4f));
        float m = (float)(total - aube);
        e.pluie = 0f; e.orage = false;
        var r = EtatMeteo.Entre(n, e, Mathf.Clamp01(m / 0.8f));
        r.temperature = Mathf.Lerp(0f, e.temperature, m / 5f);
        return r;
    }

    /// <summary>Ce qu'il y a au sol à ce moment-là, de 0 à 1 (4 cm). La route fond d'abord, les toits et l'ombre en dernier.</summary>
    public static (float route, float trottoir, float ombre) AuSol(double total)
    {
        if (!d.tombee || total <= d.debut) return default;
        float haut = Mathf.Clamp01((float)(total - d.debut) / HeuresPourCouvrir), m = (float)(total - Aube) / (Fondue - Matin);
        return m <= 0f ? (haut, haut, haut) : (haut * Mathf.Clamp01(1f - m * 1.8f), haut * Mathf.Clamp01(1f - (m - 0.1f) / 0.7f), haut * Mathf.Clamp01(1f - m));
    }
    /// <summary>Où en est la fonte, de 0 (8 h) à 1 (midi).</summary>
    public static float Fonte(double total) => d.tombee ? Mathf.Clamp01((float)((total - Aube) / (Fondue - Matin))) : 0f;
    /// <summary>Adhérence d'une route couverte de tant de neige, de 0 à 1.</summary>
    public static float AdherenceSous(float neige) => Mathf.Lerp(1f, RouteBlanche, neige * 4f);

    /// <summary>Adhérence de la route enneigée. 1 : pas de neige.</summary>
    public static float Adherence { get; private set; } = 1f;
    /// <summary>Neige au sol maintenant, hors de la route, de 0 à 1.</summary>
    public static float Neige { get; private set; }
    /// <summary>On marche dans la neige à cet endroit.</summary>
    public static bool Sous(Vector3 sol) => Neige > 0.12f && !CarteAbri.Abrite(sol + Vector3.up * 0.4f);
    /// <summary>Vitesse que personne ne dépasse, en m/s : presque personne ici n'a déjà conduit sur la neige.</summary>
    public static float LimiteDesGens => Adherence < 0.7f ? VitesseDesGens / 3.6f : float.PositiveInfinity;

    /// <summary>Une fenêtre s'allume, puis dix. Toute la ville est debout.</summary>
    public static bool Reveille(Vector3 fenetre) => EnCours && Depuis > 0.25f + 1.6f * Hasard.De("fenetre", Mathf.RoundToInt(fenetre.x * 10f), Mathf.RoundToInt(fenetre.y * 50f + fenetre.z * 10f));

    // Pendant la fonte, tout goutte : le sol reste mouillé
    private static void Fondre(double t, EtatMeteo e)
    {
        if (!d.tombee) return;
        float f = Fonte(t);
        if (f is > 0f and < 0.62f) SolMouille.D.humidite = Mathf.Max(SolMouille.D.humidite, Mathf.Clamp01(f * 8f));
        // Le vent sec de midi : la route est redevenue normale
        if (f > 0.5f && t < Aube + 5d) SolMouille.D.humidite = Mathf.Min(SolMouille.D.humidite, Mathf.Clamp01((0.98f - f) * 2.2f));
    }

    private static void Rafraichir()
    {
        if (!Meteo.Actif || !d.tombee) { if (Neige > 0f || Adherence < 1f) (Neige, Adherence, SolAffiche.Neige, SolAffiche.Gadoue, SolAffiche.FonteNeige) = (0f, 1f, 0f, 0f, 0f); return; }
        double t = HeureJeu.Total;
        var (route, trottoir, ombre) = AuSol(t);
        float f = Fonte(t);
        (Neige, Adherence) = (trottoir, AdherenceSous(route));
        SolAffiche.Neige = f > 0f ? (ombre > 0f ? Mathf.Clamp01((float)((Aube - d.debut) / HeuresPourCouvrir)) : 0f) : ombre;
        SolAffiche.FonteNeige = f;
        SolAffiche.Gadoue = Mathf.Clamp01(f * 5f) * Mathf.Clamp01((0.75f - f) * 4f);
    }

    /// <summary>La première photo prise cette nuit-là ira sur le mur du café.</summary>
    private static void GarderLaPhoto()
    {
        if (!d.tombee || d.photo != "") return;
        foreach (var p in AlbumPhotos.Toutes) if (p.quand >= d.debut && p.quand < Aube && !p.selfie) { if (AlbumPhotos.Encadrer(p.nom, "nuit_de_la_neige")) d.photo = "nuit_de_la_neige"; return; }
    }

    // ------------------------------------------------------------------

    /// <summary>Comme si elle n'était jamais tombée (essais, nouvelle partie).</summary>
    public static void Oublier() { HeureJeu.Annuler(prevu); prevu = null; d = new Donnees(); Rafraichir(); }
    /// <summary>Pour les essais et le panneau : elle tombe tout de suite.</summary>
    public static void Forcer() { if (d.tombee) return; HeureJeu.Annuler(prevu); prevu = null; d.demandee = true; Commencer(); }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() { d = new Donnees(); prevu = null; Commence = null; TreveRompue = null; Adherence = 1f; Neige = 0f; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
    private static void Brancher()
    {
        EtatTelephone.AvantDEnregistrer += () => EtatTelephone.Actuel.Ecrire("nuit de neige", d);
        EtatTelephone.Charge += Relire;
        HeureJeu.NouveauJour += _ => { if (prevu == null) Planifier(); };
        SolMouille.APas += Fondre;
        Adrenaline.CoupDeFeu += Entendre;
        d = EtatTelephone.Actuel.Lire<Donnees>("nuit de neige");
    }
    private static void Relire() { d = EtatTelephone.Actuel.Lire<Donnees>("nuit de neige"); Planifier(); }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Creer()
    {
        AlbumPhotos.Change += GarderLaPhoto;
        Planifier();
        var g = new GameObject("Nuit de la neige"); UnityEngine.Object.DontDestroyOnLoad(g); g.AddComponent<Battement>(); g.AddComponent<JeuxDeNeige>();
    }
    [DefaultExecutionOrder(-993)] // après la météo et le sol
    private class Battement : MonoBehaviour { private void Update() => Rafraichir(); }
}
