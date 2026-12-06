using UnityEngine;

/// <summary>
/// Empêche les animations de déplacer le modèle (root motion) : c'est ThirdPersonController qui déplace le personnage.
/// Sans ça, une animation de marche qui avance toute seule ferait partir le modèle loin de sa capsule.
///
/// Ajouté automatiquement par ThirdPersonController sur l'objet qui porte l'Animator : rien à faire.
/// (Le simple fait d'avoir une fonction OnAnimatorMove empêche Unity d'appliquer le déplacement des animations.)
/// </summary>
[DisallowMultipleComponent]
public class RootMotionBlocker : MonoBehaviour
{
    private void OnAnimatorMove()
    {
        // Volontairement vide : le déplacement des animations est ignoré.
    }
}
