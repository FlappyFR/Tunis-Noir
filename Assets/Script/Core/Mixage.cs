using UnityEngine;
using UnityEngine.Audio;

/// <summary>Les lignes du tableau de mélange (docs/VIE_DE_LA_VOITURE.md, partie 7), de la plus importante à la moins importante.</summary>
public enum RangSon { Voix, Chocs, Pneus, Moteur, Radio, Vent, Defauts, Autres }

/// <summary>
/// Le seul mixeur du jeu : un groupe par rang, une règle par rang. La voix fait baisser le reste, un choc fait baisser le moteur et le vent, des pneus qui crissent
/// font baisser la radio. Le compresseur du groupe principal empêche toute saturation. Fichier : Assets/Resources/Sons/Mixeur.mixer.
/// </summary>
[AddComponentMenu("")] // créé tout seul
public class Mixage : MonoBehaviour
{
    public const float Muet = -80f;
    private static Mixage instance;
    private static AudioMixer mixeur;
    private static readonly AudioMixerGroup[] groupes = new AudioMixerGroup[8];
    private static bool cherche;
    private static float finDuChoc = -1f, crissement;
    private static int imageCrissement;
    private readonly float[] niveaux = new float[8];

    /// <summary>Coupé : tous les sons gardent leur niveau d'origine.</summary>
    public static bool Actif { get; set; } = true;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Remettre()
    {
        instance = null; mixeur = null; cherche = false; finDuChoc = -1f; crissement = 0f; Actif = true;
        System.Array.Clear(groupes, 0, groupes.Length);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Creer() { if (instance == null) { instance = new GameObject("Mixage").AddComponent<Mixage>(); DontDestroyOnLoad(instance.gameObject); } }

    public static AudioMixer Mixeur
    {
        get
        {
            if (cherche) return mixeur;
            cherche = true;
            mixeur = Resources.Load<AudioMixer>("Sons/Mixeur");
            if (mixeur == null) return null;
            foreach (var g in mixeur.FindMatchingGroups("")) if (System.Enum.TryParse(g.name, out RangSon r)) groupes[(int)r] = g;
            return mixeur;
        }
    }

    public static AudioMixerGroup Groupe(RangSon rang) => Mixeur != null ? groupes[(int)rang] : null;

    // Quand il y a plus de 32 sons, Unity arrête d'abord ceux dont le numéro est le plus grand
    private static int Priorite(RangSon r) => r switch { RangSon.Voix => 8, RangSon.Chocs => 24, RangSon.Pneus => 40, RangSon.Moteur => 60, RangSon.Radio => 80, RangSon.Vent => 110, RangSon.Defauts => 220, _ => 128 };

    /// <summary>Range un haut-parleur dans son groupe. recul : 0 = le joueur, plus = une voiture plus lointaine.</summary>
    public static void Ranger(AudioSource s, RangSon rang, int recul = 0)
    {
        s.outputAudioMixerGroup = Groupe(rang);
        if (rang != RangSon.Autres) s.priority = Mathf.Min(255, Priorite(rang) + recul);
    }

    /// <summary>Un choc ou un coup de klaxon : le moteur et le vent s'effacent un instant.</summary>
    public static void Choc(float duree = 0.5f) => finDuChoc = Mathf.Max(finDuChoc, Time.time + duree);

    /// <summary>Des pneus crissent près du joueur, de 0 à 1. À redire à chaque image.</summary>
    public static void Crisser(float force) { crissement = imageCrissement == Time.frameCount ? Mathf.Max(crissement, force) : force; imageCrissement = Time.frameCount; }

    /// <summary>Correction de ce rang en ce moment, en décibels (tests, panneau).</summary>
    public static float Niveau(RangSon rang) => instance != null ? instance.niveaux[(int)rang] : 0f;

    /// <summary>De 0 à 10 vers des décibels : 10 = 0 dB, 0 = muet.</summary>
    public static float Bouton(int cran) => cran <= 0 ? Muet : 20f * Mathf.Log10(cran * cran / 100f);

    private void Update()
    {
        if (Mixeur == null) return;
        float dt = Time.unscaledDeltaTime;
        bool voix = EmetteurRadio.Paroles > 0, choc = Time.time < finDuChoc;
        float pneus = Time.frameCount - imageCrissement <= 1 ? crissement : 0f;
        var o = OptionsDuJoueur.Actuelles;
        for (int i = 0; i < niveaux.Length; i++)
        {
            var r = (RangSon)i;
            float but = 0f;
            if (Actif)
            {
                // La radio baisse déjà de 10 dB sous la parole, dans EmetteurRadio
                if (voix && r != RangSon.Voix && r != RangSon.Radio) but -= 6f;
                if (choc && (r == RangSon.Moteur || r == RangSon.Vent)) but -= 4f;
                if (r == RangSon.Radio) but -= 3f * pneus;
            }
            if (r == RangSon.Moteur) but += Bouton(o.moteur);
            if (r == RangSon.Pneus) but += Bouton(o.pneus);
            // Baisse vite, remonte doucement : on n'entend pas la main sur le bouton
            niveaux[i] = Mathf.MoveTowards(niveaux[i], but, (but < niveaux[i] ? 80f : 16f) * dt * (Mathf.Abs(but - niveaux[i]) > 20f ? 10f : 1f));
            mixeur.SetFloat("Volume " + r, niveaux[i]);
        }
    }
}
