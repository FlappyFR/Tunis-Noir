using System;
using System.Collections.Generic;
using UnityEngine;

public enum Feu { Croisement, Brouillard, Position, Stop, Recul, Clignotant }

/// <summary>Où sont les lampes d'un modèle de voiture. Créée par le menu « Tunis Noir/Voiture/Préparer les feux ».</summary>
[CreateAssetMenu(menuName = "Tunis Noir/Feux d'une voiture", fileName = "Feux", order = 36)]
public class FicheFeux : ScriptableObject
{
    [Serializable]
    public class Zone
    {
        public Feu feu;
        [Tooltip("-1 = gauche, 1 = droite.")] public int cote = 1;
        public bool avant;
        [Tooltip("Milieu de la lampe, dans le repère de la voiture.")] public Vector3 centre;
        [Tooltip("Demi-taille.")] public Vector3 demi = new Vector3(0.05f, 0.05f, 0.05f);
        [Tooltip("Vitre à éclairer à cet endroit. Vide : le modèle a déjà une matière pour cette lampe.")] public string vitre;
    }
    public List<Zone> zones = new List<Zone>();
}
