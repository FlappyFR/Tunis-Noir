using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Pièce de voiture qui a son propre Rigidbody : elle pend encore à la voiture, ou elle est tombée.
/// Ajouté par VehicleDetachableParts, jamais à la main.
/// </summary>
public class DetachedPart : MonoBehaviour
{
    // Au-delà, la plus ancienne pièce tombée disparaît (de préférence une qu'on ne voit pas)
    private const int MaxFreeParts = 32;
    private const float SeparationCheckInterval = 0.25f;

    private static readonly List<DetachedPart> free = new List<DetachedPart>();

    // Le projet ne recharge pas les scripts en entrant en Play
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => free.Clear();

    /// <summary>La pièce a heurté quelque chose (vitesse le long du choc, en m/s).</summary>
    public event Action<DetachedPart, float> Hit;
    /// <summary>La fixation qui la retenait a cassé.</summary>
    public event Action<DetachedPart> JointBroken;

    public Rigidbody Body { get; private set; }
    public Collider[] Colliders { get; private set; }
    public bool IsFree { get; private set; }
    /// <summary>Pièce en métal : elle fait des étincelles en glissant.</summary>
    public bool Sparks { get; set; }
    /// <summary>La voiture d'où elle vient : tant qu'elle existe, la pièce est cachée plutôt que détruite (elle peut être réparée).</summary>
    public UnityEngine.Object Owner { get; set; }

    private readonly List<Collider> ignored = new List<Collider>();
    private readonly List<IDisposable> owned = new List<IDisposable>();
    private float nextSeparationCheck;

    public void Init(Rigidbody body, Collider[] colliders)
    {
        Body = body;
        Colliders = colliders;
    }

    /// <summary>La pièce traverse ces colliders tant qu'elle ne s'en est pas éloignée (sinon elle serait éjectée).</summary>
    public void IgnoreUntilSeparated(IEnumerable<Collider> others)
    {
        foreach (var other in others)
        {
            if (!IsUsable(other) || ignored.Contains(other)) continue;
            SetIgnored(other, true);
            ignored.Add(other);
        }
    }

    /// <summary>La pièce ne tient plus à la voiture : elle vit sa vie, avec les meshes déformés qu'elle emporte.</summary>
    public void SetFree(List<IDisposable> meshes)
    {
        if (IsFree) return;
        IsFree = true;
        owned.AddRange(meshes);
        nextSeparationCheck = Time.time + 0.5f;
        free.Add(this);
        if (free.Count > MaxFreeParts) RemoveOldest();
    }

    private static void RemoveOldest()
    {
        int index = 0;
        for (int i = 0; i < free.Count - 1; i++)
            if (!free[i].IsVisible()) { index = i; break; }
        var oldest = free[index];
        free.RemoveAt(index);
        if (oldest.Owner != null) oldest.gameObject.SetActive(false);
        else Destroy(oldest.gameObject);
    }

    private bool IsVisible()
    {
        foreach (var r in GetComponentsInChildren<Renderer>())
            if (r.isVisible) return true;
        return false;
    }

    private void FixedUpdate()
    {
        if (!IsFree || ignored.Count == 0 || Time.time < nextSeparationCheck) return;
        nextSeparationCheck = Time.time + SeparationCheckInterval;
        foreach (var other in ignored)
        {
            if (!IsUsable(other)) continue;
            foreach (var mine in Colliders)
                if (IsUsable(mine) && mine.bounds.Intersects(other.bounds)) return; // encore sous ou contre la voiture
        }
        foreach (var other in ignored)
            if (IsUsable(other)) SetIgnored(other, false);
        ignored.Clear();
    }

    private void SetIgnored(Collider other, bool ignore)
    {
        foreach (var mine in Colliders)
            if (IsUsable(mine) && mine != other) Physics.IgnoreCollision(mine, other, ignore);
    }

    private static bool IsUsable(Collider c) => c != null && c.enabled && c.gameObject.activeInHierarchy;

    private void OnCollisionEnter(Collision collision)
    {
        if (collision.contactCount == 0) return;
        Hit?.Invoke(this, Mathf.Abs(Vector3.Dot(collision.relativeVelocity, collision.GetContact(0).normal)));
    }

    private float sparkDebt;

    private void OnCollisionStay(Collision collision)
    {
        if (!Sparks || collision.contactCount == 0 || collision.collider is TerrainCollider) return;
        var contact = collision.GetContact(0);
        Vector3 along = Vector3.ProjectOnPlane(Body.GetPointVelocity(contact.point), contact.normal);
        float slide = along.magnitude;
        if (slide < 4f) return;
        sparkDebt += Mathf.Min((slide - 3f) * 8f, 100f) * Time.fixedDeltaTime;
        int count = (int)sparkDebt;
        sparkDebt -= count;
        VehicleFx.Sparks(contact.point, contact.normal * 0.6f - along / slide * 0.5f, along, slide, count);
    }

    private void OnJointBreak(float force) => JointBroken?.Invoke(this);

    private void OnDestroy()
    {
        free.Remove(this);
        foreach (var other in ignored) if (IsUsable(other)) SetIgnored(other, false);
        ignored.Clear();
        foreach (var mesh in owned) mesh.Dispose();
        owned.Clear();
    }
}
