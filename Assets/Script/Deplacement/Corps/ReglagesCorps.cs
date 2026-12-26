using UnityEngine;

/// <summary>
/// Mesures et réglages propres à un modèle de personnage. Changer de modèle = changer l'objet Apparence et ce fichier.
/// Laissé vide, tout est mesuré tout seul sur le modèle au lancement.
/// </summary>
[CreateAssetMenu(menuName = "Tunis Noir/Réglages d'un corps", fileName = "ReglagesCorps", order = 25)]
public class ReglagesCorps : ScriptableObject
{
    [Header("Mesures du modèle, en mètres (0 = mesuré tout seul)")]
    public float taille;
    public float longueurJambe;
    public float hauteurYeux;
    [Tooltip("Hauteur de la cheville quand le pied est à plat.")] public float hauteurCheville;
    [Tooltip("Distance entre les deux mains, bras le long du corps.")] public float ecartMains;

    [Header("Pieds")]
    [Tooltip("Un genou n'est jamais plus tendu que cette part de la jambe.")] [Range(0.9f, 1f)] public float extensionMaximum = 0.98f;
    [Tooltip("Inclinaison maximale du pied sur une pente, en degrés.")] public float inclinaisonPied = 30f;
    [Tooltip("Le bassin ne descend jamais plus, en mètres.")] public float descenteBassin = 0.35f;
    [Tooltip("Souplesse du bassin, en secondes.")] public float lissageBassin = 0.1f;
    [Tooltip("Un pied posé se libère s'il s'éloigne de plus, en mètres.")] public float ecartVerrou = 0.15f;
    [Tooltip("Asymétrie entre les deux jambes : personne ne marche de façon parfaitement régulière.")] [Range(0f, 0.05f)] public float asymetrie = 0.03f;

    /// <summary>Remplit les mesures laissées à zéro, d'après la pose en T du modèle.</summary>
    public void Completer(Animator a)
    {
        Transform Os(HumanBodyBones b) => a.GetBoneTransform(b);
        Vector3 P(HumanBodyBones b) => a.transform.InverseTransformPoint(Os(b).position);
        if (longueurJambe <= 0f)
            longueurJambe = Vector3.Distance(Os(HumanBodyBones.LeftUpperLeg).position, Os(HumanBodyBones.LeftLowerLeg).position)
                          + Vector3.Distance(Os(HumanBodyBones.LeftLowerLeg).position, Os(HumanBodyBones.LeftFoot).position);
        if (hauteurCheville <= 0f) hauteurCheville = Mathf.Max(0.02f, P(HumanBodyBones.LeftFoot).y);
        if (hauteurYeux <= 0f) hauteurYeux = P(HumanBodyBones.Head).y + 0.10f;
        if (taille <= 0f) taille = P(HumanBodyBones.Head).y + 0.22f;
        if (ecartMains <= 0f) ecartMains = Vector3.Distance(Os(HumanBodyBones.LeftUpperArm).position, Os(HumanBodyBones.RightUpperArm).position) + 0.12f;
    }
}
