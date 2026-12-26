using UnityEngine;

/// <summary>
/// Une partie du corps, attachée à son os : elle suit l'animation, donc la vraie position du corps.
/// Le collider sert seulement de forme : il reste éteint, la balle est calculée par ZonesDuCorps.
/// On peut changer sa taille dans l'Inspector, même pendant le jeu.
/// </summary>
[DisallowMultipleComponent]
public class ZoneCorps : MonoBehaviour
{
    public ZoneDuCorps zone;
    [Tooltip("0 = gauche, 1 = droite, -1 = au milieu.")] public int cote = -1;
    [Tooltip("Os qui porte cette zone.")] public Transform os;

    private CapsuleCollider capsule;
    private SphereCollider sphere;

    private void Awake() => Lire();

    public void Lire()
    {
        TryGetComponent(out capsule);
        TryGetComponent(out sphere);
    }

    /// <summary>Les deux bouts et le rayon de la forme, dans le monde. Une sphère a ses deux bouts au même endroit.</summary>
    public void Forme(out Vector3 a, out Vector3 b, out float rayon)
    {
        float e = transform.lossyScale.x;
        if (capsule != null)
        {
            Vector3 axe = capsule.direction == 0 ? Vector3.right : capsule.direction == 1 ? Vector3.up : Vector3.forward;
            float demi = Mathf.Max(0f, capsule.height * 0.5f - capsule.radius);
            a = transform.TransformPoint(capsule.center + axe * demi);
            b = transform.TransformPoint(capsule.center - axe * demi);
            rayon = capsule.radius * e;
            return;
        }
        a = b = transform.TransformPoint(sphere != null ? sphere.center : Vector3.zero);
        rayon = sphere != null ? sphere.radius * e : 0f;
    }

    public bool Traverse(Vector3 depart, Vector3 direction, out float distance, out Vector3 normale)
    {
        Forme(out Vector3 a, out Vector3 b, out float r);
        return CorpsTouchable.Traverse(depart, direction, a, b, r, out distance, out normale);
    }
}
