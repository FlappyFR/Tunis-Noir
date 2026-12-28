using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Une bouche d'égout (docs/METEO.md, partie 5) : cinq par quartier, numérotées de 0 à 4. Bouchée, elle retire 8 au drainage. Sans plaque et sous plus de 30 cm d'eau, elle est dangereuse :
/// un tourbillon, et la chaise qu'un voisin a plantée dedans, la signalent.
/// </summary>
public class BoucheEgout : MonoBehaviour
{
    [Range(0, 4)] public int numero;
    [Tooltip("Quelqu'un a pris la plaque.")] public bool sansPlaque;
    [Tooltip("Ce qui la bouche : montré quand elle est bouchée.")] public GameObject dechets;
    [Tooltip("La chaise plantée dedans : montrée quand l'eau cache le trou.")] public GameObject chaise;

    [Tooltip("Dans la seule rue du cortège : débouchée avant une visite officielle, et elle seule.")] public bool cortege;

    private static readonly List<BoucheEgout> toutes = new List<BoucheEgout>();
    public static IReadOnlyList<BoucheEgout> Toutes => toutes;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() => toutes.Clear();
    private void OnEnable() => toutes.Add(this);
    private void OnDisable() => toutes.Remove(this);

    public string Quartier { get; private set; }
    public bool Bouchee { get => Inondation.Bouchee(Quartier, numero); set => Inondation.Boucher(Quartier, numero, value); }
    /// <summary>Le trou est caché sous l'eau : on peut y mettre le pied.</summary>
    public bool Dangereuse { get; private set; }

    private float prochain, dernierPiege = -10f;
    private void Awake() => Quartier = global::Quartier.De(transform.position + Vector3.up);

    private void Update()
    {
        if (Time.time < prochain) return;
        prochain = Time.time + 0.2f;
        bool b = Meteo.Actif && Bouchee;
        if (b && cortege && ConsequencesMeteo.EnCours(SuiteMeteo.Visite, Quartier) && !OeilDuJoueur.Pres(transform.position, 15f)) Bouchee = b = false;
        if (dechets != null && dechets.activeSelf != b) dechets.SetActive(b);
        float eau = Inondation.Profondeur(transform.position);
        Dangereuse = sansPlaque && eau > 0.3f;
        if (chaise != null && chaise.activeSelf != Dangereuse) chaise.SetActive(Dangereuse);
        if (!Dangereuse) return;
        ZoneInondable.Onde(transform.position + Quaternion.Euler(0f, Time.time * 200f, 0f) * Vector3.forward * 0.25f, 0.22f);
        // Le pied dans le trou : il tombe en avant et se fait mal. Personne ne se noie
        var j = JoueurDansLaRue.Lire();
        if (!j.existe || j.enVoiture || j.racine == null || Time.time - dernierPiege < 4f) return;
        Vector3 e = transform.position - j.racine.position; e.y = 0f;
        if (e.sqrMagnitude > 0.45f * 0.45f || !j.racine.TryGetComponent<Desequilibre>(out var q)) return;
        dernierPiege = Time.time;
        if (q.Trebucher(j.racine.forward, 1f) && j.racine.TryGetComponent<Sante>(out var s)) s.RecevoirDegats(8f);
    }
}
