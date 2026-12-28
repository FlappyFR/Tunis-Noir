using System;
using UnityEngine;

/// <summary>Ce qu'un combattant est en train de faire.</summary>
public enum Decision { Calme, Combat, SeRend, Fuit, VersSonArme, DeuxiemeArme, MainsNues, HorsCombat, DernierSursaut }

/// <summary>Comment il se bat en ce moment : à sa distance, en reculant, ou en avançant sur sa cible.</summary>
public enum ConsigneDeCombat { Normale, Recule, Avance }

/// <summary>
/// Quelqu'un qui se bat, version simple : il sort son arme, vise et tire sur sa cible, et choisit quoi faire quand il est désarmé, selon son courage
/// (docs/ZONES_DU_CORPS.md, partie 3). Donne seulement des ordres à CorpsPNJ et ArmePNJ : un vrai cerveau pourra le remplacer.
/// </summary>
[DefaultExecutionOrder(-26)]
[RequireComponent(typeof(CorpsPNJ), typeof(ArmePNJ))]
[DisallowMultipleComponent]
public class CombattantPNJ : MonoBehaviour, IGuetteur
{
    [Header("Tir")]
    [Tooltip("Distance où il s'arrête pour tirer (min, max), en mètres.")] [SerializeField] private Vector2 distance = new Vector2(6f, 16f);
    [Tooltip("Temps entre deux balles d'une même série (s).")] [SerializeField] private Vector2 entreDeuxTirs = new Vector2(0.32f, 0.6f);
    [Tooltip("Temps entre deux séries (s).")] [SerializeField] private Vector2 entreDeuxSeries = new Vector2(0.9f, 1.9f);
    [SerializeField] private Vector2Int ballesParSerie = new Vector2Int(1, 3);
    [Tooltip("Où il vise : part pour le torse, les jambes, les bras et la tête.")] [SerializeField] private Vector4 vise = new Vector4(75f, 15f, 7f, 3f);
    [Tooltip("Décoché : il vise sans tirer.")] [SerializeField] private bool tire = true;
    [Header("À mains nues")]
    [SerializeField] private float degatsDuPoing = 7f;
    [SerializeField] private float vitesseDeCourse = 4.6f;

    public Decision Choix { get; private set; }
    /// <summary>Celui qu'il combat.</summary>
    public Transform Cible { get; private set; }
    public event Action<Decision> ChoixChange;
    public bool Tire { get => tire; set => tire = value; }
    /// <summary>Nombre de balles tirées et de coups de poing donnés (essais).</summary>
    public int Tirs { get; private set; }
    public int Coups { get; private set; }
    /// <summary>Un autre script le dirige (SuiteBlesse) : celui-ci ne donne plus d'ordres de marche ni de visée.</summary>
    public bool EnPause { get; set; }
    public ConsigneDeCombat Consigne { get; set; }

    private CorpsPNJ corps;
    private ArmePNJ arme;
    private EtatBlesse etat;
    private FichePNJ fiche;
    private MainsIK mains;
    private float prochainTir, desarmeDepuis, cote, ramasseDepuis = -1f, finDuPoing = -1f, impactDuPoing = -1f;
    private int reste;
    private Vector3 decalageVise;
    private Etat poing, ramasser;
    private ModeleArme aRamasser;
    private bool surprise;

    private void Awake()
    {
        corps = GetComponent<CorpsPNJ>();
        arme = GetComponent<ArmePNJ>();
        fiche = FichePNJ.De(gameObject);
        TryGetComponent(out etat);
        TryGetComponent(out mains);
        poing = new Etat("Coup de poing", Priorites.Geste) { PiloteLeCorps = true, PrendLeHaut = true, FinAutomatique = true, IK = new Poids(1f, 0f, 0f, 0f), Fin = _ => FinDuGeste() };
        ramasser = new Etat("Ramasser", Priorites.Geste) { PiloteLeCorps = true, PrendLeHaut = true, FinAutomatique = true, VerrouillerLesPieds = true, IK = new Poids(1f, 0f, 1f, 0f), Fin = _ => FinDuGeste() };
    }

    private void Start()
    {
        if (etat == null) TryGetComponent(out etat);
        if (mains == null) mains = corps.Mains;
        if (!TryGetComponent<ReponseDeRue>(out _)) gameObject.AddComponent<ReponseDeRue>();
        if (TryGetComponent<Blessures>(out var b)) b.Touche += Blesse;
        arme.ArmeLachee += Desarme;
    }

    private void OnDestroy()
    {
        if (TryGetComponent<Blessures>(out var b)) b.Touche -= Blesse;
        if (arme != null) arme.ArmeLachee -= Desarme;
    }

    // ------------------------------------------------------------------
    // Savoir qui est dangereux
    // ------------------------------------------------------------------

    public bool ARepere(GameObject q) => Cible != null && q != null && (Cible == q.transform || Cible.IsChildOf(q.transform));

    /// <summary>Il entre dans le combat contre cette personne.</summary>
    public void Attaquer(Transform cible)
    {
        // La nuit de la neige : ils se regardent, et passent leur chemin
        if (cible != null && NuitDeNeige.Treve && LaRue.EstLeJoueur(cible.gameObject)) { if (corps != null && corps.Valide) corps.Regard.Attirer(1, cible.position + Vector3.up * 1.6f, 2f); return; }
        Cible = cible;
        if (cible == null) { Decider(Decision.Calme); return; }
        if (!rencontre && LaRue.EstLeJoueur(cible.gameObject)) { rencontre = true; Impression = LaRue.PremiereImpression(Quartier.De(transform.position)); }
        if (Choix is Decision.Calme && TryGetComponent<Adrenaline>(out var a)) a.EntrerDansLeCombat();
        if (arme.EstArme || arme.EstSortie) Decider(Decision.Combat);
        else ReagirSansArme();
    }

    /// <summary>Il pose tout et se calme.</summary>
    public void Calmer() { Cible = null; arme.Viser(null); Decider(Decision.Calme); }

    // Une balle : il sait maintenant d'où vient le danger
    private void Blesse(ImpactBalle i, ResultatImpact r)
    {
        if (i.tireur != null && LaRue.EstLeJoueur(i.tireur)) NuitDeNeige.Rompre();
        if (Cible == null && i.tireur != null && i.tireur != gameObject) Attaquer(i.tireur.transform);
    }

    private void Decider(Decision d)
    {
        if (d == Choix) return;
        Choix = d;
        surprise = false;
        SeMontrer();
        abri = null;
        renduDepuis = tranquilleDepuis = -1f;
        if (d is Decision.SeRend or Decision.Fuit or Decision.MainsNues or Decision.VersSonArme or Decision.Calme or Decision.HorsCombat) arme.Viser(null);
        ChoixChange?.Invoke(d);
    }

    // ------------------------------------------------------------------
    // Désarmé
    // ------------------------------------------------------------------

    private void Desarme(ModeleArme modele)
    {
        aRamasser = modele;
        if (Cible == null || Choix == Decision.SeRend || etat != null && etat.HorsDeCombat) return;
        desarmeDepuis = Time.time;
        surprise = true; // une demi-seconde pour comprendre que sa main est vide
    }

    /// <summary>Ce que fait cette personne sans arme en main, selon son courage.</summary>
    public Decision SelonLeCourage()
    {
        float c = Mathf.Clamp01(fiche.Courage + (TenteSaChance ? 0.25f : 0f) - Mathf.Clamp(Impression.y, 0f, 100f) * 0.002f);
        if (c < 0.4f) return fiche.Temperament < 0.5f ? Decision.SeRend : Decision.Fuit;
        if (c <= 0.7f)
        {
            if (arme.PlusDeBras) return Decision.Fuit;
            if (arme.Deuxieme != null) return Decision.DeuxiemeArme;
            return aRamasser != null && !aRamasser.EstTenue && Vector3.Distance(aRamasser.transform.position, transform.position) < 12f ? Decision.VersSonArme : Decision.Fuit;
        }
        return arme.PlusDeBras ? Decision.SeRend : Decision.MainsNues;
    }

    private void ReagirSansArme() => Decider(SelonLeCourage());

    [Tooltip("Sous ces points de vie, quelqu'un de courage moyen cherche à fuir ou à se rendre.")] [SerializeField] private float vieCritique = 40f;
    private bool aSauveSaPeau;
    // Un blessé qu'un ami a relevé revient au combat : il a déjà choisi
    private bool TropBlesse() => etat != null && !etat.DejaReleve && etat.PeutAgir && etat.Blessures.Plaies.Count > 0 && fiche.Courage <= 0.7f && etat.Sante.PointsDeVie < (CedePlusTot() ? ReglagesRue.ParDefaut.vieQuiFaitCeder : vieCritique);
    // « Celui qui casse les genoux » : les moins courageux n'attendent pas la deuxième balle
    private bool CedePlusTot() => fiche.Courage < 0.5f && Cible != null && LaRue.EstLeJoueur(Cible.gameObject) && SignatureTireur.Active(Quartier.De(transform.position)) == Signature.Genoux;

    // ------------------------------------------------------------------
    // Ce que la rue lui a raconté du joueur (Rue/ReponseDeRue)
    // ------------------------------------------------------------------

    /// <summary>Il se bat derrière un mur bas quand il en trouve un.</summary>
    public bool Prudent { get; set; }
    /// <summary>Il ne reste jamais planté : il se décale en visant.</summary>
    public bool Mobile { get; set; }
    /// <summary>Le joueur laisse toujours une chance : il la tente plus souvent.</summary>
    public bool TenteSaChance { get; set; }
    /// <summary>Respect (x) et peur (y) que lui inspire le joueur, fixés à leur première rencontre.</summary>
    public Vector2 Impression { get; private set; }
    /// <summary>Caché derrière son mur bas (essais).</summary>
    public bool EstCache => cache;
    private bool rencontre, cache;
    private Vector3? abri;
    private Vector3 cibleDeLAbri;
    private float prochainAbri, changeDeCote, cachePuisDebout, sensDuPas, renduDepuis = -1f, tranquilleDepuis = -1f;

    // Où il va et comment il se tient quand on lui a parlé des genoux. Faux : pas de mur bas près de lui
    private bool DerriereUnMurBas(Vector3 vers)
    {
        if (!Prudent) return false;
        // Il ne change de place que si sa cible a bougé : son mur ne le protège peut-être plus
        if (abri == null || !cache && Time.time > prochainAbri && (Cible.position - cibleDeLAbri).sqrMagnitude > 9f)
        {
            if (Time.time < prochainAbri) return false;
            prochainAbri = Time.time + 4f;
            cibleDeLAbri = Cible.position;
            abri = Abri.Chercher(transform, Cible.position, 12f, out var place, out _, true) ? place : null;
            if (abri == null) return false;
        }
        Vector3 pas = Vers(abri.Value);
        if (pas.magnitude > 0.35f)
        {
            SeMontrer();
            Vector3 libre = Evitement.Chercher(transform, pas, ref cote);
            corps.Avancer(libre, libre == Vector3.zero ? 0f : Mathf.Lerp(1.2f, 2.4f, pas.magnitude), vers);
            cachePuisDebout = Time.time + 1.2f;
            return true;
        }
        // Un genou à terre, puis il se lève le temps d'une ou deux balles
        corps.Avancer(Vector3.zero, 0f, vers);
        if (cache && !abrite.AGenou) cache = false; // une balle ou un choc l'a relevé
        if (Time.time > cachePuisDebout)
        {
            if (cache) SeMontrer();
            else if (!arme.Tir.Occupee) { if (abrite == null) abrite = GesteDeSoin.De(gameObject); cache = abrite.SeCacher(); }
            cachePuisDebout = Time.time + (cache ? UnityEngine.Random.Range(1.8f, 3f) : UnityEngine.Random.Range(1.6f, 2.4f));
        }
        return true;
    }

    private GesteDeSoin abrite;
    private void SeMontrer()
    {
        if (!cache) return;
        cache = false;
        if (abrite.Quoi == GesteDAide.SeCacher) abrite.Arreter();
    }

    // Les mains en l'air : si le joueur s'éloigne ou range son arme, il finit par partir
    private void AttendreQuOnLeLaisse()
    {
        if (Cible == null || !LaRue.EstLeJoueur(Cible.gameObject)) return;
        if (renduDepuis < 0f) renduDepuis = Time.time;
        bool tranquille = Vers(Cible.position).magnitude > 9f || Cible.TryGetComponent<IPorteurArme>(out var p) && p.EnMain == null;
        if (!tranquille) { tranquilleDepuis = -1f; return; }
        if (tranquilleDepuis < 0f) tranquilleDepuis = Time.time;
        if (Time.time - renduDepuis < 5f || Time.time - tranquilleDepuis < 3f) return;
        if (etat != null) LaRue.EstReparti(etat, Cible.gameObject);
        Fuir();
    }

    /// <summary>Il lève les mains : il ne se bat plus. Son arme tombe à ses pieds.</summary>
    public void SeRendre()
    {
        Decider(Decision.SeRend);
        if (arme.EnMain == null && arme.EnMouvement == null) return;
        if (TryGetComponent<LacherArme>(out var l)) l.Lacher(transform.forward, 0.25f); else arme.Lacher(transform.forward * 0.5f);
    }
    public void Fuir() => Decider(Decision.Fuit);
    public bool Debout => corps.Debout;

    // ------------------------------------------------------------------
    // Agir
    // ------------------------------------------------------------------

    private void Update()
    {
        if (etat != null && etat.HorsDeCombat)
        {
            if (Choix == Decision.DernierSursaut ? etat.Actuel == EtatDuCorps.KO : PeutEncoreSeBattre()) { DernierSursaut(); return; }
            if (Choix == Decision.HorsCombat) return;
            arme.PeutTirerAuSol = false;
            arme.Viser(null);
            Decider(Decision.HorsCombat);
            return;
        }
        if (Choix is Decision.HorsCombat or Decision.DernierSursaut) Decider(Decision.Calme);
        if (Choix == Decision.Calme || Cible == null || EnPause) return;
        if (Choix != Decision.SeRend && Choix != Decision.Fuit && LaRue.EstLeJoueur(Cible.gameObject)) Affrontement.Signaler();
        if (Choix == Decision.Combat && !aSauveSaPeau && TropBlesse()) { aSauveSaPeau = true; if (fiche.Temperament < 0.5f) SeRendre(); else Decider(Decision.Fuit); return; }
        if (Choix == Decision.Combat && arme.EstSortie && corps.Allonge && etat != null && etat.Conscient) { TirerDuSol(); return; }
        if (corps.Debout) arme.PeutTirerAuSol = false;
        if (surprise && Time.time - desarmeDepuis > 0.55f && (etat == null || etat.PeutAgir)) { surprise = false; ReagirSansArme(); }
        if (etat != null && !etat.PeutAgir || !corps.Debout) { if (poing.EnCours || ramasser.EnCours) return; arme.Viser(null); return; }
        if (surprise) { corps.Avancer(Vector3.zero, 0f, Vers(Cible.position)); return; }
        switch (Choix)
        {
            case Decision.Combat: Combattre(); break;
            case Decision.DeuxiemeArme: if (arme.EstSortie) Decider(Decision.Combat); else if (arme.Etape == InventaireArmes.EtapeChangement.Aucune && !arme.SortirLaDeuxieme()) Decider(Decision.Fuit); corps.Avancer(Vector3.zero, 0f, Vers(Cible.position)); break;
            case Decision.VersSonArme: AllerALArme(); break;
            case Decision.MainsNues: MainsNues(); break;
            case Decision.Fuit: Courir(-Vers(Cible.position), Mathf.Lerp(6.2f, 5f, fiche.Courage)); break;
            case Decision.SeRend: corps.FaceVers = Vector3.zero; corps.Avancer(Vector3.zero, 0f, Vers(Cible.position)); AttendreQuOnLeLaisse(); break;
        }
    }

    private void LateUpdate() { if (Choix == Decision.SeRend && corps.Debout && (etat == null || !etat.EnDouleur)) LeverLesMains(); BrasContreLui(); }

    private Vector3 Vers(Vector3 p) { Vector3 v = p - transform.position; v.y = 0f; return v; }

    private void Courir(Vector3 direction, float vitesse)
    {
        corps.FaceVers = Vector3.zero;
        Vector3 d = Evitement.Chercher(transform, direction, ref cote);
        corps.Avancer(d, d == Vector3.zero ? 0f : vitesse);
    }

    private void Combattre()
    {
        if (!arme.EstSortie)
        {
            if (arme.Etape == InventaireArmes.EtapeChangement.Aucune && !arme.Sortir() && !arme.EstArme) { ReagirSansArme(); return; }
            corps.Avancer(Vector3.zero, 0f, Vers(Cible.position));
            prochainTir = Time.time + 0.7f;
            return;
        }
        Vector3 vers = Vers(Cible.position);
        float d = vers.magnitude;
        arme.Viser(cache ? null : PointVise()); // caché, l'arme est basse : elle ne dépasse pas du mur
        // Il garde ses distances, sans courir : une arme levée se porte en marchant
        Vector3 pas = Consigne switch
        {
            ConsigneDeCombat.Recule => d < distance.y + 8f ? -vers : Vector3.zero,
            ConsigneDeCombat.Avance => d > 2.2f ? vers : Vector3.zero,
            _ => d > distance.y ? vers : d < distance.x ? -vers : Vector3.zero,
        };
        if (Consigne != ConsigneDeCombat.Normale || !DerriereUnMurBas(vers))
        {
            if (Mobile && pas == Vector3.zero)
            {
                // Quelques pas de côté, un arrêt, puis l'autre côté : une tête qui bouge se vise mal
                if (Time.time > changeDeCote) { changeDeCote = Time.time + UnityEngine.Random.Range(0.7f, 1.5f); sensDuPas = sensDuPas != 0f && UnityEngine.Random.value < 0.35f ? 0f : sensDuPas > 0f ? -1f : 1f; }
                pas = Vector3.Cross(Vector3.up, vers) * sensDuPas;
            }
            Vector3 libre = pas == Vector3.zero ? Vector3.zero : Evitement.Chercher(transform, pas, ref cote);
            corps.Avancer(libre, libre == Vector3.zero ? 0f : Consigne == ConsigneDeCombat.Avance ? 2.1f : d > distance.y || Mobile ? 1.7f : 1.2f, vers);
        }

        var etatArme = arme.EnMain.Etat;
        if (etatArme.balles <= 0 || etatArme.enrayee) { if (!arme.Tir.Occupee) arme.Tir.Recharger(); return; }
        if (!tire || cache || arme.Tir.Occupee || arme.EstBaissee || !arme.Posture.EstLevee || Time.time < prochainTir || !LigneLibre()) return;
        if (!arme.Tirer()) return;
        Tirs++;
        if (--reste <= 0) { reste = UnityEngine.Random.Range(ballesParSerie.x, ballesParSerie.y + 1); prochainTir = Time.time + UnityEngine.Random.Range(entreDeuxSeries.x, entreDeuxSeries.y) * (Consigne == ConsigneDeCombat.Avance ? 0.45f : 1f); }
        else prochainTir = Time.time + UnityEngine.Random.Range(entreDeuxTirs.x, entreDeuxTirs.y);
        ChoisirOuViser();
    }

    // 75 % torse, 15 % jambes, 7 % bras, 3 % tête
    private void ChoisirOuViser()
    {
        float x = UnityEngine.Random.value * (vise.x + vise.y + vise.z + vise.w), c = UnityEngine.Random.value < 0.5f ? -1f : 1f;
        decalageVise = x < vise.x ? new Vector3(UnityEngine.Random.Range(-0.08f, 0.08f), UnityEngine.Random.Range(1.05f, 1.35f), 0f)
            : x < vise.x + vise.y ? new Vector3(0.1f * c, UnityEngine.Random.Range(0.35f, 0.75f), 0f)
            : x < vise.x + vise.y + vise.z ? new Vector3(0.24f * c, 1.15f, 0f) : new Vector3(0f, 1.62f, 0f);
    }

    /// <summary>L'endroit du corps de sa cible qu'il vise.</summary>
    public Vector3 PointVise()
    {
        if (decalageVise == Vector3.zero) ChoisirOuViser();
        Vector3 p = Cible.position;
        float haut = Cible.TryGetComponent<CharacterController>(out var cc) && cc.enabled ? cc.height / 1.8f : 1f;
        if (Cible.TryGetComponent<HumanoidRagdoll>(out var r) && r.IsRagdoll) return r.Hips.position + Vector3.up * 0.1f;
        return p + Cible.right * decalageVise.x + Vector3.up * (decalageVise.y * haut);
    }

    private static readonly RaycastHit[] vus = new RaycastHit[16];
    private bool LigneLibre()
    {
        Vector3 de = corps.Squelette.Tete.position + Vector3.up * 0.08f, vers = PointVise() - de;
        int n = Physics.RaycastNonAlloc(de, vers.normalized, vus, Mathf.Max(0.1f, vers.magnitude - 0.4f), ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var t = vus[i].collider.transform;
            if (t.IsChildOf(transform) || t.IsChildOf(Cible) || vus[i].collider.GetComponentInParent<ModeleArme>() != null) continue;
            return false;
        }
        return true;
    }

    // ------------------------------------------------------------------
    // Par terre
    // ------------------------------------------------------------------

    // Tombé, l'arme encore en main : il s'assoit, se tourne vers sa cible et tire
    private void TirerDuSol()
    {
        if (corps.PoseAuSol != Geste.SolAssis) { etat.PoseVoulue = Geste.SolAssis; return; }
        arme.PeutTirerAuSol = true;
        Vector3 vers = Vers(Cible.position);
        corps.TournerAuSol(vers);
        bool enFace = Vector3.Angle(transform.forward, vers) < 55f;
        arme.Viser(enFace ? PointVise() : null);
        var e = arme.EnMain.Etat;
        if (e.balles <= 0 || e.enrayee) { if (!arme.Tir.Occupee) arme.Tir.Recharger(); return; }
        if (!tire || !enFace || arme.Tir.Occupee || arme.EstBaissee || !arme.Posture.EstLevee || Time.time < prochainTir || !LigneLibre() || !arme.Tirer()) return;
        Tirs++;
        prochainTir = Time.time + UnityEngine.Random.Range(entreDeuxTirs.y, entreDeuxSeries.x);
        ChoisirOuViser();
    }

    // Le genou en miettes, un chef ou quelqu'un de très courageux n'abandonne pas si son arme est tout près
    private bool PeutEncoreSeBattre() => etat.Actuel == EtatDuCorps.KO && etat.KOAuGenou && Cible != null && (fiche.Chef || fiche.Courage >= 0.8f) && !arme.PlusDeBras && !sursautFini
        && aRamasser != null && !aRamasser.EstTenue && corps.Allonge && Vers(aRamasser.transform.position).magnitude < 3f;
    private bool sursautFini;

    private void DernierSursaut()
    {
        if (Choix != Decision.DernierSursaut) { Decider(Decision.DernierSursaut); etat.PeutRamper = true; ramasseDepuis = -1f; }
        if (!corps.Allonge) return;
        if (arme.EstSortie) { TirerDuSol(); return; }
        if (aRamasser == null || aRamasser.EstTenue) { sursautFini = true; etat.PeutRamper = false; Decider(Decision.HorsCombat); return; }
        // Il recule assis, en poussant sur sa bonne jambe
        if (corps.PoseAuSol is not (Geste.SolAssis or Geste.RamperAssis)) { etat.PoseVoulue = Geste.SolAssis; return; }
        Vector3 vers = Vers(aRamasser.transform.position);
        if (ramasseDepuis < 0f && vers.magnitude > 0.55f) { corps.Avancer(vers, 0.4f); return; }
        if (ramasseDepuis < 0f) ramasseDepuis = Time.time;
        float t = Time.time - ramasseDepuis;
        mains.Poser(arme.MainGauche ? 0 : 1, aRamasser.transform.position + Vector3.up * 0.02f, Vector3.up, transform.forward + Vector3.down * 0.2f, 1f, 0.3f);
        if (t > 0.6f && !arme.Reprendre(aRamasser)) aRamasser = null;
        prochainTir = Time.time + 0.8f;
    }

    // ------------------------------------------------------------------
    // Reprendre son arme
    // ------------------------------------------------------------------

    private void AllerALArme()
    {
        if (ramasser.EnCours) { Ramasser(); return; }
        if (arme.EstSortie) { Decider(Decision.Combat); return; }
        if (aRamasser == null || aRamasser.EstTenue) { Decider(arme.Deuxieme != null ? Decision.DeuxiemeArme : Decision.Fuit); return; } // quelqu'un l'a prise avant lui
        Vector3 vers = Vers(aRamasser.transform.position);
        // Il s'arrête un peu avant : sa main va la chercher devant lui
        if (vers.magnitude > 0.62f) { Courir(vers, vers.magnitude > 2f ? vitesseDeCourse : 2f); return; }
        corps.Avancer(Vector3.zero, 0f, vers);
        corps.FaceVers = vers;
        if (corps.Moteur.VitesseSol > 0.4f || Vector3.Angle(transform.forward, vers) > 25f && vers.magnitude > 0.25f) return;
        ramasser.Duree = 1.15f;
        if (!corps.Etats.Demander(ramasser)) return;
        ramasseDepuis = Time.time;
        corps.FaceVers = Vector3.zero;
        corps.Moteur.Arreter();
        corps.Animation.Jouer(arme.MainGauche ? Geste.GenouATerreD : Geste.GenouATerreG, 0.15f, 1.5f);
    }

    private void Ramasser()
    {
        float t = Time.time - ramasseDepuis;
        int main = arme.MainGauche ? 0 : 1;
        if (aRamasser != null && !aRamasser.EstTenue && t < 0.62f)
        {
            if (t > 0.12f) mains.Poser(main, aRamasser.transform.position + Vector3.up * 0.02f, Vector3.up, transform.forward + Vector3.down * 0.2f, 1f, 0.28f);
            if (t > 0.5f && !arme.Reprendre(aRamasser)) aRamasser = null;
        }
    }

    // ------------------------------------------------------------------
    // À mains nues
    // ------------------------------------------------------------------

    private void MainsNues()
    {
        Vector3 vers = Vers(Cible.position);
        if (poing.EnCours)
        {
            if (impactDuPoing > 0f && Time.time > impactDuPoing) { impactDuPoing = -1f; if (vers.magnitude < 1.35f && Vector3.Angle(transform.forward, vers) < 60f) Frapper(vers.normalized); }
            return;
        }
        if (vers.magnitude > 1.05f) { Courir(vers, vers.magnitude > 2.5f ? vitesseDeCourse : 2.4f); return; }
        corps.Avancer(Vector3.zero, 0f, vers);
        corps.FaceVers = vers;
        if (Time.time < finDuPoing + 0.45f || Vector3.Angle(transform.forward, vers) > 30f) return;
        int main = arme.DroiteBlessee ? 0 : arme.GaucheBlessee ? 1 : UnityEngine.Random.value < 0.65f ? 1 : 0;
        poing.Duree = 1f;
        if (!corps.Etats.Demander(poing)) return;
        corps.FaceVers = Vector3.zero;
        corps.Moteur.Arreter();
        corps.Animation.Jouer(main == 1 ? Geste.CoupDePoingD : Geste.CoupDePoingG, 0.12f, 1.05f);
        impactDuPoing = Time.time + 0.47f;
        finDuPoing = Time.time + 1f;
    }

    private void Frapper(Vector3 d)
    {
        Coups++;
        Vector3 p = Cible.position + Vector3.up * 1.45f - d * 0.1f;
        SonsDuJeu.Jouer(SonsDuCorps.ParDefaut.impactCorps, p, 2f, 25f, 0.7f);
        if (Cible.TryGetComponent<Blessures>(out var b) && b.UtiliseLesZones && b.Zones.Analyser(corps.Squelette.Tete.position, (p - corps.Squelette.Tete.position).normalized, 2f, out var t))
            b.Recevoir(new ImpactBalle { degatsImpact = degatsDuPoing, type = TypeDeDegats.Choc, penetration = Penetration.Main, point = t.point, direction = d, poussee = 1.5f, tireur = gameObject, touche = t });
        else if (Cible.GetComponentInParent<Sante>() is { } s) s.RecevoirDegats(degatsDuPoing, gameObject);
    }

    private void FinDuGeste()
    {
        if (!corps.Debout) return;
        corps.Animation.FinirLeGeste(0.3f);
        corps.Regard.YawVoulu = transform.eulerAngles.y;
    }

    // Le bras blessé reste contre le ventre
    private void BrasContreLui()
    {
        if (Choix is not (Decision.MainsNues or Decision.Fuit or Decision.VersSonArme) || !corps.Debout || mains == null || !(arme.DroiteBlessee ^ arme.GaucheBlessee)) return;
        int c = arme.DroiteBlessee ? 1 : 0;
        float s = c == 0 ? -1f : 1f;
        if (ramasser.EnCours || mains.EstReservee(c)) return;
        mains.PoserSurLeCorps(c, corps.Squelette.Colonne[0], new Vector3(-0.03f * s, 0.06f, 0.15f), new Vector3(0.1f * s, 0.05f, 1f), new Vector3(-0.95f * s, 0.1f, 0.15f), 0.97f, 0.35f);
    }

    /// <summary>Les mains en l'air, paumes ouvertes, à hauteur du visage. À appeler à chaque image.</summary>
    public void LeverLesMains()
    {
        if (mains == null) return;
        Vector3 tete = corps.Squelette.Tete.position, devant = transform.forward;
        for (int c = 0; c < 2; c++)
        {
            // Un bras blessé monte moins haut
            float s = c == 0 ? -1f : 1f, haut = (c == 0 ? arme.GaucheBlessee : arme.DroiteBlessee) ? -0.28f : 0.06f, tremble = Mathf.PerlinNoise(Time.time * 5f, c * 7f) * 0.012f;
            Vector3 p = tete + transform.right * (s * 0.3f) + devant * 0.14f + Vector3.up * (haut + tremble);
            mains.Poser(c, p + devant * 0.035f, -devant, Vector3.up + transform.right * (s * 0.12f), 1f, 0.4f, Doigts.Detendus);
        }
    }
}
