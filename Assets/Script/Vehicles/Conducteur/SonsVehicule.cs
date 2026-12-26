using UnityEngine;

/// <summary>Les sons d'une voiture : portières, moteur, klaxon, manettes... Une fiche peut servir à plusieurs modèles.</summary>
[CreateAssetMenu(menuName = "Tunis Noir/Sons de véhicule", fileName = "SonsVehicule", order = 31)]
public class SonsVehicule : ScriptableObject
{
    [Header("Portières")]
    public SonVarie portiereOuvre = new SonVarie();
    public SonVarie portiereClaque = new SonVarie();
    [Tooltip("La même, entendue de l'intérieur.")] public SonVarie portiereClaqueDedans = new SonVarie();

    [Header("Moteur")]
    public SonVarie clef = new SonVarie();
    public SonVarie demarrage = new SonVarie();
    [Tooltip("Le démarreur tourne sans que le moteur prenne.")] public SonVarie tousse = new SonVarie();
    [Tooltip("Boucle, enregistrée au ralenti.")] public AudioClip ralenti;
    [Range(0f, 1f)] public float volumeDuMoteur = 0.4f;
    [Tooltip("Boucle : roulement et vent, entendus de l'intérieur.")] public AudioClip route;
    [Range(0f, 1f)] public float volumeDeLaRoute = 0.45f;

    [Header("Commandes")]
    [Tooltip("Boucle.")] public AudioClip klaxon;
    [Range(0f, 1f)] public float volumeDuKlaxon = 0.9f;
    public SonVarie ceintureClic = new SonVarie();
    public SonVarie ceintureEnroule = new SonVarie();
    public SonVarie clignotantTic = new SonVarie();
    public SonVarie clignotantTac = new SonVarie();
    public SonVarie manette = new SonVarie();
    public SonVarie bouton = new SonVarie();
    public SonVarie freinSerre = new SonVarie();
    public SonVarie freinRelache = new SonVarie();
    public SonVarie essuieGlace = new SonVarie();
    public SonVarie vitreDebut = new SonVarie();
    [Tooltip("Boucle.")] public AudioClip vitre;
    [Range(0f, 1f)] public float volumeDeLaVitre = 0.35f;
    public SonVarie vitreFin = new SonVarie();
}
