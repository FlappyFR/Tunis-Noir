using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// L'écran de l'autoradio, à points lumineux : la station, puis l'artiste et le titre qui défilent. Et le même texte en bas de l'écran
/// du joueur pendant 3 s quand la station change.
/// </summary>
[DefaultExecutionOrder(16)] // après EmetteurRadio
[RequireComponent(typeof(Habitacle), typeof(EmetteurRadio))]
[DisallowMultipleComponent]
public class AffichageRadio : MonoBehaviour
{
    private const int Colonnes = 100, Lignes = 28, Grain = 4;
    private const float DureeDuBandeau = 3f;

    [Tooltip("Points par seconde.")] [SerializeField] private float defilement = 20f;
    [Tooltip("Au-delà, l'écran n'est plus mis à jour, en mètres.")] [SerializeField] private float visible = 9f;
    private static readonly Color32 Fond = new Color32(62, 9, 6, 255), Eteint = new Color32(76, 13, 9, 255), Allume = new Color32(255, 132, 84, 255);
    private static readonly int Couleur = Shader.PropertyToID("_BaseColor"), Image = Shader.PropertyToID("_BaseMap");

    private Habitacle h;
    private EmetteurRadio radio;
    private MeshRenderer ecran;
    private Texture2D points;
    private Color32[] pixels;
    private readonly bool[] allumes = new bool[Colonnes * Lignes];
    private MaterialPropertyBlock bloc;
    private MorceauRadio montre;
    private string haut = "", bas = "", dernierHaut;
    private float debut, montreVolume = -10f, lumiere;
    private int dernierPas = -1, cranConnu = -1;
    private static Camera oeil;

    /// <summary>Les deux lignes de l'écran (tests).</summary>
    public string Ligne1 => haut;
    public string Ligne2 => bas;
    public bool EcranAllume => ecran != null && ecran.enabled;

    private void Awake()
    {
        h = GetComponent<Habitacle>();
        radio = GetComponent<EmetteurRadio>();
        CreerLEcran();
    }

    private void OnEnable() => radio.Change += SurChangement;
    private void OnDisable() => radio.Change -= SurChangement;
    private void OnDestroy() { if (points != null) Destroy(points); }

    private StationRadio stationMontree;
    private bool allumeeAvant;
    private void SurChangement()
    {
        if (cranConnu >= 0 && radio.Cran != cranConnu) montreVolume = Time.time;
        cranConnu = radio.Cran;
        if (radio.DuJoueur && radio.Marche && (radio.Station != stationMontree || !allumeeAvant)) BandeauRadio.Montrer(radio.Station.Nom, radio.EnCours.morceau, DureeDuBandeau);
        else if (!radio.Marche && radio.DuJoueur) BandeauRadio.Cacher();
        stationMontree = radio.Station;
        allumeeAvant = radio.Marche;
    }

    private bool jouaitAvant;
    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        if (cranConnu < 0) cranConnu = radio.Cran;
        // On monte dans une voiture dont la radio marche déjà, ou le contact revient
        bool joue = radio.DuJoueur && radio.Marche;
        if (joue && !jouaitAvant && radio.EnCours.morceau != null) BandeauRadio.Montrer(radio.Station.Nom, radio.EnCours.morceau, DureeDuBandeau);
        jouaitAvant = joue;
        (stationMontree, allumeeAvant) = (radio.Station, radio.Marche);
        if (ecran == null) return;

        lumiere = Mathf.MoveTowards(lumiere, !radio.Marche ? 0f : radio.Coupee ? 0.18f : 1f, dt / 0.07f);
        ecran.enabled = lumiere > 0.01f;
        if (!ecran.enabled) return;
        if (oeil == null) oeil = Camera.main;
        if (oeil == null) { var c = FindAnyObjectByType<AudioListener>(); if (c != null) c.TryGetComponent(out oeil); }
        if (oeil != null && (oeil.transform.position - ecran.transform.position).sqrMagnitude > visible * visible) return;
        Ecrire();
        bloc.SetColor(Couleur, Color.white * lumiere);
        ecran.SetPropertyBlock(bloc);
    }

    // ------------------------------------------------------------------
    // L'écran de l'autoradio
    // ------------------------------------------------------------------

    private void CreerLEcran()
    {
        var f = h.Fiche;
        var matiere = CatalogueRadio.ParDefaut.ecran;
        if (f == null || matiere == null || f.tailleDeLEcran.x <= 0f) return;
        var objet = new GameObject("Écran de la radio") { layer = gameObject.layer };
        objet.transform.SetParent(transform, false);
        objet.transform.localPosition = f.placeDeLEcran;
        objet.transform.localRotation = Quaternion.Euler(f.inclinaisonDeLEcran, 0f, 0f);
        objet.transform.localScale = new Vector3(f.tailleDeLEcran.x, f.tailleDeLEcran.y, 1f);
        objet.AddComponent<MeshFilter>().sharedMesh = Carre();
        ecran = objet.AddComponent<MeshRenderer>();
        ecran.sharedMaterial = matiere;
        ecran.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        ecran.receiveShadows = false;
        ecran.enabled = false;
        points = new Texture2D(Colonnes * Grain, Lignes * Grain, TextureFormat.RGBA32, true) { name = "Écran de la radio", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
        pixels = new Color32[Colonnes * Grain * Lignes * Grain];
        bloc = new MaterialPropertyBlock();
        bloc.SetTexture(Image, points);
    }

    private static Mesh carre;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { oeil = null; carre = null; }
    private static Mesh Carre()
    {
        if (carre != null) return carre;
        carre = new Mesh { name = "Écran", hideFlags = HideFlags.HideAndDontSave };
        carre.vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(-0.5f, 0.5f), new Vector3(0.5f, 0.5f) };
        carre.uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one };
        carre.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
        carre.triangles = new[] { 0, 2, 1, 2, 3, 1 };
        return carre;
    }

    private void Ecrire()
    {
        var m = radio.EnCours.morceau;
        if (m != montre) { montre = m; debut = Time.time; }
        haut = Sobre(radio.Station.Nom);
        if (haut != dernierHaut) debut = Time.time;
        bas = Time.time - montreVolume < 1.2f ? "VOLUME " + radio.Cran : radio.EntreDeuxStations || m == null ? "- - -" : Sobre(string.IsNullOrEmpty(m.artiste) ? m.titre : m.artiste + " - " + m.titre);
        // Le texte trop long défile après un temps d'arrêt
        int large = bas.Length * 6 - 1, pas = 0;
        if (large > Colonnes - 4) { int tour = large + 24; pas = Mathf.Max(0, (int)((Time.time - debut - 1.2f) * defilement)) % tour; }
        int cle = pas * 31 + bas.GetHashCode();
        if (cle == dernierPas && haut == dernierHaut) return;
        (dernierPas, dernierHaut) = (cle, haut);

        System.Array.Clear(allumes, 0, allumes.Length);
        Poser(haut, Mathf.Max(2, (Colonnes - haut.Length * 6 + 1) / 2), 4);
        if (large > Colonnes - 4) { Poser(bas, 2 - pas, 17); Poser(bas, 2 - pas + large + 24, 17); }
        else Poser(bas, (Colonnes - large) / 2, 17);

        int l = Colonnes * Grain;
        for (int y = 0; y < Lignes; y++)
            for (int x = 0; x < Colonnes; x++)
            {
                Color32 c = allumes[y * Colonnes + x] ? Allume : Eteint;
                int coin = (Lignes - 1 - y) * Grain * l + x * Grain;
                for (int j = 0; j < Grain; j++)
                    for (int i = 0; i < Grain; i++) pixels[coin + j * l + i] = i == Grain - 1 || j == Grain - 1 ? Fond : c;
            }
        points.SetPixels32(pixels);
        points.Apply(true);
    }

    private void Poser(string texte, int x, int y)
    {
        foreach (char c in texte)
        {
            if (x > Colonnes) return;
            int i = c - 32;
            if (x > -6 && i >= 0 && i < Lettres.Length / 5)
                for (int k = 0; k < 5; k++)
                    for (int j = 0; j < 7; j++)
                        if ((Lettres[i * 5 + k] & (1 << j)) != 0 && x + k >= 1 && x + k < Colonnes - 1) allumes[(y + j) * Colonnes + x + k] = true;
            x += 6;
        }
    }

    /// <summary>Ce qu'un écran de cette époque sait écrire : des capitales sans accents.</summary>
    public static string Sobre(string texte)
    {
        var s = new StringBuilder();
        foreach (char c in (texte ?? "").Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            char x = c == '’' ? '\'' : c is '–' or '—' ? '-' : char.ToUpperInvariant(c);
            if (x >= ' ' && x < 'a') s.Append(x);
        }
        return s.ToString().Trim();
    }

    // Une lettre = 5 colonnes de 7 points, bit 0 en haut. De l'espace au « _ »
    private static readonly byte[] Lettres =
    {
        0,0,0,0,0, 0,0,0x5F,0,0, 0,7,0,7,0, 0x14,0x7F,0x14,0x7F,0x14, 0x24,0x2A,0x7F,0x2A,0x12, 0x23,0x13,8,0x64,0x62, 0x36,0x49,0x56,0x20,0x50, 0,0,7,0,0,
        0,0x1C,0x22,0x41,0, 0,0x41,0x22,0x1C,0, 0x2A,0x1C,0x7F,0x1C,0x2A, 8,8,0x3E,8,8, 0,0x40,0x30,0,0, 8,8,8,8,8, 0,0x60,0x60,0,0, 0x20,0x10,8,4,2,
        0x3E,0x51,0x49,0x45,0x3E, 0,0x42,0x7F,0x40,0, 0x72,0x49,0x49,0x49,0x46, 0x21,0x41,0x49,0x4D,0x33, 0x18,0x14,0x12,0x7F,0x10, 0x27,0x45,0x45,0x45,0x39, 0x3C,0x4A,0x49,0x49,0x31, 0x41,0x21,0x11,9,7,
        0x36,0x49,0x49,0x49,0x36, 0x46,0x49,0x49,0x29,0x1E, 0,0,0x14,0,0, 0,0x40,0x34,0,0, 8,0x14,0x22,0x41,0, 0x14,0x14,0x14,0x14,0x14, 0,0x41,0x22,0x14,8, 2,1,0x59,9,6,
        0x3E,0x41,0x5D,0x59,0x4E, 0x7C,0x12,0x11,0x12,0x7C, 0x7F,0x49,0x49,0x49,0x36, 0x3E,0x41,0x41,0x41,0x22, 0x7F,0x41,0x41,0x41,0x3E, 0x7F,0x49,0x49,0x49,0x41, 0x7F,9,9,9,1, 0x3E,0x41,0x41,0x51,0x73,
        0x7F,8,8,8,0x7F, 0,0x41,0x7F,0x41,0, 0x20,0x40,0x41,0x3F,1, 0x7F,8,0x14,0x22,0x41, 0x7F,0x40,0x40,0x40,0x40, 0x7F,2,0x1C,2,0x7F, 0x7F,4,8,0x10,0x7F, 0x3E,0x41,0x41,0x41,0x3E,
        0x7F,9,9,9,6, 0x3E,0x41,0x51,0x21,0x5E, 0x7F,9,0x19,0x29,0x46, 0x26,0x49,0x49,0x49,0x32, 3,1,0x7F,1,3, 0x3F,0x40,0x40,0x40,0x3F, 0x1F,0x20,0x40,0x20,0x1F, 0x3F,0x40,0x38,0x40,0x3F,
        0x63,0x14,8,0x14,0x63, 3,4,0x78,4,3, 0x61,0x59,0x49,0x4D,0x43, 0,0x7F,0x41,0x41,0x41, 2,4,8,0x10,0x20, 0,0x41,0x41,0x41,0x7F, 4,2,1,2,4, 0x40,0x40,0x40,0x40,0x40,
    };
}

/// <summary>Station, artiste et titre en bas de l'écran du joueur, quelques secondes.</summary>
[AddComponentMenu("")] // créé tout seul
public class BandeauRadio : MonoBehaviour
{
    private static BandeauRadio instance;
    private CanvasGroup groupe;
    private Text station, artiste, titre;
    private float reste;

    public static bool Visible => instance != null && instance.reste > 0f;
    public static string Texte => instance == null ? "" : $"{instance.station.text}|{instance.artiste.text}|{instance.titre.text}";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => instance = null;

    public static void Montrer(string nom, MorceauRadio morceau, float duree)
    {
        if (instance == null)
        {
            var r = InterfaceJeu.Cadre("Radio", InterfaceJeu.Racine, new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(900f, 118f));
            instance = r.gameObject.AddComponent<BandeauRadio>();
            instance.groupe = r.gameObject.AddComponent<CanvasGroup>();
            instance.groupe.alpha = 0f;
            instance.groupe.blocksRaycasts = false;
            // Une ombre qui s'efface sur les côtés : lisible aussi sur une voiture blanche ou un mur clair
            InterfaceJeu.Rectangle("Ombre", r, new Vector2(0.5f, 0f), new Vector2(0f, -14f), new Vector2(1000f, 160f), Color.white).sprite = Ombre();
            instance.station = Ligne("Station", r, 78f, 24, new Color(1f, 0.80f, 0.52f), FontStyle.Normal);
            instance.artiste = Ligne("Artiste", r, 40f, 30, Color.white, FontStyle.Bold);
            instance.titre = Ligne("Titre", r, 6f, 26, new Color(0.92f, 0.92f, 0.92f), FontStyle.Italic);
        }
        instance.station.text = nom;
        // Sans artiste, le titre prend sa place
        bool seul = morceau == null || string.IsNullOrEmpty(morceau.artiste);
        instance.artiste.text = morceau == null ? "" : seul ? morceau.titre : morceau.artiste;
        instance.titre.text = seul ? "" : morceau.titre;
        instance.reste = duree;
    }

    private static Sprite Ombre()
    {
        const int l = 64, h = 16;
        var t = new Texture2D(l, h, TextureFormat.RGBA32, false) { name = "Ombre", hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < h; y++)
            for (int x = 0; x < l; x++)
                t.SetPixel(x, y, new Color(0f, 0f, 0f, 0.62f * Mathf.SmoothStep(0f, 1f, Mathf.Min(x, l - 1 - x) / (l * 0.42f)) * Mathf.SmoothStep(0f, 1f, Mathf.Min(y + 1, h - y) / (h * 0.25f))));
        t.Apply();
        var s = Sprite.Create(t, new Rect(0, 0, l, h), new Vector2(0.5f, 0.5f), 100f);
        s.hideFlags = HideFlags.HideAndDontSave;
        return s;
    }

    public static void Cacher() { if (instance != null) instance.reste = Mathf.Min(instance.reste, 0.01f); }

    private static Text Ligne(string nom, Transform parent, float y, int corps, Color couleur, FontStyle style)
    {
        var t = InterfaceJeu.Texte(nom, parent, new Vector2(0.5f, 0f), new Vector2(0f, y), new Vector2(900f, 34f), corps, TextAnchor.MiddleCenter, couleur);
        t.fontStyle = style;
        // Lisible aussi devant un mur blanc
        var o = t.gameObject.AddComponent<Shadow>();
        o.effectColor = new Color(0f, 0f, 0f, 0.75f);
        o.effectDistance = new Vector2(1.5f, -1.5f);
        return t;
    }

    private void Update()
    {
        reste = Mathf.Max(0f, reste - Time.deltaTime);
        groupe.alpha = Mathf.MoveTowards(groupe.alpha, reste > 0f ? 1f : 0f, Time.deltaTime / (reste > 0f ? 0.2f : 0.5f));
    }
}
