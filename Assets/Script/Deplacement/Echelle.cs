using UnityEngine;

/// <summary>
/// Une échelle ou une grille. À placer en bas, au milieu, dans le plan des barreaux ; l'axe bleu regarde vers celui qui grimpe.
/// Les mains et les pieds se posent sur les vrais barreaux : régler leur écart et la hauteur du premier.
/// </summary>
[DisallowMultipleComponent]
public class Echelle : MonoBehaviour
{
    [Tooltip("Hauteur du dernier barreau, en mètres.")] public float hauteur = 4f;
    [Tooltip("Écart entre deux barreaux, en mètres.")] public float espacement = 0.3f;
    [Tooltip("Hauteur du premier barreau.")] public float premier = 0.3f;
    [Tooltip("Largeur entre les montants.")] public float largeur = 0.42f;

    private static readonly System.Collections.Generic.List<Echelle> toutes = new System.Collections.Generic.List<Echelle>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() => toutes.Clear();
    private void OnEnable() { if (!toutes.Contains(this)) toutes.Add(this); }
    private void OnDisable() => toutes.Remove(this);

    public Vector3 Normale => Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
    public float Bas => transform.position.y;
    public float Haut => transform.position.y + hauteur;
    public int Barreaux => Mathf.FloorToInt((hauteur - premier) / espacement + 0.001f) + 1;
    /// <summary>Hauteur du barreau numéro i dans le monde.</summary>
    public float Barreau(int i) => Bas + premier + Mathf.Clamp(i, 0, Barreaux - 1) * espacement;
    /// <summary>Point de l'axe de l'échelle à cette hauteur du monde.</summary>
    public Vector3 A(float y) => new Vector3(transform.position.x, y, transform.position.z);

    /// <summary>L'échelle à portée de ces pieds, ou null.</summary>
    public static Echelle Proche(Vector3 pieds, Vector3 vers, float distance)
    {
        foreach (var e in toutes)
        {
            if (e == null || pieds.y < e.Bas - 0.6f || pieds.y > e.Haut - 0.8f) continue;
            Vector3 d = pieds - e.A(pieds.y);
            float devant = Vector3.Dot(d, e.Normale), cote = Mathf.Abs(Vector3.Dot(d, Vector3.Cross(Vector3.up, e.Normale)));
            if (devant > -0.1f && devant < distance && cote < e.largeur * 0.5f + 0.35f && Vector3.Angle(vers, -e.Normale) < 60f) return e;
        }
        return null;
    }

    /// <summary>L'échelle dont le haut arrive à ce bord, ou null.</summary>
    public static Echelle AuBord(in Bord b)
    {
        foreach (var e in toutes)
        {
            if (e == null || Mathf.Abs(e.Haut - b.point.y) > 1.3f) continue;
            Vector3 d = e.A(b.point.y) - b.point;
            if (Mathf.Abs(Vector3.Dot(d, b.normale)) < 0.45f && Mathf.Abs(Vector3.Dot(d, b.Droite)) < 0.6f && Vector3.Angle(e.Normale, b.normale) < 35f) return e;
        }
        return null;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Vector3 d = Vector3.Cross(Vector3.up, Normale) * (largeur * 0.5f);
        for (int i = 0; i < Barreaux; i++) Gizmos.DrawLine(A(Barreau(i)) - d, A(Barreau(i)) + d);
    }
}
