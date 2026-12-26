using UnityEngine;

/// <summary>
/// Une forme de collision convexe qui suit la tôle froissée (utilisée par VehicleDeformation, pas un composant).
/// Sans elle, une voiture enfoncée de 50 cm s'arrêterait encore à 50 cm du mur, sur sa forme d'origine invisible.
/// Quelques centaines de sommets seulement : Unity recalcule la forme en une fraction de milliseconde.
/// </summary>
public sealed class DeformableCollider : System.IDisposable
{
    public readonly MeshCollider collider;
    private readonly Mesh original;
    private Vector3[] rest, current;
    private Mesh copy;

    private DeformableCollider(MeshCollider collider)
    {
        this.collider = collider;
        original = collider.sharedMesh;
    }

    /// <summary>Null si la forme n'est pas convexe ou pas lisible par le code.</summary>
    public static DeformableCollider TryCreate(MeshCollider collider)
    {
        if (collider == null || !collider.convex || collider.sharedMesh == null || !collider.sharedMesh.isReadable) return null;
        return new DeformableCollider(collider);
    }

    /// <summary>Froisse la forme comme la tôle qu'elle entoure. Renvoie vrai si elle a changé.</summary>
    public bool AddCrush(Transform car, CrushImpact[] impacts, int count, in CrushSettings settings)
    {
        if (collider == null) return false;
        rest ??= original.vertices;
        Matrix4x4 toCar = car.worldToLocalMatrix * collider.transform.localToWorldMatrix;
        Matrix4x4 toMesh = toCar.inverse;
        bool moved = false;
        for (int v = 0; v < rest.Length; v++)
        {
            Vector3 now = toCar.MultiplyPoint3x4(current != null ? current[v] : rest[v]);
            Vector3 restInCar = toCar.MultiplyPoint3x4(rest[v]);
            if (!settings.TryCrush(now, restInCar, impacts, count, out Vector3 crushed)) continue;
            current ??= (Vector3[])rest.Clone();
            current[v] = toMesh.MultiplyPoint3x4(crushed);
            moved = true;
        }
        if (!moved) return false;

        if (copy == null)
        {
            copy = Object.Instantiate(original);
            copy.name = original.name + " (déformé)";
        }
        copy.SetVertices(current);
        copy.RecalculateBounds();
        collider.sharedMesh = null; // sinon Unity garde l'ancienne forme
        collider.sharedMesh = copy;
        return true;
    }

    public void Dispose()
    {
        if (copy == null) return;
        if (collider != null && collider.sharedMesh == copy) collider.sharedMesh = original;
        Object.Destroy(copy);
        copy = null;
    }
}
