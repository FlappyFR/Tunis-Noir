using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Les messages (docs/TELEPHONE.md, partie 4). Tout passe par l'agenda de HeureJeu : attendre 10 h ou jouer 10 h donne les mêmes messages.
/// Sans réseau, rien ne part et rien n'arrive ; au retour, tout passe une seule fois, dans l'ordre. L'application Messages ne fait que l'afficher.
/// </summary>
public static class Messagerie
{
    /// <summary>Où en est un message du joueur.</summary>
    public enum Envoi { EnAttente, Envoye, Lu }

    [Serializable]
    public class Message
    {
        public int numero;
        /// <summary>Clé du contact, vide = le joueur.</summary>
        public string auteur = "";
        public string texte = "";
        public double quand;
        /// <summary>Nom d'une photo du joueur, ou vide.</summary>
        public string photo = "";
        public bool lieu;
        public Vector3 place;
        public Envoi etat = Envoi.Envoye;
        /// <summary>Ce qui suit quand le contact l'aura reçu.</summary>
        public string suite = "";
        /// <summary>Phrase que le contact renverra quand il l'aura reçu.</summary>
        public string reponse = "";
        public bool DuJoueur => auteur == "";
    }

    [Serializable]
    public class Conversation
    {
        public string contact = "";
        public List<Message> messages = new List<Message>();
        public int nonLus;
        /// <summary>Fiche dont une réponse est attendue, ou vide.</summary>
        public string question = "";
        /// <summary>Mots à remplacer dans les textes de cette histoire.</summary>
        public string lieu = "", quartier = "";
        public double acte = -1d;
        /// <summary>Il est en train d'écrire (son nom dans un groupe).</summary>
        [NonSerialized] public string ecrit = "";
        public double Dernier => messages.Count > 0 ? messages[messages.Count - 1].quand : 0d;
        public FicheContact Fiche => Repertoire.Trouver(contact);
    }

    private enum Etape { Commence, Arrive, Patience, PartLaPhoto }

    [Serializable]
    private class EnRoute
    {
        public double quand;
        public Etape etape;
        public string contact = "", fiche = "", texte = "";
        public int bulle;
        [NonSerialized] public HeureJeu.RendezVous prevu;
    }

    [Serializable] private class Envoyee { public string fiche; public int jour; }
    [Serializable] private class Attendue { public string fiche; public string lieu = ""; public double quand; }

    [Serializable]
    private class Donnees
    {
        public List<Conversation> conversations = new List<Conversation>();
        public List<EnRoute> enRoute = new List<EnRoute>();
        /// <summary>Arrivés sans réseau : ils attendent, dans l'ordre.</summary>
        public List<EnRoute> retenus = new List<EnRoute>();
        /// <summary>Écrits par le joueur sans réseau, dans l'ordre.</summary>
        public List<int> aEnvoyer = new List<int>();
        public List<Envoyee> envoyees = new List<Envoyee>();
        public List<Attendue> attendues = new List<Attendue>();
        public int numeros, jour = -1, duJour;
        public double dernier = -1000d, dernierActe = -1000d;
    }

    private const string Cle = "messages";
    private const int Memoire = 150;
    private static Donnees donnees = new Donnees();
    private static FicheMessage[] fiches;
    private static readonly List<FicheMessage> ajoutees = new List<FicheMessage>();
    private static HeureJeu.RendezVous tour;
    private static ReglagesTelephone R => ReglagesTelephone.ParDefaut;

    /// <summary>Un message vient d'arriver dans le téléphone.</summary>
    public static event Action<Conversation, Message> Recu;
    /// <summary>Quelque chose a changé dans une conversation (null = toutes).</summary>
    public static event Action<Conversation> Change;
    /// <summary>Le joueur a répondu à cette fiche : numéro de la réponse, ou -1 s'il a laissé passer. Les missions l'écoutent.</summary>
    public static event Action<FicheMessage, int> Repondu;
    /// <summary>Le joueur a envoyé une photo, ou sa position.</summary>
    public static event Action<FicheContact, Message> Partage;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
    private static void Demarrer()
    {
        (Recu, Change, Repondu, Partage, fiches, tour) = (null, null, null, null, null, null);
        ajoutees.Clear();
        EtatTelephone.AvantDEnregistrer += () => EtatTelephone.Actuel.Ecrire(Cle, donnees);
        EtatTelephone.Charge += Relire;
        Reseau.Retour += Passer;
        donnees = new Donnees();
        Relire();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void PremierTour() => ProchainTour();

    private static void Relire()
    {
        foreach (var e in donnees.enRoute) HeureJeu.Annuler(e.prevu);
        donnees = EtatTelephone.Actuel.Lire<Donnees>(Cle);
        foreach (var e in donnees.enRoute.ToArray()) Programmer(e);
        if (tour != null) ProchainTour();
        Change?.Invoke(null);
    }

    // ------------------------------------------------------------------
    // Lire
    // ------------------------------------------------------------------

    public static IEnumerable<FicheMessage> Fiches => (fiches ??= Resources.LoadAll<FicheMessage>("Telephone/Messages")).Concat(ajoutees);
    public static FicheMessage Trouver(string cle) => string.IsNullOrEmpty(cle) ? null : Fiches.FirstOrDefault(f => f.cle == cle);
    /// <summary>Ajoute une fiche créée pendant la partie (essais, mission).</summary>
    public static void Ajouter(FicheMessage f) { if (f != null && !Fiches.Contains(f)) ajoutees.Add(f); }

    /// <summary>La plus récente en premier.</summary>
    public static IEnumerable<Conversation> Conversations => donnees.conversations.Where(c => c.messages.Count > 0 && c.Fiche != null).OrderByDescending(c => c.Dernier).ThenByDescending(c => c.messages[c.messages.Count - 1].numero);
    public static int NonLus { get { int n = 0; foreach (var c in donnees.conversations) n += c.nonLus; return n; } }
    /// <summary>Messages non demandés reçus aujourd'hui.</summary>
    public static int DuJour => donnees.jour == HeureJeu.Jour ? donnees.duJour : 0;
    /// <summary>Le nombre de messages que le réseau retient, dans les deux sens (essais).</summary>
    public static int Retenus => donnees.retenus.Count + donnees.aEnvoyer.Count;

    public static Conversation De(FicheContact contact)
    {
        var c = donnees.conversations.Find(x => x.contact == contact.cle);
        if (c == null) donnees.conversations.Add(c = new Conversation { contact = contact.cle });
        return c;
    }

    /// <summary>La fiche dont le joueur peut choisir une réponse : une question en attente, ou de quoi écrire le premier.</summary>
    public static FicheMessage Reponses(Conversation c)
    {
        if (c.question != "") return Trouver(c.question);
        if (c.ecrit is { Length: > 0 } || donnees.enRoute.Exists(e => e.contact == c.contact && e.etape != Etape.Patience)) return null;
        return Fiches.FirstOrDefault(f => f.origine == OrigineDuMessage.Joueur && f.contact != null && f.contact.cle == c.contact && f.reponses.Length > 0 && Permise(f, HeureJeu.Total));
    }

    /// <summary>Le joueur a la conversation sous les yeux.</summary>
    public static void Lire(Conversation c) { if (c.nonLus == 0) return; c.nonLus = 0; Change?.Invoke(c); }

    // ------------------------------------------------------------------
    // Écrire au joueur
    // ------------------------------------------------------------------

    /// <summary>Une mission envoie ce message. Il passe avant ceux de la vie de tous les jours. Au-delà de 4 dans la journée, il attend le lendemain, sauf si presse.</summary>
    public static void Envoyer(FicheMessage f, bool presse = false)
    {
        if (f == null || f.contact == null) return;
        if (presse) { Lancer(f, HeureJeu.Total); return; }
        donnees.attendues.Add(new Attendue { fiche = f.cle, quand = HeureJeu.Total });
        Choisir(HeureJeu.Total);
    }

    /// <summary>Quelque chose se passe en ville. Les contacts qui ont une fiche pour cela préviennent le joueur.</summary>
    public static void Evenement(string nom, string lieu = "")
    {
        foreach (var f in Fiches)
            if (f.origine == OrigineDuMessage.Ville && f.condition.evenement == nom && Permise(f, HeureJeu.Total, sansHeure: true))
                donnees.attendues.Add(new Attendue { fiche = f.cle, lieu = lieu ?? "", quand = HeureJeu.Total });
        Choisir(HeureJeu.Total);
    }

    /// <summary>Un contact écrit une phrase, sans fiche (il a reçu un virement, le livreur est en bas). Ne compte pas dans les 4 du jour.</summary>
    public static void Dire(FicheContact contact, string texte, float minutes = 0.5f)
    {
        if (contact == null || string.IsNullOrEmpty(texte)) return;
        Ajouter(new EnRoute { quand = HeureJeu.Total + minutes / 60d, etape = Etape.Commence, contact = contact.cle, texte = texte });
    }

    private static void Lancer(FicheMessage f, double total, string lieu = "", ActeDeRue acte = null)
    {
        var c = De(f.contact);
        if (c.question != "") Laisser(c, false); // une nouvelle histoire : l'ancienne question est restée sans réponse
        (c.lieu, c.quartier, c.acte) = (lieu, acte != null ? acte.quartier : "", acte != null ? acte.heure : -1d);
        donnees.envoyees.Add(new Envoyee { fiche = f.cle, jour = (int)Math.Floor(total / 24d) });
        Ajouter(new EnRoute { quand = total + Math.Max(0f, f.delai) / 60d, etape = Etape.Commence, contact = f.contact.cle, fiche = f.cle });
    }

    // ------------------------------------------------------------------
    // Les messages qui partent d'eux-mêmes
    // ------------------------------------------------------------------

    private static void ProchainTour()
    {
        HeureJeu.Annuler(tour);
        tour = HeureJeu.Prevoir(Math.Floor(HeureJeu.Total) + 1d, () => { Choisir(HeureJeu.Total); ProchainTour(); });
    }

    private static bool Permise(FicheMessage f, double total, bool sansHeure = false)
    {
        var k = f.condition;
        if (f.contact == null) return false;
        var s = Repertoire.Etat(f.contact);
        int jour = (int)Math.Floor(total / 24d);
        float h = (float)(total - jour * 24d);
        if (!s.connu || s.bloque || s.mort || s.arrete || jour < k.jourMinimum || s.relation < k.relationMinimum || s.relation > k.relationMaximum) return false;
        if (!sansHeure && (k.aPartirDe <= k.jusqua ? h < k.aPartirDe || h >= k.jusqua : h < k.aPartirDe && h >= k.jusqua)) return false;
        if (k.apres != null && !donnees.envoyees.Exists(e => e.fiche == k.apres.cle)) return false;
        var derniere = donnees.envoyees.FindLast(e => e.fiche == f.cle);
        return derniere == null || !k.uneSeuleFois && jour - derniere.jour >= k.joursDeRepos;
    }

    private static bool Occupee(FicheContact c) => De(c).question != "" || donnees.enRoute.Exists(e => e.contact == c.cle && e.etape != Etape.Patience) || donnees.retenus.Exists(e => e.contact == c.cle);

    // Une fois par heure de jeu, et dès qu'une mission ou un événement le demande
    private static void Choisir(double total)
    {
        int jour = (int)Math.Floor(total / 24d);
        if (donnees.jour != jour) (donnees.jour, donnees.duJour) = (jour, 0);
        // Les missions d'abord, puis la ville. Un événement vieux de 6 h n'intéresse plus personne.
        donnees.attendues.RemoveAll(a => Trouver(a.fiche) is not { } f || f.origine == OrigineDuMessage.Ville && total - a.quand > 6d);
        foreach (var a in donnees.attendues.OrderBy(a => Trouver(a.fiche).origine == OrigineDuMessage.Ville).ToArray())
        {
            if (donnees.duJour >= R.messagesParJour) return;
            var f = Trouver(a.fiche);
            if (f.origine == OrigineDuMessage.Ville && (Repertoire.Vie(f.contact, total) == VieDuContact.Dort || Occupee(f.contact))) continue;
            // Il est déjà en train d'écrire autre chose : une histoire à la fois
            if (donnees.enRoute.Exists(e => e.contact == f.contact.cle && e.etape != Etape.Patience)) continue;
            donnees.attendues.Remove(a);
            Compter(total);
            Lancer(f, total, a.lieu);
        }
        // Une place reste toujours libre pour une mission
        if (donnees.duJour >= R.messagesParJour - 1 || total - donnees.dernier < R.heuresEntreDeuxMessages) return;

        // Ce que le joueur a fait, et qui s'est su : entre 2 h et 2 jours après
        ActeDeRue acte = null;
        foreach (var a in LaRue.Journal)
            if (a.visibilite >= 0.4f && a.heure > donnees.dernierActe && total - a.heure is >= 2d and <= 48d && (acte == null || a.gravite > acte.gravite)) acte = a;
        if (acte != null)
        {
            var f = Fiches.Where(x => x.origine == OrigineDuMessage.Acte && x.condition.bonneAction == acte.positif && acte.gravite >= x.condition.gravite && Permise(x, total) && !Occupee(x.contact) && Repertoire.Vie(x.contact, total) == VieDuContact.Libre)
                .OrderByDescending(x => x.condition.gravite).FirstOrDefault();
            if (f != null) { donnees.dernierActe = acte.heure; Compter(total); Lancer(f, total, "", acte); return; }
        }

        // La vie des contacts : environ « vieParJour » par jour, à une heure imprévisible
        long heure = (long)Math.Floor(total + 1e-6d);
        if (Hasard.De("vie", heure) > R.vieParJour / 13f) return;
        var possibles = Fiches.Where(f => f.origine == OrigineDuMessage.Vie && Permise(f, total) && !Occupee(f.contact) && Repertoire.Vie(f.contact, total) == VieDuContact.Libre).OrderBy(f => f.cle, StringComparer.Ordinal).ToList();
        if (possibles.Count == 0) return;
        Compter(total);
        Lancer(possibles[Hasard.Entier("quelle vie", possibles.Count, heure)], total);
    }

    private static void Compter(double total) { donnees.duJour++; donnees.dernier = total; }

    // ------------------------------------------------------------------
    // En route
    // ------------------------------------------------------------------

    private static void Ajouter(EnRoute e) { donnees.enRoute.Add(e); Programmer(e); }
    private static void Programmer(EnRoute e) => e.prevu = HeureJeu.Prevoir(e.quand, () => { if (donnees.enRoute.Remove(e)) Arriver(e); });

    private static double Secondes(float s) => s * Math.Max(1f, HeureJeu.Vitesse) / 3600d;
    /// <summary>1 s, plus 0,04 s par caractère, 6 s au maximum.</summary>
    public static float TempsDEcriture(string texte) => Mathf.Min(6f, 1f + 0.04f * texte.Length);

    private static string Texte(EnRoute e, Conversation c) => Remplacer(e.fiche != "" ? Trouver(e.fiche) is { } f && e.bulle < f.bulles.Length ? f.bulles[e.bulle].texte : "" : e.texte, c, e.quand);

    private static string Remplacer(string t, Conversation c, double total)
    {
        if (t.IndexOf('{') < 0) return t;
        int ecart = c.acte < 0d ? 0 : (int)Math.Floor(total / 24d) - (int)Math.Floor(c.acte / 24d);
        return t.Replace("{quartier}", c.quartier == "" ? Quartier.Ailleurs : c.quartier).Replace("{lieu}", c.lieu).Replace("{jour}", ecart <= 0 ? "tout à l'heure" : ecart == 1 ? "hier" : "l'autre jour");
    }

    private static void Arriver(EnRoute e)
    {
        var contact = Repertoire.Trouver(e.contact);
        if (contact == null) return;
        var c = De(contact);
        var f = Trouver(e.fiche);
        switch (e.etape)
        {
            case Etape.Commence:
                var auteur = f != null && e.bulle < f.bulles.Length && f.bulles[e.bulle].auteur != null ? f.bulles[e.bulle].auteur : contact;
                var vie = Repertoire.Vie(auteur, e.quand);
                if (vie == VieDuContact.Absent) { c.ecrit = ""; Change?.Invoke(c); return; }
                if (vie == VieDuContact.Dort)
                {
                    // Il répondra à son réveil
                    double matin = Math.Floor(e.quand / 24d) * 24d + auteur.seLeve + 0.1d + 0.4d * Hasard.De("réveil" + auteur.cle, (long)(e.quand / 24d));
                    e.quand = matin > e.quand ? matin : matin + 24d;
                    Ajouter(e);
                    return;
                }
                if (f != null && f.bulles.Length == 0) { Finir(c, f, e.quand); return; }
                foreach (var m in c.messages) if (m.DuJoueur && m.etat == Envoi.Envoye) m.etat = Envoi.Lu;
                c.ecrit = auteur.nom;
                Ajouter(new EnRoute { quand = e.quand + Secondes(TempsDEcriture(Texte(e, c))), etape = Etape.Arrive, contact = e.contact, fiche = e.fiche, texte = e.texte, bulle = e.bulle });
                Change?.Invoke(c);
                break;
            case Etape.Arrive:
                c.ecrit = "";
                bool encore = f != null && e.bulle + 1 < f.bulles.Length;
                if (encore) Ajouter(new EnRoute { quand = e.quand + Secondes(0.7f), etape = Etape.Commence, contact = e.contact, fiche = e.fiche, bulle = e.bulle + 1 });
                if (Barres == 0 || donnees.retenus.Count > 0) { donnees.retenus.Add(e); Change?.Invoke(c); }
                else Livrer(e, c, f);
                break;
            case Etape.Patience:
                if (c.question == e.fiche && f != null) Laisser(c, true);
                break;
            case Etape.PartLaPhoto:
                if (c.messages.Find(m => m.numero == e.bulle) is { } photo) Partir(c, photo);
                break;
        }
    }

    private static void Livrer(EnRoute e, Conversation c, FicheMessage f)
    {
        if (Repertoire.Etat(c.Fiche).bloque) return;
        var auteur = f != null && f.bulles[e.bulle].auteur != null ? f.bulles[e.bulle].auteur : c.Fiche;
        var m = Ecrire(c, auteur.cle, Texte(e, c), e.quand);
        c.nonLus++;
        if (f != null && e.bulle + 1 >= f.bulles.Length) Finir(c, f, HeureJeu.Total);
        Recu?.Invoke(c, m);
        Change?.Invoke(c);
    }

    // Le contact a tout dit : au joueur de répondre, ou la suite vient seule
    private static void Finir(Conversation c, FicheMessage f, double total)
    {
        if (f.reponses.Length > 0)
        {
            c.question = f.cle;
            if (f.patience > 0f) Ajouter(new EnRoute { quand = total + f.patience, etape = Etape.Patience, contact = c.contact, fiche = f.cle });
        }
        else Suivre(f.suite, total);
    }

    private static void Suivre(FicheMessage f, double total)
    {
        if (f == null || f.contact == null) return;
        donnees.envoyees.Add(new Envoyee { fiche = f.cle, jour = (int)Math.Floor(total / 24d) });
        bool occupe = Repertoire.Vie(f.contact, total) == VieDuContact.Travaille;
        Ajouter(new EnRoute { quand = total + f.delai * (occupe ? 4f : 1f) / 60d, etape = Etape.Commence, contact = f.contact.cle, fiche = f.cle });
    }

    // Le silence est une réponse
    private static void Laisser(Conversation c, bool suite)
    {
        var f = Trouver(c.question);
        c.question = "";
        donnees.enRoute.RemoveAll(e => { if (e.etape != Etape.Patience || e.contact != c.contact) return false; HeureJeu.Annuler(e.prevu); return true; });
        if (f == null) return;
        Repertoire.Changer(c.Fiche, f.relationDuSilence);
        Repondu?.Invoke(f, -1);
        if (suite) Suivre(f.suiteDuSilence, HeureJeu.Total);
        Change?.Invoke(c);
    }

    private static Message Ecrire(Conversation c, string auteur, string texte, double quand)
    {
        var m = new Message { numero = ++donnees.numeros, auteur = auteur, texte = texte, quand = quand };
        c.messages.Add(m);
        if (c.messages.Count > Memoire) c.messages.RemoveAt(0);
        return m;
    }

    // ------------------------------------------------------------------
    // Le joueur écrit
    // ------------------------------------------------------------------

    /// <summary>Le joueur choisit une des réponses proposées (voir Reponses).</summary>
    public static void Repondre(Conversation c, int choix)
    {
        var f = Reponses(c);
        if (f == null || choix < 0 || choix >= f.reponses.Length) return;
        var r = f.reponses[choix];
        if (f.origine == OrigineDuMessage.Joueur) donnees.envoyees.Add(new Envoyee { fiche = f.cle, jour = HeureJeu.Jour });
        c.question = "";
        donnees.enRoute.RemoveAll(e => { if (e.etape != Etape.Patience || e.contact != c.contact) return false; HeureJeu.Annuler(e.prevu); return true; });
        Repertoire.Changer(c.Fiche, r.relation);
        var m = Ecrire(c, "", Remplacer(r.texte, c, HeureJeu.Total), HeureJeu.Total);
        m.suite = r.suite != null ? r.suite.cle : "";
        Repondu?.Invoke(f, choix);
        Expedier(c, m);
    }

    public static Message EnvoyerPhoto(FicheContact contact, string photo)
    {
        var c = De(contact);
        var m = Ecrire(c, "", "Photo", HeureJeu.Total);
        m.photo = photo;
        Expedier(c, m);
        return m;
    }

    /// <summary>Le joueur envoie un texte venu d'une autre application. reponse : ce que le contact renvoie, ou vide.</summary>
    public static Message EnvoyerTexte(FicheContact contact, string texte, string reponse = "")
    {
        var c = De(contact);
        var m = Ecrire(c, "", texte, HeureJeu.Total);
        m.reponse = reponse ?? "";
        Expedier(c, m);
        return m;
    }

    public static Message EnvoyerLieu(FicheContact contact, Vector3 place)
    {
        var c = De(contact);
        var m = Ecrire(c, "", "Ma position : " + Quartier.De(place), HeureJeu.Total);
        (m.lieu, m.place) = (true, place);
        Expedier(c, m);
        return m;
    }

    private static int Barres => Telephone.DuJoueur != null ? Reseau.Barres(Telephone.DuJoueur.transform.position) : 4;

    private static void Expedier(Conversation c, Message m)
    {
        int barres = Barres;
        m.etat = Envoi.EnAttente;
        if (barres == 0 || donnees.aEnvoyer.Count > 0) donnees.aEnvoyer.Add(m.numero);
        // Une photo met du temps à partir quand le réseau est faible
        else if (m.photo != "" && barres <= 2) Ajouter(new EnRoute { quand = HeureJeu.Total + Secondes(R.photoLente * (3 - barres)), etape = Etape.PartLaPhoto, contact = c.contact, bulle = m.numero });
        else { Partir(c, m); return; }
        Change?.Invoke(c);
    }

    private static void Partir(Conversation c, Message m)
    {
        if (m.etat != Envoi.EnAttente) return;
        m.etat = Envoi.Envoye;
        var contact = c.Fiche;
        if (m.suite != "") Suivre(Trouver(m.suite), HeureJeu.Total);
        else if (!string.IsNullOrEmpty(m.reponse)) { Dire(contact, m.reponse, 2f); m.reponse = ""; }
        else if (m.photo != "" || m.lieu)
        {
            Partage?.Invoke(contact, m);
            var mots = m.photo != "" ? contact.recoitUnePhoto : contact.recoitUnLieu;
            if (mots != null && mots.Length > 0 && c.question == "") Dire(contact, mots[Hasard.Entier("réaction" + c.contact, mots.Length, m.numero)], 1.5f);
        }
        Change?.Invoke(c);
    }

    /// <summary>Le réseau est là : tout ce qui attendait passe, une seule fois et dans l'ordre.</summary>
    public static void Passer()
    {
        if (Retenus == 0 || Barres == 0) return;
        var partent = donnees.aEnvoyer.ToArray();
        donnees.aEnvoyer.Clear();
        foreach (int n in partent)
            foreach (var c in donnees.conversations)
                if (c.messages.Find(m => m.numero == n) is { } m) { Partir(c, m); break; }
        var arrivent = donnees.retenus.ToArray();
        donnees.retenus.Clear();
        foreach (var e in arrivent) if (Repertoire.Trouver(e.contact) is { } contact) Livrer(e, De(contact), Trouver(e.fiche));
    }

    /// <summary>Vide toutes les conversations (essais, nouvelle partie).</summary>
    public static void Oublier()
    {
        foreach (var e in donnees.enRoute) HeureJeu.Annuler(e.prevu);
        donnees = new Donnees();
        ajoutees.Clear();
        if (tour != null) ProchainTour();
        Change?.Invoke(null);
    }

    /// <summary>L'heure vient d'être réglée à la main (essais) : le prochain tour repart de là.</summary>
    public static void Recaler() => ProchainTour();
}
