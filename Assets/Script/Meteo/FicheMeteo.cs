using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Un temps et les valeurs à atteindre (docs/METEO.md, tableaux des parties 1 et 3). Fichiers : Assets/Resources/Meteo/Fiches, un par temps.
/// </summary>
[CreateAssetMenu(menuName = "Tunis Noir/Fiche météo", fileName = "Fiche", order = 28)]
public class FicheMeteo : ScriptableObject
{
    public Ciel ciel;
    public string nom = "";

    [Header("Le temps")]
    [Range(0f, 100f)] public float nuages = 5f;
    [Tooltip("mm par heure")] public float pluie;
    [Range(0f, 1f)] public float neige;
    [Tooltip("km/h")] public float vent = 10f;
    [Tooltip("mètres")] public float visibilite = 10000f;
    [Tooltip("Ajouté à la température de la saison, en degrés.")] public float ecart;
    [Tooltip("Multiplie le soleil ou la lune.")] public float lumiere = 1f;
    [Range(0f, 1f)] public float poussiere;
    [Range(0f, 1f)] public float brume;
    [Range(0f, 100f)] public float humidite = 50f;
    public bool orage;

    [Header("Quand")]
    [Tooltip("Durée en heures de jeu, de x à y. 0 : toute la journée.")] public Vector2 duree;
    [Tooltip("Commence entre x et y heures.")] public Vector2 debut = new Vector2(0f, 24f);
    [Tooltip("Orage, déluge, vent de sable : jamais deux jours de suite.")] public bool spectaculaire;
    [Tooltip("Durée du passage vers ce temps, en secondes réelles.")] public float passage = 60f;

    [Header("Les gens")]
    public float pietons = 1f;
    public float voitures = 1f;
    [Tooltip("Piétons et voitures de 11 h à 17 h, puis de 20 h à 2 h : la canicule vide la rue à midi et la remplit la nuit.")] public Vector2 aMidi = Vector2.one, leSoir = Vector2.one;
    [Tooltip("Multiplie la distance à laquelle on voit.")] public float vue = 1f;
    [Tooltip("Multiplie la distance à laquelle on entend.")] public float ouie = 1f;
    [Tooltip("Points de certitude en moins pour un témoin.")] public float gene;

    /// <summary>L'état visé à cette heure, sans la température de la saison.</summary>
    public EtatMeteo Etat(float direction, double heure)
    {
        var e = Etat(direction);
        float h = (float)(heure - System.Math.Floor(heure / 24d) * 24d), midi = Mathf.Clamp01(Mathf.Min(h - 10.5f, 17.5f - h) * 2f), soir = Mathf.Clamp01(h > 12f ? (h - 19.5f) * 2f : (2.5f - h) * 2f);
        e.pietons *= Mathf.Lerp(Mathf.Lerp(1f, aMidi.x, midi), leSoir.x, soir);
        e.voitures *= Mathf.Lerp(Mathf.Lerp(1f, aMidi.y, midi), leSoir.y, soir);
        return e;
    }
    /// <summary>L'état visé, sans la température de la saison.</summary>
    public EtatMeteo Etat(float direction) => new EtatMeteo
    {
        ciel = ciel, de = ciel, vers = ciel, passage = 1f, nuages = nuages, pluie = pluie, neige = neige, vent = vent, direction = direction, poussiere = poussiere, brume = brume, temperature = ecart, humidite = humidite, orage = orage,
        visibilite = visibilite, lumiere = lumiere, pietons = pietons, voitures = voitures, vue = vue, ouie = ouie, gene = gene,
    };

    private static readonly Dictionary<Ciel, FicheMeteo> toutes = new Dictionary<Ciel, FicheMeteo>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() => toutes.Clear();

    public static FicheMeteo De(Ciel c)
    {
        if (toutes.TryGetValue(c, out var f) && f != null) return f;
        f = Resources.Load<FicheMeteo>("Meteo/Fiches/" + c);
        if (f == null) { f = CreateInstance<FicheMeteo>(); f.hideFlags = HideFlags.HideAndDontSave; f.Remplir(c); }
        return toutes[c] = f;
    }

    /// <summary>Les valeurs de docs/METEO.md. Sert à créer les fichiers, et de secours s'il en manque un.</summary>
    public void Remplir(Ciel c)
    {
        ciel = c;
        void T(string n, float nu, float pl, float ve, float vi, float ec, float lu, float hu) => (nom, nuages, pluie, vent, visibilite, ecart, lumiere, humidite) = (n, nu, pl, ve, vi, ec, lu, hu);
        void Q(float d0, float d1, float a = 0f, float b = 24f) => (duree, debut) = (new Vector2(d0, d1), new Vector2(a, b));
        void G(float pi, float vo, float v = 1f, float o = 1f, float g = 0f) => (pietons, voitures, vue, ouie, gene) = (pi, vo, v, o, g);
        switch (c)
        {
            case Ciel.GrandSoleil: T("Grand soleil", 5f, 0f, 10f, 10000f, 0f, 1f, 50f); break;
            case Ciel.Nuageux: T("Nuageux", 50f, 0f, 15f, 8000f, -1f, 0.85f, 60f); break;
            case Ciel.Couvert: T("Couvert", 95f, 0f, 20f, 5000f, -3f, 0.55f, 70f); G(0.95f, 1f); break;
            case Ciel.Brume: T("Brume", 40f, 0f, 3f, 250f, -2f, 0.6f, 95f); brume = 1f; Q(2f, 4f, 5f, 7f); G(0.8f, 0.9f, 0.5f, 0.9f, 20f); break;
            case Ciel.PluieFine: T("Pluie fine", 95f, 2f, 20f, 3000f, -4f, 0.5f, 85f); Q(2f, 8f); G(0.75f, 1.05f, 0.9f, 0.95f, 5f); break;
            case Ciel.Pluie: T("Pluie", 100f, 10f, 30f, 1200f, -6f, 0.4f, 90f); Q(2f, 6f); G(0.4f, 1.1f, 0.75f, 0.8f, 10f); break;
            case Ciel.Orage: T("Orage", 100f, 40f, 60f, 500f, -9f, 0.25f, 92f); orage = spectaculaire = true; passage = 90f; Q(1f, 3f, 13f, 21f); G(0.15f, 0.6f, 0.5f, 0.5f, 20f); break;
            case Ciel.Deluge: T("Déluge", 100f, 80f, 45f, 250f, -8f, 0.2f, 97f); spectaculaire = true; passage = 90f; Q(1f, 2f); G(0.05f, 0.25f, 0.35f, 0.4f, 30f); break;
            case Ciel.VentFort: T("Vent fort", 30f, 0f, 70f, 8000f, -3f, 0.95f, 50f); Q(4f, 12f); G(0.7f, 0.95f, 1f, 0.7f); break;
            case Ciel.VentDeSable: T("Vent de sable", 40f, 0f, 65f, 150f, 7f, 0.45f, 18f); poussiere = 1f; spectaculaire = true; passage = 120f; Q(2f, 5f, 11f, 16f); G(0.1f, 0.4f, 0.35f, 0.5f, 40f); break;
            case Ciel.Canicule: T("Canicule", 0f, 0f, 8f, 6000f, 9f, 1.05f, 25f); (aMidi, leSoir) = (new Vector2(0.25f, 0.7f), new Vector2(1.3f, 1f)); break;
            case Ciel.Neige: T("Neige", 100f, 0f, 5f, 600f, -9f, 1.4f, 85f); neige = 1f; G(1.3f, 0.3f, 0.8f, 0.6f); break;
        }
    }
}
