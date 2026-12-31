using System;
using UnityEngine;

public static partial class EssaisDuCiel
{
    private static float CapDe(Vector3 v) => Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;
    /// <summary>Une photo d'un point du ciel.</summary>
    private static async Awaitable Vers(Banc b, Vector3 v, float champ) { await Photo(b, CapDe(v), Mathf.Asin(Mathf.Clamp(v.normalized.y, -1f, 1f)) * Mathf.Rad2Deg, champ, 40f); }

    [Essai("PhotosCielNuit", 1504)]
    public static async Awaitable LuneEtEtoiles(Banc b)
    {
        b.OuvrirPlanche(640, 360, 4, 3);
        try
        {
            foreach (var (age, h) in new[] { (3.5, 20.3f), (7.4, 21f), (14.75, 23f), (14.75, 20f) }) { Lune.Imposer(age); EssaisCiel.Mettre(Ciel.GrandSoleil, h); await b.Image(3); await Vers(b, JourEtNuit.DeLaScene.VersLaLune, age > 14 && h < 21f ? 30f : 3f); }
            float nord = JourEtNuit.DeLaScene.Nord;
            Lune.Imposer(0); EssaisCiel.Mettre(Ciel.GrandSoleil, 22f, 40, Saison.Hiver); await b.Image(2); await Photo(b, 180f + nord, 40f, 80f, 40f);
            Etoiles.Panne = true; EssaisCiel.Mettre(Ciel.GrandSoleil, 21f); Time.timeScale = 20f; await b.Attendre(80f); Time.timeScale = 1f; EssaisCiel.Mettre(Ciel.GrandSoleil, 23f); await Photo(b, 170f + nord, 32f, 90f, 40f);
            Etoiles.Panne = false;
            foreach (var c in new[] { Ciel.GrandSoleil, Ciel.Couvert, Ciel.Nuageux, Ciel.Pluie }) { EssaisCiel.Mettre(c, 23f); Lune.Imposer(c == Ciel.Nuageux ? 14.75 : 0); await b.Image(2); await Photo(b, 255f + nord, 15f, 75f); }
            Lune.Imposer(14.75); EssaisCiel.Mettre(Ciel.Nuageux, 1f); await b.Image(2); await Vers(b, JourEtNuit.DeLaScene.VersLaLune, 60f); EssaisCiel.Mettre(Ciel.Nuageux, 19.4f); await b.Image(2); await Photo(b, CapDuSoleil, 20f, 80f);
            b.FermerPlanche("ciel_nuit");
        }
        finally { Time.timeScale = 1f; Lune.Imposer(null); Etoiles.Panne = false; CouchesCiel.Toutes(); ExpositionJeu.Actif = false; EssaisCiel.Rendre(); }
        await b.Image(2); b.Vrai("la planche de la nuit est faite", true);
    }
}
