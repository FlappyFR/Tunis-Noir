using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

/// <summary>Prendre des photos, ce qu'elles savent, la galerie (docs/TELEPHONE.md, partie 5).</summary>
public static class EssaisPhotosTelephone
{
    private const string G = "TelephonePhotos";
    private static readonly Vector3 B = new Vector3(-140f, 0f, -140f);

    private static async Awaitable<Telephone> AuViseur(Banc b, float heure = 15f)
    {
        var tel = await EssaisEcranTelephone.Sorti(b);
        HeureJeu.Regler(3, heure); Messagerie.Recaler();
        b.Vue.Orienter(0f, 2f);
        var a = tel.Appareil;
        if (a.Selfie) a.Retourner();
        (a.Flash, a.Retardateur) = (false, false); a.Zoomer(-20f);
        EtatTelephone.Actuel.reglages.mode = 1;
        tel.Ouvrir("photos");
        await b.Jusqua(() => a.Actif && tel.Main.Pret, 2f);
        await b.Attendre(0.4f);
        return tel;
    }

    private static async Awaitable<PhotoPrise> Clic(Banc b, Telephone tel)
    {
        int n = AlbumPhotos.Toutes.Count;
        b.ClicGauche(true); await b.Attendre(0.06f); b.ClicGauche(false);
        await b.Jusqua(() => AlbumPhotos.Toutes.Count > n, 3f);
        return AlbumPhotos.Toutes.Count > n ? AlbumPhotos.Toutes[^1] : null;
    }

    private static void Copie(PhotoPrise p, string nom) { if (p != null) File.Copy(Path.Combine(EtatTelephone.Dossier, "photos", p.nom + ".jpg"), "Logs/Photos/" + nom + ".jpg", true); }

    [Essai(G, 480)]
    public static async Awaitable PrendreUnePhoto(Banc b)
    {
        var tel = await AuViseur(b);
        var a = tel.Appareil;
        GensDEssai.Creer(B + new Vector3(0.6f, 0f, 6f), 180f, "Passant");
        await b.Attendre(0.5f);
        b.Vrai("Le viseur est ouvert, la caméra du jeu reste derrière lui", a.Actif && a.Viseur != null && Vector3.Distance(b.Oeil.transform.position, b.Pos) > 1.2f);
        float cap = b.Vue.Yaw;
        for (int i = 0; i < 8; i++) { b.Souris(new Vector2(18f, 0f), 0f); await b.Image(); }
        b.Souris(Vector2.zero, 0f); await b.Attendre(0.4f);
        b.Vrai($"La souris dirige l'appareil ({Mathf.DeltaAngle(cap, b.Vue.Yaw):0}°, objectif {Mathf.DeltaAngle(cap, a.Oeil.transform.eulerAngles.y):0}°)", Mathf.Abs(Mathf.DeltaAngle(cap, b.Vue.Yaw)) > 4f && Mathf.Abs(Mathf.DeltaAngle(b.Vue.Yaw, a.Oeil.transform.eulerAngles.y)) < 4f);
        b.Vue.Orienter(0f, 2f); await b.Attendre(0.6f);
        await EssaisEcranTelephone.Copier(b, tel, "photos_viseur");
        b.Ecran("photos_jeu"); await b.Attendre(0.3f);
        await b.FinImage();
        b.OuvrirPlanche(560, 620, 4, 2);
        var corps = b.Joueur.GetComponent<Squelette>();
        void Portraits() { Vector3 p = corps.Tete.position + Vector3.down * 0.12f; Quaternion q = b.Joueur.transform.rotation; foreach (var o in new[] { new Vector3(-1.2f, 0.1f, 0.35f), new Vector3(0.5f, 0.1f, 1.5f), new Vector3(-0.6f, 0.25f, -0.9f), new Vector3(-1.6f, -0.1f, 2f) }) b.PhotoMonde(p + q * o, p + q * new Vector3(0f, o.z > 1.8f ? -0.3f : 0f, 0.15f), 42f); }
        Portraits();
        var f = await Clic(b, tel);
        b.Vrai($"Le déclencheur agit en {a.DernierRetard * 1000f:0} ms", f != null && a.DernierRetard < 0.1f);
        Copie(f, "photo_passant");
        var t = f == null ? null : AlbumPhotos.Image(f.nom);
        b.Vrai($"Image de {t?.width} × {t?.height}, dans le dossier de sauvegarde", t != null && t.width == 1080 && t.height == 1440);
        b.Vrai($"Elle sait : {f?.quartier}, {Calendrier.Relatif(f.quand)}, {string.Join(", ", f.personnes)}", f.personnes.Contains("Passant") && System.Math.Abs(f.quand - HeureJeu.Total) < 0.2d);
        // Zoom à la molette, retardateur, selfie
        for (int i = 0; i < 20; i++) { b.Souris(Vector2.zero, 1f); await b.Image(); }
        b.Souris(Vector2.zero, 0f); await b.Image();
        b.Vrai($"Zoom de 1 à 4 ({a.Zoom:0.0})", Mathf.Abs(a.Zoom - 4f) < 0.01f);
        f = await Clic(b, tel); Copie(f, "photo_zoom");
        a.Zoomer(-20f); a.Retourner(); a.Retardateur = true;
        await b.Attendre(1f); await b.FinImage(); Portraits(); b.FermerPlanche("photos_gestes");
        float t0 = Time.time; f = await Clic(b, tel);
        if (f == null) { await b.Jusqua(() => AlbumPhotos.Toutes.Count > 2, 2f); f = AlbumPhotos.Toutes[^1]; }
        b.Vrai($"Retardateur : 3 s ({Time.time - t0:0.0} s), et selfie", Time.time - t0 is > 2.9f and < 3.6f && f.selfie && f.personnes[0] == "moi");
        Copie(f, "photo_selfie");
        a.Retardateur = false; a.Retourner();
        // Le corps suit au-delà de 60°
        await b.Attendre(0.4f); float yaw = b.Yaw;
        b.Vue.Orienter(b.Vue.Yaw + 45f, 2f); await b.Attendre(1f); float petit = Mathf.Abs(Mathf.DeltaAngle(yaw, b.Yaw));
        b.Vue.Orienter(b.Vue.Yaw + 45f, 2f); await b.Attendre(1.6f); float grand = Mathf.Abs(Mathf.DeltaAngle(yaw, b.Yaw));
        b.Vrai($"Le corps suit au-delà de 60° ({petit:0}° puis {grand:0}°), l'objectif est bien dans l'axe ({Mathf.DeltaAngle(b.Vue.Yaw, a.Oeil.transform.eulerAngles.y):0}°)", petit < 15f && grand > 60f && Mathf.Abs(Mathf.DeltaAngle(b.Vue.Yaw, a.Oeil.transform.eulerAngles.y)) < 5f);
        // Rangé, il ne coûte rien
        await b.Taper(Key.F); await b.Attendre(0.6f);
        b.Vrai("Rangé : la caméra du téléphone est éteinte", !a.Actif && !a.Oeil.enabled && a.Viseur == null && !b.Joueur.Cadre);
    }

    [Essai(G, 481)]
    public static async Awaitable CeQueSaitUnePhoto(Banc b)
    {
        var tel = await AuViseur(b);
        var a = tel.Appareil;
        var pres = GensDEssai.Creer(B + new Vector3(-0.6f, 0f, 8f), 180f, "Pres");
        var loin = GensDEssai.Creer(B + new Vector3(1.5f, 0f, 52f), 180f, "Loin");
        var cache = GensDEssai.Creer(B + new Vector3(1.6f, 0f, 9f), 180f, "Cache");
        var mur = GameObject.CreatePrimitive(PrimitiveType.Cube); mur.transform.position = B + new Vector3(1.6f, 0.8f, 7.5f); mur.transform.localScale = new Vector3(1.4f, 1.5f, 0.2f);
        await b.Attendre(0.6f);
        var f = await Clic(b, tel); Copie(f, "photo_muret");
        b.Vrai($"À 8 m : dessus ({a.PartDe(pres) * 100f:0} %)", f.personnes.Contains("Pres"));
        b.Vrai($"Derrière un muret, seule la tête dépasse ({a.PartDe(cache) * 100f:0} %) : ne compte pas", !f.personnes.Contains("Cache"));
        b.Vrai("À 52 m sans zoom : ne compte pas", !f.personnes.Contains("Loin"));
        Object.Destroy(mur); a.Zoomer(4f); b.Vue.Orienter(1.6f, 1f); await b.Attendre(0.7f);
        f = await Clic(b, tel); Copie(f, "photo_loin");
        b.Vrai($"À 52 m avec un zoom de {a.Zoom:0.0} : compte ({a.PartDe(loin) * 100f:0} %)", f.personnes.Contains("Loin"));
        // Avant et après
        a.Zoomer(-20f); b.Vue.Orienter(0f, 2f); GensDEssai.Vider(); await b.Attendre(0.4f);
        HeureJeu.Regler(5, 21f); Messagerie.Recaler(); await b.Attendre(0.3f);
        a.Flash = true;
        f = await Clic(b, tel); Copie(f, "photo_nuit");
        b.Vrai($"Même endroit deux jours plus tard : elle propose de comparer ({f.avant})", f.avant != "");
        a.Flash = false; b.Vue.Orienter(50f, 2f); await b.Attendre(0.6f); f = await Clic(b, tel);
        b.Vrai("Une autre direction : rien à comparer", f.avant == "");
    }

    [Essai(G, 482)]
    public static async Awaitable PhotographierLesGens(Banc b)
    {
        var tel = await AuViseur(b);
        var vus = new System.Collections.Generic.List<FaceALaPhoto>();
        b.OuvrirPlanche(520, 640, 4, 2);
        var cas = new (string nom, float courage, float temperament, bool policier, FaceALaPhoto attendu)[] { ("Sociable", 0.6f, 0.2f, false, FaceALaPhoto.Pose), ("Timide", 0.15f, 0.2f, false, FaceALaPhoto.SeDetourne), ("Fort", 0.7f, 0.9f, false, FaceALaPhoto.SApproche), ("Policier", 0.7f, 0.3f, true, FaceALaPhoto.Interdit) };
        foreach (var c in cas)
        {
            GensDEssai.Vider(); await b.Attendre(0.2f);
            var g = GensDEssai.Blessable(B + new Vector3(0f, 0f, 4.5f), 180f, c.nom, c.courage, c.temperament);
            FichePNJ.De(g.gameObject).Policier = c.policier;
            await b.Attendre(2.1f); await b.FinImage();
            var r = g.GetComponent<ReactionPhoto>();
            Vector3 p = g.transform.position + Vector3.up * 1.35f;
            b.PhotoMonde(p + new Vector3(0.7f, 0.1f, -1.8f), p, 40f); b.PhotoMonde(p + new Vector3(-1.9f, 0.2f, -0.6f), p, 40f);
            if (c.attendu == FaceALaPhoto.SApproche) await b.Attendre(1.6f);
            float d = Vector3.Distance(g.transform.position, b.Pos);
            b.Vrai($"{c.nom} : {(r != null ? r.Actuelle.ToString() : "rien")}, à {d:0.0} m", r != null && r.Actuelle == c.attendu && (c.attendu != FaceALaPhoto.SApproche || d < 3f));
        }
        b.FermerPlanche("photos_gens");
        GensDEssai.Vider();
    }

    [Essai(G, 483)]
    public static async Awaitable LaGalerie(Banc b)
    {
        var tel = await AuViseur(b);
        var a = tel.Appareil;
        for (int i = 0; i < 5; i++) { b.Vue.Orienter(i * 70f, 2f); await b.Attendre(0.9f); await Clic(b, tel); }
        b.Vue.Orienter(0f, 2f); HeureJeu.Regler(7, 11f); Messagerie.Recaler(); await b.Attendre(1.2f); var f = await Clic(b, tel);
        // Flèches et Entrée : le déclencheur est choisi, la galerie est à sa gauche
        await b.Taper(Key.LeftArrow); await b.Taper(Key.Enter); await b.Attendre(0.4f);
        b.Vrai("Galerie ouverte aux flèches, la caméra du téléphone s'éteint", !a.Actif && tel.Ouvert && tel.Main.Tenu == TelephoneEnMain.Maniere.Ecran);
        await EssaisEcranTelephone.Copier(b, tel, "photos_galerie");
        await EssaisEcranTelephone.Viser(b, tel, tel.Ecran.Page.Elements[0]); await EssaisEcranTelephone.Cliquer(b); await b.Attendre(0.4f);
        await EssaisEcranTelephone.Copier(b, tel, "photos_une");
        await EssaisEcranTelephone.Viser(b, tel, tel.Ecran.Page.Elements[1]); await EssaisEcranTelephone.Cliquer(b); await b.Attendre(0.4f);
        await EssaisEcranTelephone.Copier(b, tel, "photos_comparer");
        b.Vrai("Avant et après", f.avant != "");
        await EssaisEcranTelephone.Cliquer(b, true); await b.Attendre(0.3f);
        // Fond d'écran, puis suppression : le fond revient au premier fourni
        var r = EtatTelephone.Actuel.reglages; string avant = r.fondAccueil;
        r.fondAccueil = "photo:" + f.nom; tel.ReglagesChanges();
        b.Vrai("En fond d'écran", tel.Fond(r.fondAccueil, out bool perdu) is { } im && !perdu && im.width == 1080);
        tel.AllerAccueil(); await EssaisEcranTelephone.Copier(b, tel, "photos_fond");
        // Envoyée à un contact, elle apparaît dans la conversation
        tel.Partager("messages", new PartageTelephone { sorte = "photo", fichier = f.nom, texte = "slim" }); await b.Attendre(0.4f);
        await EssaisEcranTelephone.Copier(b, tel, "photos_envoyee");
        b.Vrai("Envoyée à Slim", Messagerie.De(Repertoire.Trouver("slim")).messages.Any(m => m.photo == f.nom) && tel.Image(f.nom) != null);
        // La sauvegarde
        int n = AlbumPhotos.Toutes.Count; EtatTelephone.Enregistrer(); EtatTelephone.Charger();
        b.Vrai("Sauvegarder et recharger : mêmes photos, même fond", AlbumPhotos.Toutes.Count == n && AlbumPhotos.Trouver(f.nom)?.avant == f.avant && EtatTelephone.Actuel.reglages.fondAccueil == "photo:" + f.nom);
        AlbumPhotos.Supprimer(f.nom);
        tel.Fond(EtatTelephone.Actuel.reglages.fondAccueil, out perdu);
        b.Vrai("Supprimée : le fichier aussi, et le fond revient au premier", perdu && !File.Exists(Path.Combine(EtatTelephone.Dossier, "photos", f.nom + ".jpg")));
        EtatTelephone.Actuel.reglages.fondAccueil = avant; tel.ReglagesChanges();
    }
}
