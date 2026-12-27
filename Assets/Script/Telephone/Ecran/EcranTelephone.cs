using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

/// <summary>
/// L'image du téléphone (docs/TELEPHONE.md, partie 2) : une seule, 540 × 1170, calculée 30 fois par seconde et seulement quand l'écran est allumé.
/// Elle est montrée sur l'objet dans la main et dans la version agrandie. S'occupe aussi du choix (souris ou flèches) et du défilement.
/// </summary>
[DefaultExecutionOrder(-23)] // après Telephone
[DisallowMultipleComponent]
public class EcranTelephone : MonoBehaviour
{
    private const float Cadence = 1f / 30f;

    public RenderTexture Image { get; private set; }
    /// <summary>Contient les pages.</summary>
    public RectTransform Corps { get; private set; }
    public PageTelephone Page { get; private set; }
    /// <summary>Images calculées depuis le début (essais).</summary>
    public int Images { get; private set; }
    /// <summary>Le joueur se sert de la souris. Sinon : flèches ou croix.</summary>
    public bool ALaSouris { get; private set; }
    /// <summary>Bas du bandeau du haut.</summary>
    public const float HautDuStatut = 50f;

    private Telephone telephone;
    private GameObject racine;
    private Camera oeil;
    private RawImage fond;
    private RectTransform cadre, pointeur;
    private Image imageCadre;
    private Text heure, reseau, batterie;
    private Image point;
    private CanvasGroup groupeStatut;
    private Image fondStatut;
    private Vector2 souris = new Vector2(330f, 620f);
    private float prochaine, appuyeDepuis = -1f, tenue, depuisTransition = 1f;
    private int sensTransition;
    private bool zoom;
    private ElementTelephone tenu;
    private PageTelephone sortante;
    private int minuteAffichee = -1, barresAffichees = -1;
    private bool pointAffiche;

    // ------------------------------------------------------------------
    // Construction
    // ------------------------------------------------------------------

    private void Awake()
    {
        telephone = GetComponent<Telephone>();
        Image = new RenderTexture((int)PageTelephone.L, (int)PageTelephone.H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
        { name = "Écran du téléphone", useMipMap = true, autoGenerateMips = true, filterMode = FilterMode.Trilinear, anisoLevel = 4, hideFlags = HideFlags.HideAndDontSave };
        Image.Create();

        racine = new GameObject("Écran du téléphone") { layer = 5 };
        racine.transform.position = new Vector3(0f, -3000f, 0f);
        oeil = new GameObject("Oeil") { layer = 5 }.AddComponent<Camera>();
        oeil.transform.SetParent(racine.transform, false);
        (oeil.orthographic, oeil.orthographicSize, oeil.nearClipPlane, oeil.farClipPlane, oeil.cullingMask, oeil.depth) = (true, 5f, 0.1f, 20f, 1 << 5, -50f);
        (oeil.clearFlags, oeil.backgroundColor, oeil.targetTexture, oeil.allowHDR, oeil.allowMSAA, oeil.useOcclusionCulling, oeil.enabled) = (CameraClearFlags.SolidColor, Color.black, Image, false, false, false, false);
        var donnees = oeil.GetUniversalAdditionalCameraData();
        (donnees.renderPostProcessing, donnees.renderShadows, donnees.requiresColorOption, donnees.requiresDepthOption, donnees.antialiasing) = (false, false, CameraOverrideOption.Off, CameraOverrideOption.Off, AntialiasingMode.None);
        // Le moteur de rendu sans effets, s'il est dans la liste : l'écran ne paie ni ombres de contact ni impacts de balles
        var liste = UniversalRenderPipeline.asset != null ? UniversalRenderPipeline.asset.rendererDataList : default;
        for (int i = 0; i < liste.Length; i++) if (liste[i] != null && liste[i].name == "Telephone_Renderer") donnees.SetRenderer(i);

        var toile = new GameObject("Toile") { layer = 5 }.AddComponent<Canvas>();
        toile.transform.SetParent(racine.transform, false);
        (toile.renderMode, toile.worldCamera, toile.planeDistance) = (RenderMode.ScreenSpaceCamera, oeil, 5f);
        toile.additionalShaderChannels = AdditionalCanvasShaderChannels.None;
        var t = (RectTransform)toile.transform;
        fond = PageTelephone.Photo(t, 0f, 0f, PageTelephone.L, PageTelephone.H, null, "Fond d'écran");
        Corps = PageTelephone.Zone(t, 0f, 0f, PageTelephone.L, PageTelephone.H, "Pages");
        Corps.gameObject.AddComponent<RectMask2D>();

        // Bandeau du haut
        var statut = PageTelephone.Zone(t, 0f, 0f, PageTelephone.L, HautDuStatut, "Statut");
        groupeStatut = statut.gameObject.AddComponent<CanvasGroup>();
        fondStatut = PageTelephone.Forme(statut, 0f, 0f, PageTelephone.L, HautDuStatut, Color.clear);
        heure = PageTelephone.Ecrire(statut, "10:00", 34f, 8f, 120f, 36f, 26, Color.white, 2, TextAnchor.MiddleLeft, fixe: true);
        point = PageTelephone.Forme(statut, 112f, 21f, 10f, 10f, Color.white, ThemeTelephone.Arrondi(4));
        reseau = PageTelephone.Icone(statut, "e202", PageTelephone.L - 100f, 8f, 36f, 26, Color.white);
        batterie = PageTelephone.Icone(statut, "e1a4", PageTelephone.L - 66f, 8f, 36f, 26, Color.white);

        // Doigt, quand on se sert de la souris
        var p = PageTelephone.Forme(t, 0f, 0f, 34f, 34f, new Color(1f, 1f, 1f, 0.22f), ThemeTelephone.Arrondi(16), "Doigt");
        pointeur = p.rectTransform;
        pointeur.pivot = new Vector2(0.5f, 0.5f);
        PageTelephone.Forme(pointeur, -2f, -2f, 38f, 38f, new Color(0f, 0f, 0f, 0.35f), ThemeTelephone.Cadre(18));
        PageTelephone.Forme(pointeur, 0f, 0f, 34f, 34f, new Color(1f, 1f, 1f, 0.95f), ThemeTelephone.Cadre(16));

        for (int i = 0; i < 4; i++)
        {
            var c = PageTelephone.Forme(t, i % 2 == 0 ? 0f : PageTelephone.L, i < 2 ? PageTelephone.H : 0f, 76f, 76f, Color.black, ThemeTelephone.Coin, "Angle").rectTransform;
            c.pivot = Vector2.zero;
            c.localScale = new Vector3(i % 2 == 0 ? 1f : -1f, i < 2 ? 1f : -1f, 1f);
        }
        racine.SetActive(false);
    }

    private void OnDestroy()
    {
        if (racine != null) Destroy(racine);
        if (Image != null) { Image.Release(); Destroy(Image); }
    }

    // ------------------------------------------------------------------
    // Pages
    // ------------------------------------------------------------------

    /// <summary>Montre une page. sens : 1 = on avance, -1 = on revient, 0 = sans mouvement. ouverture : elle grandit au lieu de glisser.</summary>
    internal void Montrer(PageTelephone page, int sens, bool ouverture = false)
    {
        if (sortante != null && sortante != page && sortante.Racine != null) sortante.Racine.gameObject.SetActive(false);
        sortante = Page != page ? Page : null;
        Page = page;
        Lacher();
        page.Construire();
        page.Racine.gameObject.SetActive(true);
        page.Racine.SetAsLastSibling();
        cadre = null;
        (sensTransition, zoom, depuisTransition) = (sens, ouverture, sens == 0 ? 1f : 0f);
        if (!ALaSouris && page.choix < 0 && page.Elements.Count > 0) page.choix = PremierVisible(page);
        prochaine = 0f;
        AfficherLeFond();
    }

    internal void PageRedessinee(PageTelephone p)
    {
        if (p != Page) return;
        cadre = null;
        p.Racine.SetAsLastSibling();
        prochaine = 0f;
        AfficherLeFond();
    }

    private static int PremierVisible(PageTelephone p) => 0;

    /// <summary>Relit fond, couleurs et taille du texte.</summary>
    public void ReglagesChanges()
    {
        ThemeTelephone.Appliquer(EtatTelephone.Actuel.reglages);
        if (Page != null) Page.Redessiner();
        AfficherLeFond();
    }

    private void AfficherLeFond()
    {
        bool verrou = telephone.Verrouille;
        var r = EtatTelephone.Actuel.reglages;
        var image = telephone.Fond(verrou ? r.fondVerrou : r.fondAccueil);
        fond.gameObject.SetActive(Page == null || Page.Transparente);
        if (fond.texture != image && image != null)
        {
            fond.texture = image;
            float a = PageTelephone.L / PageTelephone.H, b = (float)image.width / image.height;
            fond.uvRect = b > a ? new Rect((1f - a / b) * 0.5f, 0f, a / b, 1f) : new Rect(0f, (1f - b / a) * 0.5f, 1f, b / a);
        }
        Color encre = Page == null || Page.Transparente ? Color.white : ThemeTelephone.Texte;
        heure.color = reseau.color = batterie.color = encre;
        point.color = ThemeTelephone.Accent;
    }

    // ------------------------------------------------------------------
    // Choisir et toucher
    // ------------------------------------------------------------------

    /// <summary>Ce qui est entouré.</summary>
    public ElementTelephone Choisi => Page != null && Page.choix >= 0 && Page.choix < Page.Elements.Count ? Page.Elements[Page.choix] : null;

    /// <summary>Où est le doigt de la souris sur l'écran.</summary>
    public Vector2 Doigt => souris;

    /// <summary>Place d'un élément sur l'écran, depuis le coin en haut à gauche.</summary>
    public Rect Place(RectTransform z)
    {
        Vector2 p = Vector2.zero;
        Vector2 taille = z.rect.size;
        for (var t = z; t != null && t != Corps; t = t.parent as RectTransform) p += new Vector2(t.anchoredPosition.x - t.pivot.x * t.rect.width, -t.anchoredPosition.y - (1f - t.pivot.y) * t.rect.height);
        return new Rect(p, taille);
    }

    /// <summary>Endroit touché, à l'intérieur de cette zone, en pixels depuis son coin en haut à gauche.</summary>
    public Vector2 EndroitDans(RectTransform z) => (ALaSouris ? souris : Place(z).center) - Place(z).position;

    /// <summary>En allumant l'écran : le doigt suit la souris, ou un contour suit les flèches.</summary>
    internal void PrendreLaSouris(bool oui) { ALaSouris = oui; if (oui && Page != null) Page.choix = -1; }

    /// <summary>La souris est à la caméra : un contour montre ce qui est choisi.</summary>
    internal void LaisserLaSouris() { if (!ALaSouris) return; ALaSouris = false; if (Page != null && Page.choix < 0 && Page.Elements.Count > 0) Page.choix = 0; }

    /// <summary>Clic : toujours là où est le doigt, même si le joueur utilisait les flèches juste avant.</summary>
    internal void ClicSouris() { if (ALaSouris) return; ALaSouris = true; ChoisirSousLaSouris(); }

    /// <summary>La souris bouge le doigt.</summary>
    public void Bouger(Vector2 deplacement)
    {
        if (deplacement.sqrMagnitude < 0.01f) return;
        ALaSouris = true;
        souris = new Vector2(Mathf.Clamp(souris.x + deplacement.x, 6f, PageTelephone.L - 6f), Mathf.Clamp(souris.y - deplacement.y, 6f, PageTelephone.H - 6f));
        ChoisirSousLaSouris();
    }

    private void ChoisirSousLaSouris()
    {
        if (Page == null || tenu != null) return;
        int c = -1;
        for (int i = Page.Elements.Count - 1; i >= 0; i--)
        {
            var e = Page.Elements[i];
            if (e.zone == null || !Place(e.zone).Contains(souris)) continue;
            c = i;
            break;
        }
        Page.choix = c;
    }

    public void Defiler(float crans)
    {
        if (Page == null || Mathf.Abs(crans) < 0.01f) return;
        if (Page.Molette != null) { Page.Molette(crans); return; }
        Page.defileVoulu = Mathf.Clamp(Page.defileVoulu - crans * 130f, 0f, Page.DefileMaximum);
    }

    /// <summary>Flèches et validation. Le retour est géré par Telephone.</summary>
    public void Recevoir(ActionTelephone a)
    {
        if (Page == null) return;
        if (a == ActionTelephone.Valider) { Valider(); return; }
        if (ALaSouris) { ALaSouris = false; if (Page.choix < 0) { Page.choix = PlusProche(souris); return; } }
        var e = Choisi;
        if (e == null) { if (Page.Elements.Count > 0) Page.choix = PremierVisible(Page); return; }
        Vector2 vers = a switch { ActionTelephone.Haut => Vector2.down, ActionTelephone.Bas => Vector2.up, ActionTelephone.Gauche => Vector2.left, _ => Vector2.right };
        if (vers.x != 0f && e.regler != null) { e.regler((int)vers.x); return; }
        Rect ici = Place(e.zone);
        int mieux = -1;
        float cout = float.PositiveInfinity;
        for (int i = 0; i < Page.Elements.Count; i++)
        {
            if (i == Page.choix || Page.Elements[i].zone == null) continue;
            Rect la = Place(Page.Elements[i].zone);
            // Distance entre les bords dans le sens voulu, et décalage de côté
            float avance = vers.x != 0f ? (la.center.x - ici.center.x) * vers.x : (la.center.y - ici.center.y) * vers.y;
            if (avance < 4f) continue;
            float cote = vers.x != 0f ? Ecart(ici.yMin, ici.yMax, la.yMin, la.yMax) : Ecart(ici.xMin, ici.xMax, la.xMin, la.xMax);
            if (vers.x != 0f && cote > 4f) continue; // à gauche et à droite : la même ligne seulement
            float centre = vers.x != 0f ? Mathf.Abs(la.center.y - ici.center.y) : Mathf.Abs(la.center.x - ici.center.x);
            float c = avance + cote + centre * 0.2f; // la rangée d'à côté, même incomplète, passe avant une rangée lointaine
            if (c < cout) (cout, mieux) = (c, i);
        }
        if (mieux >= 0) { Page.choix = mieux; MontrerLeChoix(); }
        else if (vers.y != 0f) Page.defileVoulu = Mathf.Clamp(Page.defileVoulu + vers.y * 220f, 0f, Page.DefileMaximum);
    }

    private static float Ecart(float a0, float a1, float b0, float b1) => Mathf.Max(0f, Mathf.Max(b0 - a1, a0 - b1));

    private int PlusProche(Vector2 p)
    {
        int m = -1;
        float d = float.PositiveInfinity;
        for (int i = 0; i < Page.Elements.Count; i++) { float e = (Place(Page.Elements[i].zone).center - p).sqrMagnitude; if (e < d) (d, m) = (e, i); }
        return m;
    }

    // Garde l'élément choisi entre le haut et le bas de l'écran
    private void MontrerLeChoix()
    {
        var e = Choisi;
        if (e == null || Page.Contenu == null || !e.zone.IsChildOf(Page.Contenu)) return;
        Rect r = Place(e.zone);
        float ecart = Page.defileVoulu - Page.defile, haut = r.yMin - ecart, bas = r.yMax - ecart;
        float limite = PageTelephone.H - 60f - Page.Pied;
        if (haut < HautDuStatut + 26f) Page.defileVoulu += haut - HautDuStatut - 26f;
        else if (bas > limite) Page.defileVoulu += Mathf.Min(bas - limite, haut - HautDuStatut - 26f);
        // Le premier élément ramène tout en haut : on revoit le titre
        if (Page.choix == 0) Page.defileVoulu = 0f;
        Page.defileVoulu = Mathf.Clamp(Page.defileVoulu, 0f, Page.DefileMaximum);
    }

    private void Valider()
    {
        appuyeDepuis = Time.time;
        var e = Choisi;
        if (e == null) { telephone.ToucherLeVide(); return; }
        if (e.maintien > 0f) { (tenu, tenue) = (e, 0f); return; }
        e.valider?.Invoke();
    }

    private void Lacher()
    {
        if (tenu?.jauge != null) tenu.jauge.sizeDelta = new Vector2(0f, tenu.jauge.sizeDelta.y);
        (tenu, tenue) = (null, 0f);
    }

    // ------------------------------------------------------------------
    // Chaque image
    // ------------------------------------------------------------------

    private void LateUpdate()
    {
        bool vit = telephone.AuVolant.Conduit ? telephone.Ouvert || telephone.AuVolant.EcranAllume : telephone.Main.MainPrise && (telephone.Ouvert || telephone.Main.EcranAllume);
        if (racine.activeSelf != vit) { racine.SetActive(vit); if (vit) { telephone.Main.Afficher(Image); ThemeTelephone.Appliquer(EtatTelephone.Actuel.reglages); AfficherLeFond(); minuteAffichee = barresAffichees = -1; prochaine = 0f; } }
        if (!vit) { oeil.enabled = false; return; }
        float dt = Time.unscaledDeltaTime;
        if (tenu != null)
        {
            if (!telephone.Appuie) Lacher();
            else
            {
                tenue += Time.deltaTime;
                if (tenu.jauge != null) tenu.jauge.sizeDelta = new Vector2(tenu.zone.sizeDelta.x * Mathf.Clamp01(tenue / tenu.maintien), tenu.jauge.sizeDelta.y);
                if (tenue >= tenu.maintien) { var e = tenu; Lacher(); e.valider?.Invoke(); }
            }
        }
        ToucherDuPouce();
        prochaine -= dt;
        bool calcule = prochaine <= 0f && (telephone.AuVolant.Conduit || telephone.Main.Lever > 0.5f);
        oeil.enabled = calcule;
        if (!calcule) return;
        float pas = Mathf.Max(Cadence, dt);
        prochaine = Mathf.Max(0f, prochaine + Cadence);
        Images++;
        Bouger(pas);
        Statut();
        if (Page != null) Page.ChaqueImage?.Invoke(pas);
    }

    // Le pouce suit la souris ou l'élément choisi, et touche l'écran quand on valide
    private void ToucherDuPouce()
    {
        var e = Choisi;
        Vector2 p = ALaSouris || e == null || e.zone == null ? souris : Place(e.zone).center;
        var la = new Vector2(p.x / PageTelephone.L, 1f - p.y / PageTelephone.H);
        if (telephone.AuVolant.Conduit) telephone.AuVolant.Viser(la, telephone.Appuie);
        else telephone.Main.Toucher(la, telephone.Appuie || Time.time - appuyeDepuis < 0.14f);
    }

    private void Bouger(float dt)
    {
        if (Page == null || Page.Racine == null) return;
        // Changement de page : 0,16 s, la page est déjà utilisable
        if (depuisTransition < 1f)
        {
            depuisTransition = Mathf.Min(1f, depuisTransition + dt / 0.16f);
            float k = 1f - Mathf.Pow(1f - depuisTransition, 3f);
            var g = Page.Racine.GetComponent<CanvasGroup>();
            g.alpha = Mathf.Clamp01(k * 1.4f);
            if (zoom) { Page.Racine.localScale = Vector3.one * Mathf.Lerp(0.93f, 1f, k); Page.Racine.anchoredPosition = new Vector2(PageTelephone.L, -PageTelephone.H) * (0.035f * (1f - k)); }
            else Page.Racine.anchoredPosition = new Vector2(sensTransition * 90f * (1f - k), 0f);
        }
        if (depuisTransition >= 1f && sortante != null) { if (sortante.Racine != null && sortante != Page) sortante.Racine.gameObject.SetActive(false); sortante = null; }

        // Défilement
        float avant = Page.defile;
        Page.defile = Mathf.Lerp(Page.defile, Page.defileVoulu, 1f - Mathf.Exp(-dt / 0.06f));
        if (Mathf.Abs(Page.defile - Page.defileVoulu) < 0.5f) Page.defile = Page.defileVoulu;
        if (avant != Page.defile) { Page.PlacerLeContenu(); if (ALaSouris) ChoisirSousLaSouris(); }

        // Contour de ce qui est choisi
        var e = Choisi;
        if (cadre == null || cadre.parent != Page.Racine)
        {
            imageCadre = PageTelephone.Forme(Page.Racine, 0f, 0f, 10f, 10f, ThemeTelephone.Accent, ThemeTelephone.Cadre(26), "Choix");
            cadre = imageCadre.rectTransform;
            cadre.gameObject.SetActive(false);
        }
        bool voir = e != null && e.zone != null;
        if (cadre.gameObject.activeSelf != voir) cadre.gameObject.SetActive(voir);
        if (voir)
        {
            Rect r = Place(e.zone);
            r.position -= Place(Page.Racine).position;
            bool enfonce = telephone.Appuie || Time.time - appuyeDepuis < 0.1f;
            float bord = enfonce ? 0f : 5f;
            cadre.SetAsLastSibling();
            cadre.anchoredPosition = new Vector2(r.x - bord, -(r.y - bord));
            cadre.sizeDelta = r.size + Vector2.one * (2f * bord);
            imageCadre.sprite = ThemeTelephone.Cadre(e.rayon + 4);
            Color c = Page.Transparente ? Color.white : ThemeTelephone.Accent;
            c.a = ALaSouris ? 0.75f : 1f;
            imageCadre.color = c;
        }
        if (pointeur.gameObject.activeSelf != ALaSouris) pointeur.gameObject.SetActive(ALaSouris);
        if (ALaSouris)
        {
            pointeur.anchoredPosition = new Vector2(souris.x, -souris.y);
            pointeur.localScale = Vector3.one * (telephone.Appuie ? 0.78f : 1f);
        }
    }

    private void Statut()
    {
        int m = Mathf.FloorToInt(HeureJeu.Heure * 60f);
        if (m != minuteAffichee)
        {
            minuteAffichee = m;
            heure.text = HeureJeu.Texte;
            if (EtatTelephone.Actuel.reglages.apparence == 2 && ThemeTelephone.Appliquer(EtatTelephone.Actuel.reglages)) ReglagesChanges();
        }
        int b = telephone.Barres;
        if (b != barresAffichees)
        {
            barresAffichees = b;
            // Icônes : coupé, 1, 2 et 3 barres
            reseau.text = PageTelephone.Caractere(b <= 0 ? "e1d0" : b == 1 ? "ebdf" : b == 2 ? "ebe3" : "e202");
        }
        bool attend = telephone.NotificationEnAttente;
        if (attend != pointAffiche || point.gameObject.activeSelf != attend) { pointAffiche = attend; point.gameObject.SetActive(attend); }
        bool cache = Page != null && telephone.StatutCache;
        groupeStatut.alpha = cache ? 0f : 1f;
        // La page défile dessous : l'heure reste lisible
        fondStatut.color = Page != null && !Page.Transparente && Page.defile > 2f ? new Color(ThemeTelephone.Fond.r, ThemeTelephone.Fond.g, ThemeTelephone.Fond.b, 1f) : Color.clear;
        // Reste au-dessus des pages
        groupeStatut.transform.SetSiblingIndex(Corps.GetSiblingIndex() + 1);
    }
}
