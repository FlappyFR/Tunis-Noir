using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Les canaux de Chut : complots absurdes, arnaques, affaires louches (docs/TELEPHONE.md, partie 16). On les rejoint par un lien trouvé dans la ville (LienDeChut) ou donné par un ami.
/// Une à trois publications par jour, calculées : même partie, même jour, mêmes publications. Seul ce que fait le joueur est enregistré.
/// </summary>
public static class CanauxDeChut
{
    public enum Avis { YCroire, SeMoquer, Inventer }
    /// <summary>Part du compte qu'une arnaque peut prendre, au plus.</summary>
    public const int PartMaximum = 20;

    public sealed class Publication
    {
        public FicheCanal canal;
        public FichePublication fiche;
        public string texte;
        public int jour, numero;
        public double quand;
        public readonly List<(string pseudo, string texte)> commentaires = new List<(string, string)>();
        public string Cle => $"{jour}.{numero}";
    }

    [Serializable] private class Commentaire { public string canal = "", publication = "", texte = ""; public Avis avis; public int jour; }
    [Serializable] private class Rejoint { public string canal = ""; public double depuis, lu; public bool notifie; }
    [Serializable] private class Paiement { public string canal = ""; public long montant; public double quand; public bool vraie, rendu; }
    [Serializable] private class Donnees
    {
        public List<string> invitations = new List<string>(), interets = new List<string>();
        public List<Rejoint> rejoints = new List<Rejoint>();
        public List<Commentaire> commentaires = new List<Commentaire>();
        public List<Paiement> arnaques = new List<Paiement>();
    }

    private static Donnees d = new Donnees();
    private static FicheCanal[] fiches;
    private static FichePublication[] textes;
    private static HeureJeu.RendezVous prochain;
    public static event Action Change;
    public static event Action<Publication> Publie;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() { d = new Donnees(); fiches = null; textes = null; Change = null; Publie = null; prochain = null; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
    private static void Brancher()
    {
        EtatTelephone.AvantDEnregistrer += () => EtatTelephone.Actuel.Ecrire("chut_canaux", d);
        EtatTelephone.Charge += Relire;
        Relire();
    }
    private static void Relire() { d = EtatTelephone.Actuel.Lire<Donnees>("chut_canaux"); Recaler(); Change?.Invoke(); }

    /// <summary>Tout oublier (essais).</summary>
    public static void Oublier() { d = new Donnees(); Recaler(); Change?.Invoke(); }

    public static IReadOnlyList<FicheCanal> Fiches => fiches ??= Resources.LoadAll<FicheCanal>("Telephone/Chut/Canaux").OrderBy(f => f.cle, StringComparer.Ordinal).ToArray();
    private static FichePublication[] Textes => textes ??= Resources.LoadAll<FichePublication>("Telephone/Chut/Publications").Where(p => p.canal != null).OrderBy(p => p.name, StringComparer.Ordinal).ToArray();
    public static FicheCanal Trouver(string cle) => Fiches.FirstOrDefault(f => f.cle == cle);

    // ------------------------------------------------------------------
    // Rejoindre
    // ------------------------------------------------------------------

    private static Rejoint De(string canal) => d.rejoints.Find(r => r.canal == canal);
    public static bool EstRejoint(FicheCanal c) => c != null && De(c.cle) != null;
    public static IEnumerable<FicheCanal> Rejoints => d.rejoints.Select(r => Trouver(r.canal)).Where(c => c != null);
    public static IEnumerable<FicheCanal> Invitations => d.invitations.Select(Trouver).Where(c => c != null && !EstRejoint(c));

    /// <summary>Le joueur a trouvé ou reçu ce lien. Faux : il l'a déjà.</summary>
    public static bool Inviter(string canal)
    {
        if (Trouver(canal) == null || d.invitations.Contains(canal) || De(canal) != null) return false;
        d.invitations.Add(canal);
        Change?.Invoke();
        return true;
    }
    public static void Rejoindre(FicheCanal c)
    {
        if (c == null || EstRejoint(c)) return;
        d.invitations.Remove(c.cle);
        d.rejoints.Add(new Rejoint { canal = c.cle, depuis = HeureJeu.Total, lu = HeureJeu.Total });
        Recaler();
        Change?.Invoke();
    }
    public static void Quitter(FicheCanal c) { d.rejoints.RemoveAll(r => r.canal == c.cle); Inviter(c.cle); Recaler(); Change?.Invoke(); }

    /// <summary>Sans notification au départ.</summary>
    public static bool Notifie(FicheCanal c) => De(c.cle)?.notifie ?? false;
    public static void Notifier(FicheCanal c, bool oui) { if (De(c.cle) is { } r) { r.notifie = oui; Change?.Invoke(); } }
    public static bool Nouveau(FicheCanal c) => De(c.cle) is { } r && Publications(c, 2).Any(p => p.quand > r.lu);
    public static void Lire(FicheCanal c) { if (De(c.cle) is { } r) r.lu = HeureJeu.Total; }

    // ------------------------------------------------------------------
    // Les publications
    // ------------------------------------------------------------------

    private static readonly string[] habitues = { "pigeon_libre", "3ami_moncef", "la_verite_88", "chokri.tgm", "maman_de_ziad", "expert_en_tout" };
    private static readonly string[] remarques = { "Je le savais.", "Mon cousin confirme.", "Partagez avant que ce soit supprimé.", "Et le fromage alors ?", "Premier.", "J'ai compté, c'est vrai.", "Qui paie pour ça ?", "Je n'ai pas lu mais je suis d'accord." };

    private static int Combien(FicheCanal c, int jour) => 1 + Hasard.Entier("chut combien " + c.cle, 3, jour);

    private static Publication Faire(FicheCanal c, int jour, int k)
    {
        var liste = Textes.Where(t => t.canal == c).ToArray();
        if (liste.Length == 0) return null;
        // Dans un ordre propre à la partie, sans redite proche
        int depart = Hasard.Entier("chut depart " + c.cle, liste.Length, 0);
        var f = liste[(((jour * 3 + k) % liste.Length) + liste.Length + depart) % liste.Length];
        var p = new Publication { canal = c, fiche = f, texte = f.texte, jour = jour, numero = k, quand = jour * 24d + 9d + k * 4.5d + 3.5d * Hasard.De("chut heure " + c.cle, jour, k) };
        // Une invention du joueur, reprise le lendemain une fois sur deux
        if (k == 0 && d.commentaires.Find(x => x.canal == c.cle && x.jour == jour - 1 && x.avis == Avis.Inventer) is { } i && Reprise(c, i.jour)) (p.texte, p.fiche) = ("On nous signale ceci : « " + i.texte + " »", null);
        int n = Hasard.Entier("chut avis " + c.cle, 4, jour, k);
        for (int a = 0; a < n; a++) p.commentaires.Add((habitues[(Hasard.Entier("chut qui " + c.cle, habitues.Length, jour, k) + a) % habitues.Length], remarques[(Hasard.Entier("chut quoi " + c.cle, remarques.Length, jour, k) + a * 3) % remarques.Length]));
        return p;
    }
    public static bool Reprise(FicheCanal c, int jour) => Hasard.De("chut reprise " + c.cle, jour) < 0.5f;

    /// <summary>Celles des derniers jours, la plus récente en premier. Une même phrase n'y est qu'une fois.</summary>
    public static List<Publication> Publications(FicheCanal c, int jours = 5)
    {
        var l = new List<Publication>();
        for (int j = HeureJeu.Jour; j > HeureJeu.Jour - jours && j >= 0; j--)
            for (int k = Combien(c, j) - 1; k >= 0; k--)
                if (Faire(c, j, k) is { } p && p.quand <= HeureJeu.Total && !l.Any(x => x.texte == p.texte)) l.Add(p);
        return l;
    }

    public static void Recaler()
    {
        HeureJeu.Annuler(prochain);
        prochain = null;
        if (d.rejoints.Count == 0 && d.arnaques.All(a => a.rendu)) return;
        double t = double.PositiveInfinity;
        Publication qui = null;
        foreach (var c in Rejoints)
            for (int j = HeureJeu.Jour; j <= HeureJeu.Jour + 1; j++)
                for (int k = 0; k < Combien(c, j); k++)
                    if (Faire(c, j, k) is { } p && p.quand > HeureJeu.Total + 1e-6 && p.quand < t) (t, qui) = (p.quand, p);
        foreach (var a in d.arnaques) if (!a.rendu && a.quand + 24d < t) (t, qui) = (a.quand + 24d, null);
        if (double.IsInfinity(t)) return;
        prochain = HeureJeu.Prevoir(t, () =>
        {
            prochain = null;
            if (qui != null) Publie?.Invoke(qui); else Rendre();
            Recaler();
            Change?.Invoke();
        });
    }

    // ------------------------------------------------------------------
    // Répondre
    // ------------------------------------------------------------------

    /// <summary>Le commentaire du joueur sous cette publication, et la réponse de l'administrateur.</summary>
    public static (string texte, string admin)? MonAvis(Publication p)
    {
        if (d.commentaires.Find(c => c.canal == p.canal.cle && c.publication == p.Cle) is not { } x) return null;
        return (x.texte, x.avis switch { Avis.YCroire => "Merci. Toi, tu as compris.", Avis.SeMoquer => "C'est exactement ce qu'ils veulent que tu dises.", _ => "Je le disais déjà avant toi." });
    }
    public static void Commenter(Publication p, Avis avis)
    {
        if (MonAvis(p) != null) return;
        var inv = p.canal.inventions;
        string t = avis switch { Avis.YCroire => "Enfin quelqu'un qui le dit.", Avis.SeMoquer => "Et ta sœur, elle est remplacée quand ?", _ => inv.Length > 0 ? inv[Hasard.Entier("chut invention " + p.canal.cle, inv.Length, p.jour, p.numero)] : "Et ce n'est pas tout." };
        d.commentaires.Add(new Commentaire { canal = p.canal.cle, publication = p.Cle, avis = avis, texte = t, jour = HeureJeu.Jour });
        if (d.commentaires.Count > 200) d.commentaires.RemoveAt(0);
        Recaler();
        Change?.Invoke();
    }

    /// <summary>« Ça m'intéresse » : enregistré pour les missions à venir. Rien d'autre ne se passe.</summary>
    public static void Interesse(AmorceMission a) { if (a == null || a.cle == "" || d.interets.Contains(a.cle)) return; d.interets.Add(a.cle); Change?.Invoke(); }
    public static bool EstInteresse(AmorceMission a) => a != null && d.interets.Contains(a.cle);
    public static IReadOnlyList<string> Interets => d.interets;

    // ------------------------------------------------------------------
    // Les arnaques
    // ------------------------------------------------------------------

    /// <summary>Ce qu'il demande : son prix, sans jamais dépasser 20 % du compte.</summary>
    public static long Prix(FicheCanal c) => Math.Min(c.prix * Portefeuille.Dinar, Portefeuille.Compte * PartMaximum / 100);
    /// <summary>Jamais deux fois la même.</summary>
    public static bool DejaPaye(FicheCanal c) => d.arnaques.Any(a => a.canal == c.cle);
    /// <summary>Une sur dix est vraie, et paie dix fois la mise.</summary>
    public static bool EstVraie(FicheCanal c) => Hasard.De("chut arnaque " + c.cle, 0) < 0.1f;

    public static bool Payer(FicheCanal c)
    {
        if (c == null || c.prix <= 0 || DejaPaye(c)) return false;
        long m = Prix(c);
        if (!Portefeuille.Debiter(c.nom, m, Portefeuille.Categorie.Divers)) return false;
        d.arnaques.Add(new Paiement { canal = c.cle, montant = m, quand = HeureJeu.Total, vraie = EstVraie(c) });
        Recaler();
        Change?.Invoke();
        return true;
    }

    // Un jour plus tard : l'argent revient, ou il ne reste qu'une trace
    private static void Rendre()
    {
        foreach (var a in d.arnaques)
        {
            if (a.rendu || a.quand + 24d > HeureJeu.Total + 1e-6) continue;
            a.rendu = true;
            if (a.vraie) Portefeuille.Crediter(Trouver(a.canal)?.nom ?? "Inconnu", a.montant * 10, Portefeuille.Categorie.Divers);
        }
    }

    /// <summary>Ce qu'il en est après avoir payé : vide si rien n'a été payé.</summary>
    public static string Suite(FicheCanal c)
    {
        var a = d.arnaques.Find(x => x.canal == c.cle);
        return a == null ? "" : !a.rendu ? "Paiement reçu. Patientez 24 h." : a.vraie ? $"Payé : {Portefeuille.Court(a.montant * 10)}." : c.trace;
    }
    /// <summary>Les traces laissées par ceux qui ont volé le joueur : elles serviront à les retrouver.</summary>
    public static IEnumerable<FicheCanal> Voleurs => d.arnaques.Where(a => a.rendu && !a.vraie).Select(a => Trouver(a.canal)).Where(c => c != null);
}
