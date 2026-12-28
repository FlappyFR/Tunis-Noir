using System;
using UnityEngine;

/// <summary>Ce qu'on peut faire à quelqu'un, vu par la rue. Du moins grave au plus grave.</summary>
public enum Acte { Aucun, Desarmer, KOGenou, BlesserHabitant, TuerAdversaire, Achever, TuerHabitant, Soigner, LaisserPartir, BlesserAdversaire }

/// <summary>Une manière de se battre qui devient une réputation.</summary>
public enum Signature { Aucune, Genoux, Bras, Tete, Coeur, SansTuer }

/// <summary>
/// Tous les tableaux de la partie 5 de docs/ZONES_DU_CORPS.md. Fichier facultatif : Assets/Resources/Reglages/ReglagesRue.asset.
/// </summary>
[CreateAssetMenu(menuName = "Tunis Noir/Réglages de la rue", fileName = "ReglagesRue", order = 27)]
public partial class ReglagesRue : ScriptableObject
{
    [Serializable]
    public struct LigneActe { public Acte acte; public float respect, peur; public int gravite; public bool positif; public LigneActe(Acte a, float r, float p, int g, bool bon = false) { acte = a; respect = r; peur = p; gravite = g; positif = bon; } }

    public LigneActe[] actes =
    {
        new LigneActe(Acte.Desarmer, 8f, 15f, 5, true), new LigneActe(Acte.KOGenou, -3f, 20f, 8), new LigneActe(Acte.TuerAdversaire, -10f, 20f, 10), new LigneActe(Acte.Achever, -35f, 35f, 10),
        new LigneActe(Acte.BlesserHabitant, -25f, 20f, 8), new LigneActe(Acte.TuerHabitant, -40f, 30f, 10), new LigneActe(Acte.Soigner, 10f, -5f, 4, true), new LigneActe(Acte.LaisserPartir, 6f, 5f, 3, true),
        new LigneActe(Acte.BlesserAdversaire, 0f, 5f, 4),
    };

    [Header("Témoins")]
    [Tooltip("On reconnaît quelqu'un jusqu'à cette distance, en mètres.")] public float vue = 40f;
    [Tooltip("Certitude en moins la nuit.")] public float certitudeDeNuit = 10f;
    [Tooltip("Certitude en plus de la victime qui a survécu.")] public float certitudeDuSurvivant = 30f;

    [Header("Signature")]
    [Tooltip("On regarde les derniers adversaires mis hors de combat.")] public int derniers = 12;
    [Tooltip("Une manière devient une signature à partir de ce nombre.")] public int seuil = 6;
    [Tooltip("Elle s'oublie après ce nombre de jours de jeu sans la refaire.")] public int oubli = 10;
    [Tooltip("Part des lieutenants et des gardes qui s'y préparent.")] [Range(0f, 1f)] public float part = 1f / 3f;
    [Tooltip("« Il te désarme sans te tuer » : respect en plus à la première rencontre.")] public float respectDesBras = 5f;
    [Tooltip("« Il ne rate jamais la tête », « Le chirurgien » : peur en plus à la première rencontre.")] public float peurDesTueurs = 10f;
    [Tooltip("« Celui qui casse les genoux » : sous ces points de vie, les moins courageux se rendent (40 d'habitude).")] public float vieQuiFaitCeder = 70f;

    public LigneActe De(Acte a)
    {
        foreach (var l in actes) if (l.acte == a) return l;
        return new LigneActe(a, 0f, 0f, 0);
    }

    private static ReglagesRue parDefaut;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() => parDefaut = null;
    public static ReglagesRue ParDefaut
    {
        get
        {
            if (parDefaut == null) parDefaut = Resources.Load<ReglagesRue>("Reglages/ReglagesRue");
            if (parDefaut == null) { parDefaut = CreateInstance<ReglagesRue>(); parDefaut.hideFlags = HideFlags.HideAndDontSave; }
            return parDefaut;
        }
    }
}
