using System;
using System.Linq;
using UnityEngine;

/// <summary>Banque : solde, historique, virements, factures, crédit (docs/TELEPHONE.md, partie 9). L'argent est dans Portefeuille. Déposer et retirer se font à un Distributeur.</summary>
public sealed class ApplicationBanque : ApplicationTelephone
{
    /// <summary>Inventée.</summary>
    public const string NomDeLaBanque = "Dar Flous";
    private const string SansReseau = "Pas de réseau. Rien n'a été débité.";
    private const int ParPage = 20;
    private static readonly Color Vert = ThemeTelephone.Hexa(0x12564A), VertClair = ThemeTelephone.Hexa(0x5CCB8F);

    [Serializable] private class Donnees { public bool cache; public int refus; }
    private Donnees d = new Donnees();
    private FicheContact aQui;
    private int dinars, emprunt = 1, pages = 1;
    private string phrase = "", facture = "";
    private Sante sante;

    protected override void Installee()
    {
        Relire();
        Telephone.gameObject.AddComponent<AuDistributeur>();
        Portefeuille.Change += Redessiner;
        Portefeuille.Avis += Prevenir;
        EtatTelephone.Charge += Relire;
        EtatTelephone.AvantDEnregistrer += Garder;
        if (Telephone.TryGetComponent(out sante)) sante.HorsDeCombat += Battu;
    }
    public override void Retirer()
    {
        Portefeuille.Change -= Redessiner;
        Portefeuille.Avis -= Prevenir;
        EtatTelephone.Charge -= Relire;
        EtatTelephone.AvantDEnregistrer -= Garder;
        if (sante != null) sante.HorsDeCombat -= Battu;
    }
    private void Relire() => d = EtatTelephone.Actuel.Lire<Donnees>("banque_ecran");
    private void Garder() => EtatTelephone.Actuel.Ecrire("banque_ecran", d);
    private void Prevenir(string titre, string texte) => Telephone.Notifications.Envoyer(Fiche.cle, titre, texte);

    // Mis KO par quelqu'un : il peut se faire vider les poches. Le compte, lui, est protégé.
    private void Battu(Sante qui, GameObject auteur)
    {
        if (auteur == null || auteur == qui.gameObject || qui.Issue != Issue.KO) return;
        if (Hasard.De("banque battu", HeureJeu.Jour, (long)HeureJeu.Heure) < 0.6f) Portefeuille.PerdreDesEspeces(0.4f);
    }

    protected override void Ouvre() => (phrase, pages, facture) = ("", 1, "");
    private void Payer() => Telephone.HautParleur.Jouer(ReglagesTelephone.ParDefaut.paiement, 0.5f);
    private bool Reseau => Telephone.Barres > 0;

    // ------------------------------------------------------------------
    // Accueil et historique
    // ------------------------------------------------------------------

    protected override void Accueil(PageTelephone p)
    {
        p.Titre(NomDeLaBanque);
        var c = p.Carte(176f, Vert, () => { d.cache = !d.cache; Redessiner(); });
        c.name = "Solde";
        PageTelephone.Ecrire(c, "Compte", 26f, 24f, 240f, 40f, 26, new Color(1f, 1f, 1f, 0.7f), 1);
        PageTelephone.Icone(c, d.cache ? "e8f5" : "e8f4", p.LargeurUtile - 74f, 18f, 52f, 36, new Color(1f, 1f, 1f, 0.8f));
        PageTelephone.Ecrire(c, d.cache ? "•••••• DT" : Portefeuille.Ecrire(Portefeuille.Compte), 26f, 78f, p.LargeurUtile - 52f, 76f, 50, Color.white, 3, TextAnchor.MiddleLeft, fixe: true).name = "Montant";

        p.Ligne("Virement", null, null, () => { phrase = ""; Aller(Destinataires); }, "e163", ThemeTelephone.Hexa(0x2C6E91), fleche: true);
        int n = Portefeuille.Factures.Count;
        p.Ligne("Factures", null, n > 0 ? n.ToString() : null, () => { phrase = ""; Aller(Factures); }, "ef6e", ThemeTelephone.Hexa(0xA0622B), fleche: true);
        p.Ligne("Crédit", null, Portefeuille.Credit != null ? "En cours" : null, () => { phrase = ""; Aller(Credit); }, "e84f", ThemeTelephone.Hexa(0x6B4C9A), fleche: true);

        p.Section("Dernières opérations");
        if (Portefeuille.Operations.Count == 0) { p.Paragraphe("Aucune opération.", 25, ThemeTelephone.TexteDoux); return; }
        foreach (var o in Portefeuille.Operations.Take(3)) Operation(p, o);
        p.Bouton("Tout l'historique", () => { pages = 1; Aller(Historique); }, false);
    }

    private void Operation(PageTelephone p, Portefeuille.Operation o)
    {
        var c = p.Carte(88f, ecart: 8f);
        const float Droite = 214f;
        PageTelephone.Ecrire(c, o.nom, 24f, 12f, p.LargeurUtile - Droite - 40f, 36f, 27, ThemeTelephone.Texte, 2);
        PageTelephone.Ecrire(c, $"{Jour(o.quand)} · {Nom(o.categorie)}", 24f, 48f, p.LargeurUtile - Droite - 40f, 30f, 22, ThemeTelephone.TexteDoux, 1);
        PageTelephone.Ecrire(c, d.cache ? "•••" : (o.montant > 0 ? "+" : "") + Portefeuille.Ecrire(o.montant), p.LargeurUtile - Droite - 22f, 0f, Droite, 88f, 26, o.montant > 0 ? VertClair : ThemeTelephone.Texte, 2, TextAnchor.MiddleRight);
    }

    private static string Jour(double quand)
    {
        int jour = (int)Math.Floor(quand / 24d), n = HeureJeu.Jour - jour;
        return n <= 0 ? HeureJeu.Ecrire((float)(quand % 24d)) : n == 1 ? "Hier" : Calendrier.Court(jour);
    }

    private static string Nom(Portefeuille.Categorie c) => c switch
    {
        Portefeuille.Categorie.Credit => "Crédit", Portefeuille.Categorie.Divers => "Divers", _ => c.ToString(),
    };

    private void Historique(PageTelephone p)
    {
        p.Titre("Historique");
        int montre = Mathf.Min(pages * ParPage, Portefeuille.Operations.Count);
        for (int i = 0; i < montre; i++) Operation(p, Portefeuille.Operations[i]);
        if (montre < Portefeuille.Operations.Count) p.Bouton("Plus anciennes", () => { pages++; Redessiner(); }, false);
    }

    private void Dire(PageTelephone p) { if (phrase != "") p.Paragraphe(phrase, 25, ThemeTelephone.Danger, 2); }

    // ------------------------------------------------------------------
    // Virement
    // ------------------------------------------------------------------

    private void Destinataires(PageTelephone p)
    {
        p.Titre("Virement", "À qui ?");
        foreach (var x in Repertoire.Connus.Where(x => !x.Groupe && !x.secours))
        {
            var c = x;
            p.Ligne(c.nom, null, null, () => { (aQui, dinars, phrase) = (c, 0, ""); Aller(Montant); }, "e7fd", c.couleur, fleche: true);
        }
    }

    private void Montant(PageTelephone p)
    {
        p.Titre(aQui.nom, d.cache ? "Virement" : "Sur le compte : " + Portefeuille.Ecrire(Portefeuille.Compte));
        var c = p.Carte(150f, Vert);
        PageTelephone.Ecrire(c, Portefeuille.Court(dinars * Portefeuille.Dinar), 0f, 0f, p.LargeurUtile, 150f, 62, Color.white, 3, TextAnchor.MiddleCenter, fixe: true);
        p.Rangee(Ajout(10), Ajout(50), Ajout(100));
        p.Rangee(Ajout(500), Ajout(1000), ("Effacer", () => { (dinars, phrase) = (0, ""); Redessiner(); }, false));
        Dire(p);
        p.Espace(10f);
        if (dinars > 0) p.Bouton("Garder appuyé pour envoyer", Envoyer, icone: "e163", maintien: 1f);
    }

    private (string, Action, bool) Ajout(int n) => ("+" + Portefeuille.Court(n * Portefeuille.Dinar).Replace(" DT", ""), () => { dinars = Mathf.Min(dinars + n, 100000); phrase = ""; Redessiner(); }, false);

    private void Envoyer()
    {
        long m = dinars * Portefeuille.Dinar;
        if (!Reseau) phrase = SansReseau;
        else if (!Portefeuille.Debiter("Virement à " + aQui.nom, m, Portefeuille.Categorie.Virement)) phrase = "Il n'y a pas assez sur le compte.";
        else
        {
            Payer();
            Messagerie.Dire(aQui, $"Reçu, {Portefeuille.Court(m)}. Merci.", 2f);
            (dinars, phrase) = (0, "");
            Aller(Envoye);
            return;
        }
        Redessiner();
    }

    private void Envoye(PageTelephone p)
    {
        p.Espace(170f);
        PageTelephone.Icone(p.Contenu, "e86c", PageTelephone.Marge + (p.LargeurUtile - 150f) * 0.5f, p.Y, 150f, 130, VertClair);
        p.Espace(180f);
        p.Paragraphe($"Envoyé à {aQui.nom}", 36, ThemeTelephone.Texte, 2, TextAnchor.UpperCenter);
        p.Espace(30f);
        p.Bouton("Terminé", RevenirAuDebut);
    }

    // ------------------------------------------------------------------
    // Factures et crédit
    // ------------------------------------------------------------------

    private void Factures(PageTelephone p)
    {
        p.Titre("Factures");
        if (Portefeuille.Factures.Count == 0) { p.Vide("e86c", facture != "" ? facture : "Rien à payer."); return; }
        if (facture != "") p.Paragraphe(facture, 25, VertClair, 2);
        Dire(p);
        foreach (var x in Portefeuille.Factures.ToArray())
        {
            var f = x;
            double reste = f.limite - HeureJeu.Total;
            string quand = reste < 0d ? "En retard" : reste < 24d ? "À payer aujourd'hui" : $"Dans {(int)(reste / 24d)} jour{(reste >= 48d ? "s" : "")}";
            p.Ligne(f.nom, quand, Portefeuille.Ecrire(f.montant), gras: true);
            p.Bouton("Garder appuyé pour payer", () =>
            {
                (phrase, facture) = ("", "");
                if (!Reseau) phrase = SansReseau;
                else if (Portefeuille.Payer(f)) { facture = "Payé."; Payer(); }
                else phrase = "Il n'y a pas assez sur le compte.";
                Redessiner();
            }, false, maintien: 1f);
            p.Espace(10f);
        }
    }

    private static readonly int[] emprunts = { 500, 1000, 2000, 5000 };

    private void Credit(PageTelephone p)
    {
        var c = Portefeuille.Credit;
        p.Titre("Crédit");
        Dire(p);
        if (c != null)
        {
            long total = Portefeuille.Cout(c.montant).total;
            var k = p.Carte(170f, Vert);
            PageTelephone.Ecrire(k, "Reste à rendre", 26f, 22f, 300f, 40f, 26, new Color(1f, 1f, 1f, 0.7f), 1);
            PageTelephone.Ecrire(k, Portefeuille.Ecrire(c.reste), 26f, 58f, p.LargeurUtile - 52f, 60f, 44, Color.white, 3, TextAnchor.MiddleLeft, fixe: true);
            float l = p.LargeurUtile - 52f;
            PageTelephone.Forme(k, 26f, 134f, l, 12f, new Color(1f, 1f, 1f, 0.2f), ThemeTelephone.Arrondi(6));
            float fait = 1f - (float)c.reste / total;
            if (fait > 0f) PageTelephone.Forme(k, 26f, 134f, Mathf.Max(12f, l * fait), 12f, VertClair, ThemeTelephone.Arrondi(6));
            p.Ligne("Prochain versement", Calendrier.Court(c.prochain), Portefeuille.Ecrire(Math.Min(c.versement, c.reste)));
            if (c.manques > 0) p.Ligne("Versements manqués", null, c.manques.ToString());
            return;
        }
        if (Portefeuille.CreditBloque) { p.Paragraphe("Deux versements manqués. La banque ne vous prête plus.", 27, ThemeTelephone.TexteDoux); return; }
        p.Choix("Montant", emprunts.Select(e => Portefeuille.Court(e * Portefeuille.Dinar)).ToArray(), emprunt, n => { (emprunt, phrase) = (n, ""); Redessiner(); });
        long m = emprunts[emprunt] * Portefeuille.Dinar;
        var (a, v) = Portefeuille.Cout(m);
        p.Ligne("À rendre", null, Portefeuille.Court(a));
        p.Ligne("Chaque semaine", "Pendant 10 semaines", Portefeuille.Court(v));
        p.Espace(10f);
        p.Bouton("Garder appuyé pour emprunter", () => { phrase = !Reseau ? SansReseau : Portefeuille.Emprunter(m) ? "" : "Refusé."; Redessiner(); }, icone: "e84f", maintien: 1f);
    }
}
