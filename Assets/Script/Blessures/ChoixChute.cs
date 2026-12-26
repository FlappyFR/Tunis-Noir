using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Les huit façons de tomber (docs/REACTIONS_AUX_BALLES.md, partie 5).</summary>
public enum Chute { CoupeNet, Genoux, Assis, Cote, Tourne, Emporte, Mur, Retenu }

/// <summary>Tout ce qui compte au moment où il commence à tomber.</summary>
public struct SituationDeChute
{
    public ZoneDuCorps zone;
    /// <summary>Cerveau, cœur ou cou : plus rien ne tient le corps.</summary>
    public bool coupeNet;
    /// <summary>Sa vitesse de déplacement, puis celle que la balle lui a donnée, en m/s.</summary>
    public float vitesse, elan;
    /// <summary>D'où vient la poussée : 1 = de face (il part en arrière), -1 = dans le dos. deCote : 1 = tout à fait de côté.</summary>
    public float deFace, deCote;
    /// <summary>Un mur à moins de 0,6 m, derrière ou à côté. Et la poussée l'envoie dessus.</summary>
    public bool mur, versLeMur;
    /// <summary>Sa main tient un appui.</summary>
    public bool appui;
    /// <summary>Souffle restant, de 0 à 1.</summary>
    public float souffle;
    public Vector3 place;
    /// <summary>Nombre personnel, de 0 à 1 : la chute favorite, et les égalités.</summary>
    public float nombre;
}

/// <summary>
/// Choisit la chute par des notes. Aucun hasard : la même personne dans la même situation tombe pareil,
/// et deux personnes proches ne tombent jamais de la même façon à la suite.
/// </summary>
public static class ChoixChute
{
    [Serializable] public struct Souvenir { public Vector3 place; public Chute chute; }

    public const float Proche = 20f;
    private const int Taille = 12;
    private static readonly List<Souvenir> memoire = new List<Souvenir>();
    private static readonly Chute[] possibles = { Chute.Genoux, Chute.Assis, Chute.Cote, Chute.Tourne, Chute.Mur, Chute.Retenu };

    /// <summary>Les dernières chutes, de la plus ancienne à la plus récente. À enregistrer dans la sauvegarde.</summary>
    public static IReadOnlyList<Souvenir> Memoire => memoire;
    public static void Rappeler(IEnumerable<Souvenir> souvenirs) { var l = new List<Souvenir>(souvenirs); memoire.Clear(); memoire.AddRange(l); }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void Oublier() => memoire.Clear();

    public static void Retenir(Vector3 place, Chute chute)
    {
        memoire.Add(new Souvenir { place = place, chute = chute });
        if (memoire.Count > Taille) memoire.RemoveAt(0);
    }

    /// <summary>Sa façon de tomber préférée.</summary>
    public static Chute Favorite(float nombre) => possibles[Mathf.Min(3, (int)(Mathf.Repeat(nombre * 7.31f, 1f) * 4f))];

    /// <summary>La meilleure chute qui a la place. notes : rempli pour le panneau de test. Null : aucune, la physique décide.</summary>
    public static Chute? Choisir(in SituationDeChute s, Func<Chute, bool> aLaPlace = null, List<(Chute chute, float note)> notes = null)
    {
        notes?.Clear();
        if (s.coupeNet) { notes?.Add((Chute.CoupeNet, 99f)); return Chute.CoupeNet; }
        if (s.vitesse > 3f && (aLaPlace == null || aLaPlace(Chute.Emporte))) { notes?.Add((Chute.Emporte, 99f)); return Chute.Emporte; }
        Chute? derniere = null;
        int vues = 0;
        Span<bool> recentes = stackalloc bool[8];
        for (int i = memoire.Count - 1; i >= 0 && vues < 3; i--)
        {
            if ((memoire[i].place - s.place).sqrMagnitude > Proche * Proche || memoire[i].chute == Chute.CoupeNet) continue;
            derniere ??= memoire[i].chute;
            recentes[(int)memoire[i].chute] = true;
            vues++;
        }
        Chute? choix = null;
        float mieux = float.NegativeInfinity;
        for (int i = 0; i < possibles.Length; i++)
        {
            var c = possibles[i];
            if (c == Chute.Mur && !s.mur || c == Chute.Retenu && !s.appui) continue;
            float n = (Zone(c, s) ? 3f : 0f) + (Vitesse(c, s) ? 3f : 0f) + (c is Chute.Mur or Chute.Retenu ? 2f : 0f) + (Favorite(s.nombre) == c ? 1f : 0f) - (recentes[(int)c] ? 4f : 0f);
            notes?.Add((c, n));
            if (derniere == c) continue; // jamais deux fois la même à la suite
            n += Mathf.Repeat(s.nombre * (13.7f + i * 5.3f), 1f) * 0.01f; // égalité : le nombre personnel tranche
            if (n <= mieux || aLaPlace != null && !aLaPlace(c)) continue;
            (mieux, choix) = (n, c);
        }
        return choix;
    }

    private static bool Zone(Chute c, in SituationDeChute s) => c switch
    {
        Chute.Genoux => s.zone is ZoneDuCorps.Poumons or ZoneDuCorps.Cou or ZoneDuCorps.Genou || s.deFace < -0.5f || s.souffle < 0.3f,
        Chute.Assis => s.zone == ZoneDuCorps.Bassin,
        Chute.Cote => s.zone is ZoneDuCorps.Ventre or ZoneDuCorps.Foie or ZoneDuCorps.Cuisse,
        Chute.Tourne => s.zone is ZoneDuCorps.Epaule or ZoneDuCorps.Bras or ZoneDuCorps.AvantBras || s.deCote > 0.6f,
        Chute.Mur => s.versLeMur,
        Chute.Retenu => true,
        _ => false,
    };

    private static bool Vitesse(Chute c, in SituationDeChute s) => c switch
    {
        Chute.Genoux => s.vitesse < 2f,
        Chute.Assis => s.vitesse < 1f && s.deFace > 0.4f && s.elan < 1.2f,
        Chute.Cote => s.vitesse < 1.5f,
        Chute.Tourne => s.vitesse is > 1f and <= 3f || s.elan > 1.2f,
        Chute.Mur or Chute.Retenu => s.vitesse < 1f,
        _ => false,
    };
}
