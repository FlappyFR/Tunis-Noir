using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Chut : discussions qui s'effacent, marchands et canaux (docs/TELEPHONE.md, partie 16). Le contenu vient de MessagerieChut et de CanauxDeChut.</summary>
public sealed class ApplicationChut : ApplicationTelephone
{
    private const float L = PageTelephone.L, H = PageTelephone.H, Entete = 150f;
    private static readonly Color Noir = ThemeTelephone.Hexa(0x0A0B0D), Gris = ThemeTelephone.Hexa(0x181B20), Doux = ThemeTelephone.Hexa(0x7D848E), Clair = ThemeTelephone.Hexa(0xE4E7EA), Vert = ThemeTelephone.Hexa(0xA8D94A), Encre = ThemeTelephone.Hexa(0x11150A);
    private static readonly Color[] teintes = { ThemeTelephone.Hexa(0x6E4B8C), ThemeTelephone.Hexa(0x2F6D7A), ThemeTelephone.Hexa(0x8C5A2B), ThemeTelephone.Hexa(0x4C7A3A), ThemeTelephone.Hexa(0x8A3B45), ThemeTelephone.Hexa(0x3F5690) };

    private Marchand avec;
    private FicheCanal canal;
    private CanauxDeChut.Publication sur;
    private string phrase = "";
    private bool plus;
    public Marchand Avec => avec;

    [Serializable] private class Donnees { public bool slim; }

    public override int Pastille => MessagerieChut.NonLus;

    protected override void Installee()
    {
        Telephone.gameObject.AddComponent<ChutDansLaRue>();
        MessagerieChut.Change += Bouger;
        MessagerieChut.Recu += Recevoir;
        CanauxDeChut.Change += Bouger;
        CanauxDeChut.Publie += Publier;
        HeureJeu.NouveauJour += Inviter;
        Inviter(HeureJeu.Jour);
    }
    public override void Retirer()
    {
        MessagerieChut.Change -= Bouger;
        MessagerieChut.Recu -= Recevoir;
        CanauxDeChut.Change -= Bouger;
        CanauxDeChut.Publie -= Publier;
        HeureJeu.NouveauJour -= Inviter;
    }

    // Le tout premier lien vient d'un ami ; les autres se trouvent dans la ville
    private void Inviter(int jour)
    {
        if (jour < 2 || EtatTelephone.Actuel.Lire<Donnees>("chut_app").slim) return;
        EtatTelephone.Actuel.Ecrire("chut_app", new Donnees { slim = true });
        if (CanauxDeChut.Inviter("verite")) Messagerie.Dire(Repertoire.Trouver("slim"), "Regarde sur Chut : La Vérité Vraie. Tu vas pleurer de rire.", 600f);
    }

    private void Bouger() { PerimerLesPages(); if (avec != null && !MessagerieChut.Contacts.Contains(avec)) { avec = null; RevenirAuDebut(); } if (SousLesYeux) avec.nonLus = 0; Redessiner(); }
    private bool SousLesYeux => avec != null && EstOuverte && Telephone.Ouvert && !Telephone.Verrouille;
    // Discret : le pseudo, jamais le texte
    private void Recevoir(Marchand m, MessagerieChut.Message x)
    {
        if (SousLesYeux && avec == m) { if (EtatTelephone.Actuel.reglages.mode == 0) Telephone.HautParleur.Jouer(ReglagesTelephone.ParDefaut.recu, 0.3f); return; }
        Telephone.Notifications.Envoyer(Fiche.cle, "Chut", "Nouveau message", "m" + m.numero);
    }
    private void Publier(CanauxDeChut.Publication p) { if (CanauxDeChut.Notifie(p.canal)) Telephone.Notifications.Envoyer(Fiche.cle, p.canal.nom, "Nouvelle publication", "c" + p.canal.cle); }

    public override void OuvrirDepuisUneNotification(string a)
    {
        if (string.IsNullOrEmpty(a)) return;
        if (a[0] == 'c' && CanauxDeChut.Trouver(a.Substring(1)) is { } c && CanauxDeChut.EstRejoint(c)) Voir(c);
        else if (a[0] == 'm' && MessagerieChut.Contacts.FirstOrDefault(x => "m" + x.numero == a) is { } m) Parler(m);
    }

    protected override void Ferme() { (avec, canal, sur, plus, phrase) = (null, null, null, false, ""); }
    protected override bool SurRetour()
    {
        phrase = "";
        if (plus) { plus = false; Redessiner(); return true; }
        if (sur != null) sur = null; else { avec = null; canal = null; }
        return false;
    }

    public void Parler(Marchand m) { RevenirAuDebut(); (avec, plus) = (m, false); MessagerieChut.Lire(m); Aller(Discussion); }
    public void Voir(FicheCanal c) { RevenirAuDebut(); (canal, phrase) = (c, ""); CanauxDeChut.Lire(c); Aller(Canal); }

    // ------------------------------------------------------------------
    // Accueil
    // ------------------------------------------------------------------

    private static void Fond(PageTelephone p) { p.Transparente = true; PageTelephone.Forme(p.Racine, 0f, 0f, L, H, Noir, null, "Fond").transform.SetAsFirstSibling(); }

    private static void Rond(Transform c, float x, float y, float cote, Color couleur, string lettre, string icone = null)
    {
        var r = PageTelephone.Forme(c, x, y, cote, cote, couleur, ThemeTelephone.Arrondi(18), "Image").transform;
        if (icone != null) PageTelephone.Icone(r, icone, 0f, 0f, cote, Mathf.RoundToInt(cote * 0.55f), Color.white);
        else PageTelephone.Ecrire(r, lettre, 0f, 0f, cote, cote, Mathf.RoundToInt(cote * 0.5f), Color.white, 3, TextAnchor.MiddleCenter, fixe: true);
    }
    private static Color Teinte(Marchand m) => teintes[m.couleur % teintes.Length];

    protected override void Accueil(PageTelephone p)
    {
        Fond(p);
        PageTelephone.Ecrire(p.Contenu, "chut", 28f, 72f, 300f, 70f, 56, Clair, 3, TextAnchor.MiddleLeft, fixe: true);
        PageTelephone.Forme(p.Contenu, 140f, 118f, 12f, 12f, Vert, ThemeTelephone.Arrondi(6), "Point");
        p.Y = 160f;

        Titre(p, "Discussions");
        bool vide = true;
        foreach (var x in MessagerieChut.Contacts)
        {
            vide = false;
            var m = x;
            var c = p.Carte(96f, Gris, () => Parler(m), 8f);
            c.name = m.pseudo;
            Rond(c, 16f, 16f, 64f, m.Joignable ? Teinte(m) : Doux, m.pseudo.Substring(0, 1).ToUpper());
            PageTelephone.Ecrire(c, m.pseudo, 98f, 16f, 320f, 34f, 27, Clair, 2);
            string d = m.bloque ? "Vous a bloqué" : m.messages.Count == 0 ? "Tout est effacé" : m.messages[^1].texte.Replace('\n', ' ');
            PageTelephone.Ecrire(c, d, 98f, 52f, p.LargeurUtile - 130f, 30f, 23, m.nonLus > 0 ? Vert : Doux, m.nonLus > 0 ? 2 : 1);
            if (m.nonLus > 0) PageTelephone.Forme(c, p.LargeurUtile - 34f, 41f, 14f, 14f, Vert, ThemeTelephone.Arrondi(7), "Nouveau");
        }
        if (vide) p.Paragraphe("Personne. Un contact ne se cherche pas, il se donne.", 25, Doux);

        p.Espace(14f);
        Titre(p, "Canaux");
        foreach (var x in CanauxDeChut.Invitations)
        {
            var i = x;
            var c = p.Carte(96f, Gris, () => { CanauxDeChut.Rejoindre(i); Voir(i); }, 8f);
            c.name = i.nom;
            Rond(c, 16f, 16f, 64f, i.couleur, null, i.icone);
            PageTelephone.Ecrire(c, i.nom, 98f, 0f, p.LargeurUtile - 258f, 96f, 27, Clair, 2, TextAnchor.MiddleLeft);
            var b = PageTelephone.Forme(c, p.LargeurUtile - 148f, 24f, 130f, 48f, Vert, ThemeTelephone.Arrondi(24), "Rejoindre");
            PageTelephone.Ecrire(b.transform, "Rejoindre", 0f, 0f, 130f, 48f, 22, Encre, 3, TextAnchor.MiddleCenter, fixe: true);
        }
        vide = !CanauxDeChut.Invitations.Any();
        foreach (var x in CanauxDeChut.Rejoints)
        {
            vide = false;
            var i = x;
            bool neuf = CanauxDeChut.Nouveau(i);
            var c = p.Carte(96f, Gris, () => Voir(i), 8f);
            c.name = i.nom;
            Rond(c, 16f, 16f, 64f, i.couleur, null, i.icone);
            PageTelephone.Ecrire(c, i.nom, 98f, 16f, p.LargeurUtile - 140f, 34f, 27, Clair, 2);
            PageTelephone.Ecrire(c, CanauxDeChut.Publications(i, 3).FirstOrDefault()?.texte.Replace('\n', ' ') ?? "Rien pour l'instant", 98f, 52f, p.LargeurUtile - 130f, 30f, 23, neuf ? Clair : Doux, 1);
            if (neuf) PageTelephone.Forme(c, p.LargeurUtile - 34f, 41f, 14f, 14f, Vert, ThemeTelephone.Arrondi(7), "Nouveau");
        }
        if (vide) p.Paragraphe("Les liens se trouvent dans la rue.", 25, Doux);
    }

    private static void Titre(PageTelephone p, string t) { PageTelephone.Ecrire(p.Contenu, t, 28f, p.Y, 400f, 34f, 23, Doux, 2, fixe: true); p.Y += 40f; }

    private RectTransform EnTete(PageTelephone p, string nom, string dessous, Color couleur, string lettre, string icone, Action menu)
    {
        var haut = PageTelephone.Forme(p.Racine, 0f, 0f, L, Entete, Noir, null, "En-tête").rectTransform;
        Rond(haut, PageTelephone.Marge, 66f, 64f, couleur, lettre, icone);
        PageTelephone.Ecrire(haut, nom, 104f, 66f, 340f, 38f, 29, Clair, 3);
        PageTelephone.Ecrire(haut, dessous, 104f, 101f, 340f, 28f, 21, Doux);
        PageTelephone.Forme(haut, 0f, Entete - 2f, L, 2f, Gris);
        var b = PageTelephone.Zone(haut, L - PageTelephone.Marge - 56f, 70f, 56f, 56f, "Menu");
        PageTelephone.Icone(b, "e5d4", 0f, 0f, 56f, 36, Clair);
        menuIci = (b, menu);
        return haut;
    }
    private (RectTransform zone, Action fait) menuIci;

    // Des boutons fixes en bas, comme dans une vraie discussion
    private void Pied(PageTelephone p, List<(string texte, Action fait, bool fort)> boutons)
    {
        float total = boutons.Count == 0 ? 0f : 22f + boutons.Count * 70f;
        p.Pied = total;
        if (total == 0f) return;
        var fond = PageTelephone.Forme(p.Racine, 0f, H - total, L, total, Noir, null, "Réponses").rectTransform;
        PageTelephone.Forme(fond, 0f, 0f, L, 2f, Gris);
        for (int i = 0; i < boutons.Count; i++)
        {
            var (texte, fait, fort) = boutons[i];
            var b = PageTelephone.Forme(fond, PageTelephone.Marge, 14f + i * 70f, p.LargeurUtile, 60f, fort ? Vert : Gris, ThemeTelephone.Arrondi(18), texte).rectTransform;
            PageTelephone.Ecrire(b, texte, 22f, 0f, p.LargeurUtile - 44f, 60f, 25, fort ? Encre : Clair, 2, TextAnchor.MiddleLeft, fixe: true);
            p.Toucher(b, () => { phrase = ""; fait(); }, 18);
        }
    }

    // ------------------------------------------------------------------
    // Une discussion
    // ------------------------------------------------------------------

    private static string Temps(double h) => h >= 1d ? $"{Math.Floor(h):0} h" : $"{Math.Max(1d, Math.Floor(h * 60d)):0} min";

    private void Discussion(PageTelephone p)
    {
        var m = avec;
        if (m == null) return;
        Fond(p);
        p.ParLeBas = true;
        p.Y = Entete + 14f;
        PageTelephone.Icone(p.Contenu, "e425", L * 0.5f - 176f, p.Y, 26f, 20, Doux);
        PageTelephone.Ecrire(p.Contenu, "Tout s'efface après 24 h", L * 0.5f - 146f, p.Y, 340f, 26f, 20, Doux, 1, TextAnchor.MiddleLeft, fixe: true);
        p.Y += 44f;
        var comptes = new List<(Text t, MessagerieChut.Message x)>();
        foreach (var x in m.messages)
        {
            var t = PageTelephone.Ecrire(p.Contenu, x.texte.Replace("\n", " \n"), 0f, 0f, 340f, 10f, 26, x.moi ? Encre : Clair, 1, TextAnchor.UpperLeft, true);
            float l = Mathf.Min(340f, PageTelephone.LargeurDe(t) + 2f), h = PageTelephone.Hauteur(t, l), hb = Mathf.Max(52f, h + 24f), lb = l + 40f;
            var b = PageTelephone.Forme(p.Contenu, x.moi ? L - PageTelephone.Marge - lb : PageTelephone.Marge, p.Y, lb, hb, x.moi ? Vert : Gris, ThemeTelephone.Arrondi(18), "Bulle").rectTransform;
            t.transform.SetParent(b, false);
            t.rectTransform.anchoredPosition = new Vector2(20f, -(hb - h) * 0.5f);
            t.rectTransform.sizeDelta = new Vector2(l + 2f, h);
            // Le compte à rebours, discret, à côté de la bulle
            comptes.Add((PageTelephone.Ecrire(p.Contenu, Temps(MessagerieChut.Reste(x)), x.moi ? L - PageTelephone.Marge - lb - 90f : PageTelephone.Marge + lb + 10f, p.Y + hb - 30f, 80f, 24f, 18, Doux, 1, x.moi ? TextAnchor.UpperRight : TextAnchor.UpperLeft, fixe: true), x));
            p.Y += hb + 8f;
        }
        p.ChaqueImage = _ => { foreach (var (t, x) in comptes) if (t != null) { string s = Temps(MessagerieChut.Reste(x)); if (t.text != s) t.text = s; } };
        if (phrase != "") p.Paragraphe(phrase, 23, Vert);

        EnTete(p, m.pseudo, m.bloque ? "Vous a bloqué" : m.etape == Marchand.Etape.Attend ? "En attente…" : Palier(m), m.Joignable ? Teinte(m) : Doux, m.pseudo.Substring(0, 1).ToUpper(), null, () => { plus = !plus; Redessiner(); });
        var boutons = new List<(string, Action, bool)>();
        if (plus)
        {
            boutons.Add(("Faire une capture d'écran", () => { plus = false; Capturer(); }, false));
            boutons.Add(("Donner son contact à un ami", () => { plus = false; var x = m; RevenirAuDebut(); avec = null; MessagerieChut.EnParler(x); }, false));
            boutons.Add(("Fermer", () => { plus = false; Redessiner(); }, false));
        }
        else if (m.Joignable) Reponses(m, boutons);
        Pied(p, boutons);
        p.Toucher(menuIci.zone, menuIci.fait, 28);
    }

    private static string Palier(Marchand m) => m.Palier switch { global::Palier.Debutant => "Débutant", global::Palier.Connu => "Connu", global::Palier.Respecte => "Respecté", _ => "Associé" };

    private void Reponses(Marchand m, List<(string, Action, bool)> b)
    {
        void Ecrire(Action quoi) { if (Telephone.Barres == 0) { phrase = "Pas de réseau."; Redessiner(); return; } Telephone.Main.EcrireADeuxMains(1.4f); quoi(); }
        switch (m.etape)
        {
            case Marchand.Etape.Libre: b.Add(("T'as quoi en ce moment ?", () => Ecrire(() => MessagerieChut.Demander(m)), true)); break;
            case Marchand.Etape.Offre:
                for (int i = 0; i < m.offre.Count; i++) { int n = i; b.Add(($"{Marchand.Article(m.offre[i].article)?.nomDeCode}, {Portefeuille.Court(m.offre[i].prix)}", () => MessagerieChut.Choisir(m, n), false)); }
                b.Add(("Rien pour moi", () => MessagerieChut.Renoncer(m), false));
                break;
            case Marchand.Etape.Discute:
                b.Add(($"Je prends, {Portefeuille.Court(m.choix.prix)}", () => Ecrire(() => MessagerieChut.Accepter(m)), true));
                if (!m.negocie) b.Add(("Trop cher", () => Ecrire(() => MessagerieChut.Negocier(m)), false));
                b.Add(("Laisser tomber", () => MessagerieChut.Renoncer(m), false));
                break;
            case Marchand.Etape.RendezVous:
                // L'heure et le lieu ne sont plus là une fois le message effacé : à lui de s'en souvenir
                if (!m.messages.Any(x => x.lien == "rdv")) break;
                b.Add(("Mettre un réveil", () => Telephone.Partager("reveil", new PartageTelephone { sorte = "heure", nombre = m.heure % 24d }), true));
                b.Add((RepereDeLieu.Montre == "chut" ? "Enlever le repère" : "Montrer le chemin", () => { if (RepereDeLieu.Montre == "chut") RepereDeLieu.Retirer("chut"); else RepereDeLieu.Montrer("chut", m.place, 14f); Redessiner(); }, false));
                break;
        }
    }

    // L'image va dans Photos, et il le voit
    private void Capturer()
    {
        bool gardee = AppareilPhoto.Capturer(Telephone.Ecran.Image, Telephone.transform.position) != null;
        MessagerieChut.Capturer(avec);
        if (EtatTelephone.Actuel.reglages.mode == 0) Telephone.HautParleur.Jouer(ReglagesTelephone.ParDefaut.photo, 0.5f);
        phrase = gardee ? "Capture dans Photos." : "Photos est plein. Il l'a vue quand même.";
        Redessiner();
    }

    // ------------------------------------------------------------------
    // Un canal
    // ------------------------------------------------------------------

    private void Canal(PageTelephone p)
    {
        var c = canal;
        if (c == null) return;
        Fond(p);
        p.Y = Entete + 14f;
        string suite = CanauxDeChut.Suite(c);
        if (suite != "") p.Paragraphe(suite, 24, Vert, 2);
        if (phrase != "") p.Paragraphe(phrase, 24, ThemeTelephone.Danger, 2);
        foreach (var x in CanauxDeChut.Publications(c))
        {
            var u = x;
            var avis = CanauxDeChut.MonAvis(u);
            var t = PageTelephone.Ecrire(p.Contenu, Propre(u.texte), 0f, 0f, p.LargeurUtile - 44f, 10f, 27, Clair, 1, TextAnchor.UpperLeft, true);
            float h = PageTelephone.Hauteur(t, p.LargeurUtile - 44f);
            int n = u.commentaires.Count + (avis != null ? 2 : 0);
            var k = p.Carte(h + 104f, Gris, () => { sur = u; Aller(Une); }, 10f);
            t.transform.SetParent(k, false);
            t.rectTransform.anchoredPosition = new Vector2(22f, -52f);
            t.rectTransform.sizeDelta = new Vector2(p.LargeurUtile - 44f, h);
            PageTelephone.Ecrire(k, c.admin, 22f, 16f, 260f, 28f, 21, c.couleur * 0.6f + Color.white * 0.4f, 2);
            PageTelephone.Ecrire(k, Calendrier.Relatif(u.quand), 22f, 16f, p.LargeurUtile - 44f, 28f, 20, Doux, 1, TextAnchor.UpperRight);
            PageTelephone.Icone(k, "e0b9", 22f, h + 64f, 26f, 22, Doux);
            PageTelephone.Ecrire(k, n == 0 ? "Commenter" : n.ToString(), 54f, h + 64f, 200f, 26f, 20, Doux, 1, TextAnchor.MiddleLeft, fixe: true);
            if (u.fiche != null && u.fiche.amorce.cle != "") PageTelephone.Icone(k, CanauxDeChut.EstInteresse(u.fiche.amorce) ? "e838" : "e83a", p.LargeurUtile - 54f, h + 60f, 34f, 26, Vert);
        }
        bool oui = CanauxDeChut.Notifie(c);
        EnTete(p, c.nom, oui ? "Notifications activées" : "Sans notification", c.couleur, null, c.icone, () => { CanauxDeChut.Notifier(c, !CanauxDeChut.Notifie(c)); });
        PageTelephone.Ecrire(menuIci.zone, "", 0f, 0f, 1f, 1f, 1, Doux);
        foreach (var i in menuIci.zone.GetComponentsInChildren<Text>()) if (i.text != "") i.text = PageTelephone.Caractere(oui ? "e7f4" : "e7f6");
        p.Toucher(menuIci.zone, menuIci.fait, 28);
        var boutons = new List<(string, Action, bool)>();
        if (c.achat != "" && !CanauxDeChut.DejaPaye(c)) boutons.Add(($"{c.achat}, {Portefeuille.Court(CanauxDeChut.Prix(c))}", () =>
        {
            if (Telephone.Barres == 0) phrase = "Pas de réseau. Rien n'a été débité.";
            else if (!CanauxDeChut.Payer(c)) phrase = "Il n'y a pas assez sur le compte.";
            Redessiner();
        }, true));
        Pied(p, boutons);
    }

    // Un guillemet ou un deux-points ne passe jamais seul à la ligne
    private static string Propre(string t) => t.Replace("« ", "«\u00a0").Replace(" »", "\u00a0»").Replace(" :", "\u00a0:").Replace(" ?", "\u00a0?");

    private void Une(PageTelephone p)
    {
        var u = sur;
        if (u == null) return;
        Fond(p);
        p.Y = 78f;
        PageTelephone.Ecrire(p.Contenu, u.canal.admin, 28f, p.Y, 400f, 30f, 23, u.canal.couleur * 0.6f + Color.white * 0.4f, 2);
        p.Y += 40f;
        p.Paragraphe(Propre(u.texte), 32, Clair, 2);
        p.Espace(8f);
        if (u.fiche != null && u.fiche.amorce.cle != "")
        {
            bool oui = CanauxDeChut.EstInteresse(u.fiche.amorce);
            p.Bouton(oui ? "C'est noté" : "Ça m'intéresse", () => { CanauxDeChut.Interesse(u.fiche.amorce); Redessiner(); }, !oui, oui ? Gris : Vert * 0.75f);
            p.Espace(8f);
        }
        foreach (var (pseudo, texte) in u.commentaires) Commentaire(p, pseudo, texte, Doux);
        if (CanauxDeChut.MonAvis(u) is { } a) { Commentaire(p, "vous", a.texte, Vert); Commentaire(p, u.canal.admin, a.admin, u.canal.couleur * 0.6f + Color.white * 0.4f); return; }
        Pied(p, new List<(string, Action, bool)>
        {
            ("Y croire", () => { CanauxDeChut.Commenter(u, CanauxDeChut.Avis.YCroire); Redessiner(); }, false),
            ("Se moquer", () => { CanauxDeChut.Commenter(u, CanauxDeChut.Avis.SeMoquer); Redessiner(); }, false),
            ("Inventer pire", () => { CanauxDeChut.Commenter(u, CanauxDeChut.Avis.Inventer); Redessiner(); }, false),
        });
    }

    private static void Commentaire(PageTelephone p, string pseudo, string texte, Color c)
    {
        var t = PageTelephone.Ecrire(p.Contenu, texte, 0f, 0f, p.LargeurUtile - 44f, 10f, 25, Clair, 1, TextAnchor.UpperLeft, true);
        float h = PageTelephone.Hauteur(t, p.LargeurUtile - 44f);
        var k = p.Carte(h + 62f, Gris, null, 8f);
        PageTelephone.Ecrire(k, pseudo, 22f, 14f, 400f, 26f, 20, c, 2);
        t.transform.SetParent(k, false);
        t.rectTransform.anchoredPosition = new Vector2(22f, -44f);
        t.rectTransform.sizeDelta = new Vector2(p.LargeurUtile - 44f, h);
    }
}
