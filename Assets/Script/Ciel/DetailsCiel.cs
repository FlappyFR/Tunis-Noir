using UnityEngine;

/// <summary>
/// Les petites choses qui font croire au ciel (docs/CIEL.md, partie 7) : un avion de l'aéroport toutes les 3 à 8 minutes, la traînée blanche d'un autre très haut, une étoile filante, Vénus, et le personnage qui lève les yeux.
/// </summary>
[AddComponentMenu("")] // créé avec CielMeteo
public class DetailsCiel : MonoBehaviour
{
    private const int Traits = 24, Morceaux = 10;
    public static bool Avions = true, Trainees = true, Filantes = true, Yeux = true;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() { Avions = Trainees = Filantes = Yeux = true; Vus = 0; }
    /// <summary>Avions passés depuis le début, celui qu'on voit, et la dernière étoile filante (essais).</summary>
    public static int Vus { get; private set; } public bool EnVol => avion.la; public bool Filante => filante > 0f; public bool LeveLesYeux { get; private set; }
    public Vector3 PlaceDeLAvion => avion.place; public float Prochain { get; private set; }

    private struct Vol { public bool la; public Vector3 place, sens; public float vitesse, reste; }
    private Vol avion, haut; private float filante, prochaineFilante, prochainHaut, calme; private bool sorti; private Vector3 filA, filB, avantTete;
    private readonly Vector4[] a = new Vector4[Traits], b = new Vector4[Traits], c = new Vector4[Traits]; private int n;
    // La traînée : des morceaux qui vieillissent chacun de leur côté
    private readonly (Vector3 de, Vector3 a, float age)[] trainee = new (Vector3, Vector3, float)[Morceaux]; private int morceau = -1;
    private Material matiere; private MeshRenderer rendu; private Transform racine; private Regard regard;
    private static readonly int AId = Shader.PropertyToID("_TraitsA"), BId = Shader.PropertyToID("_TraitsB"), CId = Shader.PropertyToID("_TraitsC");

    private void Awake()
    {
        var p = new Vector3[Traits * 4]; var t = new int[Traits * 6];
        for (int i = 0; i < Traits; i++) { int v = i * 4, k = i * 6; (p[v], p[v + 1], p[v + 2], p[v + 3]) = (new Vector3(-1f, -1f, i), new Vector3(-1f, 1f, i), new Vector3(1f, 1f, i), new Vector3(1f, -1f, i)); (t[k], t[k + 1], t[k + 2], t[k + 3], t[k + 4], t[k + 5]) = (v, v + 1, v + 2, v, v + 2, v + 3); }
        matiere = new Material(Resources.Load<Shader>("Meteo/TraitsCiel")) { hideFlags = HideFlags.HideAndDontSave };
        rendu = Etoiles.Rendu("Avions et étoiles filantes", transform, new Mesh { name = "Traits du ciel", hideFlags = HideFlags.HideAndDontSave, vertices = p, triangles = t, bounds = new Bounds(Vector3.zero, Vector3.one * 40000f) }, matiere); rendu.enabled = false;
        Prochain = Random.Range(30f, 200f); prochaineFilante = Random.Range(120f, 700f); prochainHaut = Random.Range(20f, 120f);
        for (int i = 0; i < Morceaux; i++) trainee[i].age = 999f;
    }
    private void OnDestroy() { if (rendu != null) Destroy(rendu.GetComponent<MeshFilter>().sharedMesh); Destroy(matiere); }

    /// <summary>Tout de suite (panneau, essais).</summary>
    public void FairePasserUnAvion() { avion.la = false; Prochain = 0f; }
    public void EtoileFilante() => Filer();
    public void Trainer() { haut.la = false; prochainHaut = 0f; }

    internal void Montrer(bool oui) { if (gameObject.activeSelf != oui) gameObject.SetActive(oui); }

    private void Trait(Vector3 de, Vector3 vers, float demiLargeur, Color co, float cache, bool dessous) { if (n >= Traits) return; a[n] = new Vector4(de.x, de.y, de.z, demiLargeur); b[n] = new Vector4(vers.x, vers.y, vers.z, cache); c[n++] = new Vector4(co.r, co.g, co.b, dessous ? 1f : 0f); }
    private static Vector3 Cap(float degres) { float r = degres * Mathf.Deg2Rad; return new Vector3(Mathf.Sin(r), 0f, Mathf.Cos(r)); }

    internal void Suivre(Vector3 oeil, in EtatMeteo e, float hauteurSoleil, float voileHaut, Color ciel, Color soleil, double jour, float nord)
    {
        transform.position = oeil; float dt = Time.deltaTime; n = 0; bool nuit = hauteurSoleil < -2f;
        if (CouchesCiel.Etoiles) { var (v, f) = Etoiles.Venus(hauteurSoleil, jour, nord); if (f > 0f) Trait(v, v, 0.0011f, new Color(1f, 0.97f, 0.88f) * (f * 1.6f), 0f, false); }
        if (CouchesCiel.Details)
        {
            if (Avions) Voler(e, dt, nuit, ciel);
            if (Trainees) Trainer(dt, voileHaut, soleil, ciel);
            if (Filantes) Tomber(dt);
            if (Yeux) Lever(oeil, e, hauteurSoleil, dt);
        }
        rendu.enabled = n > 0; if (n == 0) return;
        for (int i = n; i < Traits; i++) a[i] = Vector4.zero;
        matiere.SetVectorArray(AId, a); matiere.SetVectorArray(BId, b); matiere.SetVectorArray(CId, c);
    }

    // Il décolle ou atterrit : bas, entre deux et cinq kilomètres d'ici, jamais pendant un orage ou dans le sable
    private void Voler(in EtatMeteo e, float dt, bool nuit, Color ciel)
    {
        bool interdit = e.orage || e.poussiere > 0.2f;
        if (!avion.la)
        {
            if ((Prochain -= dt) > 0f) return;
            Prochain = Random.Range(180f, 480f) * (nuit ? 2f : 1f); if (interdit) return;
            float cap = Random.value * 360f; Vector3 s = Cap(cap), c = Cap(cap + 90f); bool monte = Random.value < 0.5f;
            avion = new Vol { la = true, vitesse = 85f, reste = 170f, sens = (s + Vector3.up * (monte ? 0.06f : -0.045f)).normalized, place = -s * 7200f + c * (Random.Range(1800f, 4200f) * (Random.value < 0.5f ? -1f : 1f)) + Vector3.up * (monte ? 450f : 1300f) }; Vus++;
        }
        avion.place += avion.sens * (avion.vitesse * dt); if ((avion.reste -= dt) <= 0f || avion.place.y < 60f) { avion.la = false; return; }
        Vector3 p = avion.place, f = avion.sens, g = Vector3.Cross(Vector3.up, f).normalized; float l = p.magnitude, apparait = Mathf.Clamp01(Mathf.Min(avion.reste, 170f - avion.reste) / 8f), brume = Mathf.Exp(-l / Mathf.Max(500f, e.visibilite) * 1.2f) * apparait; bool dessous = p.y < CarteNuages.Dessous;
        Vector3 D(Vector3 q) => q.normalized;
        if (!nuit) { Color k = ciel * 0.42f; float o = 0.85f * brume; Trait(D(p + f * 19f), D(p - f * 19f), 2.1f / l, k * o, o, dessous); Trait(D(p + g * 17f - f * 4f), D(p - g * 17f - f * 4f), 1.2f / l, k * o, o, dessous); }
        float feu = (nuit ? 1f : 0.35f) * brume, eclat = Time.time % 1.1f; const float R = 0.0007f;
        Trait(D(p - g * 17f), D(p - g * 17f), R, new Color(1.6f, 0.08f, 0.05f) * feu, 0f, dessous); Trait(D(p + g * 17f), D(p + g * 17f), R, new Color(0.05f, 1.4f, 0.35f) * feu, 0f, dessous);
        if (!OptionsDuJoueur.Actuelles.lumieresFixes && (eclat < 0.06f || eclat is > 0.16f and < 0.22f)) Trait(D(p), D(p), R * 1.8f, new Color(5f, 5f, 5.4f) * feu, 0f, dessous);
        // Ses phares : on les voit de loin quand il vient vers nous
        float face = EtatMeteo.Passage(0.55f, 0.97f, Vector3.Dot(f, -p / l)); if (face > 0f) Trait(D(p + f * 15f), D(p + f * 15f), R * 3.2f, new Color(1f, 0.95f, 0.82f) * (7f * face * brume), 0f, dessous);
    }

    private void Trainer(float dt, float voileHaut, Color soleil, Color ciel)
    {
        const float Duree = 14f; // par morceau
        if (!haut.la && voileHaut > 0.2f && (prochainHaut -= dt) <= 0f) { float cap = Random.value * 360f; Vector3 s = Cap(cap); haut = new Vol { la = true, vitesse = 230f, reste = Duree * Morceaux, sens = s, place = -s * 16000f + Cap(cap + 90f) * Random.Range(-9000f, 9000f) + Vector3.up * 10000f }; morceau = -1; prochainHaut = Random.Range(200f, 500f); }
        if (haut.la)
        {
            haut.place += haut.sens * (haut.vitesse * dt); int m = Mathf.Min(Morceaux - 1, (int)((Duree * Morceaux - haut.reste) / Duree));
            if (m != morceau) { trainee[m] = (morceau >= 0 ? trainee[morceau].a : haut.place, haut.place, 0f); morceau = m; }
            trainee[m].a = haut.place - haut.sens * 90f; if ((haut.reste -= dt) <= 0f) haut.la = false;
        }
        for (int i = 0; i < Morceaux; i++)
        {
            ref var t = ref trainee[i]; if (t.age > 130f) continue; if (!(haut.la && i == morceau)) t.age += dt;
            Vector3 q = (t.de + t.a) * 0.5f; float l = q.magnitude, large = Mathf.Lerp(28f, 330f, t.age / 130f), o = 0.62f * (1f - EtatMeteo.Passage(30f, 130f, t.age)) * EtatMeteo.Passage(0.02f, 0.2f, q.y / l);
            if (o > 0.01f) Trait(t.de.normalized, t.a.normalized, large / l, (soleil * 0.55f + ciel * 0.5f) * o, o, false);
        }
    }

    private void Tomber(float dt)
    {
        if (Etoiles.Visibles > 300f && (prochaineFilante -= dt) <= 0f) { prochaineFilante = Random.Range(400f, 800f); Filer(); }
        if (filante <= 0f) return;
        filante -= dt; float t = 1f - filante / 0.7f, tete = Mathf.Clamp01(t * 1.25f), queue = Mathf.Clamp01(t * 1.25f - 0.35f), f = Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI);
        Trait(Vector3.Slerp(filA, filB, queue), Vector3.Slerp(filA, filB, tete), 0.0009f, new Color(1f, 1f, 0.94f) * (2.2f * f), 0f, false);
    }
    private void Filer() { filante = 0.7f; float az = Random.value * 360f; filA = Quaternion.Euler(-Random.Range(35f, 65f), az, 0f) * Vector3.forward; filB = Quaternion.AngleAxis(Random.Range(10f, 16f), Vector3.Cross(filA, Cap(az + Random.Range(-60f, 60f))).normalized * -1f) * filA; if (filB.y > filA.y) (filA, filB) = (filB, filA); }

    // Vingt secondes sans bouger, et un ciel qui vaut le coup : il lève les yeux
    private void Lever(Vector3 oeil, in EtatMeteo e, float h, float dt)
    {
        var j = JoueurDansLaRue.Lire(); LeveLesYeux = false; if (!j.existe || j.enVoiture || !j.Tranquille || j.racine == null) { calme = 0f; return; }
        calme = j.vitesse < 0.1f && (j.tete - avantTete).sqrMagnitude < 0.04f ? calme + dt : 0f; if (calme == 0f) avantTete = j.tete; if (calme < 20f) return;
        var jour = JourEtNuit.DeLaScene; Vector3 vers = Vector3.zero;
        if (Etoiles.VoieLactee > 0.5f) vers = Vector3.up * 0.75f + j.racine.forward * 0.6f; else if (e.neige > 0.3f) vers = Vector3.up * 0.6f + j.racine.forward * 0.8f;
        else if (e.orage || CielMeteo.Presages != null && CielMeteo.Presages.Enclume.w > 0.3f) vers = -e.VersOu + Vector3.up * 0.25f; else if (h is < 6f and > -5f && e.nuages < 70f && jour != null) vers = Vector3.ProjectOnPlane(jour.VersLeSoleil, Vector3.up).normalized + Vector3.up * 0.16f;
        if (vers == Vector3.zero || calme % 16f > 5f) return; // quelques secondes, puis il revient à la rue
        if (racine != j.racine) { racine = j.racine; regard = racine.GetComponentInChildren<Regard>(); }
        if (regard != null) LeveLesYeux = regard.Attirer(0, j.tete + vers.normalized * 60f, 0.5f);
    }
}
