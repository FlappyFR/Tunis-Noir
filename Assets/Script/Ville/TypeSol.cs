using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Ce qu'on entend et ce qu'on sent sur un sol (docs/TERRAIN.md, « Sentir le sol ») : le bruit des pas et la vibration de la manette.
/// Jamais l'adhérence : seul EffetsMeteoConduite en a le droit.
/// </summary>
[CreateAssetMenu(menuName = "Tunis Noir/Type de sol")]
public class TypeSol : ScriptableObject
{
    [Tooltip("Les sols de la ville qui se sentent comme ça.")] public string[] sols = new string[0];
    [Header("Les pas")]
    [Tooltip("Volume des pas, par rapport au bitume.")] [Range(0f, 2f)] public float volume = 1f;
    [Tooltip("Hauteur du son : plus bas sur le sable, plus clair sur le carrelage.")] [Range(0.5f, 1.6f)] public float hauteur = 1f;
    [Tooltip("Son propre à ce sol. Vide : le pas ordinaire, avec le volume et la hauteur ci-dessus.")] public SonVarie son = new SonVarie();
    [Header("La manette, en voiture")]
    [Tooltip("Force envoyée à la manette, à 40 km/h.")] [Range(0f, 0.5f)] public float vibration = 0.02f;
    [Tooltip("0 : irrégulier. 1 : une secousse à chaque joint.")] [Range(0f, 1f)] public float regulier;
    [Tooltip("Distance entre deux joints, en mètres.")] [Min(0.1f)] public float joints = 1f;

    private static Dictionary<string, TypeSol> tous;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() { tous = null; }
    public static TypeSol De(string sol)
    {
        if (tous == null) { tous = new Dictionary<string, TypeSol>(); foreach (var t in Resources.LoadAll<TypeSol>("Sols")) foreach (var n in t.sols) tous[n] = t; } return sol != null && tous.TryGetValue(sol, out var r) ? r : null;
    }
    /// <summary>Le sol sous ce point, ou rien hors de la ville : tout reste alors comme avant.</summary>
    public static TypeSol Sous(Vector3 p)
    {
        int n = Physics.RaycastNonAlloc(p + Vector3.up * 0.5f, Vector3.down, touches, 2.5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore); float pres = float.MaxValue; TypeSol r = null; // la voiture ou le corps au-dessus ne comptent pas
        for (int i = 0; i < n; i++) if (touches[i].distance < pres && touches[i].collider.TryGetComponent<SolDeVille>(out var s)) { pres = touches[i].distance; r = De(s.genre); } return r;
    }
    private static readonly RaycastHit[] touches = new RaycastHit[8];

    /// <summary>La secousse de la route à cet instant, de 0 à 1. chemin : distance parcourue, en mètres.</summary>
    public float Secousse(float chemin, float kmh)
    {
        if (kmh < 3f) return 0f; float vite = Mathf.Lerp(0.35f, 1.6f, Mathf.InverseLerp(3f, 100f, kmh)), f = Mathf.Repeat(chemin / joints, 1f), joint = Mathf.Exp(-f * f * 60f) + Mathf.Exp(-(1f - f) * (1f - f) * 60f), grain = Mathf.PerlinNoise(chemin * 0.9f, 3.7f); return vibration * vite * Mathf.Lerp(grain * grain * 1.6f, joint, regulier);
    }
}
