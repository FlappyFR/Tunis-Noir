using System;
using UnityEngine;

/// <summary>
/// L'air sous l'eau (docs/DEPLACEMENT.md, partie 5). Aucune jauge : on le comprend par les bulles, le cœur, les bords de l'écran et les gestes.
/// Plonger essoufflé, c'est plonger avec peu d'air.
/// </summary>
[DefaultExecutionOrder(-4)] // juste après Nage
[RequireComponent(typeof(Nage), typeof(Souffle))]
[DisallowMultipleComponent]
public class Apnee : MonoBehaviour
{
    [Header("Air au départ = base + part × souffle")]
    [SerializeField] private float airDeBase = 40f;
    [SerializeField] private float partDuSouffle = 0.6f;
    [Header("Air dépensé, par seconde")]
    [SerializeField] private float immobile = 1.2f;
    [SerializeField] private float lente = 2f, rapide = 4f;
    [Tooltip("Air repris en surface, par seconde.")] [SerializeField] private float reprise = 25f;
    [Header("Signes")]
    [SerializeField] private float seuilCoeur = 50f;
    [SerializeField] private float seuilSombre = 30f, seuilSpasmes = 15f;
    [Tooltip("Plus d'air : points de vie perdus par seconde.")] [SerializeField] private float noyade = 10f;
    [Tooltip("Il tousse à la surface, et ne peut pas replonger, pendant ce temps.")] [SerializeField] private float dureeToux = 2f;

    /// <summary>Air restant, de 0 à 100.</summary>
    public float Air { get; private set; } = 100f;
    public bool SousLEau { get; private set; }
    /// <summary>Temps passé sous l'eau depuis la dernière respiration.</summary>
    public float Duree { get; private set; }
    /// <summary>Il manque d'air : le regard cherche la surface.</summary>
    public bool CherchLaSurface => SousLEau && Air < seuilSombre;
    /// <summary>Battements par seconde du cœur, entendus au loin (0 = on ne l'entend pas).</summary>
    public float Coeur => !SousLEau || Air >= seuilCoeur ? 0f : Mathf.Lerp(1.9f, 0.95f, Mathf.InverseLerp(seuilSpasmes, seuilCoeur, Air));

    /// <summary>L'air passe sous 30 (vrai) ou est revenu (faux).</summary>
    public event Action<bool> AirBas;
    /// <summary>Un battement de cœur, avec sa force de 0 à 1.</summary>
    public event Action<float> Battement;
    /// <summary>Il respire de nouveau : force de l'inspiration, de 0 à 1.</summary>
    public event Action<float> Inspire;
    public event Action Tousse;

    private Nage nage;
    private Souffle souffle;
    private Sante sante;
    private PoseNage pose;
    private EffetsSante bords;
    private float finToux, phaseCoeur, prochainDegat;
    private bool bas;

    private void Awake()
    {
        nage = GetComponent<Nage>();
        souffle = GetComponent<Souffle>();
    }

    private void Start()
    {
        sante = GetComponent<Sante>();
        pose = GetComponent<PoseNage>();
        bords = GetComponent<EffetsSante>();
    }

    private void OnDisable() { if (bords != null) bords.Manque = 0f; }

    /// <summary>Repart avec tout son air (téléportation, tests).</summary>
    public void Remettre(float air = 100f)
    {
        Air = air;
        SousLEau = false;
        Duree = finToux = 0f;
        nage.Etouffe = nage.PlongeeInterdite = false;
        Prevenir();
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        bool dessous = nage.TeteSousLEau;
        if (dessous && !SousLEau) { Air = Mathf.Min(Air, airDeBase + partDuSouffle * souffle.Valeur); Duree = 0f; }
        else if (!dessous && SousLEau) Respirer();
        SousLEau = dessous;

        if (dessous)
        {
            Duree += dt;
            float v = nage.Vitesse.magnitude;
            Air = Mathf.Max(0f, Air - (nage.Rapide ? rapide : v > 0.35f ? lente : immobile) * dt);
            if (Air <= 0f && Time.time >= prochainDegat && sante != null)
            {
                // Par petites gorgées, pas à chaque image
                prochainDegat = Time.time + 0.5f;
                sante.RecevoirDegats(noyade * 0.5f);
            }
        }
        else Air = Mathf.Min(100f, Air + reprise * dt);

        nage.Etouffe = dessous && Air < seuilSpasmes;
        nage.PlongeeInterdite = Time.time < finToux;
        Prevenir();
        if (bords != null)
        {
            float sombre = dessous && Air < seuilSombre ? Mathf.Lerp(0.88f, 0.35f, Air / seuilSombre) : 0f;
            bords.Manque = Mathf.MoveTowards(bords.Manque, sombre, dt / (sombre > bords.Manque ? 1.2f : 0.5f));
        }
        float rythme = Coeur;
        if (rythme <= 0f) { phaseCoeur = 0.7f; return; }
        phaseCoeur += rythme * dt;
        if (phaseCoeur < 1f) return;
        phaseCoeur %= 1f;
        Battement?.Invoke(Mathf.Lerp(1f, 0.35f, Mathf.InverseLerp(seuilSpasmes, seuilCoeur, Air)));
    }

    private void Prevenir()
    {
        bool b = Air < seuilSombre;
        if (b == bas) return;
        bas = b;
        AirBas?.Invoke(b);
    }

    private void Respirer()
    {
        float force = 1f - Air / 100f;
        if (Duree < 1f && force < 0.4f) return; // il a seulement eu la tête sous l'eau un instant
        if (pose != null) pose.Inspirer(force);
        Inspire?.Invoke(force);
        if (Air >= seuilSpasmes) return;
        finToux = Time.time + dureeToux;
        if (pose != null) pose.Tousser(dureeToux);
        Tousse?.Invoke();
    }
}
