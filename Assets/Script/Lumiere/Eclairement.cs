using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;

/// <summary>
/// À quel point le joueur est éclairé, de 0 (noir) à 1 (plein jour), cinq fois par seconde, avec sept rayons (docs/LUMIERE.md, partie 9). Sert à la reconnaissance, aux témoins, aux gardes, à l'éblouissement et à OmbrePortee.
/// </summary>
[DefaultExecutionOrder(190)] // après les lampes
[AddComponentMenu("")] // créé tout seul
public class Eclairement : MonoBehaviour
{
    public const int Rayons = 7; private const int Lampes = 4, Touches = 6;
    public static bool Actif { get; set; } = true;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() { Actif = true; Valeur = 1f; PartSoleil = 0f; Mesure = null; Tir = 0; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)] private static void Creer() => DontDestroyOnLoad(new GameObject("Éclairement").AddComponent<Eclairement>().gameObject);

    public static float Valeur { get; private set; } = 1f;
    public static float PartSoleil { get; private set; }
    /// <summary>Une mesure vient d'être faite.</summary>
    public static event Action Mesure;
    /// <summary>Rayons lancés depuis le début (essais).</summary>
    public static int Tir { get; private set; }

    /// <summary>La mesure remplace la division par deux de la nuit. Sans cycle du jour, l'ancienne règle reste.</summary>
    public static bool EnMarche => Actif && JourEtNuit.Actif && JourEtNuit.DeLaScene != null;
    /// <summary>Multiplie la distance où l'on reconnaît le joueur : de 0,4 dans le noir à 1 au soleil.</summary>
    public static float Facteur => EnMarche ? De(Valeur) : Reconnaissance.FaitNuit ? 0.5f : 1f;
    public static float De(float eclairement) => 0.4f + 0.6f * Mathf.Clamp01(eclairement);
    /// <summary>Jusqu'où un garde voit le joueur, pour une distance donnée en plein jour. Une lampe de téléphone allumée se voit à 40 m.</summary>
    public static float VueDUnGarde(float distance) => (LampeAllumee ? Mathf.Max(40f, distance) : distance * Facteur) * SensMeteo.Vue;
    private static bool LampeAllumee { get { var j = JoueurDansLaRue.Lire(); return j.existe && !j.enVoiture && j.racine.TryGetComponent<Lampe>(out var l) && l.Lumiere != null && l.Lumiere.isActiveAndEnabled; } }

    /// <summary>Ce que donne le ciel seul : 0,5 en plein jour, 0,05 la nuit, 15 % dans une pièce.</summary>
    public static float Ambiance(Vector3 p) => Mathf.Lerp(CielMeteo.Nuit, 0.5f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-7f, 12f, JourEtNuit.DeLaScene != null ? JourEtNuit.DeLaScene.Hauteur : 45f))) * Mathf.Lerp(1f, ZoneInterieure.Ambiance, ZoneInterieure.De(p));
    /// <summary>La force du soleil divisée par deux ; 0 la nuit.</summary>
    public static float Soleil { get { var j = JourEtNuit.DeLaScene; return j == null || j.Hauteur <= -1f ? 0f : Astres.Force(j.Hauteur) * CielMeteo.Direct * CielMeteo.Passe * 0.5f; } }
    public static float Lampe_(float force, float distance, float portee) { float x = 1f - distance / portee; return x <= 0f ? 0f : force * x * x; }

    /// <summary>Pour quelqu'un d'autre : sans rayon vers les lampes. auSoleil : le soleil le touche.</summary>
    public static float Chez(Vector3 p, bool auSoleil)
    {
        float v = Ambiance(p) + (auSoleil ? Soleil : 0f);
        foreach (var l in GestionnaireLampes.LesMieuxNotees) if (l.zone == null || l.zone.Ouverte || l.zone.Dedans(p)) v += Lampe_(l.Force, Vector3.Distance(l.Place, p), l.Portee);
        return Mathf.Min(1f, v);
    }

    private NativeArray<RaycastCommand> ordres; private NativeArray<RaycastHit> reponses;
    private readonly float[] apports = new float[Lampes];
    private readonly LumiereDeNuit.Lampe[] choisies = new LumiereDeNuit.Lampe[Lampes];
    private float prochain;

    private void Awake() { ordres = new NativeArray<RaycastCommand>(Rayons, Allocator.Persistent); reponses = new NativeArray<RaycastHit>(Rayons * Touches, Allocator.Persistent); }
    private void OnDestroy() { ordres.Dispose(); reponses.Dispose(); }

    private void LateUpdate()
    {
        if (Time.time < prochain) return;
        prochain = Time.time + 0.2f;
        if (!EnMarche) { Valeur = 1f; PartSoleil = 0f; OmbrePortee.Effacer(); return; }
        var j = JoueurDansLaRue.Lire();
        if (!j.existe) return;
        Vector3 pied = j.racine.position, tete = j.tete, torse = Vector3.Lerp(pied, tete, 0.7f), genou = Vector3.Lerp(pied, tete, 0.28f);
        var astre = RenderSettings.sun; float force = Soleil; Vector3 vers = astre != null ? -astre.transform.forward : Vector3.up;
        var q = new QueryParameters(~0, false, QueryTriggerInteraction.Ignore, false); var rien = new RaycastCommand(pied, Vector3.up, q, 0f); int lances = 0;
        for (int i = 0; i < 3; i++) if (force > 0f) { ordres[i] = new RaycastCommand(i == 0 ? tete : i == 1 ? torse : genou, vers, q, 300f); lances++; } else ordres[i] = rien;
        // Les quatre vraies lampes qui l'éclairent le plus
        Array.Clear(apports, 0, Lampes); Array.Clear(choisies, 0, Lampes);
        foreach (var l in GestionnaireLampes.LesMieuxNotees)
        {
            float a = Lampe_(l.Force, Vector3.Distance(l.Place, torse), l.Portee); if (a <= 0f) continue;
            int pire = 0; for (int k = 1; k < Lampes; k++) if (apports[k] < apports[pire]) pire = k;
            if (a > apports[pire]) (apports[pire], choisies[pire]) = (a, l);
        }
        for (int k = 0; k < Lampes; k++) { if (choisies[k] == null) { ordres[3 + k] = rien; continue; } Vector3 d = choisies[k].Place - torse; float m = d.magnitude; ordres[3 + k] = new RaycastCommand(torse, d / m, q, Mathf.Max(0.01f, m - 0.35f)); lances++; }
        RaycastCommand.ScheduleBatch(ordres, reponses, 2, Touches).Complete(); Tir += lances;
        int libres = 0; for (int i = 0; i < 3; i++) if (force > 0f && Libre(i, j)) libres++;
        PartSoleil = libres / 3f;
        float v = Ambiance(torse) + force * PartSoleil; float forte = 0f; LumiereDeNuit.Lampe laPlusForte = null;
        for (int k = 0; k < Lampes; k++) if (choisies[k] != null && Libre(3 + k, j)) { v += apports[k]; if (apports[k] > forte) (forte, laPlusForte) = (apports[k], choisies[k]); }
        if (j.enVoiture) v = Mathf.Max(v, 0.05f);
        Valeur = Mathf.Min(1f, v);
        OmbrePortee.Calculer(j, vers, PartSoleil, laPlusForte);
        Array.Clear(choisies, 0, Lampes);
        Mesure?.Invoke();
    }

    // Lui-même et sa voiture ne le cachent pas
    private bool Libre(int i, in JoueurDansLaRue j)
    {
        for (int k = 0; k < Touches; k++)
        {
            var c = reponses[i * Touches + k].collider; if (c == null) break;
            if (c.transform.IsChildOf(j.racine) || j.vehicule != null && c.transform.IsChildOf(j.vehicule)) continue;
            return false;
        }
        return true;
    }
}
