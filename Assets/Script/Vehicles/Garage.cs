using System.Collections.Generic;
using UnityEngine;

/// <summary>Une place de garage : la dépanneuse y dépose les voitures, l'avant dans le sens de l'objet. À poser dans la ville.</summary>
[DisallowMultipleComponent]
public class Garage : MonoBehaviour
{
    [SerializeField] private string nom = "le garage";
    public string Nom => nom;

    private static readonly List<Garage> tous = new List<Garage>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() => tous.Clear();
    private void OnEnable() => tous.Add(this);
    private void OnDisable() => tous.Remove(this);

    /// <summary>Le plus proche dont la place est libre, ou null.</summary>
    public static Garage PlusProche(Vector3 p)
    {
        Garage g = null;
        float d = float.PositiveInfinity;
        foreach (var x in tous)
        {
            if (x == null || x.Occupee) continue;
            float e = (x.transform.position - p).sqrMagnitude;
            if (e < d) (g, d) = (x, e);
        }
        return g;
    }

    private bool Occupee
    {
        get
        {
            foreach (var v in EnterableVehicle.All) if (v != null && (v.transform.position - transform.position).sqrMagnitude < 9f) return true;
            return false;
        }
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = new Color(0.2f, 0.7f, 1f, 0.8f);
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.DrawWireCube(Vector3.up * 0.7f, new Vector3(1.9f, 1.4f, 4.6f));
        Gizmos.DrawLine(Vector3.up * 0.7f, new Vector3(0f, 0.7f, 3f));
    }
}
