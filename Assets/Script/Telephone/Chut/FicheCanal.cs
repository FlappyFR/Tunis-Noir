using UnityEngine;

public enum GenreDeCanal { Complot, Arnaque, Louche, Serieux }

/// <summary>Un canal de Chut (docs/TELEPHONE.md, partie 16). À ranger dans Assets/Resources/Telephone/Chut/Canaux.</summary>
[CreateAssetMenu(menuName = "Tunis Noir/Chut/Canal", fileName = "Canal")]
public class FicheCanal : ScriptableObject
{
    [Tooltip("Nom court et unique. Sert aussi à la sauvegarde.")] public string cle = "";
    public string nom = "";
    public GenreDeCanal genre;
    [Tooltip("Pseudo de l'administrateur. Il n'a jamais tort.")] public string admin = "";
    [Tooltip("Code de l'icône Material.")] public string icone = "e000";
    public Color couleur = Color.gray;
    [Tooltip("Ce que le joueur peut inventer. Repris par le canal le lendemain, une fois sur deux.")] public string[] inventions = new string[0];
    [Tooltip("Arnaque : ce que dit le bouton. Vide : on ne peut rien y acheter.")] public string achat = "";
    [Tooltip("Arnaque : prix demandé, en dinars. Jamais plus de 20 % du compte.")] [Min(0)] public int prix;
    [Tooltip("Arnaque : la trace que l'arnaqueur laisse après coup.")] public string trace = "";
}
