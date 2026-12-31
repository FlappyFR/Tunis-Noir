using System;
using System.Collections.Generic;
using UnityEngine;

public static partial class EssaisDuCiel
{
    /// <summary>Le ciel entier avec et sans, au niveau demandé, puis les nuages seuls.</summary>
    private static async Awaitable Mesurer(Banc b, NiveauLumiere n)
    {
        await b.Placer(SceneEssai.RueDesHabitants + Toit, 90f); int garde = OptionsDuJoueur.Actuelles.qualiteCiel; OptionsDuJoueur.Actuelles.qualiteCiel = 1 + (int)n; EssaisCiel.Mettre(Ciel.Nuageux, 17f); await b.Image(10); var q = QualiteCiel.De(n);
        try
        {
            using var m = new MesureLumiere(b);
            CouchesCiel.Ombre = false; var nuages = await m.Comparer($"ciel {n} : nuages", v => CouchesCiel.Nuages = v, 6, 1f); await m.Comparer($"ciel {n} : ombre des nuages dans la rue", v => CouchesCiel.Ombre = v, 6, 1f);
            var reste = await m.Comparer($"ciel {n} : soleil, étoiles, voile, avions", v => CouchesCiel.Soleil = CouchesCiel.VoileHaut = CouchesCiel.Etoiles = CouchesCiel.Lune = CouchesCiel.Details = v, 6, 1f);
            b.Vrai($"{n} : le ciel tient son budget de {q.budget} ms", nuages.carte + reste.carte <= q.budget, $"{nuages.carte:0.00} + {reste.carte:0.00} ms");
        }
        finally { OptionsDuJoueur.Actuelles.qualiteCiel = garde; CouchesCiel.Toutes(); EssaisCiel.Rendre(); }
    }
    [Essai("CielCoutBas", 1520)] public static Awaitable CoutBas(Banc b) => Mesurer(b, NiveauLumiere.Basse);
    [Essai("CielCoutMoyen", 1521)] public static Awaitable CoutMoyen(Banc b) => Mesurer(b, NiveauLumiere.Moyenne);
    [Essai("CielCoutHaut", 1522)] public static Awaitable CoutHaut(Banc b) => Mesurer(b, NiveauLumiere.Haute);
}
