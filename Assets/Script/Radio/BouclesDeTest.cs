using System.Collections.Generic;
using UnityEngine;

/// <summary>Trois boucles simples de 20 s, calculées par le code : une station sans fichier audio marche quand même. Et le grésillement du changement de station.</summary>
public static class BouclesDeTest
{
    private const int Frequence = 22050;
    private const float Duree = 20f;
    private static List<MorceauRadio> morceaux;
    private static AudioClip gresillement;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { morceaux = null; gresillement = null; }

    public static IReadOnlyList<MorceauRadio> Morceaux
    {
        get
        {
            if (morceaux != null && morceaux[0] != null && morceaux[0].fichier != null) return morceaux;
            return morceaux = new List<MorceauRadio>
            {
                // Une basse lente ; un arpège rapide ; deux notes tenues : on les reconnaît tout de suite
                Boucle("Basse", 90f, (t, temps) => Note(55f * (temps % 4 < 2 ? 1f : 0.75f), t, 3.5f) * 0.9f + Coup(t) * 0.5f),
                Boucle("Arpège", 120f, (t, temps) => Note(330f * new[] { 1f, 1.25f, 1.5f, 2f }[temps % 4], t, 7f) * 0.6f),
                Boucle("Deux notes", 60f, (t, temps) => (Note(temps % 2 == 0 ? 220f : 165f, t, 1.2f) + Note(temps % 2 == 0 ? 277f : 208f, t, 1.2f)) * 0.5f),
            };
        }
    }

    private static float Note(float hz, float t, float chute) => (Mathf.Sin(2f * Mathf.PI * hz * t) + 0.3f * Mathf.Sin(4f * Mathf.PI * hz * t)) * Mathf.Exp(-chute * t) * Mathf.Min(1f, t * 200f);
    private static float Coup(float t) => Mathf.Sin(2f * Mathf.PI * (45f * t + 4f * (1f - Mathf.Exp(-t * 30f)))) * Mathf.Exp(-t * 14f);

    private static MorceauRadio Boucle(string titre, float tempo, System.Func<float, int, float> onde)
    {
        var x = new float[(int)(Duree * Frequence)];
        double somme = 0;
        for (int i = 0; i < x.Length; i++)
        {
            float t = i / (float)Frequence, temps = t * tempo / 60f;
            x[i] = Mathf.Clamp(onde((temps - Mathf.Floor(temps)) * 60f / tempo, (int)temps) * 0.5f, -1f, 1f);
            somme += x[i] * x[i];
        }
        var m = ScriptableObject.CreateInstance<MorceauRadio>();
        m.hideFlags = HideFlags.HideAndDontSave;
        m.name = "Boucle " + titre;
        (m.artiste, m.titre, m.tempo) = ("Test", titre, tempo);
        m.volumeMesure = 10f * Mathf.Log10((float)(somme / x.Length) + 1e-9f);
        m.fichier = Clip("Boucle " + titre, x);
        return m;
    }

    private static AudioClip Clip(string nom, float[] x)
    {
        var c = AudioClip.Create(nom, x.Length, 1, Frequence, false);
        c.hideFlags = HideFlags.HideAndDontSave;
        c.SetData(x, 0);
        return c;
    }

    /// <summary>Le bruit entre deux stations : souffle, craquements et un sifflement qui glisse.</summary>
    public static AudioClip Gresillement
    {
        get
        {
            if (gresillement != null) return gresillement;
            var hasard = new System.Random(7);
            var x = new float[(int)(0.6f * Frequence)];
            float grave = 0f, phase = 0f, craque = 0f;
            for (int i = 0; i < x.Length; i++)
            {
                float t = i / (float)Frequence, bruit = (float)hasard.NextDouble() * 2f - 1f;
                grave += (bruit - grave) * 0.35f;
                if (hasard.NextDouble() < 0.002) craque = 1f;
                craque *= 0.985f;
                phase += (900f + 1400f * Mathf.Sin(t * 9f)) / Frequence;
                x[i] = Mathf.Clamp(grave * (0.45f + craque) + Mathf.Sin(phase * 2f * Mathf.PI) * 0.05f, -1f, 1f) * 0.6f;
            }
            return gresillement = Clip("Grésillement", x);
        }
    }
}
