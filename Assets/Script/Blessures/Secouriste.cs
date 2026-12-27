using System;
using UnityEngine;

/// <summary>Où en est celui qui vient aider.</summary>
public enum EtapeDeSecours { Aucune, Rejoindre, Tirer, SInstaller, Soigner }

/// <summary>
/// Un allié à moins de 10 m vient tirer un blessé à couvert et le soigne en 5 s (docs/ZONES_DU_CORPS.md, partie 3). Il est vulnérable pendant ce temps :
/// une balle l'arrête. Un blessé à terre se relève alors une seule fois ; une personne KO ou en agonie est seulement sauvée.
/// </summary>
[DefaultExecutionOrder(-27)] // avec SuiteBlesse, avant les cerveaux
[RequireComponent(typeof(CorpsPNJ), typeof(EtatBlesse), typeof(Blessures))]
[DisallowMultipleComponent]
public class Secouriste : MonoBehaviour
{
    [Tooltip("Il vient si le blessé est à moins de cette distance, en mètres.")] [SerializeField] private float portee = 10f;
    [Tooltip("Durée du soin, en secondes.")] [SerializeField] private float duree = 5f;
    [Tooltip("Sous ce courage, il n'ose pas.")] [SerializeField] private float courageMinimum = 0.35f;
    [Tooltip("Il ne va pas chercher un abri plus loin, en mètres.")] [SerializeField] private float abriMaximum = 6f;
    [SerializeField] private float vitesseEnTirant = 0.85f;

    public EtapeDeSecours Etape { get; private set; }
    public bool EnCours => Etape != EtapeDeSecours.Aucune;
    public EtatBlesse Blesse { get; private set; }
    /// <summary>Distance sur laquelle il a tiré le blessé, en mètres (essais).</summary>
    public float DistanceTiree { get; private set; }
    /// <summary>Fini : vrai si le blessé est soigné.</summary>
    public event Action<bool> Fini;

    private CorpsPNJ corps;
    private EtatBlesse etat;
    private Blessures blessures;
    private FichePNJ fiche;
    private Adrenaline adrenaline;
    private SuiteBlesse suite;
    private ArmePNJ arme;
    private CombattantPNJ combattant;
    private GesteDeSoin geste;
    private Vector3 abri, marche, bassinDepart, bougeDe;
    private bool aCouvrir, bas;
    private float depuis, prochain, cote, avance, bougeA, butAvant = 99f;

    private void Awake()
    {
        corps = GetComponent<CorpsPNJ>();
        etat = GetComponent<EtatBlesse>();
        blessures = GetComponent<Blessures>();
        fiche = FichePNJ.De(gameObject);
        TryGetComponent(out adrenaline);
    }

    private void OnEnable() => blessures.Touche += Touche;
    private void OnDisable() { blessures.Touche -= Touche; Arreter(false); }

    // Touché pendant qu'il aide : il lâche tout
    private void Touche(ImpactBalle i, ResultatImpact r) { Arreter(false); prochain = Time.time + 6f; }

    /// <summary>Ce blessé a-t-il besoin de quelqu'un ?</summary>
    public static bool ABesoin(EtatBlesse b)
    {
        if (b == null || b.Secouru || !b.Corps.AuRepos || b.Corps.TempsAuSol < 1.5f) return false;
        if (b.Actuel is EtatDuCorps.KO or EtatDuCorps.Agonie) return true;
        return b.Actuel == EtatDuCorps.ATerre && !b.DejaReleve && (b.Rampe || b.ResteAuSol); // les autres se relèvent seuls
    }

    private void Update()
    {
        if (!EnCours) { if (Time.time >= prochain) { prochain = Time.time + 0.4f + 0.2f * fiche.Hasard(45); Chercher(); } return; }
        if (!Possible() || Blesse == null || !Blesse.EstVivant || Blesse.Secouru || Blesse.Corps.Actuelle == CorpsPNJ.Phase.SeReleve || Blesse.Corps.Debout) { Arreter(false); return; }
        if (combattant != null) combattant.EnPause = true;
        switch (Etape)
        {
            case EtapeDeSecours.Rejoindre: Rejoindre(); break;
            case EtapeDeSecours.Tirer: Tirer(); break;
            case EtapeDeSecours.SInstaller: SInstaller(); break;
            case EtapeDeSecours.Soigner: Soigner(); break;
        }
    }

    private bool Possible() => etat.PeutAgir && !etat.HorsDeCombat && (suite == null || suite.Actuelle == Suite.Aucune);

    // ------------------------------------------------------------------
    // Décider
    // ------------------------------------------------------------------

    private void Chercher()
    {
        if (fiche.Bande == 0 || fiche.Enfant || fiche.Courage < courageMinimum) return;
        if (suite == null) TryGetComponent(out suite);
        if (combattant == null) TryGetComponent(out combattant);
        if (arme == null) TryGetComponent(out arme);
        if (!Possible()) return;
        if (combattant != null && combattant.Choix is Decision.SeRend or Decision.Fuit or Decision.VersSonArme) return;
        // Sous le feu, seuls les plus courageux y vont tout de suite
        if (fiche.Courage < 0.65f && adrenaline != null && Time.time - adrenaline.DernierDanger < 2.5f) return;
        EtatBlesse choix = null;
        float mieux = portee;
        foreach (var z in ZonesDuCorps.Tous)
        {
            if (z == null || z.gameObject == gameObject || !z.TryGetComponent<EtatBlesse>(out var b) || b.Aide != null || !ABesoin(b)) continue;
            if (FichePNJ.De(b.gameObject).Bande != fiche.Bande) continue;
            float d = Vector3.Distance(transform.position, b.Corps.Squelette.Bassin.position) - (b.Actuel == EtatDuCorps.Agonie ? 2f : 0f);
            if (d < mieux) (mieux, choix) = (d, b);
        }
        if (choix != null) Secourir(choix);
    }

    /// <summary>Il va aider cette personne.</summary>
    public void Secourir(EtatBlesse qui)
    {
        if (combattant == null) TryGetComponent(out combattant);
        if (arme == null) TryGetComponent(out arme);
        (Blesse, qui.Aide, DistanceTiree, avance) = (qui, this, 0f, 0f);
        if (arme != null) { arme.Viser(null); arme.Ranger(); }
        corps.FaceVers = Vector3.zero;
        aCouvrir = ChercherLAbri();
        Passer(EtapeDeSecours.Rejoindre);
    }

    private void Passer(EtapeDeSecours e) { Etape = e; depuis = Time.time; }

    /// <summary>Il arrête d'aider.</summary>
    public void Arreter(bool soigne)
    {
        if (!EnCours) return;
        if (geste != null) geste.Arreter();
        LeTraverser(false);
        if (Blesse != null) { Blesse.Aide = null; if (Blesse.Corps.EstTire) Blesse.Corps.Lacher(); }
        Blesse = null;
        Etape = EtapeDeSecours.Aucune;
        corps.Moteur.AccroupiVoulu = false;
        corps.FaceVers = Vector3.zero;
        corps.Avancer(Vector3.zero, 0f);
        if (combattant != null) combattant.EnPause = false;
        prochain = Time.time + 2f;
        Fini?.Invoke(soigne);
    }

    // Le danger connu : sa cible, ou celui qui a tiré sur le blessé
    private bool Danger(out Vector3 place)
    {
        place = Vector3.zero;
        // Il l'a vécu lui-même, ou il voit que son ami vient d'être touché
        float quand = adrenaline != null ? adrenaline.DernierDanger : float.NegativeInfinity;
        if (Blesse.TryGetComponent<Adrenaline>(out var a)) quand = Mathf.Max(quand, a.DernierDanger);
        if (Time.time - quand > 15f) return false;
        Transform t = combattant != null && combattant.Cible != null ? combattant.Cible : Blesse.Blessures.DernierImpact.tireur != null ? Blesse.Blessures.DernierImpact.tireur.transform : null;
        if (t == null) return false;
        place = t.position;
        return true;
    }

    // Le danger ne voit pas quelqu'un couché ici
    private Vector3 dangerConnu;
    private bool EstCache(Vector3 ici) => Physics.Linecast(dangerConnu + Vector3.up * 1.5f, ici + Vector3.up * 0.12f, out var t, ~0, QueryTriggerInteraction.Ignore)
        && Vector3.Distance(t.point, ici) < 3f && t.normal.y < 0.6f && t.collider.GetComponentInParent<HumanoidRagdoll>() == null;

    private bool ChercherLAbri()
    {
        if (!Danger(out Vector3 d)) return false;
        dangerConnu = d;
        Vector3 ici = Blesse.Corps.Squelette.Bassin.position;
        if (EstCache(ici)) return false; // déjà à l'abri
        return Abri.Chercher(Blesse.transform, d, abriMaximum, out abri, out bas) && Vector3.Distance(abri, ici) > 1f;
    }

    // ------------------------------------------------------------------
    // Agir
    // ------------------------------------------------------------------

    private static Vector3 Plat(Vector3 v) { v.y = 0f; return v; }
    private Vector3 Buste => Blesse.Corps.Squelette.Colonne[^1].position;
    // Du bassin vers la tête du blessé
    private Vector3 Axe { get { Vector3 v = Plat(Blesse.Corps.Squelette.Tete.position - Blesse.Corps.Squelette.Bassin.position); return v.sqrMagnitude > 0.01f ? v.normalized : Blesse.transform.forward; } }

    private Vector3 PlaceDuSoin()
    {
        Vector3 p = GesteDeSoin.PointASoigner(Blesse), axe = Axe, c = Vector3.Cross(Vector3.up, axe);
        if (Vector3.Dot(transform.position - p, c) < 0f) c = -c;
        // Contre un mur : l'autre côté
        if (Physics.Raycast(p + Vector3.up * 0.5f, c, 0.85f, ~0, QueryTriggerInteraction.Ignore)) c = -c;
        return new Vector3(p.x, transform.position.y, p.z) + c * 0.52f;
    }

    private void Rejoindre()
    {
        Vector3 but = aCouvrir ? Buste + Axe * 0.72f : PlaceDuSoin(), v = Plat(but - transform.position);
        if (Time.time - depuis > 9f) { Arreter(false); prochain = Time.time + 10f; return; }
        if (v.magnitude < (aCouvrir ? 0.28f : 0.6f))
        {
            geste = GesteDeSoin.De(gameObject);
            if (!aCouvrir) { Passer(EtapeDeSecours.SInstaller); return; }
            marche = Axe;
            bassinDepart = Blesse.Corps.Squelette.Bassin.position;
            (bougeDe, bougeA, butAvant, detourCherche) = (bassinDepart, Time.time, 99f, false);
            Passer(EtapeDeSecours.Tirer);
            return;
        }
        corps.FaceVers = Vector3.zero;
        Vector3 d = v.magnitude > 1.5f ? Evitement.Chercher(transform, v, ref cote) : v;
        corps.Avancer(d, v.magnitude > 2.2f ? 4f : Mathf.Clamp(v.magnitude * 1.6f, 0.7f, 1.8f));
    }

    // Il le prend sous les bras et recule jusqu'à l'abri. Le corps tourne derrière lui
    private void Tirer()
    {
        Vector3 bassin = Blesse.Corps.Squelette.Bassin.position, vers = Plat(Buste - transform.position), but = Plat(abri - bassin);
        corps.FaceVers = vers;
        corps.Moteur.AccroupiVoulu = true; // les jambes fléchies : il tire avec tout son poids
        geste.Commencer(GesteDAide.Tirer, Blesse);
        DistanceTiree = Plat(bassin - bassinDepart).magnitude;
        // Il avance encore, même quand il fait demi-tour avec lui et repasse près du départ
        if (Plat(bassin - bougeDe).magnitude > 0.12f) (bougeDe, bougeA) = (bassin, Time.time);
        // Tout le corps du blessé doit être à l'abri, pas seulement celui qui tire
        bool arrive = but.magnitude < 0.2f || but.magnitude < 0.6f && (EstCache(bassin) || but.magnitude > butAvant + 0.001f && Time.time - depuis > 1.2f);
        butAvant = but.magnitude;
        if (arrive || Time.time - depuis > 20f || Time.time - Mathf.Max(bougeA, depuis + 0.6f) > 1.5f)
        {
            geste.Arreter();
            Blesse.Corps.Lacher();
            LeTraverser(false);
            Passer(EtapeDeSecours.SInstaller);
            return;
        }
        if (Time.time - depuis < 0.6f) { corps.Avancer(Vector3.zero, 0f, vers); return; } // le temps de se baisser et de l'attraper
        // Il recule un peu au-delà de l'abri : le blessé est derrière lui dans la marche
        Vector3 fin = abri + but.normalized * 1.1f;
        if (!detourCherche) { detourCherche = true; etapes = Detour(fin); }
        while (etapes.Count > 0 && Plat(etapes[0] - transform.position).magnitude < 0.45f) etapes.RemoveAt(0);
        if (etapes.Count > 0) fin = etapes[0];
        marche = Vector3.RotateTowards(marche, Plat(fin - transform.position).normalized, 70f * Mathf.Deg2Rad * Time.deltaTime, 0f);
        Vector3 d = Evitement.Libre(transform, marche, 0.5f) ? marche : Evitement.Chercher(transform, marche, ref cote, 0.8f);
        corps.Avancer(d, d == Vector3.zero ? 0f : vitesseEnTirant, vers);
        // La prise : entre ses mains, à hauteur de ses genoux
        Blesse.Corps.TirePar(transform.position + vers.normalized * 0.42f + Vector3.up * 0.46f, vitesseEnTirant * 1.9f);
        if (!leTraverse && Blesse.Corps.Ragdoll.IsRagdoll) LeTraverser(true);
    }

    // Un mur entre lui et l'abri : il passe par le bout le plus proche et s'y tient, au lieu d'hésiter devant
    private bool detourCherche;
    private System.Collections.Generic.List<Vector3> etapes = new System.Collections.Generic.List<Vector3>();
    private System.Collections.Generic.List<Vector3> Detour(Vector3 fin)
    {
        var chemin = new System.Collections.Generic.List<Vector3>();
        Vector3 ici = transform.position, v = Plat(fin - ici);
        if (!Mur(ici, v.normalized, v.magnitude, out var mur)) return chemin;
        Vector3 n = Plat(mur.normal).normalized, le_long = Vector3.Cross(Vector3.up, n);
        float mieux = float.PositiveInfinity;
        foreach (float s in new[] { 1f, -1f })
            for (float k = 0.3f; k < 7f; k += 0.3f)
            {
                Vector3 o = new Vector3(mur.point.x, ici.y, mur.point.z) + n * 0.6f + le_long * (s * k);
                if (Mur(o - le_long * (s * 0.3f), le_long * s, 0.3f, out _)) break; // un autre mur ferme ce côté
                if (Mur(o, -n, 1.7f, out _)) continue;
                Vector3 a = o + le_long * (s * 0.2f), c = a - n * 1.7f;
                float total = Plat(a - ici).magnitude + Plat(fin - c).magnitude;
                if (total < mieux) { mieux = total; chemin.Clear(); chemin.Add(a); chemin.Add(c); }
                break;
            }
        return chemin;
    }

    // Un obstacle fixe sur ce trajet, à hauteur de taille. Les gens et les petits objets ne comptent pas
    private static readonly RaycastHit[] murs = new RaycastHit[12];
    private static bool Mur(Vector3 de, Vector3 vers, float distance, out RaycastHit mur)
    {
        mur = default;
        float pres = float.PositiveInfinity;
        int n = Physics.SphereCastNonAlloc(de + Vector3.up * 0.75f, 0.26f, vers, murs, distance, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var t = murs[i];
            if (t.distance <= 0f || t.distance >= pres || t.normal.y > 0.7f || t.collider is CharacterController || t.collider.GetComponentInParent<HumanoidRagdoll>() != null) continue;
            if (t.collider.attachedRigidbody is { isKinematic: false, mass: < 15f }) continue;
            (pres, mur) = (t.distance, t);
        }
        return pres < float.PositiveInfinity;
    }

    // Tant qu'il le tire, son corps n'est pas une marche : sinon, bloqué contre un mur, il monterait dessus en le soulevant
    private bool leTraverse;
    private void LeTraverser(bool oui)
    {
        if (leTraverse == oui) return;
        leTraverse = oui;
        if (Blesse == null) return;
        foreach (var c in Blesse.GetComponentsInChildren<Collider>(true)) if (c != null) Physics.IgnoreCollision(corps.Moteur.Corps, c, oui);
    }

    private void SInstaller()
    {
        corps.FaceVers = Vector3.zero;
        if (!Blesse.Corps.AuRepos) { corps.Avancer(Vector3.zero, 0f, Plat(Buste - transform.position)); if (Time.time - depuis > 6f) Arreter(false); return; }
        Vector3 v = Plat(PlaceDuSoin() - transform.position), vers = Plat(GesteDeSoin.PointASoigner(Blesse) - transform.position);
        if (v.magnitude > 0.14f && Time.time - depuis < 4f) { corps.FaceVers = vers; corps.Avancer(v, Mathf.Clamp(v.magnitude * 2f, 0.5f, 1.3f)); return; }
        if (Vector3.Angle(transform.forward, vers) > 35f && Time.time - depuis < 5f) { corps.FaceVers = Vector3.zero; corps.Avancer(Vector3.zero, 0f, vers); return; }
        if (arme != null) arme.Ranger();
        corps.FaceVers = Vector3.zero;
        corps.Moteur.AccroupiVoulu = false;
        avance = 0f;
        if (geste.SAgenouiller(Blesse)) Passer(EtapeDeSecours.Soigner); else if (Time.time - depuis > 6f) Arreter(false);
    }

    private void Soigner()
    {
        if (!geste.AGenou) { Arreter(false); return; }
        geste.SePlacer();
        if (Time.time - depuis < 0.5f) return; // il pose le genou
        avance += Time.deltaTime;
        if (avance < duree) return;
        Blesse.RecevoirDesSoins(gameObject);
        Arreter(true);
    }
}
