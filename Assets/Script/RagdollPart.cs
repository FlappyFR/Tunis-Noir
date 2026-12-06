using UnityEngine;

/// <summary>
/// Morceau de ragdoll (ajouté automatiquement par HumanoidRagdoll sur chaque os physique) :
/// transmet ses chocs au HumanoidRagdoll, pour calculer les blessures (chute, mur, voiture...).
/// </summary>
public class RagdollPart : MonoBehaviour
{
    public HumanoidRagdoll Owner { get; set; }
    public bool IsHead { get; set; }

    private void OnCollisionEnter(Collision collision)
    {
        if (Owner != null) Owner.ReportImpact(this, collision);
    }
}
