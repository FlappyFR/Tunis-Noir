using System.Linq;
using UnityEngine;

/// <summary>Horoscope : une phrase absurde par jour, une couleur et trois notes (docs/TELEPHONE.md, partie 15). Tout vient du service Horoscope.</summary>
public sealed class ApplicationHoroscope : ApplicationTelephone
{
    private static readonly string[] mois = { "janvier", "février", "mars", "avril", "mai", "juin", "juillet", "août", "septembre", "octobre", "novembre", "décembre" };
    private static readonly int[] jours = { 31, 29, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31 };
    private static readonly Color Nuit = ThemeTelephone.Hexa(0x3A1F4D), Or = ThemeTelephone.Hexa(0xF2C66D);
    private int jourChoisi = 1, moisChoisi = 1;

    public override int Pastille => Horoscope.Lu ? 0 : 1;

    protected override void Installee()
    {
        Horoscope.Change += Redessiner;
        Telephone.gameObject.AddComponent<ScenesDHoroscope>();
    }
    public override void Retirer() => Horoscope.Change -= Redessiner;

    protected override void Accueil(PageTelephone p)
    {
        if (!Horoscope.Commence) { Naissance(p); return; }
        var f = Horoscope.Aujourdhui;
        Horoscope.Lire();
        var n = Horoscope.Notes(Horoscope.Journee);
        p.Titre(Horoscope.Signes[Horoscope.Signe], Calendrier.Long(Horoscope.Journee));
        var c = p.Carte(420f, Nuit);
        PageTelephone.Icone(c, "e65f", (p.LargeurUtile - 80f) * 0.5f, 34f, 80f, 58, Or);
        var t = PageTelephone.Ecrire(c, f != null ? f.texte : "Les astres se taisent.", 34f, 130f, p.LargeurUtile - 68f, 260f, 42, Color.white, 2, TextAnchor.MiddleCenter, retour: true, fixe: true);
        t.name = "Phrase du jour";

        var k = p.Carte(84f);
        PageTelephone.Forme(k, 20f, 20f, 44f, 44f, ThemeTelephone.Hexa(Horoscope.Couleurs[n.couleur].couleur), ThemeTelephone.Arrondi(21));
        PageTelephone.Ecrire(k, "Couleur du jour", 84f, 0f, 240f, 84f, 27, ThemeTelephone.TexteDoux, 1, TextAnchor.MiddleLeft);
        PageTelephone.Ecrire(k, Horoscope.Couleurs[n.couleur].nom, 84f, 0f, p.LargeurUtile - 108f, 84f, 28, ThemeTelephone.Texte, 2, TextAnchor.MiddleRight);
        var e = p.Carte(212f);
        Note(e, p.LargeurUtile, 16f, "Amour", n.amour);
        Note(e, p.LargeurUtile, 78f, "Argent", n.argent);
        Note(e, p.LargeurUtile, 140f, "Klaxon", n.klaxon);
        p.Bouton("Envoyer à un ami", () => Aller(Amis), false, icone: "e163");
    }

    private static void Note(RectTransform c, float largeur, float y, string nom, int note)
    {
        PageTelephone.Ecrire(c, nom, 24f, y, 200f, 56f, 28, ThemeTelephone.Texte, 2, TextAnchor.MiddleLeft);
        for (int i = 0; i < 5; i++) PageTelephone.Icone(c, i < note ? "e838" : "e83a", largeur - 24f - (5 - i) * 46f, y + 6f, 44f, 36, i < note ? Or : ThemeTelephone.Trait);
    }

    // La première fois : sa date de naissance
    private void Naissance(PageTelephone p)
    {
        p.Titre("Horoscope", "Votre date de naissance ?");
        var c = p.Carte(230f, Nuit);
        PageTelephone.Icone(c, "e65f", (p.LargeurUtile - 80f) * 0.5f, 26f, 80f, 58, Or);
        PageTelephone.Ecrire(c, Horoscope.Signes[Horoscope.SigneDe(jourChoisi, moisChoisi)], 0f, 118f, p.LargeurUtile, 80f, 50, Color.white, 3, TextAnchor.MiddleCenter, fixe: true);
        p.Curseur("Jour", jourChoisi, 1, jours[moisChoisi - 1], 1, v => { jourChoisi = v; Redessiner(); });
        p.Choix("Mois", mois, moisChoisi - 1, v => { moisChoisi = v + 1; jourChoisi = Mathf.Min(jourChoisi, jours[v]); Redessiner(); });
        p.Espace(10f);
        p.Bouton($"Né le {jourChoisi}{(jourChoisi == 1 ? "er" : "")} {mois[moisChoisi - 1]}", () => Horoscope.Naitre(jourChoisi, moisChoisi));
    }

    private void Amis(PageTelephone p)
    {
        p.Titre("Envoyer à");
        foreach (var x in Repertoire.Connus.Where(x => !x.Groupe && !x.secours))
        {
            var c = x;
            p.Ligne(c.nom, null, null, () => Envoyer(c), "e7fd", c.couleur);
        }
    }

    /// <summary>Le contact répond avec le sien.</summary>
    private void Envoyer(FicheContact c)
    {
        var f = Horoscope.Aujourdhui;
        if (f == null) return;
        Messagerie.EnvoyerTexte(c, $"Mon horoscope : « {f.texte} »", Horoscope.DuContact(c));
        Revenir();
        Telephone.Partager("messages", new PartageTelephone { sorte = "contact", texte = c.cle });
    }
}
