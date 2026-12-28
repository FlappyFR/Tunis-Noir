using UnityEngine;

/// <summary>Un sol en carrelage (docs/METEO.md, partie 6) : mouillé, un virage serré en sprint y fait glisser. À poser sur l'objet qui porte le collider.</summary>
[DisallowMultipleComponent]
public class SolLisse : MonoBehaviour
{
    [Tooltip("Toujours mouillé : le bord d'une piscine, un hammam.")] public bool toujoursMouille;
    /// <summary>Le sol sous ces pieds glisse en ce moment.</summary>
    public static bool Glisse(MoteurDeplacement m) =>
        m.Rayon(m.transform.position + Vector3.up * 0.3f, Vector3.down, 0.7f, out var sol) && sol.collider.TryGetComponent<SolLisse>(out var s) && (s.toujoursMouille || SolMouille.HumiditeA(sol.point + Vector3.up * 1.5f) > 0.3f);
}
