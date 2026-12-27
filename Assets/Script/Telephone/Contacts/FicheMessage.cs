using System;
using UnityEngine;

/// <summary>Pourquoi ce message part.</summary>
public enum OrigineDuMessage
{
    /// <summary>Une mission le demande : Messagerie.Envoyer.</summary>
    Histoire,
    /// <summary>La vie du contact : part de lui-même quand sa condition est vraie.</summary>
    Vie,
    /// <summary>Quelque chose se passe en ville : Messagerie.Evenement.</summary>
    Ville,
    /// <summary>Le joueur a fait quelque chose, et cela s'est su.</summary>
    Acte,
    /// <summary>Le joueur écrit le premier : ses réponses lui sont proposées quand rien d'autre n'attend.</summary>
    Joueur,
    /// <summary>N'arrive qu'à la suite d'un autre message.</summary>
    Suite
}

/// <summary>
/// Un message, ses réponses et leur suite. Une fiche dans Assets/Resources/Telephone/Messages suffit : aucun code à écrire.
/// Mots remplacés dans les textes : {quartier}, {jour} (« hier », « tout à l'heure »), {lieu} (donné par l'événement).
/// </summary>
[CreateAssetMenu(menuName = "Tunis Noir/Téléphone/Message", fileName = "Message", order = 42)]
public class FicheMessage : ScriptableObject
{
    [Serializable]
    public class Condition
    {
        [Tooltip("Pas avant ce jour de jeu.")] public int jourMinimum;
        [Tooltip("Heures où il peut partir.")] [Range(0f, 24f)] public float aPartirDe = 9f;
        [Range(0f, 24f)] public float jusqua = 22f;
        [Range(0f, 100f)] public float relationMinimum;
        [Range(0f, 100f)] public float relationMaximum = 100f;
        [Tooltip("Seulement après cet autre message.")] public FicheMessage apres;
        [Tooltip("Ville : nom de l'événement, comme « avenue bloquée ».")] public string evenement = "";
        [Tooltip("Acte : gravité minimale de ce que le joueur a fait.")] public int gravite = 1;
        [Tooltip("Acte : une bonne action (soigner, laisser partir) au lieu d'une mauvaise.")] public bool bonneAction;
        [Tooltip("Une seule fois dans la partie.")] public bool uneSeuleFois = true;
        [Tooltip("Sinon, jours de jeu avant de pouvoir revenir.")] public int joursDeRepos = 4;
    }

    [Serializable]
    public class Bulle
    {
        [Tooltip("Dans un groupe : qui parle. Vide : le contact.")] public FicheContact auteur;
        [TextArea(1, 4)] public string texte = "";
    }

    [Serializable]
    public class Reponse
    {
        [TextArea(1, 3)] public string texte = "";
        [Tooltip("Ce que cette réponse change dans la relation.")] public float relation;
        public FicheMessage suite;
    }

    [Tooltip("Nom court et unique. Sert aussi à la sauvegarde.")] public string cle = "";
    public FicheContact contact;
    public OrigineDuMessage origine = OrigineDuMessage.Suite;
    public Condition condition = new Condition();
    [Tooltip("Temps avant qu'il commence à écrire, en minutes de jeu.")] public float delai = 1f;
    [Tooltip("Une bulle après l'autre.")] public Bulle[] bulles = new Bulle[0];
    [Tooltip("2 ou 3. Aucune : le joueur n'a rien à répondre.")] public Reponse[] reponses = new Reponse[0];
    [Tooltip("Sans réponses : ce qui vient ensuite.")] public FicheMessage suite;

    [Header("S'il ne répond jamais")]
    [Tooltip("Heures de jeu avant de considérer que son silence est une réponse.")] public float patience = 6f;
    public float relationDuSilence = -2f;
    public FicheMessage suiteDuSilence;
}
