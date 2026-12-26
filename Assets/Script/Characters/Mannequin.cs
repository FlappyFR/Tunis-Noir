using UnityEngine;

/// <summary>
/// Mannequin d'entraînement : 100 points de vie qui ne remontent pas tout seuls (case « Se Remplit Seul » décochée dans Sante).
/// Il bouge un peu à chaque balle, bascule quand il est hors de combat, puis se relève à neuf.
/// </summary>
[RequireComponent(typeof(Sante))]
[DisallowMultipleComponent]
public class Mannequin : MonoBehaviour, ICibleVivante
{
    [Tooltip("Collision de la tête (dégâts × 2,5). Toutes les autres comptent comme le corps.")]
    [SerializeField] private Collider tete;
    [Tooltip("Partie qui bascule quand il est hors de combat (son point d'attache est au sol).")]
    [SerializeField] private Transform bascule;
    [Tooltip("Temps au sol avant de se relever à neuf, en secondes. 0 = il reste au sol.")]
    [Min(0f)] [SerializeField] private float tempsAvantDeSeRelever = 4f;

    public Sante Sante { get; private set; }

    private float angle, vitesse, tombeLe;
    private Quaternion auRepos;

    private void Awake()
    {
        Sante = GetComponent<Sante>();
        if (bascule != null) auRepos = bascule.localRotation;
    }

    private void OnEnable() => Sante.HorsDeCombat += SurHorsDeCombat;
    private void OnDisable() => Sante.HorsDeCombat -= SurHorsDeCombat;

    private void SurHorsDeCombat(Sante personnage, GameObject auteur) => tombeLe = Time.time;

    public ZoneTouchee ZoneDe(Collider collider, Vector3 point, Vector3 direction) =>
        collider == tete ? ZoneTouchee.Tete : ZoneTouchee.Corps;

    public void ToucheParBalle(in ImpactBalle impact)
    {
        EffetsDeTir.Impact(impact.point, -impact.direction, impact.direction, MatiereTouchee.Bois);
        ImpactsDeBalles.Laisser(impact.collider, impact.point, -impact.direction, MatiereTouchee.Bois);
        // Poussé en arrière si la balle vient de devant, en avant sinon
        vitesse += impact.poussee * 9f * -Mathf.Sign(Vector3.Dot(impact.direction, transform.forward));
        Sante.RecevoirDegats(impact.degats, impact.tireur);
    }

    private void Update()
    {
        if (Sante.EstHorsDeCombat && tempsAvantDeSeRelever > 0f && Time.time - tombeLe >= tempsAvantDeSeRelever)
        {
            Sante.RemettreANeuf();
            ImpactsDeBalles.Effacer(transform);
        }
        if (bascule == null) return;

        float cible = Sante.EstHorsDeCombat ? 84f : 0f;
        if (vitesse == 0f && Mathf.Approximately(angle, cible)) return;
        // Un ressort amorti : il vacille sous l'impact et revient droit
        float dt = Mathf.Min(Time.deltaTime, 0.03f);
        vitesse += ((cible - angle) * 60f - vitesse * 9f) * dt;
        angle = Mathf.Clamp(angle + vitesse * dt, -20f, 86f);
        if (Mathf.Abs(cible - angle) < 0.02f && Mathf.Abs(vitesse) < 0.05f) { angle = cible; vitesse = 0f; }
        bascule.localRotation = auRepos * Quaternion.AngleAxis(-angle, Vector3.right);
    }
}
