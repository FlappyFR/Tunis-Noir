using UnityEngine;

/// <summary>
/// L'Apparence d'un personnage : le modèle, posé en enfant de la Logique (déplacement, commandes, santé).
/// Pour changer de personnage : menu Tunis Noir > Personnage > Changer l'apparence du joueur. Aucun code à toucher.
/// </summary>
[DisallowMultipleComponent]
public class ApparencePersonnage : MonoBehaviour
{
    [Tooltip("Mesures de ce modèle. Vide = mesurées toutes seules au lancement.")]
    public ReglagesCorps reglages;
    [Tooltip("À remplacer avant la sortie du jeu.")]
    public bool provisoire = true;
    public string source;
    public string lien;
}
