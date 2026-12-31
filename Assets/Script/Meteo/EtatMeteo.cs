using System;
using UnityEngine;

/// <summary>
/// Le nom d'un temps, du plus sec au plus mouillé, puis ceux qui sont à part. Pour l'afficher ou le raconter seulement :
/// un système qui réagit au temps lit les valeurs de EtatMeteo, jamais ce nom.
/// </summary>
public enum Ciel { Canicule, GrandSoleil, Nuageux, Couvert, PluieFine, Pluie, Orage, Deluge, Brume, VentFort, VentDeSable, Neige }

/// <summary>Le temps qu'il fait à un instant (docs/METEO.md, partie 1). Toutes les valeurs glissent de l'une à l'autre, rien ne saute.</summary>
[Serializable]
public struct EtatMeteo
{
    /// <summary>Le nom du moment, pour l'affichage.</summary>
    public Ciel ciel;
    /// <summary>Le temps qu'on quitte, celui qui arrive, et où en est le passage, de 0 à 1. Le ciel seul s'en sert : ses nuages arrivent du côté du vent.</summary>
    public Ciel de, vers;
    public float passage;
    /// <summary>0 à 100 %.</summary>
    public float nuages;
    /// <summary>Millimètres par heure. La neige compte à part.</summary>
    public float pluie;
    /// <summary>Flocons, de 0 à 1.</summary>
    public float neige;
    /// <summary>km/h, et d'où il vient, en degrés depuis le nord (+z).</summary>
    public float vent, direction;
    /// <summary>0 à 1.</summary>
    public float poussiere, brume;
    /// <summary>°C, et %.</summary>
    public float temperature, humidite;
    public bool orage;
    /// <summary>On voit jusque-là, en mètres.</summary>
    public float visibilite;
    /// <summary>Multiplie le soleil ou la lune.</summary>
    public float lumiere;
    /// <summary>Multiplient les horaires et les distances des gens (partie 3).</summary>
    public float pietons, voitures, vue, ouie;
    /// <summary>Points de certitude en moins pour un témoin.</summary>
    public float gene;

    /// <summary>Température ressentie : l'humidité pèse quand il fait chaud, le vent refroidit quand il fait froid.</summary>
    public readonly float Ressenti => temperature >= 26f ? temperature + 0.1f * (humidite - 40f) : temperature <= 14f ? temperature - 0.1f * vent : temperature;
    /// <summary>Vers où il souffle.</summary>
    public readonly Vector3 VersOu => Quaternion.Euler(0f, direction + 180f, 0f) * Vector3.forward;

    public static float Passage(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3f - 2f * t); }

    /// <summary>
    /// Entre deux temps, avancement de 0 à 1. Quand ça se gâte : les nuages, le vent, la lumière, puis la pluie. Quand ça se lève : la pluie s'arrête d'abord, le ciel s'ouvre en dernier.
    /// </summary>
    public static EtatMeteo Entre(in EtatMeteo a, in EtatMeteo b, float p)
    {
        if (p <= 0f) return a;
        if (p >= 1f) return b;
        bool gate = b.pluie + b.nuages * 0.1f + b.poussiere * 50f + b.neige * 20f >= a.pluie + a.nuages * 0.1f + a.poussiere * 50f + a.neige * 20f;
        float tot = Passage(0f, 0.5f, p), tard = Passage(0.5f, 1f, p), ciel = gate ? tot : tard, eau = gate ? tard : tot, vent = Passage(0.15f, 0.65f, p), jour = Passage(0.3f, 0.8f, p), gens = Passage(0.2f, 1f, p);
        return new EtatMeteo
        {
            ciel = p < 0.5f ? a.ciel : b.ciel, de = a.ciel, vers = b.ciel, passage = p, nuages = Mathf.Lerp(a.nuages, b.nuages, ciel), pluie = Mathf.Lerp(a.pluie, b.pluie, eau), neige = Mathf.Lerp(a.neige, b.neige, eau),
            vent = Mathf.Lerp(a.vent, b.vent, vent), direction = Mathf.Repeat(Mathf.LerpAngle(a.direction, b.direction, vent), 360f), poussiere = Mathf.Lerp(a.poussiere, b.poussiere, jour), brume = Mathf.Lerp(a.brume, b.brume, jour),
            temperature = Mathf.Lerp(a.temperature, b.temperature, Passage(0f, 1f, p)), humidite = Mathf.Lerp(a.humidite, b.humidite, ciel), orage = eau >= 0.5f ? b.orage : a.orage,
            // La visibilité se mélange en « épaisseur d'air » : sinon elle tomberait d'un coup à la fin
            visibilite = 1f / Mathf.Lerp(1f / Mathf.Max(1f, a.visibilite), 1f / Mathf.Max(1f, b.visibilite), jour), lumiere = Mathf.Lerp(a.lumiere, b.lumiere, jour),
            pietons = Mathf.Lerp(a.pietons, b.pietons, gens), voitures = Mathf.Lerp(a.voitures, b.voitures, gens), vue = Mathf.Lerp(a.vue, b.vue, jour), ouie = Mathf.Lerp(a.ouie, b.ouie, eau), gene = Mathf.Lerp(a.gene, b.gene, jour),
        };
    }
}
