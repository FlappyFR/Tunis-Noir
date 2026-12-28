using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Messages (docs/TELEPHONE.md, partie 4).</summary>
public static class EssaisMessages
{
    private const string G = "TelephoneMessages";
    private static FicheContact C(string cle) => Repertoire.Trouver(cle);
    private static FicheMessage M(string cle) => Messagerie.Trouver(cle);

    // Un contact et des fiches qui n'existent que pour l'essai : les vrais textes peuvent changer
    private static FicheMessage Fiche(string cle, FicheContact c, OrigineDuMessage o, float delai, string bulle, params (string texte, float relation, FicheMessage suite)[] reponses)
    {
        var f = ScriptableObject.CreateInstance<FicheMessage>();
        (f.cle, f.contact, f.origine, f.delai, f.bulles) = (cle, c, o, delai, new[] { new FicheMessage.Bulle { texte = bulle } });
        f.reponses = reponses.Select(r => new FicheMessage.Reponse { texte = r.texte, relation = r.relation, suite = r.suite }).ToArray();
        Messagerie.Ajouter(f);
        return f;
    }

    private static void Midi() { HeureJeu.Regler(3, 12.25f); Messagerie.Oublier(); foreach (var c in Repertoire.Tous) { var s = Repertoire.Etat(c); (s.relation, s.connu, s.mort, s.arrete, s.bloque) = (c.relation, c.connuAuDebut, false, false, false); } }

    [Essai(G, 460)]
    public static async Awaitable LesConversations(Banc b)
    {
        var tel = await EssaisNotifications.Poche(b);
        Midi(); HeureJeu.Regler(3, 19.5f); Messagerie.Recaler(); // il ne travaille plus : il répond vite
        b.Vrai("Trois contacts, un groupe de quatre avec le joueur, les secours", Repertoire.Tous.Count(c => !c.Groupe && !c.secours) >= 3 && Repertoire.Tous.Any(c => c.Groupe && c.membres.Length <= 5) && Repertoire.Tous.Any(c => c.secours));
        b.Vrai("Cinq conversations d'essai", new[] { OrigineDuMessage.Histoire, OrigineDuMessage.Vie, OrigineDuMessage.Ville, OrigineDuMessage.Acte }.All(o => Messagerie.Fiches.Any(f => f.origine == o)) && Messagerie.Fiches.Count(f => f.origine < OrigineDuMessage.Joueur) >= 5);
        b.Vrai("Chaque réponse et chaque clé est bonne", Messagerie.Fiches.All(f => f.contact != null && f.cle != "" && f.reponses.All(r => r.texte != "") && f.bulles.All(x => x.texte != "")) && Messagerie.Fiches.Select(f => f.cle).Distinct().Count() == Messagerie.Fiches.Count());
        b.Vrai("« Écrit… » : 1 s, 0,04 s par lettre, 6 s au plus", Mathf.Approximately(Messagerie.TempsDEcriture(new string('a', 25)), 2f) && Messagerie.TempsDEcriture(new string('a', 400)) == 6f);

        // Il écrit, on le voit écrire, le message arrive
        var slim = C("slim");
        float relation = Repertoire.Relation(slim);
        Messagerie.Envoyer(M("cafe_ce_soir"), true);
        var c = Messagerie.De(slim);
        await b.Jusqua(() => c.ecrit != "" && c.ecrit != null, 5f); float t0 = Time.time;
        await b.Jusqua(() => c.messages.Count == 1, 5f);
        b.Egal("Il écrit le temps d'une vraie phrase", Time.time - t0, Messagerie.TempsDEcriture(M("cafe_ce_soir").bulles[0].texte), 0.15f);
        await b.Jusqua(() => c.question != "", 6f);
        b.Vrai("Deux bulles, un bandeau, deux non lus", c.messages.Count == 2 && c.nonLus == 2 && tel.Notifications.Bandeau?.titre == slim.nom);
        await b.Taper(Key.F); await b.Jusqua(() => tel.Main.Pret, 1.5f);
        b.Vrai("Sorti maintenant : la conversation s'ouvre, tout est lu", tel.Ouverte?.Fiche.cle == "messages" && c.nonLus == 0 && tel.Notifications.EnAttente.Count == 0, $"{tel.Ouverte?.Fiche.cle ?? "accueil"}, {c.nonLus} non lu(s), en attente : {string.Join(" / ", tel.Notifications.EnAttente.Select(n => n.titre + " " + n.texte))}");
        await b.Attendre(0.4f); await EssaisEcranTelephone.Copier(b, tel, "messages_question");
        // Répondre à la souris
        await EssaisEcranTelephone.Viser(b, tel, tel.Ecran.Page.Elements[0]); await EssaisEcranTelephone.Cliquer(b);
        b.Vrai("Ma réponse part, et change la relation", c.messages.Count == 3 && c.messages[2].DuJoueur && c.messages[2].texte == M("cafe_ce_soir").reponses[0].texte && Repertoire.Relation(slim) > relation && c.question == "");
        await b.Attendre(0.6f); await b.FinImage();
        b.Vrai("Il écrit à deux mains", tel.Main.ADeuxMains);
        b.OuvrirPlanche(620, 620, 3, 1);
        Vector3 p = b.Pos + b.Joueur.transform.rotation * new Vector3(-0.02f, 1.42f, 0.3f);
        b.PhotoMonde(p + b.Joueur.transform.rotation * new Vector3(0.75f, 0.35f, 0.55f), p, 38f); b.PhotoMonde(p + b.Joueur.transform.rotation * new Vector3(0.05f, 0.25f, -0.62f), p + Vector3.down * 0.03f, 45f); b.PhotoMonde(p + b.Joueur.transform.rotation * new Vector3(0.3f, 0.05f, 2f), p, 38f);
        b.FermerPlanche("messages_deux_mains");
        await b.Jusqua(() => !string.IsNullOrEmpty(c.ecrit), 8f);
        b.Vrai("« Lu », puis il écrit", c.messages[2].etat == Messagerie.Envoi.Lu);
        await b.Attendre(0.3f); await EssaisEcranTelephone.Copier(b, tel, "messages_ecrit");
        await b.Jusqua(() => c.messages.Count == 5, 12f);
        b.Vrai("La suite dépend de la réponse", c.messages[^1].texte == M("cafe_ce_soir_oui").bulles[1].texte && c.nonLus == 0);
        b.Vrai("À l'écran : pas de bandeau pour la conversation ouverte", tel.Notifications.EnAttente.Count == 0 && !tel.Main.ADeuxMains);

        // Ma position, au clavier
        for (int i = 0; i < 4; i++) await b.Taper(Key.DownArrow);
        await b.Taper(Key.Enter); await b.Attendre(0.1f);
        await b.Taper(Key.DownArrow); await b.Taper(Key.UpArrow); await b.Taper(Key.UpArrow); await b.Taper(Key.DownArrow); await b.Taper(Key.Enter); await b.Attendre(0.1f);
        b.Vrai("Ma position part, au clavier", c.messages.Any(m => m.lieu && (m.place - b.Pos).magnitude < 0.5f));
        await b.Jusqua(() => !c.messages[^1].DuJoueur, 15f);
        b.Vrai("Il y réagit", slim.recoitUnLieu.Contains(c.messages[^1].texte));
        await b.Attendre(0.3f); await EssaisEcranTelephone.Copier(b, tel, "messages_position");

        // Un groupe
        Messagerie.Envoyer(M("match_ce_soir"), true); HeureJeu.Avancer(0.5);
        var g = Messagerie.De(C("cafe"));
        b.Vrai("Groupe : trois personnes ont écrit", g.messages.Select(m => m.auteur).Distinct().Count() == 3 && g.question != "");
        tel.Ouverte.OuvrirDepuisUneNotification("cafe"); await b.Attendre(0.4f);
        await EssaisEcranTelephone.Copier(b, tel, "messages_groupe");
        await b.Taper(Key.Backspace); await b.Attendre(0.4f);
        await EssaisEcranTelephone.Copier(b, tel, "messages_liste");
        b.Vrai("Retour : la liste", tel.Ouverte?.Fiche.cle == "messages");
        b.Vrai("La liste est à jour", Messagerie.Conversations.Count() == 2 && Messagerie.NonLus == 0 && tel.Ecran.Page.Elements.Count == 3);
        tel.Ranger(); await b.Attendre(0.6f);

        // Le silence
        Midi();
        Messagerie.Envoyer(M("cafe_ce_soir"), true); HeureJeu.Avancer(0.3);
        c = Messagerie.De(slim); relation = Repertoire.Relation(slim); int reponse = 9;
        Messagerie.Repondu += Note; void Note(FicheMessage f, int n) => reponse = n;
        HeureJeu.Avancer(5.5); bool encore = c.question != "";
        HeureJeu.Avancer(0.8);
        b.Vrai("Sans réponse pendant 6 h : cela compte comme une réponse", encore && c.question == "" && reponse == -1 && Repertoire.Relation(slim) < relation && c.messages[^1].texte == M("cafe_ce_soir_silence").bulles[0].texte);
        Messagerie.Repondu -= Note;
        Midi(); tel.Notifications.ToutEffacer();
    }

    [Essai(G, 461)]
    public static async Awaitable MessagesSansReseau(Banc b)
    {
        var tel = await EssaisNotifications.Poche(b);
        Midi();
        var slim = C("slim");
        var suite = Fiche("essai_suite", slim, OrigineDuMessage.Suite, 1f, "Bien reçu");
        var question = Fiche("essai_question", slim, OrigineDuMessage.Histoire, 0f, "Tu viens ?", ("Oui", 0f, suite), ("Non", 0f, suite));
        var c = Messagerie.De(slim);
        Messagerie.Envoyer(question, true); HeureJeu.Avancer(0.1);
        Reseau.CouperReseau(null, 2.0);
        Messagerie.Repondre(c, 0); Messagerie.EnvoyerLieu(slim, b.Pos); Messagerie.EnvoyerPhoto(slim, "essai");
        for (int i = 1; i <= 3; i++) { Messagerie.Dire(C("mariem"), "Message " + i, 0.1f); HeureJeu.Avancer(0.1); }
        var m = Messagerie.De(C("mariem"));
        HeureJeu.Avancer(1.2);
        b.Vrai("Sans réseau : rien ne part, rien n'arrive", c.messages.Count(x => x.etat == Messagerie.Envoi.EnAttente) == 3 && m.messages.Count == 0 && Messagerie.Retenus == 6 && !c.messages.Any(x => x.texte == "Bien reçu"));
        await b.Attendre(0.7f);
        tel.Sortir(); await b.Jusqua(() => tel.Main.Pret, 1.5f); tel.Ouvrir("messages"); tel.Ouverte.OuvrirDepuisUneNotification("slim"); await b.Attendre(0.4f);
        await EssaisEcranTelephone.Copier(b, tel, "messages_sans_reseau");
        EtatTelephone.Enregistrer(); EtatTelephone.Charger(); // et la partie rechargée au milieu
        c = Messagerie.De(slim); m = Messagerie.De(C("mariem"));
        var ordre = new System.Collections.Generic.List<string>();
        Messagerie.Recu += Noter; void Noter(Messagerie.Conversation x, Messagerie.Message y) => ordre.Add(y.texte);
        HeureJeu.Avancer(0.6);
        b.Vrai("Le réseau revient : trois arrivent, dans l'ordre", m.messages.Select(x => x.texte).SequenceEqual(new[] { "Message 1", "Message 2", "Message 3" }));
        b.Vrai("Les miens sont partis, une seule fois, et il a répondu", c.messages.Count(x => x.DuJoueur) == 3 && c.messages.All(x => x.etat != Messagerie.Envoi.EnAttente) && ordre.Count(x => x == "Bien reçu") == 1);
        HeureJeu.Avancer(3); Messagerie.Passer(); Messagerie.Passer();
        b.Vrai("Rien ne revient deux fois", m.messages.Count == 3 && ordre.Count(x => x.StartsWith("Message")) == 3 && ordre.Count(x => x == "Bien reçu") == 1);
        Messagerie.Recu -= Noter;
        // Un seul trait de réseau : la photo met du temps
        Reseau.Retablir(); tel.Ranger(); await b.Attendre(0.6f);
        var cave = new GameObject("Cave").AddComponent<ZoneReseau>(); cave.transform.position = b.Pos; cave.Definir(1, Vector3.one * 8f);
        var photo = Messagerie.EnvoyerPhoto(slim, "essai"); float t0 = Time.time;
        await b.Jusqua(() => photo.etat != Messagerie.Envoi.EnAttente, 14f);
        b.Egal("Une barre : la photo part avec du retard", Time.time - t0, 10f, 0.4f);
        Object.Destroy(cave.gameObject);
        Midi(); tel.Notifications.ToutEffacer();
    }

    [Essai(G, 462)]
    public static async Awaitable MessagesDuJour(Banc b)
    {
        var tel = await EssaisNotifications.Poche(b);
        // Dix fiches qui voudraient partir à toute heure, pendant 60 jours
        Midi();
        for (int i = 0; i < 10; i++) { var f = Fiche("essai_vie" + i, C(i % 2 == 0 ? "slim" : "hedi"), OrigineDuMessage.Vie, 1f, "Bonjour " + i); (f.condition.uneSeuleFois, f.condition.joursDeRepos, f.condition.aPartirDe, f.condition.jusqua) = (false, 0, 0f, 24f); }
        var recus = new System.Collections.Generic.Dictionary<int, int>(); int nuit = 0, max = 0;
        Messagerie.Recu += Noter; void Noter(Messagerie.Conversation x, Messagerie.Message y) { int j = HeureJeu.Jour; recus[j] = recus.TryGetValue(j, out int n) ? n + 1 : 1; max = Mathf.Max(max, Messagerie.DuJour); if (x.contact == "hedi" && (HeureJeu.Heure < 5.4f || HeureJeu.Heure > 21.6f)) nuit++; }
        for (int i = 0; i < 60; i++) HeureJeu.Avancer(24);
        float moyenne = recus.Values.Sum() / 60f;
        b.Vrai($"Soixante jours : {moyenne:0.0} bulles par jour en moyenne, {max} messages au plus, jamais pendant qu'il dort ({nuit})", moyenne is > 0.8f and < 3f && max <= 3 && nuit == 0);
        // La mission garde sa place, puis attend le lendemain au-delà de 4
        Midi(); Messagerie.Recu -= Noter;
        var slim = C("slim");
        for (int i = 0; i < 6; i++) Fiche("essai_mission" + i, slim, OrigineDuMessage.Histoire, 0f, "Mission " + i);
        for (int i = 0; i < 6; i++) Messagerie.Envoyer(M("essai_mission" + i));
        HeureJeu.Avancer(11);
        int Missions() => Messagerie.De(slim).messages.Count(m => m.texte.StartsWith("Mission"));
        int premierJour = Missions();
        HeureJeu.Avancer(20);
        b.Vrai($"Six messages de mission : {premierJour} le jour même, les autres le lendemain ({Missions()})", premierJour == 4 && Missions() == 6);

        // La ville, et ce que le joueur a fait
        Midi();
        Messagerie.Evenement("avenue bloquée", "l'avenue Bourguiba"); HeureJeu.Avancer(0.5);
        b.Egal("Événement : la phrase dit où", Messagerie.De(C("mariem")).messages.LastOrDefault()?.texte, "Ne passe pas par l'avenue Bourguiba, c'est bloqué");
        Midi(); LaRue.Oublier();
        LaRue.Noter(new ActeDeRue { acte = Acte.TuerHabitant, auteur = b.Joueur.gameObject, quartier = "la Marsa", gravite = 5, heure = HeureJeu.Total, visibilite = 1f });
        HeureJeu.Avancer(1.5); bool tot = Messagerie.De(C("mariem")).messages.Count > 0;
        HeureJeu.Avancer(32);
        var acte = Messagerie.De(C("mariem")).messages;
        b.Vrai("Ce que j'ai fait se sait, mais pas tout de suite : " + string.Join(" / ", acte.Select(x => x.texte)), !tot && acte.Count >= 2 && acte[1].texte.Contains("la Marsa") && acte[0].texte.Contains("{") == false);
        // Un contact mort n'écrit plus et ne lit plus
        Midi(); LaRue.Oublier();
        Repertoire.Etat(slim).mort = true;
        Messagerie.Envoyer(M("cafe_ce_soir"), true); Messagerie.EnvoyerLieu(slim, b.Pos); HeureJeu.Avancer(20);
        b.Vrai("Un mort ne lit pas et ne répond pas", Messagerie.De(slim).messages.Count == 1 && Messagerie.De(slim).messages[0].etat == Messagerie.Envoi.Envoye);
        // La nuit, il répond à son réveil
        Midi(); HeureJeu.Regler(3, 23f); Messagerie.Recaler();
        Messagerie.EnvoyerLieu(C("hedi"), b.Pos); HeureJeu.Avancer(5); int nuitTard = Messagerie.De(C("hedi")).messages.Count; HeureJeu.Avancer(3);
        b.Vrai("Il dort : il répond à son réveil", nuitTard == 1 && Messagerie.De(C("hedi")).messages.Count == 2);

        // Attendre ou jouer : les mêmes messages
        string Partie(int pas) { HeureJeu.Regler(20, 9f); Messagerie.Oublier(); for (int i = 0; i < 10; i++) { var f = Fiche("essai_jour" + i, C(i % 2 == 0 ? "slim" : "hedi"), OrigineDuMessage.Vie, 1f, "Bonjour " + i); (f.condition.uneSeuleFois, f.condition.joursDeRepos, f.condition.aPartirDe, f.condition.jusqua) = (false, 0, 0f, 24f); } foreach (var c in Repertoire.Tous) Repertoire.Etat(c).relation = c.relation; for (int i = 0; i < pas; i++) HeureJeu.Avancer(72d / pas); return string.Join("|", Messagerie.Conversations.SelectMany(c => c.messages).OrderBy(x => x.numero).Select(x => $"{x.auteur}:{x.texte}:{x.quand:0.000}")); }
        string un = Partie(1), mille = Partie(3000);
        b.Vrai($"Trois jours d'un coup ou en 3 000 pas : les mêmes messages ({(un == "" ? 0 : un.Split('|').Length)} et {(mille == "" ? 0 : mille.Split('|').Length)})", un == mille && un != "");
        EtatTelephone.Enregistrer(); EtatTelephone.Charger();
        b.Vrai("Sauvegarder et recharger : conversations identiques", string.Join("|", Messagerie.Conversations.SelectMany(c => c.messages).OrderBy(x => x.numero).Select(x => $"{x.auteur}:{x.texte}:{x.quand:0.000}")) == mille);
        HeureJeu.Regler(1, 10f); Midi(); HeureJeu.Regler(1, 10f); Messagerie.Recaler(); LaRue.Oublier(); tel.Notifications.ToutEffacer();
        await b.Image();
    }
}
