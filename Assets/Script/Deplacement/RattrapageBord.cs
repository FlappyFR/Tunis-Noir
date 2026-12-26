using UnityEngine;

/// <summary>
/// Un saut un peu court n'est plus une chute : en l'air, il attrape le bord à portée (docs/DEPLACEMENT.md, partie 4).
/// Bas : il pose le pied ou se hisse dans l'élan. Haut : il reste suspendu. Trop vite : ses doigts glissent.
/// Fait aussi lâcher prise quand un choc de 20 points ou plus arrive pendant un geste d'escalade.
/// </summary>
[DefaultExecutionOrder(-7)]
[RequireComponent(typeof(DetecteurObstacle), typeof(Suspension), typeof(Grimper))]
[DisallowMultipleComponent]
public class RattrapageBord : MonoBehaviour
{
    [Tooltip("Le bord doit être à moins de cette distance devant lui, en mètres.")] [SerializeField] private float portee = 0.4f;
    [Tooltip("Hauteurs du bord au-dessus des pieds : pied posé, se hisser, se hisser haut, suspendu.")] [SerializeField] private Vector4 hauteurs = new Vector4(0.35f, 1f, 1.6f, 2.1f);
    [SerializeField] private float dureeBas = 0.8f, dureeHaut = 1.1f, dureePrise = 0.45f;
    [SerializeField] private float souffleMinimum = 10f, coutSouffle = -8f;
    [Tooltip("Plus vite que cela vers le bas, ses doigts glissent (m/s).")] [SerializeField] private float vitesseMaximum = 9f;
    [Tooltip("Les bras se lèvent ce temps avant le contact.")] [SerializeField] private float anticipation = 0.15f;
    [Tooltip("Après avoir lâché un bord, le suivant doit être au moins aussi bas.")] [SerializeField] private float ecartEntreBords = 1f;
    [Tooltip("Dégâts d'un coup qui font lâcher prise.")] [SerializeField] private float degatsPourLacher = 20f;

    public bool EnCours => prise.EnCours || pied.EnCours;
    /// <summary>Les bras sont levés vers un bord qui arrive.</summary>
    public bool SePrepare { get; private set; }
    /// <summary>Nombre de fois où les doigts ont glissé (tests).</summary>
    public int Glissades { get; private set; }
    /// <summary>Hauteur du bord au moment du dernier contact, depuis les pieds.</summary>
    public float DerniereHauteur { get; private set; }

    private MoteurDeplacement moteur;
    private GestionnaireEtats etats;
    private AnimationCorps corps;
    private DetecteurObstacle detecteur;
    private PrisesAuBord prises;
    private Suspension suspension;
    private Grimper grimper;
    private Saut saut;
    private SautAgressif agressif;
    private Regard regard;
    private InventaireArmes inventaire;
    private Sante sante;
    private Etat prise, pied;
    private Bord bord;
    private readonly Vector3[] tenues = new Vector3[2];
    private Vector3 depart, elan, cible;
    private Quaternion rotationDepart;
    private float sautDemande = float.NegativeInfinity, refuse = float.NegativeInfinity, vieAvant = -1f, bordGlisse = float.NaN, retardMain;
    private bool elanContinue, lache;

    private void Awake()
    {
        moteur = GetComponent<MoteurDeplacement>();
        etats = GetComponent<GestionnaireEtats>();
        corps = GetComponent<AnimationCorps>();
        detecteur = GetComponent<DetecteurObstacle>();
        prises = GetComponent<PrisesAuBord>();
        suspension = GetComponent<Suspension>();
        grimper = GetComponent<Grimper>();
        saut = GetComponent<Saut>();
        agressif = GetComponent<SautAgressif>();
        regard = GetComponent<Regard>();
        prise = new Etat("Se rattrape à un bord", Priorites.Geste) { PiloteLeCorps = true, PrendLeHaut = true, PartEngagee = 2f, Duree = dureePrise, IK = new Poids(0f, 0.6f, 1f, 0f), Fin = FinirLaPrise };
        pied = new Etat("Pied sur le bord", Priorites.Geste) { PiloteLeCorps = true, PrendLeHaut = true, PartEngagee = 1f, Duree = 0.2f, IK = new Poids(0f, 0.4f, 0f, 0f), Fin = _ => { moteur.SePoser(); moteur.ImposerVitesse(elan * 0.6f); corps.FinirLeGeste(0.2f); corps.Amortir(0.16f, 0.5f); } };
    }

    private void Start()
    {
        sante = GetComponent<Sante>();
        if (sante != null) { sante.SanteChangee += SurSante; vieAvant = sante.PointsDeVie; }
        inventaire = GetComponent<InventaireArmes>();
    }

    private void OnDestroy() { if (sante != null) sante.SanteChangee -= SurSante; }

    // Un coup de 20 points ou plus pendant l'escalade : il lâche prise. Moins : il encaisse et continue.
    private void SurSante(float a, float b, float c)
    {
        float perte = vieAvant - sante.PointsDeVie;
        vieAvant = sante.PointsDeVie;
        if (perte < degatsPourLacher) return;
        grimper.LacherPrise();
        if (TryGetComponent<Descendre>(out var d)) d.LacherPrise();
        suspension.Lacher();
        if (prise.EnCours) etats.Interrompre(prise);
        refuse = Time.time + 0.5f;
    }

    /// <summary>Appui sur saut en l'air : s'il attrape un bord juste après, il remonte d'un seul élan.</summary>
    public void DemanderUnElan() => sautDemande = Time.time;

    /// <summary>Touche « lâcher » : pas de prise pendant un instant.</summary>
    public void Refuser()
    {
        refuse = Time.time + 0.6f;
        if (prise.EnCours) lache = true;
    }

    private void Update()
    {
        if (prise.EnCours) { Accrocher(); return; }
        if (pied.EnCours) { PoserLePied(); return; }
        SePrepare = false;
        if (!moteur.enabled || moteur.AuSol || moteur.Pilote) { bordGlisse = float.NaN; return; }
        if (etats.Corps != null && etats.Corps.Priorite >= Priorites.Geste && !(agressif != null && agressif.EnVol)) return;
        if (Time.time < refuse) return;

        Vector3 v = moteur.Vitesse, vers = v.sqrMagnitude > 0.25f ? v.normalized : moteur.DirectionVoulue.sqrMagnitude > 0.01f ? moteur.DirectionVoulue.normalized : transform.forward;
        float loin = portee + v.magnitude * anticipation;
        if (!detecteur.MesurerEnLAir(vers, loin, hauteurs.w + 0.05f + Mathf.Max(0f, moteur.VitesseVerticale) * anticipation, out Bord b)) return;
        // Plongeon vers un obstacle bas posé sur le même sol : SautAgressif s'appuie dessus, ce n'est pas un bord à attraper
        if (agressif != null && agressif.EnVol && moteur.Rayon(transform.position + Vector3.up * 0.2f, Vector3.down, 1.8f, out var sol) && b.point.y - sol.point.y <= agressif.ObstacleBas) return;
        // Il tire dans l'autre sens : il ne veut pas s'accrocher
        if (moteur.DirectionVoulue.sqrMagnitude > 0.01f && Vector3.Dot(moteur.DirectionVoulue.normalized, -b.normale) < -0.2f) return;
        if (moteur.Souffle.Valeur < souffleMinimum) return;
        if (b.point.y > suspension.DernierBordLache - ecartEntreBords) return;
        if (Mathf.Abs(b.point.y - bordGlisse) < 0.1f) return;
        // De balcon en balcon : il se laisse tomber jusqu'à pendre au suivant, il ne remonte pas dessus
        if (!float.IsPositiveInfinity(suspension.DernierBordLache) && moteur.VitesseVerticale < 0f && b.hauteur <= hauteurs.z) return;
        // Pas encore en montée au-dessus du bord : sauter sur une caisse reste un saut
        float distance = Vector3.Dot(transform.position - b.point, b.normale), vMur = Mathf.Max(0f, Vector3.Dot(v, -b.normale));
        float temps = Mathf.Max(0f, distance - portee) / Mathf.Max(0.5f, vMur);
        float h = b.hauteur - (moteur.VitesseVerticale * temps - 0.5f * moteur.Reglages.gravite * temps * temps);
        if (distance > portee)
        {
            if (temps <= anticipation && h > hauteurs.x && h <= hauteurs.w) Preparer(b);
            return;
        }
        h = b.hauteur;
        DerniereHauteur = h;
        if (h <= 0.02f || h > hauteurs.w) return;
        // Il monte encore assez pour passer au-dessus : le saut continue
        float gagne = moteur.VitesseVerticale > 0f ? moteur.VitesseVerticale * moteur.VitesseVerticale / (2f * moteur.Reglages.gravite) : 0f;
        if (h <= hauteurs.x && gagne > h + 0.05f) return;
        // Il tombe trop vite pour simplement poser le pied : ce seront les mains, un peu plus bas
        if (h <= hauteurs.x && moteur.VitesseVerticale < -5f) return;
        if (moteur.VitesseVerticale < -vitesseMaximum) { Glisser(b); return; }
        Attraper(b, h);
    }

    private void Preparer(in Bord b)
    {
        SePrepare = true;
        if (corps.GesteEnCours != Geste.RattraperBord) corps.Jouer(Geste.RattraperBord, 0.13f, 0f, 0f);
        if (regard != null) regard.Attirer(1, b.point, 0.3f);
        // Une arme à la main : elle est rangée
        if (inventaire != null && inventaire.CaseVoulue != 0) inventaire.Choisir(0);
    }

    private void Attraper(in Bord b, float h)
    {
        if (agressif != null) agressif.Annuler();
        bool elanVoulu = Time.time - sautDemande < 0.3f;
        if (h <= hauteurs.x)
        {
            if (!etats.Demander(pied)) return;
            (bord, depart, elan, rotationDepart) = (b, transform.position, Vector3.ClampMagnitude(moteur.Vitesse, 5.5f), transform.rotation);
            cible = b.point - b.normale * 0.3f;
            saut.Oublier();
            corps.Jouer(Geste.Trebucher, 0.12f, 1.2f, 0.05f);
            return;
        }
        if (inventaire != null && inventaire.CaseVoulue != 0) inventaire.Choisir(0);
        moteur.Souffle.Changer(coutSouffle);
        if (regard != null) regard.Attirer(1, b.point, 0.4f);
        if (h <= hauteurs.z && b.accroupi)
        {
            bool bas = h <= hauteurs.y;
            if (grimper.Monter(b, bas ? Geste.Monter : Geste.SeHisser, bas ? dureeBas : dureeHaut, 0f, 0.12f)) return;
        }
        // Du bout des doigts
        if (!etats.Demander(prise)) return;
        saut.Oublier();
        bord = b;
        elanContinue = elanVoulu;
        lache = false;
        for (int c = 0; c < 2; c++)
            if (!Trouver(b, c, out tenues[c])) { etats.Interrompre(prise); return; }
        depart = transform.position;
        rotationDepart = transform.rotation;
        cible = suspension.Place(b);
        // Il garde son élan : vers le bas en entier, vers le mur juste assez pour que les pieds amortissent
        float vMur = Mathf.Clamp(Vector3.Dot(moteur.Vitesse, -b.normale), 0f, 1.1f);
        elan = -b.normale * vMur + b.Droite * Mathf.Clamp(Vector3.Dot(moteur.Vitesse, b.Droite), -1f, 1f) + Vector3.up * Mathf.Clamp(moteur.VitesseVerticale, -3f, 2f);
        retardMain = moteur.VitesseSol > 5f ? 0.08f : 0f;
        // Plus il arrive vite, plus les jambes se balancent
        corps.Jouer(Geste.RattraperBord, 0.08f, 1f, Mathf.Lerp(0.3f, 0.06f, Mathf.InverseLerp(1f, 4.5f, moteur.VitesseSol)));
    }

    // La place est prise : la main cherche jusqu'à 40 cm sur le côté
    private bool Trouver(in Bord b, int c, out Vector3 point)
    {
        float cote = (c == 0 ? -1f : 1f) * prises.demiEcart;
        foreach (float d in new[] { 0f, 0.2f, -0.2f, 0.4f, -0.4f })
        {
            if (!detecteur.Main(b, cote + d, out point)) continue;
            if (!Occupe(point)) return true;
        }
        point = default;
        return false;
    }

    private bool Occupe(Vector3 p)
    {
        var autour = Physics.OverlapSphere(p + Vector3.up * 0.07f - bord.normale * 0f, 0.05f, moteur.Decor, QueryTriggerInteraction.Ignore);
        foreach (var c in autour) if (!moteur.EstAMoi(c) && c != bord.objet && c.ClosestPoint(p + Vector3.up * 0.07f).y > p.y + 0.04f) return true;
        return false;
    }

    private void Accrocher()
    {
        float T = prise.Duree, t = prise.Temps, u = Mathf.Clamp01(t / T), u2 = u * u, u3 = u2 * u;
        Vector3 p = depart * (1f - 3f * u2 + 2f * u3) + cible * (3f * u2 - 2f * u3) + elan * (T * (u - 2f * u2 + u3));
        transform.SetPositionAndRotation(p, Quaternion.Slerp(rotationDepart, Quaternion.LookRotation(-bord.normale), Mathf.SmoothStep(0f, 1f, t / 0.2f)));
        for (int c = 0; c < 2; c++) if (c == 1 || t >= retardMain) prises.Tenir(c, tenues[c], 1f, 0.05f);
        prises.Mur(bord, t > 0.1f);
        if (Time.time - sautDemande < 0.3f) elanContinue = true;
        // Remonter d'un seul élan
        if (elanContinue && t > 0.12f && bord.accroupi)
        {
            etats.Terminer(prise);
            if (grimper.Remonter(bord, true)) return;
        }
        else if (u < 1f) return;
        else etats.Terminer(prise);
        if (lache || !suspension.Commencer(bord, tenues[0], tenues[1])) { suspension.Retenir(bord); suspension.Tomber(); }
    }

    private void FinirLaPrise(bool interrompu)
    {
        if (!interrompu) return;
        suspension.Retenir(bord);
        moteur.QuitterLeSol();
        corps.FinirLeGeste(0.15f);
    }

    private void PoserLePied()
    {
        float u = Mathf.Clamp01(pied.Progression), s = Mathf.SmoothStep(0f, 1f, u);
        Vector3 p = Vector3.Lerp(depart, new Vector3(cible.x, depart.y, cible.z), u);
        p.y = Mathf.Lerp(depart.y, cible.y, Mathf.Sin(u * Mathf.PI * 0.5f));
        transform.position = p;
        if (u >= 0.9999f) etats.Terminer(pied);
    }

    // Trop vite : les doigts raclent le bord, il ralentit et continue de tomber
    private void Glisser(in Bord b)
    {
        Glissades++;
        bordGlisse = b.point.y;
        moteur.Souffle.Changer(coutSouffle);
        moteur.ImposerVitesse(moteur.Vitesse * 0.3f, moteur.VitesseVerticale * 0.5f);
        moteur.AllegerLaChute(0.25f);
        corps.Jouer(Geste.RattraperBord, 0.08f, 1.4f, 0.1f);
        for (int c = 0; c < 2; c++) if (detecteur.Main(b, (c == 0 ? -1f : 1f) * prises.demiEcart, out Vector3 p)) { prises.Mur(b, false); prises.Tenir(c, p, 1f, 0.05f); }
    }
}
