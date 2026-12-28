using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Une boutique qui peut prendre l'eau (docs/METEO.md, partie 7). Plus de 25 cm dedans : elle perd son stock et ferme un jour, rideau tordu. À poser sur le seuil, à la hauteur du sol de la boutique.
/// </summary>
[DisallowMultipleComponent]
public class Commerce : MonoBehaviour
{
    private static readonly List<Commerce> tous = new List<Commerce>();
    public static IReadOnlyList<Commerce> Tous => tous;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() => tous.Clear();

    [Tooltip("Identifiant dans la sauvegarde. Vide : le nom de l'objet.")] [SerializeField] private string cle = "";
    public RideauDeFer rideau;
    [Tooltip("Le stock : disparaît quand l'eau l'a pris, revient à la réouverture.")] public GameObject[] stock = new GameObject[0];
    [Tooltip("Celui qui vend ici. Fermé, il ne vend plus rien.")] public Reconnaissance vendeur;

    public string Cle => cle != "" ? cle : name;
    public string Quartier { get; private set; }
    public bool Ferme { get; private set; }
    private float prochain;
    private ZoneInondable zone;

    private void Awake() => Quartier = global::Quartier.De(transform.position + Vector3.up);
    private void OnEnable() => tous.Add(this);
    private void OnDisable() => tous.Remove(this);

    /// <summary>Hauteur d'eau dans la boutique, en cm, quand il y en a tant au point le plus bas du quartier.</summary>
    public float EauDedans(float eauDuQuartier)
    {
        if (zone == null) foreach (var z in ZoneInondable.Toutes) if (z.Quartier == Quartier && z.Couvre(transform.position)) zone = z;
        return zone == null ? 0f : Mathf.Max(0f, eauDuQuartier * zone.part - (transform.position.y - zone.Fond) * 100f);
    }

    private void Update()
    {
        if (Time.time < prochain) return;
        prochain = Time.time + 0.5f;
        bool f = ConsequencesMeteo.Ferme(Cle);
        if (f == Ferme) return;
        // Le stock ne revient pas sous les yeux du joueur
        if (!f && OeilDuJoueur.Pres(transform.position, 12f)) return;
        Ferme = f;
        foreach (var s in stock) if (s != null) s.SetActive(!f);
        if (rideau != null) (rideau.Impose, rideau.Tordu) = (f, f);
        if (vendeur != null) vendeur.Proposer(f ? "" : null);
    }
}
