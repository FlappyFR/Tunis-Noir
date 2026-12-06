using UnityEngine;

/// <summary>
/// En visant, place les deux mains sur l'arme et tourne la tête vers le point visé (cinématique inverse).
/// Ajouté automatiquement par PlayerWeapons sur l'objet qui porte l'Animator.
///
/// Important : dans l'Animator Controller, couche "Base Layer" → roue dentée → cocher "IK Pass".
/// Sans ça, Unity n'appelle pas ce script (l'arme vise quand même, mais les bras restent le long du corps).
/// Quand tu ajouteras une vraie animation de visée, tu peux baisser les poids ci-dessous ou retirer ce composant.
/// </summary>
[RequireComponent(typeof(Animator))]
public class WeaponAimIK : MonoBehaviour
{
    [Tooltip("Force avec laquelle la main droite va sur la poignée (0 à 1).")]
    [Range(0f, 1f)] [SerializeField] private float rightHandWeight = 1f;
    [Tooltip("Force avec laquelle la main gauche vient soutenir l'arme (tenue à deux mains).")]
    [Range(0f, 1f)] [SerializeField] private float leftHandWeight = 0.9f;
    [Tooltip("Force avec laquelle la main s'oriente comme l'arme. Si le poignet se tord bizarrement, baisse cette valeur.")]
    [Range(0f, 1f)] [SerializeField] private float handRotationWeight = 0.6f;
    [Tooltip("Correction de la rotation de la main par rapport à l'arme, en degrés.")]
    [SerializeField] private Vector3 handRotationOffset = new Vector3(0f, 0f, -90f);
    [Tooltip("Force avec laquelle la tête et le haut du corps regardent le point visé.")]
    [Range(0f, 1f)] [SerializeField] private float lookWeight = 0.8f;

    public PlayerWeapons Weapons { get; set; }

    private Animator animator;
    private float blend;

    private void Awake() => animator = GetComponent<Animator>();

    private void OnAnimatorIK(int layerIndex)
    {
        bool aiming = Weapons != null && Weapons.IsAiming && Weapons.Current != null;
        blend = Mathf.MoveTowards(blend, aiming ? 1f : 0f, Time.deltaTime * 8f);
        if (blend <= 0f || Weapons == null || Weapons.Current == null)
        {
            animator.SetIKPositionWeight(AvatarIKGoal.RightHand, 0f);
            animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, 0f);
            animator.SetIKRotationWeight(AvatarIKGoal.RightHand, 0f);
            animator.SetIKRotationWeight(AvatarIKGoal.LeftHand, 0f);
            animator.SetLookAtWeight(0f);
            return;
        }

        var weapon = Weapons.Current;
        Quaternion gunRotation = Weapons.AimGunRotation;
        // Position de la poignée quand l'arme est en position de visée
        Vector3 gripOffset = Quaternion.Inverse(weapon.transform.rotation) * (weapon.Grip.position - weapon.transform.position);
        Vector3 grip = Weapons.AimGunPosition + gunRotation * gripOffset;
        Quaternion handRotation = gunRotation * Quaternion.Euler(handRotationOffset);

        animator.SetIKPositionWeight(AvatarIKGoal.RightHand, rightHandWeight * blend);
        animator.SetIKRotationWeight(AvatarIKGoal.RightHand, handRotationWeight * blend);
        animator.SetIKPosition(AvatarIKGoal.RightHand, grip);
        animator.SetIKRotation(AvatarIKGoal.RightHand, handRotation);

        // Main gauche : enveloppe la poignée, un peu à gauche et en dessous
        Vector3 leftGrip = grip + gunRotation * new Vector3(-0.035f, -0.02f, 0.01f);
        animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, leftHandWeight * blend);
        animator.SetIKRotationWeight(AvatarIKGoal.LeftHand, handRotationWeight * 0.5f * blend);
        animator.SetIKPosition(AvatarIKGoal.LeftHand, leftGrip);
        animator.SetIKRotation(AvatarIKGoal.LeftHand, gunRotation * Quaternion.Euler(0f, 0f, 90f));

        animator.SetLookAtWeight(lookWeight * blend, 0.3f, 0.8f, 1f, 0.5f);
        animator.SetLookAtPosition(Weapons.AimPoint);
    }
}
