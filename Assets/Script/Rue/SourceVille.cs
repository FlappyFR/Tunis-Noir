using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Un son de la ville posé dans le décor : café, souk, chantier, mer... avec sa portée, ses heures, ses jours et l'effet de la météo.
/// Il ne joue que si VitreEtVille l'a retenu : 8 au maximum autour du joueur. Modèles prêts à poser : Assets/Environment/SonsDeVille.
/// </summary>
[DisallowMultipleComponent]
public class SourceVille : MonoBehaviour
{
    [SerializeField] private AudioClip son;
    [Tooltip("On ne l'entend plus au-delà (m).")] [SerializeField] private float portee = 30f;
    [Tooltip("À plein volume jusque-là (m).")] [SerializeField] private float pres = 3f;
    [Range(0f, 1f)] [SerializeField] private float volume = 0.8f;

    [Header("Quand")]
    [Tooltip("De x à y heures. Vide : toute la journée. De 22 à 2 passe minuit.")] [SerializeField] private Vector2[] heures = new Vector2[0];
    [SerializeField] private JoursDeSemaine jours = JoursDeSemaine.Tous;
    [Tooltip("Aux cinq prières : l'enregistrement est lu une fois, depuis l'heure exacte.")] [SerializeField] private bool prieres;
    [Tooltip("Chance qu'il se passe quelque chose, tirée à chaque quart d'heure de jeu. 1 = toujours.")] [Range(0f, 1f)] [SerializeField] private float chance = 1f;
    [Tooltip("Volume les soirs de match.")] [SerializeField] private float soirDeMatch = 1f;

    [Header("Météo")]
    [Tooltip("Ce qu'il en reste sous la pluie. 0 : tout le monde est rentré.")] [Range(0f, 1f)] [SerializeField] private float sousLaPluie = 1f;
    [Tooltip("Plus fort quand la mer est forte.")] [SerializeField] private bool suitLaMer;

    private static readonly List<SourceVille> toutes = new List<SourceVille>();
    public static IReadOnlyList<SourceVille> Toutes => toutes;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() => toutes.Clear();

    private const float Fondu = 1.5f;
    private AudioSource haut;
    private AudioLowPassFilter filtre;
    private float niveau;

    public float Portee => portee;
    public AudioClip Son => son;
    /// <summary>Volume réel du haut-parleur en ce moment, avant la distance.</summary>
    public float Volume => haut != null && haut.isPlaying ? haut.volume : 0f;
    public float Frequence => filtre != null ? filtre.cutoffFrequency : 22000f;
    /// <summary>Choisie parmi les plus proches.</summary>
    public bool Retenue { get; internal set; }
    public bool Joue => haut != null && haut.isPlaying;

    private void OnEnable() => toutes.Add(this);
    private void OnDisable() { toutes.Remove(this); niveau = 0f; Retenue = false; if (haut != null) haut.Stop(); }

    /// <summary>Pour en créer une par code (éditeur, essais).</summary>
    public void Regler(AudioClip son, float portee, float volume, Vector2[] heures, float pres = 3f)
    {
        (this.son, this.portee, this.volume, this.heures, this.pres) = (son, portee, volume, heures ?? new Vector2[0], pres);
        if (haut != null) { Destroy(haut.gameObject); haut = null; filtre = null; }
    }

    /// <summary>Force à cette heure, de 0 (rien) à 1 et plus (soir de match), sans compter la distance.</summary>
    public float Force(int jour, float heure, Ciel ciel, Mer mer)
    {
        if (son == null || (jours & CreneauMission.Du(jour)) == 0) return 0f;
        if (prieres) return DepuisLaPriere(jour, heure) >= 0f ? 1f : 0f;
        if (heures.Length > 0)
        {
            bool ouvert = false;
            foreach (var h in heures) ouvert |= h.x <= h.y ? heure >= h.x && heure < h.y : heure >= h.x || heure < h.y;
            if (!ouvert) return 0f;
        }
        if (chance < 1f && Hasard.De("ville " + name, jour, Mathf.FloorToInt(heure * 4f)) >= chance) return 0f;
        float f = 1f;
        if (sousLaPluie < 1f) f *= Mathf.Lerp(1f, sousLaPluie, EtatMeteo.Passage(0.5f, 6f, FicheMeteo.De(ciel).pluie));
        if (ciel == Ciel.Neige) f *= 0.6f; // la neige avale la ville
        if (suitLaMer) f *= 0.55f + 0.15f * (int)mer;
        if (soirDeMatch != 1f && SoirDeMatch(jour, heure)) f *= soirDeMatch;
        return f;
    }

    /// <summary>Le dimanche et le mercredi soir. Provisoire : il n'y a pas encore de calendrier de matchs.</summary>
    public static bool SoirDeMatch(int jour, float heure) => heure is >= 19f and < 23f && (CreneauMission.Du(jour) & (JoursDeSemaine.Dimanche | JoursDeSemaine.Mercredi)) != 0;

    // Aube, midi, après-midi, coucher du soleil, nuit : heures approchées de Tunis, par saison
    private static readonly float[][] heuresDePriere =
    {
        new[] { 6f, 12.4f, 15f, 17.3f, 18.8f }, new[] { 4.7f, 12.4f, 15.8f, 18.7f, 20.2f }, new[] { 3.6f, 12.5f, 16.2f, 19.6f, 21.2f }, new[] { 5.2f, 12.2f, 15.3f, 17.9f, 19.3f },
    };
    public static float[] Prieres(int jour) => heuresDePriere[(int)Calendrier.SaisonDe(jour)];

    // Secondes réelles depuis le début de l'appel, ou -1
    private float DepuisLaPriere(int jour, float heure)
    {
        foreach (float p in Prieres(jour)) { float t = (heure - p) * 150f; if (t >= 0f && t < son.length) return t; }
        return -1f;
    }

    /// <summary>À chaque image. presence : ce que la voiture laisse entrer ; frequence : rien au-dessus.</summary>
    internal void Entendre(float force, float presence, float frequence, float dt)
    {
        niveau = Mathf.MoveTowards(niveau, Retenue ? force : 0f, dt / Fondu);
        if (niveau <= 0f) { if (haut != null && haut.isPlaying) haut.Stop(); return; }
        if (haut == null)
        {
            haut = SonsDuJeu.Boucle(transform, Vector3.zero, son, pres, portee, "Son " + name);
            haut.priority = 170; // les voix, les chocs et les moteurs passent avant
            filtre = haut.gameObject.AddComponent<AudioLowPassFilter>();
            haut.loop = !prieres;
        }
        haut.volume = Mathf.Clamp01(volume * niveau * presence);
        filtre.cutoffFrequency = frequence;
        if (haut.isPlaying) return;
        float debut = prieres ? DepuisLaPriere(HeureJeu.Jour, HeureJeu.Heure) : Random.value * son.length;
        if (debut < 0f) return;
        haut.Play();
        haut.time = Mathf.Min(debut, son.length - 0.05f);
    }

    private void OnDrawGizmosSelected() { Gizmos.color = new Color(1f, 0.8f, 0.3f, 0.7f); Gizmos.DrawWireSphere(transform.position, portee); }
}
