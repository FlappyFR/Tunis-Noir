using System;
using UnityEngine;

/// <summary>Une pièce qui peut se décrocher de la voiture (pare-chocs, capot, portière...).</summary>
[Serializable]
public class DetachablePartSettings
{
    [Tooltip("Nom exact de l'objet dans la voiture.")]
    public string partName;
    [Tooltip("Masse une fois décrochée, en kg.")]
    public float mass = 10f;
    [Tooltip("Choc reçu par la pièce (m/s) à partir duquel une fixation lâche : la pièce pend. 0 = ne pend jamais.")]
    public float loosenSpeed;
    [Tooltip("Choc reçu par la pièce (m/s) à partir duquel elle s'arrache.")]
    public float detachSpeed = 15f;
    [Tooltip("Petite pièce qui casse net sans freiner la voiture (rétroviseur) : elle n'arrête pas la voiture contre un poteau.")]
    public bool fragile;
    [Tooltip("Pièce en plastique : pas d'étincelles quand elle traîne ou glisse par terre.")]
    public bool plastic;

    [Header("Quand elle pend")]
    [Tooltip("Pend par l'extrémité la plus éloignée du choc (pare-chocs) au lieu de tourner autour de son pivot.")]
    public bool hangFromFarEnd;
    [Tooltip("Axe de la charnière, dans le repère de la voiture.")]
    public Vector3 hingeAxis = Vector3.right;
    [Tooltip("Angles extrêmes autour de l'axe, en degrés (0 = fermée). Si 0 n'est pas compris, la pièce reste entrouverte.")]
    public float minAngle, maxAngle;
    [Tooltip("Surface prise par le vent quand elle est ouverte, en m² (capot). 0 = pas d'effet.")]
    public float windArea;

    public bool CanHang => loosenSpeed > 0f && loosenSpeed < detachSpeed;
}

/// <summary>Une vitre (ou un verre de phare) qui peut casser.</summary>
[Serializable]
public class GlassSettings
{
    [Tooltip("Nom exact de l'objet dans la voiture.")]
    public string glassName;
    [Tooltip("Tempered : vitres latérales et arrière, mini-fissures puis petits grains. Laminated : pare-brise, s'étoile mais tient. Lens : phare, quelques éclats.")]
    public GlassKind kind;
    [Tooltip("Choc reçu (m/s) à partir duquel la vitre se fissure. 0 = elle ne se fissure pas, elle éclate directement.")]
    public float crackSpeed;
    [Tooltip("Choc reçu (m/s) à partir duquel la vitre éclate.")]
    public float breakSpeed = 7f;
    [Tooltip("Groupe d'éclats dans le modèle de débris. Vide = quelques petits éclats génériques (phares).")]
    public string shardGroup;
}

/// <summary>
/// Réglages des dégâts d'un modèle de voiture : pièces détachables et vitres.
/// Un fichier par modèle : pour une autre voiture, en créer un autre et changer les noms des objets.
///
/// « Choc reçu » : vitesse du choc (m/s) multipliée par la part qui atteint vraiment la pièce, selon sa distance au contact.
/// Les chocs répétés fatiguent la pièce (voir ImpactWear).
/// </summary>
[CreateAssetMenu(menuName = "Tunis Noir/Dégâts de véhicule", fileName = "VehicleDamageData")]
public class VehicleDamageData : ScriptableObject
{
    public DetachablePartSettings[] parts = new DetachablePartSettings[0];
    public GlassSettings[] glass = new GlassSettings[0];

    [Header("Verre")]
    [Tooltip("Modèle qui contient les éclats du pare-brise et les pneus crevés, placés comme sur la voiture.")]
    public GameObject debrisModel;
    [Tooltip("Groupe d'éclats réutilisé, en petit, pour les verres qui n'ont pas les leurs.")]
    public string genericShardGroup;
    [Tooltip("Part d'un choc que toutes les vitres reçoivent, même loin du contact (la caisse se tord).")]
    [Range(0f, 1f)] public float bodyFlex = 0.35f;
}

/// <summary>
/// Fatigue d'une pièce : la moitié des chocs passés s'ajoute au nouveau. Des petits chocs répétés
/// finissent donc par compter double, jamais plus : on n'arrache pas une portière à coups de pichenettes.
/// </summary>
public struct ImpactWear
{
    private float worst;

    public float Add(float load)
    {
        float total = load + 0.5f * worst;
        worst = Mathf.Max(worst, total);
        return total;
    }
}
