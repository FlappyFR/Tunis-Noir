using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// La physique avance 50 fois par seconde, l'écran plus souvent : sans rien, la voiture avance par à-coups et le flou clignote.
/// Juste avant le dessin de l'image, ce script montre tout ce que porte la voiture (et la caméra qui la suit) entre ses deux dernières places,
/// puis remet tout avant le moindre calcul. L'objet qui porte le Rigidbody n'est jamais touché : ni le réglage « Interpolate » d'Unity, ni une simple
/// réécriture de sa place ne laissent la conduite identique (mesuré par EssaisConduite).
/// Posé sur tous les véhicules par EnterableVehicle.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
[DisallowMultipleComponent]
public class AffichageFluide : MonoBehaviour
{
    public static bool Actif { get; set; } = true;

    private struct Piece { public Transform t; public Vector3 vraieP, montreeP; public Quaternion vraieR, montreeR; }

    private static readonly List<AffichageFluide> toutes = new List<AffichageFluide>();
    private static CarCamera suiveuse;

    private Rigidbody corps;
    private Vector3 avantP;
    private Quaternion avantR;
    private bool connue, aRefaire = true;
    private Piece[] pieces = new Piece[0];
    private int decalees;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Remettre() { Actif = true; toutes.Clear(); suiveuse = null; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Creer()
    {
        var o = new GameObject("Affichage fluide") { hideFlags = HideFlags.HideInHierarchy };
        DontDestroyOnLoad(o);
        o.AddComponent<Premier>();
        o.AddComponent<Dernier>();
    }

    private void Awake() => corps = GetComponent<Rigidbody>();
    private void OnEnable() => toutes.Add(this);
    private void OnDisable() { Rendre(); toutes.Remove(this); connue = false; }
    private void OnTransformChildrenChanged() => aRefaire = true;

    /// <summary>Avant un pas de physique : la place qu'on va quitter.</summary>
    private void Noter()
    {
        transform.GetPositionAndRotation(out avantP, out avantR);
        connue = true;
    }

    /// <summary>De la place calculée à la place montrée à cette image. Pour ce qui se dessine sur la voiture sans en être l'enfant (halos, lumières partagées).</summary>
    public Matrix4x4 Decalage => Actif && isActiveAndEnabled && Ecart(out var p, out var vers, out var tourne) ? Matrix4x4.TRS(vers - tourne * p, tourne, Vector3.one) : Matrix4x4.identity;

    private bool Ecart(out Vector3 p, out Vector3 vers, out Quaternion tourne)
    {
        (p, vers, tourne) = (default, default, Quaternion.identity);
        if (!connue || corps.isKinematic) return false;
        transform.GetPositionAndRotation(out p, out var r);
        float pas = Time.fixedDeltaTime, d = (p - avantP).magnitude;
        // À l'arrêt, ou déplacée d'un coup : rien à faire
        if ((d < 1e-4f && Quaternion.Angle(avantR, r) < 0.01f) || d > 0.5f + 2f * pas * corps.linearVelocity.magnitude) return false;
        float part = Mathf.Clamp01((Time.time - Time.fixedTime) / pas);
        tourne = Quaternion.Slerp(avantR, r, part) * Quaternion.Inverse(r);
        vers = Vector3.Lerp(avantP, p, part);
        return true;
    }

    private void Montrer()
    {
        if (!Ecart(out var p, out var vers, out var tourne)) return;
        if (aRefaire) Refaire();
        decalees = pieces.Length;
        for (int i = 0; i < pieces.Length; i++) if (pieces[i].t != null) Decaler(ref pieces[i], p, vers, tourne);
        // La caméra la suit : elle se décale avec elle, pour que la voiture reste immobile à l'image
        if (suiveuse == null) suiveuse = FindAnyObjectByType<CarCamera>(FindObjectsInactive.Include);
        if (suiveuse != null && suiveuse.enabled && suiveuse.Car != null && suiveuse.Car.gameObject == gameObject && !suiveuse.transform.IsChildOf(transform))
        {
            camera.t = suiveuse.transform;
            Decaler(ref camera, p, vers, tourne);
        }
    }
    private Piece camera;

    private static void Decaler(ref Piece x, Vector3 p, Vector3 vers, Quaternion tourne)
    {
        x.t.GetLocalPositionAndRotation(out x.vraieP, out x.vraieR);
        x.t.GetPositionAndRotation(out var q, out var s);
        x.t.SetPositionAndRotation(vers + tourne * (q - p), tourne * s);
        x.t.GetLocalPositionAndRotation(out x.montreeP, out x.montreeR);
    }

    // Tout ce qu'elle porte et qui se voit ou éclaire. Ce qui ne sert qu'à la physique reste en place.
    private void Refaire()
    {
        aRefaire = false;
        var l = new List<Piece>();
        foreach (Transform t in transform)
            if (t.GetComponentInChildren<WheelCollider>(true) == null && (t.GetComponentInChildren<Renderer>(true) != null || t.GetComponentInChildren<Light>(true) != null || t.GetComponentInChildren<Camera>(true) != null))
                l.Add(new Piece { t = t });
        pieces = l.ToArray();
    }

    private void Rendre()
    {
        for (int i = 0; i < decalees; i++) Rendre(ref pieces[i], transform);
        decalees = 0;
        Rendre(ref camera, null);
        camera.t = null;
    }

    private static void Rendre(ref Piece x, Transform parent)
    {
        if (x.t == null || (parent != null && x.t.parent != parent)) return; // détruite, ou plus à bord
        // Quelqu'un l'a déplacée entre-temps : sa place compte plus que la nôtre
        x.t.GetLocalPositionAndRotation(out var p, out var r);
        if (p.Equals(x.montreeP) && r.Equals(x.montreeR)) x.t.SetLocalPositionAndRotation(x.vraieP, x.vraieR);
    }

    /// <summary>Le premier script à chaque étape : tout est à sa vraie place avant le moindre calcul.</summary>
    [DefaultExecutionOrder(-32000)]
    private class Premier : MonoBehaviour
    {
        private void FixedUpdate() { foreach (var v in toutes) { v.Rendre(); v.Noter(); } }
        private void Update() { foreach (var v in toutes) v.Rendre(); }
    }

    /// <summary>Le dernier script avant le dessin.</summary>
    [DefaultExecutionOrder(32000)]
    private class Dernier : MonoBehaviour
    {
        private void LateUpdate() { if (Actif) foreach (var v in toutes) v.Montrer(); }
    }
}
