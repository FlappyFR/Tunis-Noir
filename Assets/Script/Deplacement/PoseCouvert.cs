using UnityEngine;

/// <summary>
/// Le corps à couvert (docs/DEPLACEMENT.md, partie 8) : dos à 3 cm du mur, tête sous le bord d'un mur bas, buste qui se penche au coin,
/// arme contre la poitrine ou sortie seule, main libre à plat sur le mur. Tout part de la vraie pose et des vraies mesures du mur.
/// </summary>
[DefaultExecutionOrder(56)] // après les pieds et le regard, avant les mains
[RequireComponent(typeof(ACouvert), typeof(Squelette))]
[DisallowMultipleComponent]
public class PoseCouvert : MonoBehaviour
{
    [Header("Dos au mur")]
    [SerializeField] private float ecartDuDos = 0.03f;
    [Tooltip("Sommet du crâne, au-dessus de l'os de la tête.")] [SerializeField] private float hauteurCrane = 0.2f;
    [Tooltip("Marge sous le bord d'un mur bas.")] [SerializeField] private float margeTete = 0.05f;
    [SerializeField] private float bassinMinimum = 0.27f, flexionMaximum = 58f;
    [Header("Se pencher")]
    [SerializeField] private float decalageBassin = 0.06f;
    [Tooltip("Le bassin s'incline aussi : tout le haut du corps penche, pas seulement le dos.")] [SerializeField] private float inclinaisonBassin = 12f;
    [Tooltip("Le buste se penche jusqu'à ce que la tête, donc l'arme, dépasse le coin de cette distance. Angle au minimum et au maximum.")] [SerializeField] private float depasser = 0.16f;
    [SerializeField] private float angleMinimum = 10f, angleBuste = 38f;
    [Tooltip("Penché au-dessus d'un mur bas : hauteur des épaules au-dessus du bord.")] [SerializeField] private float epaulesAuDessus = 0.13f;
    [Header("Course penchée")]
    [SerializeField] private float angleCourse = 24f;
    [SerializeField] private float baisseCourse = 0.07f;

    /// <summary>Distance entre le corps et le mur, au plus près, en mètres.</summary>
    public float DistanceDuDos { get; private set; }
    /// <summary>Main posée sur le mur : 0 gauche, 1 droite, -1 aucune.</summary>
    public int MainAuMur { get; private set; } = -1;

    private ACouvert couvert;
    private Squelette corps;
    private MoteurDeplacement moteur;
    private MainsIK mains;
    private ArmeAFeu arme;
    private PostureTir posture;
    private InventaireArmes inventaire;
    private TenueArme tenue;
    private float poids, course, baisse, vBaisse, flexion, vFlexion, poidsMain;
    private readonly Vector3[] pied = new Vector3[2];
    private readonly Quaternion[] rotationPied = new Quaternion[2];
    private ACouvert.Sortie sortie;

    private void Awake()
    {
        couvert = GetComponent<ACouvert>();
        corps = GetComponent<Squelette>();
        moteur = GetComponent<MoteurDeplacement>();
        mains = GetComponent<MainsIK>();
    }

    private void Start()
    {
        arme = GetComponent<ArmeAFeu>();
        posture = GetComponent<PostureTir>();
        inventaire = GetComponent<InventaireArmes>();
        tenue = GetComponent<TenueArme>();
    }

    private static float Doux(float x) => Mathf.SmoothStep(0f, 1f, x);

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        bool actif = couvert.EnCours && corps.Valide && corps.Animator.enabled, court = couvert.Actuelle == ACouvert.Phase.Courir;
        if (!corps.Valide || !corps.Animator.enabled) { poids = course = 0f; Lacher(); return; }
        poids = Mathf.MoveTowards(poids, actif && !court ? 1f : 0f, dt / 0.25f);
        course = Mathf.MoveTowards(course, actif && court ? 1f : 0f, dt / 0.25f);
        if (couvert.Vers != ACouvert.Sortie.Aucune) sortie = couvert.Vers;
        if (poids <= 0f && course <= 0f) { baisse = flexion = vBaisse = vFlexion = 0f; Lacher(); return; }

        var m = couvert.Mur;
        Vector3 n = m.normale, cote = m.Cote;
        float crispe = Doux(Mathf.Clamp01(couvert.Crispation * 1.6f)), w = Doux(poids);
        float penche = Doux(couvert.Avancee) * (1f - 0.9f * crispe), aveugle = Doux(couvert.Aveugle);
        float sens = sortie == ACouvert.Sortie.Droite ? 1f : sortie == ACouvert.Sortie.Gauche ? -1f : 0f;
        bool dessus = sortie == ACouvert.Sortie.Dessus;

        for (int c = 0; c < 2; c++) (pied[c], rotationPied[c]) = (corps.Jambes[c].bas.position, corps.Jambes[c].bas.rotation);
        if (couvert.Actuelle == ACouvert.Phase.Colle) RentrerLesPieds(m, cote, penche);

        // --- Le buste ---
        Vector3 glisse = Vector3.zero;
        if (sens != 0f && penche > 0f)
        {
            glisse += cote * (sens * decalageBassin * penche);
            int coin = sens > 0f ? 1 : 0;
            float loin = float.IsInfinity(couvert.Coins[coin]) ? 0.32f : couvert.Coins[coin], fait = 0f;
            Vector3 axe = Vector3.Cross(Vector3.up, cote * sens);
            corps.Bassin.rotation = Quaternion.AngleAxis(inclinaisonBassin * penche, axe) * corps.Bassin.rotation;
            // À sa droite, l'arme tenue de la main droite est du côté du mur : il penche un peu plus, tête comprise
            float plus = sens > 0f ? 1f : 0f, teteDroite = 0.6f - 0.25f * plus;
            // Deux passes : le dos est une chaîne d'os, l'angle exact dépend de la pose
            for (int i = 0; i < 2; i++)
            {
                float manque = loin + depasser + 0.03f * plus - decalageBassin - Vector3.Dot(corps.Tete.position - m.point, cote * sens);
                float angle = Mathf.Clamp(fait + Mathf.Asin(Mathf.Clamp(manque / 0.5f, -1f, 1f)) * Mathf.Rad2Deg, angleMinimum, angleBuste + 4f * plus);
                Tourner(Quaternion.AngleAxis(angle * penche - fait, axe), teteDroite);
                fait = angle * penche;
                if (penche < 0.99f) break;
            }
        }
        if (course > 0f)
        {
            glisse.y -= baisseCourse * Doux(course);
            Tourner(Quaternion.AngleAxis(angleCourse * Doux(course), transform.right), 0.75f);
        }
        if (crispe > 0f) Tourner(Quaternion.AngleAxis(16f * crispe * w, transform.right), -0.6f); // il rentre la tête
        corps.Bassin.position += glisse;

        // --- La hauteur : rien ne dépasse d'un mur bas, ou juste les épaules quand il vise par-dessus ---
        Hauteur(m, w, dessus ? penche : 0f, dessus ? aveugle : 0f, crispe, dt);

        for (int c = 0; c < 2; c++)
        {
            Squelette.DeuxOs(corps.Jambes[c], pied[c], transform.forward);
            corps.Jambes[c].bas.rotation = rotationPied[c];
        }

        if (couvert.Actuelle == ACouvert.Phase.Colle) GarderLaDistance(m, dt);
        TenirLArme(m, w, penche, aveugle, sens);
        MainLibre(m, penche, aveugle, crispe, dt);
    }

    // Penche tout le buste. teteDroite : part que la tête et le cou rattrapent (négatif : ils se penchent encore plus)
    private void Tourner(Quaternion q, float teteDroite)
    {
        q.ToAngleAxis(out float angle, out Vector3 axe);
        if (angle > 180f) angle -= 360f;
        if (Mathf.Abs(angle) < 0.01f) return;
        foreach (var os in corps.Colonne) os.rotation = Quaternion.AngleAxis(angle / corps.Colonne.Length, axe) * os.rotation;
        corps.Cou.rotation = Quaternion.AngleAxis(-angle * teteDroite, axe) * corps.Cou.rotation;
    }

    private float SommetDuCrane => corps.Tete.position.y + hauteurCrane * Mathf.Max(0.55f, (corps.Tete.rotation * Quaternion.Inverse(corps.ReposTete) * Vector3.up).y);

    private void Hauteur(in MurDeCouvert m, float w, float penche, float aveugle, float crispe, float dt)
    {
        float sol = transform.position.y, voulueBaisse = 0f, voulueFlexion = 0f;
        if (!couvert.Haut && poids > 0f)
        {
            // Caché : le crâne sous le bord
            float limite = sol + m.hauteur - margeTete - 0.05f * crispe, trop = SommetDuCrane - limite;
            if (trop > 0f)
            {
                voulueBaisse = Mathf.Min(trop, Mathf.Max(0f, corps.Bassin.position.y - (sol + bassinMinimum)));
                trop -= voulueBaisse;
                if (trop > 0f)
                {
                    // Le reste en courbant le dos : le crâne tourne autour du bassin
                    Vector3 bras = corps.Tete.position + Vector3.up * (hauteurCrane * 0.8f) - corps.Bassin.position;
                    float avant = Vector3.Dot(bras, transform.forward), haut = bras.y, longueur = Mathf.Sqrt(avant * avant + haut * haut);
                    float angle = Mathf.Atan2(avant, haut) * Mathf.Rad2Deg;
                    voulueFlexion = Mathf.Clamp(Mathf.Acos(Mathf.Clamp((haut - trop) / Mathf.Max(0.1f, longueur), 0f, 1f)) * Mathf.Rad2Deg - angle, 0f, flexionMaximum) * 1.25f;
                }
            }
            float epaules = (corps.Bras[0].haut.position.y + corps.Bras[1].haut.position.y) * 0.5f;
            // Penché par-dessus : il se redresse juste assez. À l'aveugle : juste assez pour que le bras atteigne le bord.
            float monter = Mathf.Clamp(epaules - (sol + m.hauteur + epaulesAuDessus), -0.62f, 0.45f);
            float brasSeul = Mathf.Clamp(epaules - (sol + m.hauteur - 0.36f), -0.4f, voulueBaisse);
            voulueBaisse = Mathf.Lerp(Mathf.Lerp(voulueBaisse, Mathf.Min(voulueBaisse, brasSeul), aveugle), monter, penche) * w;
            voulueFlexion *= (1f - penche) * w;
        }
        baisse = Mathf.SmoothDamp(baisse, voulueBaisse, ref vBaisse, 0.035f, float.PositiveInfinity, dt);
        flexion = Mathf.SmoothDamp(flexion, voulueFlexion, ref vFlexion, 0.035f, float.PositiveInfinity, dt);
        if (Mathf.Abs(baisse) > 0.0005f) corps.Bassin.position += Vector3.down * baisse;
        if (flexion > 0.05f) Tourner(Quaternion.AngleAxis(flexion, transform.right), 0.35f);
    }

    // Arrêté près d'un coin, un pas croisé peut laisser un pied dépasser du bord : il le garde derrière le mur
    private void RentrerLesPieds(in MurDeCouvert m, Vector3 cote, float penche)
    {
        for (int coin = 0; coin < 2; coin++)
        {
            float bord = couvert.Coins[coin];
            if (float.IsInfinity(bord) || penche >= 1f) continue;
            Vector3 vers = cote * (coin == 1 ? 1f : -1f);
            for (int c = 0; c < 2; c++)
            {
                var j = corps.Jambes[c];
                float loin = Mathf.Max(Vector3.Dot(j.bas.position, vers), Vector3.Dot(j.bas.TransformPoint(j.talon), vers));
                if (j.pointe != null) loin = Mathf.Max(loin, Vector3.Dot(j.pointe.position + (j.pointe.position - j.bas.position) * 0.35f, vers));
                float trop = loin + 0.05f - (Vector3.Dot(m.point, vers) + bord);
                if (trop > 0f) pied[c] -= vers * (Mathf.Min(trop, 0.2f) * (1f - penche));
            }
        }
    }

    // Le corps s'approche ou s'écarte jusqu'à ce que son point le plus proche soit à 3 cm du mur
    private void GarderLaDistance(in MurDeCouvert m, float dt)
    {
        float min = float.PositiveInfinity;
        Vector3 origine = m.point, n = m.normale;
        void Mesurer(Transform t, float epaisseur) { if (t != null) min = Mathf.Min(min, Vector3.Dot(t.position - origine, n) - epaisseur); }
        Mesurer(corps.Bassin, 0.125f);
        foreach (var os in corps.Colonne) Mesurer(os, 0.115f);
        Mesurer(corps.Tete, 0.1f);
        for (int c = 0; c < 2; c++)
        {
            Mesurer(corps.Bras[c].haut, 0.07f);
            Mesurer(corps.Jambes[c].milieu, 0.075f);
            Mesurer(corps.Jambes[c].bas, 0.06f);
            Mesurer(corps.Jambes[c].pointe, 0.045f);
        }
        DistanceDuDos = min;
        if (Mathf.Abs(min - ecartDuDos) < 0.012f) return; // bien placé : il ne bouge plus
        // Il s'écarte vite s'il touche, et se rapproche doucement : pas de va-et-vient pendant qu'il s'accroupit
        couvert.DistanceAuMur = Mathf.Clamp(couvert.DistanceAuMur - (min - ecartDuDos) * Mathf.Min(1f, (min < ecartDuDos ? 7f : 2.5f) * dt), moteur.EstAccroupi ? 0.36f : 0.17f, 0.55f);
    }

    private void TenirLArme(in MurDeCouvert m, float w, float penche, float aveugle, float sens)
    {
        if (tenue == null || arme == null || !arme.AUneArme || course > 0.5f) return;
        Vector3 epaules = (corps.Bras[0].haut.position + corps.Bras[1].haut.position) * 0.5f;
        Quaternion face = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
        // Contre la poitrine, canon vers le bas et un peu vers l'avant
        var contre = epaules + face * new Vector3(0.09f, -0.24f, 0.2f);
        Quaternion bas = face * Quaternion.Euler(58f, -24f, 0f);
        float p = w * (1f - Mathf.Max(penche, aveugle)) * (1f - Mathf.Clamp01(posture.Niveau * 1.4f - 0.2f) * (couvert.DosAuMur ? 1f : 0f));
        if (aveugle <= 0f) { tenue.Imposer(contre, bas, p); return; }

        // Seule l'arme passe le bord
        Vector3 bord;
        if (sortie == ACouvert.Sortie.Dessus) bord = m.point + Vector3.up * (m.hauteur + 0.075f) + m.normale * 0.0f;
        else
        {
            int c = sens > 0f ? 1 : 0;
            float loin = float.IsInfinity(couvert.Coins[c]) ? 0.3f : couvert.Coins[c];
            bord = m.point + m.Cote * (sens * (loin + 0.075f)) + m.normale * 0.02f;
            bord.y = epaules.y - 0.08f;
        }
        Vector3 vers = arme.PointVise - bord;
        if (vers.sqrMagnitude < 0.5f || Vector3.Dot(vers.normalized, m.normale) > 0.3f) vers = -m.normale;
        var canon = Quaternion.LookRotation(vers.normalized, Vector3.up);
        float a = Mathf.Max(w * (1f - aveugle), aveugle);
        // Elle contourne le bord au lieu de le traverser : d'abord de côté ou vers le haut, puis vers l'avant
        Vector3 detour = Vector3.Lerp(contre, bord + m.normale * 0.16f, Doux(Mathf.Clamp01(aveugle * 1.8f)));
        tenue.Imposer(Vector3.Lerp(detour, bord, Doux(Mathf.Clamp01(aveugle * 2.2f - 1.2f))), Quaternion.Slerp(bas, canon, aveugle), a);
    }

    // La main libre à plat sur le mur
    private void MainLibre(in MurDeCouvert m, float penche, float aveugle, float crispe, float dt)
    {
        bool armee = inventaire != null && (inventaire.CaseVoulue != 0 || inventaire.CaseEnMain != 0);
        bool possible = couvert.EnCours && couvert.Actuelle != ACouvert.Phase.Courir && couvert.Actuelle != ACouvert.Phase.Coin && !(arme != null && arme.Occupee)
                        && penche < 0.05f && !couvert.DosAuMur && !(inventaire != null && inventaire.Etape != InventaireArmes.EtapeChangement.Aucune);
        int main = -1;
        // Tir à l'aveugle vers sa droite : la main gauche se replie contre la poitrine au lieu de pendre au-delà du coin
        if (aveugle > 0.2f && sortie == ACouvert.Sortie.Droite && corps.Colonne.Length > 0)
        {
            Lacher();
            mains.PoserSurLeCorps(0, corps.Colonne[corps.Colonne.Length - 1], new Vector3(0.03f, -0.04f, 0.17f), Vector3.forward, new Vector3(1f, 0.3f, 0f), 1f, 0.15f);
            return;
        }
        if (possible)
        {
            // La plus proche du mur ; avec une arme, seulement la gauche
            float g = Vector3.Dot(corps.Bras[0].haut.position - m.point, m.normale), d = Vector3.Dot(corps.Bras[1].haut.position - m.point, m.normale);
            main = armee ? 0 : Mathf.Abs(g - d) < 0.06f ? (MainAuMur >= 0 ? MainAuMur : couvert.CoteLibre > 0 ? 0 : 1) : g < d ? 0 : 1;
        }
        if (main >= 0 && Placer(m, main, out Vector3 point, out Vector3 doigts))
        {
            if (MainAuMur >= 0 && MainAuMur != main) mains.Relacher(MainAuMur);
            MainAuMur = main;
            mains.Poser(main, point, m.normale, doigts, 1f, couvert.Actuelle == ACouvert.Phase.Entrer ? 0.12f : 0.25f);
        }
        else Lacher();
    }

    private bool Placer(in MurDeCouvert m, int c, out Vector3 point, out Vector3 doigts)
    {
        Vector3 epaule = corps.Bras[c].haut.position, versMur = -m.normale;
        Vector3 aCote = transform.right * (c == 0 ? -1f : 1f), lateral = Vector3.ProjectOnPlane(aCote, m.normale);
        bool face = Vector3.Dot(transform.forward, versMur) > 0.3f;
        // En arrivant, il touche devant lui à hauteur d'épaule ; collé, la main est près de la hanche, ou plus haut si le mur est loin
        Vector3 decale = lateral.normalized * Mathf.Min(0.2f, lateral.magnitude * 0.25f) + Vector3.ProjectOnPlane(transform.forward, m.normale) * 0.12f;
        float loin = Vector3.Dot(epaule - m.point, m.normale), portee = corps.Bras[c].longueur * 0.92f;
        float descente = Mathf.Min(0.42f, Mathf.Sqrt(Mathf.Max(0.0025f, portee * portee - loin * loin - decale.sqrMagnitude)));
        Vector3 ou = face ? epaule + Vector3.down * 0.08f + lateral * 0.05f : epaule + Vector3.down * descente + decale;
        float sommet = m.point.y + m.hauteur - 0.12f;
        ou.y = Mathf.Clamp(ou.y, transform.position.y + 0.12f, sommet);
        doigts = face ? Vector3.up : (Vector3.down * 0.55f + lateral.normalized * 0.8f + Vector3.ProjectOnPlane(transform.forward, m.normale) * 0.4f).normalized;
        point = default;
        if (!moteur.Rayon(ou + m.normale * (Vector3.Dot(m.point - ou, m.normale) + 0.3f), versMur, 0.45f, out var t)) return false;
        point = t.point + t.normal * 0.004f;
        return Vector3.Distance(point, epaule) < corps.Bras[c].longueur * 0.97f + 0.1f;
    }

    private void Lacher()
    {
        if (MainAuMur < 0) return;
        mains.Relacher(MainAuMur);
        MainAuMur = -1;
    }
}
