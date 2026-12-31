using UnityEngine;

public static partial class EssaisLumiere
{
    [Essai("LumTaille", 1400)]
    public static async Awaitable TailleEtTrainees(Banc b)
    {
        // La règle, sans jouer
        var r = new AdapterTaille(); r.Repartir(0.67f); float t = 0f, dernier = -9f, ecart = 99f, bas = 1f;
        for (; t < 60f; t += 0.025f) if (r.Image(0.025f, 0.025f, 0.01f, 1f / 60f, 0.67f)) { ecart = Mathf.Min(ecart, t - dernier); dernier = t; bas = Mathf.Min(bas, r.Taille); }
        b.Vrai("carte trop lente : la taille baisse, jamais sous 50 %, un changement toutes les 2 s au plus", ecart >= 1.99f && bas == 0.5f, $"{ecart:0.00} s, {bas:0.00}");
        dernier = t; int n = 0; ecart = 99f; for (float f = t + 40f; t < f; t += 0.01f) if (r.Image(0.01f, 0.009f, 0.005f, 1f / 60f, 0.67f)) { ecart = Mathf.Min(ecart, t - dernier); dernier = t; n++; }
        b.Vrai("quand elle va bien, la taille remonte tous les 5 s, jusqu'à celle du niveau", n == 4 && ecart >= 4.9f && Mathf.Abs(r.Taille - 0.67f) < 0.001f, $"{n} fois, {ecart:0.0} s, {r.Taille:0.00}");
        n = 0; for (float f = 0f; f < 20f; f += 0.03f) if (r.Image(0.03f, 0.008f, 0.03f, 1f / 60f, 0.67f)) n++;
        b.Egal("processeur trop lent : rien ne change", n, 0);
        b.Vrai("choix de la qualité", ChoixDeQualite.Choisir(true, 61f) == NiveauLumiere.Haute && ChoixDeQualite.Choisir(false, 90f) == NiveauLumiere.Moyenne && ChoixDeQualite.Choisir(true, 50f) == NiveauLumiere.Moyenne && ChoixDeQualite.Choisir(true, 40f) == NiveauLumiere.Basse);

        var h = await EssaisVoiture.Auto(b, SceneEssai.StoreRouge + new Vector3(0f, 0.06f, -40f)); var o = OptionsDuJoueur.Actuelles; var vecteurs = h.GetComponent<VecteursVehicule>();
        try
        {
            JeuNormal(true, 12.3f); b.Joueur.GetComponent<PlayerVehicleInteraction>().MonterToutDeSuite(h.GetComponent<EnterableVehicle>()); await b.Attendre(1f);
            o.tailleDeLImage = 67; TailleImage.Actif = true; await b.Attendre(1f);
            b.Vrai("l'image est calculée à 67 %, puis reconstruite", TailleImage.Reconstruit && Mathf.Abs(TailleImage.Taille - 0.67f) < 0.001f, $"{TailleImage.Taille}");
            b.Vrai("vue droite : la voiture reste nette", vecteurs.Nette);
            for (float f = 0f; f < 0.8f; f += Time.deltaTime) { b.Souris(new Vector2(14f, 0f)); await b.Image(); }
            b.Vrai("la caméra tourne : la voiture rend son vrai mouvement", TailleImage.CameraTourne && !vecteurs.Nette, $"tourne {TailleImage.CameraTourne}, nette {vecteurs.Nette}");
            using (var m = new MesureLumiere(b))
            {
                for (float f = 0f; f < 0.5f; f += Time.deltaTime) { b.Souris(new Vector2(14f, 0f)); await b.Image(); }
                m.Photo("lum_taille_tourne"); await b.Attendre(1f); b.Vrai("puis redevient nette", vecteurs.Nette); m.Photo("lum_taille_67");
                await m.Comparer("Image à 67 % reconstruite (STP)", v => TailleImage.Actif = v, 4, 1f);
                TailleImage.Actif = false; await b.Image(6); m.Photo("lum_taille_100");
            }
            var u = (UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset)UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline; b.Vrai("coupée : le réglage du projet est rendu", !TailleImage.Reconstruit && u.renderScale == 1f, $"{u.renderScale}");
        }
        finally { TailleImage.Actif = false; o.tailleDeLImage = 0; JeuNormal(false); await b.Image(2); }
    }

    [Essai("LumTailleVille", 1401)]
    public static async Awaitable TailleEnVille(Banc b)
    {
        var o = OptionsDuJoueur.Actuelles;
        try
        {
            await SurLAvenue(b, 14f); o.tailleDeLImage = 67; TailleImage.Actif = true; await b.Attendre(1f);
            using var m = new MesureLumiere(b);
            await m.Comparer("Avenue : image à 67 % reconstruite (STP)", v => TailleImage.Actif = v, 5, 1f);
            var h = await EssaisVoiture.Auto(b, b.Pos + b.Joueur.transform.forward * 6f + Vector3.up * 0.1f); b.Joueur.GetComponent<PlayerVehicleInteraction>().MonterToutDeSuite(h.GetComponent<EnterableVehicle>()); await b.Attendre(1.5f);
            await m.Comparer("Avenue, au volant : image à 67 % reconstruite (STP)", v => TailleImage.Actif = v, 5, 1f); m.Photo("lum_taille_avenue");
        }
        finally { TailleImage.Actif = false; o.tailleDeLImage = 0; }
    }
}
