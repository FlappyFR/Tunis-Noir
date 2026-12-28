using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Ce que le joueur est pour un habitant.</summary>
public enum NiveauDeLien { Inconnu, TeteConnue, DuQuartier, Proche }

/// <summary>
/// À quel point chaque habitant composé à la main connaît le joueur, de 0 à 100 (docs/LA_RUE_REAGIT.md, partie 5).
/// Rangé dans la sauvegarde, à côté de la fiche, jamais dans un ScriptableObject. La foule n'en a pas.
/// Connaître ne veut pas dire aimer : le respect et la peur restent dans LaRue.
/// </summary>
public static class Familiarite
{
    [Serializable] public class VoitureVue { public string cle; public int fois, jour = Jamais; }

    [Serializable]
    public class Lien
    {
        public string cle;
        public float valeur, sommet;
        /// <summary>Jour du dernier gain de chaque sorte, et dernier jour où il a vu le joueur.</summary>
        public int vu = Jamais, repondu = Jamais, parle = Jamais, dernierJour = Jamais, retenu = Jamais, garde = Jamais, prevenu = Jamais, partage = Jamais, meteo = Jamais;
        /// <summary>Jours d'absence avant la dernière rencontre, tant qu'il n'en a pas parlé.</summary>
        public int absence;
        public int ignores;
        /// <summary>Trop de saluts ignorés : il attend que le joueur salue le premier.</summary>
        public bool boude;
        public List<VoitureVue> voitures = new List<VoitureVue>();
        /// <summary>Dernière voiture, tenue et coupe de cheveux qu'il a vues.</summary>
        public string voiture = "", tenue = "", coupe = "";
        /// <summary>Combien de jours il a vu le joueur à chaque heure.</summary>
        public int[] heures = new int[24];
    }

    [Serializable] private class Donnees { public List<Lien> liens = new List<Lien>(); }

    private const string Cle = "familiarite";
    private const int Jamais = -100000;
    private static Donnees d = new Donnees();
    private static bool change;
    private static ReglagesRue R => ReglagesRue.ParDefaut;

    /// <summary>La valeur d'un habitant vient de changer : lui, et de combien.</summary>
    public static event Action<Lien, float> Change;
    public static IReadOnlyList<Lien> Tous => d.liens;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Vider() { d = new Donnees(); Change = null; change = false; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Demarrer()
    {
        EtatTelephone.AvantDEnregistrer += () => { EtatTelephone.Actuel.Ecrire(Cle, d); change = false; };
        EtatTelephone.Charge += Relire;
        HeureJeu.NouveauJour += UnJourPasse;
        Application.quitting -= EnPartant;
        Application.quitting += EnPartant;
        Relire();
    }

    // Le téléphone n'enregistre que s'il a servi : on s'en charge s'il reste quelque chose à garder
    private static void EnPartant() { if (change) EtatTelephone.Enregistrer(); }
    private static void Relire() { d = EtatTelephone.Actuel.Lire<Donnees>(Cle); Reconnaissance.OublierLaRue(); }

    public static Lien De(string cle)
    {
        foreach (var l in d.liens) if (l.cle == cle) return l;
        var n = new Lien { cle = cle };
        d.liens.Add(n);
        return n;
    }

    public static NiveauDeLien Niveau(float valeur) => valeur >= R.niveaux.z ? NiveauDeLien.Proche : valeur >= R.niveaux.y ? NiveauDeLien.DuQuartier : valeur >= R.niveaux.x ? NiveauDeLien.TeteConnue : NiveauDeLien.Inconnu;

    /// <summary>Jusqu'où il reconnaît le joueur, en mètres.</summary>
    public static float Distance(float valeur, bool voitureConnue = false, bool nuit = false) =>
        (R.distance.x + R.distance.y * valeur + (voitureConnue ? R.voitureConnue : 0f)) * (nuit ? 0.5f : 1f);

    // ------------------------------------------------------------------
    // Ce qui se passe entre eux
    // ------------------------------------------------------------------

    public static void Ajouter(Lien l, float combien)
    {
        float avant = l.valeur;
        // On ne redevient jamais un inconnu : pas sous la moitié de son plus haut niveau
        l.valeur = Mathf.Clamp(l.valeur + combien, l.sommet * 0.5f, 100f);
        l.sommet = Mathf.Max(l.sommet, l.valeur);
        change = true;
        if (l.valeur != avant) Change?.Invoke(l, l.valeur - avant);
    }

    private static bool UneFoisParJour(Lien l, ref int jour, float gain)
    {
        if (jour == HeureJeu.Jour) return false;
        jour = HeureJeu.Jour;
        Ajouter(l, gain * FrequentationMeteo.Rapprochement(l));
        return true;
    }

    /// <summary>Il voit passer le joueur.</summary>
    public static void Voir(Lien l)
    {
        int jour = HeureJeu.Jour, absent = jour - l.dernierJour;
        if (l.dernierJour != Jamais && absent > R.joursDOubli) l.absence = absent;
        l.dernierJour = jour;
        if (UneFoisParJour(l, ref l.vu, R.gainVu)) l.heures[(int)HeureJeu.Heure % 24]++;
    }

    /// <summary>Le joueur répond à son salut, ou le salue le premier.</summary>
    public static void Repondre(Lien l) { l.ignores = 0; l.boude = false; UneFoisParJour(l, ref l.repondu, R.gainSalut); change = true; }
    /// <summary>Le joueur lui parle ou lui achète quelque chose.</summary>
    public static void Parler(Lien l) => UneFoisParJour(l, ref l.parle, R.gainParole);
    /// <summary>Il marche sous le parapluie du joueur. Vrai : la première fois de la journée.</summary>
    public static bool Partager(Lien l, float gain) { if (l.partage == HeureJeu.Jour) return false; l.partage = HeureJeu.Jour; Ajouter(l, gain); return true; }
    /// <summary>Le joueur lui rend service (une mission peut l'appeler).</summary>
    public static void RendreService(string cle) => Ajouter(De(cle), R.gainService);
    /// <summary>Ils vivent un moment fort ensemble (une mission peut l'appeler).</summary>
    public static void MomentFort(string cle) => Ajouter(De(cle), R.gainMomentFort);

    /// <summary>Le joueur n'a pas répondu. Renvoie combien de fois de suite.</summary>
    public static int Ignorer(Lien l)
    {
        l.ignores++;
        if (l.ignores % R.ignoresAvantPerte == 0) Ajouter(l, -R.perteIgnore);
        if (l.ignores >= R.ignoresAvantSilence) l.boude = true;
        change = true;
        return l.ignores;
    }

    private static void UnJourPasse(int jour)
    {
        foreach (var l in d.liens) if (l.dernierJour != Jamais && jour - l.dernierJour >= R.joursDOubli) Ajouter(l, -R.oubliParJour);
    }

    /// <summary>Il voit le joueur dans cette voiture. Compte une fois par jour. Renvoie vrai s'il la connaît assez pour la repérer de loin.</summary>
    public static bool VoirLaVoiture(Lien l, string cle)
    {
        var v = l.voitures.Find(x => x.cle == cle);
        if (v == null) l.voitures.Add(v = new VoitureVue { cle = cle });
        if (v.jour != HeureJeu.Jour) { v.jour = HeureJeu.Jour; v.fois++; change = true; }
        l.voiture = cle;
        return v.fois >= R.foisPourLaVoiture;
    }
    public static bool ConnaitLaVoiture(Lien l, string cle) => !string.IsNullOrEmpty(cle) && l.voitures.Exists(x => x.cle == cle && x.fois >= R.foisPourLaVoiture);

    // ------------------------------------------------------------------
    // L'autre côté de la médaille
    // ------------------------------------------------------------------

    /// <summary>Certitude nécessaire à ce témoin pour nommer le joueur : moins s'il le connaît.</summary>
    public static float Seuil(GameObject temoin) =>
        temoin != null && temoin.TryGetComponent<Reconnaissance>(out var r) && r.Lien.valeur >= R.familiariteDuTemoin ? R.certitudeConnu : R.certitudeInconnu;

    /// <summary>Ce témoin sait qui c'était. Parler ou se taire est une autre décision.</summary>
    public static bool PeutNommer(in Temoin t) => t.certitude >= Seuil(t.qui);

    /// <summary>L'heure où le joueur passe d'habitude devant cet habitant, ou -1 s'il ne l'a pas assez vu.</summary>
    public static int Habitude(Lien l)
    {
        int mieux = -1;
        for (int h = 0; h < 24; h++) if (l.heures[h] >= 3 && (mieux < 0 || l.heures[h] > l.heures[mieux])) mieux = h;
        return mieux;
    }

    /// <summary>Un rival demande à quelle heure passe le joueur : quelqu'un qui le connaît et ne l'aime pas répond. -1 : personne n'a rien dit.</summary>
    public static int DemanderSesHabitudes(string quartier)
    {
        if (LaRue.PremiereImpression(quartier).x > R.respectBas) return -1;
        foreach (var r in Reconnaissance.Tous)
            if (r.Lien.valeur >= R.niveaux.y && Quartier.De(r.transform.position) == quartier && Habitude(r.Lien) is int h and >= 0) return h;
        return -1;
    }
}
