using UnityEngine;

/// <summary>
/// Ce que l'on voit et entend au moment de l'impact (docs/ZONES_DU_CORPS.md, partie 6) : l'os touché part dans le sens de la balle et revient en 0,3 s,
/// bruit de l'impact, cri, tache qui s'agrandit sur le vêtement. Aucun chiffre, aucun ralenti.
/// </summary>
[DefaultExecutionOrder(47)] // après l'animation et la boiterie, avant les pieds et les mains
[RequireComponent(typeof(CorpsPNJ), typeof(Blessures))]
[DisallowMultipleComponent]
public class ReactionImpact : MonoBehaviour
{
    [Tooltip("L'os part en ce temps, puis revient (s).")] [SerializeField] private Vector2 duree = new Vector2(0.05f, 0.3f);
    [Tooltip("Angle pour une balle de Glock, puis angle maximum, en degrés.")] [SerializeField] private Vector2 angle = new Vector2(9f, 17f);

    /// <summary>ReactionBalle s'occupe de la voix : ce composant ne crie plus.</summary>
    public bool VoixAilleurs { get; set; }
    /// <summary>Force du sursaut du moment, de 0 à 1 (essais).</summary>
    public float Sursaut { get; private set; }
    /// <summary>Plus grand déplacement de l'os touché depuis la dernière balle, en mètres (essais).</summary>
    public float Ecart { get; private set; }

    private CorpsPNJ corps;
    private Blessures blessures;
    private FichePNJ fiche;
    private Transform os;
    private Vector3 levier, direction;
    private float force, depuis = 99f, dernierChoc = -9f;
    private bool tronc;

    private void Awake()
    {
        corps = GetComponent<CorpsPNJ>();
        blessures = GetComponent<Blessures>();
        fiche = FichePNJ.De(gameObject);
    }

    private void Start() => corps.Ragdoll.Impact += Choc;
    private void OnEnable() { blessures.VaEtreTouche += Impact; blessures.Touche += Suite; }
    private void OnDisable() { blessures.VaEtreTouche -= Impact; blessures.Touche -= Suite; }
    private void OnDestroy() { if (corps != null && corps.Ragdoll != null) corps.Ragdoll.Impact -= Choc; }

    /// <summary>Hauteur de sa voix : toujours la même pour cette personne.</summary>
    public float Ton => Mathf.Lerp(0.9f, 1.1f, fiche.Hasard(20));

    private void Impact(ImpactBalle i, ResultatImpact r)
    {
        var s = SonsDuCorps.ParDefaut;
        if (i.type is TypeDeDegats.Feu or TypeDeDegats.Explosion) return;
        // Corps, gilet, casque, arme : on les reconnaît les yeux fermés
        SonsDuJeu.Jouer(i.touche.arme ? s.impactArme : r.arreteeParLeCasque ? s.impactCasque : r.retenueParLeGilet ? s.impactGilet : s.impactCorps, i.point, 2f, r.arreteeParLeCasque ? 50f : 35f);
        if (i.touche.arme || r.arreteeParLeCasque) EffetsDeTir.Impact(i.point, i.touche.normale, i.direction, MatiereTouchee.Metal);
        else if (r.retenueParLeGilet) EffetsDeTir.Impact(i.point, i.touche.normale, i.direction, MatiereTouchee.Terre);
        if (corps.Debout && i.touche.os != null)
        {
            os = i.touche.os;
            tronc = CalculImpact.Rang(r.zone) is 2 or >= 4 and <= 7 || r.zone == ZoneDuCorps.Epaule;
            // Le tronc tourne autour du bassin, un membre autour de son articulation
            levier = i.point - (tronc ? corps.Squelette.Bassin.position : os.position);
            direction = i.direction;
            force = Mathf.Min(angle.y, angle.x * i.degatsImpact / 18.49f * (i.touche.arme ? 0.4f : 1f));
            depuis = 0f;
            Ecart = 0f;
        }
        if (!r.arreteeParLeCasque && !r.retenueParLeGilet && !i.touche.arme && i.type is TypeDeDegats.Balle or TypeDeDegats.Lame && blessures.DernierePlaie != null) Sang.SurLeCorps(blessures.DernierePlaie, r.saignement);
    }

    private void Suite(ImpactBalle i, ResultatImpact r)
    {
        // Le cerveau et le cœur touchés : aucun cri. Le silence dit tout
        if (VoixAilleurs || i.touche.arme || blessures.Sante.Issue == Issue.Mort) return;
        var s = SonsDuCorps.ParDefaut;
        Crier(CalculImpact.EstUneJambe(r.zone) ? s.criFort : CalculImpact.EstUnBras(r.zone) ? s.criAh : s.criBref);
    }

    /// <summary>Un son de sa bouche, avec sa voix.</summary>
    public void Crier(SonVarie son, float volume = 1f)
    {
        if (corps.Squelette.Valide) SonsDuJeu.Jouer(son, corps.Squelette.Tete.position, 2f, 45f, volume, corps.Squelette.Tete, Ton);
    }

    // Le corps qui touche le sol
    private void Choc(RagdollPart part, Collision c)
    {
        float v = Mathf.Abs(Vector3.Dot(c.relativeVelocity, c.GetContact(0).normal));
        if (v < 1.6f || Time.time - dernierChoc < 0.45f) return;
        dernierChoc = Time.time;
        SonsDuJeu.Jouer(SonsDuCorps.ParDefaut.corpsTombe, c.GetContact(0).point, 2f, 30f, Mathf.InverseLerp(1f, 5f, v));
    }

    private void LateUpdate()
    {
        if (depuis > duree.y) { Sursaut = 0f; return; }
        depuis += Time.deltaTime;
        if (os == null || !corps.Debout || !corps.Squelette.Animator.enabled) { Sursaut = 0f; return; }
        // Il part d'un coup, revient en douceur
        float t = depuis < duree.x ? Mathf.Sin(depuis / duree.x * Mathf.PI * 0.5f) : 1f - Mathf.SmoothStep(0f, 1f, (depuis - duree.x) / (duree.y - duree.x));
        Sursaut = t;
        Vector3 couple = Vector3.Cross(levier.normalized, direction);
        float a = couple.magnitude * force * t;
        if (a < 0.02f) return;
        Vector3 axe = couple.normalized, avant = os.position;
        var j = corps.Squelette.Colonne;
        if (tronc)
        {
            foreach (var o in j) o.rotation = Quaternion.AngleAxis(a / j.Length, axe) * o.rotation;
            corps.Squelette.Tete.rotation = Quaternion.AngleAxis(-a * 0.6f, axe) * corps.Squelette.Tete.rotation; // la tête résiste
            corps.Squelette.Bassin.position += direction * (0.015f * t);
        }
        else os.rotation = Quaternion.AngleAxis(a * 1.4f, axe) * os.rotation;
        Ecart = Mathf.Max(Ecart, tronc ? (os.position - avant).magnitude : a * 1.4f * Mathf.Deg2Rad * levier.magnitude);
    }
}
