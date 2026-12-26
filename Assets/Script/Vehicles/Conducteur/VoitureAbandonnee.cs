using UnityEngine;

/// <summary>
/// Le conducteur a sauté : la voiture continue sur sa lancée, moteur au ralenti, au lieu de freiner toute seule comme une voiture garée.
/// Passe par les commandes prévues pour l'IA (aucune touche, aucun frein) : la conduite n'est pas modifiée.
/// S'enlève quand elle est arrêtée ou quand quelqu'un reprend le volant.
/// </summary>
[DisallowMultipleComponent]
public class VoitureAbandonnee : MonoBehaviour
{
    [Tooltip("Ce qu'elle perd en roulant toute seule, en m/s².")] [SerializeField] private float ralentissement = 1.1f;

    private CarController voiture;
    private LectureConduite conduite;
    private float braquage, depuis;

    /// <summary>À appeler quand le conducteur vient de lâcher le volant.</summary>
    public static void Laisser(Habitacle h)
    {
        var car = h.Conduite.Voiture;
        if (car.AIControlled) return; // une IA la conduit déjà
        var a = h.TryGetComponent(out VoitureAbandonnee deja) ? deja : h.gameObject.AddComponent<VoitureAbandonnee>();
        (a.voiture, a.conduite, a.depuis) = (car, h.Conduite, Time.time);
        a.braquage = Mathf.Clamp(h.Conduite.AngleRoues / Mathf.Max(1f, car.CurrentMaxSteerAngle), -1f, 1f);
        car.AIControlled = true;
        car.SetAIInput(0f, a.braquage);
        h.Conduite.PrendreLeContact(true); // il n'a pas coupé le moteur
    }

    private void FixedUpdate()
    {
        if (voiture == null) { Destroy(this); return; }
        // Le volant revient tout seul au milieu
        braquage = Mathf.MoveTowards(braquage, 0f, Time.fixedDeltaTime * 0.9f);
        // Un filet de gaz, juste assez pour que le frein moteur ne bloque pas les roues ; elle perd sa vitesse petit à petit
        float avance = conduite.Vitesse;
        bool roule = Mathf.Abs(avance) > 1f;
        voiture.SetAIInput(roule ? 0.051f * Mathf.Sign(avance) : 0f, braquage);
        if (roule && transform.up.y > 0.5f && Physics.Raycast(transform.TransformPoint(0f, 0.5f, 0f), -transform.up, 1.1f, ~0, QueryTriggerInteraction.Ignore))
            conduite.Corps.AddForce(-transform.forward * (Mathf.Sign(avance) * ralentissement), ForceMode.Acceleration);
        if (voiture.HasDriver || voiture.SpeedKmh < 2f && Time.time - depuis > 0.5f || Time.time - depuis > 30f) Destroy(this);
    }

    private void OnDestroy()
    {
        if (voiture == null) return;
        voiture.SetAIInput(0f, 0f);
        voiture.AIControlled = false;
    }
}
