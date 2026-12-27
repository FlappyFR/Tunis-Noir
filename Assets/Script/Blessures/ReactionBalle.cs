using System;
using UnityEngine;

/// <summary>
/// Quand et comment une balle se voit sur quelqu'un (docs/REACTIONS_AUX_BALLES.md, partie 3) : l'impact, le flottement, la découverte, la réaction.
/// La gravité est déjà décidée par Blessures et EtatBlesse : rien ici ne change une mort, un KO ou des points de vie.
/// </summary>
[DefaultExecutionOrder(48)] // après l'animation et le sursaut, avant les pieds, le regard et les mains
[RequireComponent(typeof(EtatBlesse), typeof(Adrenaline), typeof(AppuiDecor))]
[DisallowMultipleComponent]
public class ReactionBalle : MonoBehaviour
{
    public enum Etape { Rien, Flottement, Decouverte }

    [Tooltip("Durée de la découverte (min, max), en secondes.")] [SerializeField] private Vector2 decouverte = new Vector2(0.3f, 0.6f);
    [Tooltip("Pendant le flottement, il tire moins bien.")] [SerializeField] private float bloomDuFlottement = 1.4f;
    [Tooltip("Longueur d'un pas sur trois pendant le flottement.")] [SerializeField] private float pasTropCourt = 0.55f;
    [Tooltip("Le dos se courbe autour de la plaie : ventre ou foie, puis côtes, en degrés.")] [SerializeField] private Vector2 courbure = new Vector2(25f, 12f);
    [Tooltip("Touché au cœur, il reste debout ce temps avant de tomber (min, max).")] [SerializeField] private Vector2 deboutSansCoeur = new Vector2(0.2f, 0.6f);

    public Etape Actuelle { get; private set; }
    /// <summary>Le calcul de la dernière balle.</summary>
    public ResultatReaction Derniere { get; private set; }
    public ImpactBalle DernierImpact => impact;
    /// <summary>Temps restant dans l'étape, en secondes.</summary>
    public float Reste => Actuelle == Etape.Rien ? 0f : Mathf.Max(0f, fin - Time.time);
    /// <summary>Ce qui est calculé pour lui : selon la distance de la caméra et le nombre de blessés autour.</summary>
    public Detail Niveau => allege ? Detail.Simple : Distance;
    /// <summary>Selon la distance seulement.</summary>
    public Detail Distance { get; private set; }
    /// <summary>De l'impact jusqu'à ce qu'il tienne debout ou soit posé au sol.</summary>
    public bool EnCours => isActiveAndEnabled && (Actuelle != Etape.Rien || tombeA >= 0f || corps.EnChute || rattrapage.EnCours || appui.SeTient);
    /// <summary>Une cinquième personne est touchée : il finit sans nouvel appui, sans nouveau pas et sans jeu de regard. Rien ne s'arrête d'un coup.</summary>
    public void PasserEnSimple() { allege = true; regards.Clear(); }
    private bool allege;
    private float prochaineDistance;

    /// <summary>Il vient de comprendre qu'il est touché.</summary>
    public event Action Decouvre;
    /// <summary>Sa réaction commence.</summary>
    public event Action<Reaction> Reagit;
    /// <summary>Multiplie la secousse de la prochaine balle à la place du hasard (essais). Négatif = hasard.</summary>
    public static float VariationImposee { get; set; } = -1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Oublier() { VariationImposee = -1f; ChuteImposee = null; }

    private EtatBlesse etat;
    private CorpsPNJ corps;
    private Adrenaline adrenaline;
    private Rattrapage rattrapage;
    private AppuiDecor appui;
    private FichePNJ fiche;
    private ReactionImpact effets;
    private ArmePNJ arme;
    private LacherArme lacher;
    private Foulee foulee;
    private Respiration souffle;
    private MainPlaie main;
    private VoixBlesse voix;
    private ImpactBalle impact;
    private ResultatImpact resultat;
    private float fin, criA = -1f, courbe, courbeVoulue, bloqueJusqua, coeurJusqua = -1f, finCourbe;
    private bool aReagi, attendLeCri;
    private int pas, cotePlaie;
    private readonly bool[] pose = { true, true };
    private Vector3 axeCourbe;
    private Etat coeur;

    private void Awake()
    {
        etat = GetComponent<EtatBlesse>();
        corps = GetComponent<CorpsPNJ>();
        adrenaline = GetComponent<Adrenaline>();
        rattrapage = GetComponent<Rattrapage>();
        appui = GetComponent<AppuiDecor>();
        fiche = FichePNJ.De(gameObject);
        TryGetComponent(out effets);
        TryGetComponent(out foulee);
        TryGetComponent(out souffle);
        if (effets != null) effets.VoixAilleurs = true;
        corps.Regard.hauteur = new Vector2(-58f, corps.Regard.hauteur.y); // il doit pouvoir regarder son ventre
        coeur = new Etat("Le cœur s'arrête", Priorites.HorsDeCombat) { PiloteLeCorps = true, PrendLeHaut = true, IK = new Poids(1f, 0f, 0f, 0f), VerrouillerLesPieds = true };
    }

    private void OnEnable() { etat.Reaction = Reagir; rattrapage.Fini += FinDesPas; corps.Tombe += EstTombe; }
    private void OnDisable() { if (etat.Reaction == Reagir) etat.Reaction = null; rattrapage.Fini -= FinDesPas; corps.Tombe -= EstTombe; Nettoyer(); }

    private static TableDesReactions T => ReglagesReactions.ParDefaut.table;

    // ------------------------------------------------------------------
    // Une balle arrive
    // ------------------------------------------------------------------

    private bool Reagir(ImpactBalle i, ResultatImpact r)
    {
        if (i.touche.arme) return true; // l'arme a pris la balle : il n'a rien
        if (i.type is not (TypeDeDegats.Balle or TypeDeDegats.BalleCaoutchouc)) return false;
        float v = VariationImposee > 0f ? VariationImposee : 1f + UnityEngine.Random.Range(-T.variation, T.variation);
        var calcul = CalculReaction.Calculer(ProfilCorps.De(fiche), r.zone, i.degatsImpact, adrenaline.Valeur, adrenaline.Douleur, T, v, adrenaline.DelaiPris);
        adrenaline.EtreTouche(calcul.douleurEnPlus);
        adrenaline.DelaiPris += calcul.delaiDuCri;
        Derniere = calcul;
        bool muet = etat.Actuel == EtatDuCorps.Mort;
        if (voix == null) TryGetComponent(out voix);
        if (voix != null) { if (muet) voix.Couper(); else voix.Impact(); }
        Distance = DetailReaction.SelonLaDistance(transform.position, Distance);
        prochaineDistance = Time.time + 0.4f;
        allege = false;
        if (!muet && Distance == Detail.Complet) DetailReaction.Prendre(this);

        if (muet)
        {
            Nettoyer();
            impact = i;
            resultat = r;
            if (r.zone == ZoneDuCorps.Coeur && corps.Debout && corps.Proche) { MourirDebout(); return true; }
            if (corps.Debout) ChoixChute.Retenir(transform.position, DerniereChute = Chute.CoupeNet);
            if (corps.EnChute) corps.Effondrer(Vector3.zero, 1f, 1f, 0f, false);
            return false; // « coupé net » : entièrement physique
        }
        Programmer(calcul.delaiDuCri);
        if (corps.EnChute && etat.Conscient) return true; // il tombe déjà
        if (!corps.Debout) { if (corps.EnChute) corps.Effondrer(Vector3.zero, 1f, 1f, 0f, false); return false; } // déjà au sol : le corps bouge sous l'impact
        if (etat.Sonne || etat.Assomme) { Nettoyer(); return false; }

        // Une deuxième balle pendant l'attente : la pire des deux réactions, au plus tôt
        bool pire = Actuelle != Etape.Flottement || calcul.reaction >= enAttente.reaction;
        float quand = Time.time + calcul.delai;
        if (Actuelle == Etape.Flottement) quand = Mathf.Min(quand, fin);
        if (pire) (impact, resultat, enAttente) = (i, r, calcul);

        // Les règles n'attendent pas : à 0 point de vie ou le genou cassé, il s'effondre
        if (etat.HorsDeCombat) { aReagi = false; enAttente.reaction = Reaction.Tombe; Executer(); return true; }

        // Ce qui lâche tout de suite : la jambe fléchit sous lui
        if (r.zone is ZoneDuCorps.Cuisse or ZoneDuCorps.Bassin) { corps.Animation.Amortir(0.1f, 0.4f); quand = Mathf.Min(quand, Time.time + T.delaiDeChute); }
        if (r.zone == ZoneDuCorps.Foie) bloqueJusqua = Time.time + 1.5f;
        aReagi = false;
        Actuelle = Etape.Flottement;
        fin = quand;
        etat.SaitQuIlEstTouche = false;
        pas = 0;
        if (fin - Time.time < 0.02f) Decouvrir();
        else if (arme != null || TryGetComponent(out arme)) arme.GeneDuBloom = bloomDuFlottement;
        return true;
    }

    private ResultatReaction enAttente;

    // La douleur arrive avec un cri, jamais avant qu'il comprenne
    private void Programmer(float delai) { attendLeCri = true; criA = Mathf.Max(criA, Time.time + delai); if (delai <= 0.02f) criA = Time.time + 0.25f; }

    private void Decouvrir()
    {
        Actuelle = Etape.Decouverte;
        fin = Time.time + Mathf.Lerp(decouverte.x, decouverte.y, fiche.Hasard(30));
        RendreLArme();
        etat.SaitQuIlEstTouche = true;
        SeCourber();
        Regarder();
        Decouvre?.Invoke();
        // Surpris ou les jambes coupées, le corps réagit tout de suite. Sinon il baisse d'abord les yeux
        if (enAttente.reaction == Reaction.Tombe || enAttente.delai < 0.15f) Executer();
        else reagitA = Time.time + 0.5f * (fin - Time.time);
    }
    private float reagitA, tombeA = -1f;

    private void RendreLArme() { if (arme != null) arme.GeneDuBloom = 1f; if (foulee != null) foulee.Mal[0] = foulee.Mal[1] = 1f; }

    // ------------------------------------------------------------------
    // La réaction
    // ------------------------------------------------------------------

    private void Executer()
    {
        if (aReagi) return;
        aReagi = true;
        var r = enAttente.reaction;
        var zone = resultat.zone;
        Vector3 d = impact.direction;
        bool court = corps.Moteur.VitesseSol > 2.6f;
        // ZONES_DU_CORPS a le dernier mot : une cuisse, un bassin ou un genou font tomber
        if (etat.HorsDeCombat || etat.Rampe || zone is ZoneDuCorps.Cuisse or ZoneDuCorps.Bassin or ZoneDuCorps.Genou) r = Reaction.Tombe;
        if (court && r == Reaction.Vacille) r = Reaction.Tombe; // en pleine course, aucun pas ne rattrape ça
        // Un mur, une table, quelqu'un : sa main libre y va, et c'est un pied de plus
        SEstRetenu = false;
        if (r >= Reaction.Vacille && Niveau == Detail.Complet && !court && etat.Conscient && !etat.HorsDeCombat && zone is not (ZoneDuCorps.Mollet or ZoneDuCorps.Pied) && appui.Chercher(d)
            && r == Reaction.Tombe && !etat.Rampe && !JambeCoupee(zone) && appui.Retient(enAttente.secousse)) { r = Reaction.Vacille; SEstRetenu = true; }
        Reagit?.Invoke(r);
        if (r == Reaction.Tombe)
        {
            // Il attrape d'abord ce qui est léger : ça cède, et il part avec
            if (appui.Quoi == AppuiDecor.Genre.Leger) { tombeA = Time.time + 0.28f; corps.Animation.Amortir(0.07f, 0.4f); }
            else Tomber();
            return;
        }
        int cote = impact.touche.cote;
        switch (zone)
        {
            case ZoneDuCorps.Mollet: etat.Geste(cote == 0 ? Geste.GenouATerreG : Geste.GenouATerreD, 1.75f, Vector3.zero); return;
            case ZoneDuCorps.Pied: Trebucher(); return;
        }
        if (r == Reaction.Encaisse || court) { if (zone == ZoneDuCorps.Foie) Plier(); else if (court && r == Reaction.Recule) Trebucher(); return; }
        plieApres = zone == ZoneDuCorps.Foie;
        int malade = JambeQuiNePortePas();
        rattrapage.Lourdeur = Mathf.Clamp01((etat.Blessures.Plaies.Count - 1) * 0.5f);
        if (corps.Proche && Niveau != Detail.Simple) rattrapage.Commencer(d, enAttente.secousse, malade, r == Reaction.Vacille || !Vise());
        else if (r == Reaction.Vacille || Niveau == Detail.Simple) etat.Geste(Geste.Vaciller, r == Reaction.Vacille ? 1.2f : 0.8f, d * 0.5f);
    }

    private static bool JambeCoupee(ZoneDuCorps z) => z is ZoneDuCorps.Cuisse or ZoneDuCorps.Bassin or ZoneDuCorps.Genou;
    /// <summary>Sans son appui, il serait tombé.</summary>
    public bool SEstRetenu { get; private set; }

    private bool plieApres;
    private void Plier() => etat.Geste(Geste.PlieDouleur, 2f, Vector3.zero);
    private void Trebucher() => etat.Geste(Geste.Trebucher, 0.7f, corps.Moteur.VitesseSol > 0.5f ? corps.Moteur.Vitesse : transform.forward * 0.9f, 2.2f);
    private bool Vise() => arme != null && arme.EstSortie;

    private int JambeQuiNePortePas()
    {
        foreach (var p in etat.Blessures.Plaies) if (p.zone is ZoneDuCorps.Cuisse or ZoneDuCorps.Genou && !p.soignee) return p.cote;
        return -1;
    }

    private void FinDesPas(bool debout)
    {
        if (!debout && (etat.HorsDeCombat || rattrapage.Cause == "jambe blessée" || !appui.Retient(enAttente.secousse))) { Tomber(); return; }
        if (!debout) SEstRetenu = true;
        if (appui.Solide) { plieApres = false; appui.SeTenir(Mathf.Lerp(2.6f, 1.1f, fiche.Courage), rattrapage.Vitesse); return; }
        if (plieApres) { plieApres = false; Plier(); }
    }

    private void Tomber()
    {
        plieApres = false;
        Vector3 elan = rattrapage.Vitesse;
        bool vide = rattrapage.Cause == "vide";
        rattrapage.Arreter();
        if (resultat.zone is ZoneDuCorps.Cuisse) etat.ResterAuSol(3f);
        if (vide) { corps.Effondrer(elan.normalized * Mathf.Max(1.7f, elan.magnitude), 0.8f, 1f, 0.4f, etat.Conscient); return; }
        if (elan.sqrMagnitude < 0.01f) elan = corps.Moteur.Vitesse + Plat(impact.direction) * (enAttente.secousse / 20f);
        Chute? c;
        if (Niveau == Detail.Simple && ChuteImposee == null && etat.Conscient) { Notes.Clear(); c = Vector3.Dot(Plat(impact.direction), transform.forward) > 0f ? Chute.Genoux : Chute.Cote; }
        else c = ChuteImposee ?? ChoixChute.Choisir(Situation(elan), ALaPlace, Notes);
        DerniereChute = c ?? Chute.CoupeNet;
        if (c is null or Chute.CoupeNet || !Chuter(c.Value, elan))
        {
            etat.Tomber(impact, 0.45f, etat.Conscient ? 0.5f : 0f, etat.Conscient);
            if (c is null or Chute.CoupeNet) { ChoixChute.Retenir(transform.position, Chute.CoupeNet); return; }
        }
        ChoixChute.Retenir(transform.position, DerniereChute);
    }

    // ------------------------------------------------------------------
    // La chute
    // ------------------------------------------------------------------

    /// <summary>Sa dernière chute, et les notes de toutes celles qui étaient possibles (panneau de test).</summary>
    public Chute DerniereChute { get; private set; }
    public readonly System.Collections.Generic.List<(Chute chute, float note)> Notes = new System.Collections.Generic.List<(Chute, float)>();
    /// <summary>Impose la façon de tomber (essais). Null = choisie.</summary>
    public static Chute? ChuteImposee { get; set; }

    private Vector3 murNormale, murPoint;
    private float distanceDuMur;

    private SituationDeChute Situation(Vector3 elan)
    {
        Vector3 d = Plat(impact.direction);
        var s = new SituationDeChute
        {
            zone = resultat.zone, coupeNet = !etat.Conscient || etat.HorsDeCombat && resultat.zone is ZoneDuCorps.Crane or ZoneDuCorps.Coeur or ZoneDuCorps.Cou,
            vitesse = corps.Moteur.VitesseSol, elan = elan.magnitude, deFace = -Vector3.Dot(d, transform.forward), deCote = Mathf.Abs(Vector3.Dot(d, transform.right)),
            souffle = corps.Moteur.Souffle != null ? corps.Moteur.Souffle.Valeur / 100f : 1f, place = transform.position, nombre = fiche.Hasard(33),
        };
        s.appui = appui.Solide && etat.Conscient;
        s.mur = ChercherLeMur(0.6f);
        s.versLeMur = s.mur && Vector3.Dot(elan, -murNormale) > 0.3f;
        return s;
    }

    // Un mur derrière ou à côté : assez haut pour le dos
    private bool ChercherLeMur(float loin)
    {
        distanceDuMur = 99f;
        const float rayon = 0.2f; // du milieu du corps à son dos
        foreach (float a in new[] { 180f, 135f, -135f, 90f, -90f })
        {
            Vector3 d = Quaternion.Euler(0f, a, 0f) * transform.forward;
            if (!corps.Moteur.Rayon(transform.position + Vector3.up * 1.25f, d, loin + rayon, out var haut) || Mathf.Abs(haut.normal.y) > 0.2f) continue;
            if (!corps.Moteur.Rayon(transform.position + Vector3.up * 0.5f, d, loin + rayon + 0.1f, out var bas) || Mathf.Abs(bas.distance - haut.distance) > 0.12f) continue;
            if (haut.collider.attachedRigidbody != null && !haut.collider.attachedRigidbody.isKinematic && haut.collider.attachedRigidbody.mass < 200f) continue;
            float reel = Vector3.Dot(transform.position + Vector3.up * 1.25f - haut.point, haut.normal);
            if (reel < distanceDuMur) (distanceDuMur, murNormale, murPoint) = (reel, Plat(haut.normal).normalized, haut.point);
        }
        return distanceDuMur < loin + rayon;
    }

    // Une chute : geste, geste en miroir, début, part du chemin gardée, hauteur de la poitrine au contact, direction et longueur de la place nécessaire
    private readonly struct Fiche
    {
        public readonly Geste geste, miroir;
        public readonly float debut, chemin, contact, angle, longueur;
        public Fiche(Geste g, Geste m, float debut, float chemin, float contact, float angle, float longueur) { (geste, miroir, this.debut, this.chemin, this.contact, this.angle, this.longueur) = (g, m, debut, chemin, contact, angle, longueur); }
    }
    private static Fiche De(Chute c) => c switch
    {
        Chute.Genoux => new Fiche(Geste.ChuteGenoux, Geste.ChuteGenouxM, 0.12f, 0.6f, 0.4f, 0f, 1.25f),
        Chute.Assis => new Fiche(Geste.ChuteAssis, Geste.ChuteAssisM, 0.08f, 0.8f, 0.3f, 180f, 1.1f),
        Chute.Cote => new Fiche(Geste.ChuteCote, Geste.ChuteCoteM, 0.14f, 0.6f, 0.36f, 0f, 1.2f),
        Chute.Tourne => new Fiche(Geste.ChuteTourne, Geste.ChuteTourneM, 0.05f, 0.75f, 0.3f, 90f, 1.1f),
        Chute.Emporte => new Fiche(Geste.ChuteEmporte, Geste.ChuteEmporteM, 0f, 0.5f, 0.52f, 0f, 1.4f),
        Chute.Retenu => new Fiche(Geste.ChuteGenoux, Geste.ChuteGenouxM, 0.05f, 0.15f, 0.4f, 0f, 0f), // les genoux cèdent doucement, la main tient encore
        _ => new Fiche(Geste.ChuteMur, Geste.ChuteMur, 0f, 0f, 0f, 180f, 0f),
    };

    private bool EnMiroir(Chute c)
    {
        if (c == Chute.Tourne)
        {
            // L'épaule touchée part en arrière et l'entraîne
            float couple = Vector3.Cross(PointDeLaPlaie() - corps.Squelette.Bassin.position, impact.direction).y;
            return couple > 0f;
        }
        if (impact.touche.cote >= 0 && CalculImpact.EstUneJambe(resultat.zone)) return impact.touche.cote == 1;
        return fiche.Hasard(34) < 0.5f;
    }

    // Rien dans la direction où il va s'étaler
    private bool ALaPlace(Chute c)
    {
        if (c is Chute.Mur or Chute.Retenu) return true;
        var f = De(c);
        float a = c == Chute.Tourne ? (EnMiroir(c) ? 90f : -90f) : f.angle;
        Vector3 d = Quaternion.Euler(0f, a, 0f) * transform.forward;
        return !corps.Moteur.Rayon(transform.position + Vector3.up * 0.45f, d, f.longueur, out _) && !corps.Moteur.Rayon(transform.position + Vector3.up * 1.1f, d, f.longueur * 0.8f, out _);
    }

    private const float DosAuMur = 0.27f; // du milieu du corps au mur, une fois le dos contre lui

    private bool Chuter(Chute c, Vector3 elan)
    {
        var f = De(c);
        bool jambe = CalculImpact.EstUneJambe(resultat.zone) && impact.touche.cote >= 0;
        var d = new CorpsPNJ.DemandeDeChute
        {
            geste = EnMiroir(c) ? f.miroir : f.geste, debut = f.debut + 0.05f * fiche.Hasard(41), // deux voisins ne partent jamais à la même image
            chemin = f.chemin, contact = f.contact, vitesse = Mathf.Lerp(0.9f, 1.1f, fiche.Hasard(35)),
            elan = c == Chute.Emporte ? elan * 0.8f : elan * 0.6f, frein = c == Chute.Emporte ? 0.9f : 2.6f, conscient = etat.Conscient, muscles = etat.Conscient ? 0.55f : 0f,
            sansForce = jambe ? corps.Squelette.Jambes[impact.touche.cote].haut : null, mainTenue = appui.Main + 1,
        };
        if (c == Chute.Retenu) (d.vitesse, d.elan, d.frein) = (0.68f * d.vitesse, elan * 0.15f + appui.Manque * 7f, 6f); // il va jusqu'à son appui
        if (c == Chute.Mur)
        {
            // Dos au mur, à la distance où le dos le touche
            d.face = murNormale;
            d.elan = -murNormale * ((distanceDuMur - DosAuMur) * 3.2f);
            d.frein = 3.2f;
        }
        return corps.Chuter(d);
    }

    private static Vector3 Plat(Vector3 v) => new Vector3(v.x, 0f, v.z);

    private void EstTombe()
    {
        plieApres = false;
        tombeA = -1f;
        courbeVoulue = 0f;
        RendreLArme();
        bool ignorait = Actuelle == Etape.Flottement;
        Actuelle = Etape.Rien;
        if (!etat.EstVivant) return;
        etat.SaitQuIlEstTouche = true;
        if (ignorait) Decouvre?.Invoke(); // il comprend une fois au sol
    }

    // Le cœur : dans les règles il est mort, mais le corps met un instant à le savoir
    private void MourirDebout()
    {
        rattrapage.Arreter();
        corps.Etats.Demander(coeur);
        coeurJusqua = Time.time + Mathf.Lerp(deboutSansCoeur.x, deboutSansCoeur.y, fiche.Hasard(31));
    }

    // ------------------------------------------------------------------
    // Ce qu'il regarde
    // ------------------------------------------------------------------

    private struct Coup { public int quoi; public float duree; } // 0 sa plaie, 1 le tireur, 2 une sortie, 3 sa main vide
    private readonly System.Collections.Generic.Queue<Coup> regards = new System.Collections.Generic.Queue<Coup>();
    private float prochainRegard;
    /// <summary>Ce qu'il regarde en ce moment : 0 sa plaie, 1 le tireur, 2 une sortie, 3 sa main vide, -1 rien.</summary>
    public int Regarde { get; private set; } = -1;

    private void Regarder()
    {
        regards.Clear();
        prochainRegard = 0f;
        if (Niveau != Detail.Complet) return;
        if (lacher == null) TryGetComponent(out lacher);
        if (lacher != null && Time.time - lacher.DerniereFois < 4f) regards.Enqueue(new Coup { quoi = 3, duree = 0.55f });
        float c = fiche.Courage;
        if (c < 0.4f) { regards.Enqueue(new Coup { quoi = 0, duree = 1.6f }); regards.Enqueue(new Coup { quoi = 2, duree = 0.9f }); }
        else if (c <= 0.7f) { regards.Enqueue(new Coup { quoi = 0, duree = 0.4f }); regards.Enqueue(new Coup { quoi = 1, duree = 1.3f }); }
        else { regards.Enqueue(new Coup { quoi = 1, duree = 0.6f }); regards.Enqueue(new Coup { quoi = 0, duree = 0.35f }); regards.Enqueue(new Coup { quoi = 1, duree = 0.8f }); }
    }

    private void SuivreLeRegard()
    {
        if (Time.time < prochainRegard) return;
        if (regards.Count == 0 || !etat.Conscient)
        {
            Regarde = -1;
            // Il a décollé sa paume : c'est elle qu'il regarde
            if (etat.Conscient && (main != null || TryGetComponent(out main)) && main.RegardeSaMain && main.Main >= 0)
            {
                corps.Regard.Attirer(1, corps.Squelette.Bras[main.Main].bas, 0.8f);
                prochainRegard = Time.time + 0.8f;
            }
            return;
        }
        var r = regards.Dequeue();
        prochainRegard = Time.time + r.duree;
        Regarde = r.quoi;
        corps.Regard.Oublier();
        switch (r.quoi)
        {
            case 0: if (impact.touche.os != null) corps.Regard.Attirer(1, PointDeLaPlaie(), r.duree); break;
            case 1: if (impact.tireur != null) corps.Regard.Attirer(1, impact.tireur.transform.position + Vector3.up * 1.5f, r.duree); else corps.Regard.Attirer(1, transform.position + Vector3.up * 1.5f - impact.direction * 6f, r.duree); break;
            case 2: corps.Regard.Attirer(1, transform.position + Vector3.up * 1.4f + Quaternion.Euler(0f, fiche.Hasard(32) < 0.5f ? 70f : -70f, 0f) * transform.forward * 6f, r.duree); break;
            case 3: corps.Regard.Attirer(1, corps.Squelette.Bras[arme != null && arme.MainGauche ? 0 : 1].bas, r.duree); break;
        }
    }

    private Vector3 PointDeLaPlaie() => etat.Blessures.DernierePlaie != null ? etat.Blessures.DernierePlaie.Point : impact.point;

    // ------------------------------------------------------------------
    // Chaque image
    // ------------------------------------------------------------------

    private void Update()
    {
        float t = Time.time;
        if (coeurJusqua >= 0f)
        {
            // Un dernier pas, sans rien vouloir
            if (corps.Debout) corps.Moteur.AvancerAuSol(Vector3.MoveTowards(corps.Moteur.Vitesse, Vector3.zero, 2.2f * Time.deltaTime) * Time.deltaTime);
            if (t < coeurJusqua) return;
            coeurJusqua = -1f;
            corps.Etats.Terminer(coeur);
            if (corps.Debout) etat.Tomber(impact, 0.3f, 0f, false);
            return;
        }
        if (Actuelle == Etape.Flottement) { MalMarcher(); if (t >= fin) Decouvrir(); }
        else if (Actuelle == Etape.Decouverte)
        {
            if (!aReagi && t >= reagitA) Executer();
            if (t >= fin && Actuelle == Etape.Decouverte) Actuelle = Etape.Rien;
        }
        if (tombeA >= 0f && (appui.Tient || t >= tombeA)) { tombeA = -1f; if (corps.Debout) Tomber(); }
        if (attendLeCri && t >= criA && etat.Conscient)
        {
            attendLeCri = false;
            if (voix != null) voix.Comprendre();
        }
        if (t >= prochaineDistance) { prochaineDistance = t + 0.4f; Distance = DetailReaction.SelonLaDistance(transform.position, Distance); if (allege && !EnCours) allege = false; }
        SuivreLeRegard();
        if (souffle != null) Respirer(t);
    }

    // Un pas sur trois trop court
    private void MalMarcher()
    {
        if (foulee == null || corps.Moteur.VitesseSol < 0.4f) return;
        for (int c = 0; c < 2; c++)
        {
            bool au_sol = corps.Animation.PoidsPied(c) > 0.5f;
            if (!au_sol && pose[c]) foulee.Mal[c] = pas++ % 3 == 1 ? pasTropCourt : 1f; // il se lève
            pose[c] = au_sol;
        }
    }

    private void Respirer(float t)
    {
        souffle.Bloquee = t < bloqueJusqua;
        bool poumon = false;
        foreach (var p in etat.Blessures.Plaies) poumon |= p.zone == ZoneDuCorps.Poumons;
        souffle.EffortMinimum = Actuelle == Etape.Flottement ? 0f : poumon ? 0.9f : etat.Blessures.Plaies.Count > 0 ? Mathf.Lerp(0.25f, 0.7f, adrenaline.Douleur / 60f) : 0f;
    }

    private void SeCourber()
    {
        var zone = resultat.zone;
        cotePlaie = impact.touche.cote;
        float s = corps.Squelette.Bassin.InverseTransformPoint(PointDeLaPlaie()).x < 0f ? -1f : 1f;
        cotePenche = zone is ZoneDuCorps.Ventre or ZoneDuCorps.Foie or ZoneDuCorps.Poumons ? s : 0f;
        (axeCourbe, courbeVoulue) = zone switch
        {
            ZoneDuCorps.Ventre or ZoneDuCorps.Foie or ZoneDuCorps.Bassin => (Vector3.right, courbure.x),
            ZoneDuCorps.Poumons => (new Vector3(0.45f, 0f, -s), courbure.y),
            ZoneDuCorps.Epaule or ZoneDuCorps.Bras => (new Vector3(0.35f, cotePlaie == 0 ? -1f : 1f, 0f), courbure.y),
            _ => (Vector3.right, 0f),
        };
        finCourbe = Time.time + 6f;
    }

    /// <summary>Courbure du dos en ce moment, en degrés.</summary>
    public float Courbure => courbe;

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        var s = corps.Squelette;
        if (dt <= 0f || !s.Valide || !s.Animator.enabled) { courbe = 0f; return; }
        // Le bras touché descend de quelques degrés pendant le flottement
        bool flotte = Actuelle == Etape.Flottement && CalculImpact.EstUnBras(resultat.zone) && corps.Debout;
        brasBas = Mathf.MoveTowards(brasBas, flotte ? 1f : 0f, dt / 0.4f);
        if (brasBas > 0f && impact.touche.cote >= 0)
        {
            var b = s.Bras[impact.touche.cote];
            Vector3 d = b.milieu.position - b.haut.position;
            b.haut.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(d, Vector3.down), brasBas * 0.18f) * b.haut.rotation;
        }
        // Courbé fort au début, puis un reste tant qu'il a mal ; moins s'il vise
        float voulu = !corps.Debout ? 0f : courbeVoulue * (Time.time < finCourbe ? 1f : etat.Blessures.Plaies.Count > 0 ? 0.4f : 0f) * (Vise() ? 0.45f : 1f) * (corps.Moteur.VitesseSol > 2.6f ? 0.5f : 1f);
        courbe = Mathf.MoveTowards(courbe, voulu, (voulu > courbe ? 90f : 30f) * dt);
        // Accroché, son poids va vers l'appui
        penche = Mathf.MoveTowards(penche, appui.Tient && appui.Solide && corps.Debout ? 1f : 0f, dt / 0.35f);
        if (appui.Main >= 0) versLAppui = Vector3.ProjectOnPlane(appui.Point - transform.position, Vector3.up).normalized;
        if (penche > 0f && versLAppui != Vector3.zero)
            foreach (var os in s.Colonne) os.rotation = Quaternion.AngleAxis(8f * penche / s.Colonne.Length, Vector3.Cross(Vector3.up, versLAppui)) * os.rotation;
        if (courbe < 0.05f) return;
        Vector3 axe = transform.TransformDirection(axeCourbe.normalized);
        // Le bassin descend un peu du côté blessé ; les pieds ne bougent pas
        if (cotePenche != 0f)
        {
            var (g, d) = (s.Jambes[0], s.Jambes[1]);
            var (p0, p1, k0, k1, q0, q1) = (g.bas.position, d.bas.position, g.milieu.position - g.haut.position, d.milieu.position - d.haut.position, g.bas.rotation, d.bas.rotation);
            s.Bassin.rotation = Quaternion.AngleAxis(-cotePenche * 4f * Mathf.Clamp01(courbe / 12f), transform.forward) * s.Bassin.rotation;
            Squelette.DeuxOs(g, p0, k0);
            Squelette.DeuxOs(d, p1, k1);
            (g.bas.rotation, d.bas.rotation) = (q0, q1);
        }
        foreach (var os in s.Colonne) os.rotation = Quaternion.AngleAxis(courbe / s.Colonne.Length, axe) * os.rotation;
        s.Tete.rotation = Quaternion.AngleAxis(-courbe * 0.35f, axe) * s.Tete.rotation;
    }
    private float brasBas, cotePenche, penche;
    private Vector3 versLAppui;

    private void Nettoyer()
    {
        Actuelle = Etape.Rien;
        attendLeCri = plieApres = false;
        criA = tombeA = -1f;
        regards.Clear();
        Regarde = -1;
        RendreLArme();
    }

    /// <summary>Tout oublier (essais, réapparition).</summary>
    public void RemettreANeuf()
    {
        Nettoyer();
        coeurJusqua = -1f;
        corps.Etats.Terminer(coeur);
        rattrapage.Arreter();
        appui.Lacher();
        courbe = courbeVoulue = bloqueJusqua = 0f;
        adrenaline.RemettreANeuf();
    }
}
