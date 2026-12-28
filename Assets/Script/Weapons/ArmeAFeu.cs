using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Tir, recharge et enrayage de l'arme en main, quelle qu'elle soit.
///
/// Ne lit pas le clavier : reçoit des ordres (Tirer, Recharger, Viser). Le joueur les donne avec CommandesArmes ;
/// un PNJ armé pourra utiliser exactement le même script.
/// </summary>
[DefaultExecutionOrder(-10)]
[RequireComponent(typeof(PostureTir), typeof(BloomEtRecul))]
[DisallowMultipleComponent]
public class ArmeAFeu : MonoBehaviour
{
    [Tooltip("Les yeux du tireur : c'est de là que part le regard qui donne le point visé. " +
             "Pour le joueur, la caméra (trouvée automatiquement).")]
    [SerializeField] private Transform regard;

    public FicheArme Fiche { get; private set; }
    public EtatArme Etat { get; private set; }
    public ModeleArme Modele { get; private set; }
    public bool AUneArme => Fiche != null;

    /// <summary>Vrai : aucun tir possible (roue des armes ouverte, par exemple).</summary>
    public bool TirBloque { get; set; }
    /// <summary>L'arme est redressée contre le corps parce qu'un mur est trop près : elle ne peut pas tirer (réglé par TenueArme).</summary>
    public bool Repliee { get; set; }
    public bool EnRecharge { get; private set; }
    public bool EnDeblocage { get; private set; }
    public bool Occupee => EnRecharge || EnDeblocage;
    /// <summary>Avancement de la recharge ou du déblocage, de 0 à 1.</summary>
    public float Progression => Occupee && duree > 0f ? Mathf.Clamp01(ecoule / duree) : 0f;
    /// <summary>La recharge en cours a commencé avec un chargeur vide (il faut réarmer la culasse).</summary>
    public bool RechargeAVide { get; private set; }
    /// <summary>Un clic est gardé en mémoire : le coup part dès que l'arme est levée.</summary>
    public bool TirEnAttente { get; private set; }
    /// <summary>Point visé, au centre de l'écran. Mis à jour à chaque image.</summary>
    public Vector3 PointVise { get; private set; }
    public Transform Regard { get => regard; set => regard = value; }

    /// <summary>Résultat du dernier tir (panneau de test et tests).</summary>
    public TirEffectue DernierTir { get; private set; }

    public struct TirEffectue
    {
        public double moment;
        public float bloom;          // ouverture du cône au moment du tir, en degrés
        public Vector3 depart, direction, point;
        public Collider touche;      // null : la balle s'est perdue
        public ZoneTouchee zone;
        public float distance, degats;
        public Sante sante;          // null : rien de vivant (ni véhicule)
        /// <summary>Zone précise et résultat, pour une personne découpée en zones (Blessures).</summary>
        public ZoneDuCorps zoneDuCorps;
        public ResultatImpact resultat;
        public float degatsImpact;
    }

    /// <summary>Un coup vient de partir.</summary>
    public event Action<TirEffectue> Tir;
    /// <summary>Clic sans tir : chargeur vide ou arme enrayée.</summary>
    public event Action ClicAVide;
    public event Action Enrayage;
    /// <summary>Balles, réserve, enrayage ou recharge ont changé (pour l'affichage).</summary>
    public event Action MunitionsChangees;

    /// <summary>Un bras blessé : la recharge dure plus longtemps. 1 = rien.</summary>
    public float LenteurRecharge { get; set; } = 1f;
    /// <summary>Tirage au sort de l'enrayage, entre 0 et 1. Remplaçable par les tests.</summary>
    [NonSerialized] public Func<float> tirageEnrayage;

    /// <summary>À couvert : le coup attend que ce soit vrai (corps penché, arme sortie). Vide = toujours prêt.</summary>
    [NonSerialized] public Func<bool> Pret;
    /// <summary>À couvert : le bras part d'ici (épaule penchée, poignet sorti), pour savoir si un mur gêne le canon. Vide = l'épaule normale.</summary>
    [NonSerialized] public Transform OrigineDuBras;
    private CorpsTouchable corpsTouche;
    private CorpsTouchable.Touche detailDuCorps;

    private PostureTir posture;
    private BloomEtRecul bloom;
    private bool etaitLevee;
    private float rechargeAuto = -1f; // moment où la recharge automatique commence, -1 = aucune
    private double prochainTir;
    private float ecoule, duree;
    private static readonly RaycastHit[] touches = new RaycastHit[64];

    private ReglagesTir Reglages => posture.Reglages;

    private void Awake()
    {
        posture = GetComponent<PostureTir>();
        bloom = GetComponent<BloomEtRecul>();
        posture.PostureChangee += SurPostureChangee;
    }

    private void OnDestroy() => posture.PostureChangee -= SurPostureChangee;
    private void OnDisable() => Interrompre();

    // Bruit de l'arme qu'on lève ou qu'on baisse
    private void SurPostureChangee(Posture nouvelle)
    {
        bool levee = nouvelle != Posture.AuRepos;
        if (levee == etaitLevee) return;
        etaitLevee = levee;
        if (Modele == null) return;
        if (levee) Modele.JouerLever(); else Modele.JouerBaisser();
    }

    /// <summary>Prend une arme en main (au repos), ou null pour les mains nues. L'état appartient à l'inventaire.</summary>
    public void Equiper(FicheArme fiche, EtatArme etat, ModeleArme modele)
    {
        Interrompre();
        Fiche = fiche;
        Etat = fiche != null ? etat : null;
        Modele = fiche != null ? modele : null;
        prochainTir = 0;
        bloom.OublierLesTirs();
        posture.Equiper(fiche);
        MunitionsChangees?.Invoke();
    }

    // ------------------------------------------------------------------
    // Ordres
    // ------------------------------------------------------------------

    /// <summary>Garder (vrai) ou relâcher (faux) la visée.</summary>
    public void Viser(bool demande) => posture.Viser(demande);

    /// <summary>
    /// Presse la détente. Arme baissée : elle se lève et le coup part tout seul ensuite. Clic trop rapide : ignoré.
    /// Renvoie vrai si un coup est parti tout de suite.
    /// </summary>
    public bool Tirer()
    {
        if (Fiche == null || TirBloque || Occupee || posture.Mouvement == Mouvement.Sprint) return false;
        if (Repliee && posture.EstLevee) return false;
        if (!posture.EstLevee || (Pret != null && !Pret()))
        {
            TirEnAttente = true;
            posture.LeverPourTirer();
            return false;
        }
        return PresserLaDetente();
    }

    /// <summary>Le clic en attente est oublié.</summary>
    public void OublierLeClic()
    {
        TirEnAttente = false;
        posture.OublierLeTir();
    }

    /// <summary>Recharge, ou débloque l'arme si elle est enrayée. Renvoie faux si c'est inutile ou impossible.</summary>
    public bool Recharger()
    {
        if (Fiche == null || Occupee) return false;
        if (Etat.enrayee)
        {
            Commencer(Reglages.dureeDeblocage);
            EnDeblocage = true;
        }
        else
        {
            if (Etat.balles >= Fiche.Chargeur || Etat.reserve <= 0) return false;
            Commencer(ConversionStats.DureeRecharge(Fiche.Recharge) * LenteurRecharge);
            EnRecharge = true;
            RechargeAVide = Etat.balles <= 0;
        }
        posture.Maintenir(true);
        MunitionsChangees?.Invoke();
        return true;
    }

    /// <summary>Annule la recharge ou le déblocage en cours et oublie le clic en mémoire. Aucune balle n'est perdue.</summary>
    public void Interrompre()
    {
        TirEnAttente = false;
        rechargeAuto = -1f;
        if (posture != null) posture.OublierLeTir();
        if (!Occupee) return;
        EnRecharge = EnDeblocage = false;
        if (posture != null) posture.Maintenir(false);
        MunitionsChangees?.Invoke();
    }

    /// <summary>Chargeur et réserve de départ, arme débloquée (panneau de test).</summary>
    public void RemplirLesMunitions()
    {
        if (Fiche == null) return;
        Interrompre();
        Etat.balles = Fiche.Chargeur;
        Etat.reserve = Fiche.ReserveDeDepart;
        Etat.enrayee = false;
        MunitionsChangees?.Invoke();
    }

    private void Commencer(float secondes)
    {
        TirEnAttente = false;
        rechargeAuto = -1f;
        posture.OublierLeTir();
        ecoule = 0f;
        duree = secondes;
        imageDuDebut = Time.frameCount;
    }

    private int imageDuDebut = -1;

    // ------------------------------------------------------------------
    // Boucle
    // ------------------------------------------------------------------

    private void Update()
    {
        if (Fiche == null) return;
        PointVise = ChercherLePointVise();

        if (Occupee)
        {
            if (imageDuDebut != Time.frameCount) ecoule += Time.deltaTime; // le temps compte à partir de l'ordre
            if (ecoule >= duree) Terminer();
            return;
        }

        if (rechargeAuto >= 0f && Time.time >= rechargeAuto)
        {
            rechargeAuto = -1f;
            if (Etat.balles <= 0 && Recharger()) return;
        }

        if (!TirEnAttente) return;
        if (TirBloque || posture.Mouvement == Mouvement.Sprint || (Repliee && posture.EstLevee))
        {
            TirEnAttente = false; // sprint ou roue : le clic est oublié
            posture.OublierLeTir();
        }
        else if (posture.EstLevee && (Pret == null || Pret()))
        {
            TirEnAttente = false;
            posture.OublierLeTir();
            PresserLaDetente();
        }
    }

    private void Terminer()
    {
        if (EnRecharge)
        {
            // Les balles restantes retournent dans la réserve, puis le chargeur est rempli avec ce qu'il y a
            int total = Etat.balles + Etat.reserve;
            Etat.balles = Mathf.Min(Fiche.Chargeur, total);
            Etat.reserve = total - Etat.balles;
        }
        else
        {
            Etat.enrayee = false;
        }
        EnRecharge = EnDeblocage = false;
        posture.Maintenir(false); // au jugé, compteurs à zéro
        MunitionsChangees?.Invoke();
    }

    // ------------------------------------------------------------------
    // Tir
    // ------------------------------------------------------------------

    private bool PresserLaDetente()
    {
        double maintenant = Time.timeAsDouble;
        if (maintenant < prochainTir) return false; // clic trop rapide : ignoré
        prochainTir = maintenant + ConversionStats.TempsEntreTirs(Fiche.Cadence);

        if (Etat.enrayee || Etat.balles <= 0)
        {
            if (Modele != null) Modele.JouerVide();
            ClicAVide?.Invoke();
            if (!Etat.enrayee && Reglages.rechargeAutomatique) Recharger(); // sans effet si la réserve est vide
            return false;
        }

        float tirage = tirageEnrayage != null ? tirageEnrayage() : UnityEngine.Random.value;
        if (tirage < ConversionStats.ProbabiliteEnrayage(Mathf.Max(0f, Fiche.Fiabilite - Etat.usure)) * CorpsMeteo.Enrayage(transform.position)) // le sable : × 5
        {
            Etat.enrayee = true; // la balle ne part pas
            if (Modele != null) Modele.JouerEnrayage();
            Enrayage?.Invoke();
            MunitionsChangees?.Invoke();
            return false;
        }

        Etat.balles--;
        if (Etat.balles <= 0 && Reglages.rechargeAutomatique) rechargeAuto = Time.time + Reglages.delaiRechargeAutomatique;
        BalleEnVol = true;
        LancerLaBalle(maintenant);
        BalleEnVol = false;
        bloom.SignalerTir();
        posture.SignalerTir();
        if (Modele != null) Modele.JouerTir();
        PrevenirLesTemoins();
        Tir?.Invoke(DernierTir);
        MunitionsChangees?.Invoke();
        return true;
    }

    /// <summary>Vrai pendant que sa propre balle est calculée : un impact à ce moment-là vient de lui.</summary>
    public bool BalleEnVol { get; private set; }

    private void LancerLaBalle(double maintenant)
    {
        float portee = ConversionStats.Portee(Fiche.Portee), maximum = Reglages.distanceMaximale;
        PointVise = ChercherLePointVise();
        Vector3 bouche = Bouche;
        Vector3 avant = regard != null ? regard.forward : transform.forward;
        Vector3 versLePoint = PointVise - bouche;
        // Point visé collé au canon ou derrière lui (mur tout contre le personnage) : on tire droit devant
        if (versLePoint.sqrMagnitude < 0.04f || Vector3.Angle(versLePoint, avant) > 80f) versLePoint = avant;

        float ouverture = bloom.BloomActuel;
        var premier = default(TirEffectue);
        plombs.Clear();
        for (int i = 0; i < Fiche.Plombs; i++)
        {
            Vector3 direction = BloomEtRecul.Disperser(versLePoint, ouverture);
            if (Fiche.Gerbe > 0f) direction = BloomEtRecul.Disperser(direction, Fiche.Gerbe);
            var tir = LancerUnPlomb(maintenant, bouche, direction, ouverture, portee, maximum);
            // Le tir retenu pour l'affichage : le premier qui touche quelqu'un, sinon le premier tout court
            if (i == 0 || (premier.sante == null && tir.sante != null)) premier = tir;
        }
        RendreLesPlombs(ref premier);
        DernierTir = premier;
    }

    // Un fusil à pompe : ses plombs s'additionnent par personne et par zone, puis chaque zone est calculée une seule fois
    private static readonly List<(Blessures qui, ImpactBalle impact)> plombs = new List<(Blessures, ImpactBalle)>();

    private void RendreLesPlombs(ref TirEffectue tir)
    {
        while (plombs.Count > 0)
        {
            // La personne et la zone la plus grave d'abord
            int k = 0;
            for (int i = 1; i < plombs.Count; i++)
                if (plombs[i].qui == plombs[k].qui && CalculImpact.Rang(plombs[i].impact.touche.zone) < CalculImpact.Rang(plombs[k].impact.touche.zone)) k = i;
            var (qui, impact) = plombs[k];
            for (int i = plombs.Count - 1; i >= 0; i--)
            {
                if (plombs[i].qui != qui || plombs[i].impact.touche.zone != impact.touche.zone || plombs[i].impact.touche.cote != impact.touche.cote) continue;
                if (i != k) impact.degatsImpact += plombs[i].impact.degatsImpact;
                plombs.RemoveAt(i);
                if (i < k) k--;
            }
            if (qui == null) continue;
            var r = qui.Recevoir(impact);
            if (tir.sante != qui.Sante || (tir.resultat.zone != ZoneDuCorps.Aucune && CalculImpact.Rang(tir.resultat.zone) <= CalculImpact.Rang(r.zone))) continue;
            (tir.resultat, tir.degats, tir.degatsImpact, tir.zoneDuCorps) = (r, r.degats, impact.degatsImpact, qui.DernierImpact.touche.zone);
        }
    }

    private TirEffectue LancerUnPlomb(double maintenant, Vector3 bouche, Vector3 direction, float ouverture, float portee, float maximum)
    {
        var tir = new TirEffectue
        {
            moment = maintenant, bloom = ouverture, depart = bouche, direction = direction,
            point = bouche + direction * maximum, distance = maximum,
        };

        // Le canon ne tire pas à travers un mur qu'il touche déjà : on regarde d'abord entre le corps et le canon
        Vector3 epaule = OrigineDuBras != null ? OrigineDuBras.position : transform.position + Vector3.up * 1.35f;
        Vector3 versLeCanon = bouche - epaule;
        float longueurBras = versLeCanon.magnitude;
        RaycastHit impact = default;
        ZoneTouchee zone = default;
        bool touche = false;
        if (longueurBras > 0.01f) touche = PremierObstacle(epaule, versLeCanon / longueurBras, longueurBras, out impact, out zone);
        if (!touche) touche = PremierObstacle(bouche, direction, maximum, out impact, out zone);

        if (touche)
        {
            tir.point = impact.point;
            tir.distance = Vector3.Distance(bouche, impact.point);
            tir.touche = impact.collider;
            tir.zone = zone;
            float multiplicateur = zone == ZoneTouchee.Tete ? Reglages.multiplicateurTete : Reglages.multiplicateurCorps;
            float parPlomb = ConversionStats.DegatsParBalle(Fiche.Degats) / Fiche.Plombs;
            tir.degats = ConversionStats.DegatsFinaux(parPlomb, multiplicateur, tir.distance, portee);
            tir.degatsImpact = ConversionStats.DegatsFinaux(parPlomb, 1f, tir.distance, portee);
            if (detailDesZones.corps != null)
            {
                if (detailDesZones.corps.TryGetComponent<Blessures>(out var blesse))
                {
                    tir.sante = blesse.Sante;
                    plombs.Add((blesse, new ImpactBalle
                    {
                        degats = tir.degats, zone = zone, distance = tir.distance, point = impact.point, direction = tir.direction, poussee = Reglages.pousseeImpact / Mathf.Sqrt(Fiche.Plombs),
                        tireur = gameObject, degatsImpact = tir.degatsImpact, arme = Fiche, type = Fiche.TypeDeDegats, penetration = Fiche.Penetration, touche = detailDesZones,
                    }));
                }
            }
            else if (corpsTouche != null)
            {
                tir.sante = corpsTouche.Sante;
                corpsTouche.Recevoir(detailDuCorps, tir.degats, gameObject);
            }
            else
            {
                tir.sante = impact.collider.GetComponentInParent<Sante>();
                Toucher(impact, tir);
            }
        }
        return tir;
    }

    private void Toucher(RaycastHit impact, in TirEffectue tir)
    {
        float poussee = Reglages.pousseeImpact;
        var cible = impact.collider.GetComponentInParent<ICibleVivante>();
        if (cible != null)
        {
            cible.ToucheParBalle(new ImpactBalle
            {
                degats = tir.degats, zone = tir.zone, distance = tir.distance, collider = impact.collider,
                point = impact.point, direction = tir.direction, poussee = poussee, tireur = gameObject,
            });
            return;
        }

        // Vitre, moteur... : ce qui réagit à l'endroit exact touché (avant les points de vie : la dernière balle peut mettre le feu)
        var matiere = ImpactsDeBalles.MatiereDe(impact.collider);
        foreach (var receveur in impact.collider.GetComponentsInParent<IShotReceiver>())
            if (receveur.OnShot(impact.point, tir.direction)) matiere = MatiereTouchee.Verre;
        if (tir.sante != null) tir.sante.RecevoirDegats(tir.degats, gameObject);

        EffetsDeTir.Impact(impact.point, impact.normal, tir.direction, matiere);
        ImpactsDeBalles.Laisser(impact.collider, impact.point, impact.normal, matiere);
        var corps = impact.rigidbody;
        if (corps != null && !corps.isKinematic) corps.AddForceAtPosition(tir.direction * poussee, impact.point, ForceMode.Impulse);
    }

    // Les passants qui entendent le tir paniquent
    private void PrevenirLesTemoins()
    {
        float portee = Fiche.BruitDuTir * SensMeteo.Ouie; // la pluie et le tonnerre le couvrent
        Adrenaline.Tirer(transform.position, portee, gameObject);
        foreach (var passant in PedestrianAI.All)
        {
            if (passant != null && Vector3.Distance(passant.transform.position, transform.position) <= portee)
                passant.Panic(transform.position, false);
        }
    }

    // ------------------------------------------------------------------
    // Rayons
    // ------------------------------------------------------------------

    /// <summary>Bout du canon (ou devant l'épaule, sans modèle 3D).</summary>
    public Vector3 Bouche => Modele != null && Modele.isActiveAndEnabled ? Modele.Bouche.position
        : transform.position + Vector3.up * 1.35f + transform.forward * 0.5f;

    private Vector3 ChercherLePointVise()
    {
        Vector3 depart = regard != null ? regard.position : transform.position + Vector3.up * 1.5f;
        Vector3 direction = regard != null ? regard.forward : transform.forward;
        // Ce qui se trouve entre la caméra et le personnage ne compte pas
        float debut = Mathf.Max(0f, Vector3.Dot(transform.position - depart, direction));
        float distance = Reglages.distanceMaximale;
        return PremierObstacle(depart + direction * debut, direction, distance, out RaycastHit impact, out _)
            ? impact.point : depart + direction * (debut + distance);
    }

    /// <summary>Première chose touchée, en ignorant le tireur et les corps que la balle ne fait que frôler.</summary>
    private bool PremierObstacle(Vector3 depart, Vector3 direction, float distance, out RaycastHit meilleur, out ZoneTouchee zone)
    {
        bool touche = Tracer(depart, direction, distance, Reglages.couchesTouchables, transform, out meilleur, out zone, out detailDuCorps, out detailDesZones);
        corpsTouche = detailDuCorps.corps;
        return touche;
    }

    private ZonesDuCorps.Touche detailDesZones;

    /// <summary>Trajet d'une balle : la première chose touchée. « tireur » est ignoré, et un joueur n'est touché que sur ses vrais membres.</summary>
    public static bool Tracer(Vector3 depart, Vector3 direction, float distance, LayerMask couches, Transform tireur, out RaycastHit meilleur, out ZoneTouchee zone, out CorpsTouchable.Touche corps) =>
        Tracer(depart, direction, distance, couches, tireur, out meilleur, out zone, out corps, out _);

    /// <summary>La même chose, avec le détail des zones quand une personne est touchée.</summary>
    public static bool Tracer(Vector3 depart, Vector3 direction, float distance, LayerMask couches, Transform tireur, out RaycastHit meilleur, out ZoneTouchee zone, out CorpsTouchable.Touche corps, out ZonesDuCorps.Touche zones)
    {
        meilleur = default;
        zone = ZoneTouchee.Corps;
        corps = default;
        zones = default;
        int nombre = Physics.RaycastNonAlloc(depart, direction, touches, distance, couches, QueryTriggerInteraction.Ignore);
        float plusProche = float.PositiveInfinity;
        for (int i = 0; i < nombre; i++)
        {
            ref RaycastHit t = ref touches[i];
            if (t.distance >= plusProche || (tireur != null && t.collider.transform.IsChildOf(tireur))) continue;
            if (CorpsTouchable.Tous.Count > 0 && t.collider.GetComponentInParent<CorpsTouchable>() != null) continue; // ses os comptent, pas sa capsule
            if (ZonesDuCorps.Tous.Count > 0 && t.collider.GetComponentInParent<ZonesDuCorps>() is { isActiveAndEnabled: true }) continue;
            var z = ZoneTouchee.Corps;
            var cible = t.collider.GetComponentInParent<ICibleVivante>();
            if (cible != null)
            {
                z = cible.ZoneDe(t.collider, t.point, direction);
                if (z == ZoneTouchee.ACote) continue;
            }
            plusProche = t.distance;
            meilleur = t;
            zone = z;
        }
        if (ZonesDuCorps.Tous.Count > 0 && ZonesDuCorps.Chercher(depart, direction, Mathf.Min(distance, plusProche), tireur, out zones))
        {
            plusProche = zones.distance;
            meilleur = default;
            (meilleur.point, meilleur.normal, meilleur.distance) = (zones.point, zones.normale, zones.distance);
            zone = CalculImpact.EstLaTete(zones.zone) ? ZoneTouchee.Tete : ZoneTouchee.Corps;
        }
        if (CorpsTouchable.Chercher(depart, direction, Mathf.Min(distance, plusProche), tireur, out corps))
        {
            zones = default;
            meilleur = default;
            meilleur.point = corps.point;
            meilleur.normal = corps.normale;
            meilleur.distance = corps.distance;
            zone = corps.zone;
            return true;
        }
        return plusProche < float.PositiveInfinity;
    }
}
