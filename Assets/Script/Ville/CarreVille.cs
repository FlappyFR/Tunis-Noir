using System;
using TunisNoir.Ville;
using UnityEngine;

/// <summary>Un carré de 100 m prêt à être affiché. Fabriqué à l'import à partir des fiches : on peut l'effacer, il se refait à l'identique (docs/BATIMENTS.md, partie 16).</summary>
public class CarreVille : ScriptableObject
{
    public const float Cote = 100f;
    public Vector2Int carre;
    [Tooltip("Le sol de ce carré, en un seul dessin.")] public Mesh sol;
    [Tooltip("Une collision par genre de sol : route, trottoir, plage…")] public SolDuCarre[] sols = new SolDuCarre[0];
    public BatimentDuCarre[] batiments = new BatimentDuCarre[0];
    [HideInInspector] public PiecePosee[] pieces = new PiecePosee[0];
    [Tooltip("Les noms des pièces utilisées ici.")] public string[] modeles = new string[0];
    /// <summary>Côté d'un carré, en cases de CarteFlaques.</summary>
    public const int Cases = 200;
    [Tooltip("Les creux de la route, tous les 50 cm, en quarts de millimètre. Vide s'il n'y en a pas.")] [HideInInspector] public byte[] creux = new byte[0];
    [Tooltip("Hauteur de l'eau pleine dans ces creux, en millimètres.")] [HideInInspector] public ushort[] niveaux = new ushort[0];
    public Vector3 Origine => new Vector3(carre.x * Cote, 0f, carre.y * Cote);
    public static Vector2Int De(Vector3 p) => new Vector2Int(Mathf.FloorToInt(p.x / Cote), Mathf.FloorToInt(p.z / Cote));
    public static string Nom(Vector2Int c) => $"carre_{c.x}_{c.y}";
}
[Serializable] public struct SolDuCarre { public string genre; public Mesh collision; }

[Serializable]
public class BatimentDuCarre
{
    public long id; public string adresse, quartier, nature, metier, ouverture, etat; [Tooltip("Ce que c'est : banque, école, immeuble…")] public string genre; public string forme; public OrigineLieu origine; [Tooltip("Tous les lieux qu'il contient.")] public string[] lieux; public bool bloc; public Bounds boite; [Tooltip("Teinte, usure, saleté, variante et décalage : 32 bits pour le shader.")] public uint valeur;
    [Tooltip("0 à 40 m, avec les pièces.")] public Mesh murs, vitres; [Tooltip("40 à 150 m.")] public Mesh simple, simpleVitres; [Tooltip("150 à 400 m.")] public Mesh volume; public Mesh collision;
    public int premierePiece, pieces;
}

/// <summary>Une pièce de la bibliothèque, posée. Toutes les fenêtres identiques de la ville partagent le même maillage.</summary>
[Serializable]
public struct PiecePosee
{
    public ushort modele; [Tooltip("0 : petit, disparaît à 30 m. 1 : normal, 44 m. 2 : se voit de loin, 90 m.")] public byte classe; public Vector3 p; public float angle, longueur; public uint valeur;
}
