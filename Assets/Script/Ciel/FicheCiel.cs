using System.Collections.Generic;
using UnityEngine;

/// <summary>Ce qu'un temps montre dans le ciel (docs/CIEL.md, partie 6). Complète FicheMeteo : le pourcentage de nuages, le vent et la visibilité viennent toujours d'elle. Fichiers : Assets/Resources/Meteo/FichesCiel.</summary>
[CreateAssetMenu(menuName = "Tunis Noir/Fiche du ciel", fileName = "FicheCiel", order = 29)]
public class FicheCiel : ScriptableObject
{
    public Ciel ciel;

    [Header("Les nuages (partie 4)")]
    [Tooltip("Hauteur du dessous, en mètres.")] public float dessous = 1200f;
    [Tooltip("En mètres.")] public float epaisseur = 700f;
    [Tooltip("Part du ciel couverte, de 0 à 1, quand la fiche météo dit vrai. Négatif : prise dans la fiche météo.")] [Range(-1f, 1f)] public float couverture = -1f;
    [Tooltip("0 : une nappe unie. 1 : des boules qui bourgeonnent.")] [Range(0f, 1f)] public float relief = 1f;
    [Tooltip("Des tours d'orage de 9 000 m, à enclume.")] [Range(0f, 1f)] public float tours;
    [Range(0f, 1f)] public float dechire;
    [Tooltip("Par mètre : 0,03 cache le soleil en 100 m.")] public float densite = 0.03f;

    [Header("L'air")]
    [Tooltip("Cirrus, de vraies photos.")] [Range(0f, 1f)] public float voileHaut;
    [Range(1f, 5f)] public float etirement = 1f;
    [Tooltip("Poussière et humidité : 1 par temps clair.")] public float aerosols = 1f;
    [Tooltip("La poussière absorbe le bleu.")] [Range(0f, 1f)] public float ocre;
    [Tooltip("Lueur de la ville renvoyée la nuit.")] public float lueur = 1f;

    private static readonly Dictionary<Ciel, FicheCiel> toutes = new Dictionary<Ciel, FicheCiel>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() => toutes.Clear();
    public static FicheCiel De(Ciel c)
    {
        if (toutes.TryGetValue(c, out var f) && f != null) return f;
        f = Resources.Load<FicheCiel>("Meteo/FichesCiel/" + c);
        if (f == null) { f = CreateInstance<FicheCiel>(); f.hideFlags = HideFlags.HideAndDontSave; f.Remplir(c); }
        return toutes[c] = f;
    }

    /// <summary>Les valeurs du document. Sert à créer les fichiers, et de secours s'il en manque un.</summary>
    public void Remplir(Ciel c)
    {
        ciel = c;
        void N(float d, float e, float r, float t = 0f, float x = 0f, float k = 0.03f, float part = -1f) => (dessous, epaisseur, relief, tours, dechire, densite, couverture) = (d, e, r, t, x, k, part);
        void A(float a, float v, float l, float et = 1f, float o = 0f) => (aerosols, voileHaut, lueur, etirement, ocre) = (a, v, l, et, o);
        switch (c)
        {
            case Ciel.GrandSoleil: N(1200f, 600f, 1f); A(1f, 0.10f, 1f); break;
            case Ciel.Nuageux: N(1200f, 900f, 1f); A(1f, 0.30f, 1.8f); break;
            case Ciel.Couvert: N(1000f, 400f, 0.35f, 0f, 0f, 0.02f, 0.86f); A(1.5f, 0f, 3f); break; // une couche trouée ; elle se ferme quand la pluie vient
            case Ciel.Brume: N(500f, 300f, 0f, 0f, 0f, 0.008f); A(3f, 0.20f, 1.8f); break;
            case Ciel.PluieFine: N(500f, 400f, 0f, 0f, 0f, 0.012f, 1f); A(1.5f, 0f, 3f); break;
            case Ciel.Pluie: N(600f, 2500f, 0.15f, 0f, 1f, 0.02f, 1f); A(1.5f, 0f, 3f); break;
            case Ciel.Orage: N(800f, 2200f, 0.55f, 1f, 0.3f, 0.03f, 0.92f); A(1.5f, 0f, 3f); break;
            case Ciel.Deluge: N(600f, 2500f, 0.25f, 0.6f, 1f, 0.03f, 1f); A(2f, 0f, 3f); break;
            case Ciel.VentFort: N(1200f, 500f, 1f, 0f, 1f, 0.02f); A(0.6f, 0.40f, 1f, 2.2f); break;
            case Ciel.VentDeSable: N(1200f, 500f, 0.5f, 0f, 0f, 0.01f, 0f); A(12f, 0f, 2.5f, 1f, 1f); break;
            case Ciel.Canicule: N(1200f, 400f, 1f, 0f, 0f, 0.02f, 0f); A(4f, 0f, 1f); break;
            case Ciel.Neige: N(450f, 500f, 0f, 0f, 0f, 0.012f, 1f); A(1f, 0f, 3f); break;
        }
    }

    /// <summary>La couverture que cherche la carte, pour ce pourcentage de nuages.</summary>
    public float Part(float nuages) => couverture >= 0f ? couverture : nuages <= 0f ? 0f : Mathf.Lerp(0.30f, 1f, Mathf.Pow(Mathf.Clamp01(nuages / 100f), 1.15f));
}
