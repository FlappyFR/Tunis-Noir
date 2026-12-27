using UnityEngine;

/// <summary>
/// Quelqu'un dans le répertoire du joueur, ou un groupe. Une fiche dans Assets/Resources/Telephone/Contacts suffit pour l'ajouter.
/// Pour le relier à une vraie personne de la ville : poser PersonneDuRepertoire sur elle.
/// </summary>
[CreateAssetMenu(menuName = "Tunis Noir/Téléphone/Contact", fileName = "Contact", order = 41)]
public class FicheContact : ScriptableObject
{
    [Tooltip("Nom court et unique, sans espace. Sert aussi à la sauvegarde.")] public string cle = "";
    public string nom = "";
    public string numero = "";
    [Tooltip("Vide : une pastille de couleur avec son initiale.")] public Texture photo;
    public Color couleur = new Color(0.35f, 0.42f, 0.5f);
    [Tooltip("Numéro de la sonnerie qui l'annonce. -1 : celle des réglages.")] public int sonnerie = -1;
    [Tooltip("Dans le répertoire dès le début de la partie.")] public bool connuAuDebut = true;
    [Tooltip("Service d'urgence : répond jour et nuit.")] public bool secours;

    [Header("Groupe (vide = une seule personne)")]
    [Tooltip("Jusqu'à 5 personnes, plus le joueur.")] public FicheContact[] membres = new FicheContact[0];

    [Header("Sa vie")]
    [Tooltip("0 : il le déteste. 100 : comme un frère.")] [Range(0f, 100f)] public float relation = 60f;
    [Range(0f, 24f)] public float seLeve = 7f;
    [Range(0f, 24f)] public float seCouche = 23.5f;
    [Tooltip("Heures de travail. Égales : il ne travaille pas.")] [Range(0f, 24f)] public float travailleDe = 9f;
    [Range(0f, 24f)] public float travailleA = 17f;
    public JoursDeSemaine joursDeTravail = JoursDeSemaine.Lundi | JoursDeSemaine.Mardi | JoursDeSemaine.Mercredi | JoursDeSemaine.Jeudi | JoursDeSemaine.Vendredi;

    [Header("Ce qu'il répond")]
    public string[] recoitUnePhoto = { "Pas mal", "C'est où ?" };
    public string[] recoitUnLieu = { "D'accord, je vois", "Ok" };

    public bool Groupe => membres != null && membres.Length > 0;
    public string Initiale => string.IsNullOrEmpty(nom) ? "?" : nom.Substring(0, 1).ToUpperInvariant();
}
