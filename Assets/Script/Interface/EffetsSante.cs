using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Ce que le joueur ressent quand il va mal, même sans regarder la barre : bords de l'écran assombris,
/// battement de cœur, sons des segments. Écoute Sante, ne change jamais les points de vie.
/// </summary>
[RequireComponent(typeof(Sante))]
[DisallowMultipleComponent]
public class EffetsSante : MonoBehaviour
{
    [Header("Confort")]
    [Tooltip("Décoché : aucun effet sur les bords de l'écran.")]
    [SerializeField] private bool bordsActifs = true;

    [Header("Dégât reçu")]
    [SerializeField] private Color couleurDegat = new Color(0.50f, 0.015f, 0.01f, 1f);
    [Tooltip("Opacité des bords pour une petite blessure, puis pour une grosse (40 points ou plus).")]
    [SerializeField] private Vector2 opaciteDegat = new Vector2(0.60f, 0.95f);
    [Tooltip("Temps pour apparaître, puis pour s'effacer en douceur, en secondes.")]
    [SerializeField] private Vector2 dureeDegat = new Vector2(0.07f, 1.1f);

    [Header("État critique")]
    [Tooltip("Battements par seconde. Jamais plus de 2, pour ne pas clignoter.")]
    [Range(0.25f, 2f)] [SerializeField] private float battementsParSeconde = 0.6f;
    [SerializeField] private Color couleurDesBords = new Color(0.10f, 0.01f, 0.01f, 1f);
    [Tooltip("Opacité des bords entre deux battements, puis au plus fort du battement.")]
    [SerializeField] private Vector2 opaciteDesBords = new Vector2(0.50f, 0.80f);

    [Header("Sons (emplacements vides)")]
    [Tooltip("Un seul battement : il est rejoué à chaque pulsation.")]
    [SerializeField] private AudioClip battementDeCoeur;
    [SerializeField] private AudioClip sonDegat;
    [Tooltip("Segment perdu : un bruit sec.")]
    [SerializeField] private AudioClip sonSegmentPerdu;
    [SerializeField] private AudioClip sonSegmentRegagne;
    [SerializeField] private AudioClip sonBandage;
    [SerializeField] private AudioClip sonHorsDeCombat;
    [Range(0f, 1f)] [SerializeField] private float volume = 0.8f;

    public bool BordsActifs { get => bordsActifs; set => bordsActifs = value; }
    /// <summary>Manque d'air (nage) : assombrit les bords, de 0 à 1.</summary>
    public float Manque { get; set; }
    /// <summary>Force du battement en cours, de 0 à 1 (les bords pulsent à ce rythme).</summary>
    public float Pulsation { get; private set; }
    public float BattementsParSeconde => Mathf.Clamp(battementsParSeconde, 0.25f, 2f);
    /// <summary>Nombre de battements depuis le début (tests).</summary>
    public int NombreDeBattements { get; private set; }

    private Sante sante;
    private AudioSource source;
    private Image bords;
    /// <summary>Opacité actuelle des bords, de 0 à 1 (tests).</summary>
    public float Opacite => bords != null && bords.enabled ? bords.color.a : 0f;

    private float phase, presence, degat, forceDegat, depuisDegat = 100f;

    private static Sprite degrade;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => degrade = null;

    private void Awake()
    {
        sante = GetComponent<Sante>();
        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f; // dans la tête du joueur

        var cadre = InterfaceJeu.Etendre(InterfaceJeu.Cadre("Bords de l'écran", InterfaceJeu.Racine, Vector2.zero, Vector2.zero, Vector2.zero));
        cadre.SetAsFirstSibling(); // sous le reste de l'interface
        bords = cadre.gameObject.AddComponent<Image>();
        bords.sprite = Degrade;
        bords.raycastTarget = false;
        bords.enabled = false;
    }

    private void OnEnable()
    {
        sante.SanteChangee += SurSanteChangee;
        sante.SegmentPerdu += SurSegmentPerdu;
        sante.SegmentRegagne += SurSegmentRegagne;
        sante.EtatCritique += SurEtatCritique;
        sante.HorsDeCombat += SurHorsDeCombat;
        sante.BandageCommence += SurBandage;
    }

    private void OnDisable()
    {
        sante.SanteChangee -= SurSanteChangee;
        sante.SegmentPerdu -= SurSegmentPerdu;
        sante.SegmentRegagne -= SurSegmentRegagne;
        sante.EtatCritique -= SurEtatCritique;
        sante.HorsDeCombat -= SurHorsDeCombat;
        sante.BandageCommence -= SurBandage;
        if (bords != null) bords.enabled = false;
        Pulsation = presence = degat = 0f;
        depuisDegat = 100f;
    }

    private void OnDestroy() { if (bords != null) Destroy(bords.gameObject); }

    private void SurSanteChangee(float ancienne, float nouvelle, float plafond)
    {
        if (nouvelle >= ancienne) return;
        // Une nouvelle blessure repart de ce qui est déjà visible : pas de clignotement sous des tirs répétés
        forceDegat = Mathf.Max(degat, Mathf.Lerp(opaciteDegat.x, opaciteDegat.y, (ancienne - nouvelle) / 40f));
        depuisDegat = degat / forceDegat * dureeDegat.x;
        Jouer(sonDegat);
    }

    private void SurSegmentPerdu(int numero) => Jouer(sonSegmentPerdu);
    private void SurSegmentRegagne(int numero) => Jouer(sonSegmentRegagne);
    private void SurHorsDeCombat(Sante personnage, GameObject auteur) => Jouer(sonHorsDeCombat);
    private void SurBandage() => Jouer(sonBandage);
    private void SurEtatCritique(bool critique) { if (critique) phase = 1f; } // premier battement tout de suite

    private void Update()
    {
        bool critique = sante.EstCritique;
        if (!critique && presence <= 0f && Manque <= 0f && depuisDegat >= dureeDegat.x + dureeDegat.y)
        {
            Pulsation = degat = 0f;
            if (bords.enabled) bords.enabled = false;
            return; // tout va bien : rien à calculer
        }

        float dt = Time.deltaTime;
        if (critique)
        {
            phase += dt * BattementsParSeconde;
            if (phase >= 1f)
            {
                phase %= 1f;
                NombreDeBattements++;
                Jouer(battementDeCoeur);
            }
            // Un battement : monte vite, retombe lentement
            Pulsation = phase < 0.18f ? Mathf.SmoothStep(0f, 1f, phase / 0.18f) : 1f - Mathf.SmoothStep(0f, 1f, (phase - 0.18f) / 0.82f);
        }
        else Pulsation = 0f;

        presence = Mathf.MoveTowards(presence, critique ? 1f : 0f, dt / 0.6f);
        depuisDegat += dt;
        degat = forceDegat * (depuisDegat < dureeDegat.x
            ? Mathf.SmoothStep(0f, 1f, depuisDegat / Mathf.Max(0.001f, dureeDegat.x))
            : 1f - Mathf.SmoothStep(0f, 1f, (depuisDegat - dureeDegat.x) / Mathf.Max(0.001f, dureeDegat.y)));

        float critiqueVisible = presence * Mathf.Lerp(opaciteDesBords.x, opaciteDesBords.y, Pulsation);
        float sang = 1f - (1f - critiqueVisible) * (1f - degat); // les deux se superposent
        float opacite = 1f - (1f - sang) * (1f - Manque);
        bool visible = bordsActifs && opacite > 0.001f;
        if (bords.enabled != visible) bords.enabled = visible;
        if (!visible) return;
        Color couleur = Color.Lerp(Color.black, Color.Lerp(couleurDesBords, couleurDegat, degat / Mathf.Max(0.001f, sang)), sang / opacite);
        couleur.a = opacite;
        bords.color = couleur;
    }

    private void Jouer(AudioClip clip)
    {
        if (clip != null) source.PlayOneShot(clip, volume);
        else if (SonsDuCorps.ParDefaut.coeur.Choisir(out var commun, out float force, out _)) source.PlayOneShot(commun, volume * force);
    }

    // Dégradé transparent au centre, opaque aux bords (étiré à la taille de l'écran)
    private static Sprite Degrade
    {
        get
        {
            if (degrade != null) return degrade;
            const int n = 128;
            var texture = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "Bords", hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f;
                    float d = Mathf.Sqrt(u * u + v * v) / 1.41421f;
                    pixels[y * n + x] = new Color32(255, 255, 255, (byte)(255f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.36f, 0.92f, d))));
                }
            texture.SetPixels32(pixels);
            texture.Apply();
            degrade = Sprite.Create(texture, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
            degrade.hideFlags = HideFlags.HideAndDontSave;
            return degrade;
        }
    }
}
