using System.Collections.Generic;
using UnityEngine;

/// <summary>Un petit objet qu'on peut prendre à la main, même au fond de l'eau. Ramasser fait le geste ; ce qui se passe ensuite s'écoute avec « Pris ».</summary>
[DisallowMultipleComponent]
public class ObjetARamasser : MonoBehaviour
{
    [Tooltip("Nom affiché.")] public string nom = "Objet";

    private static readonly List<ObjetARamasser> tous = new List<ObjetARamasser>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() => tous.Clear();
    private void OnEnable() { if (!tous.Contains(this)) tous.Add(this); }
    private void OnDisable() => tous.Remove(this);

    /// <summary>L'objet le plus proche de ce point, à cette distance au plus.</summary>
    public static ObjetARamasser Proche(Vector3 p, float distance)
    {
        ObjetARamasser mieux = null;
        foreach (var o in tous)
        {
            if (o == null) continue;
            float d = Vector3.Distance(o.transform.position, p);
            if (d < distance) (distance, mieux) = (d, o);
        }
        return mieux;
    }
}
