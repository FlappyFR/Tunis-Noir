using UnityEngine;

/// <summary>Le niveau de lumière (docs/LUMIERE.md, partie 11) : celui du joueur, ou choisi seul après vingt secondes de nuit jouées. Mesuré une seule fois, puis gardé.</summary>
[AddComponentMenu("")] // créé tout seul
public class ChoixDeQualite : MonoBehaviour
{
    public const float Duree = 20f;
    public static bool Actif { get; set; } = true;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() { Actif = true; Ips = 0f; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)] private static void Creer() => DontDestroyOnLoad(new GameObject("Choix de la qualité").AddComponent<ChoixDeQualite>().gameObject);
    /// <summary>Images par seconde de la mesure de nuit.</summary>
    public static float Ips { get; private set; }

    public static NiveauLumiere Choisir(bool rayons, float ips) => rayons && ips >= 60f ? NiveauLumiere.Haute : ips >= 45f ? NiveauLumiere.Moyenne : NiveauLumiere.Basse;

    private float temps; private int images;

    private void Update()
    {
        if (!Actif) return;
        var o = OptionsDuJoueur.Actuelles;
        if (o.qualiteLumiere > 0) { LumiereDuJeu.Choisir((NiveauLumiere)Mathf.Clamp(o.qualiteLumiere - 1, 0, 2)); return; }
        if (o.qualiteMesuree > 0) { LumiereDuJeu.Choisir((NiveauLumiere)Mathf.Clamp(o.qualiteMesuree - 1, 0, 2)); return; }
        if (!JourEtNuit.Actif || !JourEtNuit.FaitNuit || Time.timeScale <= 0f || !Application.isFocused || Time.unscaledDeltaTime > 0.25f) return;
        temps += Time.unscaledDeltaTime; images++;
        if (temps < Duree) return;
        // 59,5 : un écran à 60 images ne montre jamais tout à fait 60
        Ips = images / temps; o.qualiteMesuree = 1 + (int)Choisir(SystemInfo.supportsRayTracing, Ips >= 59.5f ? Mathf.Max(60f, Ips) : Ips);
    }
}
