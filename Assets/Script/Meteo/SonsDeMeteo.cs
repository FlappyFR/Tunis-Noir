using UnityEngine;

/// <summary>Les fichiers de son de la météo. Remplis par « Tunis Noir → Météo → Créer les fiches qui manquent » : chaque champ porte le nom de son fichier dans Assets/Audio/Meteo. Provenance : docs/SONS.md.</summary>
public class SonsDeMeteo : ScriptableObject
{
    [Header("Pluie, en boucle")]
    public AudioClip Pluie_air;
    public AudioClip Pluie_sol, Pluie_tole, Pluie_bache, Pluie_eau;
    [Tooltip("Sur le toit de la voiture, entendue dedans.")] public AudioClip Pluie_toit;
    [Tooltip("Sur les vitres, à l'intérieur d'une maison.")] public AudioClip Pluie_vitre;
    public AudioClip Grele;
    [Tooltip("Le chuintement des pneus sur l'eau.")] public AudioClip Pneu_eau;
    public SonVarie gerbe = new SonVarie { variation = 0.12f };
    [Header("Vent, sable, chaleur, en boucle")]
    [Tooltip("Dans une ruelle : le vent siffle.")] public AudioClip Sifflement;
    [Tooltip("Un volet qui tape.")] public SonVarie volet = new SonVarie { variation = 0.12f };
    [Tooltip("Une enseigne ou une branche qui va céder.")] public SonVarie grincement = new SonVarie { variation = 0.1f };
    [Tooltip("Une poubelle qui roule au loin.")] public SonVarie poubelle = new SonVarie { variation = 0.1f };
    [Tooltip("Les balais sur une vitre sèche et sableuse.")] public SonVarie balaiSec = new SonVarie { variation = 0.1f };
    [Tooltip("Le rideau de fer d'une boutique.")] public SonVarie rideau = new SonVarie { variation = 0.06f };
    public AudioClip Vent_ville;
    public AudioClip Sable, Cigales;
    [Header("Tonnerre")]
    public SonVarie tonnerreProche = new SonVarie { variation = 0.08f };
    public SonVarie tonnerreLoin = new SonVarie { variation = 0.1f };
    [Header("Neige")]
    public SonVarie pasDansLaNeige = new SonVarie { variation = 0.12f };

    private static SonsDeMeteo parDefaut;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() => parDefaut = null;
    public static SonsDeMeteo ParDefaut
    {
        get
        {
            if (parDefaut == null) parDefaut = Resources.Load<SonsDeMeteo>("Reglages/SonsDeMeteo");
            if (parDefaut == null) { parDefaut = CreateInstance<SonsDeMeteo>(); parDefaut.hideFlags = HideFlags.HideAndDontSave; }
            return parDefaut;
        }
    }
}
