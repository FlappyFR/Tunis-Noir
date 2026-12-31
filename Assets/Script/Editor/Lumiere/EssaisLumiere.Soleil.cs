using UnityEngine;

public static partial class EssaisLumiere
{
    [Essai("LumSoleil", 1330)]
    public static async Awaitable HeuresDuTableau(Banc b)
    {
        await b.Image();
        foreach (var (nom, jour, lever, coucher, haut) in new[] { ("21 mars", 80, 6f + 16f / 60f, 18f + 22f / 60f, 53f), ("21 juin", 172, 4f + 59f / 60f, 19f + 40f / 60f, 77f), ("21 décembre", 355, 7.5f, 17f + 8f / 60f, 30f) })
        {
            var (l, c) = Astres.LeverEtCoucher(jour);
            b.Egal(nom + " : lever, en minutes", (float)l * 60f, lever * 60f, 2f);
            b.Egal(nom + " : coucher, en minutes", (float)c * 60f, coucher * 60f, 2f);
            b.Egal(nom + " : hauteur à 12 h 19", (float)Astres.Place(Astres.Midi, jour).hauteur, haut, 1f);
        }
        foreach (var (h, f) in new[] { (60f, 2f), (40f, 2f), (20f, 1.6f), (8f, 1f), (2f, 0.4f), (-1f, 0f), (-3f, 0f), (-8f, 0.05f), (-40f, 0.05f) }) b.Egal($"force à {h}°", Astres.Force(h), f, 0.001f);
        b.Egal("à 10°, un mur de 6 m fait 34 m d'ombre", (float)Astres.Ombre(6.0, 10.0), 34f, 0.1f);
        b.Egal("à 10°, une personne fait 9,9 m d'ombre", (float)Astres.Ombre(1.75, 10.0), 9.9f, 0.05f);
    }

    [Essai("LumSoleil", 1331)]
    public static async Awaitable UneJourneeSansSaut(Banc b)
    {
        var s = SceneEssai.RueDesHabitants;
        await b.Placer(s + new Vector3(-22f, 0.05f, 0f), 90f);
        JourEtNuit.Actif = true;
        try
        {
            HeureJeu.Regler(1, 0f); await b.Image(2);
            var l = JourEtNuit.DeLaScene.Soleil;
            Lune.Imposer(Astres.Lunaison / 2d); await b.Image(2); // une nuit de pleine lune
            float avant = l.intensity, saut = 0f, sautCiel = 0f, pireTour = 0f; Color ciel = RenderSettings.ambientSkyColor; Vector3 sens = l.transform.forward; int deux = 0; bool lune = false, soleil = false;
            for (int i = 1; i <= 1440; i++) // une minute de jeu par image
            {
                HeureJeu.Regler(1, Mathf.Min(23.999f, i / 60f)); await b.Image();
                saut = Mathf.Max(saut, Mathf.Abs(l.intensity - avant)); sautCiel = Mathf.Max(sautCiel, Mathf.Abs(RenderSettings.ambientSkyColor.g - ciel.g));
                float tour = Vector3.Angle(sens, l.transform.forward);
                if (tour > 3f) pireTour = Mathf.Max(pireTour, Mathf.Max(l.intensity, avant));
                (avant, ciel, sens) = (l.intensity, RenderSettings.ambientSkyColor, l.transform.forward);
                float h = JourEtNuit.DeLaScene.Hauteur; lune |= h < -8f && l.intensity > 0.04f; soleil |= h > 20f && l.intensity > 1.5f;
                if (i % 60 == 0) { int n = 0; foreach (var x in Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude)) if (x.type == LightType.Directional && x.enabled && x.intensity > 0f) n++; if (n > 1) deux++; }
            }
            b.Vrai("aucun saut de lumière en 24 h", saut < 0.04f && sautCiel < 0.02f, $"{saut:0.000} pour le soleil, {sautCiel:0.000} pour le ciel, d'une minute à l'autre");
            b.Vrai("elle change de côté sans éclairer", pireTour < 0.001f, $"force {pireTour:0.0000}");
            b.Vrai("jamais deux soleils", deux == 0 && soleil && lune); Lune.Imposer(null);
            b.OuvrirPlanche(640, 360, 3, 2);
            foreach (float h in new[] { 6f, 7.2f, 12.3f, 17.2f, 18.2f, 23f }) { HeureJeu.Regler(1, h); await b.Image(4); b.PhotoVue(); }
            b.FermerPlanche("lum_journee");
        }
        finally { JourEtNuit.Actif = false; HeureJeu.Regler(1, 10f); await b.Image(2); }
    }
}
