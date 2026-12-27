using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>Chut : messages qui s'effacent, marchands, rencontre, canaux (docs/TELEPHONE.md, partie 16).</summary>
public static class EssaisChut
{
    private const string G = "Chut";
    private const long D = Portefeuille.Dinar;

    private static void Heure(int jour, float h) { HeureJeu.Regler(jour, h); Messagerie.Recaler(); Portefeuille.Recaler(); Climat.Recaler(); MessagerieChut.Recaler(); CanauxDeChut.Recaler(); }
    private static ElementTelephone Element(Telephone t, string texte) => t.Ecran.Page.Elements.FirstOrDefault(e => e.zone != null && (e.zone.name == texte || e.zone.GetComponentsInChildren<Text>().Any(x => x.text == texte)));
    private static bool Affiche(Telephone t, string texte) => t.Ecran.Page.Racine.GetComponentsInChildren<Text>().Any(x => x.text.Replace("\n", " ").Contains(texte));
    private static Marchand Nouveau(Marchand.Faux faux = Marchand.Faux.Non) { var m = MessagerieChut.Ajouter(); m.faux = faux; return m; }
    // Le temps passe jusqu'à ce qu'il ait répondu
    private static void Laisser(Marchand m) { for (int i = 0; i < 80 && m.etape == Marchand.Etape.Attend; i++) HeureJeu.Avancer(0.1d); }

    [Essai(G, 530)]
    public static async Awaitable MessagesDeVingtQuatreHeures(Banc b)
    {
        var t = await EssaisNotifications.Poche(b);
        Heure(4, 21.5f);
        var m = Nouveau();
        MessagerieChut.Demander(m); Laisser(m); await b.Image();
        b.Vrai("il répond, après un délai", m.etape == Marchand.Etape.Offre && m.messages.Count == 2 && t.Notifications.EnAttente.Any(n => n.application == "chut" && n.texte == "Nouveau message"), $"{m.messages.Count} messages, {(m.messages[^1].quand - m.messages[0].quand) * 60d:0} min");
        double premier = m.messages[0].quand;
        const string Phrase = "T'as quoi en ce moment";

        // Sauvegardé, relu : encore là
        EtatTelephone.Enregistrer();
        bool ecrit = File.ReadAllText(EtatTelephone.Fichier).Contains(Phrase);
        EtatTelephone.Charger(); await b.Image();
        m = MessagerieChut.Contacts.First();
        b.Vrai("relu avec son compte à rebours", ecrit && m.messages.Count == 2 && System.Math.Abs(MessagerieChut.Reste(m.messages[0]) - (premier + 24d - HeureJeu.Total)) < 1e-6 && m.etape == Marchand.Etape.Offre);

        // Par l'application Réveil : une vraie attente de 21 h 30 à 8 h, puis jusqu'au lendemain 21 h
        var reveil = t.Trouver<ApplicationReveil>();
        async Awaitable Attendre(float h)
        {
            t.Sortir(); await b.Jusqua(() => t.Pret, 2f);
            t.Partager("reveil", new PartageTelephone { sorte = "heure", nombre = h }); await b.Attendre(0.3f);
            b.Vrai($"Réveil s'ouvre sur {h:0} h", t.Ouverte == reveil && Mathf.Abs(reveil.HeureChoisie - h) < 0.01f);
            Element(t, "Attendre").valider();
            await b.Jusqua(() => !t.Attente.EnCours, 16f);
        }
        await Attendre(8f);
        int matin = m.messages.Count;
        for (int i = 0; i < 4 && HeureJeu.Total < premier + 24d; i++) await Attendre(22f);
        b.Vrai("après 24 h passées par Réveil : effacé", matin == 2 && HeureJeu.Total > premier + 24d && !m.messages.Any(x => x.texte.StartsWith(Phrase)), $"{HeureJeu.Total - premier:0.0} h plus tard, {m.messages.Count} restent");

        // Et par un rechargement : la partie reprise plus tard ne le retrouve pas
        MessagerieChut.Renoncer(m); HeureJeu.Avancer(0.1d);
        MessagerieChut.Demander(m); EtatTelephone.Enregistrer();
        HeureJeu.Avancer(23.9d); await b.Image();
        bool presque = m.messages.Any(x => x.texte.StartsWith(Phrase));
        HeureJeu.Avancer(0.2d); await b.Image();
        bool parti = !m.messages.Any(x => x.texte.StartsWith(Phrase));
        EtatTelephone.Enregistrer();
        bool dansLeFichier = File.ReadAllText(EtatTelephone.Fichier).Contains(Phrase);
        EtatTelephone.Charger(); await b.Image();
        b.Vrai("23,9 h : là ; 24,1 h : parti, même du fichier", presque && parti && !dansLeFichier && !MessagerieChut.Contacts.First().messages.Any(x => x.texte.StartsWith(Phrase)));
        t.RangerTout(true); await b.Attendre(0.2f);
    }

    [Essai(G, 531)]
    public static async Awaitable MilleMarchands(Banc b)
    {
        await EssaisNotifications.Poche(b);
        Heure(4, 22f);
        int faux = 0, audessus = 0, horsNombre = 0, vides = 0;
        var paliers = new HashSet<string>();
        for (int i = 0; i < 1000; i++)
        {
            var m = MessagerieChut.Ajouter();
            if (m.faux != Marchand.Faux.Non) faux++;
            foreach (float c in new[] { 12f, 44.9f, 45f, 65f, 85f, 100f })
            {
                m.confiance = c;
                var s = m.Stock(i % 40);
                if (s.Count is < 2 or > 4 || s.Select(x => x.article).Distinct().Count() != s.Count) horsNombre++;
                foreach (var x in s) { var a = Marchand.Article(x.article); if (a.palier > Marchand.PalierDe(c)) audessus++; if (!a.Existe || x.prix <= 0) vides++; paliers.Add(m.Palier + " " + a.cle); }
            }
            MessagerieChut.EnParler(m);
        }
        b.Vrai("6 000 stocks : jamais au-dessus du palier, 2 à 4 objets, tous réels", audessus == 0 && horsNombre == 0 && vides == 0, $"{audessus} au-dessus, {horsNombre} hors nombre, {vides} vides");
        b.Vrai("un contact sur huit est un piège", faux is > 90 and < 165, $"{faux} sur 1000");
        b.Vrai("parler d'eux : ils disparaissent", !MessagerieChut.Contacts.Any());
        var n = Nouveau(); n.confiance = 90f;
        string Texte(int periode) => string.Join(",", n.Stock(periode).Select(x => x.article + x.prix));
        b.Vrai("le même stock trois jours, puis un autre", Marchand.Periode(6) == Marchand.Periode(8) && Marchand.Periode(8) != Marchand.Periode(9) && Texte(2) == Texte(2) && Enumerable.Range(0, 6).Select(Texte).Distinct().Count() >= 5);

        // Une seule négociation ; le faux accepte tout, et répond trop vite
        int oui = 0, ouiFaux = 0; float vrai = 999f, piege = 0f;
        for (int i = 0; i < 100; i++)
        {
            var m = Nouveau(i % 2 == 0 ? Marchand.Faux.Non : Marchand.Faux.Police);
            HeureJeu.Avancer(0.05d);
            if (m.faux == Marchand.Faux.Non) vrai = Mathf.Min(vrai, m.Delai(22f)); else piege = Mathf.Max(piege, m.Delai(22f));
            if (m.Negocier(1000 * D) < 1000 * D) { if (m.faux == Marchand.Faux.Non) oui++; else ouiFaux++; }
        }
        b.Vrai("les indices du faux : trop rapide, accepte tout", ouiFaux == 50 && oui is > 8 and < 35 && piege < vrai, $"vrai {oui}/50 dès {vrai:0.0} min, faux {ouiFaux}/50 en {piege:0.0} min au plus");
        var k = Nouveau();
        Heure(5, 22f);
        MessagerieChut.Demander(k); Laisser(k); MessagerieChut.Choisir(k, 0);
        bool une = MessagerieChut.Negocier(k), deux; Laisser(k); deux = MessagerieChut.Negocier(k);
        b.Vrai("négocier une fois, pas deux", une && !deux && k.etape == Marchand.Etape.Discute);

        // Le tableau de confiance
        MessagerieChut.Accepter(k); Laisser(k);
        float avant = k.confiance;
        b.Vrai("un rendez-vous, au moins trois heures plus tard", k.etape == Marchand.Etape.RendezVous && k.heure - HeureJeu.Total is > 2d and < 28d, $"dans {k.heure - HeureJeu.Total:0.0} h, {k.endroit}");
        HeureJeu.Avancer(k.heure + 3.1d - HeureJeu.Total); await b.Image();
        b.Egal("ne pas venir : -20", k.confiance, avant - 20f, 0.01f);
        b.Vrai("sous 10, il bloque", k.confiance < 10f == k.bloque && k.etape == Marchand.Etape.Libre, $"confiance {k.confiance:0}");
        var c1 = Nouveau(); c1.confiance = 50f; MessagerieChut.Capturer(c1);
        b.Egal("une capture : -15", c1.confiance, 35f, 0.01f);
        foreach (var (retard, attendu) in new[] { (0.2d, 53f), (1d, 50f), (2.5d, 40f) })
        {
            var r = Nouveau(); (r.confiance, r.etape, r.heure, r.choix) = (50f, Marchand.Etape.RendezVous, HeureJeu.Total - retard, new Marchand.Proposition { article = "livres", prix = 60 * D });
            MessagerieChut.Arriver(r); MessagerieChut.Arriver(r);
            b.Egal($"arriver {retard:0.0} h après", r.confiance, attendu, 0.01f);
        }
        MessagerieChut.SuiviParLaPolice = () => true;
        var s1 = Nouveau(); (s1.confiance, s1.etape, s1.heure) = (50f, Marchand.Etape.RendezVous, HeureJeu.Total);
        b.Vrai("suivi par la police : -30, et il s'en va", !MessagerieChut.Arriver(s1) && Mathf.Approximately(s1.confiance, 20f) && s1.etape == Marchand.Etape.Libre);
        MessagerieChut.SuiviParLaPolice = null;
        foreach (var x in MessagerieChut.Contacts.ToArray()) MessagerieChut.EnParler(x);
    }

    [Essai(G, 532)]
    public static async Awaitable RendezVousDeNuit(Banc b)
    {
        var t = await EssaisNotifications.Poche(b);
        await b.Placer(new Vector3(-140f, 0f, -140f), 0f);
        foreach (var x in MessagerieChut.Contacts.ToArray()) MessagerieChut.EnParler(x);
        Heure(6, 12f);
        var g = b.Joueur.GetComponent<ChutDansLaRue>();
        var m = Nouveau(); m.confiance = 40f;
        (m.etape, m.heure, m.place, m.endroit, m.choix) = (Marchand.Etape.RendezVous, HeureJeu.Total + 0.1d, b.Pos + new Vector3(0f, 0f, -26f), "vers le quai", new Marchand.Proposition { article = "livres", prix = 60 * D });
        await b.Jusqua(() => g.Personne != null, 6f); await b.Attendre(0.5f);
        b.Vrai("il attend, apparu hors de la vue", g.Personne != null && g.Avec == m, g.Personne != null ? $"{Vector3.Distance(g.Personne.transform.position, b.Pos):0.0} m" : "personne");
        if (g.Personne == null) return;
        await b.Placer(m.place + new Vector3(0f, 0f, 1.35f), 180f); await b.Attendre(1.2f);
        b.Vrai("à l'heure : +3, et E pour échanger", Mathf.Approximately(m.confiance, 43f) && g.Message == "E : échanger", $"{m.confiance:0} « {g.Message} »");
        // Sans assez d'argent : rien
        if (Portefeuille.Especes > 0) Portefeuille.PayerEnEspeces(Portefeuille.Especes);
        await b.Taper(Key.E); await b.Attendre(0.3f);
        b.Vrai("sans argent : il attend toujours", !g.Echange && m.etape == Marchand.Etape.RendezVous);
        Portefeuille.RecevoirDesEspeces(100 * D);
        int balles = MessagerieChut.Balles + b.Inventaire.Armes();
        Vector3 milieu = (b.Pos + g.Personne.transform.position) * 0.5f + Vector3.up * 1.15f;
        b.OuvrirPlanche(560, 420, 3, 2);
        await b.Taper(Key.E);
        foreach (float quand in new[] { 0.25f, 0.35f, 0.3f, 0.3f, 0.5f })
        {
            await b.Attendre(quand); await b.FinImage();
            b.PhotoMonde(milieu + new Vector3(1.05f, 0.42f, 0f), milieu, 46f);
        }
        await b.Attendre(1.2f); await b.FinImage(); b.PhotoMonde(milieu + new Vector3(2.6f, 0.7f, 2.2f), milieu + new Vector3(0f, -0.2f, -1f), 50f);
        b.FermerPlanche("chut_echange");
        b.Vrai("payé en espèces, 60 DT, +8", Portefeuille.Especes == 40 * D && Mathf.Approximately(m.confiance, 51f) && m.etape == Marchand.Etape.Libre && MessagerieChut.Achats.Count > 0);
        b.Vrai("trente balles de plus", MessagerieChut.Balles + b.Inventaire.Armes() == balles + 30, $"{balles} puis {MessagerieChut.Balles + b.Inventaire.Armes()}");
        b.Vrai("le joueur est libre, il s'en va", !g.Echange && b.Etats.Corps == null && Vector3.Distance(g.Personne.transform.position, b.Pos) > 1.6f);

        // Un faux, et le joueur déjà sur place : il arrive à pied. La police saisit la somme
        Object.Destroy(g.Personne.gameObject); await b.Attendre(0.4f);
        var f = Nouveau(Marchand.Faux.Police);
        await b.Placer(new Vector3(-140f, 0f, -140f), 0f);
        (f.etape, f.heure, f.place, f.choix) = (Marchand.Etape.RendezVous, HeureJeu.Total, b.Pos, new Marchand.Proposition { article = "livres", prix = 30 * D });
        await b.Jusqua(() => g.Avec == f && g.Personne != null, 6f);
        float loin = g.Personne != null ? Vector3.Distance(g.Personne.transform.position, b.Pos) : 0f;
        await b.Jusqua(() => g.Message == "E : échanger", 34f);
        b.Vrai("le joueur attend sur place : il arrive à pied", loin > 20f && g.Message == "E : échanger", $"de {loin:0} m à {(g.Personne != null ? Vector3.Distance(g.Personne.transform.position, b.Pos) : 0f):0.0} m");
        await b.Taper(Key.E); await b.Attendre(0.3f);
        b.Vrai("le faux marchand : 30 DT saisis, contact disparu, rien reçu", Portefeuille.Especes == 10 * D && f.disparu && !MessagerieChut.Contacts.Contains(f) && !g.Echange);
        await b.Placer(new Vector3(-140f, 0f, -140f), 0f);
        await b.Attendre(0.3f);
    }

    private static int Armes(this InventaireArmes i) { int n = 0; for (int k = 1; k < i.NombreDeCases; k++) if (i.Case(k) != null) n += i.Case(k).Etat.reserve; return n; }

    [Essai(G, 533)]
    public static async Awaitable CanauxEtArnaquesDeChut(Banc b)
    {
        var t = await EssaisNotifications.Poche(b);
        Heure(8, 7f);
        b.Vrai("huit canaux, chacun ses publications", CanauxDeChut.Fiches.Count == 8);
        int hors = 0, vides = 0; var amorces = new HashSet<string>();
        foreach (var c in CanauxDeChut.Fiches)
            for (int j = 8; j < 60; j++)
            {
                HeureJeu.Regler(j, 23.99f);
                var l = CanauxDeChut.Publications(c, 1);
                if (l.Count is < 1 or > 3) hors++;
                foreach (var p in l) { if (string.IsNullOrEmpty(p.texte)) vides++; if (p.fiche != null && p.fiche.amorce.cle != "") amorces.Add(p.fiche.amorce.cle); }
            }
        b.Vrai("une à trois publications par jour, cinq points de départ", hors == 0 && vides == 0 && amorces.Count == 5, $"{hors} jours hors nombre, amorces : {string.Join(", ", amorces)}");

        // Rejoindre par un lien, sans notification au départ
        Heure(8, 7f);
        var v = CanauxDeChut.Trouver("verite");
        foreach (var c in CanauxDeChut.Rejoints.ToArray()) CanauxDeChut.Quitter(c);
        CanauxDeChut.Inviter("verite"); CanauxDeChut.Rejoindre(v);
        t.Notifications.ToutEffacer();
        HeureJeu.Avancer(48d); await b.Image();
        bool silence = !t.Notifications.EnAttente.Any(n => n.application == "chut") && CanauxDeChut.Nouveau(v);
        CanauxDeChut.Notifier(v, true); HeureJeu.Avancer(48d); await b.Image();
        b.Vrai("sans notification au départ, avec si on les active", silence && t.Notifications.EnAttente.Any(n => n.application == "chut"));
        CanauxDeChut.Notifier(v, false);

        // Une invention reprise le lendemain
        bool reprise = false; int essais = 0;
        for (; essais < 30 && !reprise; essais++)
        {
            Heure(HeureJeu.Jour + 1, 23.9f);
            var p = CanauxDeChut.Publications(v, 1)[0];
            if (CanauxDeChut.MonAvis(p) != null) continue;
            CanauxDeChut.Commenter(p, CanauxDeChut.Avis.Inventer);
            string dit = CanauxDeChut.MonAvis(p).Value.texte;
            Heure(HeureJeu.Jour + 1, 23.9f);
            reprise = CanauxDeChut.Publications(v, 1).Any(x => x.texte.Contains(dit));
        }
        b.Vrai("une invention du joueur est reprise le lendemain", reprise, $"au bout de {essais} essais");

        // « Ça m'intéresse » : enregistré, et rien d'autre
        CanauxDeChut.Publication u = null;
        for (int i = 0; i < 40 && u == null; i++) { Heure(HeureJeu.Jour + 1, 23.9f); u = CanauxDeChut.Publications(v, 1).FirstOrDefault(p => p.fiche != null && p.fiche.amorce.cle != ""); }
        long compte = Portefeuille.Compte, poche = Portefeuille.Especes; int notes = t.Notifications.EnAttente.Count, missions = CreneauMission.Attendues.Count(), contacts = MessagerieChut.Contacts.Count();
        CanauxDeChut.Interesse(u.fiche.amorce); CanauxDeChut.Interesse(u.fiche.amorce);
        EtatTelephone.Enregistrer(); EtatTelephone.Charger(); await b.Attendre(0.4f);
        b.Vrai("« Ça m'intéresse » : relu, une seule fois, et rien d'autre n'arrive", CanauxDeChut.EstInteresse(u.fiche.amorce) && CanauxDeChut.Interets.Count == 1 && compte == Portefeuille.Compte && poche == Portefeuille.Especes && notes == t.Notifications.EnAttente.Count && missions == CreneauMission.Attendues.Count() && contacts == MessagerieChut.Contacts.Count(), string.Join(", ", CanauxDeChut.Interets));

        // Les arnaques : cent parties, comptes de toutes tailles
        int graine = EtatTelephone.Actuel.graine, trop = 0, vraies = 0, payees = 0, deuxFois = 0, faussesSuites = 0;
        var r = new System.Random(7);
        for (int i = 0; i < 100; i++)
        {
            EtatTelephone.Actuel.graine = 1000 + i * 77;
            CanauxDeChut.Oublier();
            foreach (var c in CanauxDeChut.Fiches.Where(f => f.prix > 0))
            {
                if (Portefeuille.Compte > 0) Portefeuille.Debiter("Essai", Portefeuille.Compte, 0);
                long avant = r.Next(5, 4000000); Portefeuille.Crediter("Essai", avant, 0);
                if (!CanauxDeChut.Payer(c)) continue;
                payees++;
                long perdu = avant - Portefeuille.Compte;
                if (perdu * 5 > avant || perdu <= 0) trop++;
                if (CanauxDeChut.Payer(c)) deuxFois++;
                long reste = Portefeuille.Compte;
                HeureJeu.Avancer(24.01d);
                bool vraie = CanauxDeChut.EstVraie(c);
                if (vraie) vraies++;
                if (vraie ? Portefeuille.Compte != reste + perdu * 10 : Portefeuille.Compte > reste || CanauxDeChut.Suite(c) != c.trace || !CanauxDeChut.Voleurs.Contains(c)) faussesSuites++;
            }
        }
        b.Vrai("300 arnaques : jamais plus de 20 % du compte, jamais deux fois la même", payees > 290 && trop == 0 && deuxFois == 0, $"{payees} payées, {trop} au-dessus");
        b.Vrai("une sur dix est vraie et paie ; les autres laissent une trace", vraies is > 14 and < 50 && faussesSuites == 0, $"{vraies} vraies, {faussesSuites} suites fausses");
        EtatTelephone.Actuel.graine = graine; CanauxDeChut.Oublier();
        Heure(9, 10f);
    }

    [Essai(G, 534)]
    public static async Awaitable EcransDeChut(Banc b)
    {
        var t = await EssaisNotifications.Poche(b);
        foreach (var x in MessagerieChut.Contacts.ToArray()) MessagerieChut.EnParler(x);
        CanauxDeChut.Oublier();
        Heure(9, 22f);
        var app = t.Trouver<ApplicationChut>();
        t.Sortir(); await b.Jusqua(() => t.Pret, 2f); t.Ouvrir("chut"); await b.Attendre(0.3f);
        await EssaisEcranTelephone.Copier(b, t, "chut_vide");
        var m = Nouveau(); m.confiance = 70f; Nouveau();
        foreach (var c in new[] { "verite", "argent", "port", "pont" }) { CanauxDeChut.Inviter(c); if (c != "pont") CanauxDeChut.Rejoindre(CanauxDeChut.Trouver(c)); }
        await b.Attendre(0.2f);
        await EssaisEcranTelephone.Copier(b, t, "chut_accueil");
        Element(t, m.pseudo).valider(); await b.Attendre(0.3f);
        Element(t, "T'as quoi en ce moment ?").valider(); await b.Attendre(0.3f);
        Laisser(m); await b.Attendre(0.3f);
        b.Vrai("la réponse s'affiche, sans notification", Affiche(t, "jai sa la") && m.nonLus == 0 && !t.Notifications.EnAttente.Any(n => n.application == "chut"));
        await EssaisEcranTelephone.Copier(b, t, "chut_offre");
        // Au clavier : premier objet, trop cher, puis je prends
        await b.Taper(Key.UpArrow);
        Element(t, $"{Marchand.Article(m.offre[0].article).nomDeCode}, {Portefeuille.Court(m.offre[0].prix)}").valider(); await b.Attendre(0.2f);
        Element(t, "Trop cher").valider(); await b.Attendre(0.2f); Laisser(m); await b.Attendre(0.3f);
        Element(t, $"Je prends, {Portefeuille.Court(m.choix.prix)}").valider(); await b.Attendre(0.2f); Laisser(m); await b.Attendre(0.3f);
        await EssaisEcranTelephone.Copier(b, t, "chut_rdv");
        Element(t, "Montrer le chemin").valider(); await b.Attendre(0.2f);
        bool repere = RepereDeLieu.Montre == "chut";
        int photos = AlbumPhotos.Toutes.Count; float conf = m.confiance;
        Element(t, "Menu").valider(); await b.Attendre(0.2f);
        Element(t, "Faire une capture d'écran").valider(); await b.Jusqua(() => AlbumPhotos.Toutes.Count > photos, 4f);
        b.Vrai("capture : dans Photos, et il le sait", AlbumPhotos.Toutes.Count == photos + 1 && Mathf.Approximately(m.confiance, conf - 15f));
        await EssaisEcranTelephone.Copier(b, t, "chut_capture");
        Element(t, "Mettre un réveil").valider(); await b.Attendre(0.3f);
        b.Vrai("Réveil s'ouvre à la bonne heure", t.Ouverte == t.Trouver<ApplicationReveil>() && Mathf.Abs(Mathf.DeltaAngle(t.Trouver<ApplicationReveil>().HeureChoisie * 15f, (float)(m.heure % 24d) * 15f)) < 0.2f && repere, $"{t.Ouverte?.Fiche.cle}, {t.Trouver<ApplicationReveil>().HeureChoisie:0.00} pour {m.heure % 24d:0.00}, repère {repere}");
        t.Ouvrir("chut"); await b.Attendre(0.3f); app.RevenirAuDebut(); await b.Attendre(0.2f);
        app.Voir(CanauxDeChut.Trouver("argent")); await b.Attendre(0.3f);
        await EssaisEcranTelephone.Copier(b, t, "chut_arnaque");
        app.Voir(CanauxDeChut.Trouver("verite")); await b.Attendre(0.3f);
        await EssaisEcranTelephone.Copier(b, t, "chut_canal");
        t.Ecran.Page.Elements.First(e => e.zone != null && e.zone.parent == t.Ecran.Page.Contenu).valider(); await b.Attendre(0.3f);
        await EssaisEcranTelephone.Copier(b, t, "chut_une");
        Element(t, "Inventer pire").valider(); await b.Attendre(0.3f);
        b.Vrai("commenté, et l'administrateur a raison", Affiche(t, "Je le disais déjà avant toi."));
        await EssaisEcranTelephone.Copier(b, t, "chut_avis");
        RepereDeLieu.Retirer("chut");
        t.RangerTout(true); await b.Attendre(0.3f);
    }

    [Essai(G, 535)]
    public static async Awaitable LienColleAuMur(Banc b)
    {
        var t = await EssaisNotifications.Poche(b);
        CanauxDeChut.Oublier();
        await b.Placer(new Vector3(-140f, 0f, -140f), 0f);
        var mur = GameObject.CreatePrimitive(PrimitiveType.Cube);
        mur.transform.position = b.Pos + new Vector3(0f, 1.25f, 1f); mur.transform.localScale = new Vector3(4f, 2.5f, 0.2f);
        GameObject Poser(string nom, float x) => Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Environment/Chut/{nom}.prefab"), b.Pos + new Vector3(x, 1.4f, 0.895f), Quaternion.identity);
        var a = Poser("Autocollant", 0.1f); var papier = Poser("Papier", 1.6f);
        await b.Attendre(0.5f);
        var g = b.Joueur.GetComponent<ChutDansLaRue>();
        b.Vrai("devant l'autocollant : E", g.Message == "E : ouvrir le lien", g.Message);
        b.Cliche("chut_autocollants", b.Pos + new Vector3(0.85f, 1.45f, -0.55f), b.Pos + new Vector3(0.85f, 1.38f, 0.9f), 72f);
        await b.Taper(Key.E); await b.Jusqua(() => t.Pret && t.Ouverte != null, 3f);
        b.Vrai("le lien s'ouvre dans Chut, une seule fois", t.Ouverte == t.Trouver<ApplicationChut>() && CanauxDeChut.Invitations.Count() == 1 && a.GetComponent<LienDeChut>().Lu);
        t.RangerTout(true); await b.Attendre(0.8f);
        int avant = MessagerieChut.Contacts.Count();
        await b.Placer(new Vector3(-138.4f, 0f, -140f), 0f); await b.Attendre(0.5f);
        bool lire = g.Message == "E : lire le papier";
        await b.Taper(Key.E); await b.Jusqua(() => t.Pret && t.Ouverte != null, 3f);
        t.RangerTout(true); await b.Attendre(0.8f);
        b.Vrai("le papier donne un contact, une seule fois", lire && MessagerieChut.Contacts.Count() == avant + 1 && g.Message == "", $"{MessagerieChut.Contacts.Count() - avant} contact, « {g.Message} »");
        Object.Destroy(mur); Object.Destroy(a); Object.Destroy(papier); await b.Attendre(0.1f);
    }
}
