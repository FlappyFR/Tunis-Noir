using UnityEngine;

public enum GenreRadio { Musique = 0, Voix = 1, Publicite = 2, Jingle = 3 }

/// <summary>
/// Un son de la radio : musique, voix, publicité ou jingle. La fiche est créée par « Tunis Noir > Radio > Actualiser les stations » ;
/// ce qui est réglé ici à la main n'est jamais effacé par le menu.
/// </summary>
public class MorceauRadio : ScriptableObject
{
    /// <summary>Volume moyen que la correction cherche à atteindre, en dB.</summary>
    public const float VolumeVise = -18f;
    public const float GainMaximum = 2f;

    public AudioClip fichier;
    public GenreRadio genre;
    public string artiste;
    public string titre;
    [Tooltip("Dossier d'origine : une station qui n'a qu'un artiste alterne ses dossiers.")] public string album;
    [Tooltip("À remplacer avant la sortie du jeu. Une version publique refuse de se construire tant qu'il en reste.")] public bool provisoire = true;

    [Header("Volume")]
    [Tooltip("Volume moyen mesuré par le menu, en dB.")] public float volumeMesure = VolumeVise;
    [Tooltip("Le menu ne mesure plus ce volume : la valeur est réglée à la main.")] public bool volumeALaMain;

    [Header("Rythme (facultatif)")]
    [Tooltip("Battements par minute. 0 = inconnu : le conducteur ne bat pas la mesure.")] public float tempo;
    [Tooltip("Moment du premier temps, en secondes.")] public float premierTemps;
    [Tooltip("Le menu n'estime plus le tempo : la valeur est réglée à la main (0 pour ne jamais battre la mesure).")] public bool tempoALaMain;

    // Empreinte du fichier déjà mesuré : le menu ne le mesure pas deux fois
    [HideInInspector] public string mesure;

    /// <summary>Le fichier est là et se lit.</summary>
    public bool Jouable => fichier != null && fichier.length > 0.2f;
    public float Duree => fichier != null ? fichier.length : 0f;
    public float Gain => Mathf.Min(GainPour(volumeMesure), GainMaximum);
    /// <summary>Durée d'un temps, en secondes. 0 = tempo inconnu.</summary>
    public float DureeDuTemps => tempo > 1f ? 60f / tempo : 0f;

    public static float GainPour(float decibels) => Mathf.Pow(10f, (VolumeVise - decibels) / 20f);

    /// <summary>L'artiste principal : « A & B » et « A feat. B » comptent comme A.</summary>
    public string Principal
    {
        get
        {
            if (string.IsNullOrEmpty(artiste)) return "";
            string a = artiste;
            foreach (string s in new[] { " & ", ", ", " feat", " ft", " x " })
            {
                int i = a.IndexOf(s, System.StringComparison.OrdinalIgnoreCase);
                if (i > 0) a = a.Substring(0, i);
            }
            return a.Trim();
        }
    }
}
