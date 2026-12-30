using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;

/// <summary>
/// Le coût d'un effet, avec et sans, en 1920 × 1080. Les deux cas alternent plusieurs fois : si le PC chauffe ou travaille à autre chose, les deux en souffrent autant.
/// Dans l'éditeur, les valeurs absolues sont trop hautes ; l'écart entre les deux cas, lui, est juste.
/// </summary>
internal sealed class MesureLumiere : IDisposable
{
    public struct Temps { public float total, processeur, carte; }
    private readonly Banc b;
    private readonly EssaisPhotosVitesse.Ecran ecran;
    private readonly int cadence, vsync;
    private readonly float pas;
    private readonly FrameTiming[] lu = new FrameTiming[1];

    public MesureLumiere(Banc b)
    {
        this.b = b;
        (cadence, vsync, pas) = (Application.targetFrameRate, QualitySettings.vSyncCount, Time.captureDeltaTime);
        (Application.targetFrameRate, QualitySettings.vSyncCount) = (-1, 0);
        ecran = new EssaisPhotosVitesse.Ecran();
    }
    public void Dispose() { ecran.Fermer(); (Application.targetFrameRate, QualitySettings.vSyncCount, Time.captureDeltaTime) = (cadence, vsync, pas); }
    public void Photo(string nom) => ecran.Photo(nom);

    private async Awaitable Prendre(List<Temps> dans, float secondes)
    {
        await b.Image(12);
        for (float d = Time.realtimeSinceStartup; Time.realtimeSinceStartup - d < secondes;)
        {
            float t0 = Time.realtimeSinceStartup;
            await b.Image();
            FrameTimingManager.CaptureFrameTimings();
            if (FrameTimingManager.GetLatestTimings(1, lu) == 0 || lu[0].gpuFrameTime <= 0d) continue;
            dans.Add(new Temps { total = (Time.realtimeSinceStartup - t0) * 1000f, processeur = (float)Math.Max(lu[0].cpuMainThreadFrameTime, lu[0].cpuRenderThreadFrameTime), carte = (float)lu[0].gpuFrameTime });
        }
    }

    private static float Milieu(IEnumerable<float> v) { var l = v.OrderBy(x => x).ToArray(); return l.Length == 0 ? 0f : l[l.Length / 2]; }
    private static Temps Milieu(List<Temps> l) => new Temps { total = Milieu(l.Select(t => t.total)), processeur = Milieu(l.Select(t => t.processeur)), carte = Milieu(l.Select(t => t.carte)) };

    public async Awaitable<Temps> Simple(float secondes = 2f) { var l = new List<Temps>(); await Prendre(l, secondes); return Milieu(l); }

    /// <summary>Le coût de cet effet : avec moins sans. Négatif : il fait gagner du temps. regler(vrai) le remet.</summary>
    public async Awaitable<Temps> Comparer(string quoi, Action<bool> regler, int tours = 3, float secondes = 1.2f)
    {
        List<Temps> avec = new List<Temps>(), sans = new List<Temps>();
        try { for (int i = 0; i < tours; i++) { regler(false); await Prendre(sans, secondes); regler(true); await Prendre(avec, secondes); } }
        finally { regler(true); }
        Temps a = Milieu(avec), s = Milieu(sans);
        string N(float v) => v.ToString("0.00", CultureInfo.InvariantCulture);
        b.Note($"{quoi} : carte {N(s.carte)} → {N(a.carte)} ms, processeur {N(s.processeur)} → {N(a.processeur)} ms, image {N(s.total)} → {N(a.total)} ms ({avec.Count} et {sans.Count} images)");
        Directory.CreateDirectory("Logs");
        File.AppendAllText("Logs/MesuresLumiere.txt", $"{DateTime.Now:yyyy-MM-dd HH:mm} | {LumiereDuJeu.Niveau} | {quoi} | {N(s.carte)} | {N(a.carte)} | {N(a.carte - s.carte)} | {N(s.processeur)} | {N(a.processeur)} | {N(a.processeur - s.processeur)}\n");
        return new Temps { total = a.total - s.total, processeur = a.processeur - s.processeur, carte = a.carte - s.carte };
    }
}
