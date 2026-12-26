using System;
using UnityEngine;

/// <summary>Ce que fait le corps sous la secousse d'une balle (docs/REACTIONS_AUX_BALLES.md, partie 2).</summary>
public enum Reaction { Encaisse, Recule, Vacille, Tombe }

/// <summary>Qui encaisse la balle. Lu dans FichePNJ, sans rien d'autre à savoir de la personne.</summary>
public struct ProfilCorps
{
    public float courage, temperament, solidite, poids;
    public int nombre;

    public ProfilCorps(float courage, float solidite, float poids, float temperament = 0.5f, int nombre = 1) =>
        (this.courage, this.solidite, this.poids, this.temperament, this.nombre) = (courage, solidite, poids, temperament, nombre);

    public float Resistance => 0.6f * courage + 0.4f * solidite;

    public static ProfilCorps De(FichePNJ f) => new ProfilCorps(f.Courage, f.Solidite, f.Poids, f.Temperament, f.NombrePersonnel);
}

/// <summary>Tous les chiffres du calcul, modifiables dans ReglagesReactions.</summary>
[Serializable]
public class TableDesReactions
{
    [Serializable]
    public struct Ligne
    {
        [Tooltip("Multiplie la secousse, et la douleur ajoutée.")] public float secousse;
        [Tooltip("Multiplie le délai avant d'avoir mal.")] public float delai;
        public Ligne(float secousse, float delai) { this.secousse = secousse; this.delai = delai; }
    }

    [Header("Par zone")]
    public Ligne tete = new Ligne(3f, 0f);
    public Ligne coeur = new Ligne(3f, 0f), cou = new Ligne(2f, 0f), foie = new Ligne(1.8f, 0.3f), poumons = new Ligne(1f, 0.8f), ventre = new Ligne(1.1f, 1f), bassin = new Ligne(1.4f, 0.3f);
    public Ligne cuisse = new Ligne(1.3f, 0.5f), genou = new Ligne(1.5f, 0f), mollet = new Ligne(1.1f, 0.8f), pied = new Ligne(1.1f, 1f);
    public Ligne epaule = new Ligne(0.8f, 0.9f), bras = new Ligne(0.6f, 1f), main = new Ligne(0.7f, 1f);

    [Header("Secousse")]
    [Tooltip("À partir de ces valeurs : il recule, il vacille, il tombe.")] public Vector3 seuils = new Vector3(10f, 18f, 28f);
    [Tooltip("Petite variation au hasard (0,15 = 15 %).")] [Range(0f, 0.5f)] public float variation = 0.15f;

    [Header("Délai, en secondes")]
    [Tooltip("Pour une adrénaline de 100 et un courage de 1.")] public float delaiMaximum = 3f;
    [Tooltip("En tout, pour un même combat.")] public float delaiParCombat = 5f;
    [Tooltip("Au-delà de cette douleur, plus aucun délai.")] public float douleurSansDelai = 60f;
    [Tooltip("Les jambes cèdent au plus tard après ce temps quand la secousse fait tomber.")] public float delaiDeChute = 0.5f;
    [Tooltip("Genou : la jambe lâche tout de suite, mais le cri attend comme si la zone valait ceci.")] public float delaiDuCriAuGenou = 0.5f;

    public Ligne De(ZoneDuCorps z) => z switch
    {
        ZoneDuCorps.Crane or ZoneDuCorps.Visage => tete, ZoneDuCorps.Coeur => coeur, ZoneDuCorps.Cou => cou, ZoneDuCorps.Foie => foie, ZoneDuCorps.Poumons => poumons, ZoneDuCorps.Ventre => ventre,
        ZoneDuCorps.Bassin => bassin, ZoneDuCorps.Cuisse => cuisse, ZoneDuCorps.Genou => genou, ZoneDuCorps.Mollet => mollet, ZoneDuCorps.Pied => pied, ZoneDuCorps.Epaule => epaule,
        ZoneDuCorps.Main => main, _ => bras,
    };
}

/// <summary>Le résultat : à quel point il est ébranlé, et dans combien de temps il a mal.</summary>
public struct ResultatReaction
{
    public float secousse, delai, douleurEnPlus;
    /// <summary>Temps avant le cri et le regard. Comme delai, sauf au genou : la jambe lâche avant la douleur.</summary>
    public float delaiDuCri;
    public Reaction reaction;
}

/// <summary>Le calcul, sans rien d'Unity en jeu : mêmes entrées, même résultat. Le hasard vient de l'appelant (variation).</summary>
public static class CalculReaction
{
    public static float Secousse(in ProfilCorps p, float zone, float degatsImpact, float adrenaline) =>
        degatsImpact * zone * (1.3f - 0.6f * p.Resistance) * (1f - 0.4f * Mathf.Clamp(adrenaline, 0f, 100f) / 100f) * 70f / Mathf.Max(20f, p.poids);

    public static float Delai(in ProfilCorps p, float zone, float adrenaline, float douleur, TableDesReactions t)
    {
        if (douleur > t.douleurSansDelai) return 0f;
        float d = t.delaiMaximum * Mathf.Clamp(adrenaline, 0f, 100f) / 100f * (0.5f + 0.5f * p.courage) * zone * (1f - douleur / 100f);
        return Mathf.Clamp(d, 0f, t.delaiMaximum);
    }

    /// <summary>variation : 1 = aucune. delaiDejaPris : ce que ses délais ont déjà pris dans ce combat.</summary>
    public static ResultatReaction Calculer(in ProfilCorps p, ZoneDuCorps zone, float degatsImpact, float adrenaline, float douleur, TableDesReactions t, float variation = 1f, float delaiDejaPris = 0f)
    {
        var ligne = t.De(zone);
        float reste = Mathf.Max(0f, t.delaiParCombat - delaiDejaPris);
        var r = new ResultatReaction { secousse = Secousse(p, ligne.secousse, degatsImpact, adrenaline) * variation, douleurEnPlus = degatsImpact * ligne.secousse };
        r.reaction = r.secousse >= t.seuils.z ? Reaction.Tombe : r.secousse >= t.seuils.y ? Reaction.Vacille : r.secousse >= t.seuils.x ? Reaction.Recule : Reaction.Encaisse;
        if (zone is ZoneDuCorps.Crane or ZoneDuCorps.Visage or ZoneDuCorps.Coeur or ZoneDuCorps.Genou) r.reaction = Reaction.Tombe;
        r.delaiDuCri = Mathf.Min(reste, Delai(p, zone == ZoneDuCorps.Genou ? t.delaiDuCriAuGenou : ligne.delai, adrenaline, douleur, t));
        r.delai = zone == ZoneDuCorps.Genou ? 0f : r.delaiDuCri;
        if (r.reaction == Reaction.Tombe) r.delai = Mathf.Min(r.delai, t.delaiDeChute);
        return r;
    }
}
