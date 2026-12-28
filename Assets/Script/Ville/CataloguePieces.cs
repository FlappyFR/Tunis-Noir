using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Une pièce de la bibliothèque et ses règles (docs/BATIMENTS.md, partie 2).</summary>
[Serializable]
public class PieceArchi
{
    public string nom, categorie, famille; public Mesh maillage; public Vector3 taille; public int triangles;
    [Tooltip("0 : petit, disparaît à 30 m. 1 : normal. 2 : se voit de loin.")] public byte classe;
    [Tooltip("Trouvée sur internet, à remplacer avant la version finale.")] public bool provisoire;
}

/// <summary>Toutes les pièces utilisées par la ville, retrouvées par leur nom.</summary>
[CreateAssetMenu(menuName = "Tunis Noir/Ville/Catalogue de pièces", fileName = "Catalogue")]
public class CataloguePieces : ScriptableObject
{
    public PieceArchi[] pieces = new PieceArchi[0];
    [NonSerialized] private Dictionary<string, PieceArchi> parNom;
    public PieceArchi De(string nom) { if (parNom == null || parNom.Count != pieces.Length) { parNom = new Dictionary<string, PieceArchi>(); foreach (var p in pieces) parNom[p.nom] = p; } return parNom.TryGetValue(nom, out var r) ? r : null; }
    private void OnValidate() => parNom = null;
}
