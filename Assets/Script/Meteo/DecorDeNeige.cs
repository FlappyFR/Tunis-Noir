using UnityEngine;

/// <summary>
/// Un décor de cette nuit-là : le bonhomme sur un capot, les verres de thé offerts, le tas sale au coin de la rue le lendemain (docs/METEO.md, partie 8).
/// Ses enfants apparaissent entre deux moments, jamais sous les yeux du joueur, et rétrécissent avec la fonte.
/// </summary>
[DisallowMultipleComponent]
public class DecorDeNeige : MonoBehaviour
{
    [Tooltip("Heures après les premiers flocons.")] public float apres = 4f;
    [Tooltip("Heure du lendemain où il a disparu.")] public float jusqua = 12f;
    [Tooltip("Il fond : sa taille suit la neige.")] public bool fond = true;
    public bool Montre { get; private set; }
    private float prochain;
    private Vector3 taille;

    private void Awake() { taille = transform.localScale; Appliquer(false); }
    private void Update()
    {
        if (Time.time < prochain) return;
        prochain = Time.time + 1f;
        double fin = NuitDeNeige.Quand < 0d ? 0d : (System.Math.Floor((NuitDeNeige.Quand - 8d) / 24d) + 1d) * 24d + jusqua;
        bool oui = Meteo.Actif && NuitDeNeige.Quand >= 0d && NuitDeNeige.Depuis >= apres && HeureJeu.Total < fin;
        if (oui && fond) transform.localScale = taille * Mathf.Lerp(1f, 0.35f, Mathf.InverseLerp((float)(fin - 4d - NuitDeNeige.Quand), (float)(fin - NuitDeNeige.Quand), NuitDeNeige.Depuis));
        if (oui == Montre || OeilDuJoueur.Pres(transform.position, 60f) && PedestrianSpawner.VuParLeJoueur(transform.position + Vector3.up * 0.4f, transform)) return;
        Appliquer(oui);
    }
    private void Appliquer(bool oui) { Montre = oui; foreach (Transform t in transform) t.gameObject.SetActive(oui); }
}
