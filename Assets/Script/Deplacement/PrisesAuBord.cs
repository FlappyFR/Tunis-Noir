using UnityEngine;

/// <summary>
/// Les mains sur un vrai bord, les pieds contre le vrai mur : utilisé par Grimper, Descendre, RattrapageBord et Suspension.
/// La main s'accroche du bout des doigts quand le corps pend, et se pose à plat quand les épaules passent au-dessus.
/// Les jambes n'entrent jamais dans le mur. Ne déplace jamais le personnage.
/// </summary>
[DefaultExecutionOrder(58)] // après l'animation, les pieds et le regard, avant les mains
[RequireComponent(typeof(MainsIK), typeof(DetecteurObstacle))]
[DisallowMultipleComponent]
public class PrisesAuBord : MonoBehaviour
{
    [Tooltip("Écart entre les deux mains et le milieu du corps, en mètres.")] public float demiEcart = 0.25f;
    [Tooltip("Les jambes restent à cette distance du mur, en mètres.")] [SerializeField] private float marge = 0.07f;

    // Doigts repliés sur l'arête : la première phalange tourne, les autres restent posées à plat sur le dessus
    private static readonly float[] Crochet = { 14f, 10f, 8f, 62f, 24f, 12f, 66f, 22f, 12f, 66f, 24f, 12f, 62f, 28f, 14f, 10f };

    [Tooltip("Bras trop courts : tout le corps se rapproche du bord, au plus de cette distance, en mètres.")] [SerializeField] private float rapprochement = 0.35f;

    /// <summary>De combien le corps s'est rapproché du bord pour que les bras y arrivent.</summary>
    public Vector3 Decalage { get; private set; }
    /// <summary>Les pieds sont posés contre un mur.</summary>
    public bool PiedsAuMur { get; private set; }

    private MainsIK mains;
    private Squelette corps;
    private MoteurDeplacement moteur;
    private Bord bord;
    private bool contreLeMur, chercheLeMur;
    private float poidsPieds;
    private readonly Vector3[] places = new Vector3[2];
    private readonly float[] poids = new float[2], duree = new float[2];
    private readonly bool[] tient = new bool[2];
    private readonly Vector3[] pied = new Vector3[2], vPied = new Vector3[2];
    private readonly float[] allonge = new float[2];
    private readonly bool[] lachee = new bool[2];
    private readonly Vector3[] piedAvant = new Vector3[2];
    private readonly Quaternion[] rotationAvant = new Quaternion[2];
    private Vector3 vDecalage;
    private bool piedsConnus;

    private void Awake()
    {
        mains = GetComponent<MainsIK>();
        corps = GetComponent<Squelette>();
        moteur = GetComponent<MoteurDeplacement>();
    }

    /// <summary>Le mur que les jambes ne doivent pas traverser. chercher : les pieds se posent dessus. À redemander à chaque image.</summary>
    public void Mur(in Bord b, bool chercher)
    {
        bord = b;
        contreLeMur = true;
        chercheLeMur = chercher;
    }

    /// <summary>La main tient ce point de l'arête. À redemander à chaque image. baisse : de combien le corps peut se baisser pour garder une main posée plus bas que lui.</summary>
    public void Tenir(int cote, Vector3 surLeBord, float force = 1f, float temps = 0.1f, float baisse = 0.08f)
    {
        places[cote] = surLeBord;
        poids[cote] = force;
        duree[cote] = temps;
        allonge[cote] = baisse;
        tient[cote] = true;
    }

    /// <summary>Le pied pousse sur ce point du mur et n'en bouge plus. À redemander à chaque image.</summary>
    public void PousserDuPied(int cote, Vector3 surLeMur, float force) => (appui[cote], forceAppui[cote]) = (surLeMur, force);
    private readonly Vector3[] appui = new Vector3[2];
    private readonly float[] forceAppui = new float[2];
    /// <summary>Distance entre la plante du pied et son appui sur le mur, à l'image affichée, en mètres (mesure des tests).</summary>
    public float EcartDuPied(int cote) => Vector3.Distance(corps.Jambes[cote].pointe.position, appui[cote]);

    /// <summary>Distance entre la base des doigts et le vrai bord, à l'image affichée, en mètres (mesure des tests).</summary>
    public float Ecart(int cote)
    {
        // 4 cm : l'épaisseur de la main
        Vector3 e = mains.Mains[cote].Bout - places[cote];
        return new Vector2(Mathf.Max(0f, Mathf.Abs(Vector3.Dot(e, bord.normale)) - 0.04f), Mathf.Max(0f, Mathf.Abs(e.y) - 0.04f)).magnitude;
    }

    private void LateUpdate()
    {
        if (!corps.Valide || !corps.Animator.enabled) { tient[0] = tient[1] = contreLeMur = piedsConnus = false; poidsPieds = 0f; Decalage = vDecalage = Vector3.zero; return; }
        for (int c = 0; c < 2; c++) if (tient[c]) Placer(c);
        Rapprocher();
        tient[0] = tient[1] = false;
        Jambes();
        contreLeMur = false;
    }

    private void Placer(int c)
    {
        // Suspendu : paume contre le mur, doigts vers le haut. Au-dessus : paume à plat sur le bord, doigts vers l'intérieur.
        Vector3 n = bord.normale, epaule = corps.Bras[c].haut.position + Decalage;
        float dessus = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.12f, 0.2f, epaule.y - places[c].y));
        Quaternion bascule = Quaternion.AngleAxis(90f * dessus, Vector3.Cross(Vector3.up, -n));
        Vector3 doigts = bascule * Vector3.up, normale = bascule * n;
        float paume = corps.Doigts[c].LongueurPaume;
        // La base des doigts est sur l'arête, à l'épaisseur de la main près
        Vector3 point = places[c] - doigts * Mathf.Lerp(paume - 0.08f, -0.03f, dessus);
        mains.Poser(c, point, normale, doigts, poids[c], duree[c], dessus < 0.5f ? Crochet : Doigts.Ouverts);
    }

    // Personne n'a les bras de l'acteur : le corps entier s'approche du bord, juste assez pour que les mains le tiennent vraiment
    private void Rapprocher()
    {
        Vector3 d = Vector3.zero;
        bool tenu = false;
        for (int c = 0; c < 2; c++)
        {
            if (!tient[c]) { lachee[c] = false; continue; }
            // Trop loin, ou déjà au-dessus et plus bas que le bras : la main lâche au lieu de tirer le corps
            Vector3 vers = mains.PoignetVoulu(c) - corps.Bras[c].haut.position;
            float loin = vers.magnitude - corps.Bras[c].longueur * 0.985f;
            float limite = vers.y < 0f ? allonge[c] : rapprochement;
            if (loin > limite) lachee[c] = true;
            else if (loin < limite * 0.7f) lachee[c] = false; // il s'en est rapproché : la main s'y pose
            if (lachee[c]) mains.Relacher(c); else tenu = true;
        }
        for (int tour = 0; tour < 4; tour++)
            for (int c = 0; c < 2; c++)
            {
                if (!tient[c] || lachee[c]) continue;
                Vector3 vers = mains.PoignetVoulu(c) - corps.Bras[c].haut.position - d;
                float manque = vers.magnitude - corps.Bras[c].longueur * 0.985f;
                if (manque > 0f) d += vers.normalized * (manque * Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, mains.Mains[c].Poids + Time.deltaTime / Mathf.Max(0.01f, duree[c]))));
            }
        d = Vector3.ClampMagnitude(d, rapprochement);
        if (tenu && d.sqrMagnitude >= Decalage.sqrMagnitude) (vDecalage, Decalage) = (Vector3.zero, d);
        else
        {
            // Il revient dans l'animation en douceur, sans jamais laisser une main loin du bord
            Decalage = Vector3.SmoothDamp(Decalage, d, ref vDecalage, 0.1f, float.PositiveInfinity, Time.deltaTime);
        }
        if (Decalage.sqrMagnitude < 1e-8f) return;
        // Il se baisse : les pieds restent où ils sont, les genoux plient
        bool seBaisse = Decalage.y < -0.001f && !chercheLeMur;
        for (int c = 0; c < 2; c++) (piedAvant[c], rotationAvant[c]) = (corps.Jambes[c].bas.position, corps.Jambes[c].bas.rotation);
        corps.Bassin.position += Decalage;
        if (!seBaisse) return;
        for (int c = 0; c < 2; c++)
        {
            Squelette.DeuxOs(corps.Jambes[c], piedAvant[c], transform.forward);
            corps.Jambes[c].bas.rotation = rotationAvant[c];
        }
    }

    private void Jambes()
    {
        poidsPieds = Mathf.MoveTowards(poidsPieds, contreLeMur && chercheLeMur ? 1f : 0f, Time.deltaTime / 0.2f);
        PiedsAuMur = false;
        if (!contreLeMur) { piedsConnus = false; forceAppui[0] = forceAppui[1] = 0f; return; }
        for (int c = 0; c < 2; c++)
        {
            var j = corps.Jambes[c];
            Vector3 cheville = j.bas.position, genou = j.milieu.position, voulu = cheville;
            float longueurPied = Vector3.Distance(cheville, j.pointe.position);
            if (poidsPieds > 0f)
            {
                // Le pied cherche le mur : la pointe se pose dessus
                Vector3 depuis = cheville + bord.normale * 0.5f;
                if (cheville.y < bord.point.y - 0.05f && moteur.Rayon(depuis, -bord.normale, 1.05f, out var mur) && Mathf.Abs(mur.normal.y) < 0.6f)
                {
                    voulu = Vector3.Lerp(cheville, new Vector3(mur.point.x, cheville.y, mur.point.z) + bord.normale * (longueurPied * 0.55f + 0.02f), poidsPieds);
                    PiedsAuMur = true;
                }
            }
            // Rien ne passe à travers le mur : le pied, puis le genou
            voulu = Dehors(voulu, Mathf.Max(marge, Vector3.Dot(cheville - j.pointe.position, bord.normale) + 0.03f));
            if (!piedsConnus) { pied[c] = voulu - transform.position; vPied[c] = Vector3.zero; }
            pied[c] = Vector3.SmoothDamp(pied[c], voulu - transform.position, ref vPied[c], 0.03f, float.PositiveInfinity, Time.deltaTime);
            voulu = pied[c] + transform.position;
            float pousse = forceAppui[c];
            forceAppui[c] = 0f;
            // Il pousse sur le mur : la plante est dessus, le talon en retrait et plus bas
            Vector3 semelle = (Vector3.up * 0.8f - bord.normale * 0.6f).normalized;
            if (pousse > 0f)
            {
                voulu = Vector3.Lerp(voulu, appui[c] + bord.normale * 0.03f - semelle * longueurPied, pousse);
                pied[c] = voulu - transform.position;
                PiedsAuMur = true;
            }
            if ((voulu - cheville).sqrMagnitude > 1e-6f)
            {
                Quaternion r = j.bas.rotation;
                Squelette.DeuxOs(j, voulu, transform.forward);
                j.bas.rotation = r;
            }
            if (pousse > 0f) j.bas.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(j.pointe.position - j.bas.position, semelle), pousse) * j.bas.rotation;
            Vector3 dehors = Dehors(j.milieu.position, marge) - j.milieu.position;
            if (dehors.sqrMagnitude > 1e-6f) TournerLeGenou(j, dehors);
        }
        piedsConnus = true;
    }

    private Vector3 Dehors(Vector3 p, float distance)
    {
        if (p.y > bord.point.y - 0.02f) return p;
        float d = Vector3.Dot(p - bord.point, bord.normale);
        return d >= distance ? p : p + bord.normale * (distance - d);
    }

    // Le genou s'écarte du mur en tournant autour de la ligne hanche-cheville
    private void TournerLeGenou(Squelette.Membre j, Vector3 dehors)
    {
        Vector3 a = j.haut.position, axe = (j.bas.position - a).normalized, rayon = Vector3.ProjectOnPlane(j.milieu.position - a, axe);
        if (rayon.sqrMagnitude < 1e-4f) return;
        float angle = 0f, sens = Vector3.Dot(Vector3.Cross(axe, rayon), transform.right) * (j == corps.Jambes[0] ? -1f : 1f) > 0f ? 1f : -1f; // vers l'extérieur du corps
        for (; angle < 100f; angle += 5f)
        {
            Vector3 g = j.milieu.position - rayon + Quaternion.AngleAxis(angle * sens, axe) * rayon;
            if (Vector3.Dot(g - bord.point, bord.normale) >= marge) break;
        }
        Quaternion r = Quaternion.AngleAxis(angle * sens, axe), bas = j.bas.rotation, milieu = r * j.milieu.rotation;
        j.haut.rotation = r * j.haut.rotation;
        j.milieu.rotation = milieu;
        j.bas.rotation = bas;
    }
}
