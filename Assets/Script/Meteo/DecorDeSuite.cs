using UnityEngine;

/// <summary>
/// Un bout de décor qui n'existe que dans les suites d'un temps (docs/METEO.md, partie 7) : meubles mis à sécher, tas de sable, trottoir repeint avant une visite, « bientôt ici » sur une boutique rachetée.
/// Ses enfants apparaissent et disparaissent, jamais sous les yeux du joueur.
/// </summary>
[DisallowMultipleComponent]
public class DecorDeSuite : MonoBehaviour
{
    public SuiteMeteo quoi;
    [Tooltip("Seulement si l'eau est montée ici : ailleurs, un simple orage suffit.")] public bool apresUneCrue;
    public bool Montre { get; private set; }
    private string quartier;
    private float prochain;

    private void Awake() { quartier = Quartier.De(transform.position + Vector3.up); Appliquer(false); }
    private void Update()
    {
        if (Time.time < prochain) return;
        prochain = Time.time + 1f;
        bool oui = apresUneCrue ? ConsequencesMeteo.D.suites.Exists(s => s.quoi == quoi && s.quartier == quartier) && ConsequencesMeteo.EnCours(quoi, quartier) : ConsequencesMeteo.EnCours(quoi, quartier);
        if (oui == Montre || OeilDuJoueur.Pres(transform.position, 60f) && PedestrianSpawner.VuParLeJoueur(transform.position + Vector3.up * 0.5f, transform)) return;
        Appliquer(oui);
    }
    private void Appliquer(bool oui) { Montre = oui; foreach (Transform t in transform) t.gameObject.SetActive(oui); }
}
