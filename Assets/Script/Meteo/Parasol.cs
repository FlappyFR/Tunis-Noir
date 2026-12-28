using UnityEngine;

/// <summary>Un parasol de terrasse (docs/METEO.md, partie 2) : on le ferme dès que le vent se lève. toile : la partie ouverte, le mât reste.</summary>
[DisallowMultipleComponent]
public class Parasol : MonoBehaviour
{
    /// <summary>On les ferme au-dessus de cette force, en km/h.</summary>
    public const float VentMaximum = 45f;
    public Transform toile;
    public bool Ferme { get; set; }
    /// <summary>0 : ouvert, 1 : fermé.</summary>
    public float Repli { get; private set; }

    private Vector3 taille;
    private Collider ombre;
    private void Awake() { if (toile != null) { taille = toile.localScale; toile.TryGetComponent(out ombre); } }
    private void Update()
    {
        float but = Ferme ? 1f : 0f;
        if (toile == null || Repli == but) return;
        Repli = Mathf.MoveTowards(Repli, but, Time.deltaTime / 1.2f);
        float r = Mathf.SmoothStep(0f, 1f, Repli);
        toile.localScale = new Vector3(taille.x * Mathf.Lerp(1f, 0.14f, r), taille.y * Mathf.Lerp(1f, 3.2f, r), taille.z * Mathf.Lerp(1f, 0.14f, r));
        if (ombre != null) ombre.enabled = Repli < 0.5f; // fermé, il n'abrite plus
    }
}
