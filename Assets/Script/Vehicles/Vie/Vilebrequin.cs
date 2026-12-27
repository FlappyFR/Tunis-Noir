using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// La position du moteur dans son cycle, échantillon par échantillon. Toutes les boucles d'une voiture la lisent : leurs explosions tombent toujours ensemble,
/// à l'avant comme à l'échappement. Avec des haut-parleurs indépendants, elles se décalent et s'annulent par moments.
/// Appelé par le fil audio : ne touche à aucun objet d'Unity.
/// </summary>
public class Vilebrequin
{
    /// <summary>Tours par minute voulus, écrits par le jeu.</summary>
    public volatile float tours = 800f;

    private readonly object verrou = new object();
    private double heure = -1, debut, fin;
    private float avant = 800f;

    /// <summary>Cycles (deux tours) au début et à la fin du bloc qui commence à cette heure. Le même pour tous ceux qui le demandent.</summary>
    public (double debut, double fin) Bloc(double maintenant, double duree)
    {
        lock (verrou)
        {
            if (maintenant != heure)
            {
                float but = tours;
                heure = maintenant;
                debut = fin;
                fin = debut + (avant + but) * 0.5 / 120.0 * duree;
                avant = but;
                if (debut > 1e6) { debut -= 1e6; fin -= 1e6; } // toutes les boucles ont un nombre entier de cycles qui divise ce saut, à une couture près toutes les 40 heures
            }
            return (debut, fin);
        }
    }
}

/// <summary>Mélange plusieurs boucles sur un seul haut-parleur. Le haut-parleur joue « 1 » : il apporte la place, la distance et le volume, ce script apporte le son.</summary>
[AddComponentMenu("")] // créé tout seul
[RequireComponent(typeof(AudioSource))]
public class VoixMoteur : MonoBehaviour
{
    private static readonly Dictionary<AudioClip, float[]> donnees = new Dictionary<AudioClip, float[]>();
    private static AudioClip un;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Remettre() { donnees.Clear(); un = null; }

    private Vilebrequin arbre;
    private float[][] sons;
    private int[] cycles;
    private float[] voulus, actuels;
    private int frequence;
    public AudioSource Son { get; private set; }

    public static VoixMoteur Creer(Transform parent, Vector3 place, string nom, float pres, float loin, Vilebrequin arbre, IList<FicheSonMoteur.Boucle> boucles, RangSon rang = RangSon.Moteur)
    {
        int f = AudioSettings.outputSampleRate;
        if (un == null)
        {
            un = AudioClip.Create("Un", f / 10, 1, f, false);
            var uns = new float[f / 10];
            for (int i = 0; i < uns.Length; i++) uns[i] = 1f;
            un.SetData(uns, 0);
        }
        var s = SonsDuJeu.Boucle(parent, place, un, pres, loin, nom, rang);
        var v = s.gameObject.AddComponent<VoixMoteur>();
        v.Son = s; v.arbre = arbre; v.frequence = f;
        v.sons = new float[boucles.Count][]; v.cycles = new int[boucles.Count];
        v.voulus = new float[boucles.Count]; v.actuels = new float[boucles.Count];
        for (int i = 0; i < boucles.Count; i++) { v.sons[i] = Lire(boucles[i].fichier); v.cycles[i] = Mathf.Max(1, boucles[i].cycles); }
        return v;
    }

    private static float[] Lire(AudioClip c)
    {
        if (c == null) return new float[4];
        if (donnees.TryGetValue(c, out var d)) return d;
        d = new float[c.samples * c.channels];
        c.GetData(d, 0);
        if (c.channels > 1) { var mono = new float[c.samples]; for (int i = 0; i < mono.Length; i++) mono[i] = d[i * c.channels]; d = mono; }
        return donnees[c] = d;
    }

    public void Volume(int i, float v) => voulus[i] = v;
    public float Volume(int i) => voulus[i];

    /// <summary>Démarre ou s'arrête selon les volumes demandés.</summary>
    public void Suivre()
    {
        float max = 0f;
        for (int i = 0; i < voulus.Length; i++) max = Mathf.Max(max, voulus[i], actuels[i]);
        if (max > 0.0005f) { if (!Son.isPlaying) Son.Play(); }
        else if (Son.isPlaying) Son.Stop();
    }
    public void Arreter() { for (int i = 0; i < voulus.Length; i++) voulus[i] = actuels[i] = 0f; if (Son != null && Son.isPlaying) Son.Stop(); }

    private void OnAudioFilterRead(float[] data, int canaux)
    {
        if (sons == null) return;
        int n = data.Length / canaux;
        var (debut, fin) = arbre.Bloc(AudioSettings.dspTime, n / (double)frequence);
        double pasCycle = (fin - debut) / n;
        const int Max = 2048;
        System.Span<float> somme = stackalloc float[Mathf.Min(n, Max)];
        somme.Clear();
        int m = somme.Length;
        for (int b = 0; b < sons.Length; b++)
        {
            float v = actuels[b], but = voulus[b], dv = (but - v) / m;
            actuels[b] = but;
            if (v <= 0f && but <= 0f) continue;
            var s = sons[b];
            int l = s.Length;
            double echelle = l / (double)cycles[b], pos = debut * echelle, pas = pasCycle * echelle;
            pos -= System.Math.Floor(pos / l) * l;
            for (int i = 0; i < m; i++)
            {
                int k = (int)pos;
                float t = (float)(pos - k);
                if (k >= l) k -= l;
                // Courbe douce entre quatre échantillons : pas de grain quand la boucle est ralentie ou accélérée
                float a = s[k == 0 ? l - 1 : k - 1], c0 = s[k], c1 = s[k + 1 < l ? k + 1 : k + 1 - l], d = s[k + 2 < l ? k + 2 : k + 2 - l];
                float x = 0.5f * (c1 - a), y = a - 2.5f * c0 + 2f * c1 - 0.5f * d, z = 0.5f * (d - a) + 1.5f * (c0 - c1);
                somme[i] += (((z * t + y) * t + x) * t + c0) * v;
                v += dv;
                pos += pas;
                if (pos >= l) pos -= l;
            }
        }
        for (int i = 0, k = 0; i < n; i++)
        {
            float x = i < m ? somme[i] : 0f;
            for (int c = 0; c < canaux; c++, k++) data[k] *= x;
        }
    }
}
