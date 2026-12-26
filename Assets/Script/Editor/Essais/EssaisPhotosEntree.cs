using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Films de l'entrée et de la sortie de voiture, vus de l'extérieur, de l'autre côté et du dessus. Hors de la suite normale.</summary>
public static class EssaisPhotosEntree
{
    // Points de vue dans le repère de la voiture, pour la portière gauche (retournés pour la droite)
    private static readonly (Vector3 oeil, Vector3 cible, float champ)[] Vues =
    {
        (new Vector3(-3.4f, 1.75f, -2.2f), new Vector3(-0.85f, 0.85f, 0f), 42f),   // 0 : de l'extérieur, derrière
        (new Vector3(-2.6f, 1.6f, 2.9f), new Vector3(-0.75f, 0.85f, -0.1f), 42f),  // 1 : de devant
        (new Vector3(-0.9f, 4.6f, -0.3f), new Vector3(-0.85f, 0f, -0.1f), 40f),    // 2 : de dessus
        (new Vector3(0.62f, 1.05f, 0.1f), new Vector3(-0.8f, 0.72f, 0.05f), 78f),  // 3 : depuis le siège passager
    };

    internal static void Prendre(Banc b, Habitacle h, int vue, int cote = -1)
    {
        var (oeil, cible, champ) = Vues[vue];
        if (cote > 0) { oeil.x = -oeil.x; cible.x = -cible.x; }
        b.PhotoMonde(h.transform.TransformPoint(oeil), h.transform.TransformPoint(cible), champ);
    }

    /// <summary>Filme un geste image par image : colonnes = temps, lignes = points de vue.</summary>
    private static async Awaitable Filmer(Banc b, Habitacle h, string nom, int images, float pas, int cote, params int[] vues)
    {
        // Une planche par point de vue : la planche se remplit ligne par ligne
        var geste = b.Joueur.GetComponent<EntreeSortie>();
        b.OuvrirPlanche(300, 270, 6, (images * vues.Length + 5) / 6);
        for (int i = 0; i < images; i++)
        {
            await b.FinImage();
            foreach (int v in vues) Prendre(b, h, v, cote);
            await b.Attendre(pas - Time.deltaTime);
        }
        b.FermerPlanche(nom);
    }

    private static async Awaitable<(Habitacle, EntreeSortie)> Installer(Banc b, Vector3 pieds, float regard)
    {
        await b.Placer(pieds, regard);
        var h = await EssaisVoiture.Auto(b);
        EssaisPhotosVoiture.Eclairer(h);
        return (h, b.Joueur.GetComponent<EntreeSortie>());
    }

    [Essai("PhotosEntree", 520)]
    public static async Awaitable EntrerGauche(Banc b)
    {
        var (h, geste) = await Installer(b, new Vector3(-92.2f, 0f, -121.5f), 40f);
        await b.Taper(Key.E);
        await b.Jusqua(() => geste.EnCours == EntreeSortie.Phase.Entrer, 5f);
        await Filmer(b, h, "entrer_gauche", 24, 0.1f, -1, 0, 3);
        await b.Attendre(0.6f);
        await b.Taper(Key.E);
        await b.Jusqua(() => geste.EnCours == EntreeSortie.Phase.Ouvrir, 2f);
        await Filmer(b, h, "sortir_gauche", 24, 0.095f, -1, 0, 1);
        EssaisVoiture.Ranger(b, h);
    }

    [Essai("PhotosEntree", 521)]
    public static async Awaitable Vite(Banc b)
    {
        var (h, geste) = await Installer(b, new Vector3(-92.2f, 0f, -121.5f), 40f);
        b.Appuyer(Key.LeftShift);
        await b.Taper(Key.E);
        b.Relacher(Key.LeftShift);
        await b.Jusqua(() => geste.EnCours == EntreeSortie.Phase.Entrer, 5f);
        await Filmer(b, h, "entrer_vite", 15, 0.09f, -1, 0, 3);
        await b.Attendre(1f);
        await b.Taper(Key.E);
        await b.Attendre(0.1f);
        await b.Taper(Key.E);
        await b.Jusqua(() => geste.EnCours != EntreeSortie.Phase.Aucune, 2f);
        await Filmer(b, h, "sortir_vite", 15, 0.09f, -1, 0, 1);
        EssaisVoiture.Ranger(b, h);
    }

    [Essai("PhotosEntree", 522)]
    public static async Awaitable Passager(Banc b)
    {
        var (h, geste) = await Installer(b, new Vector3(-87.8f, 0f, -121.5f), -40f);
        EssaisVoiture.Bloc(new Vector3(-91.35f, 1f, -120f), new Vector3(0.3f, 2f, 5f), Quaternion.identity);
        await b.Taper(Key.E);
        await b.Jusqua(() => geste.EnCours == EntreeSortie.Phase.Entrer, 5f);
        await Filmer(b, h, "entrer_droite", 24, 0.1f, 1, 0, 3);
        await b.Jusqua(() => geste.EnCours == EntreeSortie.Phase.Glisser, 3f);
        b.OuvrirPlanche(420, 330, 4, 4);
        for (int i = 0; i < 16; i++) { await b.FinImage(); b.PhotoMonde(h.transform.TransformPoint(new Vector3(0.1f, 1.16f, 0.62f)), h.transform.TransformPoint(new Vector3(0f, 0.68f, -0.4f)), 92f); await b.Attendre(0.1f - Time.deltaTime); }
        b.FermerPlanche("glisser");
        await b.Attendre(0.6f);
        await b.Taper(Key.E);
        await b.Jusqua(() => geste.EnCours == EntreeSortie.Phase.Ouvrir, 4f);
        await Filmer(b, h, "sortir_droite", 24, 0.095f, 1, 0, 1);
        EssaisVoiture.Ranger(b, h);
    }

    [Essai("PhotosEntree", 523)]
    public static async Awaitable Refus(Banc b)
    {
        var (h, geste) = await Installer(b, new Vector3(-92.2f, 0f, -121.5f), 40f);
        // Des murs trop près des deux côtés, sauf derrière la portière
        EssaisVoiture.Bloc(new Vector3(-91.45f, 1f, -119.2f), new Vector3(0.6f, 2f, 1.6f), Quaternion.identity);
        EssaisVoiture.Bloc(new Vector3(-88.6f, 1f, -120f), new Vector3(0.5f, 2f, 5f), Quaternion.identity);
        await b.Taper(Key.E);
        await b.Jusqua(() => geste.EnCours == EntreeSortie.Phase.Refus, 5f);
        await Filmer(b, h, "refus", 12, 0.13f, -1, 0, 1);
        EssaisVoiture.Ranger(b, h);
    }

    [Essai("PhotosEntree", 524)]
    public static async Awaitable Profil(Banc b)
    {
        await b.Placer(new Vector3(-92.2f, 0f, -124f), 40f);
        var (h, corps) = await EssaisVoiture.AuVolant(b, new Vector3(-90f, 0.05f, -120f));
        EssaisPhotosVoiture.Eclairer(h);
        var geste = b.Joueur.GetComponent<EntreeSortie>();
        // Une voiture garée tout près : la portière ne s'ouvre qu'à moitié
        EssaisVoiture.Bloc(new Vector3(-92.17f, 0.5f, -119.6f), new Vector3(0.6f, 1f, 1.7f), Quaternion.identity);
        await b.Attendre(0.3f);
        await b.Taper(Key.E);
        await b.Jusqua(() => geste.EnCours == EntreeSortie.Phase.Ouvrir, 2f);
        b.Note($"ouverture possible {geste.Porte.AngleLibre():0} degres, cote {geste.Cote}");
        await Filmer(b, h, "sortir_profil", 24, 0.095f, -1, 0, 2);
        EssaisVoiture.Ranger(b, h);
    }

    /// <summary>Relevé du geste : portière, mains, pieds, tête, image par image.</summary>
    [Essai("PhotosMesures", 530)]
    public static async Awaitable Releve(Banc b)
    {
        await b.Placer(new Vector3(-92.2f, 0f, -121.5f), 40f);
        var h = await EssaisVoiture.Auto(b);
        var geste = b.Joueur.GetComponent<EntreeSortie>();
        var corps = b.Joueur.GetComponent<CorpsConducteur>();
        await b.Taper(Key.E);
        for (int i = 0; i < 420; i++)
        {
            await b.FinImage();
            if (geste.Occupe && geste.EnCours != EntreeSortie.Phase.Approche && i % 4 == 0)
                Debug.Log($"[R] {geste.EnCours} t={geste.Temps:0.00} porte={geste.Porte.Angle:0} G={corps.Mains[0].Cible}{(corps.Mains[0].Posee ? "*" : "")} {corps.Mains[0].Manque * 100f:0}cm D={corps.Mains[1].Cible}{(corps.Mains[1].Posee ? "*" : "")} {corps.Mains[1].Manque * 100f:0}cm pieds {corps.Pieds[0].Manque * 100f:0} {corps.Pieds[1].Manque * 100f:0} tete {h.transform.InverseTransformPoint(corps.Corps.Tete.position):0.00} buste {corps.Buste:0} bassin {h.transform.InverseTransformPoint(corps.Corps.Bassin.position):0.00} toit {h.transform.InverseTransformPoint(corps.Corps.Tete.position + corps.Corps.Tete.up * 0.2f).y:0.00}");
            if (i == 210) await b.Taper(Key.E);
        }
        EssaisVoiture.Ranger(b, h);
    }
}
