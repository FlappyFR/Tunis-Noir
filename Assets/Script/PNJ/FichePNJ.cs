using UnityEngine;

/// <summary>Genre de personne : donne une solidité et un poids de départ quand la fiche ne dit rien.</summary>
public enum TypeDePersonne { Adulte, PersonneAgee, Adolescent, Employe, EnForme, Travailleur }

/// <summary>Son travail, quand il compte : certains sortent par tous les temps (docs/METEO.md, partie 3).</summary>
public enum Metier { Aucun, Livreur, Taxi, Policier, Secours, Pecheur, Docker, Macon }

/// <summary>Sa place dans une bande.</summary>
public enum RangDeBande { HommeDeMain, Garde, Lieutenant, Chef }

/// <summary>
/// Qui est cette personne : courage, tempérament, solidité, poids, et un nombre personnel qui choisit ses petites habitudes.
/// Version minimale (docs/REACTIONS_AUX_BALLES.md, partie 1) : une vraie fiche pourra la remplacer sans toucher au reste.
/// Une valeur négative est choisie toute seule d'après le nombre personnel, donc toujours la même pour la même personne.
/// </summary>
[DisallowMultipleComponent]
public class FichePNJ : MonoBehaviour
{
    [Tooltip("De 0 (peureux) à 1 (n'a peur de rien). Négatif = choisi tout seul.")] [Range(-1f, 1f)] [SerializeField] private float courage = -1f;
    [Tooltip("De 0 (calme) à 1 (sanguin). Négatif = choisi tout seul.")] [Range(-1f, 1f)] [SerializeField] private float temperament = -1f;
    [Tooltip("De 0 (fragile) à 1 (très solide). Négatif = selon le genre de personne.")] [Range(-1f, 1f)] [SerializeField] private float solidite = -1f;
    [Tooltip("En kilos. 0 = selon le genre de personne.")] [Range(0f, 150f)] [SerializeField] private float poids = 0f;
    [SerializeField] private TypeDePersonne genre = TypeDePersonne.Adulte;
    [Tooltip("Chef de bande : il ne se rend pas facilement.")] [SerializeField] private bool chef = false;
    [Tooltip("Même numéro = même bande : ils se soucient les uns des autres. 0 = aucune.")] [SerializeField] private int bande = 0;
    [Tooltip("Les gardes et les lieutenants se préparent à la manière du joueur, pas les hommes de main.")] [SerializeField] private RangDeBande rang = RangDeBande.HommeDeMain;
    [Tooltip("Il fait partie de la police.")] [SerializeField] private bool policier = false;
    [Tooltip("Un enfant n'est jamais une cible : les balles ne le touchent pas.")] [SerializeField] private bool enfant = false;
    [Tooltip("Obligé ou habitué à sortir par mauvais temps.")] [SerializeField] private Metier metier = Metier.Aucun;
    [Tooltip("Il a un enfant avec lui : il rentre dès que le temps devient dangereux.")] [SerializeField] private bool avecEnfant = false;
    [Tooltip("Fixé une fois pour toutes. 0 = d'après le nom de l'objet.")] [SerializeField] private int nombrePersonnel = 0;

    public float Courage => courage >= 0f ? courage : Mathf.Clamp01(0.42f + (Hasard(1) + Hasard(2) - 1f) * 0.42f);
    /// <summary>La canicule rend tout le monde plus nerveux (docs/METEO.md, partie 2).</summary>
    public float Temperament => Mathf.Clamp01((temperament >= 0f ? temperament : Hasard(3)) + CaniculeMeteo.Nerfs);
    public float Solidite => solidite >= 0f ? solidite : genre switch
    {
        TypeDePersonne.PersonneAgee => 0.2f, TypeDePersonne.Adolescent or TypeDePersonne.Employe => Mathf.Lerp(0.3f, 0.4f, Hasard(4)), TypeDePersonne.EnForme => Mathf.Lerp(0.5f, 0.6f, Hasard(4)),
        TypeDePersonne.Travailleur => Mathf.Lerp(0.8f, 0.9f, Hasard(4)), _ => Mathf.Lerp(0.4f, 0.55f, Hasard(4)),
    };
    public float Poids => poids > 0f ? Mathf.Clamp(poids, 45f, 120f) : genre switch
    {
        TypeDePersonne.Adolescent => Mathf.Lerp(50f, 65f, Hasard(5)), TypeDePersonne.PersonneAgee => Mathf.Lerp(58f, 80f, Hasard(5)), TypeDePersonne.Travailleur => Mathf.Lerp(80f, 100f, Hasard(5)), _ => Mathf.Lerp(62f, 92f, Hasard(5)),
    };
    public bool Chef => chef || rang == RangDeBande.Chef;
    public RangDeBande Rang { get => chef ? RangDeBande.Chef : rang; set => rang = value; }
    public bool Enfant => enfant;
    public TypeDePersonne Genre { get => genre; set => genre = value; }
    public Metier Metier { get => metier; set => metier = value; }
    public bool AvecEnfant { get => avecEnfant; set => avecEnfant = value; }
    public bool Policier { get => policier; set => policier = value; }
    public int Bande { get => bande; set => bande = value; }
    public int NombrePersonnel { get { if (nombrePersonnel == 0) nombrePersonnel = Empreinte(name); return nombrePersonnel; } set => nombrePersonnel = value; }

    /// <summary>Fixe la personne d'un coup (essais, apparition).</summary>
    public void Definir(float courage, float temperament, float solidite, float poids, int nombre = 0, bool chef = false) =>
        (this.courage, this.temperament, this.solidite, this.poids, nombrePersonnel, this.chef) = (courage, temperament, solidite, poids, nombre, chef);

    /// <summary>Toujours la même valeur entre 0 et 1 pour cette personne et cette question.</summary>
    public float Hasard(int question)
    {
        unchecked
        {
            uint h = (uint)NombrePersonnel * 2654435761u ^ (uint)(question * 374761393);
            h = (h ^ (h >> 15)) * 2246822519u;
            h = (h ^ (h >> 13)) * 3266489917u;
            h ^= h >> 16;
            return (h & 0xFFFFFF) / 16777216f;
        }
    }

    // Même nom, même nombre, à chaque partie (string.GetHashCode n'est pas garanti d'une version à l'autre)
    private static int Empreinte(string s)
    {
        unchecked
        {
            int h = 17;
            foreach (char c in s) h = h * 31 + c;
            return h == 0 ? 1 : h;
        }
    }

    /// <summary>La fiche de cette personne, créée si elle n'en a pas.</summary>
    public static FichePNJ De(GameObject qui) => qui.TryGetComponent<FichePNJ>(out var f) ? f : qui.AddComponent<FichePNJ>();
}
