using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

/// <summary>Le téléphone en voiture et l'application Voitures (docs/TELEPHONE.md, « En voiture » et partie 6).</summary>
public static class EssaisVoituresTelephone
{
    private const string G = "TelephoneVoiture";

    /// <summary>Le joueur au volant, moteur tournant, téléphone encore dans la poche.</summary>
    private static async Awaitable<(Habitacle h, Telephone t, GestesHabitacle g, CorpsConducteur c)> AuVolant(Banc b, float yaw = 0f)
    {
        var t = await EssaisNotifications.Poche(b);
        var h = await EssaisVoiture.Auto(b, null, yaw);
        b.Joueur.GetComponent<PlayerVehicleInteraction>().MonterToutDeSuite(h.GetComponent<EnterableVehicle>());
        await b.Attendre(2.2f); // contact, frein à main, mains sur le volant
        return (h, t, b.Joueur.GetComponent<GestesHabitacle>(), b.Joueur.GetComponent<CorpsConducteur>());
    }

    private static void Voir(Banc b, Habitacle h, Vector3 de, Vector3 vers, float champ) => b.PhotoMonde(h.transform.TransformPoint(de), h.transform.TransformPoint(vers), champ);
    private static readonly Vector3 Siege = new Vector3(0.62f, 1.12f, -0.15f), Yeux = new Vector3(-0.37f, 1.20f, -0.12f), Dos = new Vector3(-0.10f, 1.18f, -0.45f), Tel = new Vector3(0.085f, 0.93f, 0.42f);

    private static async Awaitable Fin(Banc b, Habitacle h, Telephone t) { t.RangerTout(true); EssaisVoiture.Ranger(b, h); await b.Attendre(0.3f); }

    [Essai(G, 490)]
    public static async Awaitable SurLeSupport(Banc b)
    {
        var (h, t, g, c) = await AuVolant(b);
        EssaisPhotosVoiture.Eclairer(h);
        b.Vrai("la voiture a un support, vide", t.AuVolant.Support != null && !t.AuVolant.Support.Pose && t.AuVolant.Conduit && !t.Ouvert);
        b.OuvrirPlanche(520, 420, 4, 3);
        await b.FinImage(); Voir(b, h, Siege, Tel, 60f);
        await b.Taper(Key.F);
        float debut = Time.time;
        b.Vrai("ouvert tout de suite, écran encore éteint", t.Ouvert && !t.EcranAllume);
        for (int i = 0; i < 5; i++) { await b.Attendre(0.15f); await b.FinImage(); Voir(b, h, i % 2 == 0 ? Siege : Dos, Tel, 60f); }
        await b.Jusqua(() => t.EcranAllume, 3f);
        b.Vrai("poche, support, puis l'écran s'allume au contact du doigt", t.EcranAllume && t.AuVolant.Support.Pose && g.AuTelephone, $"{Time.time - debut:0.00} s");
        await b.Attendre(0.35f); await b.FinImage();
        Voir(b, h, Siege, Tel, 55f); Voir(b, h, Yeux, Tel, 45f); Voir(b, h, new Vector3(0.05f, 1.08f, 0.10f), Tel, 40f); Voir(b, h, new Vector3(-0.15f, 0.98f, 0.05f), Tel, 35f);
        b.Vrai("la main atteint l'écran", g.EcartDuDoigt < 0.012f, $"{g.EcartDuDoigt * 100f:0.0} cm");
        b.Vrai("à l'arrêt : la vue agrandie est là, la caméra ne change pas", t.Vue.Montee > 0.95f && !t.AuVolant.Roule);
        // Il choisit aux flèches : la voiture ne bouge pas
        var choisi = t.Ecran.Choisi;
        b.Appuyer(Key.UpArrow); await b.Attendre(0.6f); b.Relacher(Key.UpArrow);
        b.Vrai("la flèche du haut ne fait pas avancer la voiture", h.Conduite.VitesseKmh < 1f && Mathf.Abs(h.Conduite.Voiture.ThrottleInput) < 0.01f, $"{h.Conduite.VitesseKmh:0.0} km/h");
        b.Ecran("telephone_voiture_ecran");
        await b.Attendre(0.1f);
        await b.Taper(Key.F);
        await b.Jusqua(() => c.Mains[1].Cible == MainsVolant.Cercle && c.Mains[1].Posee, 2f);
        b.Vrai("F : l'écran s'éteint, la main revient au volant", !t.Ouvert && !t.EcranAllume && c.Mains[1].Cible == MainsVolant.Cercle && t.AuVolant.Support.Pose);
        debut = Time.time;
        await b.Taper(Key.F);
        await b.Jusqua(() => t.EcranAllume, 2f);
        b.Vrai("la fois suivante, il est déjà là : moins d'une demi-seconde", t.EcranAllume && Time.time - debut < 0.55f, $"{Time.time - debut:0.00} s");
        await b.FinImage(); Voir(b, h, Yeux, Tel, 45f);
        b.FermerPlanche("telephone_voiture_support");
        await Fin(b, h, t);
    }

    private static void Lancer(Habitacle h, float kmh) => h.Conduite.Corps.linearVelocity = h.transform.forward * (kmh / 3.6f);
    // Il prend cette vitesse sans secousse (0,5 g), puis la garde
    private static async Awaitable Rouler(Banc b, Habitacle h, float kmh, float secondes)
    {
        float v = Vector3.Dot(h.Conduite.Corps.linearVelocity, h.transform.forward) * 3.6f;
        for (float t0 = Time.time; Time.time - t0 < secondes || Mathf.Abs(v - kmh) > 0.1f;) { v = Mathf.MoveTowards(v, kmh, 18f * Time.deltaTime); Lancer(h, v); await b.Image(); }
    }

    [Essai(G, 491)]
    public static async Awaitable EnRoulantAppelsSeulement(Banc b)
    {
        var (h, t, g, c) = await AuVolant(b);
        await b.Taper(Key.F);
        await b.Jusqua(() => t.EcranAllume, 3f);
        t.Ouvrir("reglages");
        await b.Attendre(0.4f);
        var page = t.Ecran.Page;
        b.Vrai("à l'arrêt, tout s'ouvre", t.Ouverte != null && t.Ouverte.Fiche.cle == "reglages" && t.Ouverte.Page == page);
        await Rouler(b, h, 50f, 0.9f);
        b.Vrai("à 50 km/h, l'application attend l'arrêt", t.AuVolant.Roule && t.Ouvert && t.Ecran.Page != page && t.Ouverte.Fiche.cle == "reglages", $"{h.Conduite.VitesseKmh:0} km/h");
        b.Ecran("telephone_voiture_50");
        await Rouler(b, h, 25f, 0.2f);
        t.AllerAccueil(0); await Rouler(b, h, 25f, 0.3f);
        await EssaisEcranTelephone.Copier(b, t, "voiture_en_route");
        t.Ouvrir("reglages");
        await Rouler(b, h, 25f, 0.8f);
        b.Vrai("la main est revenue au volant", !g.AuTelephone && c.Mains[1].Cible == MainsVolant.Cercle);
        // Un appel arrive : F décroche, en mains libres
        t.Appels.Recevoir(Repertoire.Trouver("slim"));
        await Rouler(b, h, 25f, 0.8f);
        b.Vrai("il sonne sur le support", t.Appels.Entrant && t.EcranAllume);
        b.Appuyer(Key.F); await b.Image(); await b.Image(); b.Relacher(Key.F);
        await Rouler(b, h, 25f, 1.1f);
        b.Vrai("F décroche en mains libres", t.Appels.EnCours && !t.Appels.Entrant && t.AuVolant.EnLigne && !t.Main.MainPrise);
        b.Vrai("les deux mains au volant pendant l'appel", c.Mains[0].Cible == MainsVolant.Cercle && c.Mains[1].Cible == MainsVolant.Cercle);
        await EssaisEcranTelephone.Copier(b, t, "voiture_appel");
        b.Appuyer(Key.F); await b.Image(); await b.Image(); b.Relacher(Key.F);
        await Rouler(b, h, 25f, 1.2f);
        b.Vrai("F raccroche", !t.AuVolant.EnLigne && !t.Appels.EnCours, $"en ligne {t.AuVolant.EnLigne}, appel {t.Appels.EnCours}");
        // À l'arrêt, elle revient au même endroit
        if (!t.Ouvert) { b.Appuyer(Key.F); await b.Image(); await b.Image(); b.Relacher(Key.F); }
        t.Ouvrir("reglages");
        await Rouler(b, h, 25f, 0.3f);
        await Rouler(b, h, 0f, 0.8f);
        b.Vrai("à l'arrêt, elle revient", !t.AuVolant.Roule && t.Ouverte != null && t.Ouverte.Fiche.cle == "reglages" && t.Ecran.Page == t.Ouverte.Page);
        await Fin(b, h, t);
    }

    [Essai(G, 492)]
    public static async Awaitable AttendreDansLaVoiture(Banc b)
    {
        HeureJeu.Regler(1, 14f);
        Messagerie.Recaler();
        var (h, t, g, c) = await AuVolant(b);
        EssaisPhotosVoiture.Eclairer(h);
        var repos = b.Joueur.GetComponent<PasserLeTemps>();
        Lancer(h, 20f); await b.Image(); await b.Image();
        b.Vrai("refusé en roulant", !repos.Commencer(3d, out string raison) && raison.StartsWith("Arrêtez"), raison);
        await Rouler(b, h, 0f, 0.4f);
        b.Vrai("accepté à l'arrêt", repos.Commencer(9d, out raison) && repos.Ou == PasserLeTemps.Endroit.Voiture, raison);
        b.OuvrirPlanche(480, 420, 4, 2);
        for (int i = 0; i < 6; i++) { await b.Attendre(i < 3 ? 0.55f : 0.7f); await b.FinImage(); Voir(b, h, new Vector3(0.42f, 1.10f, 0.30f), new Vector3(-0.36f, 0.84f, -0.18f), 74f); }
        b.Vrai("le temps passe, moteur coupé, yeux fermés", repos.Actuelle == PasserLeTemps.Etape.Passe && !h.Conduite.MoteurAllume && b.Joueur.GetComponent<Clignement>().Plisse > 0.9f, $"{repos.Actuelle} {HeureJeu.Texte}");
        await b.Jusqua(() => !repos.EnCours, 9f);
        b.Vrai("il est 23 h, il se réveille", HeureJeu.Heure is >= 23f and < 23.1f && repos.ArretePar == "", HeureJeu.Texte);
        await b.Attendre(0.6f); await b.FinImage(); Voir(b, h, new Vector3(0.42f, 1.10f, 0.30f), new Vector3(-0.36f, 0.84f, -0.18f), 74f);
        await b.Jusqua(() => h.Conduite.MoteurAllume, 4f);
        await b.Jusqua(() => c.Mains[1].Cible == MainsVolant.Cercle && c.Mains[1].Posee, 3f);
        b.Vrai("il remet le contact et reprend le volant, siège redressé", h.Conduite.MoteurAllume && c.Mains[0].Cible == MainsVolant.Cercle && c.Mains[1].Cible == MainsVolant.Cercle && c.DossierEnPlus == 0f);
        await b.FinImage(); Voir(b, h, new Vector3(0.42f, 1.10f, 0.30f), new Vector3(-0.36f, 0.84f, -0.18f), 74f);
        b.FermerPlanche("telephone_voiture_repos");
        // Il accélère : l'attente s'arrête à l'heure juste
        repos.Commencer(10d, out _);
        await b.Jusqua(() => repos.Avancement > 0.3f, 8f);
        b.Appuyer(Key.W); await b.Attendre(0.3f); b.Relacher(Key.W);
        b.Vrai("accélérer le réveille", !repos.EnCours && repos.Passees > 0.5d && repos.Passees < 9.5d, $"{repos.Passees:0.0} h");
        await Fin(b, h, t);
    }

    [Essai(G, 493)]
    public static async Awaitable LApplicationVoitures(Banc b)
    {
        HeureJeu.Regler(1, 15.4f);
        Messagerie.Recaler();
        var t = await EssaisNotifications.Poche(b);
        var h = await EssaisVoiture.Auto(b, b.Pos + new Vector3(6f, 0f, 8f), 35f);
        await b.Attendre(0.6f);
        b.Cliche("voiture_carthago", h.transform.TransformPoint(new Vector3(-3.6f, 1.15f, 4.4f)), h.transform.TransformPoint(new Vector3(-0.05f, 0.52f, 0.15f)), 40f, 2048, 1120);
        var m = h.gameObject.AddComponent<VoitureDuJoueur>();
        m.Nommer("essai", "", "214 TUN 3075");
        var v = m.Fiche;
        b.Vrai("une seule fois dans la liste", MesVoitures.Toutes.Count(x => x.objet == m) == 1 && MesVoitures.Toutes.All(x => x.cle != "voiture" || x.objet != null));
        b.Vrai("elle est à son nom", v != null && v.plaque == "214 TUN 3075" && v.nom != "" && v.carrosserie == "Intacte" && v.vitres == "Intactes" && v.portieres == "En état", $"{v?.nom}, {v?.carrosserie}, {v?.vitres}, {v?.portieres}, {v?.pneus}");
        t.Sortir(); await b.Jusqua(() => t.Pret, 2f);
        t.Ouvrir("voitures"); await b.Attendre(0.4f);
        await EssaisEcranTelephone.Copier(b, t, "voitures_liste");
        EssaisEcranTelephone.Element(t, "Voiture essai").valider(); await b.Attendre(0.4f);
        await EssaisEcranTelephone.Copier(b, t, "voitures_fiche");
        // À distance
        var e = h.GetComponent<EquipementVoiture>();
        b.Vrai("verrouiller : clignotants", MesVoitures.Verrouiller(v, true, b.Pos) && e.Signale && v.verrouillee);
        await b.Attendre(0.6f);
        b.Vrai("faire sonner : klaxon et feux pendant 3 s", MesVoitures.FaireSonner(v, b.Pos) && e.Appelle);
        await b.Attendre(0.15f); bool sonne = e.Klaxonne; await b.Attendre(3f);
        b.Vrai("puis plus rien", sonne && !e.Appelle && !e.Klaxonne);
        b.Vrai("trop loin : refusé", !MesVoitures.Verrouiller(v, false, b.Pos + Vector3.right * 60f) && MesVoitures.FaireSonner(v, h.transform.position + Vector3.right * 70f) && !MesVoitures.FaireSonner(v, b.Pos + Vector3.right * 120f));
        e.Appeler(0f);
        // Nom
        MesVoitures.Renommer(v, "  La vieille dame du quartier "); b.Vrai("nom changé, 16 lettres au plus", v.nom == "La vieille dame ".Trim() || v.nom.Length == 16, v.nom);
        // Volée : l'application montre encore l'ancienne place
        Vector3 place = v.place;
        h.Conduite.Corps.position = h.transform.position = place + new Vector3(60f, 0f, 0f);
        await b.Attendre(0.3f);
        b.Vrai("déplacée sans lui : toujours l'ancien endroit", (v.place - place).magnitude < 0.01f && MesVoitures.Distance(v, b.Pos) < 15f);
        // Dégâts
        h.GetComponent<VehicleGlassDamage>().BriserLaVitre("Glass_Door_L", h.transform.TransformPoint(new Vector3(-0.8f, 1.1f, 0f)), h.transform.right * 4f); await b.Attendre(0.2f);
        m.Relever(); b.Vrai("vitres cassées", v.vitres.Contains("cassée"), v.vitres);
        t.RangerTout(true);
        // Repère
        RepereDeLieu.Montrer("essai", b.Pos + b.Joueur.transform.forward * 90f);
        await b.Attendre(0.7f); await b.FinImage(); b.Ecran("voitures_repere"); await b.Attendre(0.3f);
        b.Vrai("repère à 90 m", RepereDeLieu.Montre == "essai" && Mathf.Abs(RepereDeLieu.Distance - 90f) < 2f, $"{RepereDeLieu.Distance:0} m");
        RepereDeLieu.Montrer("essai", b.Pos + b.Joueur.transform.forward * 29f);
        await b.Attendre(0.2f);
        b.Vrai("à 30 m, plus rien", RepereDeLieu.Montre == "");
        EssaisVoiture.Ranger(b, h);
        await b.Attendre(0.2f);
    }

    [Essai(G, 495)]
    public static async Awaitable ALaManetteEnVoiture(Banc b)
    {
        var (h, t, g, c) = await AuVolant(b);
        var radio = h.GetComponent<EmetteurRadio>();
        if (!radio.Allumee) radio.Basculer();
        await b.Attendre(0.3f);
        var station = radio.Station; int cran = radio.Cran;
        await b.TaperBouton(GamepadButton.West);
        await b.Jusqua(() => t.EcranAllume, 3f);
        b.Vrai("X ouvre le téléphone", t.Ouvert && t.EcranAllume);
        await b.Attendre(0.4f);
        var avant = t.Ecran.Choisi;
        await b.TaperBouton(GamepadButton.DpadRight); await b.Attendre(0.2f);
        await b.TaperBouton(GamepadButton.DpadUp); await b.Attendre(0.2f);
        b.Vrai("la croix choisit à l'écran, pas la radio", t.Ecran.Choisi != null && t.Ecran.Choisi != avant && radio.Station == station && radio.Cran == cran);
        t.Ouvrir("reglages"); await b.Attendre(0.5f);
        await b.TaperBouton(GamepadButton.South);
        b.Vrai("A n'est pas le frein à main", !h.Conduite.FreinAMain);
        await b.Attendre(0.5f);
        await b.TaperBouton(GamepadButton.West); await b.Attendre(0.5f);
        b.Vrai("X le range", !t.Ouvert);
        await b.TaperBouton(GamepadButton.DpadRight); await b.Attendre(1.2f);
        b.Vrai("téléphone rangé, la croix règle de nouveau la radio", radio.Station != station, radio.Station.Nom);
        await Fin(b, h, t);
    }

    [Essai(G, 496)]
    public static async Awaitable AppelPortieresEtPhoto(Banc b)
    {
        var (h, t, g, c) = await AuVolant(b, 90f);
        EssaisPhotosVoiture.Eclairer(h);
        // Une photo depuis le support
        await b.Taper(Key.F); await b.Jusqua(() => t.EcranAllume, 3f);
        t.Ouvrir("photos"); await b.Attendre(1.1f);
        int n = AlbumPhotos.Toutes.Count;
        b.OuvrirPlanche(560, 440, 3, 1);
        await b.FinImage(); Voir(b, h, Siege, Tel, 55f); Voir(b, h, new Vector3(-0.25f, 1.05f, 0.02f), Tel, 42f);
        b.FermerPlanche("telephone_voiture_photo");
        b.Ecran("telephone_voiture_viseur"); await b.Attendre(0.3f);
        b.ClicGauche(true); await b.Attendre(0.06f); b.ClicGauche(false);
        await b.Attendre(1f);
        b.Vrai("photo prise depuis le support", AlbumPhotos.Toutes.Count == n + 1 && t.AuVolant.Support.Pose, $"{n} puis {AlbumPhotos.Toutes.Count}");
        await b.Taper(Key.F); await b.Attendre(0.5f);
        // Il descend pendant un appel : l'appel continue à l'oreille
        t.Appels.Recevoir(Repertoire.Trouver("slim")); await b.Attendre(0.4f);
        await b.Taper(Key.F); await b.Jusqua(() => t.AuVolant.EnLigne, 2f);
        await b.Attendre(0.7f);
        b.Vrai("en ligne, mains libres", t.AuVolant.EnLigne && t.Appels.EnCours);
        t.Appels.Dire("Allô ?", 12f);
        await b.Taper(Key.E);
        await b.Jusqua(() => !t.AuVolant.Monte, 7f);
        b.Vrai("il a repris le téléphone du support", !t.AuVolant.Monte && (t.AuVolant.Support == null || !t.AuVolant.Support.Pose));
        await b.Jusqua(() => t.Main.MainPrise && t.EnAppel, 2.5f);
        await b.Attendre(0.7f);
        b.Vrai("dehors, il le porte à l'oreille", t.Appels.EnCours && t.Main.MainPrise && t.Main.Tenu == TelephoneEnMain.Maniere.Oreille, $"appel {t.Appels.EnCours}, main {t.Main.Actuelle}, {t.Main.Tenu}");
        // Il remonte : mains libres
        await b.Taper(Key.E);
        await b.Jusqua(() => t.AuVolant.Conduit && t.AuVolant.EnLigne, 8f);
        await b.Attendre(0.4f);
        b.Vrai("il remonte : l'appel continue en mains libres", t.Appels.EnCours && t.AuVolant.EnLigne && !t.Main.MainPrise, $"appel {t.Appels.EnCours}, en ligne {t.AuVolant.EnLigne}, conduit {t.AuVolant.Conduit}");
        t.Appels.Raccrocher(); await b.Attendre(0.4f);
        await Fin(b, h, t);
    }

    [Essai(G, 494)]
    public static async Awaitable LeDepannage(Banc b)
    {
        HeureJeu.Regler(1, 10f);
        Messagerie.Recaler();
        var t = await EssaisNotifications.Poche(b);
        var h = await EssaisVoiture.Auto(b, b.Pos + new Vector3(0f, 0f, 30f), 0f);
        var garage = new GameObject("Garage d'essai").AddComponent<Garage>();
        garage.transform.SetPositionAndRotation(b.Pos + new Vector3(0f, 0f, -45f), Quaternion.Euler(0f, 90f, 0f));
        var m = h.gameObject.AddComponent<VoitureDuJoueur>();
        m.Nommer("essai2", "Mienne", "214 TUN 3075");
        var v = m.Fiche;
        b.Vue.Orienter(90f, 8f);
        await b.Attendre(0.3f);
        long avant = Portefeuille.Compte;
        b.Vrai("dépannage payé avec le compte", MesVoitures.Depanner(v, out _) && Portefeuille.Compte == avant - v.prix && v.prix >= 120000, Portefeuille.Ecrire(v.prix));
        HeureJeu.Avancer(2.9d); await b.Attendre(0.7f);
        b.Vrai("pas avant trois heures", v.depannage >= 0d && (h.transform.position - v.place).magnitude < 1f);
        // Il la regarde : elle ne bouge pas
        b.Vue.Orienter(0f, 8f); await b.Attendre(0.4f);
        HeureJeu.Avancer(0.3d); await b.Attendre(1.3f);
        b.Vrai("jamais sous ses yeux", v.depannage >= 0d && h.transform.position.z > b.Pos.z + 25f, $"{h.transform.position.z - b.Pos.z:0} m");
        // Il tourne le dos à la voiture, pas au garage : ce n'est pas mieux
        b.Vue.Orienter(180f, 8f); await b.Attendre(1.3f);
        b.Vrai("ni à l'arrivée", v.depannage >= 0d);
        b.Vue.Orienter(90f, 8f); await b.Attendre(1.4f);
        b.Vrai("elle est au garage", v.depannage < 0d && (h.transform.position - garage.transform.position).magnitude < 1.5f && (v.place - h.transform.position).magnitude < 1.5f && v.sante > 0.99f, $"{(h.transform.position - garage.transform.position).magnitude:0.0} m");
        b.Vrai("une notification le dit", t.Notifications.EnAttente.Count > 0);
        // Compte vide : une facture
        Portefeuille.Debiter("Essai", Portefeuille.Compte, Portefeuille.Categorie.Divers);
        int factures = Portefeuille.Factures.Count;
        b.Vrai("compte vide : le prix devient une facture", MesVoitures.Depanner(v, out _) && Portefeuille.Factures.Count == factures + 1 && Portefeuille.Compte == 0);
        // Volée entre-temps
        h.Conduite.Corps.position = h.transform.position = v.place + new Vector3(0f, 0f, 60f);
        HeureJeu.Avancer(3.1d); await b.Attendre(0.8f);
        b.Vrai("volée : introuvable, rien à payer", v.depannage < 0d && Portefeuille.Factures.Count == factures);
        Object.Destroy(garage.gameObject);
        EssaisVoiture.Ranger(b, h);
        await b.Attendre(0.2f);
    }
}
