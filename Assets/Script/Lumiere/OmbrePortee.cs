using System;
using UnityEngine;

/// <summary>
/// Où tombe l'ombre du joueur, et qui la voit (docs/LUMIERE.md, partie 9). Un seul calcul, partagé par tous les gardes. L'ombre dit que quelqu'un est là, jamais qui.
/// </summary>
public static class OmbrePortee
{
    public const float Minimum = 2.5f, VueDuGarde = 15f; public const int RuePassante = 4;
    /// <summary>L'ombre existe, elle est assez longue pour trahir.</summary>
    public static bool Existe { get; private set; }
    public static Vector3 Tete { get; private set; }
    public static Vector3 Bassin { get; private set; }
    /// <summary>Des pieds à l'ombre de la tête, en mètres.</summary>
    public static float Longueur { get; private set; }
    /// <summary>Un garde vient de la remarquer, ici. Aucune identification.</summary>
    public static event Action<GameObject, Vector3> Remarquee;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() { Remarquee = null; Effacer(); }
    internal static void Effacer() { Existe = false; Longueur = 0f; }
    internal static void Annoncer(GameObject qui, Vector3 ou) => Remarquee?.Invoke(qui, ou);

    internal static void Calculer(in JoueurDansLaRue j, Vector3 versLeSoleil, float partSoleil, LumiereDeNuit.Lampe lampe)
    {
        Effacer();
        if (j.enVoiture) return;
        Vector3 pied = j.racine.position, tete = j.racine.TryGetComponent<MoteurDeplacement>(out var m) ? pied + Vector3.up * m.Hauteur : j.tete, bassin = Vector3.Lerp(pied, tete, 0.55f), sens;
        if (partSoleil > 0.5f) sens = -versLeSoleil;
        else if (lampe != null && Eclairement.Soleil <= 0f && Vector3.Distance(lampe.Place, tete) < 6f) sens = (tete - lampe.Place).normalized;
        else return;
        if (!Toucher(tete, sens, j.racine, out var a) || !Toucher(bassin, sens, j.racine, out var b)) return;
        (Tete, Bassin) = (a, b); Longueur = Vector3.ProjectOnPlane(a - pied, Vector3.up).magnitude; Existe = Longueur >= Minimum;
    }

    private static readonly RaycastHit[] touches = new RaycastHit[12];
    private static bool Toucher(Vector3 de, Vector3 sens, Transform joueur, out Vector3 ou)
    {
        int n = Physics.RaycastNonAlloc(de, sens, touches, 40f, ~0, QueryTriggerInteraction.Ignore); float pres = float.MaxValue; ou = default;
        for (int i = 0; i < n; i++) if (touches[i].distance < pres && !touches[i].transform.IsChildOf(joueur) && touches[i].collider is not CharacterController) { pres = touches[i].distance; ou = touches[i].point + touches[i].normal * 0.06f; }
        return pres < float.MaxValue;
    }

    /// <summary>Ces yeux voient l'ombre, mais pas le joueur.</summary>
    public static bool VuePar(Vector3 oeil, Vector3 regard, Transform lui, Transform joueur, Vector3 teteDuJoueur)
    {
        if (!Existe) return false;
        bool ombre = VoitLe(oeil, regard, Tete, lui, joueur) || VoitLe(oeil, regard, Bassin, lui, joueur);
        return ombre && !VoitLe(oeil, regard, teteDuJoueur, lui, joueur);
    }
    private static bool VoitLe(Vector3 oeil, Vector3 regard, Vector3 p, Transform lui, Transform joueur)
    {
        Vector3 d = p - oeil; float m = d.magnitude;
        if (m > VueDuGarde || Vector3.Angle(Vector3.ProjectOnPlane(regard, Vector3.up), Vector3.ProjectOnPlane(d, Vector3.up)) > 65f) return false;
        int n = Physics.RaycastNonAlloc(oeil, d / m, touches, Mathf.Max(0.01f, m - 0.1f), ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++) if (!touches[i].transform.IsChildOf(lui) && !touches[i].transform.IsChildOf(joueur)) return false;
        return true;
    }
}
