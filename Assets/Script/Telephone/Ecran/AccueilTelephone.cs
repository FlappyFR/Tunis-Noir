using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>L'accueil (heure, icônes, quatre applications fixes en bas) et l'écran verrouillé (heure, date, notifications).</summary>
public sealed class AccueilTelephone
{
    private readonly Telephone telephone;
    private readonly Dictionary<ApplicationTelephone, Text> pastilles = new Dictionary<ApplicationTelephone, Text>();
    private int minute = -1;

    public AccueilTelephone(Telephone telephone) => this.telephone = telephone;

    // Le haut et le bas du fond d'écran sont assombris : tout reste lisible sur n'importe quelle photo
    private static void Voiles(PageTelephone p, float sombre)
    {
        var haut = PageTelephone.Forme(p.Racine, 0f, 0f, PageTelephone.L, 460f, new Color(0f, 0f, 0f, 0.55f), ThemeTelephone.Degrade, "Voile du haut").rectTransform;
        haut.localScale = new Vector3(1f, -1f, 1f);
        haut.anchoredPosition = new Vector2(0f, -460f);
        var bas = PageTelephone.Forme(p.Racine, 0f, 0f, PageTelephone.L, 620f, new Color(0f, 0f, 0f, 0.6f), ThemeTelephone.Degrade, "Voile du bas").rectTransform;
        bas.anchoredPosition = new Vector2(0f, -(PageTelephone.H - 620f));
        haut.SetAsFirstSibling();
        bas.SetAsFirstSibling();
        PageTelephone.Forme(p.Racine, 0f, 0f, PageTelephone.L, PageTelephone.H, new Color(0f, 0f, 0f, sombre), null, "Voile").transform.SetAsFirstSibling();
    }

    // Un texte blanc posé directement sur une photo
    private static Text Ombre(Text t)
    {
        var o = t.gameObject.AddComponent<Shadow>();
        (o.effectColor, o.effectDistance) = (new Color(0f, 0f, 0f, 0.62f), new Vector2(1.5f, -2f));
        return t;
    }

    public void Accueil(PageTelephone p)
    {
        p.Transparente = true;
        pastilles.Clear();
        Voiles(p, 0.12f);
        var heure = Ombre(PageTelephone.Ecrire(p.Contenu, HeureJeu.Texte, 34f, 74f, 460f, 118f, 112, Color.white, 0, fixe: true));
        Ombre(PageTelephone.Ecrire(p.Contenu, Calendrier.Aujourdhui, 40f, 200f, 460f, 36f, 28, new Color(1f, 1f, 1f, 0.92f), 2, fixe: true));
        int n = 0, bas = 0;
        const float Cellule = (PageTelephone.L - 36f) / 4f;
        var quai = PageTelephone.Forme(p.Contenu, 14f, 996f, PageTelephone.L - 28f, 152f, new Color(0.04f, 0.05f, 0.07f, 0.42f), ThemeTelephone.Arrondi(44), "Quai");
        foreach (var a in telephone.Applications)
        {
            if (a.Fiche.fixe) Icone(p, a, 18f + bas++ * Cellule, 1012f, Cellule);
            else { Icone(p, a, 18f + n % 4 * Cellule, 392f + n / 4 * 158f, Cellule); n++; }
        }
        p.ChaqueImage = _ =>
        {
            int m = Mathf.FloorToInt(HeureJeu.Heure * 60f);
            if (m != minute) { minute = m; heure.text = HeureJeu.Texte; }
            foreach (var (a, t) in pastilles) Compter(a, t);
        };
        quai.transform.SetSiblingIndex(2);
        p.Y = 0f;
    }

    private void Icone(PageTelephone p, ApplicationTelephone a, float x, float y, float l)
    {
        const float Cote = 88f;
        var zone = PageTelephone.Zone(p.Contenu, x + (l - Cote) * 0.5f, y, Cote, Cote, a.Fiche.nom);
        PageTelephone.Forme(zone, 0f, 0f, Cote, Cote, a.Fiche.couleur, ThemeTelephone.Porte);
        PageTelephone.Icone(zone, a.Fiche.icone, 0f, 3f, Cote, 50, Color.white);
        // En roulant, elle attend l'arrêt
        if (telephone.AttendLArret(a)) PageTelephone.Forme(zone, 0f, 0f, Cote, Cote, new Color(0.05f, 0.06f, 0.08f, 0.68f), ThemeTelephone.Porte, "En attente");
        Ombre(PageTelephone.Ecrire(p.Contenu, a.Fiche.nom, x, y + Cote + 5f, l, 28f, 21, Color.white, 2, TextAnchor.UpperCenter, fixe: true));
        var rond = PageTelephone.Forme(zone, Cote - 24f, -8f, 32f, 32f, ThemeTelephone.Danger, ThemeTelephone.Arrondi(15), "Pastille");
        var t = PageTelephone.Ecrire(rond.transform, "", 0f, 0f, 32f, 31f, 21, Color.white, 3, TextAnchor.MiddleCenter, fixe: true);
        pastilles[a] = t;
        Compter(a, t);
        p.Toucher(zone, () => telephone.Ouvrir(a), 24);
    }

    private static void Compter(ApplicationTelephone a, Text t)
    {
        int n = a.Pastille;
        var g = t.transform.parent.gameObject;
        if (g.activeSelf != n > 0) g.SetActive(n > 0);
        string s = n > 9 ? "9+" : n.ToString();
        if (n > 0 && t.text != s) t.text = s;
    }

    /// <summary>La voiture roule : l'application ouverte attend l'arrêt.</summary>
    public void EnRoute(PageTelephone p)
    {
        p.Transparente = true;
        Voiles(p, 0.55f);
        PageTelephone.Icone(PageTelephone.Forme(p.Contenu, (PageTelephone.L - 130f) * 0.5f, 330f, 130f, 130f, new Color(1f, 1f, 1f, 0.14f), ThemeTelephone.Arrondi(64)).transform, "e531", 0f, 0f, 130f, 72, Color.white);
        PageTelephone.Ecrire(p.Contenu, "Vous conduisez", 0f, 490f, PageTelephone.L, 60f, 46, Color.white, 3, TextAnchor.UpperCenter, fixe: true);
        PageTelephone.Ecrire(p.Contenu, telephone.Ouverte != null ? telephone.Ouverte.Fiche.nom + " attend l'arrêt." : "", 0f, 556f, PageTelephone.L, 40f, 28, new Color(1f, 1f, 1f, 0.85f), 1, TextAnchor.UpperCenter, fixe: true);
        p.Y = 640f;
        p.Bouton("Téléphoner", () => telephone.Ouvrir("telephone"), icone: "e0b0");
        p.Y = 0f;
    }

    public void Verrou(PageTelephone p)
    {
        p.Transparente = true;
        Voiles(p, 0.3f);
        var heure = Ombre(PageTelephone.Ecrire(p.Contenu, HeureJeu.Texte, 0f, 150f, PageTelephone.L, 150f, 148, Color.white, 1, TextAnchor.UpperCenter, fixe: true));
        Ombre(PageTelephone.Ecrire(p.Contenu, Calendrier.Aujourdhui, 0f, 318f, PageTelephone.L, 40f, 30, Color.white, 2, TextAnchor.UpperCenter, fixe: true));
        p.Y = 420f;
        telephone.MontrerLesNotifications(p);
        // Au clavier et à la manette : ouvrir d'abord, la lampe à côté
        var ouvrir = PageTelephone.Zone(p.Contenu, 160f, 1026f, 220f, 112f, "Ouvrir");
        p.Toucher(ouvrir, () => telephone.AllerAccueil(1), 40);
        var lampe = PageTelephone.Forme(p.Contenu, 40f, 1042f, 80f, 80f, telephone.Lampe.Allumee ? new Color(1f, 0.95f, 0.78f, 0.95f) : new Color(0f, 0f, 0f, 0.45f), ThemeTelephone.Arrondi(39), "Lampe");
        PageTelephone.Icone(lampe.transform, telephone.Lampe.Allumee ? "f00b" : "f00a", 0f, 0f, 80f, 40, telephone.Lampe.Allumee ? Color.black : Color.white);
        p.Toucher(lampe.rectTransform, () => { telephone.BasculerLaLampe(); p.Redessiner(); }, 39);
        PageTelephone.Icone(p.Contenu, "e898", (PageTelephone.L - 60f) * 0.5f, 1040f, 60f, 40, new Color(1f, 1f, 1f, 0.85f));
        Ombre(PageTelephone.Ecrire(p.Contenu, "Touchez pour ouvrir", 0f, 1100f, PageTelephone.L, 30f, 23, new Color(1f, 1f, 1f, 0.85f), 1, TextAnchor.UpperCenter, fixe: true));
        p.ChaqueImage = _ => { int m = Mathf.FloorToInt(HeureJeu.Heure * 60f); if (m == minute) return; minute = m; heure.text = HeureJeu.Texte; };
        p.Y = Mathf.Min(p.Y, 1100f);
    }
}
