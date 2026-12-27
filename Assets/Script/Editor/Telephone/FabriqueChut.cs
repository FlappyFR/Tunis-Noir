using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>Les huit canaux de Chut, leurs premières publications, ce que vendent les marchands et l'autocollant. Peut être relancé : les fiches déjà là ne changent pas. Textes provisoires.</summary>
public static class FabriqueChut
{
    private const string D = "Assets/Resources/Telephone/Chut/", Rue = "Assets/Environment/Chut/";

    private static readonly (string cle, string nom, GenreDeCanal genre, string admin, string icone, int couleur, string[] inventions, string achat, int prix, string trace)[] Canaux =
    {
        ("verite", "La Vérité Vraie", GenreDeCanal.Complot, "la_plume", "e91d", 0x5B6B8C, new[] { "Les chats sont au courant.", "Et les moineaux sont des stagiaires." }, "", 0, ""),
        ("treizieme", "Le Treizième Mois", GenreDeCanal.Complot, "35_aout", "e916", 0x8C5A2B, new[] { "Il y a aussi un huitième jour, mais il est payant.", "C'est là que partent les chaussettes." }, "", 0, ""),
        ("tgm", "Le TGM n'existe pas", GenreDeCanal.Complot, "quai_vide", "e570", 0x2F7A5C, new[] { "La mer non plus, on la peint le matin.", "Les rails servent à tenir la ville." }, "", 0, ""),
        ("argent", "Argent Facile 100 % Légal", GenreDeCanal.Arnaque, "mr_facile", "e263", 0x4C7A3A, new[] { "Moi j'ai envoyé zéro et reçu zéro. Ça marche." }, "Envoyer", 50, "Compte introuvable. Il écrit toujours « garentie »."),
        ("pont", "Vends Pont", GenreDeCanal.Arnaque, "proprio_serieux", "e54e", 0x8A3B45, new[] { "Je vends la mer en dessous, à débattre." }, "Réserver le pont", 120, "Le vendeur a oublié une photo : un café, rue des Citronniers."),
        ("loto", "Le Loto de Demain", GenreDeCanal.Arnaque, "avant_hier", "eb40", 0x6E4B8C, new[] { "J'ai les numéros d'hier, si ça aide." }, "Recevoir les numéros", 20, "Ce sont les numéros d'hier. L'enveloppe est postée rue du Moulin."),
        ("objets", "Objets Trouvés (chut)", GenreDeCanal.Louche, "trouve_tout", "e8b6", 0x7A6A2F, new[] { "Je cherche ma dignité, taille moyenne." }, "", 0, ""),
        ("port", "Le Bruit du Port", GenreDeCanal.Serieux, "quai", "e532", 0x2F5D7A, new[] { "Moi aussi j'ai vu un bateau." }, "", 0, ""),
    };

    // canal, texte, clé de l'amorce, ce qui pourrait suivre
    private static readonly (string canal, string texte, string amorce, string suite)[] Publications =
    {
        ("verite", "Les pigeons de l'avenue sont remplacés chaque lundi. Compare les pattes.", "", ""),
        ("verite", "Cherche quelqu'un de sérieux pour surveiller un pigeon. Un seul. Il sait pourquoi.", "pigeon", "Le toit donne sur un vrai trafic."),
        ("verite", "Mardi, 11 h : même pigeon, autre regard.", "", ""),
        ("verite", "On m'a demandé des preuves. Voilà bien la preuve.", "", ""),
        ("treizieme", "Il existe un mois caché entre août et septembre. Les banques le savent.", "", ""),
        ("treizieme", "Pourquoi es-tu fatigué en septembre ? Voilà.", "", ""),
        ("treizieme", "Un calendrier de 13 pages a été vu. Il n'est plus là.", "", ""),
        ("treizieme", "Ton loyer d'août dure 62 jours. Compte.", "", ""),
        ("tgm", "As-tu déjà vu deux trains en même temps ? Réfléchis.", "", ""),
        ("tgm", "Le retard, c'est le temps de le dessiner.", "", ""),
        ("tgm", "Personne ne connaît le conducteur. Personne.", "", ""),
        ("tgm", "J'ai attendu 40 minutes. Rien. CQFD.", "", ""),
        ("argent", "Envoie 50, reçois 500. Garentie totale.", "", ""),
        ("argent", "Témoignage : « ça marche, signé moi »", "", ""),
        ("argent", "Le canal ferme ce soir avec la caisse. Merci à tous, c'était garentie.", "caisse", "Retrouver l'administrateur avec les autres victimes."),
        ("argent", "Dernière chance. Comme hier.", "", ""),
        ("pont", "Pont de Radès, bon état, peu servi, cause déménagement.", "", ""),
        ("pont", "Visite possible de nuit. Venir seul, avec une avance.", "pont", "Un autre acheteur est déjà là, et il a payé."),
        ("pont", "Le pont est toujours disponible. Beaucoup de demandes.", "", ""),
        ("pont", "Livraison non comprise.", "", ""),
        ("loto", "Les numéros de demain, disponibles après-demain.", "", ""),
        ("loto", "Hier nous avions raison. Aujourd'hui aussi, demain.", "", ""),
        ("loto", "Le 7 est fatigué. Évitez le 7.", "", ""),
        ("objets", "Roue presque neuve.", "roue", "C'est celle du joueur. La racheter, ou suivre le vendeur."),
        ("objets", "Trouvé : un portail. Encore fermé.", "", ""),
        ("objets", "Trois chaises de café, même café.", "", ""),
        ("objets", "Autoradio. Réglé sur une bonne station.", "", ""),
        ("port", "02 h 15. L'Hirondelle. Quai 4.", "quai", "Une livraison, si on a compris le message."),
        ("port", "Vent d'est. La Sirène attend.", "", ""),
        ("port", "Rien cette nuit.", "", ""),
        ("port", "23 h 40. Lumière éteinte.", "", ""),
    };

    private static readonly (string cle, string nom, Palier palier, int prix, bool glock, int munitions)[] Articles =
    {
        ("01_livres", "les livres", Palier.Debutant, 60, false, 30),
        ("02_petit_bruyant", "le petit bruyant", Palier.Debutant, 900, true, 0),
        ("03_carton", "un carton de livres", Palier.Connu, 160, false, 90),
        ("04_famille", "le petit bruyant et sa famille", Palier.Respecte, 1100, true, 60),
        ("05_bibliotheque", "la bibliothèque", Palier.Associe, 420, false, 250),
        ("06_grand_pere", "le grand-père", Palier.Respecte, 2400, false, 0), // proposé dès qu'une arme lui sera donnée
    };

    [MenuItem("Tunis Noir/Téléphone/Préparer Chut")]
    public static string Preparer()
    {
        foreach (var d in new[] { D + "Canaux", D + "Publications", D + "Articles", Rue }) Directory.CreateDirectory(d);
        AssetDatabase.Refresh();
        int n = 0;
        T Fiche<T>(string chemin, System.Action<T> remplir) where T : ScriptableObject
        {
            var f = AssetDatabase.LoadAssetAtPath<T>(chemin);
            if (f != null) return f;
            f = ScriptableObject.CreateInstance<T>();
            remplir(f);
            AssetDatabase.CreateAsset(f, chemin);
            n++;
            return f;
        }
        foreach (var c in Canaux) Fiche<FicheCanal>($"{D}Canaux/{c.cle}.asset", f => (f.cle, f.nom, f.genre, f.admin, f.icone, f.couleur, f.inventions, f.achat, f.prix, f.trace) = (c.cle, c.nom, c.genre, c.admin, c.icone, ThemeTelephone.Hexa(c.couleur), c.inventions, c.achat, c.prix, c.trace));
        int i = 0; string avant = "";
        foreach (var p in Publications)
        {
            i = p.canal == avant ? i + 1 : 1; avant = p.canal;
            Fiche<FichePublication>($"{D}Publications/{p.canal}_{i}.asset", f => (f.canal, f.texte, f.amorce) = (AssetDatabase.LoadAssetAtPath<FicheCanal>($"{D}Canaux/{p.canal}.asset"), p.texte, new AmorceMission { cle = p.amorce, suite = p.suite }));
        }
        var glock = AssetDatabase.LoadAssetAtPath<FicheArme>("Assets/Weapons/Glock17/FicheGlock17.asset");
        foreach (var a in Articles) Fiche<ArticleDeMarchand>($"{D}Articles/{a.cle}.asset", f => (f.cle, f.nomDeCode, f.palier, f.prix, f.arme, f.munitions) = (a.cle.Substring(3), a.nom, a.palier, a.prix, a.glock ? glock : null, a.munitions));

        Coller("Autocollant", ThemeTelephone.Hexa(0x101215), ThemeTelephone.Hexa(0xA8D94A), AssetDatabase.LoadAssetAtPath<FicheCanal>(D + "Canaux/verite.asset"));
        Coller("Papier", ThemeTelephone.Hexa(0xDAD3C2), ThemeTelephone.Hexa(0x23262B), null);
        var g = Resources.Load<ReglagesTelephone>("Reglages/ReglagesTelephone");
        g.passant = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Characters/Pedestrian.prefab");
        EditorUtility.SetDirty(g);
        AssetDatabase.SaveAssets();
        return $"chut : {n} fiches neuves, glock {(glock != null ? "oui" : "NON")}, passant {(g.passant != null ? "oui" : "NON")}";
    }

    // Une feuille à coller : la face regarde -Z, vers celui qui lit
    private static void Coller(string nom, Color fond, Color encre, FicheCanal canal)
    {
        string prefab = Rue + nom + ".prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(prefab) != null) return;
        var o = new GameObject(nom);
        var t = FabriqueDistributeur.Ecrit(o.transform, "Feuille", new Vector3(0f, 0f, -0.003f), Quaternion.identity, new Vector2(420f, 420f), 0.0005f, 56, encre, fond);
        t.supportRichText = true;
        t.text = "<size=150>chut</size>";
        var l = o.AddComponent<LienDeChut>();
        (l.canal, l.texte) = (canal, t);
        PrefabUtility.SaveAsPrefabAsset(o, prefab);
        Object.DestroyImmediate(o);
    }
}
