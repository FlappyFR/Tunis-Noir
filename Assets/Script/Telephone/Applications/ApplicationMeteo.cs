using System.Collections.Generic;
using UnityEngine;

/// <summary>Météo : maintenant, heure par heure, cinq jours, et les alertes (docs/TELEPHONE.md, partie 10). Elle lit Climat, elle ne décide rien.</summary>
public sealed class ApplicationMeteo : ApplicationTelephone
{
    private const float L = PageTelephone.L, H = PageTelephone.H;
    private static readonly Color Vitre = new Color(0.05f, 0.09f, 0.13f, 0.34f), Doux = new Color(1f, 1f, 1f, 0.72f);
    private const int Colonnes = 6;
    private int depuis, minute = -1;

    protected override void Installee() => Climat.Alerte += Prevenir;
    public override void Retirer() => Climat.Alerte -= Prevenir;

    private void Prevenir(Climat.Evenement e) => Telephone.Notifications.Envoyer(Fiche.cle, "Alerte : " + Climat.Nom(e.Quoi).ToLowerInvariant(), "À partir de " + HeureJeu.Ecrire((float)(e.Debut % 24d)));

    protected override void Ouvre() => depuis = 0;
    
    // Une ou deux formes l'une sur l'autre : le soleil derrière son nuage, l'éclair dessous
    private static void Icone(Transform parent, float x, float y, float cote, Ciel c, bool nuit)
    {
        Color soleil = ThemeTelephone.Hexa(0xFFD467), eau = ThemeTelephone.Hexa(0xA9D4F5), gris = ThemeTelephone.Hexa(0xDCE4EC);
        void I(string code, float dx, float dy, float taille, Color t) => PageTelephone.Icone(parent, code, x + dx * cote, y + dy * cote, cote, Mathf.RoundToInt(cote * taille), t);
        void Astre() => I(nuit ? "ef44" : "e430", 0.2f, -0.17f, 0.52f, nuit ? Color.white : soleil);
        switch (c)
        {
            case Ciel.Canicule: I("e1ff", 0f, 0f, 0.8f, ThemeTelephone.Hexa(0xFF8A5C)); break;
            case Ciel.GrandSoleil: I(nuit ? "ef44" : "e430", 0f, 0f, 0.8f, nuit ? Color.white : soleil); break;
            case Ciel.Nuageux: Astre(); I("e2bd", -0.06f, 0.08f, 0.7f, gris); break;
            case Ciel.Couvert: I("e2bd", 0f, 0f, 0.8f, gris); break;
            case Ciel.Brume: I("e818", 0f, 0f, 0.8f, gris); break;
            case Ciel.VentFort: I("efd8", 0f, 0f, 0.8f, gris); break;
            case Ciel.PluieFine: Astre(); I("ebdb", -0.06f, 0.08f, 0.72f, eau); break;
            case Ciel.Pluie: I("ebdb", 0f, 0f, 0.82f, eau); break;
            case Ciel.Deluge: I("ebdb", 0f, 0f, 0.92f, ThemeTelephone.Hexa(0x6FB4F0)); break;
            case Ciel.Neige: I("eb3b", 0f, 0f, 0.8f, Color.white); break;
            case Ciel.Orage: I("e2bd", 0f, -0.1f, 0.8f, ThemeTelephone.Hexa(0xB4C0CC)); I("e3e7", 0f, 0.2f, 0.52f, soleil); break;
            default: I("efd8", 0f, 0f, 0.8f, ThemeTelephone.Hexa(0xF0C88A)); break;
        }
    }
    private static bool Nuit(double total) { int j = (int)System.Math.Floor(total / 24d); float h = (float)(total - j * 24d); var (a, b) = JourEtNuit.LeverEtCoucher(j); return h < a || h > b; }
    private static string Degres(float t) => Mathf.RoundToInt(t) + "°";

    protected override void Accueil(PageTelephone p)
    {
        p.Transparente = true;
        var r = Climat.Maintenant;
        bool nuit = Nuit(HeureJeu.Total);
        var bouge = Fond(p, r.ciel, nuit);
        minute = Mathf.FloorToInt(HeureJeu.Heure);
        int jour = HeureJeu.Jour;
        p.ChaqueImage = dt => { bouge(dt); if (Mathf.FloorToInt(HeureJeu.Heure) != minute) Redessiner(); };

        PageTelephone.Ecrire(p.Contenu, "Tunis", 0f, 74f, L, 44f, 34, Color.white, 2, TextAnchor.MiddleCenter, fixe: true);
        PageTelephone.Ecrire(p.Contenu, Degres(r.temperature), 12f, 112f, L, 150f, 132, Color.white, 1, TextAnchor.MiddleCenter, fixe: true).name = "Température";
        PageTelephone.Ecrire(p.Contenu, Climat.Nom(r.ciel), 0f, 262f, L, 42f, 32, Color.white, 2, TextAnchor.MiddleCenter, fixe: true);
        PageTelephone.Ecrire(p.Contenu, $"Ressenti {Degres(r.ressenti)}", 0f, 302f, L, 36f, 26, Doux, 1, TextAnchor.MiddleCenter, fixe: true);
        p.Y = 362f;

        // Une alerte en cours ou à venir dans les trois heures
        if (Climat.EvenementDu(jour) is { } e && HeureJeu.Total < e.Fin && HeureJeu.Total >= e.Debut - Climat.Avance)
        {
            var a = p.Carte(72f, new Color(0.78f, 0.27f, 0.14f, 0.88f));
            PageTelephone.Icone(a, "e002", 18f, 14f, 44f, 34, Color.white);
            PageTelephone.Ecrire(a, Climat.Nom(e.Quoi) + (HeureJeu.Total < e.Debut ? " à " + HeureJeu.Ecrire((float)(e.Debut % 24d)) : $" jusqu'à {HeureJeu.Ecrire((float)(e.Fin % 24d))}"), 74f, 0f, p.LargeurUtile - 90f, 72f, 28, Color.white, 2, TextAnchor.MiddleLeft, fixe: true).name = "Alerte";
        }

        Heures(p);
        Jours(p, jour);

        var v = p.Carte(236f, Vitre);
        var (lever, coucher) = JourEtNuit.LeverEtCoucher(jour);
        float m = p.LargeurUtile * 0.5f;
        Detail(v, 0f, 0f, "Vent", $"{Mathf.RoundToInt(r.vent)} km/h");
        Detail(v, m, 0f, "Mer", Climat.Nom(r.mer));
        Detail(v, 0f, 112f, "Lever du soleil", HeureJeu.Ecrire(lever));
        Detail(v, m, 112f, "Coucher", HeureJeu.Ecrire(coucher));
    }

    private static void Detail(RectTransform c, float x, float y, string nom, string valeur)
    {
        PageTelephone.Ecrire(c, nom, x + 24f, y + 20f, 220f, 32f, 23, Doux, 1, fixe: true);
        PageTelephone.Ecrire(c, valeur, x + 24f, y + 52f, 220f, 44f, 33, Color.white, 2, fixe: true);
    }

    // Heure par heure, jusqu'à minuit et un peu après : gauche et droite, ou un clic, pour avancer
    private void Heures(PageTelephone p)
    {
        const int Total = 24;
        var c = p.Carte(178f, Vitre);
        c.name = "Heures";
        float l = (p.LargeurUtile - 20f) / Colonnes;
        double debut = System.Math.Floor(HeureJeu.Total);
        for (int i = 0; i < Colonnes; i++)
        {
            double t = debut + depuis + i;
            var r = Climat.A(depuis + i == 0 ? HeureJeu.Total : t);
            float x = 10f + i * l;
            PageTelephone.Ecrire(c, depuis + i == 0 ? "Là" : $"{(int)(t % 24d)} h", x, 18f, l, 30f, 23, Doux, 2, TextAnchor.MiddleCenter, fixe: true);
            Icone(c, x + (l - 52f) * 0.5f, 56f, 52f, r.ciel, Nuit(t));
            PageTelephone.Ecrire(c, Degres(r.temperature), x, 114f, l, 36f, 28, Color.white, 2, TextAnchor.MiddleCenter, fixe: true);
        }
        // Où on en est dans les 24 heures
        float barre = (p.LargeurUtile - 160f) * Colonnes / Total;
        PageTelephone.Forme(c, 80f, 162f, p.LargeurUtile - 160f, 4f, new Color(1f, 1f, 1f, 0.18f), ThemeTelephone.Arrondi(2));
        PageTelephone.Forme(c, 80f + (p.LargeurUtile - 160f) * depuis / Total, 162f, barre, 4f, new Color(1f, 1f, 1f, 0.7f), ThemeTelephone.Arrondi(2));
        void Aller(int sens) { int n = Mathf.Clamp(depuis + sens * 3, 0, Total - Colonnes); if (n == depuis) return; depuis = n; Redessiner(); }
        p.Toucher(c, () => { if (depuis >= Total - Colonnes) { depuis = 0; Redessiner(); } else Aller(1); }, 26, Aller);
    }

    /// <summary>Jamais un nom de jour, un mois ou un numéro (docs/METEO.md).</summary>
    public static readonly string[] NomsDesJours = { "Aujourd'hui", "Demain", "Après-demain", "Dans 3 jours", "Dans 4 jours" };

    private void Jours(PageTelephone p, int jour)
    {
        var j = new Journee[5];
        float bas = 99f, haut = -99f;
        for (int i = 0; i < 5; i++) { j[i] = Climat.Prevision(jour, i); bas = Mathf.Min(bas, j[i].minimum); haut = Mathf.Max(haut, j[i].maximum); }
        const float Rang = 62f;
        var c = p.Carte(Rang * 5f + 20f, Vitre);
        c.name = "Jours";
        const float X0 = 262f, X1 = 408f;
        for (int i = 0; i < 5; i++)
        {
            float y = 10f + i * Rang;
            string nom = NomsDesJours[i];
            PageTelephone.Ecrire(c, nom, 24f, y, 150f, Rang, nom.Length > 11 ? 22 : 26, Color.white, 2, TextAnchor.MiddleLeft, fixe: true);
            Icone(c, 162f, y + 9f, 44f, j[i].ciel, false);
            PageTelephone.Ecrire(c, Degres(j[i].minimum), X0 - 58f, y, 48f, Rang, 25, Doux, 1, TextAnchor.MiddleRight, fixe: true);
            PageTelephone.Ecrire(c, Degres(j[i].maximum), X1 + 8f, y, 50f, Rang, 26, Color.white, 2, TextAnchor.MiddleRight, fixe: true);
            PageTelephone.Forme(c, X0, y + Rang * 0.5f - 4f, X1 - X0, 8f, new Color(1f, 1f, 1f, 0.16f), ThemeTelephone.Arrondi(4));
            float a = Mathf.InverseLerp(bas, haut, j[i].minimum), b = Mathf.InverseLerp(bas, haut, j[i].maximum);
            PageTelephone.Forme(c, X0 + a * (X1 - X0), y + Rang * 0.5f - 4f, Mathf.Max(10f, (b - a) * (X1 - X0)), 8f, Color.Lerp(ThemeTelephone.Hexa(0x7FC4E8), ThemeTelephone.Hexa(0xFFB054), Mathf.InverseLerp(14f, 32f, j[i].maximum)), ThemeTelephone.Arrondi(4));
        }
    }

    // ------------------------------------------------------------------
    // Le fond : le temps qu'il fait, avec un mouvement léger
    // ------------------------------------------------------------------

    private static RectTransform F(Transform parent, float x, float y, float l, float h, Color c, Sprite s = null) => PageTelephone.Forme(parent, x, y, l, h, c, s, "Ciel").rectTransform;

    private static System.Action<float> Fond(PageTelephone p, Ciel ciel, bool nuit)
    {
        (int haut, int bas) = (ciel, nuit) switch
        {
            (Ciel.VentDeSable, _) => (0xA9793F, 0xD8B071), (Ciel.Canicule, false) => (0xC75A2B, 0xF0A24B), (Ciel.Orage or Ciel.Deluge, _) => (0x1C2430, 0x3C4A5C), (Ciel.Brume, false) => (0x8C9AA6, 0xC3CCD2),
            (_, true) => (0x0B1530, 0x24375E), (Ciel.GrandSoleil, _) => (0x2272B8, 0x6FB9E6), (Ciel.Nuageux or Ciel.VentFort, _) => (0x3A7DB5, 0x86BBDD), _ => (0x4A5C6E, 0x7F92A3),
        };
        var z = PageTelephone.Zone(p.Racine, 0f, 0f, L, H, "Fond du ciel");
        z.SetAsFirstSibling();
        F(z, 0f, 0f, L, H, ThemeTelephone.Hexa(haut));
        F(z, 0f, 0f, L, H, ThemeTelephone.Hexa(bas), ThemeTelephone.Degrade);
        var mobiles = new List<(RectTransform r, Vector2 v, float x0, float x1)>();
        var r = new System.Random(7);
        float A(float a, float b) => Mathf.Lerp(a, b, (float)r.NextDouble());
        RectTransform halo = null;

        if (nuit && ciel is Ciel.GrandSoleil or Ciel.Nuageux or Ciel.Canicule)
            for (int i = 0; i < 26; i++) { float s = A(2f, 5f); F(z, A(0f, L), A(20f, 520f), s, s, new Color(1f, 1f, 1f, A(0.25f, 0.8f)), ThemeTelephone.Arrondi(2)); }
        if (!nuit && ciel is Ciel.GrandSoleil or Ciel.Canicule or Ciel.Nuageux or Ciel.VentFort)
        {
            halo = PageTelephone.Zone(z, 452f, 132f, 0f, 0f, "Soleil");
            for (int i = 14; i >= 1; i--) { float d = 110f + i * 28f; F(halo, -d * 0.5f, d * -0.5f, d, d, new Color(1f, 0.93f, 0.72f, 0.028f + 0.05f / i), InterfaceJeu.Rond); }
            F(halo, -58f, -58f, 116f, 116f, ThemeTelephone.Hexa(0xFFE9B0), InterfaceJeu.Rond);
        }
        int nuages = ciel switch { Ciel.Nuageux or Ciel.VentFort => 3, Ciel.Couvert => 6, Ciel.PluieFine or Ciel.Brume or Ciel.Neige => 5, Ciel.Pluie or Ciel.Orage or Ciel.Deluge => 7, _ => 0 };
        for (int i = 0; i < nuages; i++)
        {
            float e = A(0.8f, 1.5f);
            var n = PageTelephone.Zone(z, A(-160f, L), A(30f, 330f), 300f * e, 110f * e, "Nuage");
            // Opaques : les bosses d'un même nuage ne se voient pas l'une à travers l'autre
            var c = Color.Lerp(ThemeTelephone.Hexa(haut), ThemeTelephone.Hexa(bas), 0.3f);
            c = Color.Lerp(c, Color.white, (ciel is Ciel.Orage or Ciel.Deluge || nuit ? 0.09f : ciel is Ciel.Nuageux or Ciel.VentFort ? 0.42f : 0.18f) + A(-0.03f, 0.03f));
            F(n, 0f, 46f * e, 300f * e, 64f * e, c, ThemeTelephone.Arrondi(32));
            F(n, 50f * e, 0f, 110f * e, 110f * e, c, InterfaceJeu.Rond);
            F(n, 130f * e, 14f * e, 96f * e, 96f * e, c, InterfaceJeu.Rond);
            mobiles.Add((n, new Vector2(A(5f, 12f) * (ciel == Ciel.VentFort ? 5f : 1f), 0f), -320f * e, L + 20f));
        }
        int gouttes = ciel switch { Ciel.PluieFine => 26, Ciel.Pluie => 44, Ciel.Orage => 56, Ciel.Deluge => 80, _ => 0 };
        for (int i = 0; i < gouttes; i++)
        {
            float v = A(620f, 900f);
            var g = F(z, A(-60f, L), A(-60f, H), 2.5f, A(24f, 46f), new Color(0.82f, 0.91f, 1f, A(0.14f, 0.34f)), ThemeTelephone.Arrondi(1));
            g.localRotation = Quaternion.Euler(0f, 0f, -8f);
            mobiles.Add((g, new Vector2(-v * 0.14f, v), 0f, 0f));
        }
        if (ciel == Ciel.VentDeSable) for (int i = 0; i < 40; i++) mobiles.Add((F(z, A(-200f, L), A(0f, H), A(60f, 220f), A(1.5f, 4f), new Color(1f, 0.9f, 0.7f, A(0.08f, 0.26f)), ThemeTelephone.Arrondi(1)), new Vector2(A(260f, 620f), A(-8f, 8f)), -240f, L + 10f));
        var eclair = ciel == Ciel.Orage ? F(z, 0f, 0f, L, H, Color.clear).GetComponent<UnityEngine.UI.Image>() : null;

        float temps = 0f;
        return dt =>
        {
            temps += dt;
            if (halo != null) halo.localScale = Vector3.one * (1f + 0.035f * Mathf.Sin(temps * 0.8f));
            // Un éclair de temps en temps, deux coups rapides
            if (eclair != null) { float t = temps % 6.5f; eclair.color = new Color(0.9f, 0.95f, 1f, t < 0.08f || t > 0.16f && t < 0.22f ? 0.42f : 0f); }
            foreach (var (o, v, x0, x1) in mobiles)
            {
                if (o == null) return;
                var q = o.anchoredPosition + new Vector2(v.x, -v.y) * dt;
                if (v.y > 100f) { if (-q.y > H) q = new Vector2(q.x + H * 0.14f, 50f); }
                else if (q.x > x1) q.x = x0;
                o.anchoredPosition = q;
            }
        };
    }
}
