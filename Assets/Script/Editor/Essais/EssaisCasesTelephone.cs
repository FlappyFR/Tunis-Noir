using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.InputSystem.LowLevel;

/// <summary>Les dernières cases de docs/TELEPHONE.md : la manette, la sauvegarde complète, une photo de groupe.</summary>
public static class EssaisCasesTelephone
{
    private const string G = "TelephoneCases";
    private static readonly Vector3 B = new Vector3(-140f, 0f, -140f);

    private static string Nom(GamepadButton b) => b switch { GamepadButton.South => "A", GamepadButton.East => "B", GamepadButton.West => "X", GamepadButton.North => "Y", GamepadButton.DpadUp => "Haut", GamepadButton.DpadDown => "Bas", GamepadButton.DpadLeft => "Gauche", GamepadButton.DpadRight => "Droite", _ => b.ToString() };

    // Chaque bouton de la manette, téléphone sorti : il agit sur le téléphone ou dans le jeu, jamais les deux
    [Essai(G, 536)]
    public static async Awaitable UneSeuleChoseParBouton(Banc b)
    {
        var doubles = new List<string>(); var telephone = new List<string>(); var jeu = new List<string>();
        foreach (GamepadButton bouton in new[] { GamepadButton.South, GamepadButton.East, GamepadButton.West, GamepadButton.North, GamepadButton.LeftShoulder, GamepadButton.RightShoulder, // les gâchettes : essai « Viser range le téléphone »
            GamepadButton.LeftStick, GamepadButton.RightStick, GamepadButton.DpadUp, GamepadButton.DpadDown, GamepadButton.DpadLeft, GamepadButton.DpadRight, GamepadButton.Select })
        {
            var tel = await EssaisEcranTelephone.Sorti(b);
            if (bouton != GamepadButton.South) tel.Ouvrir("reglages"); // A : il ouvre une application depuis l'accueil
            await b.Attendre(0.3f);
            await b.TaperBouton(GamepadButton.DpadDown); await b.Attendre(0.2f); await b.TaperBouton(GamepadButton.DpadDown); await b.Attendre(0.3f);
            string Tel() => $"{tel.Ouvert} {tel.Ouverte?.Fiche.nom} {tel.Ecran.Page?.Elements.Count} {tel.Ecran.Choisi?.zone.name} {tel.Ecran.Page?.choixVisible} {tel.Lampe.Allumee}";
            var vue = b.Vue.transform;
            float yaw = vue.eulerAngles.y;
            string Jeu() => $"{b.Moteur.AuSol} {b.Moteur.EstAccroupi} {b.Inventaire.CaseVoulue} {b.Etats.Corps?.Nom} {b.Etats.Haut?.Nom} {Mathf.Abs(Mathf.DeltaAngle(yaw, vue.eulerAngles.y)) > 3f}";
            string t0 = Tel(), j0 = Jeu(), quoi = "";
            b.Bouton(bouton, true);
            bool leJeu = false, leTel = false;
            for (int i = 0; i < 8; i++) { await b.Image(); leJeu |= Jeu() != j0; leTel |= Tel() != t0; if (Jeu() != j0 && quoi == "") quoi = $"{j0} puis {Jeu()}"; }
            b.Bouton(bouton, false);
            for (int i = 0; i < 24; i++) { await b.Image(); leJeu |= Jeu() != j0; leTel |= Tel() != t0; if (Jeu() != j0 && quoi == "") quoi = $"{j0} puis {Jeu()}"; }
            if (leTel) { telephone.Add(Nom(bouton)); b.Note($"{Nom(bouton)} : {t0} puis {Tel()}"); }
            if (leJeu) jeu.Add(Nom(bouton));
            if (leTel && leJeu) doubles.Add($"{bouton} ({quoi})");
            await b.Attendre(0.3f);
        }
        b.Note("Pour le téléphone : " + string.Join(", ", telephone) + ". Pour le jeu : " + string.Join(", ", jeu));
        b.Vrai("Aucun bouton de la manette ne fait deux choses à la fois", doubles.Count == 0, string.Join(" ; ", doubles));
        b.Vrai("A, B et la croix sont bien au téléphone", telephone.Contains("A") && telephone.Contains("B") && telephone.Contains("Haut") && telephone.Contains("Bas"), string.Join(", ", telephone));
    }

    // Avec les seules flèches (croix de la manette ou clavier, le même chemin dans le code), on atteint chaque bouton de chaque application
    [Essai(G, 537)]
    public static async Awaitable ToutAtteindreAuxFleches(Banc b)
    {
        var tel = await EssaisEcranTelephone.Sorti(b);
        Messagerie.EnvoyerTexte(Repertoire.Trouver("slim"), "Tu es où ?"); await b.Attendre(0.3f);
        var manque = new List<string>(); int total = 0;
        foreach (var a in tel.Applications)
        {
            tel.AllerAccueil(); await b.Attendre(0.15f);
            tel.Ouvrir(a); await b.Attendre(0.35f);
            var page = tel.Ecran.Page;
            if (tel.Ouverte != a || page == null || page.Elements.Count == 0) continue;
            var vus = new HashSet<int> { 0 }; var aVoir = new Queue<int>(); aVoir.Enqueue(0);
            while (aVoir.Count > 0)
            {
                int i = aVoir.Dequeue();
                foreach (var sens in new[] { ActionTelephone.Haut, ActionTelephone.Bas, ActionTelephone.Gauche, ActionTelephone.Droite })
                {
                    if (i >= page.Elements.Count || page.Elements[i].regler != null && (sens is ActionTelephone.Gauche or ActionTelephone.Droite)) continue;
                    page.choixVisible = i;
                    tel.Ecran.Recevoir(sens);
                    if (page.choixVisible >= 0 && vus.Add(page.choixVisible)) aVoir.Enqueue(page.choixVisible);
                }
            }
            total += page.Elements.Count;
            for (int i = 0; i < page.Elements.Count; i++) if (!vus.Contains(i)) manque.Add($"{a.Fiche.nom} : {page.Elements[i].zone.name}");
        }
        b.Vrai($"{tel.Applications.Count} applications, {total} boutons : tous atteints aux flèches", manque.Count == 0 && total > 40, string.Join(" ; ", manque.Take(8)));
        tel.AllerAccueil();
    }

    // Une photo, un fond, une conversation, des réglages, un réveil : relu, tout est identique au caractère près
    [Essai(G, 538)]
    public static async Awaitable ToutSauvegarder(Banc b)
    {
        var tel = await EssaisEcranTelephone.Sorti(b);
        HeureJeu.Regler(3, 15f); Messagerie.Recaler(); Portefeuille.Recaler(); Climat.Recaler(); MessagerieChut.Recaler(); CanauxDeChut.Recaler();
        EtatTelephone.Actuel.reglages.mode = 1;
        tel.Ouvrir("photos"); await b.Jusqua(() => tel.Appareil.Actif && tel.Main.Pret, 2f); await b.Attendre(0.4f);
        for (int i = 0; i < 2; i++)
        {
            int n = AlbumPhotos.Toutes.Count;
            b.Vue.Orienter(i * 80f, 2f); await b.Attendre(0.9f);
            b.ClicGauche(true); await b.Attendre(0.06f); b.ClicGauche(false);
            await b.Jusqua(() => AlbumPhotos.Toutes.Count > n, 3f);
        }
        tel.AllerAccueil(); await b.Attendre(0.2f);
        var slim = Repertoire.Trouver("slim");
        Messagerie.EnvoyerTexte(slim, "Regarde ça"); Messagerie.EnvoyerPhoto(slim, AlbumPhotos.Toutes[0].nom);
        Messagerie.Dire(slim, "Bien reçu", 0.1f);
        HeureJeu.Avancer(0.5d); await b.Attendre(0.4f);
        var r = EtatTelephone.Actuel.reglages;
        (r.fondAccueil, r.fondVerrou, r.apparence, r.accent, r.coque, r.sonnerie, r.volume) = ("photo:" + AlbumPhotos.Toutes[1].nom, "4", 0, 2, 3, 1, 4);
        tel.ReglagesChanges();
        int messages = Messagerie.De(slim).messages.Count;
        // Sans l'heure, qui avance toute seule
        static string Lire() => Regex.Replace(File.ReadAllText(EtatTelephone.Fichier), "\"(heure|dernierUsage)\": [0-9.E+-]+", "");
        EtatTelephone.Enregistrer(); string avant = Lire();
        EtatTelephone.Charger(); EtatTelephone.Enregistrer(); string apres = Lire();
        int k = 0; while (k < avant.Length && k < apres.Length && avant[k] == apres[k]) k++;
        b.Vrai($"Sauvegarder, recharger, sauvegarder : le même fichier ({avant.Length} caractères)", avant == apres, avant == apres ? "" : avant.Substring(Mathf.Max(0, k - 60), Mathf.Min(140, avant.Length - Mathf.Max(0, k - 60))));
        b.Vrai($"La conversation est là ({messages} messages), et ses photos s'affichent", messages >= 3 && Messagerie.De(Repertoire.Trouver("slim")).messages.Count == messages && AlbumPhotos.Toutes.Count == 2 && AlbumPhotos.Toutes.All(p => tel.Image(p.nom) != null));
        r = EtatTelephone.Actuel.reglages;
        b.Vrai("Fonds et réglages identiques", r.fondAccueil == "photo:" + AlbumPhotos.Toutes[1].nom && tel.Fond(r.fondAccueil, out bool perdu) != null && !perdu && r is { fondVerrou: "4", accent: 2, coque: 3, sonnerie: 1, volume: 4 });
    }

    [Essai(G, 539)]
    public static async Awaitable DeuxPersonnesEtUneVoiture(Banc b)
    {
        await EssaisNotifications.Poche(b);
        var h = await EssaisVoiture.Auto(b, B + new Vector3(0f, 0.05f, 12f), 90f);
        var tel = await EssaisEcranTelephone.Sorti(b);
        GensDEssai.Creer(B + new Vector3(-1f, 0f, 7f), 180f, "Un"); GensDEssai.Creer(B + new Vector3(0.9f, 0f, 7.5f), 200f, "Deux"); GensDEssai.Creer(B + new Vector3(4.2f, 0f, 9f), 180f, "Cache");
        var mur = GameObject.CreatePrimitive(PrimitiveType.Cube); mur.transform.position = B + new Vector3(3.8f, 1.25f, 7.6f); mur.transform.localScale = new Vector3(2f, 2.5f, 0.2f);
        HeureJeu.Regler(3, 15f); Messagerie.Recaler();
        b.Vue.Orienter(0f, 2f); EtatTelephone.Actuel.reglages.mode = 1;
        tel.Ouvrir("photos"); await b.Jusqua(() => tel.Appareil.Actif && tel.Main.Pret, 2f); await b.Attendre(0.8f);
        int n = AlbumPhotos.Toutes.Count;
        b.ClicGauche(true); await b.Attendre(0.06f); b.ClicGauche(false);
        await b.Jusqua(() => AlbumPhotos.Toutes.Count > n, 3f);
        var f = AlbumPhotos.Toutes.Count > n ? AlbumPhotos.Toutes[^1] : null;
        if (f != null) File.Copy(Path.Combine(EtatTelephone.Dossier, "photos", f.nom + ".jpg"), "Logs/Photos/photo_groupe.jpg", true);
        b.Vrai("Les deux personnes et la voiture sont sur la photo", f != null && f.personnes.Contains("Un") && f.personnes.Contains("Deux") && f.vehicules.Count == 1, f == null ? "pas de photo" : string.Join(", ", f.personnes) + " + " + string.Join(", ", f.vehicules));
        b.Vrai("La personne derrière le mur n'y est pas", f != null && !f.personnes.Contains("Cache"));
        Object.Destroy(mur); tel.RangerTout(true); GensDEssai.Vider(); EssaisVoiture.Ranger(b, h); await b.Attendre(0.3f);
    }

    // Battu par quelqu'un : une partie de ses espèces peut disparaître, jamais son compte. Tombé tout seul : rien
    [Essai(G, 542)]
    public static async Awaitable BattuPuisVole(Banc b)
    {
        await EssaisNotifications.Poche(b);
        int volee = 0; while (Hasard.De("banque battu", 5, volee) >= 0.6f) volee++;
        int sauve = 0; while (Hasard.De("banque battu", 5, sauve) < 0.6f) sauve++;
        var auteur = GensDEssai.Creer(b.Pos + Vector3.forward * 4f, 180f, "Voleur").gameObject;
        async Awaitable<(long perdu, long compte)> Battre(int heure, GameObject par)
        {
            HeureJeu.Regler(5, heure + 0.2f); Messagerie.Recaler(); Portefeuille.Recaler(); Climat.Recaler(); MessagerieChut.Recaler(); CanauxDeChut.Recaler();
            long especes = Portefeuille.Especes, compte = Portefeuille.Compte;
            b.Sante.RecevoirDegats(500f, par);
            await b.Attendre(0.4f);
            var r = (especes - Portefeuille.Especes, compte - Portefeuille.Compte);
            await b.Jusqua(() => !b.Sante.EstHorsDeCombat && b.Moteur.enabled && b.Etats.Corps == null, 20f); await b.Attendre(0.5f);
            return r;
        }
        long avant = Portefeuille.Especes;
        var a = await Battre(volee, auteur);
        b.Vrai("Battu par quelqu'un : 40 % de ses espèces, son compte est intact", avant > 0 && Mathf.Abs(a.perdu - avant * 0.4f) <= 1f && a.compte == 0, $"{a.perdu} sur {avant} millimes");
        var c = await Battre(sauve, auteur);
        b.Vrai("Pas à chaque fois", c.perdu == 0 && c.compte == 0, c.perdu);
        var d = await Battre(volee, null);
        b.Vrai("Tombé tout seul : rien ne disparaît", d.perdu == 0 && d.compte == 0, d.perdu);
        GensDEssai.Vider();
    }
}
