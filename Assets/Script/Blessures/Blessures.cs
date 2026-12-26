using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Celui qui peut voir venir le danger. Une cible qui n'a pas repéré le tireur meurt d'une seule balle dans la tête.</summary>
public interface IGuetteur
{
    /// <summary>Il sait que cette personne est un danger, et où elle est.</summary>
    bool ARepere(GameObject quelquUn);
}

/// <summary>
/// Reçoit les balles d'une personne, décide de leur gravité avec CalculImpact, et garde ses plaies (docs/ZONES_DU_CORPS.md).
/// Il ne la fait pas bouger : EtatBlesse décide si elle tient debout, ReactionImpact montre le choc.
/// </summary>
[RequireComponent(typeof(Sante))]
[DisallowMultipleComponent]
public class Blessures : MonoBehaviour
{
    [Tooltip("Décoché (le joueur, pour l'instant) : dégâts simples, tête × 2,5 et corps × 1, aucun autre effet.")]
    [SerializeField] private bool utiliseLesZones = true;

    /// <summary>Une balle dans le corps.</summary>
    public class Plaie
    {
        public ZoneDuCorps zone;
        public int cote;
        public Transform os;
        /// <summary>Point d'entrée et direction de la balle, dans le repère de l'os.</summary>
        public Vector3 pointLocal, directionLocale;
        public float degatsImpact, degats;
        public float saignement, fin; // fin : Time.time où elle s'arrête seule (infini = jusqu'aux soins)
        public float depuis;
        public bool soignee;
        public bool Saigne => !soignee && saignement > 0f && Time.time < fin;
        public Vector3 Point => os != null ? os.TransformPoint(pointLocal) : Vector3.zero;
        public Vector3 Direction => os != null ? os.TransformDirection(directionLocale) : Vector3.forward;
    }

    public bool UtiliseLesZones { get => utiliseLesZones; set { utiliseLesZones = value; Preparer(); } }
    public IReadOnlyList<Plaie> Plaies => plaies;
    public ImpactBalle DernierImpact { get; private set; }
    public ResultatImpact Dernier { get; private set; }
    /// <summary>La cible était surprise à la dernière balle.</summary>
    public bool Surpris { get; private set; }
    public Sante Sante { get; private set; }

    /// <summary>Un impact vient d'être calculé, avant que la vie change : la balle, ce qui va arriver.</summary>
    public event Action<ImpactBalle, ResultatImpact> VaEtreTouche;
    /// <summary>La même chose, une fois la vie retirée.</summary>
    public event Action<ImpactBalle, ResultatImpact> Touche;
    /// <summary>La personne vient d'être soignée.</summary>
    public event Action Soignee;

    /// <summary>La dernière personne touchée par une balle (panneau de test).</summary>
    public static Blessures DerniereVictime { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Vider() { DerniereVictime = null; AvantLaBalle = null; ApresLaBalle = null; }

    /// <summary>Pour n'importe qui : une balle ou un coup arrive, rien n'a encore changé. Puis, après : tout est décidé, l'arme est lâchée.</summary>
    public static event Action<Blessures, ImpactBalle> AvantLaBalle;
    public static event Action<Blessures, ImpactBalle, ResultatImpact> ApresLaBalle;

    /// <summary>Un genou déjà brisé un jour (0 gauche, 1 droite, -1 aucun) : il cède à la moitié du choc.</summary>
    public int VieuxGenou { get; set; } = -1;

    private readonly List<Plaie> plaies = new List<Plaie>();
    private int cranes, coeurs;
    private float aPerdre;
    private ZonesDuCorps zones;
    private IGuetteur guetteur;
    private TableDesZones Table => ReglagesZones.ParDefaut.table;

    private void Awake()
    {
        Sante = GetComponent<Sante>();
        Preparer();
    }

    // ------------------------------------------------------------------
    // Saigner
    // ------------------------------------------------------------------

    private MainPlaie main;
    private Protection protection;
    private float prochaineSaignee;

    /// <summary>Points de vie perdus par seconde en ce moment : toutes les plaies, moitié moins pour celle qu'il presse, sans dépasser le maximum.</summary>
    public float Saignement
    {
        get
        {
            float somme = 0f;
            foreach (var p in plaies) if (p.Saigne) somme += p.saignement * (main != null && main.Plaie == p && main.Presse ? 0.5f : 1f);
            return CalculImpact.Saignement(somme, Table);
        }
    }

    private void Update()
    {
        if (plaies.Count == 0) return;
        if (main == null) TryGetComponent(out main);
        Saigner(Time.deltaTime);
    }

    /// <summary>Fait saigner pendant ce temps. Appelé à chaque image, et par les essais.</summary>
    public void Saigner(float dt)
    {
        // En agonie il est déjà à 0 : c'est le temps qui compte
        if (Sante.Issue is Issue.Agonie or Issue.Mort) { aPerdre = 0f; return; }
        aPerdre += Saignement * dt;
        prochaineSaignee -= dt;
        if (prochaineSaignee > 0f || aPerdre <= 0f) return;
        prochaineSaignee = 0.25f; // quatre fois par seconde suffisent
        float montant = aPerdre;
        aPerdre = 0f;
        Sante.RecevoirDegats(montant, DernierImpact.tireur);
    }

    private void Start()
    {
        if (guetteur != null) return;
        // Le script qui le dirige vraiment : un passant éteint ne surveille rien
        foreach (var g in GetComponents<IGuetteur>())
            if (g is not Behaviour b || b.enabled) { guetteur = g; return; }
    }

    /// <summary>Celui qui sait s'il a vu venir le danger (son cerveau). Trouvé tout seul sur l'objet.</summary>
    public IGuetteur Guetteur { get => guetteur; set => guetteur = value; }

    private void Preparer()
    {
        if (!utiliseLesZones) { if (zones != null) zones.enabled = false; return; }
        if (zones == null && !TryGetComponent(out zones)) zones = gameObject.AddComponent<ZonesDuCorps>();
        zones.enabled = true;
    }

    public ZonesDuCorps Zones => zones;

    /// <summary>Reçoit une balle (ou la somme des plombs d'un même tir dans une zone).</summary>
    public ResultatImpact Recevoir(ImpactBalle i)
    {
        AvantLaBalle?.Invoke(this, i);
        var r = Prendre(i);
        ApresLaBalle?.Invoke(this, i, r);
        return r;
    }

    private ResultatImpact Prendre(ImpactBalle i)
    {
        var t = i.touche;
        // Un bras devant le torse prend la balle à sa place, sauf si elle est assez forte pour le traverser
        if (CalculImpact.ProtegeLeTorse(t.zone) && t.derriere != ZoneDuCorps.Aucune && i.degatsImpact >= Table.seuilTraverse && CalculImpact.Rang(t.derriere) < CalculImpact.Rang(t.zone))
        {
            (t.zone, t.peau, t.cote, t.os, t.point) = (t.derriere, t.peauDerriere, t.coteDerriere, t.osDerriere, t.pointDerriere);
            i.degatsImpact *= 0.5f;
            i.touche = t;
            i.point = t.point;
        }
        // L'arme qu'il tient a pris la balle : lui n'a rien
        if (t.arme)
        {
            DernierImpact = i;
            Dernier = default;
            DerniereVictime = this;
            DessinBlessures.Noter(i);
            VaEtreTouche?.Invoke(i, default);
            Touche?.Invoke(i, default);
            return default;
        }
        Surpris = guetteur != null && i.tireur != null && !guetteur.ARepere(i.tireur);
        bool tete = CalculImpact.EstLaTete(t.zone), coeur = t.zone == ZoneDuCorps.Coeur;
        var d = new DonneesImpact
        {
            degatsImpact = i.degatsImpact, zone = t.zone, type = i.type, surprise = Surpris, dejaTouchee = tete ? cranes : coeur ? coeurs : 0,
            fragile = t.zone == ZoneDuCorps.Genou && VieuxGenou >= 0 && t.cote == VieuxGenou,
        };
        if (protection == null) TryGetComponent(out protection);
        if (protection != null) protection.Completer(ref d, i);
        var r = CalculImpact.Calculer(d, Table);
        if (i.type == TypeDeDegats.Balle && !r.arreteeParLeCasque && d.protection <= 0f) { if (tete) cranes++; if (coeur) coeurs++; }

        DernierImpact = i;
        Dernier = r;
        DerniereVictime = this;
        DessinBlessures.Noter(i);
        RejouerBalle.Noter(this, i);
        if (protection != null) protection.Encaisser(d, r, i);
        if (!r.arreteeParLeCasque && !r.retenueParLeGilet && t.os != null && i.type is not (TypeDeDegats.Feu or TypeDeDegats.Explosion or TypeDeDegats.Choc or TypeDeDegats.BalleCaoutchouc)) Ouvrir(i, r);
        VaEtreTouche?.Invoke(i, r);
        if (r.mort) Sante.Tuer(i.tireur);
        else
        {
            float montant = r.degats;
            if (r.jamaisMortel && !Sante.EstHorsDeCombat) montant = Mathf.Min(montant, Sante.PointsDeVie - 1f);
            if (r.jamaisMortel && Sante.EstHorsDeCombat) montant = 0f; // ces coups n'achèvent personne
            Sante.RecevoirDegats(montant, i.tireur);
            if (r.ko && !Sante.EstHorsDeCombat) Sante.MettreKO(i.tireur);
        }
        Touche?.Invoke(i, r);
        return r;
    }

    private void Ouvrir(in ImpactBalle i, in ResultatImpact r)
    {
        var os = i.touche.os;
        plaies.Add(new Plaie
        {
            zone = r.zone, cote = i.touche.cote, os = os, pointLocal = os.InverseTransformPoint(i.point), directionLocale = os.InverseTransformDirection(i.direction).normalized,
            degatsImpact = i.degatsImpact, degats = r.degats, saignement = r.saignement, depuis = Time.time,
            fin = r.dureeSaignement > 0f ? Time.time + r.dureeSaignement : float.PositiveInfinity,
        });
    }

    /// <summary>Cette partie du corps est-elle blessée ? cote : 0 gauche, 1 droite, -1 peu importe.</summary>
    public bool EstTouche(ZoneDuCorps zone, int cote = -1)
    {
        foreach (var p in plaies) if (p.zone == zone && (cote < 0 || p.cote == cote)) return true;
        return false;
    }

    public bool JambeTouchee(int cote)
    {
        foreach (var p in plaies) if (p.cote == cote && CalculImpact.EstUneJambe(p.zone)) return true;
        return false;
    }

    public bool BrasTouche(int cote)
    {
        foreach (var p in plaies) if (p.cote == cote && CalculImpact.EstUnBras(p.zone)) return true;
        return false;
    }

    /// <summary>La plaie la plus récente, ou null.</summary>
    public Plaie DernierePlaie => plaies.Count > 0 ? plaies[plaies.Count - 1] : null;

    /// <summary>Tout oublier : plaies, saignement (essais, réapparition).</summary>
    public void RemettreANeuf()
    {
        plaies.Clear();
        cranes = coeurs = 0;
        aPerdre = 0f;
        Dernier = default;
        Sante.RemettreANeuf();
    }

    /// <summary>Soin : les plaies ne saignent plus. Les membres blessés, eux, restent blessés.</summary>
    public void Panser()
    {
        foreach (var p in plaies) p.soignee = true;
        Soignee?.Invoke();
    }
}
