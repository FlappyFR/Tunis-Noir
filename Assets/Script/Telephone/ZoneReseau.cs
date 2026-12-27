using UnityEngine;

/// <summary>Une boîte où le téléphone capte mal ou pas du tout : tunnel (0), sous-sol (1), arrière-pays (2).</summary>
public class ZoneReseau : MonoBehaviour
{
    [Range(0, 4)] [SerializeField] private int barres;
    [Tooltip("Taille en mètres. L'objet peut être tourné.")] [SerializeField] private Vector3 taille = new Vector3(10f, 5f, 40f);

    public int Barres => barres;
    public void Definir(int nombre, Vector3 dimensions) => (barres, taille) = (nombre, dimensions);
    public bool Contient(Vector3 p)
    {
        p = transform.InverseTransformPoint(p);
        return Mathf.Abs(p.x) < taille.x * 0.5f && Mathf.Abs(p.y) < taille.y * 0.5f && Mathf.Abs(p.z) < taille.z * 0.5f;
    }

    private void OnEnable() => Reseau.zones.Add(this);
    private void OnDisable() => Reseau.zones.Remove(this);
    private void OnDrawGizmosSelected() { Gizmos.matrix = transform.localToWorldMatrix; Gizmos.color = new Color(0.3f, 0.7f, 1f, 0.6f); Gizmos.DrawWireCube(Vector3.zero, taille); }
}
