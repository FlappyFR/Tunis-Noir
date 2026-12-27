using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Les voitures du joueur (docs/TELEPHONE.md, partie 6) : ce que l'application en sait. Elle retient l'endroit où il s'est garé, pas l'endroit où la voiture est vraiment.
/// Tant que le jeu ne vend pas de voiture, celle qui se trouve dans la scène est la sienne.
/// </summary>
public static class MesVoitures
{
    [Serializable]
    public class Voiture
    {
        public string cle = "", nom = "", modele = "", plaque = "";
        /// <summary>Dernier endroit où il l'a garée, et quand.</summary>
        public Vector3 place;
        public string quartier = "";
        public double garee;
        public string carrosserie = "", vitres = "", portieres = "", pneus = "";
        /// <summary>Part de vie de la carrosserie, de 0 à 1 : fait le prix du dépannage.</summary>
        public float sante = 1f;
        public bool verrouillee;
        /// <summary>Radio au démarrage. station : -1 = comme il l'a laissée.</summary>
        public int station = -1, volume = 6;
        /// <summary>Heure où la dépanneuse l'emporte. -1 = aucun dépannage.</summary>
        public double depannage = -1d;
        public long prix;
        [NonSerialized] public VoitureDuJoueur objet;
        public bool Conduite => objet != null && objet.AuVolant;
    }
    [Serializable] private class Donnees { public List<Voiture> liste = new List<Voiture>(); }

    private const string Cle = "voitures";
    /// <summary>Heures de jeu, prix d'un remorquage, puis d'une réparation complète. Provisoire.</summary>
    public const double DureeDuDepannage = 3d;
    public const long PrixDuRemorquage = 120 * Portefeuille.Dinar, PrixDeLaReparation = 380 * Portefeuille.Dinar;
    public const float PorteeDesPortes = 40f, PorteeDuKlaxon = 80f;

    private static Donnees d = new Donnees();
    public static IReadOnlyList<Voiture> Toutes => d.liste;
    public static event Action Change;
    /// <summary>La dépanneuse a fini, ou n'a rien trouvé : la voiture, puis une phrase.</summary>
    public static event Action<Voiture, string> Depannee;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() { d = new Donnees(); Change = null; Depannee = null; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
    private static void Brancher()
    {
        EtatTelephone.AvantDEnregistrer += () => EtatTelephone.Actuel.Ecrire(Cle, d);
        EtatTelephone.Charge += Relire;
        SceneManager.sceneLoaded -= ChercherLaSienne;
        SceneManager.sceneLoaded += ChercherLaSienne;
        Relire();
    }

    private static void Relire()
    {
        var objets = new List<VoitureDuJoueur>();
        foreach (var v in d.liste) if (v.objet != null) objets.Add(v.objet);
        d = EtatTelephone.Actuel.Lire<Donnees>(Cle);
        foreach (var o in objets) Rattacher(o, false);
        Change?.Invoke();
    }

    // La première voiture de la scène avec un habitacle, conduite par personne : la sienne
    private static void ChercherLaSienne(Scene scene, LoadSceneMode mode)
    {
        if (UnityEngine.Object.FindAnyObjectByType<VoitureDuJoueur>() != null) return;
        var joueur = UnityEngine.Object.FindAnyObjectByType<PlayerVehicleInteraction>();
        if (joueur == null) return;
        Habitacle mieux = null;
        foreach (var h in UnityEngine.Object.FindObjectsByType<Habitacle>(FindObjectsInactive.Exclude))
            if (h.Fiche != null && h.TryGetComponent<EnterableVehicle>(out _) && !h.GetComponent<CarController>().AIControlled
                && (mieux == null || (h.transform.position - joueur.transform.position).sqrMagnitude < (mieux.transform.position - joueur.transform.position).sqrMagnitude)) mieux = h;
        if (mieux != null) mieux.gameObject.AddComponent<VoitureDuJoueur>();
    }

    internal static Voiture Arriver(VoitureDuJoueur o) => Rattacher(o, true);
    private static Voiture Rattacher(VoitureDuJoueur o, bool arrive)
    {
        var v = d.liste.Find(x => x.cle == o.Cle);
        if (v == null)
        {
            var f = o.GetComponent<Habitacle>().Fiche;
            v = new Voiture { cle = o.Cle, nom = o.Nom != "" ? o.Nom : f != null && f.modele != "" ? f.modele : "Voiture", modele = f != null ? f.modele : "", plaque = o.Plaque };
            d.liste.Add(v);
            arrive = true;
        }
        v.objet = o;
        o.Fiche = v;
        // La partie ne sauvegarde pas encore la place des voitures : au début, elle est là où la scène l'a mise
        if (arrive) Garer(v);
        Change?.Invoke();
        return v;
    }

    /// <summary>Elle n'est plus à lui (vendue).</summary>
    public static void Oublier(Voiture v)
    {
        if (v.objet != null) v.objet.Fiche = null;
        v.objet = null;
        d.liste.Remove(v);
        RepereDeLieu.Retirer(v.cle);
        Change?.Invoke();
    }

    /// <summary>Il vient d'en descendre : c'est ici qu'elle est garée.</summary>
    internal static void Garer(Voiture v)
    {
        if (v.objet == null) return;
        (v.place, v.garee) = (v.objet.transform.position, HeureJeu.Total);
        v.quartier = Quartier.De(v.place);
        v.objet.Relever();
        Change?.Invoke();
    }
    internal static void Prevenir() => Change?.Invoke();

    public static void Renommer(Voiture v, string nom)
    {
        nom = (nom ?? "").Trim();
        if (nom == "") return;
        v.nom = nom.Length > 16 ? nom.Substring(0, 16).TrimEnd() : nom;
        Change?.Invoke();
    }

    public static float Distance(Voiture v, Vector3 ici) => Vector3.Distance(v.place, ici);

    // ------------------------------------------------------------------
    // À distance : voitures connectées seulement, et si elle est vraiment à portée
    // ------------------------------------------------------------------

    public static bool Connectee(Voiture v) => v.objet != null && v.objet.Connectee;
    private static bool APortee(Voiture v, Vector3 ici, float portee) => Connectee(v) && Vector3.Distance(v.objet.transform.position, ici) <= portee;

    public static bool Verrouiller(Voiture v, bool oui, Vector3 ici)
    {
        if (!APortee(v, ici, PorteeDesPortes)) return false;
        v.objet.Verrouiller(oui);
        Change?.Invoke();
        return true;
    }

    /// <summary>Klaxon et feux pendant 3 s.</summary>
    public static bool FaireSonner(Voiture v, Vector3 ici)
    {
        if (!APortee(v, ici, PorteeDuKlaxon)) return false;
        v.objet.Sonner();
        return true;
    }

    // ------------------------------------------------------------------
    // Dépannage
    // ------------------------------------------------------------------

    public static long Prix(Voiture v)
    {
        long reparation = (long)(PrixDeLaReparation * (double)Mathf.Clamp01(1f - v.sante));
        return PrixDuRemorquage + reparation / (5 * Portefeuille.Dinar) * (5 * Portefeuille.Dinar);
    }

    /// <summary>Appelle la dépanneuse. Faux : impossible (voir raison). Compte vide : le prix devient une facture.</summary>
    public static bool Depanner(Voiture v, out string raison)
    {
        raison = v.depannage >= 0d ? "La dépanneuse arrive déjà." : v.Conduite ? "Descendez d'abord." : "";
        if (raison != "") return false;
        v.prix = Prix(v);
        v.depannage = HeureJeu.Total + DureeDuDepannage;
        Portefeuille.PayerOuFacturer("Dépannage", v.prix, Portefeuille.Categorie.Voiture);
        Change?.Invoke();
        return true;
    }

    /// <summary>Il l'a reprise avant : rien à payer.</summary>
    internal static void Annuler(Voiture v)
    {
        if (v.depannage < 0d) return;
        v.depannage = -1d;
        Portefeuille.Rembourser("Dépannage", v.prix, Portefeuille.Categorie.Voiture);
        Depannee?.Invoke(v, "Dépannage annulé, rien à payer.");
        Change?.Invoke();
    }

    internal static void Finir(Voiture v, string phrase)
    {
        v.depannage = -1d;
        Garer(v);
        Depannee?.Invoke(v, phrase);
    }

    /// <summary>La dépanneuse est passée : la voiture n'était plus là où il l'avait garée.</summary>
    internal static void Introuvable(Voiture v)
    {
        v.depannage = -1d;
        Portefeuille.Rembourser("Dépannage", v.prix, Portefeuille.Categorie.Voiture);
        Depannee?.Invoke(v, "Le dépanneur n'a trouvé aucune voiture à cette place.");
        Change?.Invoke();
    }
}
