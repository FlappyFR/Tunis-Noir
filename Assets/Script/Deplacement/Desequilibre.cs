using UnityEngine;

/// <summary>
/// Trébucher sans tomber (docs/DEPLACEMENT.md, parties 3 et 13) : le haut du corps part en avant, deux ou trois pas de rattrapage, jamais plus de 0,5 s sans la main.
/// Rare : en sprint seulement, sur un obstacle de 10 à 35 cm ou dans un virage trop serré. Percuter quelqu'un en sprint déséquilibre toujours.
/// </summary>
[DefaultExecutionOrder(-6)]
[RequireComponent(typeof(MoteurDeplacement), typeof(GestionnaireEtats), typeof(AnimationCorps))]
[DisallowMultipleComponent]
public class Desequilibre : MonoBehaviour
{
    [Tooltip("Chances de trébucher sur un obstacle bas, puis dans un virage serré, de 0 à 1.")] public Vector2 chances = ChancesNormales;
    public static readonly Vector2 ChancesNormales = new Vector2(0.12f, 0.08f);
    [Tooltip("Temps entre deux trébuchements, au moins, en secondes.")] [SerializeField] private float repos = 20f;
    [Tooltip("Virage serré : angle entre sa course et la direction voulue.")] [SerializeField] private float angleSerre = 70f;
    [SerializeField] private float vitesseMinimum = 5f;
    [Tooltip("Part de la vitesse gardée à la fin.")] [SerializeField] private float vitesseGardee = 0.62f;

    public bool EnCours => etat != null && etat.EnCours;
    public int Nombre { get; private set; }
    /// <summary>Dérapages sur un carrelage mouillé : l'avertissement avant la chute (docs/METEO.md, partie 6).</summary>
    public int Derapages { get; private set; }
    /// <summary>Le temps qu'il a pour redresser, puis le repos avant de pouvoir glisser encore.</summary>
    public const float Avertissement = 0.35f, ReposCarrelage = 60f;
    private float debutDerapage = -1f, dernierCarrelage = -100f;
    private Vector3 sensDuDerapage;

    private MoteurDeplacement moteur;
    private GestionnaireEtats etats;
    private AnimationCorps corps;
    private Etat etat;
    private Vector3 elan;
    private float dernier = -100f, yAvant, dernierVirage;
    private bool tourne;

    private void Awake()
    {
        moteur = GetComponent<MoteurDeplacement>();
        etats = GetComponent<GestionnaireEtats>();
        corps = GetComponent<AnimationCorps>();
        etat = new Etat("Trébuche", Priorites.Choc) { Duree = 0.5f, FinAutomatique = true, PiloteLeCorps = true, PrendLeHaut = true, IK = new Poids(0.6f, 0.3f, 0f, 0f), Fin = Finir };
    }

    /// <summary>Il perd l'équilibre vers l'avant et se rattrape. force : 0 à 1.</summary>
    public bool Trebucher(Vector3 direction, float force = 0.5f)
    {
        if (!moteur.AuSol || !moteur.enabled || EnCours) return false;
        Vector3 v = Vector3.ProjectOnPlane(direction, Vector3.up);
        elan = v.sqrMagnitude > 0.01f ? v.normalized * Mathf.Max(moteur.VitesseSol, 1.5f) : transform.forward * 1.5f;
        if (!etats.Demander(etat)) return false;
        dernier = Time.time;
        Nombre++;
        corps.Jouer(Geste.Trebucher, 0.12f, Mathf.Lerp(1.9f, 2.4f, force), 0.05f);
        return true;
    }

    /// <summary>Il vient de percuter quelqu'un.</summary>
    public void Percuter(Animator autre = null)
    {
        if (moteur.VitesseSol < vitesseMinimum - 1f || Time.time - dernier < 1f || !Trebucher(moteur.Vitesse, 0.8f)) return;
        elan *= 0.72f; // l'autre encaisse une partie de sa vitesse
        if (contact == null && !TryGetComponent(out contact)) contact = gameObject.AddComponent<HeurterQuelquUn>();
        contact.Commencer(autre);
    }
    private HeurterQuelquUn contact;

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        if (EnCours)
        {
            float t = etat.Progression;
            moteur.AvancerAuSol(elan * (Mathf.Lerp(0.92f, vitesseGardee, t) * dt));
            return;
        }
        float y = transform.position.y, monte = y - yAvant;
        yAvant = y;
        if (debutDerapage >= 0f)
        {
            // Les pieds partent tout droit ; s'il insiste, il trébuche
            if (moteur.enabled && !moteur.Pilote && moteur.AuSol) moteur.Pousser(sensDuDerapage * (1.6f * dt));
            if (Time.time - debutDerapage > Avertissement) { debutDerapage = -1f; if (moteur.AllureVoulue == Allure.Sprint && moteur.DirectionVoulue.sqrMagnitude > 0.2f && Vector3.Angle(sensDuDerapage, moteur.DirectionVoulue) > 50f) Trebucher(sensDuDerapage, 0.6f); }
            return;
        }
        if (!moteur.enabled || moteur.Pilote || !moteur.AuSol || moteur.Allure != Allure.Sprint || moteur.VitesseSol < vitesseMinimum || moteur.SurEscalier || etats.Corps != null) { tourne = false; return; }
        // Un obstacle bas pris en pleine course (une marche d'escalier ou une pente ne comptent pas)
        if (monte > 0.05f && !moteur.SurEscalier && Mathf.Abs(moteur.Pente) < 8f && Time.time - dernier > repos && Marche(out float h) && h >= 0.1f && h <= 0.36f && Random.value < chances.x) { Trebucher(moteur.Vitesse, 0.6f); return; }
        // Un virage trop serré : une seule chance par virage
        bool serre = moteur.DirectionVoulue.sqrMagnitude > 0.2f && Vector3.Angle(moteur.Vitesse, moteur.DirectionVoulue) > angleSerre;
        if (serre && !tourne && Time.time - dernierVirage > 1.5f)
        {
            dernierVirage = Time.time;
            if (Time.time - dernierCarrelage > ReposCarrelage && Vector3.Angle(moteur.Vitesse, moteur.DirectionVoulue) > 90f && SolLisse.Glisse(moteur))
            {
                (debutDerapage, dernierCarrelage, sensDuDerapage, tourne) = (Time.time, Time.time, moteur.Vitesse.normalized, true);
                Derapages++; SonsDuJeu.Jouer(SonsDuCorps.ParDefaut.pasDansLEau, transform.position, 1.2f, 16f, 0.6f);
                return;
            }
            if (Time.time - dernier > repos && Random.value < chances.y) Trebucher(moteur.Vitesse, 0.4f);
        }
        tourne = serre;
    }

    // Hauteur de la marche qu'il vient de prendre : le sol sous lui moins le sol juste derrière
    private bool Marche(out float hauteur)
    {
        hauteur = 0f;
        Vector3 p = transform.position + Vector3.up * 0.2f, d = moteur.Vitesse.normalized;
        if (!moteur.Rayon(p + d * 0.2f, Vector3.down, 1f, out var devant) || !moteur.Rayon(p - d * 0.45f, Vector3.down, 1f, out var derriere)) return false;
        hauteur = devant.point.y - derriere.point.y;
        return true;
    }

    private void Finir(bool interrompu)
    {
        if (interrompu) return;
        moteur.SePoser();
        moteur.ImposerVitesse(elan * vitesseGardee);
        corps.FinirLeGeste(0.3f);
    }
}
