using System.Linq;
using UnityEngine;

/// <summary>Téléphone : favoris, récents, contacts, clavier, et l'appel en cours (docs/TELEPHONE.md, partie 3). Tout le travail est dans Appels.</summary>
public sealed class ApplicationAppels : ApplicationTelephone
{
    private static readonly (string nom, string icone)[] onglets = { ("Favoris", "e838"), ("Récents", "e889"), ("Contacts", "e7fd"), ("Clavier", "e0bc") };
    private int onglet = 1;
    private string tape = "";
    private bool surLAppel;
    private Appels A => Telephone.Appels;

    public override int Pastille => A != null ? A.Manques : 0;

    protected override void Installee() { A.Change += Bouger; Repertoire.Change += Bouger; }
    public override void Retirer() { A.Change -= Bouger; Repertoire.Change -= Bouger; }
    private void Bouger() { if (EstOuverte) Redessiner(); }
    protected override void Ouvre() { if (A.EnCours) MontrerLAppel(); else VoirLesRecents(); }
    protected override void Ferme() => surLAppel = false;
    protected override bool SurRetour() { surLAppel = false; return false; }
    public override void Pause(bool enPause) { if (!enPause) VoirLesRecents(); }

    private void VoirLesRecents() { if (onglet != 1) return; A.VoirLesManques(); Telephone.Notifications.Oublier(Fiche.cle); }
    public override void OuvrirDepuisUneNotification(string argument) { onglet = 1; VoirLesRecents(); Redessiner(); }

    /// <summary>« appeler » : appelle ce contact (texte = sa clé). « contact » : ouvre sa fiche.</summary>
    public override bool Partager(PartageTelephone partage)
    {
        if (partage == null || Repertoire.Trouver(partage.texte) is not { } c) return false;
        if (partage.sorte == "appeler") return A.Appeler(c);
        if (partage.sorte != "contact") return false;
        Telephone.Ouvrir(this);
        RevenirAuDebut();
        Aller(p => Contact(p, c));
        return true;
    }

    internal void MontrerLAppel()
    {
        if (surLAppel) { Redessiner(); return; }
        RevenirAuDebut();
        surLAppel = true;
        Aller(EnAppel);
    }

    internal void QuitterLAppel() { surLAppel = false; RevenirAuDebut(); }

    // ------------------------------------------------------------------
    // Pages
    // ------------------------------------------------------------------

    protected override void Accueil(PageTelephone p)
    {
        p.Titre(onglets[onglet].nom);
        if (Telephone.Barres == 0) p.Paragraphe("Pas de réseau", 24, ThemeTelephone.Danger, 2);
        switch (onglet)
        {
            case 0:
                foreach (var c in Repertoire.Connus) if (Repertoire.Etat(c).favori && !c.Groupe) Personne(p, c, () => A.Appeler(c));
                if (p.Elements.Count == 0) p.Vide("e838", "Aucun favori. L'étoile est dans la fiche du contact.");
                break;
            case 1: Recents(p); break;
            case 2: foreach (var c in Repertoire.Connus) if (!c.Groupe) Personne(p, c, () => Aller(q => Contact(q, c)), true); break;
            default: Clavier(p); break;
        }
        Onglets(p);
    }

    private static void Personne(PageTelephone p, FicheContact c, System.Action valider, bool fleche = false, string detail = null, Color? couleur = null)
    {
        var l = p.Carte(88f, null, valider, 10f);
        Portrait.Dessiner(l, c, 14f, 14f, 60f);
        PageTelephone.Ecrire(l, c.nom, 90f, detail == null ? 0f : 12f, p.LargeurUtile - 150f, detail == null ? 88f : 36f, 28, couleur ?? ThemeTelephone.Texte, 2, detail == null ? TextAnchor.MiddleLeft : TextAnchor.UpperLeft);
        if (detail != null) PageTelephone.Ecrire(l, detail, 90f, 47f, p.LargeurUtile - 150f, 30f, 22, ThemeTelephone.TexteDoux);
        PageTelephone.Icone(l, fleche ? "e5cc" : "e0b0", p.LargeurUtile - 60f, 22f, 44f, 32, fleche ? ThemeTelephone.TexteDoux : ThemeTelephone.Succes);
    }

    private void Recents(PageTelephone p)
    {
        if (A.Recents.Count == 0) { p.Vide("e889", "Aucun appel."); return; }
        foreach (var t in A.Recents)
        {
            var c = Repertoire.Trouver(t.contact);
            string numero = t.numero;
            bool manque = t.sorte == Appels.Sorte.Manque;
            var l = p.Carte(92f, null, () => { if (c != null) A.Appeler(c); else A.Appeler(numero); }, 10f);
            PageTelephone.Icone(l, t.sorte switch { Appels.Sorte.Sortant => "e0b2", Appels.Sorte.Entrant => "e0b5", Appels.Sorte.Manque => "e0b4", _ => "e14b" }, 16f, 24f, 44f, 32, manque ? ThemeTelephone.Danger : ThemeTelephone.TexteDoux);
            var quand = PageTelephone.Ecrire(l, Calendrier.Relatif(t.quand), 76f, 0f, p.LargeurUtile - 98f, 92f, 23, ThemeTelephone.TexteDoux, 1, TextAnchor.MiddleRight);
            float large = p.LargeurUtile - 110f - PageTelephone.LargeurDe(quand);
            PageTelephone.Ecrire(l, Appels.NomDe(c, numero), 76f, 14f, large, 36f, 28, manque ? ThemeTelephone.Danger : ThemeTelephone.Texte, 2);
            string duree = t.duree >= 1f ? $", {(int)t.duree / 60} min {(int)t.duree % 60:00} s" : "";
            PageTelephone.Ecrire(l, t.sorte switch { Appels.Sorte.Sortant => "Sortant", Appels.Sorte.Entrant => "Entrant", Appels.Sorte.Manque => "Manqué", _ => "Refusé" } + duree, 76f, 50f, large, 30f, 22, ThemeTelephone.TexteDoux);
        }
    }

    private void Contact(PageTelephone p, FicheContact c)
    {
        var s = Repertoire.Etat(c);
        p.Y += 20f;
        Portrait.Dessiner(p.Contenu, c, (PageTelephone.L - 150f) * 0.5f, p.Y, 150f);
        p.Y += 166f;
        PageTelephone.Ecrire(p.Contenu, c.nom, 0f, p.Y, PageTelephone.L, 52f, 40, ThemeTelephone.Texte, 3, TextAnchor.UpperCenter);
        PageTelephone.Ecrire(p.Contenu, c.numero, 0f, p.Y + 54f, PageTelephone.L, 36f, 26, ThemeTelephone.TexteDoux, 1, TextAnchor.UpperCenter);
        p.Y += 112f;
        p.Bouton("Appeler", () => A.Appeler(c), true, ThemeTelephone.Succes, "e0b0");
        if (c.secours) return;
        p.Bouton("Écrire", () => Telephone.Partager("messages", new PartageTelephone { sorte = "contact", texte = c.cle }), false, icone: "e0c9");
        p.Espace(8f);
        p.Interrupteur("Favori", s.favori, v => { s.favori = v; Redessiner(); });
        var sonneries = ReglagesTelephone.ParDefaut.sonneries;
        if (sonneries != null && sonneries.Length > 0)
        {
            int n = s.sonnerie < 0 ? 0 : s.sonnerie + 1;
            p.Choix("Sonnerie", new[] { "Par défaut" }.Concat(sonneries.Select(x => x.nom)).ToArray(), n, i => { s.sonnerie = i - 1; Telephone.HautParleur.Sonner(s.sonnerie, 3f); Redessiner(); });
        }
        p.Interrupteur("Bloquer", s.bloque, v => { s.bloque = v; Redessiner(); }, "Ni appel, ni message");
    }

    private void Clavier(PageTelephone p)
    {
        var c = tape == "" ? null : Repertoire.Connus.FirstOrDefault(x => !x.Groupe && x.numero.Replace(" ", "") == tape);
        PageTelephone.Ecrire(p.Contenu, tape, 0f, p.Y + 6f, PageTelephone.L, 74f, 56, ThemeTelephone.Texte, 1, TextAnchor.MiddleCenter);
        PageTelephone.Ecrire(p.Contenu, c != null ? c.nom : "", 0f, p.Y + 80f, PageTelephone.L, 34f, 25, ThemeTelephone.Accent, 2, TextAnchor.UpperCenter);
        p.Y += 128f;
        const float Cote = 104f, Pas = 138f, Haut = 118f;
        float x0 = (PageTelephone.L - Cote - 2f * Pas) * 0.5f;
        string touches = "123456789*0#";
        for (int i = 0; i < 12; i++)
        {
            string t = touches[i].ToString();
            var z = PageTelephone.Forme(p.Contenu, x0 + i % 3 * Pas, p.Y + i / 3 * Haut, Cote, Cote, ThemeTelephone.Carte, ThemeTelephone.Arrondi(52), "Touche " + t).rectTransform;
            PageTelephone.Ecrire(z, t, 0f, 0f, Cote, Cote, 44, ThemeTelephone.Texte, 1, TextAnchor.MiddleCenter, fixe: true);
            p.Toucher(z, () => { if (tape.Length < 12) tape += t; Redessiner(); }, 52);
        }
        p.Y += 4f * Haut + 6f;
        var vert = PageTelephone.Forme(p.Contenu, x0 + Pas, p.Y, Cote, Cote, ThemeTelephone.Succes, ThemeTelephone.Arrondi(52), "Appeler").rectTransform;
        PageTelephone.Icone(vert, "e0b0", 0f, 0f, Cote, 50, Color.white);
        p.Toucher(vert, () => A.Appeler(tape), 52);
        if (tape != "")
        {
            var efface = PageTelephone.Zone(p.Contenu, x0 + 2f * Pas, p.Y, Cote, Cote, "Effacer");
            PageTelephone.Icone(efface, "e14a", 0f, 0f, Cote, 44, ThemeTelephone.TexteDoux);
            p.Toucher(efface, () => { tape = tape.Substring(0, tape.Length - 1); Redessiner(); }, 52);
        }
        p.Y += Cote - 40f;
    }

    private void Onglets(PageTelephone p)
    {
        const float H = 118f;
        p.Pied = H;
        var fond = PageTelephone.Forme(p.Racine, 0f, PageTelephone.H - H, PageTelephone.L, H, ThemeTelephone.Fond, null, "Onglets").rectTransform;
        PageTelephone.Forme(fond, 0f, 0f, PageTelephone.L, 2f, ThemeTelephone.Trait);
        const float L = (PageTelephone.L - 40f) / 4f;
        for (int i = 0; i < 4; i++)
        {
            int n = i;
            var z = PageTelephone.Zone(fond, 20f + i * L, 8f, L, 88f, onglets[i].nom);
            var encre = i == onglet ? ThemeTelephone.Accent : ThemeTelephone.TexteDoux;
            PageTelephone.Icone(z, onglets[i].icone, (L - 48f) * 0.5f, 6f, 48f, 36, encre);
            PageTelephone.Ecrire(z, onglets[i].nom, 0f, 54f, L, 28f, 20, encre, i == onglet ? 3 : 1, TextAnchor.UpperCenter);
            p.Toucher(z, () => { onglet = n; VoirLesRecents(); Redessiner(); }, 24);
        }
    }

    private void EnAppel(PageTelephone p)
    {
        var fini = A.Etape is EtapeDAppel.Fin or EtapeDAppel.Aucune;
        p.Y = 190f;
        Portrait.Dessiner(p.Contenu, A.Contact, (PageTelephone.L - 190f) * 0.5f, p.Y, 190f);
        PageTelephone.Ecrire(p.Contenu, A.Nom, 20f, p.Y + 214f, PageTelephone.L - 40f, 58f, 46, ThemeTelephone.Texte, 3, TextAnchor.UpperCenter);
        PageTelephone.Ecrire(p.Contenu, fini ? A.Issue switch
        {
            IssueDAppel.SansReponse => "Pas de réponse", IssueDAppel.RefuseParLui => "Appel refusé", IssueDAppel.Indisponible => "Injoignable", IssueDAppel.SansReseau => "Pas de réseau", IssueDAppel.Coupe => "Appel coupé", _ => "Appel terminé",
        } : A.Entrant ? "Appel entrant" : "Ça sonne…", 20f, p.Y + 280f, PageTelephone.L - 40f, 40f, 28, ThemeTelephone.TexteDoux, 1, TextAnchor.UpperCenter);
        if (!A.Entrant) return;
        void Rond(float x, string nom, string icone, Color couleur, System.Action fait)
        {
            var z = PageTelephone.Forme(p.Contenu, x, 860f, 124f, 124f, couleur, ThemeTelephone.Arrondi(62), nom).rectTransform;
            PageTelephone.Icone(z, icone, 0f, 0f, 124f, 58, Color.white);
            PageTelephone.Ecrire(p.Contenu, nom, x - 40f, 994f, 204f, 34f, 24, ThemeTelephone.Texte, 2, TextAnchor.UpperCenter);
            p.Toucher(z, fait, 62);
        }
        Rond(76f, "Refuser", "e0b1", ThemeTelephone.Danger, A.Refuser);
        Rond(PageTelephone.L - 200f, "Répondre", "e0b0", ThemeTelephone.Succes, A.Decrocher);
    }
}
