using UnityEngine;

/// <summary>Une phrase de l'horoscope (docs/TELEPHONE.md, partie 15). À ranger dans Assets/Resources/Telephone/Horoscope.</summary>
[CreateAssetMenu(menuName = "Tunis Noir/Prédiction d'horoscope", fileName = "Prediction")]
public class FichePrediction : ScriptableObject
{
    [Tooltip("Nom court et unique. Sert aussi à la sauvegarde.")] public string cle = "";
    [TextArea] public string texte = "";
    [Tooltip("Facultatif : un objet posé dans la rue ce jour-là, hors de la vue du joueur (20 % des jours).")] public GameObject clinDOeil;
    [Tooltip("Facultatif : la petite scène qui arrive vraiment (10 % des jours). Son nom, connu de ScenesDHoroscope. Vide : rien n'est encore écrit.")] public string scene = "";
}
