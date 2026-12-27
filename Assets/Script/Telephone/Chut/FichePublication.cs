using System;
using UnityEngine;

/// <summary>Une publication d'un canal de Chut. À ranger dans Assets/Resources/Telephone/Chut/Publications.</summary>
[CreateAssetMenu(menuName = "Tunis Noir/Chut/Publication", fileName = "Publication")]
public class FichePublication : ScriptableObject
{
    public FicheCanal canal;
    [TextArea] public string texte = "";
    [Tooltip("Facultatif : le point de départ d'une mission, plus tard.")] public AmorceMission amorce = new AmorceMission();
}

/// <summary>Le point de départ d'une mission à venir. « Ça m'intéresse » est enregistré, et rien d'autre ne se passe (voir CanauxDeChut.Interesse).</summary>
[Serializable]
public class AmorceMission
{
    [Tooltip("Vide : pas d'amorce.")] public string cle = "";
    [Tooltip("Pour nous : ce qui pourrait suivre. Jamais montré au joueur.")] [TextArea] public string suite = "";
}
