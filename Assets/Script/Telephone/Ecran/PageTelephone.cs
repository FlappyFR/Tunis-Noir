using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Quelque chose qu'on peut toucher : un bouton, une ligne, une image.</summary>
public sealed class ElementTelephone
{
    public RectTransform zone;
    public int rayon = 26;
    /// <summary>Toucher, ou Entrée / A.</summary>
    public Action valider;
    /// <summary>Flèche gauche (-1) ou droite (+1) pendant qu'il est choisi.</summary>
    public Action<int> regler;
    /// <summary>S'il faut garder le doigt appuyé : durée en secondes. valider est appelé à la fin.</summary>
    public float maintien;
    internal RectTransform jauge;
}

/// <summary>
/// Une page de 540 pixels de large, remplie de haut en bas. Les applications décrivent ce qu'elles montrent (Titre, Ligne, Bouton...) :
/// les couleurs, la taille du texte, le défilement et la navigation sont faits ici.
/// </summary>
public sealed class PageTelephone
{
    public const float L = 540f, H = 1170f, Marge = 24f, HautDePage = 58f;

    public readonly EcranTelephone Ecran;
    public RectTransform Racine { get; private set; }
    public RectTransform Contenu { get; private set; }
    public readonly List<ElementTelephone> Elements = new List<ElementTelephone>();
    /// <summary>Où se pose la prochaine chose, depuis le haut.</summary>
    public float Y { get; set; }
    public float LargeurUtile => L - 2f * Marge;
    /// <summary>Le fond d'écran du joueur reste visible derrière (accueil, verrouillage).</summary>
    public bool Transparente { get; set; }
    /// <summary>Appelé à chaque image de l'écran, tant que la page est montrée.</summary>
    public Action<float> ChaqueImage { get; set; }
    /// <summary>Le défilement part du bas (une conversation).</summary>
    public bool ParLeBas { get; set; }
    /// <summary>Plein écran : l'heure et le réseau disparaissent.</summary>
    public bool SansStatut { get; set; }
    /// <summary>La page est un viseur : la souris reste à la caméra, et le clic gauche fait ceci.</summary>
    public Action Declencheur { get; set; }
    /// <summary>La molette fait ceci au lieu de défiler.</summary>
    public Action<float> Molette { get; set; }
    /// <summary>Place gardée en bas pour des éléments fixes.</summary>
    public float Pied { get; set; }

    internal int choix = -1;
    /// <summary>Numéro de l'élément entouré, ou -1.</summary>
    public int choixVisible { get => choix; set => choix = value; }
    internal float defile, defileVoulu;
    internal bool perimee;
    private readonly Action<PageTelephone> dessin;

    public PageTelephone(EcranTelephone ecran, Action<PageTelephone> dessin) => (Ecran, this.dessin) = (ecran, dessin);

    internal void Construire()
    {
        if (Racine != null && !perimee) return;
        // Une conversation qui montrait son dernier message le montre encore quand un autre arrive
        bool auBout = Racine == null || defileVoulu >= DefileMaximum - 4f;
        if (Racine != null) Detruire();
        perimee = false;
        Racine = Zone(Ecran.Corps, 0f, 0f, L, H, "Page");
        Racine.gameObject.AddComponent<CanvasGroup>();
        Contenu = Zone(Racine, 0f, 0f, L, H, "Contenu");
        (Y, Transparente, ChaqueImage, ParLeBas, Pied, SansStatut) = (HautDePage, false, null, false, 0f, false);
        (Declencheur, Molette) = (null, null);
        Elements.Clear();
        dessin(this);
        if (!Transparente)
        {
            var fond = Forme(Racine, 0f, 0f, L, H, ThemeTelephone.Fond, null, "Fond");
            fond.transform.SetAsFirstSibling();
        }
        defileVoulu = ParLeBas && auBout ? DefileMaximum : Mathf.Clamp(defileVoulu, 0f, DefileMaximum);
        defile = defileVoulu;
        choix = Mathf.Min(choix, Elements.Count - 1);
        PlacerLeContenu();
    }

    internal float DefileMaximum => Mathf.Max(0f, Y + 40f + Pied - H);
    internal void PlacerLeContenu() { if (Contenu != null) Contenu.anchoredPosition = new Vector2(0f, defile); }

    /// <summary>Redessine tout, au même endroit.</summary>
    public void Redessiner()
    {
        bool visible = Racine != null && Racine.gameObject.activeSelf;
        perimee = true;
        if (visible) { Construire(); Ecran.PageRedessinee(this); }
    }
    internal void Perimer() => perimee = true;

    internal void Detruire()
    {
        if (Racine != null) { Racine.gameObject.SetActive(false); UnityEngine.Object.Destroy(Racine.gameObject); }
        Racine = Contenu = null;
        Elements.Clear();
        ChaqueImage = null;
    }

    // ------------------------------------------------------------------
    // Briques de base : tout est mesuré depuis le coin en haut à gauche
    // ------------------------------------------------------------------

    public static RectTransform Zone(Transform parent, float x, float y, float l, float h, string nom = "Zone")
    {
        var r = new GameObject(nom) { layer = 5 }.AddComponent<RectTransform>();
        r.SetParent(parent, false);
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(0f, 1f);
        r.anchoredPosition = new Vector2(x, -y);
        r.sizeDelta = new Vector2(l, h);
        return r;
    }

    public static Image Forme(Transform parent, float x, float y, float l, float h, Color couleur, Sprite forme = null, string nom = "Forme")
    {
        var i = Zone(parent, x, y, l, h, nom).gameObject.AddComponent<Image>();
        (i.sprite, i.color, i.raycastTarget) = (forme, couleur, false);
        i.type = forme != null && forme.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
        return i;
    }

    public static RawImage Photo(Transform parent, float x, float y, float l, float h, Texture image, string nom = "Image")
    {
        var i = Zone(parent, x, y, l, h, nom).gameObject.AddComponent<RawImage>();
        (i.texture, i.raycastTarget) = (image, false);
        // Remplit la zone sans déformer l'image
        if (image != null)
        {
            float a = l / h, b = (float)image.width / image.height;
            i.uvRect = b > a ? new Rect((1f - a / b) * 0.5f, 0f, a / b, 1f) : new Rect(0f, (1f - b / a) * 0.5f, 1f, b / a);
        }
        return i;
    }

    /// <summary>graisse : 0 léger, 1 normal, 2 moyen, 3 épais.</summary>
    public static Text Ecrire(Transform parent, string texte, float x, float y, float l, float h, int taille, Color couleur, int graisse = 1, TextAnchor place = TextAnchor.UpperLeft, bool retour = false, bool fixe = false)
    {
        var t = Zone(parent, x, y, l, h, "Texte").gameObject.AddComponent<Text>();
        var R = ReglagesTelephone.ParDefaut;
        t.font = R.Police(graisse);
        t.fontSize = fixe ? taille : Mathf.RoundToInt(taille * ThemeTelephone.Taille);
        (t.color, t.alignment, t.raycastTarget, t.text, t.lineSpacing) = (couleur, place, false, texte, 0.98f);
        t.horizontalOverflow = retour ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        if (!retour) Raccourcir(t, l);
        return t;
    }

    public static Text Icone(Transform parent, string code, float x, float y, float cote, int taille, Color couleur)
    {
        var t = Zone(parent, x, y, cote, cote, "Icône").gameObject.AddComponent<Text>();
        t.font = ReglagesTelephone.ParDefaut.icones;
        (t.fontSize, t.color, t.alignment, t.raycastTarget) = (taille, couleur, TextAnchor.MiddleCenter, false);
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.text = Caractere(code);
        return t;
    }

    public static string Caractere(string hexa) => int.TryParse(hexa, System.Globalization.NumberStyles.HexNumber, null, out int c) ? ((char)c).ToString() : "";

    /// <summary>Change un texte déjà dessiné, raccourci s'il dépasse.</summary>
    public static void Remplir(Text t, string texte, float largeur) { t.text = (texte ?? "").Replace('\n', ' '); Raccourcir(t, largeur); }

    // Un texte trop long se termine par « … »
    private static void Raccourcir(Text t, float largeur)
    {
        if (string.IsNullOrEmpty(t.text) || t.preferredWidth <= largeur) return;
        string s = t.text;
        int a = 0, b = s.Length;
        while (a < b) { int m = (a + b + 1) / 2; t.text = s.Substring(0, m).TrimEnd() + "…"; if (t.preferredWidth <= largeur) a = m; else b = m - 1; }
        t.text = s.Substring(0, a).TrimEnd() + "…";
    }

    /// <summary>Hauteur d'un texte sur plusieurs lignes.</summary>
    public static float Hauteur(Text t, float largeur)
    {
        var s = t.GetGenerationSettings(new Vector2(largeur, 0f));
        return t.cachedTextGeneratorForLayout.GetPreferredHeight(t.text, s) / t.pixelsPerUnit;
    }

    public static float LargeurDe(Text t) => t.preferredWidth;

    /// <summary>Déclare une zone qu'on peut toucher.</summary>
    public ElementTelephone Toucher(RectTransform zone, Action valider, int rayon = 26, Action<int> regler = null)
    {
        var e = new ElementTelephone { zone = zone, valider = valider, rayon = rayon, regler = regler };
        Elements.Add(e);
        return e;
    }

    // ------------------------------------------------------------------
    // Ce qu'utilisent les applications
    // ------------------------------------------------------------------

    private static float T(float v) => v * ThemeTelephone.Taille;

    public void Espace(float h) => Y += h;

    public Text Titre(string texte, string dessous = null)
    {
        var t = Ecrire(Contenu, texte, Marge, Y + 14f, LargeurUtile, T(56f), 46, ThemeTelephone.Texte, 3);
        Y += 14f + T(56f);
        if (!string.IsNullOrEmpty(dessous)) { Ecrire(Contenu, dessous, Marge, Y, LargeurUtile, T(32f), 25, ThemeTelephone.TexteDoux); Y += T(34f); }
        Y += 18f;
        return t;
    }

    public void Section(string texte)
    {
        Y += 14f;
        Ecrire(Contenu, texte, Marge + 6f, Y, LargeurUtile, T(30f), 23, ThemeTelephone.TexteDoux, 2);
        Y += T(30f) + 8f;
    }

    public Text Paragraphe(string texte, int taille = 26, Color? couleur = null, int graisse = 1, TextAnchor place = TextAnchor.UpperLeft)
    {
        var t = Ecrire(Contenu, texte, Marge + 4f, Y, LargeurUtile - 8f, 10f, taille, couleur ?? ThemeTelephone.Texte, graisse, place, true);
        float h = Hauteur(t, LargeurUtile - 8f);
        t.rectTransform.sizeDelta = new Vector2(LargeurUtile - 8f, h);
        Y += h + 14f;
        return t;
    }

    /// <summary>Une carte arrondie sur toute la largeur. Renvoie son contenu.</summary>
    public RectTransform Carte(float hauteur, Color? couleur = null, Action valider = null, float ecart = 12f)
    {
        var c = Forme(Contenu, Marge, Y, LargeurUtile, hauteur, couleur ?? ThemeTelephone.Carte, ThemeTelephone.Arrondi(26), "Carte");
        Y += hauteur + ecart;
        if (valider != null) Toucher(c.rectTransform, valider);
        return c.rectTransform;
    }

    /// <summary>Une ligne de liste : icône ou image à gauche, titre, détail dessous, valeur à droite.</summary>
    public RectTransform Ligne(string titre, string detail = null, string valeur = null, Action valider = null, string icone = null, Color? couleur = null, Texture image = null, bool fleche = false, Action<int> regler = null, bool gras = false)
    {
        bool deux = !string.IsNullOrEmpty(detail);
        float h = deux ? T(66f) + 26f : T(34f) + 40f;
        var c = Forme(Contenu, Marge, Y, LargeurUtile, h, ThemeTelephone.Carte, ThemeTelephone.Arrondi(26), "Ligne").rectTransform;
        Y += h + 10f;
        float x = 22f, droite = LargeurUtile - 22f;
        if (image != null)
        {
            var rond = Forme(c, 16f, (h - 60f) * 0.5f, 60f, 60f, Color.white, ThemeTelephone.Arrondi(30), "Rond");
            rond.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            Photo(rond.transform, 0f, 0f, 60f, 60f, image);
            x = 94f;
        }
        else if (icone != null)
        {
            Forme(c, 16f, (h - 54f) * 0.5f, 54f, 54f, couleur ?? ThemeTelephone.Accent, ThemeTelephone.Porte, "Fond de l'icône");
            Icone(c, icone, 16f, (h - 54f) * 0.5f + 1f, 54f, 31, Color.white);
            x = 88f;
        }
        if (fleche) { Icone(c, "e5cc", droite - 26f, (h - 36f) * 0.5f, 36f, 32, ThemeTelephone.TexteDoux); droite -= 34f; }
        if (!string.IsNullOrEmpty(valeur))
        {
            var v = Ecrire(c, valeur, x, 0f, droite - x, h, 25, ThemeTelephone.TexteDoux, 1, TextAnchor.MiddleRight);
            droite -= Mathf.Min(LargeurDe(v), (droite - x) * 0.6f) + 14f;
        }
        Ecrire(c, titre, x, deux ? 13f : 0f, droite - x, deux ? T(34f) : h, 28, ThemeTelephone.Texte, gras ? 3 : 2, deux ? TextAnchor.UpperLeft : TextAnchor.MiddleLeft);
        if (deux) Ecrire(c, detail, x, 13f + T(35f), LargeurUtile - 22f - x, T(30f), 23, gras ? ThemeTelephone.Texte : ThemeTelephone.TexteDoux);
        if (valider != null || regler != null) Toucher(c, valider, 26, regler);
        return c;
    }

    public ElementTelephone Bouton(string texte, Action valider, bool principal = true, Color? couleur = null, string icone = null, float maintien = 0f)
    {
        float h = T(34f) + 44f;
        var fond = couleur ?? (principal ? ThemeTelephone.Accent : ThemeTelephone.Carte);
        var c = Forme(Contenu, Marge, Y, LargeurUtile, h, fond, ThemeTelephone.Arrondi(34), "Bouton").rectTransform;
        Y += h + 12f;
        return RemplirBouton(c, texte, valider, principal || couleur.HasValue ? ThemeTelephone.SurAccent : ThemeTelephone.Texte, icone, maintien);
    }

    private ElementTelephone RemplirBouton(RectTransform c, string texte, Action valider, Color encre, string icone, float maintien)
    {
        float l = c.sizeDelta.x, h = c.sizeDelta.y;
        RectTransform jauge = null;
        if (maintien > 0f)
        {
            c.gameObject.AddComponent<Mask>();
            jauge = Forme(c, 0f, 0f, 0f, h, new Color(1f, 1f, 1f, 0.28f), null, "Jauge").rectTransform;
        }
        var t = Ecrire(c, texte, icone != null ? 26f : 10f, 0f, l - (icone != null ? 36f : 20f), h, 28, encre, 2, TextAnchor.MiddleCenter);
        if (icone != null) Icone(c, icone, (l - LargeurDe(t)) * 0.5f - 32f, (h - 40f) * 0.5f, 40f, 32, encre);
        var e = Toucher(c, valider, 34);
        (e.maintien, e.jauge) = (maintien, jauge);
        return e;
    }

    /// <summary>Des boutons côte à côte.</summary>
    public void Rangee(params (string texte, Action valider, bool choisi)[] boutons)
    {
        float h = T(32f) + 34f, l = (LargeurUtile - 10f * (boutons.Length - 1)) / boutons.Length;
        for (int i = 0; i < boutons.Length; i++)
        {
            var c = Forme(Contenu, Marge + i * (l + 10f), Y, l, h, boutons[i].choisi ? ThemeTelephone.Accent : ThemeTelephone.Carte, ThemeTelephone.Arrondi(30), "Bouton").rectTransform;
            RemplirBouton(c, boutons[i].texte, boutons[i].valider, boutons[i].choisi ? ThemeTelephone.SurAccent : ThemeTelephone.Texte, null, 0f);
        }
        Y += h + 12f;
    }

    public void Interrupteur(string titre, bool valeur, Action<bool> changer, string detail = null)
    {
        var c = Ligne(titre, detail, null, () => changer(!valeur), regler: sens => { if (sens > 0 != valeur) changer(!valeur); });
        float h = c.sizeDelta.y;
        Forme(c, LargeurUtile - 90f, (h - 38f) * 0.5f, 68f, 38f, valeur ? ThemeTelephone.Accent : ThemeTelephone.Trait, ThemeTelephone.Arrondi(18));
        Forme(c, LargeurUtile - (valeur ? 56f : 86f), (h - 30f) * 0.5f, 30f, 30f, Color.white, ThemeTelephone.Arrondi(14));
    }

    /// <summary>Un réglage à plusieurs valeurs : toucher passe à la suivante, les flèches vont dans les deux sens.</summary>
    public void Choix(string titre, string[] noms, int actuel, Action<int> changer)
    {
        actuel = Mathf.Clamp(actuel, 0, noms.Length - 1);
        void Aller(int sens) => changer((actuel + sens + noms.Length) % noms.Length);
        Ligne(titre, null, noms[actuel], () => Aller(1), regler: Aller, fleche: true);
    }

    /// <summary>Une jauge à crans.</summary>
    public void Curseur(string titre, int valeur, int minimum, int maximum, int pas, Action<int> changer, string unite = "")
    {
        void Aller(int sens) { int v = Mathf.Clamp(valeur + sens * pas, minimum, maximum); if (v != valeur) changer(v); }
        float h = T(34f) + 74f;
        var c = Forme(Contenu, Marge, Y, LargeurUtile, h, ThemeTelephone.Carte, ThemeTelephone.Arrondi(26), "Curseur").rectTransform;
        Y += h + 10f;
        Ecrire(c, titre, 22f, 14f, LargeurUtile - 160f, T(34f), 28, ThemeTelephone.Texte, 2);
        Ecrire(c, valeur + unite, 22f, 14f, LargeurUtile - 44f, T(34f), 25, ThemeTelephone.TexteDoux, 1, TextAnchor.UpperRight);
        float l = LargeurUtile - 56f, y = h - 34f, part = Mathf.InverseLerp(minimum, maximum, valeur);
        Forme(c, 28f, y, l, 10f, ThemeTelephone.Trait, ThemeTelephone.Arrondi(5));
        if (part > 0.02f) Forme(c, 28f, y, l * part, 10f, ThemeTelephone.Accent, ThemeTelephone.Arrondi(5));
        Forme(c, 28f + l * part - 14f, y - 9f, 28f, 28f, ThemeTelephone.Sombre ? Color.white : ThemeTelephone.Accent, ThemeTelephone.Arrondi(13));
        var e = Toucher(c, null, 26, Aller);
        // Au doigt : la valeur suit l'endroit touché
        e.valider = () => { float u = (Ecran.EndroitDans(c).x - 28f) / l; if (u < -0.05f || u > 1.05f) return; int v = Mathf.RoundToInt(Mathf.Lerp(minimum, maximum, u) / pas) * pas; if (v != valeur) changer(Mathf.Clamp(v, minimum, maximum)); };
    }

    /// <summary>Une grille d'images.</summary>
    public void Vignettes(int nombre, int parLigne, float proportion, Func<int, Texture> image, Action<int> valider, Func<int, bool> choisie = null, float ecart = 8f, int rayon = 16)
    {
        float l = (LargeurUtile - ecart * (parLigne - 1)) / parLigne, h = l * proportion;
        for (int i = 0; i < nombre; i++)
        {
            int k = i;
            var c = Forme(Contenu, Marge + i % parLigne * (l + ecart), Y + i / parLigne * (h + ecart), l, h, ThemeTelephone.Carte, ThemeTelephone.Arrondi(rayon), "Vignette");
            c.gameObject.AddComponent<Mask>();
            var t = image(i);
            if (t != null) Photo(c.transform, 0f, 0f, l, h, t);
            if (choisie != null && choisie(i))
            {
                Forme(c.transform, l - 46f, h - 46f, 36f, 36f, ThemeTelephone.Accent, ThemeTelephone.Arrondi(17));
                Icone(c.transform, "e5ca", l - 46f, h - 46f, 36f, 28, Color.white);
            }
            Toucher(c.rectTransform, () => valider(k), rayon);
        }
        Y += Mathf.CeilToInt(nombre / (float)parLigne) * (h + ecart) + 6f;
    }

    /// <summary>Des pastilles de couleur.</summary>
    public void Couleurs(string titre, (string nom, Color couleur)[] couleurs, int actuelle, Action<int> changer)
    {
        Section($"{titre} : {couleurs[Mathf.Clamp(actuelle, 0, couleurs.Length - 1)].nom}");
        float l = LargeurUtile / couleurs.Length;
        for (int i = 0; i < couleurs.Length; i++)
        {
            int k = i;
            var c = Forme(Contenu, Marge + i * l + (l - 62f) * 0.5f, Y, 62f, 62f, couleurs[i].couleur, ThemeTelephone.Porte, "Couleur");
            if (!ThemeTelephone.Sombre) Forme(c.transform, 0f, 0f, 62f, 62f, new Color(0f, 0f, 0f, 0.14f), ThemeTelephone.Porte).transform.SetAsFirstSibling();
            if (!ThemeTelephone.Sombre) Forme(c.transform, 2f, 2f, 58f, 58f, couleurs[i].couleur, ThemeTelephone.Porte);
            if (i == actuelle) Icone(c.transform, "e5ca", 0f, 0f, 62f, 36, couleurs[i].couleur.grayscale > 0.7f ? Color.black : Color.white);
            Toucher(c.rectTransform, () => changer(k), 26);
        }
        Y += 62f + 16f;
    }

    /// <summary>Rien à montrer : une icône et une phrase.</summary>
    public void Vide(string icone, string texte)
    {
        Y += 170f;
        Icone(Contenu, icone, (L - 120f) * 0.5f, Y, 120f, 96, ThemeTelephone.Trait);
        Y += 134f;
        Paragraphe(texte, 27, ThemeTelephone.TexteDoux, 1, TextAnchor.UpperCenter);
    }
}
