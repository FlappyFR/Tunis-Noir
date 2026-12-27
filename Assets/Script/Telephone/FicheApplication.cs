using UnityEngine;

/// <summary>
/// Une application du téléphone (docs/TELEPHONE.md). En ajouter une : cette fiche dans Assets/Resources/Telephone/Applications,
/// et une classe qui hérite d'ApplicationTelephone. Rien d'autre à modifier.
/// </summary>
[CreateAssetMenu(menuName = "Tunis Noir/Téléphone/Application", fileName = "Application", order = 40)]
public class FicheApplication : ScriptableObject
{
    [Tooltip("Nom court et unique, sans espace. Sert aussi à la sauvegarde.")] public string cle = "";
    public string nom = "";
    [Tooltip("Caractère de la police d'icônes (Material Icons Round), en hexadécimal.")] public string icone = "e5c3";
    public Color couleur = new Color(0.2f, 0.3f, 0.4f);
    [Tooltip("Classe de son écran.")] public string ecran = "";
    [Tooltip("Reste en bas de l'accueil.")] public bool fixe;
    [Tooltip("Utilisable en conduisant, au-dessus de 10 km/h.")] public bool enConduisant;
    [Tooltip("A besoin du réseau.")] public bool reseau;
    [Tooltip("Place sur l'accueil.")] public int ordre;

    public string Icone => int.TryParse(icone, System.Globalization.NumberStyles.HexNumber, null, out int c) ? ((char)c).ToString() : "";
}
