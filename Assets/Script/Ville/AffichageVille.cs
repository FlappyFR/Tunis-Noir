using System;
using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Montre la ville autour du joueur (docs/BATIMENTS.md, partie 17). Les carrés de 100 m se chargent à l'avance, chaque bâtiment passe d'une version à l'autre
/// en fondu de points, et les pièces proches viennent d'une réserve : rien n'est créé ni détruit pendant une course.
/// </summary>
[ExecuteAlways, DisallowMultipleComponent]
public class AffichageVille : MonoBehaviour
{
    [SerializeField] private ReglagesVille reglages;
    public ReglagesVille Reglages { get => reglages; set { reglages = value; Vider(); } }
    public static AffichageVille Active { get; private set; }
    /// <summary>Entre 40 et 150 m, c'est le volume du bâtiment qui projette l'ombre, pas ses murs percés (docs/LUMIERE.md, partie 12). De tout près, les vrais murs : l'ombre des embrasures se voit.</summary>
    public static bool OmbreSimple { get; set; } = true;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Remettre() => OmbreSimple = true;

    private sealed class Rendu { public GameObject o; public Transform t; public MeshFilter f; public MeshRenderer r; public byte classe; public ShadowCastingMode ombre; public Material seule; public Material[] plusieurs; }
    private sealed class Bati
    {
        public BatimentDuCarre d; public Carre c; public Bounds monde; public float diagonale, distance = float.MaxValue; public Rendu murs, vitres, simple, simpleVitres, volume, ombre; public bool collision, enAttente;
        public readonly List<Rendu> objets = new List<Rendu>(), pieces = new List<Rendu>(); public int objetsVoulus, piecesVoulues; public bool dedans; public int NombreObjets, NombrePieces;
        public bool Prets => pieces.Count >= NombrePieces;
    }
    private sealed class Carre { public Vector2Int place; public CarreVille d; public GameObject racine; public Rendu sol; public readonly List<Bati> batis = new List<Bati>(); public Mesh[] maillages; public PieceArchi[] fiches; public bool demande; /// <summary>Genres de sol qui n'ont pas encore leur collision.</summary>
        public int solsRestants; }
    private sealed class Lointain { public Vector2Int place; public Rendu batiments, sol; }

    private readonly Dictionary<Vector2Int, Carre> carres = new Dictionary<Vector2Int, Carre>();
    private readonly List<Lointain> lointains = new List<Lointain>(); private readonly Stack<Rendu> libres = new Stack<Rendu>(); private readonly List<Bati> aPoser = new List<Bati>(), aHeurter = new List<Bati>(); private readonly List<Vector2Int> aRetirer = new List<Vector2Int>();
    /// <summary>Ce que coûte chaque travail, lisible dans le Profiler et par les essais.</summary>
    public static readonly ProfilerMarker MCarres = new ProfilerMarker("Ville.Carres"), MArriver = new ProfilerMarker("Ville.Arriver"), MNiveaux = new ProfilerMarker("Ville.Niveaux"), MPoser = new ProfilerMarker("Ville.Poser"), MHeurter = new ProfilerMarker("Ville.Heurter");
    private Transform reserve; private Vector3 avant, vitesse; private float prochainsCarres, prochainsNiveaux; private Material[] deux, deuxPres; private bool pretAuDepart, tousGris;

    /// <summary>Ce qui est affiché en ce moment : pour les mesures et les essais.</summary>
    public int CarresCharges => carres.Count; public int PiecesPosees { get; private set; } public int BatimentsCharges { get; private set; }
    /// <summary>Tout ce qui est proche est en place, collisions comprises.</summary>
    public bool Complet => pretAuDepart && aPoser.Count == 0 && aHeurter.Count == 0 && solsAVenir.Count == 0 && !EnChargement;
    /// <summary>Tous les bâtiments à moins de cette distance sont affichés, dans une version ou une autre.</summary>
    public bool PresDe(Vector3 p, float distance)
    {
        foreach (var c in reglages.carres) if (Distance(c, p) < distance && (!carres.TryGetValue(c, out var q) || q.d == null)) return false;
        foreach (var c in carres.Values) if (c.d != null) foreach (var b in c.batis) if (b.monde.SqrDistance(p) < distance * distance && b.murs == null && b.simple == null && b.volume == null) return false; return true;
    }
    private bool EnChargement { get { foreach (var c in carres.Values) if (c.demande) return true; return false; } }

    private void OnEnable() { Active = this; Vider(); }
    private void OnDisable() { Vider(); if (Active == this) Active = null; }

    /// <summary>Tout retirer. Les carrés reviendront tout seuls.</summary>
    public void Vider()
    {
        Relacher(true); foreach (var c in carres.Values) { ChargeurVille.Rendre(c.place); if (c.racine != null) Jeter(c.racine); } carres.Clear(); lointains.Clear(); libres.Clear(); aPoser.Clear(); aHeurter.Clear(); solsAVenir.Clear(); pretAuDepart = false; PiecesPosees = BatimentsCharges = 0;
        for (int i = transform.childCount - 1; i >= 0; i--) Jeter(transform.GetChild(i).gameObject); reserve = null; flaques = null; flaquesARefaire = true; prochainsCarres = prochainsNiveaux = 0f;
    }
    private static void Jeter(GameObject o) { if (Application.isPlaying) Destroy(o); else DestroyImmediate(o); }

    private void LateUpdate() { if (Application.isPlaying) { var c = OeilDuJoueur.Camera; if (c != null) Suivre(c.transform.position, Time.unscaledTime, Time.unscaledDeltaTime, false); NuitDeVille.Regler(HeureJeu.Heure); } }

    /// <summary>toutDeSuite : ne pas étaler le travail (départ, téléportation, images de contrôle).</summary>
    public void Suivre(Vector3 oeil, float temps, float dt, bool toutDeSuite)
    {
        if (reglages == null || reglages.bloc == null) return; if (reserve == null) Preparer();
        if (dt > 0f) { var v = (oeil - avant) / dt; vitesse = v.sqrMagnitude > 100f * 100f ? Vector3.zero : Vector3.Lerp(vitesse, v, 1f - Mathf.Exp(-dt * 3f)); } bool saut = (oeil - avant).sqrMagnitude > 60f * 60f; avant = oeil; if (saut) prochainsCarres = prochainsNiveaux = 0f;
        if (toutDeSuite || temps >= prochainsCarres) { prochainsCarres = temps + 0.25f; using (MCarres.Auto()) ChoisirLesCarres(oeil, toutDeSuite); if (PanneauxVille.Actif != null) PanneauxVille.Actif.Suivre(oeil, reglages.lieux); }
        if (toutDeSuite || temps >= prochainsNiveaux) { prochainsNiveaux = temps + 0.1f; using (MNiveaux.Auto()) ChoisirLesNiveaux(oeil); }
        using (MPoser.Auto()) Poser(toutDeSuite || !pretAuDepart ? int.MaxValue : reglages.piecesParImage); using (MHeurter.Auto()) Heurter(toutDeSuite || !pretAuDepart ? int.MaxValue : reglages.collisionsParImage); if (!pretAuDepart && carres.Count > 0 && !EnChargement) pretAuDepart = true;
    }

    private void Preparer()
    {
        existent.Clear(); foreach (var c in reglages.carres) existent.Add(c); if (Application.isPlaying) foreach (var r in FindObjectsByType<Rigidbody>(FindObjectsInactive.Exclude)) Retenir(r);
        reglages.Appliquer(); var o = new GameObject("Réserve de pièces") { hideFlags = HideFlags.DontSave }; o.transform.SetParent(transform, false); reserve = o.transform; deux = new[] { reglages.facade, reglages.vitre }; deuxPres = new[] { reglages.facadePres, reglages.vitrePres };
        tousGris = reglages.catalogue == null; if (reglages.loin != null) foreach (var l in reglages.loin.carres) { var q = new Lointain { place = l.carre }; Vector3 p = new Vector3(l.carre.x * CarreVille.Cote, 0f, l.carre.y * CarreVille.Cote); if (l.batiments != null) q.batiments = Prendre(l.batiments, tousGris ? reglages.blocLoin : reglages.facadeLoin, p, 0f, 1f, 0u, ShadowCastingMode.Off, transform); if (l.sol != null) q.sol = Prendre(l.sol, reglages.solLoin, p, 0f, 1f, 0u, ShadowCastingMode.Off, transform); lointains.Add(q); }
    }

    // ----- Les carrés -----
    private static float Distance(Vector2Int c, Vector3 p) { float x = Mathf.Max(0f, Mathf.Max(c.x * CarreVille.Cote - p.x, p.x - (c.x + 1) * CarreVille.Cote)), z = Mathf.Max(0f, Mathf.Max(c.y * CarreVille.Cote - p.z, p.z - (c.y + 1) * CarreVille.Cote)); return Mathf.Sqrt(x * x + z * z); }
    private void ChoisirLesCarres(Vector3 oeil, bool toutDeSuite)
    {
        Vector3 bientot = oeil + Vector3.ClampMagnitude(vitesse * reglages.avance, 250f);
        foreach (var c in reglages.carres) { if (carres.ContainsKey(c) || Mathf.Min(Distance(c, oeil), Distance(c, bientot)) > reglages.charger) continue; var n = new Carre { place = c, demande = true }; carres[c] = n; ChargeurVille.Demander(c, d => { if (this != null && carres.TryGetValue(c, out var q) && q == n) using (MArriver.Auto()) Arriver(n, d); }, toutDeSuite); }
        aRetirer.Clear(); foreach (var c in carres.Keys) if (Distance(c, oeil) > reglages.decharger) aRetirer.Add(c); foreach (var c in aRetirer) Partir(c);
        Relacher(false); MettreLesFlaques(oeil); foreach (var l in lointains) { bool vu = !carres.TryGetValue(l.place, out var c) || c.d == null; float plat = Distance(l.place, oeil) + CarreVille.Cote * 1.42f, loin = Mathf.Sqrt(plat * plat + oeil.y * oeil.y); // comme le shader : la hauteur compte aussi
            Montrer(l.batiments, vu || loin > reglages.volume, tousGris ? vu ? reglages.bloc : reglages.blocLoin : vu ? reglages.facade : reglages.facadeLoin); Montrer(l.sol, vu || loin > reglages.volume, vu ? reglages.sol : reglages.solLoin); }
    }
    private void Montrer(Rendu r, bool oui, Material m) { if (r == null) return; if (r.r.enabled != oui) r.r.enabled = oui; if (oui) Vetir(r, m); }

    private void Arriver(Carre c, CarreVille d)
    {
        c.demande = false; c.d = d; if (d == null) return; c.racine = new GameObject(d.name) { hideFlags = HideFlags.DontSave }; c.racine.transform.SetParent(transform, false); c.racine.transform.localPosition = d.Origine;
        c.maillages = new Mesh[d.modeles.Length]; c.fiches = new PieceArchi[d.modeles.Length]; for (int i = 0; i < d.modeles.Length; i++) { var p = reglages.catalogue.De(d.modeles[i]); c.fiches[i] = p; c.maillages[i] = p?.maillage; if (p == null) Debug.LogWarning($"Pièce absente du catalogue : {d.modeles[i]}", reglages.catalogue); }
        if (d.sol != null) c.sol = Prendre(d.sol, reglages.solPres, Vector3.zero, 0f, 1f, 0u, ShadowCastingMode.Off, c.racine.transform);
        c.solsRestants = d.sols.Length; for (int i = 0; i < d.sols.Length; i++) solsAVenir.Add((c, i));
        foreach (var b in d.batiments) { var n = new Bati { d = b, c = c, monde = new Bounds(b.boite.center + d.Origine, b.boite.size), diagonale = b.boite.size.magnitude }; for (int i = 0; i < b.pieces; i++) if (d.pieces[b.premierePiece + i].classe == 2) n.NombreObjets++; n.NombrePieces = b.pieces - n.NombreObjets; c.batis.Add(n); aHeurter.Add(n); BatimentsCharges++; }
        prochainsNiveaux = 0f; if (Mathf.Abs(c.place.x - flaquesIci.x) <= 1 && Mathf.Abs(c.place.y - flaquesIci.y) <= 1) flaquesARefaire = true;
    }

    // ----- Les flaques : une seule carte, 300 m autour du joueur, assemblée quand il change de carré -----
    private CarteFlaques flaques; private Vector2Int flaquesIci = new Vector2Int(int.MinValue / 2, 0); private bool flaquesARefaire;
    private void MettreLesFlaques(Vector3 oeil)
    {
        if (!Application.isPlaying) return; var ici = CarreVille.De(oeil); if (ici == flaquesIci && !flaquesARefaire) return; flaquesIci = ici; flaquesARefaire = false; const int n = CarreVille.Cases;
        if (flaques == null) { var o = new GameObject("Flaques") { hideFlags = HideFlags.DontSave }; o.transform.SetParent(transform, false); flaques = o.AddComponent<CarteFlaques>(); flaques.cases = new Vector2Int(n * 3, n * 3); flaques.creux = new float[n * n * 9]; flaques.niveaux = new float[n * n * 9]; }
        flaques.transform.position = new Vector3((ici.x - 1) * CarreVille.Cote, 0f, (ici.y - 1) * CarreVille.Cote);
        for (int x = 0; x < 3; x++) for (int z = 0; z < 3; z++)
            {
                bool la = carres.TryGetValue(new Vector2Int(ici.x + x - 1, ici.y + z - 1), out var c) && c.d != null && c.d.creux.Length == n * n && c.d.niveaux.Length == n * n; var t = la ? c.d.creux : null; var h = la ? c.d.niveaux : null;
                for (int j = 0; j < n; j++) { int k = (z * n + j) * n * 3 + x * n; if (!la) { Array.Clear(flaques.creux, k, n); Array.Clear(flaques.niveaux, k, n); } else for (int i = 0; i < n; i++) { flaques.creux[k + i] = t[j * n + i] * 0.25f; flaques.niveaux[k + i] = h[j * n + i] * 0.001f; } }
            }
        flaques.Redessiner();
    }
    // ----- Ce qui est posé là où le sol n'est pas chargé attend, immobile, au lieu de tomber dans le vide -----
    private readonly HashSet<Rigidbody> retenus = new HashSet<Rigidbody>(); private readonly List<Rigidbody> aRelacher = new List<Rigidbody>(); private readonly HashSet<Vector2Int> existent = new HashSet<Vector2Int>(); private static readonly Collider[] touches = new Collider[256];
    private void Retenir(Rigidbody r) { if (r == null || r.isKinematic || retenus.Contains(r) || !existent.Contains(CarreVille.De(r.position))) return; retenus.Add(r); r.isKinematic = true; }
    private void Retenir(Vector2Int place)
    {
        if (!Application.isPlaying) return; const float demi = CarreVille.Cote * 0.5f; int n = Physics.OverlapBoxNonAlloc(new Vector3(place.x * CarreVille.Cote + demi, 50f, place.y * CarreVille.Cote + demi), new Vector3(demi, 100f, demi), touches, Quaternion.identity, Physics.AllLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++) { var r = touches[i].attachedRigidbody; touches[i] = null; if (r != null && CarreVille.De(r.position) == place) Retenir(r); }
    }
    private void Relacher(bool tout)
    {
        if (retenus.Count == 0) return; aRelacher.Clear(); foreach (var r in retenus) { if (r == null) { aRelacher.Add(r); continue; } var ou = CarreVille.De(r.position); if (tout || !existent.Contains(ou) || carres.TryGetValue(ou, out var c) && c.d != null && c.solsRestants == 0) aRelacher.Add(r); }
        foreach (var r in aRelacher) { retenus.Remove(r); if (r != null) r.isKinematic = false; }
    }

    private void Partir(Vector2Int place)
    {
        var c = carres[place]; Retenir(place); carres.Remove(place); foreach (var b in c.batis) { Rendre(b.objets); Rendre(b.pieces); Rendre(ref b.murs); Rendre(ref b.vitres); Rendre(ref b.simple); Rendre(ref b.ombre); Rendre(ref b.simpleVitres); Rendre(ref b.volume); aPoser.Remove(b); aHeurter.Remove(b); BatimentsCharges--; }
        Rendre(ref c.sol); if (c.racine != null) Jeter(c.racine); ChargeurVille.Rendre(place);
    }

    // ----- Les niveaux de détail -----
    private void ChoisirLesNiveaux(Vector3 oeil)
    {
        float d0 = reglages.detail, d1 = d0 + reglages.fondu, s1 = reglages.simple + reglages.fondu * 2f, v1 = reglages.volume + 20f;
        foreach (var c in carres.Values) foreach (var b in c.batis)
            {
                float pres = Mathf.Sqrt(b.monde.SqrDistance(oeil)), loin = pres + b.diagonale; b.distance = pres;
                if (b.d.bloc) { Voir(ref b.volume, b, b.d.volume, pres < v1, loin < reglages.volume ? reglages.bloc : reglages.blocVolume, ShadowCastingMode.On); continue; }
                bool objets = pres < reglages.objets + 5f, pieces = pres < d1 + 12f; b.objetsVoulus = objets ? b.NombreObjets : 0; b.piecesVoulues = pieces ? b.NombrePieces : 0; if (pres > reglages.objets + 15f && b.objets.Count > 0) Rendre(b.objets); if (pres > d1 + 22f && b.pieces.Count > 0) Rendre(b.pieces);
                if ((b.objets.Count < b.objetsVoulus || b.pieces.Count < b.piecesVoulues) && !b.enAttente) { b.enAttente = true; aPoser.Add(b); }
                bool detail = pres < d1 && b.Prets, dedans = loin < d0; if (dedans != b.dedans) { b.dedans = dedans; foreach (var r in b.pieces) Habiller(r, b); }
                Voir(ref b.murs, b, b.d.murs, detail, dedans ? reglages.facade : reglages.facadePres, ShadowCastingMode.On); Voir(ref b.vitres, b, b.d.vitres, detail, dedans ? reglages.vitre : reglages.vitrePres, ShadowCastingMode.Off);
                // Tant que les pièces ne sont pas toutes posées, la version simple reste entière : jamais de trou à la place d'une fenêtre
                bool simple = pres < s1 && (!detail || loin > d0), plein = !detail && loin < reglages.simple; Voir(ref b.simple, b, b.d.simple, simple, plein ? reglages.facade : reglages.facadeSimple, OmbreSimple && !detail && b.d.volume != null ? ShadowCastingMode.Off : ShadowCastingMode.On); Voir(ref b.ombre, b, b.d.volume, OmbreSimple && simple && !detail, reglages.bloc, ShadowCastingMode.ShadowsOnly); Voir(ref b.simpleVitres, b, b.d.simpleVitres, simple, plein ? reglages.vitre : reglages.vitreSimple, ShadowCastingMode.Off);
                Voir(ref b.volume, b, b.d.volume, loin > reglages.simple && pres < v1, reglages.facadeVolume, ShadowCastingMode.On);
            }
    }
    private void Voir(ref Rendu r, Bati b, Mesh m, bool oui, Material mat, ShadowCastingMode ombre)
    {
        if (!oui || m == null) { if (r != null) Rendre(ref r); return; } if (r == null) { r = Prendre(m, mat, b.c.d.Origine, 0f, 1f, b.d.valeur, ombre, reserve); return; } Vetir(r, mat); if (r.ombre != ombre) r.r.shadowCastingMode = r.ombre = ombre;
    }

    // ----- Les pièces -----
    private static readonly Comparison<Bati> ParDistance = (a, b) => b.distance.CompareTo(a.distance);
    private void Poser(int budget)
    {
        if (aPoser.Count == 0) return; if (aPoser.Count > 1) aPoser.Sort(ParDistance);
        while (budget > 0 && aPoser.Count > 0)
        {
            var b = aPoser[aPoser.Count - 1]; if (b.pieces.Count < b.piecesVoulues) { Une(b, b.pieces, b.NombreObjets + b.pieces.Count); budget--; continue; } if (b.objets.Count < b.objetsVoulus) { Une(b, b.objets, b.objets.Count); budget--; continue; }
            b.enAttente = false; aPoser.RemoveAt(aPoser.Count - 1); prochainsNiveaux = 0f;
        }
    }
    private void Une(Bati b, List<Rendu> l, int i)
    {
        var p = b.c.d.pieces[b.d.premierePiece + i]; var m = b.c.maillages[p.modele]; var r = Prendre(m, reglages.facade, b.c.d.Origine + p.p, p.angle, p.longueur, p.valeur, p.classe == 0 ? ShadowCastingMode.Off : ShadowCastingMode.On, reserve); r.classe = p.classe; l.Add(r); Habiller(r, b); PiecesPosees++;
    }
    /// <summary>De tout près, la matière sans fondu : la carte graphique évite les pixels cachés.</summary>
    private void Habiller(Rendu r, Bati b)
    {
        bool deuxMatieres = r.f.sharedMesh != null && r.f.sharedMesh.subMeshCount > 1; if (deuxMatieres) { Vetir(r, b.dedans ? deux : deuxPres); return; }
        var m = r.classe == 0 ? reglages.facadePetits : r.classe == 2 ? reglages.facadeObjets : b.dedans ? reglages.facade : reglages.facadePres; Vetir(r, m);
    }
    // Lire sharedMaterials fabrique un tableau à chaque fois : on se souvient de ce qui est posé
    private void Vetir(Rendu r, Material[] m) { if (r.plusieurs == m) return; r.r.sharedMaterials = r.plusieurs = m; r.seule = null; }
    private void Vetir(Rendu r, Material m) { if (r.seule == m && r.plusieurs == null) return; if (r.plusieurs != null) { if (!seuls.TryGetValue(m, out var t)) seuls[m] = t = new[] { m }; r.r.sharedMaterials = t; r.plusieurs = null; } else r.r.sharedMaterial = m; r.seule = m; }
    private readonly Dictionary<Material, Material[]> seuls = new Dictionary<Material, Material[]>();

    private Rendu Prendre(Mesh m, Material mat, Vector3 p, float angle, float longueur, uint valeur, ShadowCastingMode ombre, Transform parent)
    {
        Rendu r = null; while (libres.Count > 0 && (r = libres.Pop()).o == null) r = null;
        if (r == null) { var o = new GameObject("Pièce") { hideFlags = HideFlags.DontSave }; r = new Rendu { o = o, t = o.transform, f = o.AddComponent<MeshFilter>(), r = o.AddComponent<MeshRenderer>() }; r.r.lightProbeUsage = LightProbeUsage.Off; r.r.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes; r.r.motionVectorGenerationMode = MotionVectorGenerationMode.Camera; r.t.SetParent(parent, false); }
        else if (r.t.parent != parent) r.t.SetParent(parent, false);
        r.t.SetLocalPositionAndRotation(p, Quaternion.Euler(0f, angle, 0f)); r.t.localScale = new Vector3(longueur, 1f, 1f); r.f.sharedMesh = m; Vetir(r, mat);
        r.r.shadowCastingMode = r.ombre = ombre; r.r.SetShaderUserValue(valeur); r.r.enabled = true; return r;
    }
    private void Rendre(ref Rendu r) { if (r == null) return; if (r.o != null) { r.r.enabled = false; r.f.sharedMesh = null; if (r.t.parent != reserve) r.t.SetParent(reserve, false); libres.Push(r); } r = null; }
    private void Rendre(List<Rendu> l) { PiecesPosees -= l.Count; foreach (var r in l) { var q = r; Rendre(ref q); } l.Clear(); }

    // ----- Les collisions : la plus proche d'abord -----
    private readonly List<(Carre c, int i)> solsAVenir = new List<(Carre, int)>();
    private void Heurter(int budget)
    {
        // Le sol d'abord, un genre à la fois : le carré est encore à plus de 400 m, on a le temps
        for (int n = budget; n > 0 && solsAVenir.Count > 0; n -= 2)
        {
            int k = 0; float pres = float.MaxValue; for (int i = 0; i < solsAVenir.Count; i++) { float e = Distance(solsAVenir[i].c.place, avant); if (e < pres) { pres = e; k = i; } } var (c, g) = solsAVenir[k]; solsAVenir[k] = solsAVenir[solsAVenir.Count - 1]; solsAVenir.RemoveAt(solsAVenir.Count - 1); if (c.racine == null) continue; var s = c.d.sols[g];
            var o = new GameObject("Sol " + s.genre) { hideFlags = HideFlags.DontSave }; o.transform.SetParent(c.racine.transform, false); o.AddComponent<MeshCollider>().sharedMesh = s.collision; o.AddComponent<SolDeVille>().genre = s.genre; c.solsRestants--; if (budget < int.MaxValue) return;
        }
        while (budget-- > 0 && aHeurter.Count > 0)
        {
            int k = 0; for (int i = 1; i < aHeurter.Count; i++) if (aHeurter[i].distance < aHeurter[k].distance) k = i; var b = aHeurter[k]; aHeurter[k] = aHeurter[aHeurter.Count - 1]; aHeurter.RemoveAt(aHeurter.Count - 1); if (b.d.collision == null || b.c.racine == null) continue;
            var o = new GameObject($"{b.d.genre}, {b.d.adresse}") { hideFlags = HideFlags.DontSave }; o.transform.SetParent(b.c.racine.transform, false); o.AddComponent<MeshCollider>().sharedMesh = b.d.collision; o.AddComponent<Batiment>().Definir(b.d); b.collision = true;
        }
    }
}
