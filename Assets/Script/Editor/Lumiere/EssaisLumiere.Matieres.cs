using System.Linq;
using UnityEngine;

public static partial class EssaisLumiere
{
    [Essai("LumMatieres", 1320)]
    public static async Awaitable ClarteDesMatieres(Banc b)
    {
        await b.Image();
        b.Egal("un gris 231 renvoie 80 %", ControleMatieres.Clarte(new Color32(231, 231, 231, 255)), 0.80f, 0.01f);
        b.Egal("un gris 80 renvoie 8 %", ControleMatieres.Clarte(new Color32(80, 80, 80, 255)), 0.08f, 0.005f);
        var scene = ControleMatieres.DeLaScene();
        string Dire(System.Collections.Generic.IEnumerable<ControleMatieres.Mesure> l) => string.Join(", ", l.Select(m => $"{m.matiere.name} {m.clarte:0.000}"));
        var fautes = scene.Where(m => ControleMatieres.Faute(m) && !m.intouchable).ToArray();
        b.Vrai("rien à signaler dans la scène Essai", scene.Count > 20 && fautes.Length == 0, $"{scene.Count} matières ; {Dire(fautes)}");
        b.Note("laissées telles quelles, car sur un véhicule ou d'origine : " + Dire(scene.Where(m => ControleMatieres.Faute(m) && m.intouchable)));
        var projet = ControleMatieres.DuProjet();
        b.Vrai("aucun Metallic entre 0 et 1 dans le projet", projet.All(m => m.avis != ControleMatieres.Avis.MetalFlou), Dire(projet.Where(m => m.avis == ControleMatieres.Avis.MetalFlou)));
        b.Vrai("rien à signaler dans le projet", !projet.Any(m => ControleMatieres.Faute(m) && !m.intouchable), Dire(projet.Where(m => ControleMatieres.Faute(m) && !m.intouchable)));
    }
}
