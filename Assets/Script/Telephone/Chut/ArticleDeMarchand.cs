using UnityEngine;

/// <summary>Ce qu'un marchand de Chut peut avoir, sous un nom de code (docs/TELEPHONE.md, partie 16). À ranger dans Assets/Resources/Telephone/Chut/Articles.</summary>
[CreateAssetMenu(menuName = "Tunis Noir/Chut/Article de marchand", fileName = "Article")]
public class ArticleDeMarchand : ScriptableObject
{
    [Tooltip("Nom court et unique. Sert aussi à la sauvegarde.")] public string cle = "";
    [Tooltip("Ce qu'écrit le marchand.")] public string nomDeCode = "";
    [Tooltip("À partir de quel palier il le propose.")] public Palier palier;
    [Tooltip("Prix provisoire, en dinars.")] [Min(1)] public int prix = 500;
    [Tooltip("L'arme donnée. Vide et sans munitions : pas encore dans le jeu, jamais proposé.")] public FicheArme arme;
    [Tooltip("Des balles, avec l'arme ou pour celle que porte le joueur.")] [Min(0)] public int munitions;
    /// <summary>Il y a vraiment quelque chose à donner.</summary>
    public bool Existe => arme != null || munitions > 0;
}

/// <summary>Les paliers du guide des armes.</summary>
public enum Palier { Debutant, Connu, Respecte, Associe }
