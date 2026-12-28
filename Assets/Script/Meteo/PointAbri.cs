using System.Collections.Generic;
using UnityEngine;

/// <summary>Un porche, un auvent, un arrêt, un café : 2 à 6 personnes y attendent la fin de la pluie (docs/METEO.md, partie 3). L'axe bleu regarde la rue, les places sont côte à côte.</summary>
public class PointAbri : MonoBehaviour
{
    [Range(2, 6)] public int places = 4;
    [Tooltip("Écart entre deux personnes, en mètres.")] public float ecart = 0.85f;

    private static readonly List<PointAbri> tous = new List<PointAbri>();
    public static IReadOnlyList<PointAbri> Tous => tous;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() => tous.Clear();

    private readonly GameObject[] occupants = new GameObject[6];
    private void OnEnable() => tous.Add(this);
    private void OnDisable() => tous.Remove(this);

    public Vector3 Place(int i) => transform.position + transform.right * ((i - (places - 1) * 0.5f) * ecart) + transform.forward * (i % 2 == 0 ? 0f : -0.25f);
    public int Occupees { get { int n = 0; for (int i = 0; i < places; i++) if (occupants[i] != null) n++; return n; } }

    /// <summary>Prend la place libre la plus proche. -1 : c'est plein.</summary>
    public int Reserver(GameObject qui)
    {
        int mieux = -1; float pres = float.MaxValue;
        for (int i = 0; i < places; i++)
        {
            if (occupants[i] == qui) return i;
            float d = (Place(i) - qui.transform.position).sqrMagnitude;
            if (occupants[i] == null && d < pres) (pres, mieux) = (d, i);
        }
        if (mieux >= 0) occupants[mieux] = qui;
        return mieux;
    }
    public void Liberer(GameObject qui) { for (int i = 0; i < occupants.Length; i++) if (occupants[i] == qui) occupants[i] = null; }
    /// <summary>Quelqu'un d'autre sous le même abri, ou null.</summary>
    public GameObject Voisin(GameObject qui) { int k = Random.Range(0, places); for (int i = 0; i < places; i++) { var o = occupants[(i + k) % places]; if (o != null && o != qui) return o; } return null; }

    /// <summary>L'abri le plus proche qui a encore une place, à moins de tant de mètres.</summary>
    public static PointAbri PlusProche(Vector3 p, float loin)
    {
        PointAbri a = null; float mieux = loin * loin;
        foreach (var x in tous) { float d = (x.transform.position - p).sqrMagnitude; if (d < mieux && x.Occupees < x.places) (mieux, a) = (d, x); }
        return a;
    }

    private void OnDrawGizmos() { Gizmos.color = new Color(0.3f, 0.6f, 1f); for (int i = 0; i < places; i++) Gizmos.DrawWireSphere(Place(i) + Vector3.up, 0.3f); }
}
