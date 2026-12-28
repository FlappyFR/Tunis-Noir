using UnityEngine;

/// <summary>Cherche par où passer pour aller vers une direction sans foncer dans un mur ni sauter dans le vide. Simple et léger : quelques rayons.</summary>
public static class Evitement
{
    private static readonly float[] Angles = { 0f, 25f, -25f, 50f, -50f, 80f, -80f, 115f, -115f, 150f, -150f };
    private static readonly RaycastHit[] touches = new RaycastHit[12];

    /// <summary>La direction libre la plus proche de celle voulue. cote : dernier côté choisi (+1 ou -1), pour ne pas hésiter. Zéro = coincé.</summary>
    public static Vector3 Chercher(Transform qui, Vector3 voulue, ref float cote, float devant = 1.6f)
    {
        voulue.y = 0f;
        if (voulue.sqrMagnitude < 0.0001f) return Vector3.zero;
        voulue.Normalize();
        foreach (float a in Angles)
        {
            float angle = cote < 0f ? -a : a; // d'abord le côté déjà pris
            Vector3 d = Quaternion.Euler(0f, angle, 0f) * voulue;
            if (!Libre(qui, d, devant)) continue;
            cote = Mathf.Abs(angle) < 1f ? Mathf.MoveTowards(cote, 0f, Time.deltaTime * 2f) : Mathf.Sign(angle);
            return d;
        }
        return Vector3.zero;
    }

    public static bool Libre(Transform qui, Vector3 direction, float distance)
    {
        Vector3 p = qui.position;
        int n = Physics.SphereCastNonAlloc(p + Vector3.up * 0.75f, 0.26f, direction, touches, distance, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var c = touches[i].collider;
            if (touches[i].distance <= 0f || c.transform.IsChildOf(qui) || touches[i].normal.y > 0.7f) continue;
            if (c.attachedRigidbody != null && !c.attachedRigidbody.isKinematic && c.attachedRigidbody.mass < 15f) continue; // un petit objet se pousse
            return false;
        }
        // Pas de saut dans le vide, ni dans une rue inondée
        return Physics.Raycast(p + direction * Mathf.Min(distance, 0.9f) + Vector3.up * 0.6f, Vector3.down, out var sol, 1.6f, ~0, QueryTriggerInteraction.Ignore) && !Inondation.Refuse(qui, sol.point);
    }
}
