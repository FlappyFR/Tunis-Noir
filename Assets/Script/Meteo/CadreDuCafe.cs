using UnityEngine;

/// <summary>Le cadre au mur du café (docs/METEO.md, partie 8) : après la nuit de la neige, la photo que le joueur a prise ce soir-là y reste. Sans photo, le clou reste seul.</summary>
[DisallowMultipleComponent]
public class CadreDuCafe : MonoBehaviour
{
    [Tooltip("La surface où la photo s'affiche.")] public Renderer image;
    [Tooltip("Tout le cadre : caché tant qu'il n'y a rien à montrer.")] public GameObject cadre;
    public bool Montre => cadre != null && cadre.activeSelf;
    private float prochain;
    private string affichee = "";
    private MaterialPropertyBlock bloc;
    private Texture2D photo;

    private void Awake() { if (cadre != null) cadre.SetActive(false); }
    private void OnDestroy() { if (photo != null) Destroy(photo); }
    private void Update()
    {
        if (Time.time < prochain || cadre == null || image == null) return;
        prochain = Time.time + 2f;
        string nom = Meteo.Actif && !NuitDeNeige.EnCours ? NuitDeNeige.Photo : "";
        if (nom == affichee || OeilDuJoueur.Pres(transform.position, 15f) && PedestrianSpawner.VuParLeJoueur(transform.position + transform.forward * -0.1f, transform)) return;
        affichee = nom;
        if (photo != null) Destroy(photo);
        photo = nom != "" ? AlbumPhotos.Encadree(nom) : null;
        cadre.SetActive(photo != null);
        if (photo == null) return;
        bloc ??= new MaterialPropertyBlock();
        bloc.SetTexture("_BaseMap", photo);
        image.SetPropertyBlock(bloc);
    }
}
