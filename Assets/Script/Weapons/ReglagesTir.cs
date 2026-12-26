using UnityEngine;

/// <summary>
/// Réglages du tir communs à toutes les armes. Le fichier utilisé par défaut est
/// Assets/Resources/Reglages/ReglagesTir.asset : le modifier change toutes les armes.
/// </summary>
[CreateAssetMenu(menuName = "Tunis Noir/Réglages du tir", fileName = "ReglagesTir", order = 20)]
public class ReglagesTir : ScriptableObject
{
    [Header("Balle")]
    [Tooltip("Distance maximale d'une balle, en mètres.")]
    [Min(1f)] public float distanceMaximale = 150f;
    [Tooltip("Dégâts à la tête, multipliés par cette valeur.")]
    [Min(0f)] public float multiplicateurTete = 2.5f;
    [Tooltip("Dégâts au corps, multipliés par cette valeur.")]
    [Min(0f)] public float multiplicateurCorps = 1f;
    [Tooltip("Poussée donnée à ce qui est touché (objets, corps au sol), en N·s. Réel : 3 pour une balle de 9 mm.")]
    [Min(0f)] public float pousseeImpact = 5f;
    [Tooltip("Couches que les balles peuvent toucher.")]
    public LayerMask couchesTouchables = Physics.DefaultRaycastLayers;

    [Header("Impacts")]
    [Tooltip("Nombre de trous de balles gardés dans le monde. Au-delà, le plus ancien disparaît. 0 = aucun.")]
    [Range(0, 300)] public int trousMaximum = 120;
    [Tooltip("Bruit sec d'une balle qui frappe un décor ou une voiture.")]
    public SonVarie sonImpact = new SonVarie { volume = 0.5f, variation = 0.1f };
    [Tooltip("Sifflement d'une balle qui rebondit, sur la pierre et le métal.")]
    public SonVarie sonRicochet = new SonVarie { volume = 0.55f, variation = 0.07f };
    [Tooltip("Chance de ricochet quand la balle arrive bien en face, puis quand elle arrive très en biais.")]
    public Vector2 chanceDeRicochet = new Vector2(0.08f, 0.8f);

    [Header("Effet du mouvement sur le bloom")]
    [Min(1f)] public float marcheAuJuge = 1.15f;
    [Min(1f)] public float marcheEnVisee = 1.4f;
    [Min(1f)] public float courseAuJuge = 1.4f;

    [Header("Effet des tirs répétés sur le bloom")]
    [Tooltip("Part du bloom ajoutée par tir (0,15 = 15 %).")]
    [Min(0f)] public float ajoutParTir = 0.15f;
    [Tooltip("Le bloom ne dépasse jamais cette multiplication.")]
    [Min(1f)] public float tirsRepetesMaximum = 2f;
    [Tooltip("Temps sans tirer pour que le bloom revienne à la normale, en secondes.")]
    [Min(0.01f)] public float retourDuBloom = 0.4f;

    [Header("Retour au repos après un tir au jugé")]
    [Tooltip("Aucun tir depuis ce temps, joueur immobile ou non, en secondes.")]
    [Min(0f)] public float reposSansTirer = 2f;
    [Tooltip("Marche ou course sans tirer pendant ce temps, en secondes.")]
    [Min(0f)] public float reposEnMarchant = 1f;
    [Tooltip("Temps pour baisser l'arme, en secondes.")]
    [Min(0.01f)] public float dureeBaisser = 0.3f;

    [Header("Recul")]
    [Tooltip("Écart horizontal au hasard à chaque tir, en part du recul vertical (0,3 = 30 %).")]
    [Range(0f, 1f)] public float ecartHorizontal = 0.3f;
    [Tooltip("En tirant vite, l'arme part en plus d'un côté pendant quelques tirs, puis peut changer de sens. " +
             "Part du recul vertical, atteinte après plusieurs tirs rapprochés. 0 = jamais.")]
    [Range(0f, 1.5f)] public float deriveLaterale = 0.45f;
    [Tooltip("Force de chaque tir au hasard : 0,18 = de 18 % plus faible à 18 % plus fort. La moyenne ne change pas.")]
    [Range(0f, 0.6f)] public float variationVerticale = 0.18f;
    [Tooltip("Vitesse à laquelle la visée redescend quand on arrête de tirer, en degrés par seconde.")]
    [Min(0f)] public float retourDuRecul = 6f;
    [Tooltip("On considère que le joueur a arrêté de tirer après ce temps sans tir, en secondes.")]
    [Min(0f)] public float delaiRetourDuRecul = 0.25f;
    [Tooltip("Douceur de la montée de la visée à chaque tir, en secondes : départ et arrivée progressifs. Plus petit = plus sec.")]
    [Range(0.01f, 0.2f)] public float douceurMontee = 0.05f;
    [Tooltip("Douceur de la redescente, en secondes : départ et arrivée progressifs.")]
    [Range(0.01f, 0.4f)] public float douceurDescente = 0.14f;

    [Header("Recharge")]
    [Tooltip("Coché : l'arme se recharge toute seule quand on tire et que le chargeur est vide (s'il reste des balles en réserve).")]
    public bool rechargeAutomatique = true;
    [Tooltip("Temps entre la dernière balle et le début de la recharge automatique, en secondes.")]
    [Min(0f)] public float delaiRechargeAutomatique = 0.35f;

    [Header("Enrayage")]
    [Tooltip("Temps pour débloquer une arme enrayée avec la touche de recharge, en secondes.")]
    [Min(0f)] public float dureeDeblocage = 1.5f;

    [Header("Changer d'arme")]
    [Tooltip("Temps pour ranger l'arme en main, en secondes.")]
    [Min(0f)] public float dureeRanger = 0.3f;
    [Tooltip("Temps pour sortir la nouvelle arme, en secondes.")]
    [Min(0f)] public float dureeSortir = 0.5f;

    private static ReglagesTir parDefaut;

    /// <summary>Réglages communs (dossier Resources). Des valeurs par défaut sont utilisées si le fichier a disparu.</summary>
    public static ReglagesTir ParDefaut
    {
        get
        {
            if (parDefaut == null) parDefaut = Resources.Load<ReglagesTir>("Reglages/ReglagesTir");
            if (parDefaut == null) parDefaut = CreateInstance<ReglagesTir>();
            return parDefaut;
        }
    }
}
