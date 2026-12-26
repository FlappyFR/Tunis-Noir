using System.Collections.Generic;
using UnityEngine;

/// <summary>Toutes les stations du jeu, dans l'ordre du bouton. Rempli par « Tunis Noir > Radio > Actualiser les stations ».</summary>
public class CatalogueRadio : ScriptableObject
{
    public List<StationRadio> stations = new List<StationRadio>();
    [Tooltip("Matière de l'écran des autoradios.")] public Material ecran;

    private static CatalogueRadio parDefaut;
    private static StationRadio secours;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { parDefaut = null; secours = null; }

    public static CatalogueRadio ParDefaut
    {
        get
        {
            if (parDefaut == null) parDefaut = Resources.Load<CatalogueRadio>("Reglages/CatalogueRadio");
            if (parDefaut == null) parDefaut = CreateInstance<CatalogueRadio>();
            return parDefaut;
        }
    }

    /// <summary>Les stations qui existent ; au moins une, même sans aucun fichier dans le projet.</summary>
    public List<StationRadio> Stations
    {
        get
        {
            var l = stations.FindAll(s => s != null);
            if (l.Count > 0) return l;
            if (secours == null) { secours = CreateInstance<StationRadio>(); secours.name = secours.nom = "Radio Test"; }
            l.Add(secours);
            return l;
        }
    }

    public StationRadio Trouver(string nom) => Stations.Find(s => s.name == nom);
}
