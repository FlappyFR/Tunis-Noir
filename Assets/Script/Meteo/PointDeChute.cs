using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Une branche ou une enseigne mal fixée (docs/METEO.md, partie 2) : par grand vent, une ou deux tombent dans chaque quartier, et nulle part ailleurs. Elle grince 3 s avant.
/// Elle attend que personne ne soit dessous ; seul le joueur, prévenu, peut la recevoir. Quelqu'un la ramasse un jour plus tard, hors de vue. À poser sur l'objet lui-même.
/// </summary>
[DisallowMultipleComponent]
public class PointDeChute : MonoBehaviour
{
    public enum Phase { EnPlace, Grince, Tombe }
    public const float Avertissement = 3f, Degats = 15f, VentMinimum = 60f;
    private static readonly List<PointDeChute> tous = new List<PointDeChute>();
    public static IReadOnlyList<PointDeChute> Tous => tous;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() { tous.Clear(); prochain = 0f; }

    [Tooltip("En kilos.")] public float masse = 12f;
    public Phase Actuelle { get; private set; }
    /// <summary>Combien de temps elle a grincé avant de tomber, en secondes.</summary>
    public float Prevenu { get; private set; }

    private Vector3 place;
    private Quaternion pose;
    private double tombee;
    private float depuis;
    private bool touche;
    private Rigidbody corps;
    private readonly List<Collider> poses = new List<Collider>();
    private static float prochain;

    private void Awake() => (place, pose) = (transform.localPosition, transform.localRotation);
    private void OnEnable() => tous.Add(this);
    private void OnDisable() => tous.Remove(this);

    /// <summary>Celles qui tomberont aujourd'hui dans ce quartier : une ou deux, toujours les mêmes pour ce jour.</summary>
    public static bool Condamnee(PointDeChute p, int jour)
    {
        string q = Quartier.De(p.transform.position);
        int devant = 0; float r = p.Rang(jour);
        foreach (var x in tous) if (x != p && Quartier.De(x.transform.position) == q && x.Rang(jour) < r) devant++;
        return devant < 1 + Hasard.Entier("chutes " + q, 2, jour);
    }
    private float Rang(int jour) => Hasard.De("chute " + name, jour, Mathf.RoundToInt(place.x * 31f + place.z * 17f));

    /// <summary>Dans une grosse rafale, une fois par seconde au plus.</summary>
    internal static void Menacer(float force)
    {
        if (tous.Count == 0 || force < VentMinimum || Time.time < prochain) return;
        prochain = Time.time + 1f;
        foreach (var p in tous)
            // Pas toutes au premier coup de vent
            if (p.Actuelle == Phase.EnPlace && Hasard.De("coup " + p.name, (long)(HeureJeu.Total * 40d)) < 0.12f && Condamnee(p, HeureJeu.Jour)) { p.Grincer(); return; }
    }

    public void Grincer()
    {
        if (Actuelle != Phase.EnPlace) return;
        (Actuelle, depuis, touche) = (Phase.Grince, Time.time, false);
        SonsDuJeu.Jouer(SonsDeMeteo.ParDefaut.grincement, transform.position, 4f, 45f, 1f, transform, 0.9f, RangSon.Chocs);
    }

    private void Update()
    {
        switch (Actuelle)
        {
            case Phase.Grince:
                float t = Time.time - depuis;
                transform.localRotation = pose * Quaternion.Euler(Mathf.Sin(t * 23f) * (1f + t), 0f, Mathf.Sin(t * 17f) * (1f + 1.5f * t));
                if (t < Avertissement || QuelquUnDessous()) break;
                Prevenu = t;
                Tomber();
                break;
            case Phase.Tombe:
                if (corps != null && corps.IsSleeping()) Destroy(corps);
                if (HeureJeu.Total - tombee > 24d && !PedestrianSpawner.VuParLeJoueur(transform.position, transform)) Remettre();
                break;
        }
    }

    private bool QuelquUnDessous()
    {
        bool Pres(Vector3 p) { p -= transform.position; p.y = 0f; return p.sqrMagnitude < 4f; }
        foreach (var p in PedestrianAI.All) if (p != null && Pres(p.BodyPosition)) return true;
        foreach (var c in CorpsPNJ.Tous) if (c != null && Pres(c.transform.position)) return true;
        return false;
    }

    private void Tomber()
    {
        (Actuelle, tombee) = (Phase.Tombe, HeureJeu.Total);
        if (GetComponentInChildren<Collider>() == null)
            foreach (var f in GetComponentsInChildren<MeshFilter>()) { var b = f.gameObject.AddComponent<BoxCollider>(); poses.Add(b); }
        corps = gameObject.AddComponent<Rigidbody>();
        (corps.mass, corps.linearDamping, corps.angularDamping, corps.collisionDetectionMode) = (masse, 0.1f, 0.3f, CollisionDetectionMode.Continuous);
        corps.linearVelocity = VentMeteo.Souffle * 0.08f;
        corps.angularVelocity = Random.insideUnitSphere * 2f;
    }

    private void OnCollisionEnter(Collision c)
    {
        if (c.relativeVelocity.magnitude > 2f) SonsDuJeu.Jouer(SonsDeMeteo.ParDefaut.volet, c.GetContact(0).point, 4f, 50f, Mathf.Clamp01(c.relativeVelocity.magnitude / 7f), null, 0.75f, RangSon.Chocs);
        Toucher();
    }
    // Un personnage n'est pas toujours vu par la physique : on regarde aussi en chemin
    private void FixedUpdate() { if (corps != null && corps.linearVelocity.y < -2f) Toucher(); }
    private void Toucher()
    {
        var j = JoueurDansLaRue.Lire();
        if (touche || !j.existe || j.enVoiture || corps == null || (j.tete - transform.position).sqrMagnitude > 0.8f) return;
        touche = true;
        if (j.racine.TryGetComponent<Sante>(out var s)) s.RecevoirDegats(Mathf.Min(Degats, Mathf.Max(0f, s.PointsDeVie - 1f))); // elle ne tue pas
    }

    /// <summary>Remise en place tout de suite (essais, et le lendemain).</summary>
    public void Remettre()
    {
        if (corps != null) DestroyImmediate(corps);
        foreach (var b in poses) if (b != null) Destroy(b);
        poses.Clear();
        transform.SetLocalPositionAndRotation(place, pose);
        Actuelle = Phase.EnPlace;
    }
}
