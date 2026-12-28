using System;
using UnityEngine;

/// <summary>Tous les tableaux de docs/METEO.md, sauf ceux de chaque temps (voir FicheMeteo). Fichier facultatif : Assets/Resources/Reglages/ReglagesMeteo.asset.</summary>
[CreateAssetMenu(menuName = "Tunis Noir/Réglages de la météo", fileName = "ReglagesMeteo", order = 29)]
public partial class ReglagesMeteo : ScriptableObject
{
    [Header("Saisons : hiver, printemps, été, automne")]
    [Tooltip("Minimum de la nuit et maximum de l'après-midi, en degrés.")]
    public Vector2[] temperatures = { new Vector2(8f, 16f), new Vector2(12f, 22f), new Vector2(22f, 33f), new Vector2(16f, 26f) };
    [Tooltip("Place du soleil : jour de l'année au cœur de la saison.")] public int[] jourDeLAnnee = { 15, 105, 196, 288 };
    [Tooltip("Une fois l'histoire finie, une saison dure ce nombre de jours de jeu.")] public int dureeApresLHistoire = 10;
    public CalendrierMeteo.Sac[] sacs =
    {
        new CalendrierMeteo.Sac { cartes = new[] { Ciel.GrandSoleil, Ciel.GrandSoleil, Ciel.Nuageux, Ciel.Couvert, Ciel.Brume, Ciel.PluieFine, Ciel.Pluie, Ciel.Pluie, Ciel.VentFort }, surprises = new[] { Ciel.Orage, Ciel.Deluge, Ciel.VentFort }, chances = new[] { 0.6f, 0.25f, 0.15f } },
        new CalendrierMeteo.Sac { cartes = new[] { Ciel.GrandSoleil, Ciel.GrandSoleil, Ciel.GrandSoleil, Ciel.GrandSoleil, Ciel.Nuageux, Ciel.Nuageux, Ciel.PluieFine, Ciel.Pluie, Ciel.VentFort }, surprises = new[] { Ciel.Orage, Ciel.VentDeSable, Ciel.Brume }, chances = new[] { 0.4f, 0.4f, 0.2f } },
        new CalendrierMeteo.Sac { cartes = new[] { Ciel.GrandSoleil, Ciel.GrandSoleil, Ciel.GrandSoleil, Ciel.GrandSoleil, Ciel.GrandSoleil, Ciel.Nuageux, Ciel.Canicule, Ciel.Canicule, Ciel.VentDeSable }, surprises = new[] { Ciel.Orage, Ciel.VentFort, Ciel.Brume }, chances = new[] { 0.5f, 0.3f, 0.2f } },
        new CalendrierMeteo.Sac { cartes = new[] { Ciel.GrandSoleil, Ciel.GrandSoleil, Ciel.GrandSoleil, Ciel.Nuageux, Ciel.Nuageux, Ciel.Couvert, Ciel.PluieFine, Ciel.Pluie, Ciel.Orage }, surprises = new[] { Ciel.Deluge, Ciel.VentDeSable, Ciel.VentFort }, chances = new[] { 0.5f, 0.25f, 0.25f } },
    };

    /// <summary>De quoi faire marcher le calendrier.</summary>
    public CalendrierMeteo.Regles Regles()
    {
        var tous = (Ciel[])Enum.GetValues(typeof(Ciel));
        return new CalendrierMeteo.Regles
        {
            sacs = sacs,
            horaires = Array.ConvertAll(tous, c => { var f = FicheMeteo.De(c); return new CalendrierMeteo.Horaire { ciel = c, debutMin = f.debut.x, debutMax = f.debut.y, dureeMin = f.duree.x, dureeMax = f.duree.y, spectaculaire = f.spectaculaire }; }),
        };
    }

    private static ReglagesMeteo parDefaut;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() => parDefaut = null;
    public static ReglagesMeteo ParDefaut
    {
        get
        {
            if (parDefaut == null) parDefaut = Resources.Load<ReglagesMeteo>("Reglages/ReglagesMeteo");
            if (parDefaut == null) { parDefaut = CreateInstance<ReglagesMeteo>(); parDefaut.hideFlags = HideFlags.HideAndDontSave; }
            return parDefaut;
        }
    }
}
