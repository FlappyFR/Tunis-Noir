using System.Collections.Generic;
using UnityEngine;

/// <summary>Couleurs, polices et formes de l'écran. Style inventé : la chaux et le bleu des portes, sans aucune marque.</summary>
public static class ThemeTelephone
{
    public static readonly (string nom, Color couleur)[] Accents =
    {
        ("Bleu Sidi Bou", Hexa(0x2F86D6)), ("Harissa", Hexa(0xD5432E)), ("Safran", Hexa(0xDE951C)), ("Olivier", Hexa(0x76963B)), ("Lagune", Hexa(0x1C9C97)), ("Bougainvillier", Hexa(0xBF4190)),
    };
    public static readonly (string nom, Color couleur)[] Coques =
    {
        ("Nuit", Hexa(0x20252E)), ("Chaux", Hexa(0xE4DED1)), ("Bleu porte", Hexa(0x1F63A8)), ("Terre cuite", Hexa(0xA54A2C)), ("Olive", Hexa(0x5B6B33)), ("Laurier", Hexa(0xB0486F)),
    };

    public static bool Sombre { get; private set; } = true;
    public static Color Fond { get; private set; }
    public static Color Carte { get; private set; }
    public static Color CarteAppuyee { get; private set; }
    public static Color Texte { get; private set; }
    public static Color TexteDoux { get; private set; }
    public static Color Trait { get; private set; }
    public static Color Accent { get; private set; }
    public static readonly Color Danger = Hexa(0xD5432E), Succes = Hexa(0x4E9A51), SurAccent = Color.white;
    /// <summary>Taille du texte : 1, 1,15 ou 1,3.</summary>
    public static float Taille { get; private set; } = 1f;

    public static Color Hexa(int c) => new Color(((c >> 16) & 255) / 255f, ((c >> 8) & 255) / 255f, (c & 255) / 255f);

    /// <summary>Relit les réglages du joueur. Renvoie vrai si quelque chose a changé.</summary>
    public static bool Appliquer(ReglagesDuJoueur r)
    {
        bool sombre = r.apparence == 1 || r.apparence == 2 && (HeureJeu.Heure < 7f || HeureJeu.Heure >= 19f);
        Color accent = Accents[Mathf.Clamp(r.accent, 0, Accents.Length - 1)].couleur;
        float taille = r.tailleDuTexte switch { 1 => 1.15f, 2 => 1.3f, _ => 1f };
        bool change = Fond.a == 0f || sombre != Sombre || accent != Accent || taille != Taille;
        (Sombre, Accent, Taille) = (sombre, accent, taille);
        (Fond, Carte, CarteAppuyee, Texte, TexteDoux, Trait) = sombre
            ? (Hexa(0x11141A), Hexa(0x1C212A), Hexa(0x2A313D), Hexa(0xF3F0E9), Hexa(0x9AA3B1), Hexa(0x2B323E))
            : (Hexa(0xEFEBE2), Hexa(0xFFFFFF), Hexa(0xDFD9CC), Hexa(0x1A1D24), Hexa(0x666B75), Hexa(0xD9D3C6));
        return change;
    }

    // ------------------------------------------------------------------
    // Formes simples, dessinées une fois
    // ------------------------------------------------------------------

    private static readonly Dictionary<int, Sprite> arrondis = new Dictionary<int, Sprite>(), cadres = new Dictionary<int, Sprite>();
    private static Sprite porte, degrade, coin;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Vider() { arrondis.Clear(); cadres.Clear(); porte = degrade = coin = null; Fond = default; }

    private static Sprite Dessiner(string nom, int l, int h, System.Func<float, float, float> alpha, Vector4 bord)
    {
        var t = new Texture2D(l, h, TextureFormat.RGBA32, false) { name = nom, hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
        var p = new Color32[l * h];
        for (int y = 0; y < h; y++) for (int x = 0; x < l; x++) p[y * l + x] = new Color32(255, 255, 255, (byte)(255f * Mathf.Clamp01(alpha(x + 0.5f, y + 0.5f))));
        t.SetPixels32(p);
        t.Apply(false, true);
        var s = Sprite.Create(t, new Rect(0, 0, l, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, bord);
        s.hideFlags = HideFlags.HideAndDontSave;
        return s;
    }

    // Distance au bord d'un rectangle dont les coins du haut et du bas ont des rayons différents
    private static float Bord(float x, float y, float l, float h, float rHaut, float rBas)
    {
        float r = y > h * 0.5f ? rHaut : rBas;
        float dx = Mathf.Abs(x - l * 0.5f) - (l * 0.5f - r), dy = Mathf.Abs(y - h * 0.5f) - (h * 0.5f - r);
        return new Vector2(Mathf.Max(dx, 0f), Mathf.Max(dy, 0f)).magnitude + Mathf.Min(0f, Mathf.Max(dx, dy)) - r;
    }

    /// <summary>Rectangle aux coins ronds, étirable.</summary>
    public static Sprite Arrondi(int rayon)
    {
        if (arrondis.TryGetValue(rayon, out var s) && s != null) return s;
        int n = rayon * 2 + 4;
        return arrondis[rayon] = Dessiner("Arrondi", n, n, (x, y) => 0.5f - Bord(x, y, n, n, rayon, rayon), Vector4.one * (rayon + 1));
    }

    /// <summary>Le contour seulement, de 4 pixels.</summary>
    public static Sprite Cadre(int rayon)
    {
        if (cadres.TryGetValue(rayon, out var s) && s != null) return s;
        int n = rayon * 2 + 4;
        return cadres[rayon] = Dessiner("Cadre", n, n, (x, y) => { float d = Bord(x, y, n, n, rayon, rayon); return Mathf.Min(0.5f - d, d + 4.5f); }, Vector4.one * (rayon + 1));
    }

    /// <summary>La forme des icônes : une petite porte de la médina, ronde en haut.</summary>
    public static Sprite Porte => porte != null ? porte : porte = Dessiner("Porte", 192, 192, (x, y) => 0.5f - Bord(x, y, 192f, 192f, 84f, 30f), Vector4.zero);
    /// <summary>Du plein (en bas) au transparent (en haut).</summary>
    public static Sprite Degrade => degrade != null ? degrade : degrade = Dessiner("Dégradé", 4, 128, (_, y) => Mathf.Pow(1f - y / 128f, 1.6f), Vector4.zero);
    /// <summary>L'angle noir de l'écran (en bas à gauche).</summary>
    public static Sprite Coin => coin != null ? coin : coin = Dessiner("Coin", 76, 76, (x, y) => 0.5f - (75f - new Vector2(76f - x, 76f - y).magnitude), Vector4.zero);
}
