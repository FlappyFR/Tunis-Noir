using System.Collections.Generic;
using UnityEngine;

/// <summary>Une station : un dossier dans Assets/Audio/Radio. Elle avance toute seule, écoutée ou non (voir HorlogeRadio).</summary>
public class StationRadio : ScriptableObject
{
    [Tooltip("Nom affiché.")] public string nom;
    [Tooltip("Décalage par rapport aux autres stations, en secondes.")] public float decalage;
    [Tooltip("Une pause (jingle, voix ou publicité) tous les tant de morceaux.")] [Range(1, 10)] public int pauseTousLes = 3;
    public List<MorceauRadio> musiques = new List<MorceauRadio>();
    public List<MorceauRadio> voix = new List<MorceauRadio>();
    public List<MorceauRadio> publicites = new List<MorceauRadio>();
    public List<MorceauRadio> jingles = new List<MorceauRadio>();

    public string Nom => string.IsNullOrEmpty(nom) ? name : nom;

    /// <summary>Ce qui peut vraiment se jouer. Une station sans aucune musique lisible passe des boucles de test.</summary>
    public List<MorceauRadio> Jouables(List<MorceauRadio> liste)
    {
        var l = new List<MorceauRadio>();
        foreach (var m in liste) if (m != null && m.Jouable) l.Add(m);
        if (l.Count == 0 && ReferenceEquals(liste, musiques)) l.AddRange(BouclesDeTest.Morceaux);
        return l;
    }
}
