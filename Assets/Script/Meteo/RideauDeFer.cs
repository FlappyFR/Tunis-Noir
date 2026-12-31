using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Le rideau d'une boutique (docs/METEO.md, partie 2). Il descend avant que le sable arrive, et remonte après. Électrique, il s'arrête là où il est pendant une coupure de courant.
/// À poser en haut de la vitrine, l'axe bleu vers la rue ; tablier : ce qui descend, son haut à l'origine.
/// </summary>
[DisallowMultipleComponent]
public class RideauDeFer : MonoBehaviour
{
    private static readonly List<RideauDeFer> tous = new List<RideauDeFer>();
    public static IReadOnlyList<RideauDeFer> Tous => tous;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() => tous.Clear();

    public Transform tablier;
    public bool electrique = true;
    /// <summary>Fermé pour une autre raison : la nuit, un commerçant absent (voir ConsequencesMeteo).</summary>
    public bool Impose { get; set; }
    /// <summary>L'eau l'a tordu : il pend de travers et ne ferme plus jusqu'en bas.</summary>
    public bool Tordu { get => tordu; set { if (tordu == value) return; tordu = value; Poser(); } }
    private bool tordu;
    /// <summary>0 : levé, 1 : baissé.</summary>
    public float Baisse { get; private set; }

    private float hauteur, prochain, retard = -1f;
    private bool voulu;
    private void Awake() { if (tablier != null) hauteur = tablier.localScale.y; Poser(); }
    private void OnEnable() => tous.Add(this);
    private void OnDisable() => tous.Remove(this);

    private void Update()
    {
        if (Time.time >= prochain)
        {
            prochain = Time.time + 0.5f;
            bool v = Impose || Meteo.Actif && VentMeteo.SableArrive;
            if (v != voulu) { voulu = v; retard = Time.time + (Impose ? 0.05f : 1f) * Hasard.De(name, Mathf.RoundToInt(transform.position.x * 10f), Mathf.RoundToInt(transform.position.z * 10f)) * 20f; } // chacun à son heure
        }
        float but = voulu ? tordu ? 0.88f : 1f : CaniculeMeteo.MiClos ? 0.5f : 0f; // à demi baissé contre la chaleur
        if (Baisse == but || Time.time < retard || electrique && ReseauElectrique.Coupe(transform.position)) return;
        if (Baisse is 0f or 0.5f or 0.88f or 1f) SonsDuJeu.Jouer(SonsDeMeteo.ParDefaut.rideau, transform.position, 3f, 40f, 0.8f, null, 1f, RangSon.Autres);
        Baisse = Mathf.MoveTowards(Baisse, but, Time.deltaTime / 3.5f);
        Poser();
    }
    private void Poser()
    {
        if (tablier == null) return;
        var t = tablier.localScale; t.y = Mathf.Max(0.02f, hauteur * Baisse); tablier.localScale = t;
        tablier.localPosition = new Vector3(tablier.localPosition.x, -t.y * 0.5f, tablier.localPosition.z);
        tablier.localRotation = tordu ? Quaternion.Euler(1.5f, 0f, 3.2f) : Quaternion.identity;
    }
}
