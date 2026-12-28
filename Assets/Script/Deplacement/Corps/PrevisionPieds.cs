using UnityEngine;

/// <summary>
/// Un vrai pied vise la marche avant de l'atteindre : dès qu'il se lève, on calcule où il va se poser, on évite les arêtes
/// et on le fait passer au-dessus de ce qui dépasse. Appelé par PiedsIK.
/// </summary>
[DisallowMultipleComponent]
public class PrevisionPieds : MonoBehaviour
{
    [Tooltip("Distance minimale entre le milieu du pied et l'arête d'une marche, en mètres.")]
    [SerializeField] private float distanceArete = 0.08f;
    [Tooltip("Le point d'arrivée est déplacé de cette distance au maximum.")]
    [SerializeField] private float deplacementMaximum = 0.12f;
    [Tooltip("Marge au-dessus des obstacles.")]
    [SerializeField] private float marge = 0.03f;
    [Tooltip("Montre le point prévu (jaune), le point réel (vert) et le chemin du pied (bleu) dans la vue Scene.")]
    [SerializeField] private bool affichage = true;

    /// <summary>Le vol d'un pied, du moment où il se lève à celui où il se pose.</summary>
    public class Vol
    {
        public bool valable;
        public Vector3 depart, arrivee;     // sous le milieu du pied
        public float duree;                 // au moment du décollage
        public float solDepart, solArrivee, bosse;
        public Vector3 normale = Vector3.up;
        public Vector3 deplacement;         // pour éviter une arête
        public Vector3 vitesse;             // quand le calcul a été fait
        public Vector3 reel;                // milieu du pied une fois à plat
    }

    public readonly Vol[] Vols = { new Vol(), new Vol() };

    private MoteurDeplacement moteur;
    private AnimationCorps animationCorps;
    private Foulee foulee;
    private float profondeur;

    private void Awake()
    {
        moteur = GetComponent<MoteurDeplacement>();
        animationCorps = GetComponent<AnimationCorps>();
        foulee = GetComponent<Foulee>();
    }

    private void Update()
    {
        // Dans un escalier, un pas correspond à une marche, ou à deux quand on va vite
        float pas = 0f;
        if (moteur.SurEscalier && moteur.VitesseSol > 0.3f)
        {
            float mesure = ProfondeurDesMarches();
            if (mesure > 0f) profondeur = mesure; // au bord d'une marche la mesure échoue parfois : on garde la précédente
            pas = profondeur * (moteur.Allure == Allure.Trot || moteur.Allure == Allure.Sprint ? 2f : 1f);
        }
        else profondeur = 0f;
        animationCorps.LongueurDePasImposee = pas;
    }

    private float ProfondeurDesMarches()
    {
        Vector3 sens = moteur.Vitesse.normalized, pieds = transform.position;
        float avant = float.NaN, premiere = -1f, derniere = -1f;
        int n = 0;
        for (float d = -0.6f; d <= 1.6f; d += 0.03f)
        {
            if (!moteur.Rayon(pieds + sens * d + Vector3.up * 1.1f, Vector3.down, 2.2f, out var h)) { avant = float.NaN; continue; }
            if (Mathf.Abs(h.point.y - avant) > 0.06f) { if (premiere < -0.9f || n == 0) premiere = d; derniere = d; n++; }
            avant = h.point.y;
        }
        return n >= 2 ? Mathf.Clamp((derniere - premiere) / (n - 1), 0.2f, 0.5f) : 0f;
    }

    /// <summary>Le pied vient de se lever.</summary>
    public void Decoller(int cote, Vector3 pied, float sol, float duree)
    {
        var v = Vols[cote];
        v.valable = false;
        v.depart = pied;
        v.solDepart = v.solArrivee = sol;
        v.duree = Mathf.Max(duree, 0.05f);
        v.deplacement = Vector3.zero;
        v.bosse = 0f;
        v.vitesse = Vector3.one * 999f;
    }


    /// <summary>Recalcule l'arrivée si la vitesse a changé de plus de 15 %, jusqu'à 0,08 s avant la pose. arriveeNaturelle : milieu du pied, sans correction.</summary>
    public void Prevoir(int cote, Vector3 arriveeNaturelle, float reste)
    {
        var v = Vols[cote];
        if (!isActiveAndEnabled) { v.valable = false; return; }
        Vector3 vitesse = moteur.Vitesse, sens = vitesse.sqrMagnitude > 0.01f ? vitesse.normalized : transform.forward;

        bool change = (vitesse - v.vitesse).magnitude > 0.15f * Mathf.Max(0.5f, vitesse.magnitude) || (v.valable && Horizontal(v.arrivee - v.deplacement - arriveeNaturelle) > 0.03f);
        if (v.valable && (!change || reste < 0.08f)) return;
        v.vitesse = vitesse;

        // Le plus petit déplacement qui éloigne assez le pied des arêtes. Sol plat : le premier essai est déjà le meilleur possible
        float mieux = float.NegativeInfinity, choix = 0f;
        (centre, axe) = (arriveeNaturelle, sens); tour++;
        for (int i = 0; i <= 24; i++)
        {
            int cm = (i + 1) / 2 * (i % 2 == 0 ? 1 : -1);
            float s = cm * 0.01f;
            if (Mathf.Abs(s) > deplacementMaximum + 0.001f || mieux >= distanceArete + 0.03f) break;
            float d = Arete(cm);
            float note = Mathf.Min(d, distanceArete + 0.03f) - Mathf.Abs(s) * 0.02f; // 3 cm de marge pour les imprévus
            if (note > mieux + 0.002f) { mieux = note; choix = s; }
        }
        v.deplacement = sens * choix;
        Vector3 arrivee = arriveeNaturelle + v.deplacement;
        // Pas de sol à cet endroit : un pas plus court
        for (float court = 0.1f; !Sol(arrivee, out _) && court <= 0.4f; court += 0.1f)
        {
            v.deplacement = -sens * court;
            arrivee = arriveeNaturelle + v.deplacement;
        }
        if (!Sol(arrivee, out var h)) { v.valable = false; return; }
        v.arrivee = h.point;
        v.solArrivee = h.point.y;
        v.normale = h.normal;
        // Le plus haut obstacle entre le départ et l'arrivée
        v.bosse = 0f;
        for (int i = 1; i < 8; i++)
        {
            float q = i / 8f;
            if (!Sol(Vector3.Lerp(v.depart, arrivee, q), out h)) continue;
            v.bosse = Mathf.Max(v.bosse, h.point.y + marge - Mathf.Lerp(v.solDepart, v.solArrivee, Mathf.SmoothStep(0f, 1f, q)) - 0.05f * Mathf.Sin(q * Mathf.PI));
        }
        v.bosse = Mathf.Min(v.bosse, 0.4f);
        v.valable = true;
    }

    /// <summary>Hauteur de référence du pied pendant son vol. p : de 0 (décollage) à 1 (pose).</summary>
    public float Base(int cote, float p)
    {
        var v = Vols[cote];
        float h = Mathf.Lerp(v.solDepart, v.solArrivee, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(p * 1.15f)));
        return h + v.bosse * Mathf.Sin(Mathf.Clamp01(p) * Mathf.PI);
    }

    // Les points sondés autour de l'arrivée, tous les centimètres le long du pas : chacun une seule fois par prévision, même s'il sert à plusieurs essais
    private static readonly float[] hauteurs = new float[49];
    private static readonly int[] sonde = new int[49];
    private static int tour;
    private Vector3 centre, axe;
    private float Hauteur(int cm)
    {
        int k = cm + 24;
        if (sonde[k] != tour) { sonde[k] = tour; hauteurs[k] = Sol(centre + axe * (cm * 0.01f), out var h) ? h.point.y : float.NaN; }
        return hauteurs[k];
    }

    // Distance entre ce point et la première arête (changement de hauteur brusque ou vide), devant ou derrière
    private float Arete(int cm)
    {
        float ici = Hauteur(cm);
        if (float.IsNaN(ici)) return -1f;
        for (int d = 2; d <= 12; d++)
        {
            float permis = 0.045f + d * 0.006f;
            if (!(Mathf.Abs(Hauteur(cm + d) - ici) <= permis) || !(Mathf.Abs(Hauteur(cm - d) - ici) <= permis)) return d * 0.01f; // NaN : jamais « <= »
        }
        return 0.13f;
    }

    private bool Sol(Vector3 p, out RaycastHit h) => moteur.Rayon(new Vector3(p.x, transform.position.y + 0.95f, p.z), Vector3.down, 1.9f, out h);
    private static float Horizontal(Vector3 v) => new Vector2(v.x, v.z).magnitude;

    private void OnDrawGizmos()
    {
        if (!affichage || !Application.isPlaying) return;
        foreach (var v in Vols)
        {
            if (!v.valable) continue;
            Gizmos.color = Color.yellow; Gizmos.DrawWireSphere(v.arrivee, 0.05f);
            Gizmos.color = Color.green; Gizmos.DrawSphere(v.reel, 0.025f);
            Gizmos.color = Color.cyan;
            Vector3 avant = v.depart;
            for (int i = 1; i <= 10; i++)
            {
                float p = i / 10f;
                Vector3 q = Vector3.Lerp(v.depart, v.arrivee, p);
                q.y = Base(v == Vols[0] ? 0 : 1, p) + 0.05f * Mathf.Sin(p * Mathf.PI);
                Gizmos.DrawLine(avant, q);
                avant = q;
            }
        }
    }
}
