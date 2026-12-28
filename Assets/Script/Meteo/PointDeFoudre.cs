using System.Collections.Generic;
using UnityEngine;

/// <summary>Un pylône, une antenne, un arbre isolé : la foudre peut tomber là, et nulle part ailleurs, si personne n'est à moins de 30 m (docs/METEO.md, partie 10). À poser au sommet.</summary>
public class PointDeFoudre : MonoBehaviour
{
    public const float Securite = 30f;
    private static readonly List<PointDeFoudre> tous = new List<PointDeFoudre>();
    public static IReadOnlyList<PointDeFoudre> Tous => tous;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() => tous.Clear();
    private void OnEnable() => tous.Add(this);
    private void OnDisable() => tous.Remove(this);

    /// <summary>Personne à moins de 30 m, à plat.</summary>
    public bool Libre
    {
        get
        {
            bool Pres(Vector3 p) { p -= transform.position; p.y = 0f; return p.sqrMagnitude < Securite * Securite; }
            var j = JoueurDansLaRue.Lire();
            if (j.existe && Pres(j.tete)) return false;
            foreach (var p in PedestrianAI.All) if (p != null && Pres(p.BodyPosition)) return false;
            foreach (var c in CorpsPNJ.Tous) if (c != null && Pres(c.transform.position)) return false;
            foreach (var v in EnterableVehicle.All) if (v != null && Pres(v.transform.position)) return false; // quelqu'un peut être dedans
            return true;
        }
    }
    private void OnDrawGizmosSelected() { Gizmos.color = new Color(0.8f, 0.8f, 1f, 0.5f); Gizmos.DrawWireSphere(transform.position, Securite); }
}
