using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Trois contacts, un groupe, les secours et cinq conversations d'essai (menu Tunis Noir > Téléphone). Les fiches déjà là ne sont jamais modifiées :
/// l'équipe peut réécrire les textes directement dans l'inspecteur.
/// </summary>
public static class FabriqueContacts
{
    private const string Contacts = "Assets/Resources/Telephone/Contacts", Messages = "Assets/Resources/Telephone/Messages";

    [MenuItem("Tunis Noir/Téléphone/Préparer les contacts et les messages d'essai")]
    public static string Preparer()
    {
        Directory.CreateDirectory(Contacts);
        Directory.CreateDirectory(Messages);
        AssetDatabase.Refresh();
        var ouvres = JoursDeSemaine.Lundi | JoursDeSemaine.Mardi | JoursDeSemaine.Mercredi | JoursDeSemaine.Jeudi | JoursDeSemaine.Vendredi;
        var slim = Contact("slim", "Slim", "22 415 760", 0x2F6E8F, 72f, 9f, 1f, 11f, 19f, ouvres | JoursDeSemaine.Samedi, new[] { "Haha, mabrouk", "C'est où ça ?" }, new[] { "Ok, j'arrive pas loin", "Behi, je vois où c'est" });
        var mariem = Contact("mariem", "Mariem", "98 203 147", 0x8E4A6B, 64f, 6.5f, 23f, 8f, 16f, ouvres, new[] { "Très joli", "Tu l'as prise quand ?" }, new[] { "D'accord, fais attention à toi", "Ah, tu es là-bas ?" });
        var hedi = Contact("hedi", "Tonton Hédi", "71 336 902", 0x7A6432, 58f, 5.5f, 21.5f, 7f, 14f, ouvres | JoursDeSemaine.Samedi, new[] { "Je vois rien sur ce petit écran", "Belle voiture, ça" }, new[] { "Behi. Reste pas trop tard", "Je connais, à côté du garage" });
        var groupe = Contact("cafe", "Le café du coin", "", 0x4E6B45, 60f, 0f, 24f, 0f, 0f, JoursDeSemaine.Aucun, new[] { "Pas mal" }, new[] { "Ok, on te rejoint" }, groupe: new[] { slim, mariem, hedi });
        var secours = Contact("secours", "Secours", "190", 0xB03A2E, 50f, 0f, 24f, 0f, 0f, JoursDeSemaine.Aucun, null, null, secours: true);

        // 1. La vie du contact, avec une suite selon la réponse
        var oui = Message("cafe_ce_soir_oui", slim, OrigineDuMessage.Suite, 2f, new[] { "Parfait ! 20 h, comme d'habitude", "Et cette fois c'est toi qui payes" });
        var non = Message("cafe_ce_soir_non", slim, OrigineDuMessage.Suite, 3f, new[] { "Barcha travail toujours…", "Bon, une autre fois khouya" });
        var vexe = Message("cafe_ce_soir_silence", slim, OrigineDuMessage.Suite, 1f, new[] { "Ok, j'ai compris. Tu réponds même plus" });
        var cafe = Message("cafe_ce_soir", slim, OrigineDuMessage.Vie, 1f, new[] { "Aslema khouya", "Tu passes au café ce soir ?" });
        if (cafe != null) Repondre(cafe, vexe, ("Oui, garde-moi une place", 3f, oui), ("Pas ce soir, j'ai un truc à faire", -1f, non), ("On verra", 0f, null));

        // 2. La ville
        var merci = Message("avenue_bloquee_suite", mariem, OrigineDuMessage.Suite, 2f, new[] { "De rien. La police fouille tout le monde, passe par derrière" });
        var avenue = Message("avenue_bloquee", mariem, OrigineDuMessage.Ville, 1f, new[] { "Ne passe pas par {lieu}, c'est bloqué" });
        if (avenue != null) { avenue.condition.evenement = "avenue bloquée"; avenue.condition.uneSeuleFois = false; avenue.condition.aPartirDe = 0f; avenue.condition.jusqua = 24f; Repondre(avenue, null, ("Merci, je fais le tour", 1f, merci), ("J'y suis déjà…", 0f, merci)); }

        // 3. Ce que le joueur a fait
        var nie = Message("on_ma_dit_nie", mariem, OrigineDuMessage.Suite, 4f, new[] { "J'espère pour toi", "Ici tout se sait, tu le sais bien" });
        var avoue = Message("on_ma_dit_avoue", mariem, OrigineDuMessage.Suite, 6f, new[] { "Ya rabbi…", "Ne m'écris plus là-dessus. Efface tout" });
        var dit = Message("on_ma_dit", mariem, OrigineDuMessage.Acte, 2f, new[] { "On m'a dit que c'était toi, {jour}", "À {quartier}. C'est vrai ?" });
        if (dit != null) { dit.condition.gravite = 3; dit.condition.uneSeuleFois = false; dit.condition.joursDeRepos = 3; dit.relationDuSilence = -6f; Repondre(dit, null, ("Ce n'est pas moi", -2f, nie), ("Je n'avais pas le choix", -4f, avoue), ("Qui t'a dit ça ?", -3f, nie)); }

        // 4. L'histoire : une mission l'envoie avec Messagerie.Envoyer
        var vient = Message("rendez_vous_garage_oui", hedi, OrigineDuMessage.Suite, 2f, new[] { "Behi. Viens seul, et gare-toi derrière" });
        var vientPas = Message("rendez_vous_garage_non", hedi, OrigineDuMessage.Suite, 5f, new[] { "Comme tu veux. Mais la voiture ne restera pas là jusqu'à demain" });
        var garage = Message("rendez_vous_garage", hedi, OrigineDuMessage.Histoire, 1f, new[] { "Weldi, j'ai quelque chose pour toi au garage", "Passe avant 14 h, après je ferme" });
        if (garage != null) Repondre(garage, vientPas, ("J'arrive", 2f, vient), ("Pas aujourd'hui, tonton", -1f, vientPas));

        // 5. Un groupe
        var match = Message("match_suite", groupe, OrigineDuMessage.Suite, 2f, new[] { "Yalla, on garde une chaise pour toi" });
        if (match != null) match.bulles[0].auteur = slim;
        var soir = Message("match_ce_soir", groupe, OrigineDuMessage.Vie, 1f, new[] { "Qui regarde le match ce soir ?", "Moi je finis tard, gardez-moi une place", "Je viens si personne ne crie dans mes oreilles" });
        if (soir != null) { soir.bulles[0].auteur = slim; soir.bulles[1].auteur = mariem; soir.bulles[2].auteur = hedi; soir.condition.aPartirDe = 15f; soir.condition.uneSeuleFois = false; soir.condition.joursDeRepos = 6; soir.relationDuSilence = 0f; Repondre(soir, null, ("Je viens", 1f, match), ("Pas moi, je dors", 0f, null)); }

        // Le joueur écrit le premier
        var occupe = Message("tu_fais_quoi_suite", slim, OrigineDuMessage.Suite, 3f, new[] { "Rien de spécial, je tiens le magasin", "Passe si tu veux" });
        var quoi = Message("tu_fais_quoi", slim, OrigineDuMessage.Joueur, 0f, new string[0]);
        if (quoi != null) { quoi.condition.uneSeuleFois = false; quoi.condition.joursDeRepos = 1; quoi.condition.aPartirDe = 0f; quoi.condition.jusqua = 24f; Repondre(quoi, null, ("Tu fais quoi ?", 1f, occupe)); }

        AssetDatabase.SaveAssets();
        return $"{Resources.LoadAll<FicheContact>("Telephone/Contacts").Length} contacts, {Resources.LoadAll<FicheMessage>("Telephone/Messages").Length} messages";
    }

    private static FicheContact Contact(string cle, string nom, string numero, int couleur, float relation, float leve, float couche, float de, float a, JoursDeSemaine jours, string[] photo, string[] lieu, FicheContact[] groupe = null, bool secours = false)
    {
        string chemin = $"{Contacts}/{cle}.asset";
        var c = AssetDatabase.LoadAssetAtPath<FicheContact>(chemin);
        if (c != null) return c;
        c = ScriptableObject.CreateInstance<FicheContact>();
        (c.cle, c.nom, c.numero, c.couleur, c.relation, c.seLeve, c.seCouche, c.travailleDe, c.travailleA, c.joursDeTravail, c.secours) = (cle, nom, numero, ThemeTelephone.Hexa(couleur), relation, leve, couche, de, a, jours, secours);
        (c.recoitUnePhoto, c.recoitUnLieu, c.membres) = (photo ?? new string[0], lieu ?? new string[0], groupe ?? new FicheContact[0]);
        AssetDatabase.CreateAsset(c, chemin);
        return c;
    }

    // Rend null si la fiche existe déjà : ses réponses ne sont pas réécrites
    private static FicheMessage Message(string cle, FicheContact contact, OrigineDuMessage origine, float delai, string[] bulles)
    {
        string chemin = $"{Messages}/{cle}.asset";
        if (AssetDatabase.LoadAssetAtPath<FicheMessage>(chemin) is { } deja) return origine == OrigineDuMessage.Suite && deja.reponses.Length == 0 && deja.bulles.All(b => b.auteur == null) ? deja : null;
        var m = ScriptableObject.CreateInstance<FicheMessage>();
        (m.cle, m.contact, m.origine, m.delai) = (cle, contact, origine, delai);
        m.bulles = bulles.Select(t => new FicheMessage.Bulle { texte = t }).ToArray();
        AssetDatabase.CreateAsset(m, chemin);
        return m;
    }

    private static void Repondre(FicheMessage m, FicheMessage silence, params (string texte, float relation, FicheMessage suite)[] reponses)
    {
        m.reponses = reponses.Select(r => new FicheMessage.Reponse { texte = r.texte, relation = r.relation, suite = r.suite }).ToArray();
        m.suiteDuSilence = silence;
        EditorUtility.SetDirty(m);
        if (reponses.Any(r => r.suite == null && r.relation != 0f)) Debug.LogWarning($"{m.cle} : une réponse n'a pas de suite.");
    }
}
