using System;
using UnityEngine;

/// <summary>Ce qu'il fait une fois que la douleur est là (docs/REACTIONS_AUX_BALLES.md, partie 6).</summary>
public enum Suite { Aucune, SeFige, Panique, SeProtege, SAccroche, SerreLesDents, Rage }

/// <summary>Sa façon à lui de se relever.</summary>
public enum FaconDeSeRelever { Simple, DUnCoup, EnDeuxFois, MainAuMur, RepousseLAide }

/// <summary>
/// Courage et tempérament décident de la suite : se figer, paniquer, se protéger, s'accrocher, serrer les dents, enrager.
/// Dirige la personne pendant ce temps, puis rend la main à son cerveau (PedestrianAI, CombattantPNJ).
/// À 0 de vie, au KO ou désarmé, ZONES_DU_CORPS passe avant.
/// </summary>
[DefaultExecutionOrder(-27)] // après EtatBlesse, avant les cerveaux
[RequireComponent(typeof(EtatBlesse), typeof(ReactionBalle), typeof(Adrenaline))]
[DisallowMultipleComponent]
public class SuiteBlesse : MonoBehaviour
{
    [Tooltip("Sous ce courage, il ne se relève pas : il attend que ça s'arrête.")] [SerializeField] private float courageDeSeRelever = 0.3f;
    [Tooltip("Sans coup de feu ni danger pendant ce temps, il ose bouger (s).")] [SerializeField] private float calme = 12f;
    [Tooltip("Il cherche un abri jusqu'à cette distance, en mètres.")] [SerializeField] private float distanceAbri = 9f;
    [Tooltip("Rage : il avance encore ce temps, puis s'arrête net (min, max).")] [SerializeField] private Vector2 rage = new Vector2(3f, 5f);
    [Tooltip("S'accroche : il tire bien moins bien.")] [SerializeField] private float bloomQuandIlSAccroche = 1.8f;

    public Suite Actuelle { get; private set; }
    /// <summary>C'est lui qui donne les ordres de marche en ce moment, pas le cerveau.</summary>
    public bool Dirige => Actuelle != Suite.Aucune && !combatContinue;
    public FaconDeSeRelever Releve { get; private set; }
    /// <summary>Une suite commence. / Il s'arrête net après sa rage.</summary>
    public event Action<Suite> Commence;
    public event Action SArreteNet;
    /// <summary>Agit même sans cerveau (essais).</summary>
    public bool SansCerveau { get; set; }
    /// <summary>L'abri choisi, s'il y en a un.</summary>
    public Vector3? AbriChoisi { get; private set; }

    private CorpsPNJ corps;
    private EtatBlesse etat;
    private ReactionBalle reaction;
    private Adrenaline adrenaline;
    private AppuiDecor appui;
    private FichePNJ fiche;
    private ArmePNJ arme;
    private CombattantPNJ combattant;
    private PedestrianAI passant;
    private Transform tireur;
    private Vector3 dangerFixe, but;
    private float depuis, etapeDepuis, cote, prochainRegard, finPrevue, releveA;
    private int etape;
    private bool attendue, combatContinue, rampait, auSolParPeur, accroupi, enDanger;

    private void Awake()
    {
        corps = GetComponent<CorpsPNJ>();
        etat = GetComponent<EtatBlesse>();
        reaction = GetComponent<ReactionBalle>();
        adrenaline = GetComponent<Adrenaline>();
        appui = GetComponent<AppuiDecor>();
        fiche = FichePNJ.De(gameObject);
    }

    private void Start() { TryGetComponent(out arme); TryGetComponent(out combattant); TryGetComponent(out passant); }
    private void OnEnable() { reaction.Reagit += SurReaction; corps.VaSeRelever += ChoisirLeReleve; }
    private void OnDisable() { reaction.Reagit -= SurReaction; corps.VaSeRelever -= ChoisirLeReleve; Finir(); }

    /// <summary>Le tableau du document.</summary>
    public static Suite Choisir(float courage, float temperament)
    {
        bool fort = temperament >= 0.5f;
        if (courage < 0.4f) return fort ? Suite.Panique : Suite.SeFige;
        if (courage <= 0.7f) return fort ? Suite.SAccroche : Suite.SeProtege;
        return fort ? Suite.Rage : Suite.SerreLesDents;
    }

    private bool AUnCerveau => SansCerveau || combattant != null && combattant.enabled || passant != null && passant.enabled;
    private Vector3 Danger => tireur != null ? tireur.position : dangerFixe;
    private float Duree => Time.time - depuis;

    private void SurReaction(Reaction r)
    {
        var i = reaction.DernierImpact;
        tireur = i.tireur != null && i.tireur != gameObject ? i.tireur.transform : null;
        dangerFixe = transform.position - Plat(i.direction).normalized * 8f;
        if (combattant == null) TryGetComponent(out combattant);
        if (arme == null) TryGetComponent(out arme);
        Finir();
        attendue = enDanger = true;
    }

    // ------------------------------------------------------------------
    // Chaque image
    // ------------------------------------------------------------------

    private void Update()
    {
        if (corps.Actuelle == CorpsPNJ.Phase.SeReleve) { AccompagnerLeReleve(); return; }
        if (!AUnCerveau) return;
        if (etat.HorsDeCombat || !etat.Conscient || etat.Sonne) { attendue = false; Finir(); return; }
        // Désarmé en plein combat : c'est ZONES_DU_CORPS qui dit quoi faire
        if (combattant != null && arme != null && combattant.Cible != null && !arme.EstSortie && !arme.EstArme) { attendue = false; Finir(); ResterParPeur(); return; }
        ResterParPeur();
        if (attendue)
        {
            if (reaction.Actuelle != ReactionBalle.Etape.Rien || appui.SeTient || !(etat.PeutAgir || corps.Allonge)) return;
            attendue = false;
            Commencer(Choisir(fiche.Courage, fiche.Temperament));
        }
        if (Actuelle == Suite.Aucune) return;
        if (combattant != null) combattant.EnPause = Dirige;
        if (corps.Allonge) { AuSol(); return; }
        if (!etat.PeutAgir) return;
        switch (Actuelle)
        {
            case Suite.SeFige: SeFiger(); break;
            case Suite.Panique: Paniquer(); break;
            case Suite.SeProtege: SeProteger(); break;
            case Suite.SAccroche: SAccrocher(); break;
            case Suite.SerreLesDents: ChangerDePlace(); break;
            case Suite.Rage: Enrager(); break;
        }
    }

    private void Commencer(Suite s)
    {
        Actuelle = s;
        (depuis, etapeDepuis, etape, cote, AbriChoisi, accroupi) = (Time.time, Time.time, 0, 0f, null, false);
        combatContinue = s is Suite.SAccroche or Suite.Rage && combattant != null && arme != null && arme.EstArme && combattant.Cible != null;
        if (Dirige && arme != null && s != Suite.SerreLesDents) arme.Viser(null);
        if (combatContinue)
        {
            combattant.Consigne = s == Suite.Rage ? ConsigneDeCombat.Avance : ConsigneDeCombat.Recule;
            finPrevue = Time.time + (s == Suite.Rage ? Mathf.Lerp(rage.x, rage.y, fiche.Hasard(38)) : Mathf.Lerp(7f, 11f, fiche.Hasard(38)));
        }
        else finPrevue = Time.time + Mathf.Lerp(rage.x, rage.y, fiche.Hasard(38));
        Commence?.Invoke(s);
    }

    /// <summary>Il rend la main à son cerveau.</summary>
    public void Finir()
    {
        if (Actuelle == Suite.Aucune) return;
        Actuelle = Suite.Aucune;
        combatContinue = false;
        if (combattant != null) { combattant.EnPause = false; combattant.Consigne = ConsigneDeCombat.Normale; }
        if (arme != null && arme.GeneDuBloom > 1f) arme.GeneDuBloom = 1f;
        if (rampait) { etat.PeutRamper = false; rampait = false; }
        if (etat.PoseVoulue == Geste.SolAssis) etat.PoseVoulue = null;
        if (accroupi) { corps.Moteur.AccroupiVoulu = false; accroupi = false; }
        corps.FaceVers = Vector3.zero;
    }

    private void Etape(int e) { etape = e; etapeDepuis = Time.time; }
    private float DepuisLEtape => Time.time - etapeDepuis;
    private bool EstCalme => Time.time - adrenaline.DernierDanger > calme;

    // Très peureux et par terre : rester est un choix
    private void ResterParPeur()
    {
        if (!enDanger) return;
        bool peur = fiche.Courage < courageDeSeRelever && !EstCalme;
        if (corps.Allonge && peur && !etat.ResteAuSol) etat.ResteAuSol = auSolParPeur = true;
        if (auSolParPeur && !peur && Actuelle != Suite.SeFige) { etat.ResteAuSol = auSolParPeur = false; }
        if (EstCalme && Actuelle == Suite.Aucune) enDanger = false;
    }

    // ------------------------------------------------------------------
    // Au sol
    // ------------------------------------------------------------------

    private void AuSol()
    {
        switch (Actuelle)
        {
            case Suite.SeFige:
                if (!etat.Rampe) etat.PoseVoulue = Geste.SolAssis;
                etat.ResteAuSol = auSolParPeur = true;
                if (Time.time > prochainRegard) RegarderSaPlaie(1.8f, 2.6f);
                if (EstCalme && Duree > calme) { etat.ResteAuSol = auSolParPeur = false; Finir(); }
                break;
            case Suite.Panique:
                // Il rampe loin du danger, n'importe comment
                if (Duree > (fiche.Courage < courageDeSeRelever ? 14f : 3.5f)) { if (rampait) { etat.PeutRamper = rampait = false; } break; }
                if (!etat.PeutRamper) etat.PeutRamper = rampait = true;
                corps.Avancer(Zigzag(-VersLeDanger(), 14f), 0.4f);
                break;
            default:
                if (Time.time > prochainRegard && Actuelle != Suite.Rage) RegarderSaPlaie(0.8f, 2.4f);
                break;
        }
    }

    // ------------------------------------------------------------------
    // Debout
    // ------------------------------------------------------------------

    // Debout, le regard perdu. Puis il s'assoit et regarde sa plaie
    private void SeFiger()
    {
        corps.FaceVers = Vector3.zero;
        corps.Avancer(Vector3.zero, 0f);
        if (etape == 0)
        {
            corps.Regard.Attirer(1, transform.position + transform.forward * 5f + Vector3.up * 0.4f, 0.3f);
            if (DepuisLEtape > Mathf.Lerp(1.2f, 2.4f, fiche.Hasard(37)) && corps.Moteur.VitesseSol < 0.2f) Etape(corps.SAsseoir() ? 1 : 2);
        }
        else if (etape == 2)
        {
            // Pas la place de s'asseoir : il reste là
            if (Time.time > prochainRegard) RegarderSaPlaie(1.8f, 2.6f);
            if (EstCalme && Duree > calme) Finir();
        }
        else if (DepuisLEtape > 1f) Finir(); // il s'est relevé
    }

    // Il court, sans regarder
    private void Paniquer()
    {
        if (rampait) etat.PeutRamper = rampait = false;
        corps.Regard.Oublier();
        Vector3 v = VersLeDanger();
        if (v.magnitude > 30f || Duree > 11f) { Finir(); return; }
        Courir(Zigzag(-v, 22f), Mathf.Lerp(6.2f, 5.4f, fiche.Courage));
    }

    private void SeProteger()
    {
        if (etape == 0)
        {
            if (Abri.Chercher(transform, Danger, distanceAbri, out but, out bool bas)) { AbriChoisi = but; accroupi = bas; Etape(1); }
            else Etape(3);
        }
        if (etape == 1)
        {
            Vector3 v = Plat(but - transform.position);
            if (v.magnitude < 0.45f || DepuisLEtape > 7f) { Etape(2); return; }
            Courir(v, v.magnitude < 1.4f ? 1.6f : 4f);
        }
        else if (etape == 2)
        {
            // À l'abri : bas, sa plaie d'abord, un coup d'œil au danger
            corps.Avancer(Vector3.zero, 0f, VersLeDanger());
            corps.Moteur.AccroupiVoulu = accroupi;
            if (Time.time > prochainRegard)
            {
                bool plaie = coup++ % 3 != 2;
                if (plaie) RegarderSaPlaie(1.2f, 1.4f); else { corps.Regard.Attirer(1, Danger + Vector3.up * 1.4f, 0.7f); prochainRegard = Time.time + 0.9f; }
            }
            if (DepuisLEtape > Mathf.Lerp(6f, 9f, fiche.Hasard(39))) Finir();
        }
        else if (etape == 3)
        {
            // Aucun abri : il s'éloigne, tourné vers le danger
            Reculer(1.5f);
            if (DepuisLEtape > 3f) Finir();
        }
    }
    private int coup;

    // Il tire encore, mal, en reculant
    private void SAccrocher()
    {
        if (!combatContinue)
        {
            // Pas d'arme : il recule sans quitter le danger des yeux, puis s'en va
            Reculer(1.4f);
            if (Duree > 2.5f) Finir();
            return;
        }
        if (arme.GeneDuBloom < bloomQuandIlSAccroche && reaction.Actuelle == ReactionBalle.Etape.Rien) arme.GeneDuBloom = bloomQuandIlSAccroche;
        if (Time.time > finPrevue || combattant.Choix != Decision.Combat) Finir();
    }

    // En silence, il change de position : un abri tout près, sinon de côté
    private void ChangerDePlace()
    {
        if (etape == 0)
        {
            if (Abri.Chercher(transform, Danger, 7f, out but, out _)) AbriChoisi = but;
            else
            {
                Vector3 v = VersLeDanger().normalized, c = Vector3.Cross(Vector3.up, v) * (fiche.Hasard(40) < 0.5f ? 1f : -1f);
                if (!Evitement.Libre(transform, c, 3f)) c = -c;
                but = transform.position + (c * 0.92f - v * 0.35f).normalized * 5f;
            }
            Etape(1);
        }
        Vector3 vers = Plat(but - transform.position);
        if (vers.magnitude < 0.5f || DepuisLEtape > 4f) { Finir(); return; }
        Courir(vers, vers.magnitude < 1.4f ? 1.8f : 3.8f);
    }

    // Il avance encore, puis s'arrête net
    private void Enrager()
    {
        if (etape == 0)
        {
            if (!combatContinue) { Vector3 v = VersLeDanger(); if (v.magnitude > 1.6f) Courir(v, 2f); else corps.Avancer(Vector3.zero, 0f, v); }
            if (Time.time < finPrevue) return;
            combatContinue = false;
            if (combattant != null) { combattant.EnPause = true; combattant.Consigne = ConsigneDeCombat.Normale; }
            if (arme != null) arme.Viser(null);
            corps.Moteur.Arreter();
            RegarderSaPlaie(1.4f, 1.4f);
            Etape(1);
            SArreteNet?.Invoke();
            return;
        }
        corps.FaceVers = Vector3.zero;
        corps.Avancer(Vector3.zero, 0f);
        if (etape == 1 && DepuisLEtape > 0.7f) { etat.Geste(fiche.Hasard(40) < 0.5f ? Geste.GenouATerreG : Geste.GenouATerreD, 2f, Vector3.zero); Etape(2); }
        else if (etape == 2 && DepuisLEtape > 2.2f) Finir();
    }

    // ------------------------------------------------------------------
    // Se relever à sa façon
    // ------------------------------------------------------------------

    private CorpsPNJ ami;

    private void ChoisirLeReleve()
    {
        (Releve, releveA, ami) = (FaconDeSeRelever.Simple, Time.time, null);
        if (etat.Blessures.Plaies.Count == 0) return;
        float n = fiche.Hasard(36);
        ami = AmiToutPres();
        if (ami != null && fiche.Courage >= 0.5f) Releve = FaconDeSeRelever.RepousseLAide;
        else if (MurToutPres() && n < 0.7f) Releve = FaconDeSeRelever.MainAuMur;
        else Releve = n * 0.6f + fiche.Courage * 0.6f > 0.6f ? FaconDeSeRelever.DUnCoup : FaconDeSeRelever.EnDeuxFois;
        corps.EnDeuxFois = Releve == FaconDeSeRelever.EnDeuxFois;
        corps.AllureDuReleve = Releve switch { FaconDeSeRelever.DUnCoup => 1.3f, FaconDeSeRelever.MainAuMur => 0.9f, _ => 1f };
    }

    private void AccompagnerLeReleve()
    {
        if (!corps.Proche || reaction.Niveau != Detail.Complet || corps.Animation.DureeDuGeste <= 0f) return;
        float part = corps.Animation.TempsDuGeste / corps.Animation.DureeDuGeste;
        if (Releve == FaconDeSeRelever.MainAuMur)
        {
            if (part > 0.35f && appui.Main < 0 && Time.time - releveA > 0.3f) appui.ChercherEnSeRelevant();
            if (appui.Main >= 0) corps.Moteur.AvancerAuSol(Vector3.ClampMagnitude(appui.Manque * 5f, 0.6f) * Time.deltaTime); // il se rapproche du mur
            return;
        }
        if (Releve != FaconDeSeRelever.RepousseLAide || ami == null || !ami.Debout) return;
        // L'ami tend la main ; il la repousse
        var (mien, sien) = (corps.Squelette, ami.Squelette);
        int c = Proche(sien, transform.position), moi = Proche(mien, sien.Bras[c].bas.position);
        ami.Regard.Attirer(1, mien.Tete.position, 0.3f);
        if (part < 0.72f)
        {
            Vector3 epaule = mien.Bras[moi].haut.position, d = epaule - sien.Bras[c].haut.position;
            Vector3 p = sien.Bras[c].haut.position + Vector3.ClampMagnitude(d, sien.Bras[c].longueur * 0.92f);
            ami.Mains.Poser(c, p, -d.normalized, d, 1f, 0.35f, Doigts.Detendus);
            ami.Mains.Reserver(c);
        }
        if (part is > 0.5f and < 0.85f)
        {
            Vector3 avantBras = Vector3.Lerp(sien.Bras[c].milieu.position, sien.Bras[c].bas.position, 0.7f), n = (mien.Bras[moi].haut.position - avantBras).normalized;
            corps.Mains.Poser(moi, avantBras + n * 0.04f, n, Vector3.Cross(n, Vector3.up) * (moi == 0 ? 1f : -1f) + Vector3.up * 0.4f, 1f, 0.2f, Doigts.Ouverts);
            corps.Mains.Reserver(moi);
        }
        if (part > 0.72f && ami.TryGetComponent<Rattrapage>(out var pas)) { pas.Commencer(ami.transform.position - transform.position, 13f, -1, false); Repousse = true; ami = null; }
    }
    /// <summary>Il a repoussé un ami qui l'aidait à se relever (essais).</summary>
    public bool Repousse { get; private set; }

    private static int Proche(Squelette s, Vector3 p) => Vector3.Distance(s.Bras[0].haut.position, p) < Vector3.Distance(s.Bras[1].haut.position, p) ? 0 : 1;

    private static readonly Collider[] autour = new Collider[24];
    private CorpsPNJ AmiToutPres()
    {
        if (fiche.Bande == 0) return null;
        int n = Physics.OverlapSphereNonAlloc(transform.position + Vector3.up, 1.3f, autour, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var c = autour[i].GetComponentInParent<CorpsPNJ>();
            if (c != null && c != corps && c.Debout && FichePNJ.De(c.gameObject).Bande == fiche.Bande) return c;
        }
        return null;
    }

    private bool MurToutPres()
    {
        for (int i = 0; i < 8; i++)
            if (Physics.Raycast(transform.position + Vector3.up * 1.1f, Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward, out var t, 0.8f, ~0, QueryTriggerInteraction.Ignore)
                && Mathf.Abs(t.normal.y) < 0.3f && t.collider.GetComponentInParent<HumanoidRagdoll>() == null && t.rigidbody == null) return true;
        return false;
    }

    // ------------------------------------------------------------------
    // Outils
    // ------------------------------------------------------------------

    private static Vector3 Plat(Vector3 v) { v.y = 0f; return v; }
    private Vector3 VersLeDanger() { Vector3 v = Plat(Danger - transform.position); return v.sqrMagnitude > 0.01f ? v : transform.forward; }
    private Vector3 Zigzag(Vector3 d, float angle) => Quaternion.Euler(0f, (Mathf.PerlinNoise(Time.time * 0.7f, fiche.Hasard(37) * 50f) - 0.5f) * 2f * angle, 0f) * d;

    private void Courir(Vector3 direction, float vitesse)
    {
        corps.FaceVers = Vector3.zero;
        Vector3 d = Evitement.Chercher(transform, direction, ref cote);
        corps.Avancer(d, d == Vector3.zero ? 0f : vitesse);
    }

    private void Reculer(float vitesse)
    {
        Vector3 v = VersLeDanger(), d = Evitement.Chercher(transform, -v, ref cote);
        corps.FaceVers = v;
        corps.Avancer(d, d == Vector3.zero ? 0f : vitesse, v);
        corps.Regard.Attirer(1, Danger + Vector3.up * 1.4f, 0.3f);
    }

    private void RegarderSaPlaie(float duree, float pause)
    {
        prochainRegard = Time.time + duree + pause * (0.6f + 0.8f * UnityEngine.Random.value);
        var p = etat.Blessures.DernierePlaie;
        if (p != null) corps.Regard.Attirer(1, p.Point, duree);
    }

    /// <summary>Tout oublier (essais, réapparition).</summary>
    public void RemettreANeuf() { attendue = enDanger = auSolParPeur = Repousse = false; Finir(); }
}
