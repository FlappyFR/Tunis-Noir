using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Le Canvas (uGUI) commun à toute l'interface du jeu, créé tout seul. Les tailles sont données pour un écran
/// de 1920 × 1080 et suivent la hauteur de l'écran : la même chose en 16:9, en 16:10 et sur un écran ultra-large.
/// </summary>
public static class InterfaceJeu
{
    private static Canvas canvas;
    private static Font police;
    private static Sprite rond;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        canvas = null;
        police = null;
        rond = null;
    }

    /// <summary>Racine de l'interface, étendue à tout l'écran.</summary>
    public static RectTransform Racine
    {
        get
        {
            if (canvas == null) Creer();
            return (RectTransform)canvas.transform;
        }
    }

    public static Canvas Canvas { get { if (canvas == null) Creer(); return canvas; } }

    public static Font Police => police != null ? police : police = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

    private static void Creer()
    {
        var objet = new GameObject("Interface du jeu") { layer = 5 };
        canvas = objet.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;
        var echelle = objet.AddComponent<CanvasScaler>();
        echelle.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        echelle.referenceResolution = new Vector2(1920f, 1080f);
        echelle.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        echelle.matchWidthOrHeight = 1f; // la hauteur commande
    }

    /// <summary>Un cadre vide, placé d'après un coin (ancre) de son parent.</summary>
    public static RectTransform Cadre(string nom, Transform parent, Vector2 ancre, Vector2 position, Vector2 taille)
    {
        var rect = new GameObject(nom) { layer = 5 }.AddComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = ancre;
        rect.anchoredPosition = position;
        rect.sizeDelta = taille;
        return rect;
    }

    /// <summary>Étend un cadre à tout son parent.</summary>
    public static RectTransform Etendre(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        return rect;
    }

    public static Image Rectangle(string nom, Transform parent, Vector2 ancre, Vector2 position, Vector2 taille, Color couleur)
    {
        var image = Cadre(nom, parent, ancre, position, taille).gameObject.AddComponent<Image>();
        image.color = couleur;
        image.raycastTarget = false;
        return image;
    }

    public static Text Texte(string nom, Transform parent, Vector2 ancre, Vector2 position, Vector2 taille, int corps, TextAnchor alignement, Color couleur)
    {
        var texte = Cadre(nom, parent, ancre, position, taille).gameObject.AddComponent<Text>();
        texte.font = Police;
        texte.fontSize = corps;
        texte.alignment = alignement;
        texte.color = couleur;
        texte.raycastTarget = false;
        texte.horizontalOverflow = HorizontalWrapMode.Overflow;
        texte.verticalOverflow = VerticalWrapMode.Overflow;
        return texte;
    }

    /// <summary>Un disque blanc aux bords lisses (point du réticule).</summary>
    public static Sprite Rond
    {
        get
        {
            if (rond != null) return rond;
            const int n = 32;
            var texture = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "Rond", hideFlags = HideFlags.HideAndDontSave };
            var pixels = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n * 0.5f, n * 0.5f));
                    pixels[y * n + x] = new Color32(255, 255, 255, (byte)(255f * Mathf.Clamp01(n * 0.5f - d)));
                }
            texture.SetPixels32(pixels);
            texture.Apply();
            rond = Sprite.Create(texture, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
            rond.hideFlags = HideFlags.HideAndDontSave;
            return rond;
        }
    }
}
