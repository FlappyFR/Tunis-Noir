using System.Collections.Generic;
using TunisNoir.Ville;
using UnityEngine;

/// <summary>Quelles familles de pièces vont avec quels styles, et à quel point (docs/BATIMENTS.md, partie 3). Poids 0 : jamais.</summary>
[CreateAssetMenu(menuName = "Tunis Noir/Ville/Dictionnaire des styles", fileName = "Styles")]
public class DictionnaireStyles : ScriptableObject { public List<RegleArchi> regles = new List<RegleArchi>(); }
