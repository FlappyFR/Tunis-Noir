using UnityEngine;
using UnityEngine.InputSystem;

public static partial class EssaisVoiture
{
    // Angle réel de la main sur le cercle, mesuré sur les os
    private static float CadranReel(Habitacle h, CorpsConducteur corps, int c)
    {
        h.PointDuVolant(0f, out var haut, out var dehors, out var tangente, out _);
        Vector3 d = b_(corps, c, HumanBodyBones.LeftMiddleProximal, HumanBodyBones.RightMiddleProximal) - (haut - dehors * h.Fiche.rayonDuVolant);
        return Mathf.Atan2(Vector3.Dot(d, tangente), Vector3.Dot(d, dehors)) * Mathf.Rad2Deg;
    }

    [Essai("Volant", 120)]
    public static async Awaitable ButeeAButee(Banc b)
    {
        var (h, corps) = await AuVolant(b);
        var mains = b.Joueur.GetComponent<MainsVolant>();
        int sansMain = 0, croise = 0, tenues = 0; float pire = 0f, pireVitesse = 0f, glisse = 0f; string ou = "";
        var trace = new System.Text.StringBuilder();
        Vector3[] avant = new Vector3[2];
        float angleAvant = h.AngleVolant; float[] cadranAvant = { CadranReel(h, corps, 0), CadranReel(h, corps, 1) };
        async Awaitable Suivre(int images)
        {
            for (int i = 0; i < images; i++)
            {
                await b.FinImage();
                trace.AppendLine($"{Time.frameCount} volant {h.AngleVolant,5:0} v {h.VitesseVolant,5:0} | G {mains.Etat(0),-8} {mains.Cadran(0),5:0} réel {CadranReel(h, corps, 0),5:0} écart {MainAuVolant(h, corps, 0) * 100f:0.0} manque {corps.Mains[0].Manque * 100f:0.0} | D {mains.Etat(1),-8} {mains.Cadran(1),5:0} réel {CadranReel(h, corps, 1),5:0} écart {MainAuVolant(h, corps, 1) * 100f:0.0} manque {corps.Mains[1].Manque * 100f:0.0}");
                bool tient0 = mains.Etat(0) == MainsVolant.EtatMain.Tient, tient1 = mains.Etat(1) == MainsVolant.EtatMain.Tient;
                if (!tient0 && !tient1) sansMain++;
                for (int c = 0; c < 2; c++)
                {
                    float cadran = CadranReel(h, corps, c);
                    if (mains.Etat(c) == MainsVolant.EtatMain.Tient)
                    {
                        tenues++;
                        float e = MainAuVolant(h, corps, c);
                        if (e > pire) { pire = e; ou = $"main {c} à {cadran:0}°"; }
                        if (cadranTenu[c]) glisse = Mathf.Max(glisse, Mathf.Abs(Mathf.DeltaAngle(cadran - cadranAvant[c], h.AngleVolant - angleAvant)));
                    }
                    cadranTenu[c] = mains.Etat(c) == MainsVolant.EtatMain.Tient;
                    cadranAvant[c] = cadran;
                    Vector3 p = corps.Mains[c].Actuelle.poignet;
                    if (avant[c] != Vector3.zero) pireVitesse = Mathf.Max(pireVitesse, (p - avant[c]).magnitude * 60f);
                    avant[c] = p;
                }
                angleAvant = h.AngleVolant;
                // Bras croisés : la main gauche dépasse la droite
                if (mains.Cadran(1) - mains.Cadran(0) < 15f) croise++;
            }
        }
        b.Appuyer(Key.D); await Suivre(90);
        b.Vrai("butée à droite atteinte", h.AngleVolant > 440f, $"{h.AngleVolant:0}°");
        b.Relacher(Key.D); b.Appuyer(Key.A); await Suivre(130);
        b.Vrai("butée à gauche atteinte", h.AngleVolant < -440f, $"{h.AngleVolant:0}°");
        b.Relacher(Key.A); b.Appuyer(Key.D); await Suivre(130);
        System.IO.File.WriteAllText("Logs/volant.txt", trace.ToString());
        b.Note($"{mains.Reprises} reprises, vitesse de main maximale {pireVitesse:0.0} m/s");
        b.Vrai("les mains ont repris le volant plusieurs fois", mains.Reprises is > 8 and < 40, mains.Reprises.ToString());
        b.Vrai("toujours au moins une main sur le volant", sansMain == 0, $"{sansMain} images");
        b.Vrai("aucun bras ne se croise", croise == 0, $"{croise} images");
        b.Vrai("une main qui tient reste à moins de 1,5 cm du volant", pire < 0.015f && tenues > 300, $"{pire * 100f:0.0} cm, {ou}");
        b.Vrai("elle tourne avec lui", glisse < 4f, $"{glisse:0.0}° d'écart en une image");
        b.ToutRelacher();
        int ouvertes = 0, images = 0;
        for (int i = 0; i < 60; i++) { await b.FinImage(); if (Mathf.Abs(h.VitesseVolant) > 100f) { images++; if (mains.Etat(0) == MainsVolant.EtatMain.Glisse && mains.Etat(1) == MainsVolant.EtatMain.Glisse) ouvertes++; } }
        b.Vrai("le volant revient seul : il glisse entre les doigts", images > 5 && ouvertes > images * 0.8f, $"{ouvertes} images sur {images}");
        await b.Attendre(2f);
        b.Vrai("puis les mains sont de nouveau à 9 h 15", Mathf.Abs(mains.Cadran(0) + 90f) < 16f && Mathf.Abs(mains.Cadran(1) - 90f) < 16f && Mathf.Abs(h.AngleVolant) < 2f, $"{mains.Cadran(0):0}° et {mains.Cadran(1):0}°");
        Ranger(b, h);
    }
    private static readonly bool[] cadranTenu = new bool[2];

    [Essai("Volant", 121)]
    public static async Awaitable UneMain(Banc b)
    {
        var (h, corps) = await AuVolant(b);
        var mains = b.Joueur.GetComponent<MainsVolant>();
        // Vitesse tranquille : petits coups d'accélérateur, tout droit
        b.Appuyer(Key.W); await b.Jusqua(() => h.Conduite.VitesseKmh > 45f, 8f); b.Relacher(Key.W);
        int agite = 0; string quoi = "";
        float t = 0f, pireAv = 0f, pireLat = 0f, pireVol = 0f;
        while (t < 14f && !mains.UneSeuleMain)
        {
            bool gaz = h.Conduite.VitesseKmh < 35f;
            if (gaz) b.Appuyer(Key.W); else b.Relacher(Key.W);
            await b.FinImage(); t += Time.deltaTime;
            if (!mains.EstCalme && t > 1f) { agite++; quoi = $"{h.Conduite.VitesseKmh:0} km/h, a {h.Conduite.AccelerationAvant:0.0} {h.Conduite.AccelerationLaterale:0.0}, volant {h.AngleVolant:0} à {h.VitesseVolant:0}°/s, frein {h.Conduite.Frein:0.00} {h.Conduite.FreinAMain}, mains {mains.Libre(0)} {mains.Libre(1)} {mains.Etat(0)} {mains.Etat(1)}"; }
            pireAv = Mathf.Abs(h.Conduite.AccelerationAvant) > Mathf.Abs(pireAv) ? h.Conduite.AccelerationAvant : pireAv;
            pireLat = Mathf.Max(pireLat, Mathf.Abs(h.Conduite.AccelerationLaterale)); pireVol = Mathf.Max(pireVol, Mathf.Abs(h.AngleVolant));
        }
        b.Note($"une seule main après {t:0.0} s ; {h.Conduite.VitesseKmh:0} km/h, accélération {pireAv:0.0}, côté {pireLat:0.0}, volant {pireVol:0}°, frein {h.Conduite.Frein:0.00} {h.Conduite.FreinAMain}");
        b.Note($"pas calme {agite} fois : {quoi}");
        await b.Attendre(1.8f); await b.FinImage();
        b.Vrai("conduite tranquille : une seule main, à 11 heures", mains.UneSeuleMain && Mathf.Abs(mains.Cadran(0) - (-32f + h.AngleVolant)) < 16f && MainAuVolant(h, corps, 0) < 0.015f, $"{mains.Cadran(0):0}°");
        b.OuvrirPlanche(560, 420, 3, 1);
        EssaisPhotosVoiture.Eclairer(h);
        EssaisPhotosVoiture.Cabine(b, h, 0, 13, 1);
        b.FermerPlanche("une_main");
        b.Appuyer(Key.D);
        float r = await b.Jusqua(() => mains.Etat(1) == MainsVolant.EtatMain.Tient && corps.Mains[1].Posee, 1f);
        b.Vrai("il tourne : l'autre main revient aussitôt", r < 0.45f, $"{r:0.00} s");
        b.ToutRelacher();
        Ranger(b, h);
    }
}
