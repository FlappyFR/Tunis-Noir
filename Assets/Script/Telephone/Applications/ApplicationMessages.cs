using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Messages : une conversation par contact, avec deux ou trois réponses proposées (docs/TELEPHONE.md, partie 4). Tout le contenu vient de Messagerie.</summary>
public sealed class ApplicationMessages : ApplicationTelephone
{
    private const float Entete = 158f, LargeurBulle = 384f;
    private Messagerie.Conversation ouverte;
    /// <summary>Ce que le joueur est en train de donner à quelqu'un : il doit encore choisir à qui.</summary>
    private PartageTelephone aDonner;
    private bool plus;

    public override int Pastille => Messagerie.NonLus;
    public Messagerie.Conversation Ouverte => ouverte;

    protected override void Installee()
    {
        Messagerie.Recu += Recevoir;
        Messagerie.Change += Bouger;
        Telephone.ReseauChange += Reseau;
    }

    public override void Retirer()
    {
        Messagerie.Recu -= Recevoir;
        Messagerie.Change -= Bouger;
        Telephone.ReseauChange -= Reseau;
    }

    private static void Reseau(int avant, int barres) { if (barres > 0) Messagerie.Passer(); }

    private bool SousLesYeux(Messagerie.Conversation c) => c != null && ouverte == c && EstOuverte && Telephone.Ouvert && !Telephone.Verrouille;

    private void Recevoir(Messagerie.Conversation c, Messagerie.Message m)
    {
        if (SousLesYeux(c)) { Messagerie.Lire(c); if (EtatTelephone.Actuel.reglages.mode == 0) Telephone.HautParleur.Jouer(ReglagesTelephone.ParDefaut.recu, 0.4f); return; }
        var qui = Repertoire.Trouver(m.auteur);
        string texte = c.Fiche.Groupe && qui != null ? $"{qui.nom} : {m.texte}" : m.texte;
        Telephone.Notifications.Envoyer(Fiche.cle, c.Fiche.nom, texte, c.contact);
    }

    private void Bouger(Messagerie.Conversation c)
    {
        if (c == null && ouverte != null) { ouverte = null; RevenirAuDebut(); }
        PerimerLesPages(); // la liste, derrière la conversation
        if (ouverte == null || c == ouverte) Redessiner();
    }

    protected override void Ferme() { ouverte = null; aDonner = null; plus = false; }
    protected override bool SurRetour()
    {
        if (plus) { plus = false; Redessiner(); return true; }
        ouverte = null; aDonner = null;
        return false;
    }
    public override void Pause(bool enPause) { if (!enPause && ouverte != null) Lire(ouverte); }

    public override void OuvrirDepuisUneNotification(string argument) { if (Repertoire.Trouver(argument) is { } c) OuvrirAvec(c); }

    /// <summary>« photo » ou « lieu » : on choisit à qui l'envoyer. « contact » : ouvre sa conversation (texte = sa clé).</summary>
    public override bool Partager(PartageTelephone partage)
    {
        if (partage == null) return false;
        if (partage.sorte == "contact")
        {
            if (Repertoire.Trouver(partage.texte) is not { } c) return false;
            Telephone.Ouvrir(this);
            OuvrirAvec(c);
            return true;
        }
        if (partage.sorte != "photo" && partage.sorte != "lieu") return false;
        // La conversation d'où l'on vient est déjà connue
        if (Repertoire.Trouver(partage.texte) is { } ami) { Telephone.Ouvrir(this); OuvrirAvec(ami); Donner(ami, partage); return true; }
        Telephone.Ouvrir(this);
        RevenirAuDebut();
        aDonner = partage;
        Aller(ChoisirAQui);
        return true;
    }

    private static void Donner(FicheContact c, PartageTelephone p) { if (p.sorte == "photo") Messagerie.EnvoyerPhoto(c, p.fichier); else Messagerie.EnvoyerLieu(c, p.lieu); }

    private void OuvrirAvec(FicheContact c)
    {
        RevenirAuDebut();
        ouverte = Messagerie.De(c);
        plus = false;
        Aller(Conversation);
        Lire(ouverte);
    }

    private void Lire(Messagerie.Conversation c) { Messagerie.Lire(c); Telephone.Notifications.Oublier(Fiche.cle, c.contact); }

    // ------------------------------------------------------------------
    // Pages
    // ------------------------------------------------------------------

    protected override void Accueil(PageTelephone p)
    {
        p.Titre("Messages");
        var crayon = PageTelephone.Forme(p.Contenu, PageTelephone.L - PageTelephone.Marge - 64f, PageTelephone.HautDePage + 10f, 64f, 64f, ThemeTelephone.Accent, ThemeTelephone.Arrondi(32), "Écrire").rectTransform;
        PageTelephone.Icone(crayon, "e3c9", 0f, 0f, 64f, 34, Color.white);
        bool vide = true;
        foreach (var c in Messagerie.Conversations)
        {
            vide = false;
            var ici = c;
            var dernier = c.messages[^1];
            bool nouveau = c.nonLus > 0;
            const float H = 108f;
            var ligne = p.Carte(H, null, () => OuvrirAvec(ici.Fiche), 10f);
            Portrait.Dessiner(ligne, c.Fiche, 16f, 20f, 68f);
            float l = p.LargeurUtile - 100f - 20f;
            var quand = PageTelephone.Ecrire(ligne, Calendrier.Relatif(dernier.quand), 100f, 21f, l, 30f, 21, nouveau ? ThemeTelephone.Accent : ThemeTelephone.TexteDoux, nouveau ? 3 : 1, TextAnchor.UpperRight);
            PageTelephone.Ecrire(ligne, c.Fiche.nom, 100f, 17f, l - PageTelephone.LargeurDe(quand) - 12f, 36f, 28, ThemeTelephone.Texte, nouveau ? 3 : 2);
            string t = string.IsNullOrEmpty(c.ecrit) ? (dernier.DuJoueur ? "Vous : " : "") + dernier.texte : "Écrit…";
            PageTelephone.Ecrire(ligne, t.Replace('\n', ' '), 100f, 57f, l - (nouveau ? 44f : 0f), 34f, 24, nouveau ? ThemeTelephone.Texte : ThemeTelephone.TexteDoux, nouveau ? 2 : 1);
            if (!nouveau) continue;
            var rond = PageTelephone.Forme(ligne, p.LargeurUtile - 52f, 59f, 32f, 32f, ThemeTelephone.Accent, ThemeTelephone.Arrondi(16), "Nombre");
            PageTelephone.Ecrire(rond.transform, c.nonLus > 9 ? "9+" : c.nonLus.ToString(), 0f, 0f, 32f, 31f, 20, Color.white, 3, TextAnchor.MiddleCenter, fixe: true);
        }
        p.Toucher(crayon, () => { aDonner = null; Aller(ChoisirAQui); }, 32);
        if (vide) p.Vide("e0b7", "Aucun message.");
    }

    private void ChoisirAQui(PageTelephone p)
    {
        p.Titre(aDonner == null ? "Écrire à" : "Envoyer à", aDonner?.sorte switch { "photo" => "Une photo", "lieu" => "Votre position", _ => null });
        foreach (var c in Repertoire.Connus)
        {
            if (c.secours || Repertoire.Etat(c).bloque) continue;
            var ici = c;
            var ligne = p.Carte(92f, null, () => { var d = aDonner; aDonner = null; OuvrirAvec(ici); if (d != null) Donner(ici, d); }, 10f);
            Portrait.Dessiner(ligne, c, 16f, 16f, 60f);
            PageTelephone.Ecrire(ligne, c.nom, 94f, 0f, p.LargeurUtile - 114f, 92f, 28, ThemeTelephone.Texte, 2, TextAnchor.MiddleLeft);
        }
    }

    private void Conversation(PageTelephone p)
    {
        var c = ouverte;
        if (c == null) return;
        p.ParLeBas = true;
        p.Y = Entete + 12f;
        double avant = -100d;
        string dernierAuteur = null;
        for (int i = 0; i < c.messages.Count; i++)
        {
            var m = c.messages[i];
            if (m.quand - avant > 1d)
            {
                int j = (int)System.Math.Floor(m.quand / 24d);
                string jour = j == HeureJeu.Jour ? "Aujourd'hui" : j == HeureJeu.Jour - 1 ? "Hier" : Calendrier.Long(j);
                PageTelephone.Ecrire(p.Contenu, $"{jour}, {HeureJeu.Ecrire((float)(m.quand - j * 24d))}", 0f, p.Y + 8f, PageTelephone.L, 28f, 20, ThemeTelephone.TexteDoux, 1, TextAnchor.UpperCenter);
                p.Y += 46f;
                dernierAuteur = null;
            }
            avant = m.quand;
            if (c.Fiche.Groupe && !m.DuJoueur && m.auteur != dernierAuteur)
            {
                PageTelephone.Ecrire(p.Contenu, Repertoire.Trouver(m.auteur)?.nom ?? "", PageTelephone.Marge + 16f, p.Y + 2f, 300f, 26f, 20, ThemeTelephone.TexteDoux, 2);
                p.Y += 30f;
            }
            dernierAuteur = m.auteur;
            Bulle(p, m);
            // Sous le dernier message du joueur : où il en est
            if (m.DuJoueur && (i == c.messages.Count - 1 || !c.messages.Skip(i + 1).Any(x => x.DuJoueur)))
            {
                string etat = m.etat switch { Messagerie.Envoi.Lu => "Lu", Messagerie.Envoi.Envoye => "Envoyé", _ => Telephone.Barres == 0 ? "Pas de réseau, il partira plus tard" : "Envoi…" };
                PageTelephone.Ecrire(p.Contenu, etat, PageTelephone.Marge, p.Y - 2f, p.LargeurUtile - 8f, 26f, 19, ThemeTelephone.TexteDoux, 1, TextAnchor.UpperRight);
                p.Y += 28f;
            }
        }
        if (!string.IsNullOrEmpty(c.ecrit)) Ecrit(p, c);
        if (c.messages.Count == 0 && string.IsNullOrEmpty(c.ecrit)) { p.Y += 40f; p.Vide("e0b7", "Rien encore avec " + c.Fiche.nom + "."); }

        appelerIci = default;
        EnTete(p, c);
        Pied(p, c);
        if (appelerIci.zone != null) { string qui = appelerIci.cle; p.Toucher(appelerIci.zone, () => Telephone.Partager("telephone", new PartageTelephone { sorte = "appeler", texte = qui }), 30); }
    }
    private (RectTransform zone, string cle) appelerIci;

    private void Bulle(PageTelephone p, Messagerie.Message m)
    {
        bool moi = m.DuJoueur;
        Color fond = moi ? ThemeTelephone.Accent : ThemeTelephone.Carte, encre = moi ? ThemeTelephone.SurAccent : ThemeTelephone.Texte;
        if (m.photo != "")
        {
            const float Lp = 270f, Hp = 360f;
            var cadre = PageTelephone.Forme(p.Contenu, PageTelephone.L - PageTelephone.Marge - Lp, p.Y, Lp, Hp, fond, ThemeTelephone.Arrondi(24), "Photo");
            var image = Telephone.Image(m.photo);
            if (image != null)
            {
                cadre.color = Color.white;
                cadre.gameObject.AddComponent<Mask>().showMaskGraphic = false;
                PageTelephone.Photo(cadre.transform, 0f, 0f, Lp, Hp, image);
            }
            else
            {
                PageTelephone.Icone(cadre.transform, "e412", 0f, 90f, Lp, 80, encre);
                PageTelephone.Ecrire(cadre.transform, "Photo supprimée", 0f, 300f, Lp, 30f, 22, encre, 1, TextAnchor.UpperCenter);
            }
            p.Y += Hp + 8f;
            return;
        }
        float marge = m.lieu ? 62f : 20f, max = LargeurBulle - marge - 20f;
        var t = PageTelephone.Ecrire(p.Contenu, m.texte, 0f, 0f, max, 10f, 26, encre, 1, TextAnchor.UpperLeft, true);
        float l = Mathf.Min(max, PageTelephone.LargeurDe(t) + 2f), h = PageTelephone.Hauteur(t, l), L = l + marge + 20f, H = Mathf.Max(52f, h + 24f);
        var b = PageTelephone.Forme(p.Contenu, moi ? PageTelephone.L - PageTelephone.Marge - L : PageTelephone.Marge, p.Y, L, H, fond, ThemeTelephone.Arrondi(24), "Bulle").rectTransform;
        t.transform.SetParent(b, false);
        t.rectTransform.anchoredPosition = new Vector2(marge, -(H - h) * 0.5f);
        t.rectTransform.sizeDelta = new Vector2(l + 2f, h);
        if (m.lieu) PageTelephone.Icone(b, "e55f", 14f, (H - 40f) * 0.5f, 40f, 34, encre);
        p.Y += H + 8f;
    }

    // Trois points qui montent l'un après l'autre
    private static void Ecrit(PageTelephone p, Messagerie.Conversation c)
    {
        if (c.Fiche.Groupe) { PageTelephone.Ecrire(p.Contenu, c.ecrit, PageTelephone.Marge + 16f, p.Y + 2f, 300f, 26f, 20, ThemeTelephone.TexteDoux, 2); p.Y += 30f; }
        var b = PageTelephone.Forme(p.Contenu, PageTelephone.Marge, p.Y, 104f, 52f, ThemeTelephone.Carte, ThemeTelephone.Arrondi(24), "Écrit").rectTransform;
        var points = new Image[3];
        for (int i = 0; i < 3; i++) points[i] = PageTelephone.Forme(b, 26f + i * 20f, 20f, 12f, 12f, ThemeTelephone.TexteDoux, ThemeTelephone.Arrondi(6), "Point");
        p.Y += 60f;
        float temps = 0f;
        p.ChaqueImage += dt =>
        {
            temps += dt;
            for (int i = 0; i < 3; i++) if (points[i] != null) { float s = Mathf.Max(0f, Mathf.Sin(temps * 6f - i * 0.9f)); points[i].rectTransform.anchoredPosition = new Vector2(26f + i * 20f, -20f + s * 7f); points[i].canvasRenderer.SetAlpha(0.45f + 0.55f * s); }
        };
    }

    // Le nom reste en haut quand on remonte dans la conversation
    private void EnTete(PageTelephone p, Messagerie.Conversation c)
    {
        var haut = PageTelephone.Forme(p.Racine, 0f, 0f, PageTelephone.L, Entete, ThemeTelephone.Fond, null, "En-tête").rectTransform;
        Portrait.Dessiner(haut, c.Fiche, PageTelephone.Marge, 70f, 68f);
        PageTelephone.Ecrire(haut, c.Fiche.nom, 108f, 72f, 400f, 38f, 31, ThemeTelephone.Texte, 3);
        string dessous = c.Fiche.Groupe ? string.Join(", ", c.Fiche.membres.Where(m => m != null).Select(m => m.nom)) + ", vous" : c.Fiche.numero;
        PageTelephone.Ecrire(haut, dessous, 108f, 109f, 400f, 28f, 21, ThemeTelephone.TexteDoux);
        PageTelephone.Forme(haut, 0f, Entete - 2f, PageTelephone.L, 2f, ThemeTelephone.Trait);
        if (c.Fiche.Groupe) return;
        var appeler = PageTelephone.Forme(haut, PageTelephone.L - PageTelephone.Marge - 60f, 74f, 60f, 60f, ThemeTelephone.Carte, ThemeTelephone.Arrondi(30), "Appeler").rectTransform;
        PageTelephone.Icone(appeler, "e0b0", 0f, 0f, 60f, 32, ThemeTelephone.Succes);
        appelerIci = (appeler, c.contact);
    }

    private void Pied(PageTelephone p, Messagerie.Conversation c)
    {
        var f = Messagerie.Reponses(c);
        var boutons = new List<(string texte, string icone, System.Action fait)>();
        if (plus)
        {
            boutons.Add(("Envoyer une photo", "e412", () => { plus = false; if (!Telephone.Partager("photos", new PartageTelephone { sorte = "choisir", texte = c.contact })) Redessiner(); }));
            boutons.Add(("Envoyer ma position", "e55f", () => { plus = false; Messagerie.EnvoyerLieu(c.Fiche, Telephone.transform.position); Redessiner(); }));
            boutons.Add(("Fermer", "e5cd", () => { plus = false; Redessiner(); }));
        }
        else
        {
            if (f != null) for (int i = 0; i < f.reponses.Length; i++) { int n = i; boutons.Add((f.reponses[i].texte, null, () => { Telephone.Main.EcrireADeuxMains(1.6f); if (EtatTelephone.Actuel.reglages.mode == 0) Telephone.HautParleur.Jouer(ReglagesTelephone.ParDefaut.envoye, 0.4f); Messagerie.Repondre(c, n); })); }
            boutons.Add(("Photo ou position", "e145", () => { plus = true; Redessiner(); }));
        }
        // Chaque réponse sur une ou deux lignes, la première en haut
        float total = 26f;
        var tailles = new float[boutons.Count];
        for (int i = 0; i < boutons.Count; i++)
        {
            var essai = PageTelephone.Ecrire(p.Racine, boutons[i].texte, 0f, 0f, p.LargeurUtile - 48f, 10f, 25, Color.white, 2, TextAnchor.UpperLeft, true);
            tailles[i] = boutons[i].icone != null ? 58f : Mathf.Max(60f, PageTelephone.Hauteur(essai, p.LargeurUtile - 48f) + 26f);
            total += tailles[i] + 10f;
            essai.gameObject.SetActive(false);
            Object.Destroy(essai.gameObject);
        }
        p.Pied = total + 6f;
        var fond = PageTelephone.Forme(p.Racine, 0f, PageTelephone.H - total, PageTelephone.L, total, ThemeTelephone.Fond, null, "Réponses").rectTransform;
        PageTelephone.Forme(fond, 0f, 0f, PageTelephone.L, 2f, ThemeTelephone.Trait);
        float y = 14f;
        for (int i = 0; i < boutons.Count; i++)
        {
            var (texte, icone, fait) = boutons[i];
            bool reponse = icone == null;
            var b = PageTelephone.Forme(fond, PageTelephone.Marge, y, p.LargeurUtile, tailles[i], reponse ? Color.Lerp(ThemeTelephone.Fond, ThemeTelephone.Accent, 0.34f) : ThemeTelephone.Carte, ThemeTelephone.Arrondi(28), "Réponse").rectTransform;
            if (icone != null) PageTelephone.Icone(b, icone, 16f, (tailles[i] - 40f) * 0.5f, 40f, 30, ThemeTelephone.TexteDoux);
            PageTelephone.Ecrire(b, texte, reponse ? 24f : 64f, 0f, p.LargeurUtile - (reponse ? 48f : 88f), tailles[i], 25, reponse ? ThemeTelephone.Texte : ThemeTelephone.TexteDoux, 2, TextAnchor.MiddleLeft, reponse);
            p.Toucher(b, fait, 28);
            y += tailles[i] + 10f;
        }
    }
}
