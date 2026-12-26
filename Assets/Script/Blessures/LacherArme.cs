using UnityEngine;

/// <summary>
/// Une balle dans les bras (docs/ZONES_DU_CORPS.md, partie 3) : l'arme tombe, se baisse ou devient plus dure à tenir.
/// L'arme lâchée devient un vrai objet, avec les balles qui lui restent. Elle ne tire jamais toute seule.
/// </summary>
[RequireComponent(typeof(ArmePNJ), typeof(Blessures))]
[DisallowMultipleComponent]
public class LacherArme : MonoBehaviour
{
    private ArmePNJ arme;
    private Blessures blessures;
    private EtatBlesse etat;
    private CorpsPNJ corps;
    private MainPlaie main;

    /// <summary>Désarmé par une balle (essais, CombattantPNJ).</summary>
    public float DerniereFois { get; private set; } = float.NegativeInfinity;

    private void Awake()
    {
        arme = GetComponent<ArmePNJ>();
        blessures = GetComponent<Blessures>();
        corps = GetComponent<CorpsPNJ>();
        TryGetComponent(out etat);
    }

    private void OnEnable()
    {
        blessures.Touche += Touche;
        if (etat != null) etat.Change += Change;
    }

    private void OnDisable()
    {
        blessures.Touche -= Touche;
        if (etat != null) etat.Change -= Change;
    }

    // KO, agonie ou mort : ses doigts s'ouvrent, l'arme tombe à ses pieds
    private void Change(EtatDuCorps avant, EtatDuCorps apres)
    {
        if (apres >= EtatDuCorps.KO) Lacher(corps.Moteur.Vitesse.sqrMagnitude > 0.5f ? corps.Moteur.Vitesse : transform.forward, 0.4f);
    }

    private void Touche(ImpactBalle i, ResultatImpact r)
    {
        var t = ReglagesZones.ParDefaut.bras;
        if (i.touche.arme)
        {
            var portee = arme.EnMain ?? arme.EnMouvement;
            if (portee != null) portee.Etat.usure += t.usureParBalle;
            Lacher(i.direction, 1f);
            return;
        }
        if (r.zone == ZoneDuCorps.Cou) Lacher(i.direction, 0.5f); // ses deux mains vont à sa gorge
        if (!CalculImpact.EstUnBras(r.zone)) return;
        bool tient = i.touche.cote == (arme.MainGauche ? 0 : 1);
        if (tient)
        {
            if (r.zone is ZoneDuCorps.Main or ZoneDuCorps.AvantBras || i.degatsImpact >= ReglagesZones.ParDefaut.table.seuilLacher) Lacher(i.direction, 1f);
            else arme.Baisser(t.armeBaissee);
        }
        arme.Blesser(blessures.BrasTouche(1), blessures.BrasTouche(0));
    }

    /// <summary>L'arme tombe entre 0,5 et 2 m plus loin, à peu près dans ce sens.</summary>
    public ModeleArme Lacher(Vector3 sens, float force)
    {
        if (arme.EnMain == null && arme.EnMouvement == null) return null;
        sens.y = 0f;
        sens = Quaternion.Euler(0f, Random.Range(-45f, 45f), 0f) * (sens.sqrMagnitude > 0.001f ? sens.normalized : transform.forward);
        var porte = (arme.EnMain ?? arme.EnMouvement).Modele;
        float haut = porte != null ? Mathf.Max(0.1f, porte.transform.position.y - transform.position.y) : 1f, montee = 0.9f * force;
        float g = -Physics.gravity.y, chute = (montee + Mathf.Sqrt(montee * montee + 2f * g * haut)) / g;
        var d = ReglagesZones.ParDefaut.bras.distance;
        // Elle rebondit et glisse encore un peu après avoir touché le sol
        float loin = Mathf.Lerp(d.x, d.y, Random.Range(0.2f, 0.75f) * force) * 0.8f;
        var modele = arme.Lacher(sens * (loin / chute) + Vector3.up * montee);
        if (modele == null) return null;
        DerniereFois = Time.time;
        foreach (var c in modele.GetComponentsInChildren<Collider>(true))
            foreach (var moi in GetComponentsInChildren<Collider>(true)) Physics.IgnoreCollision(c, moi);
        return modele;
    }
}
