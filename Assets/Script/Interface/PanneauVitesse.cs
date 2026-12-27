using Unity.Profiling;
using UnityEngine;

/// <summary>Panneau de test de la vitesse et de la vie de la voiture (touche F7) : chaque effet se lit et se coupe seul.</summary>
[RequireComponent(typeof(CorpsConducteur))]
[DisallowMultipleComponent]
public partial class PanneauVitesse : PanneauBase
{
    protected override string Touche => "f7";

    private CorpsConducteur corps;
    private FlouVitesse flou;
    private ProfilerRecorder mesure;

    private LectureConduite Conduite => corps.Assis ? corps.Voiture.Conduite : null;

    protected override void Awake()
    {
        base.Awake();
        corps = GetComponent<CorpsConducteur>();
        Flou();
        Vie();
    }

    /// <summary>Temps passé par la carte graphique dans une étape du rendu, en nanosecondes.</summary>
    public static ProfilerRecorder CoutGpu(string etape) => ProfilerRecorder.StartNew(new ProfilerMarker(ProfilerCategory.Render, etape), 1, ProfilerRecorderOptions.Default | ProfilerRecorderOptions.GpuRecorder);

    private void OnDestroy() { if (mesure.Valid) mesure.Dispose(); }

    private void Flou()
    {
        Ajouter("Vitesse", () => Conduite == null ? "à pied" : $"{Conduite.VitesseKmh:0} km/h, {Conduite.AccelerationAvant:0.0} m/s² en avant, {Conduite.AccelerationLaterale:0.0} de côté");
        Ajouter("Flou", () =>
        {
            if (flou == null) flou = FindAnyObjectByType<FlouVitesse>();
            if (flou == null) return "–";
            if (!mesure.Valid) mesure = CoutGpu("MotionBlur");
            return $"{(flou.Allume ? $"{flou.Intensite * 100f:0} %" : "coupé")} (vitesse {flou.Vitesse:0.00}, caméra {flou.Rotation:0.00} à {flou.Tourne:0}°/s), image de {flou.DureeImage * 1000f:0.0} ms, coût {(mesure.LastValue > 0 ? $"{mesure.LastValue * 1e-6:0.00} ms" : "non mesurable ici")}";
        });
        AjouterInterrupteur("Flou de vitesse", () => FlouVitesse.Actif, v => FlouVitesse.Actif = v);
        Ajouter("Roues", () =>
        {
            if (Conduite == null || !Conduite.TryGetComponent<RoueFloue>(out var r)) return "–";
            return $"flou {r.Angle(0):0}°, {r.Angle(1):0}°, {r.Angle(2):0}°, {r.Angle(3):0}°";
        });
        AjouterInterrupteur("Roues floues", () => RoueFloue.Actif, v => RoueFloue.Actif = v);
        Ajouter("Caméra", () => flou == null || !flou.TryGetComponent<CarCamera>(out var c) ? "–" : $"recul {c.ReculEnPlus * 100f:0} cm, champ +{c.ChampEnPlus ?? 0f:0.0}°, virage {c.LacetEnPlus:0.0}°, penchée {c.Roulis:0.0}°");
        AjouterInterrupteur("Caméra qui réagit", () => CameraVitesse.Actif, v => CameraVitesse.Actif = v);
        AjouterInterrupteur("Vibration", () => VibrationVitesse.Actif, v => VibrationVitesse.Actif = v);
        AjouterInterrupteur("Voiture du joueur nette", () => VecteursVehicule.Actif, v => VecteursVehicule.Actif = v);
    }
}
