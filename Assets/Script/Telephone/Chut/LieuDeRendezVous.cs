using System.Collections.Generic;
using UnityEngine;

/// <summary>Un endroit discret où un marchand de Chut peut attendre. À poser dans la ville (une ruelle, un parking). Son nom est écrit dans le message : « derrière la boulangerie ».</summary>
[DisallowMultipleComponent]
public class LieuDeRendezVous : MonoBehaviour
{
    [Tooltip("Comme dans une phrase : « derrière la boulangerie ».")] public string endroit = "au bout de la ruelle";

    private static readonly List<LieuDeRendezVous> tous = new List<LieuDeRendezVous>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() => tous.Clear();
    private void OnEnable() => tous.Add(this);
    private void OnDisable() => tous.Remove(this);

    /// <summary>L'endroit d'un marchand pour ces trois jours. Aucun lieu posé dans la ville : un coin de rue libre, à une centaine de mètres.</summary>
    public static (Vector3 place, string endroit) Choisir(int qui, int periode)
    {
        if (tous.Count > 0) { var l = tous[Hasard.Entier("chut lieu", tous.Count, qui, periode)]; return (l.transform.position, l.endroit); }
        Vector3 ici = Telephone.DuJoueur != null ? Telephone.DuJoueur.transform.position : Vector3.zero;
        for (int i = 0; i < 24; i++)
        {
            float a = Hasard.De("chut angle", qui * 100 + i, periode) * 360f, loin = 80f + 60f * Hasard.De("chut loin", qui * 100 + i, periode);
            Vector3 p = ici + Quaternion.Euler(0f, a, 0f) * Vector3.forward * loin;
            if (!Physics.Raycast(p + Vector3.up * 30f, Vector3.down, out var t, 60f, ~0, QueryTriggerInteraction.Ignore) || Mathf.Abs(t.point.y - ici.y) > 4f || t.normal.y < 0.95f) continue;
            if (Physics.CheckCapsule(t.point + Vector3.up * 0.5f, t.point + Vector3.up * 1.7f, 0.4f, ~0, QueryTriggerInteraction.Ignore)) continue;
            return (t.point, Ou(t.point));
        }
        return (ici, Ou(ici));
    }

    private static string Ou(Vector3 p) { string q = Quartier.De(p); return q == Quartier.Ailleurs ? "en ville" : "vers " + q; }

    private void OnDrawGizmos() { Gizmos.color = new Color(0.6f, 0.9f, 0.3f); Gizmos.DrawWireSphere(transform.position + Vector3.up * 0.1f, 0.4f); }
}
