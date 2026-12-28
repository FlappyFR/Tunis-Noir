using UnityEngine;

/// <summary>
/// Un corps mouillé (docs/DEPLACEMENT.md, partie 5) : il sèche en deux minutes. Des gouttes tombent, les pas laissent des traces,
/// et il s'essuie le visage en sortant. Les matériaux pourront utiliser « Valeur » plus tard.
/// </summary>
[RequireComponent(typeof(Nage))]
[DisallowMultipleComponent]
public class Mouille : MonoBehaviour
{
    [Tooltip("Temps pour sécher complètement, en secondes.")] [SerializeField] private float sechage = 120f;
    [Tooltip("Délai avant de s'essuyer le visage, une fois sorti et immobile.")] [SerializeField] private float avantDeSEssuyer = 1.1f;
    [SerializeField] private float dureeEssuyage = 1.5f;

    /// <summary>Ce qui le protège de la pluie : un parapluie, une voiture. De 0 à 1.</summary>
    public float Protege { get; set; }
    /// <summary>Assis dans une voiture fermée, par temps froid : rien ne sèche, l'eau passe sur les vitres (voir Buee).</summary>
    public bool SansAir { get; set; }
    /// <summary>0 = sec, 1 = trempé.</summary>
    public float Valeur { get; private set; }
    /// <summary>Hauteur du corps qui a été dans l'eau, en mètres : les gouttes ne tombent pas de plus haut.</summary>
    public float Hauteur { get; private set; }
    public bool SEssuie => debutEssuyage >= 0f;

    private Nage nage;
    private MoteurDeplacement moteur;
    private GestionnaireEtats etats;
    private AnimationCorps corps;
    private Squelette squelette;
    private MainsIK mains;
    private InventaireArmes inventaire;
    private float attente, debutEssuyage = -1f;
    private bool visageMouille;

    private void Awake()
    {
        nage = GetComponent<Nage>();
        moteur = GetComponent<MoteurDeplacement>();
        etats = GetComponent<GestionnaireEtats>();
        corps = GetComponent<AnimationCorps>();
        squelette = GetComponent<Squelette>();
        mains = GetComponent<MainsIK>();
    }

    private void Start() => inventaire = GetComponent<InventaireArmes>();

    public void Remettre() { Valeur = Hauteur = attente = 0f; debutEssuyage = -1f; visageMouille = false; }

    private void Update()
    {
        float dt = Time.deltaTime, eau = nage.Profondeur;
        if (nage.EnCours) { Valeur = 1f; Hauteur = 1.8f; visageMouille = true; attente = 0f; debutEssuyage = -1f; return; }
        if (eau > 0.1f) { Hauteur = Mathf.Max(Hauteur, eau); Valeur = Mathf.Max(Valeur, Mathf.Clamp01(eau / 1.4f)); }
        else Pluie(dt);
        if (Valeur <= 0f) { Hauteur = 0f; visageMouille = false; }

        bool libre = moteur.enabled && moteur.AuSol && etats.Corps == null && corps.GesteEnCours == null && moteur.VitesseSol < 1.8f && eau < 0.7f && (inventaire == null || inventaire.CaseEnMain == 0) && !mains.EstReservee(1);
        if (debutEssuyage >= 0f)
        {
            if (!libre || Time.time - debutEssuyage > dureeEssuyage) { debutEssuyage = -1f; visageMouille = false; }
            return;
        }
        attente = visageMouille && libre && (!Meteo.Actif || Meteo.Etat.pluie < 0.1f || Abrite) ? attente + dt : 0f;
        if (attente > avantDeSEssuyer) debutEssuyage = Time.time;
    }

    // Sous la pluie : trempé en 60 s, en 15 s sous l'orage. Il sèche en deux minutes, une en plein soleil (docs/METEO.md, partie 6)
    private void Pluie(float dt)
    {
        if (!Meteo.Actif) { Valeur = Mathf.MoveTowards(Valeur, 0f, dt / sechage); return; }
        var e = Meteo.Etat;
        if (Time.time >= prochainAbri) { prochainAbri = Time.time + 0.25f; Abrite = !moteur.enabled || CarteAbri.Abrite(transform.position + Vector3.up * 1.75f); }
        float recoit = Abrite ? 0f : e.pluie * (1f - Mathf.Clamp01(Protege));
        if (recoit > 0.1f)
        {
            Valeur = Mathf.MoveTowards(Valeur, 1f, recoit / 10f * dt / 60f);
            // Sous un parapluie, seul le bas du pantalon est vraiment mouillé
            if (Protege > 0.5f) { Hauteur = Mathf.Max(Hauteur, 0.45f); return; }
            if (Valeur > 0.1f) Hauteur = 1.8f;
            if (Valeur > 0.6f) visageMouille = true;
            return;
        }
        if (SansAir && !moteur.enabled) return;
        bool soleil = !Abrite && e.pluie < 0.1f && CielMeteo.Direct * CielMeteo.Clarte > 0.7f;
        Valeur = Mathf.MoveTowards(Valeur, 0f, dt / (soleil ? sechage * 0.5f : sechage));
    }
    /// <summary>Une gerbe d'eau reçue d'un coup.</summary>
    public void Eclabousser(float combien) { Valeur = Mathf.Min(1f, Valeur + combien); Hauteur = Mathf.Max(Hauteur, 1.3f); if (combien > 0.3f) visageMouille = true; }
    private float prochainAbri;
    /// <summary>Un toit, un pont, une voiture.</summary>
    public bool Abrite { get; private set; }

    private void LateUpdate()
    {
        if (debutEssuyage < 0f || !squelette.Valide) return;
        // La main droite passe sur le visage, du front vers le menton
        float t = Mathf.Clamp01((Time.time - debutEssuyage) / dureeEssuyage), bas = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 0.75f, t));
        if (t > 0.8f) return; // elle retombe
        mains.PoserSurLeCorps(1, squelette.Tete, Vector3.Lerp(new Vector3(0.015f, 0.13f, 0.115f), new Vector3(0.01f, 0.015f, 0.125f), bas), new Vector3(0.12f, Mathf.Lerp(0.3f, -0.1f, bas), 1f), new Vector3(-1f, 0.35f, 0.05f), 1f, 0.3f);
    }
}
