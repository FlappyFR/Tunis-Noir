using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Les reflets (docs/LUMIERE.md, partie 5) : des sondes fixes, refaites une à la fois quand le moment de la journée change, et une sonde qui suit la voiture du joueur, une face par image.
/// Les reflets dans l'image attendent Unity 6.7.
/// </summary>
[AddComponentMenu("")] // créé tout seul
public class SondesDeReflet : MonoBehaviour
{
    public static bool Fixes { get; set; } = true;
    public static bool Voiture { get; set; } = true;
    private static SondesDeReflet instance;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() { instance = null; Fixes = Voiture = true; SondeFixe.Toutes.Clear(); Faites = ImagesDeLaVoiture = 0; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)] private static void Creer() { instance = new GameObject("Reflets").AddComponent<SondesDeReflet>(); DontDestroyOnLoad(instance.gameObject); }

    /// <summary>Sondes fixes refaites depuis le début, et celle qui est en cours (essais).</summary>
    public static int Faites { get; private set; }
    public static bool SondeVoitureActive => instance != null && instance.mobile != null && instance.mobile.enabled;

    /// <summary>Reflets complets de la voiture depuis le début (essais).</summary>
    public static int ImagesDeLaVoiture { get; private set; }

    private SondeFixe enCours;
    private int rendu, renduMobile = -1;
    private float prochain;
    private ReflectionProbe mobile;

    private void LateUpdate()
    {
        SuivreLaVoiture();
        if (!Fixes) return;
        if (enCours != null)
        {
            if (enCours.Sonde != null && !enCours.Sonde.IsFinishedRendering(rendu)) return;
            enCours = null; Faites++;
        }
        if (Time.unscaledTime < prochain) return;
        prochain = Time.unscaledTime + 0.25f;
        var cam = OeilDuJoueur.Camera; if (cam == null) return;
        int moment = Moment(); float mieux = 200f * 200f; SondeFixe choisie = null;
        foreach (var s in SondeFixe.Toutes) { float d = (s.transform.position - cam.transform.position).sqrMagnitude; if (s.moment != moment && d < mieux) (mieux, choisie) = (d, s); }
        if (choisie == null) return;
        choisie.moment = moment; enCours = choisie; rendu = choisie.Sonde.RenderProbe();
    }

    /// <summary>Change quand il faut refaire les reflets : le soleil a tourné, la nuit est tombée, le temps ou les lampes ont changé.</summary>
    private static int Moment()
    {
        float h = JourEtNuit.Actif && JourEtNuit.DeLaScene != null ? JourEtNuit.DeLaScene.Hauteur : 45f;
        int soleil = h > 40f ? 6 : h > 20f ? 5 : h > 8f ? 4 : h > 1f ? 3 : h > -4f ? 2 : 1;
        return soleil * 2 + (HeureJeu.Heure < 12f ? 0 : 1) + (Meteo.Actif ? (int)Meteo.Etat.ciel + 1 : 0) * 100;
    }

    private void SuivreLaVoiture()
    {
        var f = FeuxVehicule.DuJoueur;
        bool oui = Voiture && OptionsDuJoueur.Actuelles.reflets && LumiereDuJeu.Qualite.sondeDeLaVoiture && f != null && f.AuVolant;
        if (mobile == null)
        {
            if (!oui) return;
            mobile = new GameObject("Reflet de la voiture").AddComponent<ReflectionProbe>();
            mobile.transform.SetParent(transform, false);
            Preparer(mobile, new Vector3(9f, 5f, 9f), 128); mobile.farClipPlane = 60f; mobile.importance = 5; mobile.blendDistance = 0.5f;
        }
        if (mobile.enabled != oui) { mobile.enabled = oui; renduMobile = -1; }
        if (!oui) return;
        // Au-dessus du toit : la voiture ne se reflète pas elle-même
        mobile.transform.position = f.transform.position + Vector3.up * 1.9f;
        if (renduMobile >= 0 && mobile.IsFinishedRendering(renduMobile)) { ImagesDeLaVoiture++; renduMobile = -1; }
        if (renduMobile < 0) renduMobile = mobile.RenderProbe();
    }

    internal static void Preparer(ReflectionProbe s, Vector3 taille, int cote)
    {
        (s.mode, s.refreshMode, s.timeSlicingMode) = (ReflectionProbeMode.Realtime, ReflectionProbeRefreshMode.ViaScripting, ReflectionProbeTimeSlicingMode.IndividualFaces);
        (s.resolution, s.size, s.shadowDistance, s.hdr, s.nearClipPlane, s.clearFlags) = (cote, taille, 0f, true, 0.15f, ReflectionProbeClearFlags.Skybox);
        s.cullingMask &= ~(1 << Etoiles.Couche); // le soleil, la lune et les étoiles sont déjà dans la lumière : jamais comptés deux fois
    }
}
