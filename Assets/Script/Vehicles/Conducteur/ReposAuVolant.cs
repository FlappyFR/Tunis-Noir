using UnityEngine;

/// <summary>
/// Il attend dans sa voiture à l'arrêt (docs/TELEPHONE.md, partie 13) : il coupe le moteur, couche un peu son dossier, pose les mains sur ses cuisses
/// et ferme les yeux. Demandé par PasserLeTemps. Provisoire : à remplacer par une vraie animation.
/// </summary>
[DefaultExecutionOrder(68)] // après les gestes, le regard et les mains, avant le corps
[RequireComponent(typeof(CorpsConducteur), typeof(MainsVolant), typeof(GestesHabitacle))]
[DisallowMultipleComponent]
public class ReposAuVolant : MonoBehaviour
{
    [Tooltip("Dossier couché en plus, en degrés.")] [SerializeField] private float dossier = 13f;

    private CorpsConducteur corps;
    private MainsVolant volant;
    private GestesHabitacle gestes;
    private Clignement yeux;
    private bool dort, aCoupe;
    private float poids;

    /// <summary>0 = au volant, 1 = installé pour dormir.</summary>
    public float Poids => poids;

    private void Awake()
    {
        corps = GetComponent<CorpsConducteur>();
        volant = GetComponent<MainsVolant>();
        gestes = GetComponent<GestesHabitacle>();
        TryGetComponent(out yeux);
    }

    private void OnDisable() => Oublier();

    internal void Prendre() { dort = true; aCoupe = gestes.CouperLeMoteur(); }
    /// <summary>Il se réveille. S'il avait coupé le moteur, il le remet en marche.</summary>
    internal void Rendre()
    {
        if (!dort) return;
        dort = false;
        if (aCoupe && corps.Assis && corps.Conduit) gestes.Installe();
        aCoupe = false;
    }

    private void Oublier()
    {
        if (poids <= 0f && !dort) return;
        (dort, aCoupe, poids) = (false, false, 0f);
        if (yeux != null) yeux.Plisse = 0f;
        for (int c = 0; c < 2; c++) volant.Rendre(c, this);
        corps.DossierEnPlus = 0f;
    }

    private void LateUpdate()
    {
        if (!dort && poids <= 0f) return;
        if (!corps.Assis || !corps.Conduit || corps.Libre.HasValue) { Oublier(); return; }
        float dt = Time.deltaTime;
        poids = Mathf.MoveTowards(poids, dort && !gestes.CoupeLeMoteur ? 1f : 0f, dt / (dort ? 1.3f : 0.45f));
        float p = Mathf.SmoothStep(0f, 1f, poids);
        for (int c = 0; c < 2; c++)
        {
            if (!dort) volant.Rendre(c, this);
            else if (!gestes.CoupeLeMoteur && volant.Emprunter(c, this, true)) corps.Mains[c].Viser("repos", corps.SurLaCuisse(c), 0.55f, Vector3.up, 0.05f);
        }
        corps.DossierEnPlus = dossier * p;
        corps.Regard = Vector2.Lerp(corps.Regard, new Vector2(9f, -5f), p);
        corps.TetePenchee = Mathf.Lerp(corps.TetePenchee, 7f, p);
        if (yeux != null) yeux.Plisse = Mathf.InverseLerp(0.55f, 0.95f, poids);
    }
}
