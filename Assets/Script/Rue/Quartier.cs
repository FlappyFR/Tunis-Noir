using System.Collections.Generic;
using UnityEngine;

/// <summary>Un quartier : une boîte et un nom. Hors de toutes les boîtes, c'est « la ville ».</summary>
public class Quartier : MonoBehaviour
{
    public const string Ailleurs = "la ville";
    [SerializeField] private string nom = "la Goulette";
    [Tooltip("Taille en mètres, autour de cet objet.")] [SerializeField] private Vector3 taille = new Vector3(300f, 200f, 300f);

    private static readonly List<Quartier> tous = new List<Quartier>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() => tous.Clear();
    private void OnEnable() => tous.Add(this);
    private void OnDisable() => tous.Remove(this);

    public string Nom => nom;
    /// <summary>Tous les quartiers de la scène, chacun une fois.</summary>
    public static IEnumerable<string> Noms { get { var vus = new HashSet<string>(); foreach (var q in tous) if (q != null && vus.Add(q.nom)) yield return q.nom; } }
    public static string De(Vector3 p)
    {
        foreach (var q in tous) if (q != null && new Bounds(q.transform.position, q.taille).Contains(p)) return q.nom;
        return Ailleurs;
    }

    private void OnDrawGizmosSelected() { Gizmos.color = new Color(1f, 0.8f, 0.2f, 0.5f); Gizmos.DrawWireCube(transform.position, taille); }
}
