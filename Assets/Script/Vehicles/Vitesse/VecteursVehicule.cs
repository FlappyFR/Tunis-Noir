using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Dit au flou comment chaque morceau du véhicule bouge : la voiture où est le joueur, et tout ce qu'elle porte, reste nette ;
/// les autres ont leur propre mouvement.
/// Posé sur tous les véhicules par EnterableVehicle.
/// </summary>
[DisallowMultipleComponent]
public class VecteursVehicule : MonoBehaviour
{
    /// <summary>Coupé : aucun véhicule n'est changé, celui du joueur devient flou comme le reste.</summary>
    public static bool Actif { get; set; } = true;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Remettre() => Actif = true;

    private readonly Dictionary<Renderer, (MotionVectorGenerationMode mode, bool peau)> avant = new Dictionary<Renderer, (MotionVectorGenerationMode, bool)>();
    private static readonly List<Renderer> dedans = new List<Renderer>();
    private static readonly List<Renderer> partis = new List<Renderer>();
    private float prochain;
    private bool aRefaire;

    /// <summary>Le joueur est dedans : tout reste net.</summary>
    public bool Nette { get; private set; }

    private void OnDisable() => Rendre();
    private void OnTransformChildrenChanged() => aRefaire = true;

    /// <summary>À appeler à chaque image par la caméra du joueur.</summary>
    public void Tenir(bool nette)
    {
        nette &= Actif;
        if (nette == Nette && !(nette && (aRefaire || Time.unscaledTime >= prochain))) return;
        Nette = nette;
        aRefaire = false;
        prochain = Time.unscaledTime + 1f; // une arme sortie, un téléphone posé sur son support
        if (!nette) { Rendre(); return; }
        GetComponentsInChildren(true, dedans);
        foreach (var r in dedans)
        {
            if (r is ParticleSystemRenderer || avant.ContainsKey(r)) continue;
            var peau = r as SkinnedMeshRenderer;
            avant[r] = (r.motionVectorGenerationMode, peau != null && peau.skinnedMotionVectors);
            r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            if (peau != null) peau.skinnedMotionVectors = false;
        }
        dedans.Clear();
        // Ce qui n'est plus à bord : pièce arrachée, passager descendu
        foreach (var r in avant.Keys) if (r == null || !r.transform.IsChildOf(transform)) partis.Add(r);
        foreach (var r in partis) Rendre(r);
        partis.Clear();
    }

    private void Rendre(Renderer r)
    {
        if (r != null)
        {
            r.motionVectorGenerationMode = avant[r].mode;
            if (r is SkinnedMeshRenderer peau) peau.skinnedMotionVectors = avant[r].peau;
        }
        avant.Remove(r);
    }

    private void Rendre()
    {
        Nette = false;
        foreach (var p in avant)
        {
            if (p.Key == null) continue;
            p.Key.motionVectorGenerationMode = p.Value.mode;
            if (p.Key is SkinnedMeshRenderer peau) peau.skinnedMotionVectors = p.Value.peau;
        }
        avant.Clear();
    }
}
