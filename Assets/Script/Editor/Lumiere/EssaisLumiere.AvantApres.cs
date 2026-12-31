using UnityEngine;

public static partial class EssaisLumiere
{
    /// <summary>Le même endroit à la même heure, sans puis avec le travail de docs/LUMIERE.md. « Sans » : ses effets coupés par leurs interrupteurs, sauf la course du soleil et les ombres, qui n'en ont pas.</summary>
    [Essai("PhotosLumiere", 1490)]
    public static async Awaitable AvantApres(Banc b)
    {
        var g = new GameObject("Lampes d'essai").transform;
        void Avec(bool oui)
        {
            ExpositionJeu.Actif = GestionnaireLampes.Actif = ConesDeLumiere.Actif = RefletsDObjectif.Actif = SondesDeReflet.Voiture = oui;
            foreach (var z in Object.FindObjectsByType<ZoneInterieure>(FindObjectsInactive.Include)) z.enabled = oui;
            if (g != null) foreach (var l in g.GetComponentsInChildren<LampeVille>(true)) l.gameObject.SetActive(oui);
        }
        async Awaitable Deux(string nom, float attendre = 1.5f)
        {
            b.OuvrirPlanche(960, 540, 2, 1);
            foreach (bool oui in new[] { false, true }) { Avec(oui); await b.Attendre(attendre); b.PhotoVue(); }
            b.FermerPlanche("avant_apres_" + nom);
        }
        try
        {
            Vector3 p = SceneEssai.PieceSombre, o = SceneEssai.CoinLumiere;
            JeuNormal(true, 12.3f); await b.Placer(p + new Vector3(0.3f, 0.05f, 1.2f), 0f); await Deux("piece", 3f);
            await b.Placer(SceneEssai.RuelleBlanche + new Vector3(0f, 0.05f, -2f), 0f); await Deux("ruelle_midi");
            JeuNormal(true, 22f); for (int i = 0; i < 12; i++) PoserLampe(g, o + new Vector3(i % 2 * 8f, 0f, 6f - i / 2 * 11f), Modele("Lampadaire ancien"));
            await b.Placer(o + new Vector3(4f, 0.05f, -42f), 0f); await Deux("lampadaires", 2.5f);
            foreach (var (nom, heure) in new[] { ("avenue_matin", 9f), ("avenue_crepuscule", 19.6f), ("avenue_nuit", 22f) }) { await SurLAvenue(b, heure); JeuNormal(true, heure); await b.Attendre(0.5f); await Deux(nom, 2.5f); }
        }
        finally { Avec(true); if (g != null) Object.Destroy(g.gameObject); JeuNormal(false); await b.Image(2); }
    }
}
