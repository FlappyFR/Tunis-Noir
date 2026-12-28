using System.Collections.Generic;
using UnityEngine;

/// <summary>Un quartier : une boîte et un nom. Hors de toutes les boîtes, c'est « la ville ».</summary>
public class Quartier : MonoBehaviour
{
    public const string Ailleurs = "la ville";
    [SerializeField] private string nom = "la Goulette";
    [Tooltip("Taille en mètres, autour de cet objet.")] [SerializeField] private Vector3 taille = new Vector3(300f, 200f, 300f);
    [Tooltip("État réel des égouts, de 0 à 100 : 25 quartier populaire, 45 centre, 80 quartier riche. Réglage de fiction.")] [Range(0f, 100f)] [SerializeField] private float drainage = 45f;

    [Tooltip("Une avenue le coupe en deux le long de l'axe bleu : pendant la canicule, le courant ne saute que du côté gauche.")] [SerializeField] private bool deuxCotes;

    private static readonly List<Quartier> tous = new List<Quartier>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() => tous.Clear();
    private void OnEnable() => tous.Add(this);
    private void OnDisable() => tous.Remove(this);

    /// <summary>Pour les essais et les outils.</summary>
    public void Definir(string nom, Vector3 taille, float drainage, bool deuxCotes) => (this.nom, this.taille, this.drainage, this.deuxCotes) = (nom, taille, drainage, deuxCotes);
    /// <summary>De quel côté de l'avenue : -1 à gauche, 1 à droite, 0 s'il n'y en a pas.</summary>
    public static int Cote(string quartier, Vector3 p) { foreach (var q in tous) if (q != null && q.nom == quartier && q.deuxCotes) return Vector3.Dot(p - q.transform.position, q.transform.right) < 0f ? -1 : 1; return 0; }

    public string Nom => nom;
    /// <summary>Pour la nuit de la ville : chaque quartier de la scène, sa boîte, et l'avenue qui le coupe en deux.</summary>
    public static IReadOnlyList<Quartier> Tous => tous;
    public Bounds Boite => new Bounds(transform.position, taille);
    public bool DeuxCotes => deuxCotes;
    /// <summary>Tous les quartiers de la scène, chacun une fois.</summary>
    public static IEnumerable<string> Noms { get { var vus = new HashSet<string>(); foreach (var q in tous) if (q != null && vus.Add(q.nom)) yield return q.nom; } }
    /// <summary>L'état des égouts posé dans la scène. Ailleurs : celui du centre.</summary>
    public static float DrainageDe(string quartier) { foreach (var q in tous) if (q != null && q.nom == quartier) return q.drainage; return 45f; }
    public static string De(Vector3 p)
    {
        foreach (var q in tous) if (q != null && new Bounds(q.transform.position, q.taille).Contains(p)) return q.nom;
        return Ailleurs;
    }

    private void OnDrawGizmosSelected() { Gizmos.color = new Color(1f, 0.8f, 0.2f, 0.5f); Gizmos.DrawWireCube(transform.position, taille); }
}
