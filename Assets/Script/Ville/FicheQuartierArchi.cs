using System.Collections.Generic;
using TunisNoir.Ville;
using UnityEngine;

/// <summary>Le caractère d'un quartier : styles, hauteurs, état, couleurs. Des hypothèses, à corriger avec les photos de l'équipe (docs/BATIMENTS.md, partie 6).</summary>
[CreateAssetMenu(menuName = "Tunis Noir/Ville/Quartier (architecture)", fileName = "Quartier")]
public class FicheQuartierArchi : ScriptableObject
{
    [Tooltip("L'ordre compte : une avenue passe avant le quartier qu'elle traverse.")] public int ordre;
    public QuartierArchi donnees = new QuartierArchi();
}
