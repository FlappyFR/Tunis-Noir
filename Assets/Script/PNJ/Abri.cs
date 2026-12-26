using UnityEngine;

/// <summary>Cherche autour de quelqu'un une place cachée d'un danger : derrière un mur, une voiture, un étal. Quelques rayons, à la demande.</summary>
public static class Abri
{
    private static readonly RaycastHit[] touches = new RaycastHit[12];
    private static readonly Collider[] autour = new Collider[8];

    /// <summary>La place abritée la plus proche. bas : l'abri ne cache que quelqu'un d'accroupi. Faux : rien à cette distance. murBas : seulement un abri par-dessus lequel on peut tirer.</summary>
    public static bool Chercher(Transform qui, Vector3 danger, float loin, out Vector3 place, out bool bas, bool murBas = false)
    {
        (place, bas) = (qui.position, false);
        Vector3 fuite = qui.position - danger;
        fuite.y = 0f;
        fuite = fuite.sqrMagnitude > 0.01f ? fuite.normalized : qui.forward;
        float mieux = float.PositiveInfinity;
        for (float r = 1.5f; r <= loin && mieux > r; r += 1.5f)
            for (int i = 0; i < 14; i++)
            {
                Vector3 d = Quaternion.Euler(0f, i * (360f / 14f), 0f) * fuite, p = qui.position + d * r;
                float note = r + (1f - Vector3.Dot(d, fuite)) * 1.6f; // de préférence sans se rapprocher du danger
                if (note >= mieux || (p - danger).sqrMagnitude < 9f) continue;
                if (!Physics.Raycast(p + Vector3.up * 1.2f, Vector3.down, out var sol, 2.4f, ~0, QueryTriggerInteraction.Ignore) || sol.normal.y < 0.75f) continue;
                p.y = sol.point.y;
                bool cacheBas = Cache(danger, p + Vector3.up * 0.75f, qui);
                if (!cacheBas) continue;
                bool cacheHaut = Cache(danger, p + Vector3.up * 1.55f, qui);
                if (murBas && cacheHaut) continue;
                if (!cacheHaut) note += 0.8f;
                if (note >= mieux || !Vide(p, qui) || !Chemin(qui, p)) continue;
                (mieux, place, bas) = (note, p, !cacheHaut);
            }
        return mieux < float.PositiveInfinity;
    }

    // Quelque chose de solide et d'immobile entre le danger et ce point, assez près du point
    private static bool Cache(Vector3 danger, Vector3 p, Transform qui)
    {
        Vector3 v = danger + Vector3.up * 1.5f - p;
        int n = Physics.RaycastNonAlloc(p, v.normalized, touches, Mathf.Min(v.magnitude, 2.5f), ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++) if (EstUnAbri(touches[i].collider, qui)) return true;
        return false;
    }

    private static bool EstUnAbri(Collider c, Transform qui)
    {
        if (c.transform.IsChildOf(qui) || c is CharacterController || c.GetComponentInParent<HumanoidRagdoll>() != null) return false;
        var rb = c.attachedRigidbody;
        return rb == null || rb.isKinematic || rb.mass > 150f && rb.linearVelocity.sqrMagnitude < 1f;
    }

    private static bool Vide(Vector3 p, Transform qui)
    {
        int n = Physics.OverlapCapsuleNonAlloc(p + Vector3.up * 0.42f, p + Vector3.up * 1.4f, 0.3f, autour, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++) if (!autour[i].transform.IsChildOf(qui)) return false;
        return true;
    }

    // Il peut y aller presque tout droit : au pire, un détour que l'évitement sait faire
    private static bool Chemin(Transform qui, Vector3 p)
    {
        Vector3 v = p - qui.position;
        v.y = 0f;
        if (v.magnitude < 0.6f) return true;
        int n = Physics.SphereCastNonAlloc(qui.position + Vector3.up * 0.7f, 0.2f, v.normalized, touches, v.magnitude, ~0, QueryTriggerInteraction.Ignore);
        float mur = 0f;
        for (int i = 0; i < n; i++)
        {
            var c = touches[i].collider;
            if (touches[i].distance <= 0f || c.transform.IsChildOf(qui) || touches[i].normal.y > 0.6f || c is CharacterController) continue;
            mur = Mathf.Max(mur, Mathf.Max(c.bounds.size.x, c.bounds.size.z));
        }
        return mur < 5f; // une voiture se contourne, pas un immeuble
    }
}
