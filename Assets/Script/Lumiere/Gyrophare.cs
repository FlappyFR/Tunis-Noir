using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// La lumière bleue d'un véhicule de police (docs/LUMIERE.md, partie 6) : un tour par seconde, 25 m, vue sur les façades avant la voiture. À poser sur le toit du véhicule.
/// Aucune police n'existe encore : celui qui l'allumera attend SireneARetard avant de lancer la sirène. Il ne ment jamais : pas de véhicule, pas de lueur.
/// </summary>
[DisallowMultipleComponent]
public class Gyrophare : MonoBehaviour
{
    public const float Portee = 25f, Tours = 1f, Avance = 3f;
    public const int Vrais = 2;
    /// <summary>Allumé ou éteint. Pour une arrivée discrète, il reste éteint.</summary>
    public static event Action<Gyrophare, bool> Change;
    /// <summary>Trois secondes après la lumière : la sirène peut commencer.</summary>
    public static event Action<Gyrophare> SireneARetard;
    public static readonly List<Gyrophare> Allumes = new List<Gyrophare>();
    private static readonly Light[] vraies = new Light[Vrais];
    private static int image;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() { Change = null; SireneARetard = null; Allumes.Clear(); Array.Clear(vraies, 0, Vrais); image = -1; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Creer()
    {
        var o = new GameObject("Gyrophares"); DontDestroyOnLoad(o);
        for (int i = 0; i < Vrais; i++) { var l = vraies[i] = GestionnaireLampes.Prioritaire("Gyrophare " + (i + 1), o.transform); (l.type, l.range, l.spotAngle, l.innerSpotAngle, l.color) = (LightType.Spot, Portee, 70f, 20f, new Color(0.08f, 0.25f, 1f)); }
    }

    [Tooltip("Force de la lumière sur les façades.")] public float force = 60f;
    private float depuis = -1f;
    private bool sirene;
    public bool Allume => depuis >= 0f;
    public static int Reels { get { int n = 0; foreach (var l in vraies) if (l != null && l.enabled) n++; return n; } }

    public void Allumer(bool oui)
    {
        if (oui == Allume) return;
        depuis = oui ? Time.time : -1f; sirene = false;
        if (oui) Allumes.Add(this); else { Allumes.Remove(this); if (Allumes.Count == 0) foreach (var l in vraies) if (l != null) l.enabled = false; }
        Change?.Invoke(this, oui);
    }
    private void OnDisable() => Allumer(false);

    private void LateUpdate()
    {
        if (!Allume) return;
        if (!sirene && Time.time - depuis >= Avance) { sirene = true; SireneARetard?.Invoke(this); }
        float angle = OptionsDuJoueur.Actuelles.lumieresFixes ? 0f : Mathf.Repeat((Time.time - depuis) * 360f * Tours, 360f);
        HalosFeux.Ajouter(transform.position, Quaternion.Euler(0f, angle, 0f) * Vector3.forward, new Color(0.1f, 0.3f, 1f) * 3f, 0.5f, -1f);
        if (image == Time.frameCount) return;
        image = Time.frameCount;
        // Les deux plus proches éclairent vraiment
        var cam = OeilDuJoueur.Camera; if (cam == null) return;
        Vector3 o = cam.transform.position;
        Allumes.Sort((a, b) => (a.transform.position - o).sqrMagnitude.CompareTo((b.transform.position - o).sqrMagnitude));
        for (int i = 0; i < Vrais; i++)
        {
            var l = vraies[i]; bool oui = i < Allumes.Count; l.enabled = oui;
            if (!oui) continue;
            var g = Allumes[i];
            l.transform.SetPositionAndRotation(g.transform.position, Quaternion.Euler(-4f, OptionsDuJoueur.Actuelles.lumieresFixes ? 0f : Mathf.Repeat((Time.time - g.depuis) * 360f * Tours, 360f), 0f));
            l.intensity = g.force;
        }
    }
}
