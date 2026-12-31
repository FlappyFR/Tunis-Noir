using System;
using UnityEngine;

/// <summary>Ce que fait le personnage, vu par la caméra : une ligne de réglages chacun.</summary>
public enum SituationCamera { Marche, Trot, Sprint, Accroupi, AuJuge, EnVisee, ACouvert, Suspendu, Nage, SousLEau }

/// <summary>
/// Réglages de la caméra à pied (voir docs/DEPLACEMENT.md, partie 7).
/// Fichier utilisé par défaut : Assets/Resources/Reglages/ReglagesCamera.asset.
/// </summary>
[CreateAssetMenu(menuName = "Tunis Noir/Réglages de la caméra", fileName = "ReglagesCamera", order = 23)]
public class ReglagesCamera : ScriptableObject
{
    [Serializable]
    public struct Ligne
    {
        [Tooltip("Distance derrière le personnage, en mètres.")] public float distance;
        [Tooltip("Hauteur du point suivi, au-dessus des pieds, en mètres.")] public float hauteur;
        [Tooltip("Décalage sur le côté (vue par-dessus l'épaule), en mètres.")] public float decalage;
        [Tooltip("Champ de vision vertical, en degrés.")] public float champ;
        public Ligne(float d, float h, float c, float f) { distance = d; hauteur = h; decalage = c; champ = f; }
        public static Ligne Melange(in Ligne a, in Ligne b, float t) => new Ligne(
            Mathf.Lerp(a.distance, b.distance, t), Mathf.Lerp(a.hauteur, b.hauteur, t),
            Mathf.Lerp(a.decalage, b.decalage, t), Mathf.Lerp(a.champ, b.champ, t));
    }

    [Header("Une ligne par situation")]
    public Ligne marche = new Ligne(2.2f, 1.55f, 0.45f, 55f);
    public Ligne trot = new Ligne(2.55f, 1.55f, 0.40f, 58f);
    public Ligne sprint = new Ligne(3.05f, 1.50f, 0.30f, 64f);
    public Ligne accroupi = new Ligne(1.95f, 1.10f, 0.45f, 55f);
    public Ligne auJuge = new Ligne(1.9f, 1.55f, 0.50f, 55f);
    public Ligne enVisee = new Ligne(1.4f, 1.60f, 0.50f, 40f);
    public Ligne aCouvert = new Ligne(1.9f, 1.45f, 0.60f, 52f);
    public Ligne suspendu = new Ligne(2.7f, 1.40f, 0f, 58f);
    public Ligne nage = new Ligne(2.9f, 0.60f, 0f, 58f);
    public Ligne sousLEau = new Ligne(2.4f, 0.60f, 0f, 58f);

    [Header("Suivre")]
    [Tooltip("Retard à l'horizontale, en secondes.")] public float retardHorizontal = 0.08f;
    [Tooltip("Retard à la verticale, en secondes : gomme les marches.")] public float retardVertical = 0.20f;
    [Tooltip("Retard quand le corps est au sol, en secondes.")] public float retardCorpsAuSol = 0.25f;
    [Tooltip("Passer à une vue plus éloignée, en secondes.")] public float dureeEloigner = 0.4f;
    [Tooltip("Passer à une vue plus proche, en secondes.")] public float dureeRapprocher = 0.2f;
    [Range(30f, 89f)] public float limiteHaut = 70f;
    [Range(30f, 89f)] public float limiteBas = 60f;

    [Header("Murs et ruelles")]
    public float rayon = 0.2f;
    [Tooltip("Vitesse à laquelle elle recule une fois la place libre, en m/s.")] public float vitesseRecul = 2f;
    [Tooltip("Temps sans obstacle avant de reculer, en secondes.")] public float attenteAvantRecul = 0.3f;
    [Tooltip("En dessous, le personnage devient peu à peu transparent.")] public float debutTransparence = 0.8f;
    [Tooltip("En dessous, le personnage disparaît.")] public float finTransparence = 0.4f;
    [Tooltip("Largeur d'une ruelle, en mètres : en dessous, la caméra se resserre.")] public float largeurRuelle = 1.8f;
    public float distanceRuelle = 1.6f;
    public float decalageRuelle = 0.15f;
    [Tooltip("La ruelle est mesurée aussi loin devant le personnage.")] public float avanceRuelle = 2f;
    [Tooltip("Changement d'épaule, en secondes.")] public float dureeEpaule = 0.25f;
    [Tooltip("Place libre pendant ce temps avant de revenir à l'épaule choisie.")] public float attenteEpaule = 1f;

    [Header("Vie de la caméra")]
    [Tooltip("Force de tous les mouvements ci-dessous : 0 = aucun, 1 = normal.")]
    [Range(0f, 1f)] public float mouvements = 1f;
    [Tooltip("Balancement en sprint, en mètres.")] public float balancement = 0.015f;
    [Tooltip("Descente à la réception, en mètres par mètre de chute.")] public float receptionParMetre = 0.04f;
    public float receptionMaximum = 0.12f;
    public float dureeReception = 0.25f;
    [Tooltip("Champ de vision pendant une longue chute, en degrés.")] public float champChute = 68f;
    [Tooltip("Près du vide, en marchant, elle s'élève d'autant, en mètres.")] public float elevationBord = 0.2f;

    [Header("Souris et manette")]
    [Tooltip("Degrés par pixel de souris. Aucune accélération.")] public float sensibiliteSouris = 0.12f;
    [Tooltip("Stick : degrés par seconde, à l'horizontale et à la verticale.")] public Vector2 vitesseStick = new Vector2(240f, 150f);
    [Range(0f, 0.5f)] public float zoneMorte = 0.12f;
    [Tooltip("Courbe du stick : plus grand = plus précis au centre.")] public float exposantStick = 1.8f;
    public bool inverserVertical;
    [Tooltip("À la manette, en courant sans toucher au stick droit pendant ce temps, la caméra revient derrière.")]
    public float attenteRecentrage = 1.5f;
    [Tooltip("En degrés par seconde, au maximum.")] public float vitesseRecentrage = 60f;

    public Ligne De(SituationCamera s) => s switch
    {
        SituationCamera.Trot => trot,
        SituationCamera.Sprint => sprint,
        SituationCamera.Accroupi => accroupi,
        SituationCamera.AuJuge => auJuge,
        SituationCamera.EnVisee => enVisee,
        SituationCamera.ACouvert => aCouvert,
        SituationCamera.Suspendu => suspendu,
        SituationCamera.Nage => nage,
        SituationCamera.SousLEau => sousLEau,
        _ => marche,
    };

    /// <summary>En visée, la souris ralentit avec le champ de vision, pour garder la même sensation (0,70 avec 40° et 55°).</summary>
    public static float SensibiliteVisee(float champVisee, float champNormal) =>
        Mathf.Tan(champVisee * 0.5f * Mathf.Deg2Rad) / Mathf.Tan(champNormal * 0.5f * Mathf.Deg2Rad);

    private static ReglagesCamera parDefaut;

    public static ReglagesCamera ParDefaut
    {
        get
        {
            if (parDefaut == null) parDefaut = Resources.Load<ReglagesCamera>("Reglages/ReglagesCamera");
            if (parDefaut == null) parDefaut = CreateInstance<ReglagesCamera>();
            return parDefaut;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Oublier() => parDefaut = null;
}
