using UnityEngine;

public static partial class EssaisLumiere
{
    /// <summary>L'image telle que le joueur la voit : l'heure, l'exposition, le temps calme. À rendre avec JeuNormal(false).</summary>
    internal static void JeuNormal(bool oui, float heure = 10f)
    {
        ExpositionJeu.Actif = JourEtNuit.Actif = oui;
        if (oui) EssaisCiel.Mettre(Ciel.GrandSoleil, heure); else EssaisCiel.Rendre();
    }

    [Essai("LumImage", 1350)]
    public static async Awaitable ExpositionEtCouleurs(Banc b)
    {
        b.Egal("le jour", ExpositionJeu.DeLHeure(30f), 0f, 0.001f); b.Egal("au crépuscule", ExpositionJeu.DeLHeure(-1f), 0.6f, 0.001f); b.Egal("la nuit", ExpositionJeu.DeLHeure(-20f), 1f, 0.001f);
        await b.Placer(SceneEssai.RueDesHabitants + new Vector3(-22f, 0.05f, 0f), 90f);
        try
        {
            JeuNormal(true, 12.3f); await b.Attendre(2.5f);
            b.Vrai("à midi dehors, rien n'est corrigé", ExpositionJeu.Total == 0f, $"{ExpositionJeu.Total}");
            OptionsDuJoueur.Actuelles.luminosite = 5; await b.Image(2); b.Egal("réglage du joueur", ExpositionJeu.Total, 0.5f, 0.001f); OptionsDuJoueur.Actuelles.luminosite = 0;
            // Un seul script pose Post Exposure
            int n = 0; foreach (var v in UnityEngine.Rendering.VolumeManager.instance.GetVolumes(~0)) if (v != null && v.isActiveAndEnabled && v.sharedProfile != null && v.sharedProfile.TryGet<UnityEngine.Rendering.Universal.ColorAdjustments>(out var c) && c.postExposure.overrideState && v.priority >= EffetsImage.Neutre) n++;
            b.Egal("un seul volume touche à la luminosité", n, 1);
            b.OuvrirPlanche(640, 360, 3, 2);
            foreach (float h in new[] { 6.6f, 9f, 12.3f, 18.9f, 19.8f, 23f }) { EssaisCiel.Mettre(Ciel.GrandSoleil, h); await b.Image(6); b.PhotoVue(); }
            b.FermerPlanche("lum_exposition");
            JeuNormal(true, 12.3f);
            using var m = new MesureLumiere(b);
            await m.Comparer("Exposition, couleurs, halos, grain, tramage", v => ExpositionJeu.Actif = v, 3, 0.8f);
        }
        finally { JeuNormal(false); await b.Image(3); }
    }
}
