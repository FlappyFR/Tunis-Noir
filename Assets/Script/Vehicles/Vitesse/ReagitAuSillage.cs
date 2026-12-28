using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Un objet léger, une étoffe ou un pigeon, que le passage d'un véhicule fait bouger. Posé dans la scène une fois pour toutes : il s'envole, retombe un peu plus loin,
/// et ressert. Jamais plus de 12 en mouvement. Sans corps physique : la voiture passe à travers.
/// </summary>
[DisallowMultipleComponent]
public class ReagitAuSillage : MonoBehaviour
{
    public enum Genre { Feuille, Papier, Sac, Etoffe, Pigeon }

    [SerializeField] private Genre genre = Genre.Papier;
    [Header("Étoffe : linge, auvent, bâche")]
    [Tooltip("Largeur et hauteur, en mètres.")] [SerializeField] private Vector2 etoffe = new Vector2(0.8f, 1.1f);
    [Tooltip("Attachée en haut seulement (linge), ou en haut et en bas (auvent, bâche).")] [SerializeField] private bool tendue = false;
    [Header("Pigeon")]
    [SerializeField] private AudioClip[] envol = new AudioClip[0];

    private static readonly List<ReagitAuSillage> tous = new List<ReagitAuSillage>();
    public static IReadOnlyList<ReagitAuSillage> Tous => tous;
    /// <summary>Objets légers et étoffes en mouvement. Les pigeons n'y comptent pas : ils ont des ailes.</summary>
    public static int EnMouvement { get; private set; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() { tous.Clear(); EnMouvement = 0; dernierEnvol = -9f; }

    public Genre Quoi => genre;
    public bool Bouge { get; private set; }
    /// <summary>De combien l'étoffe est gonflée, en mètres.</summary>
    public float Gonflement => ecart;

    // Vitesse de chute dans l'air calme (m/s), et à quelle vitesse l'air l'emporte
    private static (float chute, float prise) Air(Genre g) => g switch { Genre.Feuille => (0.95f, 7f), Genre.Papier => (1.15f, 5f), _ => (1.35f, 3.5f) };
    private static readonly RaycastHit[] touches = new RaycastHit[12];

    private void OnEnable() => tous.Add(this);
    private void OnDisable() { tous.Remove(this); Finir(); }

    private bool Partir()
    {
        if (Bouge) return true;
        if (genre != Genre.Pigeon) { if (EnMouvement >= ReglagesVitesse.ParDefaut.objetsEnMouvement) return false; EnMouvement++; }
        (Bouge, depuis) = (true, 0f);
        return true;
    }
    private void Finir() { if (!Bouge) return; Bouge = false; if (genre != Genre.Pigeon) EnMouvement--; }

    /// <summary>Appelé par chaque véhicule qui roule près de la caméra.</summary>
    public static void Prevenir(SillageVehicule s, ReglagesVitesse r)
    {
        Vector3 ici = s.transform.position;
        for (int i = 0; i < tous.Count; i++)
        {
            var o = tous[i];
            Vector3 p = o.Milieu, e = p - ici;
            if (o.genre == Genre.Pigeon) { o.Craindre(s, r, e); continue; }
            if (s.Force < r.forceDuSillage || e.sqrMagnitude > 144f || !OeilDuJoueur.Pres(p, r.porteeDuSillage)) continue;
            float f = s.Souffle(p, out Vector3 air);
            if (f > 0.05f && o.Partir()) { o.air = Vector3.Lerp(o.air, air, o.souffle > 0f ? 0.5f : 1f); o.souffle = Mathf.Max(o.souffle, f); }
        }
    }

    /// <summary>Le vent du jour (voir VentMeteo), une fois par image. Le linge et les auvents d'abord, puis ce qui traîne : jamais plus de la moitié des places pour les papiers.</summary>
    public static void Souffler(Vector3 vent)
    {
        float force = vent.magnitude, portee = ReglagesVitesse.ParDefaut.porteeDuSillage;
        for (int tour = 0; tour < 2; tour++)
            for (int i = 0; i < tous.Count; i++)
            {
                var o = tous[i];
                if (o.genre == Genre.Pigeon || (o.genre == Genre.Etoffe) != (tour == 0)) continue;
                Vector3 p = o.Milieu;
                if (!OeilDuJoueur.Pres(p, portee)) { o.Rentrer(p); continue; }
                if (Time.time >= o.prochainRegard) { o.prochainRegard = Time.time + 1.2f + o.graine * 0.01f; o.expose = VentMeteo.Coupe(p + Vector3.up * 0.4f) ? 0.4f : 1f; }
                // Chacun prend la rafale à son heure
                float f = force * o.expose * (0.55f + 0.9f * Mathf.PerlinNoise(Time.time * 0.8f, o.graine));
                if (tour == 0) { if (f > 4f && o.Partir()) { o.air = vent * o.expose; o.souffle = Mathf.Max(o.souffle, f / 20f); } continue; }
                bool part = !o.Bouge;
                if (f < (part ? 13f : 8f) || part && (Time.time < o.prochainVol || EnMouvement >= ReglagesVitesse.ParDefaut.objetsEnMouvement / 2) || !o.Partir()) continue;
                if (part) { o.prochainVol = Time.time + 9f + o.graine * 0.15f; o.vitesse = Vector3.up * 1.5f; }
                o.air = vent * (0.32f * o.expose) + Vector3.up * (o.depuis < 1.2f ? 2.6f : 0.9f * Mathf.Sin(o.depuis * 2.3f + o.graine)); o.souffle = Mathf.Max(o.souffle, 0.3f);
            }
    }
    // Emporté trop loin : il revient à sa place, hors de vue
    private void Rentrer(Vector3 p) { if (genre != Genre.Etoffe && !Bouge && (p - maison).sqrMagnitude > 400f && !OeilDuJoueur.Pres(maison, ReglagesVitesse.ParDefaut.porteeDuSillage)) transform.position = maison; }
    private Vector3 maison;
    private float expose = 1f, prochainRegard, prochainVol;

    private Vector3 Milieu => genre == Genre.Etoffe ? transform.TransformPoint(0f, -etoffe.y * 0.5f, 0f) : transform.position;

    private Vector3 air, vitesse, tourne;
    private float souffle, depuis, graine;

    private void Awake()
    {
        graine = Random.value * 100f;
        maison = transform.position;
        if (genre == Genre.Etoffe) Tisser();
        if (genre == Genre.Pigeon) Percher();
    }

    private void LateUpdate()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        if (dt <= 0f) return;
        if (genre == Genre.Pigeon) { Voler(dt); return; }
        if (!Bouge) return;
        depuis += dt;
        if (genre == Genre.Etoffe) Flotter(dt); else Tournoyer(dt);
        souffle = 0f;
    }

    // ------------------------------------------------------------------
    // Papiers, sacs, feuilles
    // ------------------------------------------------------------------

    private void Tournoyer(float dt)
    {
        var (chute, prise) = Air(genre);
        bool pousse = souffle > 0f;
        // L'air retombe derrière la voiture en une demi-seconde
        if (!pousse) air *= Mathf.Exp(-3.2f * dt);
        float agite = Mathf.Clamp01(air.magnitude / 4f), t = Time.time;
        Vector3 flotte = new Vector3(Mathf.PerlinNoise(t * 1.7f, graine) - 0.5f, 0f, Mathf.PerlinNoise(graine, t * 1.7f) - 0.5f) * 1.6f;
        // Loin des yeux ou en l'air depuis trop longtemps : il retombe tout de suite
        bool vite = depuis > 7f || !OeilDuJoueur.Pres(transform.position, ReglagesVitesse.ParDefaut.porteeDuSillage);
        Vector3 but = vite ? Vector3.down * 6f : air + flotte + Vector3.down * chute;
        vitesse = Vector3.Lerp(vitesse, but, 1f - Mathf.Exp(-prise * dt));
        if (pousse) tourne = Vector3.Lerp(tourne, new Vector3(Mathf.Sin(graine * 7f), Mathf.Cos(graine * 5f), Mathf.Sin(graine * 3f)) * (260f + 500f * agite), 1f - Mathf.Exp(-6f * dt));
        else tourne *= Mathf.Exp(-0.9f * dt);

        Vector3 p = transform.position, pas = vitesse * dt;
        // Contre un mur, il glisse le long
        float loin = new Vector2(pas.x, pas.z).magnitude;
        if (loin > 0.0001f && Toucher(p + Vector3.up * 0.05f, new Vector3(pas.x, 0f, pas.z) / loin, loin + 0.12f, out var mur) && mur.normal.y < 0.5f)
        {
            vitesse = Vector3.ProjectOnPlane(vitesse, mur.normal) * 0.6f;
            pas = vitesse * dt;
        }
        p += pas;
        if (Toucher(p + Vector3.up * 0.6f, Vector3.down, 0.6f + Mathf.Max(0.02f, -pas.y), out var sol))
        {
            p.y = Mathf.Max(p.y, sol.point.y + 0.004f);
            if (!pousse && vitesse.y <= 0f && air.sqrMagnitude < 2.2f)
            {
                // Il glisse encore un peu à plat, puis s'arrête
                vitesse = Vector3.MoveTowards(new Vector3(vitesse.x, 0f, vitesse.z), Vector3.zero, 3.5f * dt);
                tourne = Vector3.zero;
                Quaternion plat = Quaternion.LookRotation(Vector3.ProjectOnPlane(Quaternion.Euler(0f, graine * 36f, 0f) * Vector3.forward, sol.normal), sol.normal);
                transform.SetPositionAndRotation(new Vector3(p.x, sol.point.y + 0.004f, p.z), Quaternion.RotateTowards(transform.rotation, plat, 420f * dt));
                if (vitesse.sqrMagnitude < 0.0025f && Quaternion.Angle(transform.rotation, plat) < 1f) { transform.rotation = plat; vitesse = air = Vector3.zero; graine = Random.value * 100f; Finir(); }
                return;
            }
        }
        else if (depuis > 12f) { Finir(); return; } // plus de sol dessous
        transform.SetPositionAndRotation(p, Quaternion.Euler(tourne * dt) * transform.rotation);
    }

    // Seulement le décor : ni voitures, ni passants
    private static bool Toucher(Vector3 de, Vector3 vers, float longueur, out RaycastHit h)
    {
        h = default;
        float d = float.MaxValue;
        int n = Physics.RaycastNonAlloc(de, vers, touches, longueur, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++) if (touches[i].rigidbody == null && !(touches[i].collider is CharacterController) && touches[i].distance < d) { h = touches[i]; d = h.distance; }
        return d < float.MaxValue;
    }

    // ------------------------------------------------------------------
    // Linge, auvents, bâches
    // ------------------------------------------------------------------

    private const int Nx = 9, Ny = 11;
    private Mesh maille;
    private Vector3[] repos, points;
    private float ecart, vitesseEcart;
    private Vector3 sens = Vector3.forward;

    private void Tisser()
    {
        maille = new Mesh { name = "Étoffe" };
        repos = new Vector3[(Nx + 1) * (Ny + 1)]; points = new Vector3[repos.Length];
        var uv = new Vector2[repos.Length]; var faces = new int[Nx * Ny * 6];
        for (int j = 0, k = 0; j <= Ny; j++)
            for (int i = 0; i <= Nx; i++, k++)
            {
                float u = i / (float)Nx, v = j / (float)Ny;
                // Des plis au repos : une étoffe n'est jamais une planche
                repos[k] = new Vector3((u - 0.5f) * etoffe.x, -v * etoffe.y, (tendue ? 0.05f * Mathf.Sin(v * Mathf.PI) : 0.02f * Mathf.Sin(u * 17f + graine) * (0.3f + 0.7f * v)));
                uv[k] = new Vector2(u * etoffe.x, v * etoffe.y);
            }
        for (int j = 0, f = 0; j < Ny; j++)
            for (int i = 0; i < Nx; i++, f += 6)
            {
                int a = j * (Nx + 1) + i;
                (faces[f], faces[f + 1], faces[f + 2], faces[f + 3], faces[f + 4], faces[f + 5]) = (a, a + 1, a + Nx + 1, a + 1, a + Nx + 2, a + Nx + 1);
            }
        maille.vertices = repos; maille.uv = uv; maille.triangles = faces;
        maille.RecalculateNormals(); maille.RecalculateTangents();
        maille.bounds = new Bounds(new Vector3(0f, -etoffe.y * 0.5f, 0f), new Vector3(etoffe.x + 1f, etoffe.y + 1f, etoffe.y * 1.6f + 0.5f));
        maille.MarkDynamic();
        GetComponent<MeshFilter>().sharedMesh = maille;
    }
    private void OnDestroy() { if (maille != null) Destroy(maille); }

    private void Flotter(float dt)
    {
        // Un ressort peu amorti : il se gonfle, puis se balance
        float raideur = tendue ? 11f : 4.6f, amorti = tendue ? 0.18f : 0.23f, limite = tendue ? 0.16f * etoffe.y : 0.6f * etoffe.y;
        if (souffle > 0f)
        {
            Vector3 l = transform.InverseTransformDirection(air);
            float s = Mathf.Abs(l.z) > 0.3f ? Mathf.Sign(l.z) : 1f;
            if (Mathf.Abs(ecart) < 0.02f) sens = new Vector3(Mathf.Clamp(l.x * 0.12f, -0.5f, 0.5f), 0f, s);
            vitesseEcart += Mathf.Min(1.6f, souffle) * (tendue ? 9f : 13f) * etoffe.y * dt * (1f + 0.5f * Mathf.Sin(Time.time * 31f + graine));
        }
        vitesseEcart += (-raideur * raideur * ecart - 2f * amorti * raideur * vitesseEcart) * dt;
        ecart = Mathf.Clamp(ecart + vitesseEcart * dt, -limite, limite);
        if (Mathf.Abs(ecart) >= limite) vitesseEcart *= 0.5f;
        bool fini = souffle <= 0f && Mathf.Abs(ecart) < 0.004f && Mathf.Abs(vitesseEcart) < 0.02f;
        if (fini) ecart = vitesseEcart = 0f;
        float t = Time.time;
        for (int j = 0, k = 0; j <= Ny; j++)
        {
            float v = j / (float)Ny, w = tendue ? Mathf.Sin(v * Mathf.PI) : Mathf.Pow(v, 1.4f), x = ecart * w;
            // Elle ne s'allonge pas : ce qui part en avant remonte d'autant
            float haut = tendue ? 0f : v * etoffe.y - Mathf.Sqrt(Mathf.Max(0f, v * etoffe.y * v * etoffe.y - x * x));
            for (int i = 0; i <= Nx; i++, k++)
            {
                float vague = 0.18f * x * Mathf.Sin(i * 0.9f + v * 5f - t * 9f + graine);
                points[k] = repos[k] + sens * (x + vague) + Vector3.up * haut;
            }
        }
        maille.vertices = fini ? repos : points;
        maille.RecalculateNormals();
        if (fini) Finir();
    }

    // ------------------------------------------------------------------
    // Pigeons
    // ------------------------------------------------------------------

    private Vector3 perchoir;
    private Animation anim;
    private float attente = -1f, tempsDeVol, dernierDanger = -99f;
    private bool enVol;
    private Vector3 fuite;
    private static float dernierEnvol = -9f;
    private AudioSource ailes;
    public bool EnVol => enVol;

    private void Percher()
    {
        perchoir = transform.position;
        anim = GetComponentInChildren<Animation>();
        if (anim == null) return;
        anim["Pose"].wrapMode = anim["Vol"].wrapMode = WrapMode.Loop;
        anim.Play("Pose");
        anim["Pose"].time = Random.value * anim["Pose"].length;
        anim["Pose"].speed = Random.Range(0.8f, 1.2f);
        anim.cullingType = AnimationCullingType.BasedOnRenderers;
    }

    private void Craindre(SillageVehicule s, ReglagesVitesse r, Vector3 e)
    {
        float d = e.magnitude;
        if (d < 25f) dernierDanger = Time.time;
        if (enVol || attente >= 0f || d > r.distanceDesPigeons || !OeilDuJoueur.Pres(transform.position, r.porteeDuSillage + 15f)) return;
        // Une voiture qui s'éloigne, ou qui roule au pas loin d'eux, ne les inquiète pas
        Vector3 v = s.Vitesse;
        if (Vector3.Dot(v, e) < 0f && d > 5f || s.Kmh < 15f && d > 5f) return;
        attente = Mathf.Min(0.25f, d / Mathf.Max(6f, v.magnitude) * 0.35f) * Random.value;
        // À l'écart de sa route, là où la place est libre
        Vector3 route = Vector3.ProjectOnPlane(v, Vector3.up).normalized, cote = Vector3.Cross(Vector3.up, route);
        if (Vector3.Dot(cote, e) < 0f) cote = -cote;
        fuite = route;
        foreach (var essai in new[] { cote + route * 0.7f, cote, route, -cote + route, cote - route })
        {
            Vector3 q = (essai.normalized + Vector3.up * 0.75f).normalized;
            if (Toucher(transform.position + Vector3.up * 0.2f, q, 9f, out _)) continue;
            fuite = essai.normalized; break;
        }
    }

    private void Voler(float dt)
    {
        var r = ReglagesVitesse.ParDefaut;
        if (attente >= 0f && !enVol) { attente -= dt; if (attente < 0f) Decoller(); return; }
        if (!enVol) return;
        tempsDeVol += dt;
        Vector3 p = transform.position;
        // Plus personne pour les voir : ils sont déjà revenus
        if (tempsDeVol > 4f && !OeilDuJoueur.Pres(p, r.porteeDuSillage + 20f) && !OeilDuJoueur.Pres(perchoir, r.porteeDuSillage)) { SePoser(); return; }
        Vector3 but;
        float haut = 8.5f + graine % 3f;
        if (tempsDeVol < 1.8f) but = fuite * Mathf.Lerp(3.5f, 9f, tempsDeVol) + Vector3.up * 4.8f;
        else
        {
            // Ils tournent au-dessus de l'endroit, tant que la rue n'est pas calme
            Vector3 centre = perchoir - p; centre.y = 0f;
            bool revenir = tempsDeVol > 6f + graine % 4f && Time.time - dernierDanger > 2.5f;
            if (revenir)
            {
                float loin = centre.magnitude, reste = perchoir.y - p.y;
                but = centre.normalized * Mathf.Min(8f, 0.8f + loin * 1.3f) + Vector3.up * Mathf.Clamp(reste * (loin < 6f ? 1.2f : 0.25f), -3.5f, 2f);
                if (loin < 0.6f && Mathf.Abs(reste) < 0.25f) { SePoser(); return; }
            }
            else
            {
                float rayon = 6f + graine % 3f;
                Vector3 autour = Vector3.Cross(Vector3.up, centre.normalized) * (graine % 2f > 1f ? 1f : -1f);
                but = autour * 8f + centre.normalized * ((centre.magnitude - rayon) * 1.2f) + Vector3.up * Mathf.Clamp(perchoir.y + haut - p.y, -2f, 3f);
            }
        }
        vitesse = Vector3.Lerp(vitesse, but, 1f - Mathf.Exp(-3.2f * dt));
        p += vitesse * dt;
        Vector3 cap = Vector3.ProjectOnPlane(vitesse, Vector3.up);
        Quaternion vers = transform.rotation;
        if (cap.sqrMagnitude > 0.05f)
        {
            // Il se penche dans le virage et se cabre en montant
            float virage = Vector3.Dot(Vector3.Cross(cap.normalized, Vector3.ProjectOnPlane(but, Vector3.up).normalized), Vector3.up);
            vers = Quaternion.LookRotation(cap) * Quaternion.Euler(-Mathf.Clamp(vitesse.y * 7f, -20f, 35f), 0f, -virage * 45f);
        }
        transform.SetPositionAndRotation(p, Quaternion.Slerp(transform.rotation, vers, 1f - Mathf.Exp(-9f * dt)));
        if (anim != null) anim["Vol"].speed = vitesse.y > 1f ? 7f : 5f; // sept battements par seconde au départ
    }

    private void Decoller()
    {
        (enVol, tempsDeVol, attente, vitesse) = (true, 0f, -1f, fuite * 1.5f + Vector3.up * 2.5f);
        Partir();
        if (anim != null) { anim["Vol"].speed = 7f; anim.CrossFade("Vol", 0.08f); }
        if (envol.Length == 0 || Time.time - dernierEnvol < 0.12f) return;
        dernierEnvol = Time.time;
        if (ailes == null)
        {
            ailes = gameObject.AddComponent<AudioSource>();
            (ailes.playOnAwake, ailes.spatialBlend, ailes.minDistance, ailes.maxDistance, ailes.rolloffMode, ailes.dopplerLevel) = (false, 1f, 2f, 35f, AudioRolloffMode.Linear, 0f);
            Mixage.Ranger(ailes, RangSon.Autres);
        }
        ailes.pitch = Random.Range(0.92f, 1.1f);
        ailes.PlayOneShot(envol[Random.Range(0, envol.Length)], 0.55f);
    }

    private void SePoser()
    {
        (enVol, vitesse) = (false, Vector3.zero);
        transform.SetPositionAndRotation(perchoir, Quaternion.Euler(0f, transform.eulerAngles.y, 0f));
        if (anim != null) anim.CrossFade("Pose", 0.2f);
        Finir();
    }
}
