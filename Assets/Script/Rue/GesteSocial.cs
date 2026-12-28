using System;
using UnityEngine;

/// <summary>Les gestes de la rue. Le corps continue de marcher ou d'attendre dessous.</summary>
public enum GesteDeRue { Aucun, SigneDeTete, MainLevee, MainSurLeCoeur, Appeler, DetournerLaTete, BaisserLesYeux, HausserLesEpaules, Toquer }

/// <summary>
/// Joue un geste court envers quelqu'un, sur n'importe quel corps debout (joueur ou PNJ), avec le regard et les mains de l'IK.
/// Gestes provisoires calculés, comme ceux de ReactionPhoto : ils s'adaptent à la distance et à la hauteur de l'autre.
/// </summary>
[DefaultExecutionOrder(57)] // avec les autres gestes des mains, avant MainsIK
[DisallowMultipleComponent]
public class GesteSocial : MonoBehaviour
{
    public static GesteSocial De(GameObject g) => g.TryGetComponent<GesteSocial>(out var s) ? s : g.AddComponent<GesteSocial>();

    public GesteDeRue Actuel { get; private set; }
    public bool EnCours => Actuel != GesteDeRue.Aucun;
    /// <summary>Main qui fait le geste : 0 gauche, 1 droite, -1 aucune de libre.</summary>
    public int Main { get; private set; } = 1;
    /// <summary>Un geste commence.</summary>
    public event Action<GesteDeRue> Commence;

    private Squelette corps;
    private MainsIK mains;
    private Regard regard;
    private Func<Vector3> vers;
    private float debut, duree;

    private void Awake() { corps = GetComponent<Squelette>(); mains = GetComponent<MainsIK>(); regard = GetComponent<Regard>(); }
    private void OnDisable() => Actuel = GesteDeRue.Aucun;

    public static float DureeDe(GesteDeRue g) => g switch
    {
        GesteDeRue.SigneDeTete => 0.8f, GesteDeRue.MainLevee => 1.5f, GesteDeRue.MainSurLeCoeur => 1.7f, GesteDeRue.Appeler => 2.2f, GesteDeRue.DetournerLaTete => 2.5f, GesteDeRue.BaisserLesYeux => 1.6f, GesteDeRue.Toquer => 1.1f, _ => 1.1f,
    };

    /// <summary>vers : où sont les yeux de l'autre. duree : 0 = celle du geste. Sans main libre, un geste de la main devient un signe de tête.</summary>
    public void Jouer(GesteDeRue g, Func<Vector3> vers, float duree = 0f)
    {
        if (corps == null || !corps.Valide || mains == null || regard == null) return;
        Main = !mains.EstReservee(1) ? 1 : !mains.EstReservee(0) ? 0 : -1;
        if (Main < 0 && g is (GesteDeRue.MainLevee or GesteDeRue.MainSurLeCoeur or GesteDeRue.Appeler or GesteDeRue.Toquer)) g = GesteDeRue.SigneDeTete;
        (Actuel, this.vers, debut, this.duree) = (g, vers, Time.time, duree > 0f ? duree : DureeDe(g));
        if (g != GesteDeRue.Aucun) Commence?.Invoke(g);
    }

    /// <summary>Toque sur cette surface. normale : vers lui.</summary>
    public void Toquer(Func<Vector3> ou, Func<Vector3> normale) { surface = normale; Jouer(GesteDeRue.Toquer, ou); }
    private Func<Vector3> surface;

    /// <summary>Penché en avant, en degrés, tant qu'on ne remet pas 0 (à la vitre d'une voiture).</summary>
    public float Penche { get; set; }
    private float penche;

    // Le dos s'arrondit, vertèbre par vertèbre
    private void Courber()
    {
        penche = Mathf.MoveTowards(penche, Penche, 70f * Time.deltaTime);
        if (penche < 0.1f || corps == null || !corps.Valide || !corps.Animator.enabled) return;
        Vector3 axe = transform.right;
        foreach (var v in corps.Colonne) v.rotation = Quaternion.AngleAxis(penche / corps.Colonne.Length, axe) * v.rotation;
    }

    public void Arreter() => Actuel = GesteDeRue.Aucun;

    private void LateUpdate()
    {
        Courber();
        if (Actuel == GesteDeRue.Aucun) return;
        float t = Time.time - debut;
        if (t >= duree || !corps.Valide || !corps.Animator.enabled || vers == null) { Actuel = GesteDeRue.Aucun; return; }
        Vector3 tete = corps.Tete.position + Vector3.up * 0.08f, but = vers(), d = but - tete;
        if (d.sqrMagnitude < 0.01f) d = transform.forward;
        d.Normalize();
        float cote = Main == 1 ? 1f : -1f;
        Vector3 debout = Vector3.ProjectOnPlane(Vector3.up, d).normalized, droite = Vector3.Cross(Vector3.up, d).normalized;
        switch (Actuel)
        {
            case GesteDeRue.SigneDeTete:
                Pencher(tete, d, t, 0f);
                break;
            case GesteDeRue.MainLevee:
            {
                regard.Attirer(1, but, 0.2f);
                Vector3 epaule = corps.Bras[Main].haut.position, doigts = Quaternion.AngleAxis(Mathf.Sin(t * 8f) * 9f, d) * debout;
                Lever(epaule + d * 0.2f + droite * (0.2f * cote) + Vector3.up * 0.08f, doigts, d, cote);
                break;
            }
            case GesteDeRue.Appeler:
            {
                // Le bras presque tendu au-dessus de la tête, en grands mouvements : on doit le voir de l'autre trottoir
                regard.Attirer(1, but, 0.2f);
                float a = Mathf.Sin(t * 7f) * 20f;
                Vector3 epaule = corps.Bras[Main].haut.position, doigts = Quaternion.AngleAxis(a, d) * debout;
                Lever(epaule + Quaternion.AngleAxis(a * 0.7f, d) * (Vector3.up * 0.42f + droite * (0.16f * cote)) + d * 0.12f, doigts, d, cote);
                break;
            }
            case GesteDeRue.MainSurLeCoeur:
                Pencher(tete, d, t, 0.35f);
                mains.PoserSurLeCorps(Main, corps.Colonne[^1], new Vector3(-0.05f * cote, -0.02f, 0.15f), new Vector3(-0.05f * cote, 0.1f, 1f), new Vector3(-cote, 0.35f, 0.05f), 1f, 0.3f, new Vector3(cote * 0.5f, -0.8f, 0.35f));
                break;
            case GesteDeRue.DetournerLaTete:
            {
                // Vers le côté où il a le moins à tourner
                float s = Vector3.Dot(d, transform.right) > 0f ? -1f : 1f;
                regard.Attirer(1, tete + Quaternion.AngleAxis(100f * s, Vector3.up) * Vector3.ProjectOnPlane(d, Vector3.up).normalized * 3f - Vector3.up * 0.5f, 0.2f);
                break;
            }
            case GesteDeRue.BaisserLesYeux:
                regard.Attirer(1, t < 0.35f ? but : tete + d * 1.4f - Vector3.up * 1.3f, 0.2f);
                break;
            case GesteDeRue.Toquer:
            {
                // Trois petits coups, du dos des doigts pliés
                Vector3 n = surface != null ? surface() : -d;
                float recul = t < 0.75f ? 0.05f * (0.5f + 0.5f * Mathf.Cos(t * Mathf.PI * 8f)) : 0.05f + (t - 0.75f) * 0.3f;
                Vector3 doigts = (Vector3.up * 0.55f - n).normalized;
                mains.PoserLePoignet(Main, but + n * (0.085f + recul) - Vector3.up * 0.05f, Quaternion.LookRotation(doigts, Vector3.Cross(n, doigts) * cote), 1f, 0.2f, Doigts.Pommeau, new Vector3(0.5f * cote, -0.9f, 0f));
                break;
            }
            case GesteDeRue.HausserLesEpaules:
            {
                regard.Attirer(1, but, 0.2f);
                float h = Mathf.Sin(Mathf.Clamp01(t / duree) * Mathf.PI);
                for (int c = 0; c < 2; c++)
                {
                    float s = c == 1 ? 1f : -1f;
                    if (corps.Epaules[c] != null) corps.Epaules[c].rotation = Quaternion.AngleAxis(14f * h * s, transform.forward) * corps.Epaules[c].rotation;
                    if (mains.EstReservee(c)) continue;
                    // Les avant-bras s'ouvrent, paumes vers le haut
                    Vector3 e = corps.Bras[c].haut.position, dehors = (transform.forward * 0.75f + transform.right * (0.65f * s)).normalized;
                    mains.Poser(c, e + dehors * 0.33f - Vector3.up * 0.27f, Vector3.down, dehors, h, 0.25f, null, new Vector3(0.35f * s, -1f, -0.4f));
                }
                break;
            }
        }
    }

    // La tête descend puis remonte
    private void Pencher(Vector3 tete, Vector3 d, float t, float retard)
    {
        float k = Mathf.Sin(Mathf.Clamp01((t - retard) / 0.65f) * Mathf.PI);
        regard.Attirer(1, tete + d * 3f - Vector3.up * (1.9f * k), 0.2f);
    }

    // Paume tournée vers l'autre, doigts vers le haut
    private void Lever(Vector3 poignet, Vector3 doigts, Vector3 d, float cote) =>
        mains.PoserLePoignet(Main, poignet, Quaternion.LookRotation(doigts, Vector3.Cross(d, doigts) * cote), 1f, 0.28f, null, new Vector3(0.6f * cote, -0.9f, -0.1f));
}
