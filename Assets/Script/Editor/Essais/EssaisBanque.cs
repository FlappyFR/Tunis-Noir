using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Banque et distributeur (docs/TELEPHONE.md, partie 9).</summary>
public static class EssaisBanque
{
    private const string G = "Banque";
    private const long D = Portefeuille.Dinar;

    [Essai(G, 510)]
    public static async Awaitable MilleOperations(Banc b)
    {
        await EssaisNotifications.Poche(b);
        var r = new System.Random(4);
        long poche = Portefeuille.Especes, compte = Portefeuille.Compte;
        bool exact = true, negatif = false;
        int faites = 0, refusees = 0;
        for (int i = 0; i < 1000; i++)
        {
            long m = r.Next(1, 900000);
            long total = poche + compte;
            bool fait;
            switch (r.Next(8))
            {
                case 0: fait = Portefeuille.Debiter("Essai", m, Portefeuille.Categorie.Achat); if (fait) compte -= m; break;
                case 1: fait = Portefeuille.Crediter("Essai", m, Portefeuille.Categorie.Revenu); if (fait) compte += m; break;
                case 2: fait = Portefeuille.Deposer(m); if (fait) { compte += m; poche -= m; } break;
                case 3: fait = Portefeuille.Retirer(m); if (fait) { compte -= m; poche += m; } break;
                case 4: fait = Portefeuille.PayerEnEspeces(m); if (fait) poche -= m; break;
                case 5: Portefeuille.RecevoirDesEspeces(m); poche += m; fait = true; break;
                case 6: { var f = Portefeuille.Facturer("Facture", m, Portefeuille.Categorie.Garage, 7d); fait = Portefeuille.Payer(f); if (fait) compte -= m; break; }
                default: { long perdu = Portefeuille.PerdreDesEspeces(0.1f); poche -= perdu; fait = perdu > 0; break; }
            }
            if (fait) faites++; else refusees++;
            exact &= poche == Portefeuille.Especes && compte == Portefeuille.Compte;
            negatif |= Portefeuille.Especes < 0 || Portefeuille.Compte < 0;
        }
        b.Vrai("mille opérations au hasard : juste au millime près", exact && !negatif, $"{faites} faites, {refusees} refusées, {Portefeuille.Ecrire(Portefeuille.Compte)} et {Portefeuille.Ecrire(Portefeuille.Especes)}");
        b.Vrai("200 lignes au plus dans l'historique", Portefeuille.Operations.Count == 200);
        long a = Portefeuille.Especes, c = Portefeuille.Compte;
        EtatTelephone.Enregistrer(); Portefeuille.Crediter("x", 5, 0); EtatTelephone.Charger(); await b.Image();
        b.Vrai("sauvegardé et relu au millime près", Portefeuille.Especes == a && Portefeuille.Compte == c);
        b.Vrai("écriture", Portefeuille.Ecrire(1250500) == "1 250,500 DT" && Portefeuille.Ecrire(-5) == "-0,005 DT" && Portefeuille.Court(2300 * D) == "2 300 DT", Portefeuille.Ecrire(1250500));
    }

    // La ligne ou le bouton qui porte ce texte
    private static ElementTelephone Element(Telephone t, string texte) => t.Ecran.Page.Elements.FirstOrDefault(e => e.zone != null && (e.zone.name == texte || e.zone.GetComponentsInChildren<UnityEngine.UI.Text>().Any(x => x.text == texte)));

    // Repart d'un état neuf avec cette somme sur le compte
    private static void Neuf(long compte)
    {
        if (Portefeuille.Compte > 0) Portefeuille.Debiter("Essai", Portefeuille.Compte, 0);
        if (compte > 0) Portefeuille.Crediter("Essai", compte, 0);
    }

    [Essai(G, 511)]
    public static async Awaitable CreditDeDeuxMille(Banc b)
    {
        var t = await EssaisNotifications.Poche(b);
        HeureJeu.Regler(10, 9f); Messagerie.Recaler(); Portefeuille.Recaler();
        Neuf(1000 * D);
        b.Vrai("2 000 empruntés, 2 300 à rendre", Portefeuille.Emprunter(2000 * D) && Portefeuille.Compte == 3000 * D && Portefeuille.Credit.reste == 2300 * D && Portefeuille.Credit.versement == 230 * D);
        b.Vrai("un seul à la fois", !Portefeuille.Emprunter(500 * D));
        int versements = 0; bool juste = true;
        for (int s = 0; s < 12; s++)
        {
            long avant = Portefeuille.Compte;
            HeureJeu.Avancer(24d * 7d); await b.Image();
            if (Portefeuille.Compte != avant) { versements++; juste &= avant - Portefeuille.Compte == 230 * D; }
        }
        b.Vrai("dix versements de 230, puis plus rien", versements == 10 && juste && Portefeuille.Credit == null && Portefeuille.Compte == 700 * D, $"{versements} versements, reste {Portefeuille.Ecrire(Portefeuille.Compte)}");
        // Sauter dix semaines d'un coup : pareil
        Portefeuille.Emprunter(2000 * D);
        HeureJeu.Avancer(24d * 71d); await b.Image();
        b.Vrai("dix semaines d'un coup : même résultat", Portefeuille.Credit == null && Portefeuille.Compte == 400 * D, Portefeuille.Ecrire(Portefeuille.Compte));
        // Deux versements manqués
        Portefeuille.Emprunter(1000 * D); Neuf(0);
        HeureJeu.Avancer(24d * 7d); await b.Image();
        bool un = Portefeuille.Credit.manques == 1 && !Portefeuille.CreditBloque;
        HeureJeu.Avancer(24d * 7d); await b.Image();
        b.Vrai("deux versements manqués : crédits bloqués, rien n'est perdu", un && Portefeuille.CreditBloque && Portefeuille.Credit.reste == 1150 * D, $"{Portefeuille.Credit.manques} manqués");
        b.Vrai("la banque prévient", t.Notifications.EnAttente.Any(n => n.titre == "Versement impossible"));
        // Une facture : rappel deux jours avant
        Neuf(500 * D);
        var f = Portefeuille.Facturer("Garage", 90 * D, Portefeuille.Categorie.Garage, 7d);
        HeureJeu.Avancer(24d * 4d); await b.Image(); bool tot = f.rappelee;
        HeureJeu.Avancer(24d * 1.5d); await b.Image();
        b.Vrai("rappel de facture deux jours avant, pas plus tôt", !tot && f.rappelee && !Portefeuille.Payer(null) && Portefeuille.Payer(f) && Portefeuille.Factures.Count == 0);
        t.RangerTout(true); await b.Attendre(0.2f);
    }

    [Essai(G, 512)]
    public static async Awaitable VirementEtReseau(Banc b)
    {
        var t = await EssaisNotifications.Poche(b);
        HeureJeu.Regler(3, 11f); Messagerie.Recaler(); Portefeuille.Recaler();
        Portefeuille.Debiter("Station Agil", 45 * D + 300, Portefeuille.Categorie.Voiture);
        Portefeuille.Crediter("Paie", 620 * D, Portefeuille.Categorie.Revenu);
        Portefeuille.Facturer("Dépannage", 120 * D, Portefeuille.Categorie.Garage, 7d);
        t.Sortir(); await b.Jusqua(() => t.Pret, 2f); t.Ouvrir("banque"); await b.Attendre(0.4f);
        await EssaisEcranTelephone.Copier(b, t, "banque_accueil");
        Element(t, "Solde").valider(); await b.Attendre(0.3f);
        await EssaisEcranTelephone.Copier(b, t, "banque_cache");
        Element(t, "Solde").valider(); await b.Attendre(0.2f);
        Element(t, "Virement").valider(); await b.Attendre(0.3f);
        Element(t, "Slim").valider(); await b.Attendre(0.3f);
        Element(t, "+50").valider(); await b.Attendre(0.2f);
        await EssaisEcranTelephone.Copier(b, t, "banque_virement");
        long avant = Portefeuille.Compte;
        // Le réseau tombe pendant qu'il garde le doigt appuyé
        await Choisir(b, t, "Garder appuyé pour envoyer");
        b.Appuyer(Key.Enter); await b.Attendre(0.5f);
        Reseau.CouperReseau(null, 1.0); await b.Attendre(0.8f); b.Relacher(Key.Enter); await b.Attendre(0.3f);
        await EssaisEcranTelephone.Copier(b, t, "banque_sans_reseau");
        b.Vrai("réseau coupé pendant le virement : refusé, rien n'est débité", Portefeuille.Compte == avant && t.Barres == 0, $"{Portefeuille.Ecrire(Portefeuille.Compte)}");
        Reseau.Retablir(); await b.Attendre(0.6f);
        // Relâché trop tôt : rien
        await Choisir(b, t, "Garder appuyé pour envoyer");
        b.Appuyer(Key.Enter); await b.Attendre(0.5f); b.Relacher(Key.Enter); await b.Attendre(0.3f);
        bool tot = Portefeuille.Compte == avant;
        b.Appuyer(Key.Enter); await b.Attendre(1.2f); b.Relacher(Key.Enter); await b.Attendre(0.3f);
        b.Vrai("gardé 1 s : envoyé", tot && Portefeuille.Compte == avant - 50 * D, Portefeuille.Ecrire(avant - Portefeuille.Compte));
        await EssaisEcranTelephone.Copier(b, t, "banque_envoye");
        for (int i = 0; i < 8; i++) { HeureJeu.Avancer(0.05d); await b.Attendre(0.1f); }
        b.Vrai("Slim répond par message", Messagerie.De(Repertoire.Trouver("slim")).messages.Any(m => m.texte.StartsWith("Reçu")));
        t.RangerTout(true); await b.Attendre(0.3f);
        t.Sortir(); await b.Jusqua(() => t.Pret, 2f); t.Ouvrir("banque"); await b.Attendre(0.4f);
        t.Trouver<ApplicationBanque>().RevenirAuDebut(); await b.Attendre(0.3f);
        Element(t, "Crédit").valider(); await b.Attendre(0.3f);
        await EssaisEcranTelephone.Copier(b, t, "banque_credit");
        t.Trouver<ApplicationBanque>().RevenirAuDebut(); await b.Attendre(0.3f);
        Element(t, "Factures").valider(); await b.Attendre(0.3f);
        await EssaisEcranTelephone.Copier(b, t, "banque_factures");
        t.RangerTout(true); await b.Attendre(0.2f);
    }

    private static async Awaitable Choisir(Banc b, Telephone t, string nom)
    {
        for (int i = 0; i < 14 && t.Ecran.Choisi != Element(t, nom); i++) { await b.Taper(Key.DownArrow); await b.Attendre(0.06f); }
    }

    [Essai(G, 513)]
    public static async Awaitable AuDistributeurDeRue(Banc b)
    {
        await EssaisNotifications.Poche(b);
        HeureJeu.Regler(3, 11f);
        Neuf(1000 * D);
        await b.Placer(new Vector3(-140f, 0f, -140f), 0f);
        var o = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Environment/Distributeur/Distributeur.prefab"));
        var x = o.GetComponent<Distributeur>();
        // Face au joueur, à 2 m
        o.transform.rotation = Quaternion.FromToRotation(x.Face, Vector3.forward) * o.transform.rotation;
        o.transform.position += b.Pos + new Vector3(0.4f, 0f, 1.9f) - x.debout.position;
        await b.Attendre(0.4f);
        var g = b.Joueur.GetComponent<AuDistributeur>();
        b.Vrai("à portée : E", g.APortee == x && g.Message != "", g.Message);
        b.Cliche("distributeur_seul", x.debout.position + new Vector3(-0.9f, 1.55f, -1.0f), x.clavier.position, 46f);
        long poche = Portefeuille.Especes, compte = Portefeuille.Compte;
        await b.Taper(Key.E);
        await b.Jusqua(() => g.Actuelle == AuDistributeur.Etape.Choix, 6f);
        Vector3 v = Vector3.ProjectOnPlane(b.Pos - x.debout.position, Vector3.up);
        b.Vrai("il y va et s'arrête devant", g.Actuelle == AuDistributeur.Etape.Choix && v.magnitude < 0.12f && Vector3.Angle(b.Joueur.transform.forward, x.Face) < 6f, $"{v.magnitude * 100f:0} cm, {Vector3.Angle(b.Joueur.transform.forward, x.Face):0}°");
        Vector3 cote = x.debout.position + new Vector3(-0.62f, 1.75f, -0.62f), vise = x.clavier.position + Vector3.up * -0.04f;
        b.OuvrirPlanche(560, 420, 3, 2);
        await b.Attendre(0.4f); await b.FinImage(); b.PhotoMonde(cote, vise, 52f); b.Ecran("distributeur_ecran"); await b.Attendre(0.15f);
        await b.Taper(Key.Enter); await b.Attendre(0.2f); // Retirer
        for (int i = 0; i < 2; i++) { await b.Taper(Key.DownArrow); await b.Attendre(0.1f); } // 100
        await b.FinImage(); b.PhotoMonde(cote, vise, 52f);
        b.Vrai("les montants possibles", g.Lignes.Count == 6 && g.Lignes[g.Choisie].nom == "100 DT", g.Lignes[g.Choisie].nom);
        await b.Taper(Key.Enter);
        await b.Attendre(0.62f); await b.FinImage(); b.PhotoMonde(cote, vise, 52f);
        await b.Jusqua(() => g.Actuelle == AuDistributeur.Etape.Billets, 3f);
        Vector3 droite = x.debout.position + new Vector3(0.78f, 1.5f, -0.25f), billets = x.fente.position + Vector3.up * 0.06f;
        await b.Attendre(1.2f); await b.FinImage(); b.PhotoMonde(droite, billets, 50f);
        bool pasEncore = Portefeuille.Compte == compte;
        await b.Attendre(0.45f); await b.FinImage(); b.PhotoMonde(droite, billets, 50f);
        await b.Attendre(0.4f); await b.FinImage(); b.PhotoMonde(droite, billets, 50f);
        await b.Jusqua(() => g.Actuelle == AuDistributeur.Etape.Choix, 3f);
        b.Vrai("100 DT retirés, au moment où il prend les billets", pasEncore && Portefeuille.Especes == poche + 100 * D && Portefeuille.Compte == compte - 100 * D);
        await b.Attendre(0.3f); b.Ecran("distributeur_fini"); await b.Attendre(0.15f);
        await b.FinImage(); b.PhotoMonde(x.debout.position + new Vector3(1.1f, 1.6f, -1.5f), x.debout.position + Vector3.up * 1.1f, 46f);
        b.FermerPlanche("distributeur_gestes");
        // Reprendre la carte : libre
        await b.Taper(Key.Enter); await b.Jusqua(() => g.Actuelle == AuDistributeur.Etape.Rien, 3f);
        b.Vrai("la carte reprise, il est libre", g.Actuelle == AuDistributeur.Etape.Rien && b.Etats.Corps == null);
        await b.Attendre(0.3f);
        b.Vrai("les touches reviennent au jeu", !CommandesTelephone.Actif);
        Object.Destroy(o); await b.Attendre(0.1f);
    }

    [Essai(G, 514)]
    public static async Awaitable GrosDepotEtInterruption(Banc b)
    {
        await EssaisNotifications.Poche(b);
        await b.Placer(new Vector3(-140f, 0f, -140f), 0f);
        var o = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Environment/Distributeur/Distributeur.prefab"));
        var x = o.GetComponent<Distributeur>();
        o.transform.rotation = Quaternion.FromToRotation(x.Face, Vector3.forward) * o.transform.rotation;
        o.transform.position += b.Pos + new Vector3(0f, 0f, 0.8f) - x.debout.position;
        await b.Attendre(0.3f);
        var g = b.Joueur.GetComponent<AuDistributeur>();
        long compte = Portefeuille.Compte;
        async Awaitable Ouvrir(int ligne) { if (g.Actuelle == AuDistributeur.Etape.Rien) { g.Aller(x); await b.Jusqua(() => g.Actuelle == AuDistributeur.Etape.Choix, 6f); } await b.Attendre(0.15f); g.Lignes[ligne].faire(); await b.Attendre(0.15f); }
        // Interrompu pendant que les billets sortent
        await Ouvrir(0); g.Lignes[0].faire();
        await b.Jusqua(() => g.Actuelle == AuDistributeur.Etape.Billets, 4f); await b.Attendre(0.6f);
        b.Appuyer(Key.S); await b.Attendre(0.3f); b.Relacher(Key.S);
        b.Vrai("il part avant de prendre les billets : rien n'est débité", g.Actuelle == AuDistributeur.Etape.Rien && Portefeuille.Compte == compte && !x.Ouvert);
        await b.Attendre(0.8f);
        // Frappé dans le dos
        await b.Placer(new Vector3(-140f, 0f, -140f), 0f); await b.Attendre(0.3f);
        await Ouvrir(0);
        b.Sante.RecevoirDegats(5f); await b.Attendre(0.2f);
        b.Vrai("un coup l'interrompt", g.Actuelle == AuDistributeur.Etape.Rien && Portefeuille.Compte == compte);
        await b.Attendre(0.8f);
        // Plus de 5 000 d'un coup
        Portefeuille.RecevoirDesEspeces(6000 * D);
        long poche = Portefeuille.Especes;
        await b.Placer(new Vector3(-140f, 0f, -140f), 0f); await b.Attendre(0.3f);
        await Ouvrir(1);
        g.Lignes[g.Lignes.Count - 2].faire(); await b.Attendre(0.4f);
        b.Vrai("plus de 5 000 DT : la banque demande", g.Lignes.Count == 3 && Portefeuille.Compte == compte, string.Join(" / ", g.Lignes.Select(l => l.nom)));
        b.Ecran("distributeur_question"); await b.Attendre(0.2f);
        g.Lignes[2].faire(); await b.Attendre(0.2f);
        bool renonce = Portefeuille.Compte == compte && Portefeuille.Especes == poche;
        await Ouvrir(1); g.Lignes[g.Lignes.Count - 2].faire(); await b.Attendre(0.2f); g.Lignes[0].faire();
        await b.Jusqua(() => g.Actuelle == AuDistributeur.Etape.Billets, 4f); await b.Attendre(1.3f);
        await b.FinImage(); b.Cliche("distributeur_depot", x.debout.position + new Vector3(0.78f, 1.5f, -0.25f), x.fente.position + Vector3.up * 0.06f, 50f);
        await b.Jusqua(() => g.Actuelle == AuDistributeur.Etape.Choix, 4f);
        b.Vrai("renoncer ne change rien, répondre dépose tout", renonce && Portefeuille.Especes == 0 && Portefeuille.Compte == compte + poche && g.Mensonges == 0, Portefeuille.Ecrire(Portefeuille.Compte));
        g.Quitter(); Object.Destroy(o); await b.Attendre(0.3f);
    }
}
