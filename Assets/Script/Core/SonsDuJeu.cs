using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Joue les sons courts du monde (tirs, impacts, douilles...). Chaque son a son propre haut-parleur : sa hauteur
/// ne change pas celle des sons déjà en cours. Un nombre limité de haut-parleurs est réutilisé.
/// </summary>
[AddComponentMenu("")] // créé tout seul
public class SonsDuJeu : MonoBehaviour
{
    private const int Maximum = 24;

    private class Voix
    {
        public AudioSource source;
        public Transform suivi;
        public float debut;
    }

    private static SonsDuJeu instance;
    private readonly List<Voix> voix = new List<Voix>();

    /// <summary>Nombre de sons joués et dernier son (tests).</summary>
    public static int NombreJoues { get; private set; }
    public static AudioSource Derniere { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() // le projet ne recharge pas les scripts en entrant en Play
    {
        instance = null;
        Derniere = null;
        NombreJoues = 0;
    }

    /// <summary>
    /// Joue un son à cet endroit. pres : distance (m) en dessous de laquelle il est à plein volume ;
    /// portee : distance où on ne l'entend plus. suivi : objet que le son accompagne (l'arme en main), ou null.
    /// hauteur : multiplie la hauteur du son (la voix d'une personne).
    /// </summary>
    public static void Jouer(SonVarie son, Vector3 position, float pres, float portee, float volume = 1f, Transform suivi = null, float hauteur = 1f, RangSon rang = RangSon.Autres)
    {
        if (!Application.isPlaying || son == null || volume <= 0f || !son.Choisir(out var fichier, out float force, out float ton)) return;
        if (instance == null) instance = new GameObject("Sons du jeu").AddComponent<SonsDuJeu>();
        var v = instance.VoixLibre();
        v.suivi = suivi;
        v.debut = Time.unscaledTime;
        var s = v.source;
        s.transform.position = position;
        s.clip = fichier;
        s.volume = Mathf.Clamp01(force * volume);
        s.pitch = ton * hauteur;
        s.minDistance = pres;
        s.maxDistance = Mathf.Max(pres + 0.1f, portee);
        s.priority = portee > 100f ? 64 : 160; // un tir passe avant une douille
        Mixage.Ranger(s, rang);
        s.SetCustomCurve(AudioSourceCurveType.CustomRolloff, Attenuation(pres / s.maxDistance));
        s.Play();
        Derniere = s;
        NombreJoues++;
    }

    // Comme dans la réalité (deux fois plus loin = deux fois moins fort), mais vraiment silencieux au bout de la portée
    private static readonly Dictionary<int, AnimationCurve> courbes = new Dictionary<int, AnimationCurve>();
    /// <summary>Prépare un haut-parleur qui tourne en boucle (moteur, klaxon...) avec la même atténuation que les autres sons.</summary>
    public static AudioSource Boucle(Transform parent, Vector3 place, AudioClip fichier, float pres, float portee, string nom, RangSon rang = RangSon.Autres)
    {
        var objet = new GameObject(nom);
        objet.transform.SetParent(parent, false);
        objet.transform.localPosition = place;
        var s = objet.AddComponent<AudioSource>();
        s.playOnAwake = false;
        s.clip = fichier;
        s.loop = true;
        s.spatialBlend = 1f;
        s.dopplerLevel = 0f;
        s.spread = 40f;
        Mixage.Ranger(s, rang);
        s.minDistance = pres;
        s.maxDistance = portee;
        s.rolloffMode = AudioRolloffMode.Custom;
        s.SetCustomCurve(AudioSourceCurveType.CustomRolloff, Attenuation(pres / portee));
        return s;
    }

    private static AnimationCurve Attenuation(float debut)
    {
        int cle = Mathf.RoundToInt(debut * 1000f);
        if (courbes.TryGetValue(cle, out var courbe)) return courbe;
        const int points = 24;
        var cles = new Keyframe[points + 1];
        debut = Mathf.Clamp(debut, 0.001f, 0.9f);
        for (int i = 0; i <= points; i++)
        {
            float d = debut * Mathf.Pow(1f / debut, i / (float)points);
            cles[i] = new Keyframe(d, i == points ? 0f : debut / d * (1f - Mathf.SmoothStep(0f, 1f, (d - 0.6f) / 0.4f)));
        }
        courbe = new AnimationCurve(cles);
        for (int i = 0; i <= points; i++) courbe.SmoothTangents(i, 0f);
        return courbes[cle] = courbe;
    }

    private Voix VoixLibre()
    {
        Voix ancienne = null;
        foreach (var v in voix)
        {
            if (!v.source.isPlaying) return v;
            if (ancienne == null || v.debut < ancienne.debut) ancienne = v;
        }
        if (voix.Count >= Maximum) { ancienne.source.Stop(); return ancienne; }

        var objet = new GameObject("Son " + (voix.Count + 1));
        objet.transform.SetParent(transform, false);
        var source = objet.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 1f;
        source.dopplerLevel = 0f;
        source.spread = 25f;
        source.rolloffMode = AudioRolloffMode.Custom;
        var nouvelle = new Voix { source = source };
        voix.Add(nouvelle);
        return nouvelle;
    }

    private void LateUpdate()
    {
        foreach (var v in voix)
            if (v.suivi != null && v.source.isPlaying) v.source.transform.position = v.suivi.position;
    }
}
