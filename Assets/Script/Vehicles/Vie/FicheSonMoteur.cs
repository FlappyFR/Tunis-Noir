using System;
using UnityEngine;

/// <summary>Les enregistrements d'un type de moteur. Un nouveau moteur = une nouvelle fiche, aucun code.</summary>
[CreateAssetMenu(menuName = "Tunis Noir/Son de moteur", fileName = "FicheSonMoteur", order = 33)]
public class FicheSonMoteur : ScriptableObject
{
    [Serializable]
    public class Boucle
    {
        [HideInInspector] public string nom;
        public AudioClip fichier;
        [Tooltip("Tours par minute de l'enregistrement.")] public float tours = 800f;
        [Tooltip("Cycles du moteur (deux tours) dans la boucle : sert à accorder deux boucles qui se croisent.")] public int cycles = 20;
    }

    [Tooltip("On accélère. Du régime le plus bas au plus haut.")] public Boucle[] charge = new Boucle[0];
    [Tooltip("Pied levé. Du régime le plus bas au plus haut.")] public Boucle[] relache = new Boucle[0];
    [Tooltip("Entendu derrière la voiture.")] public Boucle[] echappement = new Boucle[0];

    [Header("Niveaux")]
    [Range(0f, 1f)] public float volume = 0.42f;
    [Tooltip("Pied levé, par rapport à l'accélération.")] [Range(0f, 1f)] public float partRelache = 0.5f;
    [Range(0f, 1f)] public float partEchappement = 0.55f;

    [Tooltip("Correction en décibels selon le régime, mesurée à la sortie du mixeur : le moteur prend de la voix en montant, sans creux.")] public AnimationCurve niveauEnCharge = AnimationCurve.Constant(800f, 6000f, 0f);
    public AnimationCurve niveauRelache = AnimationCurve.Constant(800f, 6000f, 0f);

    [Header("Moments")]
    [Tooltip("Petit claquement du levier.")] public SonVarie levier = new SonVarie { volume = 0.28f };
    [Tooltip("Boucle : les pignons de la marche arrière.")] public AudioClip siffle;
    [Tooltip("Vitesse de l'enregistrement, en tours par minute du moteur.")] public float toursDuSifflement = 3510f;
    [Range(0f, 1f)] public float volumeDuSifflement = 0.10f;

    [Header("Moteur coupé")]
    public SonVarie tic = new SonVarie { volume = 0.3f, variation = 0.08f };
    [Tooltip("Boucle.")] public AudioClip ventilateur;
    [Range(0f, 1f)] public float volumeDuVentilateur = 0.12f;

    private static FicheSonMoteur parDefaut;
    public static FicheSonMoteur ParDefaut => parDefaut != null ? parDefaut : parDefaut = Resources.Load<FicheSonMoteur>("Sons/Moteur 4 cylindres");
}
