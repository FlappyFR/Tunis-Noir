using System.Collections.Generic;
using UnityEngine;

/// <summary>Le côté à l'ombre d'une rue (docs/LUMIERE.md, partie 9) : cinq rayons par trottoir toutes les dix minutes de jeu, un résultat partagé par tous. À poser au milieu de la chaussée, l'avant le long de la rue.</summary>
[DisallowMultipleComponent]
public class OmbreTrottoir : MonoBehaviour
{
    public const int Points = 5; public const float Chaud = 30f, Froid = 14f, Gain = 0.4f;
    public float longueur = 60f;
    [Tooltip("Du milieu de la rue au milieu du trottoir, en mètres.")] public float ecart = 5f;
    public static readonly List<OmbreTrottoir> Toutes = new List<OmbreTrottoir>();
    public static bool Actif { get; set; } = true;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() { Toutes.Clear(); Actif = true; }
    /// <summary>Part à l'ombre du trottoir de gauche (0) et de droite (1).</summary>
    public readonly float[] Ombre = new float[2];
    private double fait = double.NegativeInfinity;
    private void OnEnable() => Toutes.Add(this);
    private void OnDisable() => Toutes.Remove(this);

    private void Mesurer()
    {
        if (System.Math.Abs(HeureJeu.Total - fait) < 10d / 60d) return;
        fait = HeureJeu.Total; Ombre[0] = Ombre[1] = 0f;
        var s = RenderSettings.sun; if (s == null || Eclairement.Soleil <= 0f) return;
        for (int c = 0; c < 2; c++) for (int i = 0; i < Points; i++)
            if (Physics.Raycast(transform.TransformPoint((c * 2 - 1) * ecart, 1.2f, longueur * ((i + 0.5f) / Points - 0.5f)), -s.transform.forward, 200f, ~0 & ~(1 << 2), QueryTriggerInteraction.Ignore)) Ombre[c] += 1f / Points;
    }

    /// <summary>Là où il va : du même côté, ou en face s'il y gagne assez d'ombre quand il fait chaud, ou de soleil quand il fait froid.</summary>
    public static Vector3 Choisir(Vector3 ou, Vector3 ici)
    {
        if (!Actif || Toutes.Count == 0 || !Eclairement.EnMarche || !Meteo.Actif) return ou;
        float t = Meteo.Etat.temperature; if (t <= Chaud && t >= Froid) return ou;
        foreach (var r in Toutes)
        {
            Vector3 l = r.transform.InverseTransformPoint(ou); if (Mathf.Abs(l.z) > r.longueur * 0.5f || Mathf.Abs(l.x) < r.ecart - 3f || Mathf.Abs(l.x) > r.ecart + 3f) continue;
            r.Mesurer(); int c = l.x > 0f ? 1 : 0; float gain = (r.Ombre[1 - c] - r.Ombre[c]) * (t > Chaud ? 1f : -1f);
            if (gain < Gain) return ou;
            // La traversée ne doit pas trop allonger son chemin
            l.x = -l.x; Vector3 enFace = r.transform.TransformPoint(l);
            return (enFace - ici).magnitude < (ou - ici).magnitude * 1.5f + r.ecart * 2f ? enFace : ou;
        }
        return ou;
    }
}
