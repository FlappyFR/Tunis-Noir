using UnityEngine;

/// <summary>
/// Réglages de la santé, communs à tous les personnages. Le fichier utilisé par défaut est
/// Assets/Resources/Reglages/ReglagesSante.asset.
/// </summary>
[CreateAssetMenu(menuName = "Tunis Noir/Réglages de la santé", fileName = "ReglagesSante", order = 21)]
public class ReglagesSante : ScriptableObject
{
    [Header("Points de vie")]
    [Min(1f)] public float pointsDeVieMaximum = 100f;
    [Tooltip("Nombre de segments : la vie maximale est partagée en parts égales.")]
    [Range(1, 10)] public int nombreDeSegments = 4;
    [Tooltip("À partir de ce nombre de points de vie (ou moins), le personnage est en état critique.")]
    [Min(0f)] public float seuilCritique = 25f;

    [Header("Se remplir tout seul")]
    [Tooltip("Temps sans prendre de dégâts avant que le segment entamé se remplisse, en secondes.")]
    [Min(0f)] public float attenteAvantRemplissage = 10f;
    [Tooltip("Points de vie regagnés par seconde.")]
    [Min(0f)] public float pointsParSeconde = 5f;

    [Header("Soins")]
    [Tooltip("Points rendus par un bandage.")]
    [Min(0f)] public float pointsBandage = 25f;
    [Tooltip("Temps pour poser un bandage, sur place, en secondes.")]
    [Min(0f)] public float dureeBandage = 3f;
    [Tooltip("Points rendus par la pharmacie.")]
    [Min(0f)] public float pointsPharmacie = 50f;

    /// <summary>Points de vie d'un segment.</summary>
    public float PointsParSegment => pointsDeVieMaximum / Mathf.Max(1, nombreDeSegments);

    private static ReglagesSante parDefaut;

    /// <summary>Réglages communs (dossier Resources). Des valeurs par défaut sont utilisées si le fichier a disparu.</summary>
    public static ReglagesSante ParDefaut
    {
        get
        {
            if (parDefaut == null) parDefaut = Resources.Load<ReglagesSante>("Reglages/ReglagesSante");
            if (parDefaut == null) parDefaut = CreateInstance<ReglagesSante>();
            return parDefaut;
        }
    }
}
