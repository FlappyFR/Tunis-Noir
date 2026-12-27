using UnityEngine;

/// <summary>
/// Deux systèmes séparés :
///  - le bloom disperse les balles dans un cône (posture × mouvement × tirs répétés) ;
///  - le recul déplace la visée elle-même : elle monte et part sur les côtés à chaque tir, puis revient quand on arrête de tirer.
/// </summary>
[DefaultExecutionOrder(-12)]
[RequireComponent(typeof(PostureTir))]
[DisallowMultipleComponent]
public class BloomEtRecul : MonoBehaviour
{
    private PostureTir posture;
    private float tirsAuDernierCoup;     // tirs répétés comptés au moment du dernier tir
    private float dernierTir = float.NegativeInfinity;
    private float intervalle = 0.2f;
    private float cote;                  // côté vers lequel l'arme part en ce moment, de -1 à 1
    private Vector2 vitesseDuRecul;
    private Vector2 reculVoulu, reculAffiche; // x = vers le haut, y = vers la droite, en degrés

    private ReglagesTir Reglages => posture.Reglages;

    private void Awake() => posture = GetComponent<PostureTir>();

    /// <summary>Nombre de tirs récents : reste entier en tirant vite, puis redescend à zéro.</summary>
    public float TirsRecents
    {
        get
        {
            // Plein pendant le temps d'un tir, puis retour en douceur : à zéro « retourDuBloom » secondes après le dernier tir
            float palier = Mathf.Min(intervalle + 0.02f, Reglages.retourDuBloom * 0.6f);
            float temps = Time.time - dernierTir;
            return tirsAuDernierCoup * (1f - Mathf.Clamp01((temps - palier) / (Reglages.retourDuBloom - palier)));
        }
    }

    public float EffetDesTirs => ConversionStats.TirsRepetes(TirsRecents, Reglages.ajoutParTir, Reglages.tirsRepetesMaximum);

    /// <summary>Effet du mouvement sur le bloom, selon la posture.</summary>
    public float EffetDuMouvement
    {
        get
        {
            float juge = posture.Mouvement switch
            {
                Mouvement.Immobile => 1f,
                Mouvement.Marche => Reglages.marcheAuJuge,
                _ => Reglages.courseAuJuge,
            };
            float visee = posture.Mouvement == Mouvement.Immobile ? 1f : Reglages.marcheEnVisee;
            return ConversionStats.Transition(juge, visee, posture.ProgressionVisee);
        }
    }

    /// <summary>Bloom de la posture seule, sans le mouvement ni les tirs répétés, en degrés.</summary>
    public float BloomDeBase
    {
        get
        {
            var fiche = posture.Fiche;
            if (fiche == null) return 0f;
            return ConversionStats.Transition(ConversionStats.BloomAuJuge(fiche.Precision, fiche.Mobilite),
                                              ConversionStats.BloomEnVisee(fiche.Precision), posture.ProgressionVisee);
        }
    }

    /// <summary>Ouverture TOTALE du cône de tir en ce moment, en degrés : une balle s'écarte au maximum de la moitié.</summary>
    public float BloomActuel => BloomDeBase * EffetDuMouvement * EffetDesTirs * (TirAveugle ? 2f : 1f) * Gene * Soutien;
    /// <summary>L'autre main ne soutient pas l'arme (elle tient une lampe) : plus de 1.</summary>
    public float Soutien { get; set; } = 1f;
    /// <summary>Un bras blessé ou la mauvaise main : le cône s'ouvre. 1 = rien.</summary>
    public float Gene { get; set; } = 1f;

    /// <summary>À couvert, seule l'arme dépasse : le bloom au jugé est doublé (5,93° pour le Glock 17).</summary>
    public bool TirAveugle { get; set; }

    /// <summary>Recul d'un tir en ce moment, en degrés.</summary>
    public float ReculParTir
    {
        get
        {
            var fiche = posture.Fiche;
            if (fiche == null) return 0f;
            return ConversionStats.Transition(ConversionStats.ReculAuJuge(fiche.Controle), ConversionStats.ReculEnVisee(fiche.Controle),
                                              posture.ProgressionVisee);
        }
    }

    /// <summary>Déplacement de la visée dû au recul (x = vers le haut, y = vers la droite), en degrés. Lu par la caméra.</summary>
    public Vector2 Recul => reculAffiche;

    /// <summary>Déplacement demandé par le dernier tir, en degrés.</summary>
    public Vector2 DernierCoup { get; private set; }

    /// <summary>Dévie une direction au hasard à l'intérieur du cône. ouverture : angle total, en degrés.</summary>
    public static Vector3 Disperser(Vector3 direction, float ouverture)
    {
        if (ouverture <= 0f) return direction.normalized;
        Vector2 ecart = Random.insideUnitCircle * Mathf.Tan(ouverture * 0.5f * Mathf.Deg2Rad);
        return (Quaternion.LookRotation(direction) * new Vector3(ecart.x, ecart.y, 1f)).normalized;
    }

    /// <summary>Un coup vient de partir : le cône s'ouvre et la visée monte.</summary>
    public void SignalerTir()
    {
        var fiche = posture.Fiche;
        if (fiche == null) return;
        float maximum = Reglages.ajoutParTir > 0f ? (Reglages.tirsRepetesMaximum - 1f) / Reglages.ajoutParTir : 0f;
        tirsAuDernierCoup = Mathf.Min(maximum, TirsRecents + 1f);
        dernierTir = Time.time;
        intervalle = ConversionStats.TempsEntreTirs(fiche.Cadence);

        float rafale = maximum > 0f ? Mathf.Clamp01((tirsAuDernierCoup - 1f) / Mathf.Max(1f, maximum - 1f)) : 0f;
        DernierCoup = CoupDeRecul(ReculParTir, rafale, ref cote, Reglages);
        reculVoulu += DernierCoup;
    }

    /// <summary>
    /// Déplacement de la visée pour un tir (x = vers le haut, y = vers la droite), jamais deux fois le même.
    /// Un tir isolé monte presque droit. En rafale, l'arme part aussi d'un côté, y reste quelques tirs, puis change de sens.
    /// rafale : 0 = tir isolé, 1 = rafale longue. cote : côté du moment, de -1 (gauche) à 1 (droite).
    /// </summary>
    public static Vector2 CoupDeRecul(float recul, float rafale, ref float cote, ReglagesTir reglages)
    {
        if (rafale <= 0f) cote = Random.Range(-1f, 1f);
        else if (Random.value < 0.22f) cote = -Mathf.Sign(cote) * Random.Range(0.3f, 1f);
        else cote = Mathf.Clamp(cote + Random.Range(-0.35f, 0.35f), -1f, 1f);

        float vertical = 1f + Random.Range(-1f, 1f) * reglages.variationVerticale;
        float lateral = Random.Range(-1f, 1f) * reglages.ecartHorizontal + cote * reglages.deriveLaterale * rafale;
        return new Vector2(vertical, lateral) * recul;
    }

    /// <summary>Autre arme, chute... : tout revient à zéro (la visée revient en douceur).</summary>
    public void OublierLesTirs()
    {
        tirsAuDernierCoup = 0f;
        dernierTir = float.NegativeInfinity;
    }

    /// <summary>
    /// Le joueur corrige le recul à la souris : ce qu'il descend lui-même ne redescendra pas une deuxième fois.
    /// regard : mouvement demandé (x = droite, y = haut), en degrés. Renvoie ce qu'il reste à appliquer à la caméra.
    /// </summary>
    public Vector2 Compenser(Vector2 regard)
    {
        if (regard.y < 0f && reculVoulu.x > 0f)
        {
            float pris = Mathf.Min(reculVoulu.x, -regard.y);
            reculVoulu.x -= pris;
            reculAffiche.x = Mathf.Max(0f, reculAffiche.x - pris);
            regard.y += pris;
        }
        if (regard.x * reculVoulu.y < 0f)
        {
            float pris = Mathf.Min(Mathf.Abs(reculVoulu.y), Mathf.Abs(regard.x)) * Mathf.Sign(regard.x);
            reculVoulu.y += pris;
            reculAffiche.y += pris;
            regard.x -= pris;
        }
        return regard;
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        bool redescend = Time.time - dernierTir > Mathf.Max(Reglages.delaiRetourDuRecul, intervalle * 1.2f);
        if (redescend && reculVoulu != Vector2.zero)
            reculVoulu = Vector2.MoveTowards(reculVoulu, Vector2.zero, Reglages.retourDuRecul * dt);
        if (dt <= 0f) return;
        // Ressort sans rebond : la visée démarre et s'arrête toujours en douceur, à la montée comme à la descente
        reculAffiche = Vector2.SmoothDamp(reculAffiche, reculVoulu, ref vitesseDuRecul,
                                          redescend ? Reglages.douceurDescente : Reglages.douceurMontee, float.PositiveInfinity, dt);
        if (reculVoulu == Vector2.zero && reculAffiche.sqrMagnitude < 0.00001f) reculAffiche = vitesseDuRecul = Vector2.zero;
    }
}
