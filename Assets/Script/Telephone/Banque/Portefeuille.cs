using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// L'argent du joueur (docs/TELEPHONE.md, partie 9) : des espèces dans la poche, et un compte. Toujours en millimes, en nombre entier : un dinar = 1 000 millimes.
/// Une opération est faite en entier ou pas du tout. Tous les montants sont provisoires. Sauvegardé avec le téléphone.
/// </summary>
public static class Portefeuille
{
    public const long Dinar = 1000;
    public enum Categorie { Divers, Voiture, Garage, Loyer, Virement, Credit, Distributeur, Achat, Revenu }

    /// <summary>Une ligne de l'historique. Négatif : sorti du compte.</summary>
    [Serializable] public class Operation { public string nom = ""; public long montant; public Categorie categorie; public double quand; }
    [Serializable] public class Facture { public string nom = ""; public long montant; public Categorie categorie; public double recue, limite; public bool rappelee; }
    /// <summary>Un seul à la fois. reste : ce qu'il doit encore. prochain : jour du prochain versement.</summary>
    [Serializable] public class Emprunt { public long montant, reste, versement; public int prochain, manques; }
    [Serializable] private class Donnees
    {
        public bool commence, bloque;
        public long especes, compte;
        public List<Operation> operations = new List<Operation>();
        public List<Facture> factures = new List<Facture>();
        public Emprunt credit = new Emprunt();
    }

    private const string Cle = "banque";
    private const int Maximum = 200;
    private const long EspecesDeDepart = 350 * Dinar, CompteDeDepart = 1250500;
    private static Donnees d = new Donnees();

    public static long Especes => d.especes;
    public static long Compte => d.compte;
    /// <summary>La plus récente en premier.</summary>
    public static IReadOnlyList<Operation> Operations => d.operations;
    public static IReadOnlyList<Facture> Factures => d.factures;
    /// <summary>Null : aucun crédit en cours.</summary>
    public static Emprunt Credit => d.credit.reste > 0 ? d.credit : null;
    /// <summary>Deux versements manqués : plus de nouveau crédit.</summary>
    public static bool CreditBloque => d.bloque;
    public static event Action Change;
    /// <summary>La banque a quelque chose à dire : titre, puis texte.</summary>
    public static event Action<string, string> Avis;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() { d = new Donnees(); Change = null; Avis = null; Depart(); }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
    private static void Brancher()
    {
        EtatTelephone.AvantDEnregistrer += () => EtatTelephone.Actuel.Ecrire(Cle, d);
        EtatTelephone.Charge += Relire;
        Relire();
    }

    private static void Relire() { d = EtatTelephone.Actuel.Lire<Donnees>(Cle); Depart(); Recaler(); Change?.Invoke(); }

    // La banque ouvre à 8 h : versements et rappels se font à ce moment-là, pas en pleine nuit
    private const float Ouverture = 8f;
    private static HeureJeu.RendezVous ouvre;
    /// <summary>Prévoit la prochaine ouverture. À rappeler si l'heure est changée à la main.</summary>
    public static void Recaler()
    {
        if (ouvre != null) HeureJeu.Annuler(ouvre);
        double attente = HeureJeu.Attente(Ouverture);
        ouvre = HeureJeu.Prevoir(HeureJeu.Total + (attente < 0.001d ? 24d : attente), () => { ouvre = null; Jour(); Recaler(); });
    }
    private static void Depart() { if (!d.commence) (d.commence, d.especes, d.compte) = (true, EspecesDeDepart, CompteDeDepart); }

    /// <summary>« 1 250,500 DT »</summary>
    public static string Ecrire(long millimes)
    {
        long a = Math.Abs(millimes);
        return $"{(millimes < 0 ? "-" : "")}{Milliers(a / Dinar)},{a % Dinar:000} DT";
    }
    /// <summary>« 120 DT » : sans les millimes quand il n'y en a pas.</summary>
    public static string Court(long millimes) => millimes % Dinar == 0 ? $"{(millimes < 0 ? "-" : "")}{Milliers(Math.Abs(millimes) / Dinar)} DT" : Ecrire(millimes);
    private static string Milliers(long n) => n.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture).Replace(',', ' ');

    // ------------------------------------------------------------------
    // Opérations
    // ------------------------------------------------------------------

    private static void Noter(string nom, long montant, Categorie c)
    {
        d.operations.Insert(0, new Operation { nom = nom, montant = montant, categorie = c, quand = HeureJeu.Total });
        if (d.operations.Count > Maximum) d.operations.RemoveAt(Maximum);
    }

    /// <summary>Sort cette somme du compte. Faux s'il n'y a pas assez : rien n'est changé.</summary>
    public static bool Debiter(string nom, long montant, Categorie c)
    {
        if (montant <= 0 || montant > d.compte) return false;
        d.compte -= montant;
        Noter(nom, -montant, c);
        Change?.Invoke();
        return true;
    }

    public static bool Crediter(string nom, long montant, Categorie c)
    {
        if (montant <= 0) return false;
        d.compte += montant;
        Noter(nom, montant, c);
        Change?.Invoke();
        return true;
    }

    /// <summary>Paie avec le compte, ou laisse une facture à payer dans la semaine. Vrai : payé.</summary>
    public static bool PayerOuFacturer(string nom, long montant, Categorie c)
    {
        if (Debiter(nom, montant, c)) return true;
        Facturer(nom, montant, c, 7d);
        return false;
    }

    /// <summary>jours : pour la payer. Un rappel arrive deux jours avant la fin.</summary>
    public static Facture Facturer(string nom, long montant, Categorie c, double jours)
    {
        var f = new Facture { nom = nom, montant = montant, categorie = c, recue = HeureJeu.Total, limite = HeureJeu.Total + jours * 24d };
        d.factures.Add(f);
        d.factures.Sort((a, b) => a.limite.CompareTo(b.limite));
        Change?.Invoke();
        return f;
    }

    public static bool Payer(Facture f)
    {
        if (f == null || !d.factures.Contains(f) || !Debiter(f.nom, f.montant, f.categorie)) return false;
        d.factures.Remove(f);
        Change?.Invoke();
        return true;
    }

    /// <summary>Le service n'aura pas lieu : la dernière facture ou le paiement de ce nom est annulé.</summary>
    public static void Rembourser(string nom, long montant, Categorie c)
    {
        int i = d.factures.FindLastIndex(f => f.nom == nom && f.montant == montant);
        if (i >= 0) { d.factures.RemoveAt(i); Change?.Invoke(); }
        else Crediter(nom + " annulé", montant, c);
    }

    // --- Espèces : dans la rue seulement ---

    public static bool PayerEnEspeces(long montant)
    {
        if (montant <= 0 || montant > d.especes) return false;
        d.especes -= montant;
        Change?.Invoke();
        return true;
    }
    public static void RecevoirDesEspeces(long montant) { if (montant <= 0) return; d.especes += montant; Change?.Invoke(); }
    /// <summary>Il est battu : une part de ses espèces disparaît. Le compte est protégé.</summary>
    public static long PerdreDesEspeces(float part) { long n = (long)(d.especes * (double)Mathf.Clamp01(part)); d.especes -= n; if (n > 0) Change?.Invoke(); return n; }

    /// <summary>Au distributeur : des espèces vers le compte.</summary>
    public static bool Deposer(long montant)
    {
        if (montant <= 0 || montant > d.especes) return false;
        d.especes -= montant;
        return Crediter("Dépôt", montant, Categorie.Distributeur);
    }
    public static bool Retirer(long montant)
    {
        if (!Debiter("Retrait", montant, Categorie.Distributeur)) return false;
        d.especes += montant;
        Change?.Invoke();
        return true;
    }

    // ------------------------------------------------------------------
    // Crédit : total = montant × 1,15, en 10 versements d'une semaine
    // ------------------------------------------------------------------

    public static (long total, long versement) Cout(long montant) { long total = montant * 115 / 100; return (total, (total + 9) / 10); }

    public static bool Emprunter(long montant)
    {
        if (montant <= 0 || Credit != null || d.bloque) return false;
        var (total, versement) = Cout(montant);
        d.credit = new Emprunt { montant = montant, reste = total, versement = versement, prochain = HeureJeu.Jour + 7 };
        return Crediter("Crédit", montant, Categorie.Credit);
    }

    // Une fois par jour de jeu à l'ouverture, même si le temps est sauté : versements et rappels
    private static void Jour()
    {
        int jour = HeureJeu.Jour;
        while (Credit != null && d.credit.prochain <= jour)
        {
            var c = d.credit;
            long du = Math.Min(c.versement, c.reste);
            c.prochain += 7;
            if (Debiter("Remboursement du crédit", du, Categorie.Credit)) { c.reste -= du; if (c.reste <= 0) Avis?.Invoke("Crédit remboursé", "Merci."); continue; }
            c.manques++;
            if (c.manques >= 2) d.bloque = true;
            Avis?.Invoke("Versement impossible", c.manques >= 2 ? $"{Ecrire(du)} manquent. Nouveaux crédits bloqués." : $"Il manque {Ecrire(du)} pour votre crédit.");
        }
        foreach (var f in d.factures)
        {
            if (f.rappelee || (int)Math.Floor(f.limite / 24d) - jour > 2) continue;
            f.rappelee = true;
            Avis?.Invoke("Facture à payer", $"{f.nom} : {Ecrire(f.montant)}");
        }
        Change?.Invoke();
    }
}
