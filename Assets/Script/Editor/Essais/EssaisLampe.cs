using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

/// <summary>Réglages et Lampe (docs/TELEPHONE.md, parties 7 et 12).</summary>
public static class EssaisLampe
{
    private const string G = "TelephoneLampe";
    private static readonly Vector3 B = new Vector3(-140f, 0f, -140f);
    private static Telephone T(Banc b) => b.Joueur.GetComponent<Telephone>();
    private static ReglagesTelephone R => ReglagesTelephone.ParDefaut;

    /// <summary>Fait la nuit le temps d'un essai.</summary>
    public sealed class Nuit : System.IDisposable
    {
        private readonly Light soleil = RenderSettings.sun;
        private readonly Color ambiance = RenderSettings.ambientLight;
        private readonly UnityEngine.Rendering.AmbientMode mode = RenderSettings.ambientMode;
        private readonly float reflets = RenderSettings.reflectionIntensity;
        public Nuit()
        {
            if (soleil != null) soleil.enabled = false;
            (RenderSettings.ambientMode, RenderSettings.ambientLight, RenderSettings.reflectionIntensity) = (UnityEngine.Rendering.AmbientMode.Flat, new Color(0.012f, 0.014f, 0.02f), 0.05f);
            HeureJeu.Regler(1, 23f);
        }
        public void Dispose()
        {
            if (soleil != null) soleil.enabled = true;
            (RenderSettings.ambientMode, RenderSettings.ambientLight, RenderSettings.reflectionIntensity) = (mode, ambiance, reflets);
            HeureJeu.Regler(1, 10f);
        }
    }

    private static async Awaitable Range(Banc b, float yaw = 0f)
    {
        b.ToutRelacher();
        await b.Placer(B, yaw);
        GensDEssai.Vider();
        Affrontement.Oublier();
        var tel = T(b);
        if (b.Inventaire.CaseVoulue != 0) b.Inventaire.Choisir(0);
        tel.RangerTout(true);
        await b.Jusqua(() => tel.Main.Actuelle == TelephoneEnMain.Etape.Range && b.Inventaire.CaseEnMain == 0, 2f);
        EtatTelephone.Actuel.dernierUsage = HeureJeu.Total;
        await b.Attendre(0.3f);
    }

    // Chaque réglage, au clavier : il s'applique tout de suite, se voit, et se retrouve après rechargement
    [Essai(G, 431)]
    public static async Awaitable LesReglages(Banc b)
    {
        var tel = await EssaisEcranTelephone.Sorti(b);
        var r = EtatTelephone.Actuel.reglages;
        tel.Ouvrir("reglages");
        await EssaisEcranTelephone.Copier(b, tel, "reglages_1");
        ApplicationReglages app = (ApplicationReglages)tel.Ouverte;
        async Awaitable Vers(System.Func<string, bool> texte)
        {
            for (int i = 0; i < 40; i++)
            {
                var z = tel.Ecran.Choisi?.zone;
                if (z != null && z.GetComponentsInChildren<UnityEngine.UI.Text>().Any(t => texte(t.text))) return;
                await b.Taper(i < 15 ? Key.UpArrow : Key.DownArrow);
            }
        }
        tel.Ecran.Page.Elements[0].zone.gameObject.SetActive(true);
        await Vers(t => t == "Apparence"); await b.Taper(Key.RightArrow); await b.Taper(Key.RightArrow);
        b.Egal("Apparence : deux flèches = claire", r.apparence, 0);
        b.Vrai("L'écran devient clair tout de suite", !ThemeTelephone.Sombre);
        await Vers(t => t == "Texte"); await b.Taper(Key.RightArrow); await b.Taper(Key.RightArrow);
        b.Vrai("Texte très grand", r.tailleDuTexte == 2 && ThemeTelephone.Taille > 1.29f);
        await EssaisEcranTelephone.Copier(b, tel, "reglages_2");
        await b.Taper(Key.LeftArrow); await b.Taper(Key.LeftArrow);
        float avant = tel.Vue.Montee > 0f ? tel.Vue.Hauteur : 0f;
        await Vers(t => t == "Écran agrandi"); for (int i = 0; i < 8; i++) await b.Taper(Key.RightArrow);
        await b.Attendre(0.1f);
        b.Vrai($"Écran agrandi : 80 % au plus ({avant * 100f:0} % puis {tel.Vue.Hauteur * 100f:0} %)", r.taille == 80 && Mathf.Abs(tel.Vue.Hauteur - 0.8f) < 0.01f);
        for (int i = 0; i < 9; i++) await b.Taper(Key.LeftArrow);
        b.Egal("Écran agrandi : 50 % au moins", r.taille, 50);
        for (int i = 0; i < 3; i++) await b.Taper(Key.RightArrow);

        // Les six coques, à la souris, vues sur l'objet
        b.OuvrirPlanche(300, 420, 6, 1);
        for (int i = 0; i < 6; i++)
        {
            int k = i;
            var pastilles = tel.Ecran.Page.Elements.Where(e => e.zone.name == "Couleur").ToList();
            tel.Ecran.Defiler(i == 0 ? -4f : 0f); await b.Attendre(0.3f);
            await EssaisEcranTelephone.Viser(b, tel, pastilles[6 + k]);
            await EssaisEcranTelephone.Cliquer(b);
            b.Vrai($"Coque {ThemeTelephone.Coques[k].nom}", r.coque == k && tel.Main.Coque == ThemeTelephone.Coques[k].couleur);
            await b.FinImage();
            var o = tel.Main.Objet.transform;
            b.PhotoMonde(o.position + o.forward * 0.27f + o.right * 0.07f + o.up * 0.1f, o.position, 42f);
        }
        b.FermerPlanche("reglages_coques");
        await EssaisEcranTelephone.Copier(b, tel, "reglages_3");
        for (int i = 0; i < 6; i++)
        {
            var pastilles = tel.Ecran.Page.Elements.Where(e => e.zone.name == "Couleur").ToList();
            await EssaisEcranTelephone.Viser(b, tel, pastilles[i]);
            await EssaisEcranTelephone.Cliquer(b);
            if (r.accent != i || ThemeTelephone.Accent != ThemeTelephone.Accents[i].couleur) b.Vrai($"Accent {i}", false);
        }
        b.Vrai("Six accents, appliqués tout de suite", r.accent == 5);

        // Fonds et sonneries
        await Vers(t => t == "Fond d'écran");
        await b.Taper(Key.Enter); await b.Attendre(0.3f);
        await EssaisEcranTelephone.Copier(b, tel, "reglages_fonds");
        await EssaisEcranTelephone.Viser(b, tel, tel.Ecran.Page.Elements[2 + 4]);
        await EssaisEcranTelephone.Cliquer(b);
        b.Egal("Fond de l'accueil choisi", r.fondAccueil, "4");
        await EssaisEcranTelephone.Viser(b, tel, tel.Ecran.Page.Elements[1]);
        await EssaisEcranTelephone.Cliquer(b);
        await EssaisEcranTelephone.Viser(b, tel, tel.Ecran.Page.Elements[2 + 2]);
        await EssaisEcranTelephone.Cliquer(b);
        b.Vrai("Fond du verrouillage séparé", r.fondVerrou == "2" && r.fondAccueil == "4");
        await b.Taper(Key.Backspace); await b.Attendre(0.3f);
        for (int i = 0; i < 20; i++) await b.Taper(Key.DownArrow);
        await b.Taper(Key.Enter); await b.Attendre(0.3f);
        await EssaisEcranTelephone.Copier(b, tel, "reglages_sonneries");
        for (int i = 0; i < 5; i++)
        {
            await EssaisEcranTelephone.Viser(b, tel, tel.Ecran.Page.Elements[i]);
            await EssaisEcranTelephone.Cliquer(b);
            b.Vrai($"Sonnerie {R.sonneries[i].nom} : choisie et écoutée", r.sonnerie == i && tel.HautParleur.Sonne);
        }
        await b.Taper(Key.Backspace); await b.Attendre(0.1f);
        b.Vrai("Quitter la page arrête l'écoute", !tel.HautParleur.Sonne);

        // Un fond perdu, puis tout recharger
        r.fondVerrou = "photo:disparue";
        b.Vrai("Une photo disparue : le premier fond fourni", tel.Fond(r.fondVerrou) == R.fonds[0]);
        string garde = JsonUtility.ToJson(r);
        await b.Attendre(1.3f);
        EtatTelephone.Charger();
        b.Vrai("Enregistré tout seul, une seconde après", JsonUtility.ToJson(EtatTelephone.Actuel.reglages) != "" && EtatTelephone.Actuel.reglages.sonnerie == 4 && EtatTelephone.Actuel.reglages.coque == 5);
        b.Note(garde);
        tel.Ranger();
    }

    [Essai(G, 432)]
    public static async Awaitable LaLampe(Banc b)
    {
        await Range(b);
        var tel = T(b);
        // F maintenu, téléphone dans la poche
        float t0 = Time.time, allumee = -1f;
        b.Appuyer(Key.F);
        while (Time.time - t0 < 1.2f && allumee < 0f) { await b.Image(); if (tel.Lampe.Lumiere != null && tel.Lampe.Lumiere.enabled) allumee = Time.time - t0; }
        b.Relacher(Key.F);
        b.Vrai($"F maintenu : la lumière part en {allumee:0.00} s (moins de 0,7)", allumee > 0f && allumee < 0.7f);
        b.Vrai("L'écran agrandi est fermé, les touches sont au jeu", !tel.Ouvert && !CommandesTelephone.Actif);
        await b.Attendre(0.6f);
        b.Vrai("Elle reste allumée après avoir relâché", tel.Lampe.Allumee && tel.Lampe.Lumiere.enabled);

        // Elle suit la caméra, jusqu'à 60° de côté et 40° en hauteur
        var corps = b.Joueur.GetComponent<Squelette>();
        b.OuvrirPlanche(420, 420, 5, 3);
        foreach (var (yaw, pitch) in new[] { (0f, 0f), (60f, 0f), (-60f, 0f), (0f, 35f), (0f, -30f) })
        {
            b.Vue.Orienter(b.Yaw + yaw, pitch);
            await b.Attendre(0.9f);
            await b.FinImage();
            float ecart = Vector3.Angle(tel.Lampe.Lumiere.transform.forward, b.Oeil.transform.forward);
            Vector3 main = corps.Bras[0].bas.position, coude = corps.Bras[0].milieu.position;
            float a = AuTronc(corps, main), c = AuTronc(corps, Vector3.Lerp(main, coude, 0.5f));
            b.Vrai($"Caméra à {yaw:0}°, {pitch:0}° : la lumière suit à {ecart:0.0}° près, avant-bras à {c * 100f:0} cm du milieu du torse", ecart < 9f && a > 0.17f && c > 0.13f);
            Vector3 p = b.Pos + Vector3.up * 1.25f;
            Quaternion q = b.Joueur.transform.rotation;
            b.PhotoMonde(p + q * new Vector3(1.3f, 0.25f, 1.6f), p, 36f);
        }
        b.Vue.Orienter(0f, 5f);
        await b.Attendre(0.5f);
        // Marche, sprint, accroupi : toujours allumée
        b.Appuyer(Key.W); b.Appuyer(Key.LeftShift);
        await b.Attendre(1.2f);
        float mini = 99f, maxi = -99f;
        for (int i = 0; i < 5; i++) { for (int k = 0; k < 6; k++) { await b.Image(); float h = tel.Lampe.Lumiere.transform.forward.y; mini = Mathf.Min(mini, h); maxi = Mathf.Max(maxi, h); } await b.FinImage(); Vector3 p = b.Pos + Vector3.up; b.PhotoMonde(p + b.Joueur.transform.rotation * new Vector3(-2.2f, 0.4f, 1.6f), p, 40f); }
        b.Vrai($"En sprint : allumée, et la lumière balance ({Mathf.Asin(maxi) * Mathf.Rad2Deg - Mathf.Asin(mini) * Mathf.Rad2Deg:0}°)", tel.Lampe.Allumee && b.Moteur.Allure == Allure.Sprint && maxi - mini > 0.08f);
        b.Relacher(Key.LeftShift); b.Relacher(Key.W);
        await b.Attendre(0.8f);
        await b.Taper(Key.C); await b.Attendre(0.8f);
        b.Vrai("Accroupi : allumée", tel.Lampe.Allumee && b.Moteur.EstAccroupi);
        await b.FinImage(); { Vector3 p = b.Pos + Vector3.up * 0.8f; b.PhotoMonde(p + b.Joueur.transform.rotation * new Vector3(1.4f, 0.4f, 1.7f), p, 36f); }
        await b.Taper(Key.C); await b.Attendre(0.5f);
        // Un appui court rouvre l'écran, lampe toujours allumée ; un autre le referme sans l'éteindre
        await b.Taper(Key.F); await b.Jusqua(() => tel.Main.Pret, 1.5f);
        b.Vrai("F court : l'écran s'ouvre, lampe toujours allumée", tel.Ouvert && tel.Lampe.Allumee && tel.Main.Pret);
        await b.Attendre(0.3f); await b.FinImage(); { Vector3 p = b.Pos + Vector3.up * 1.2f; b.PhotoMonde(p + b.Joueur.transform.rotation * new Vector3(1.4f, 0.4f, 1.7f), p, 36f); }
        await b.Taper(Key.F); await b.Attendre(0.4f);
        b.Vrai("F court : l'écran se ferme, elle éclaire encore", !tel.Ouvert && tel.Lampe.Allumee && tel.Main.Visible);
        b.Appuyer(Key.F); await b.Attendre(0.55f); b.Relacher(Key.F); await b.Attendre(0.5f);
        b.Vrai("F maintenu : éteinte et rangée", !tel.Lampe.Allumee && !tel.Main.Visible);
        // Depuis l'application, puis l'écran verrouillé
        tel.Sortir(); await b.Jusqua(() => tel.Main.Pret, 1.5f);
        tel.Ouvrir("lampe"); await EssaisEcranTelephone.Copier(b, tel, "lampe_app");
        await b.Taper(Key.DownArrow); await b.Taper(Key.Enter); await b.Attendre(0.4f);
        b.Vrai("Depuis l'application : allumée, écran fermé", tel.Lampe.Allumee && !tel.Ouvert);
        tel.RangerTout(); await b.Attendre(0.6f);
        EtatTelephone.Actuel.dernierUsage = -1000d;
        tel.Sortir(); await b.Jusqua(() => tel.Main.Pret, 1.5f);
        await b.Taper(Key.LeftArrow); await b.Taper(Key.LeftArrow); await b.Taper(Key.Enter); await b.Attendre(0.4f);
        b.Vrai("Depuis l'écran verrouillé : allumée", tel.Lampe.Allumee && tel.Verrouille);
        // Un mur collé devant l'objectif
        tel.RangerTout(); await b.Attendre(0.6f);
        // Manette : flèche droite maintenue
        await b.Placer(B); 
        b.Bouton(GamepadButton.DpadRight, true); await b.Attendre(0.7f); b.Bouton(GamepadButton.DpadRight, false);
        await b.Attendre(0.2f);
        b.Vrai("Manette, flèche droite maintenue : allumée", tel.Lampe.Allumee && !tel.Ouvert);
        b.FermerPlanche("lampe_tenue");
        tel.RangerTout(true);
    }

    private static float AuTronc(Squelette s, Vector3 p)
    {
        Vector3 a = s.Bassin.position, d = s.Colonne[^1].position + Vector3.up * 0.1f - a;
        return Vector3.Distance(p, a + d * Mathf.Clamp01(Vector3.Dot(p - a, d) / d.sqrMagnitude));
    }

    // La lumière elle-même, la nuit : une ruelle, deux personnes, des caisses
    [Essai(G, 435)]
    public static async Awaitable LaLampeLaNuit(Banc b)
    {
        using var nuit = new Nuit();
        await Range(b);
        var tel = T(b);
        var decor = new System.Collections.Generic.List<GameObject>();
        GameObject Bloc(Vector3 p, Vector3 t) { var g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.transform.SetPositionAndRotation(B + p, Quaternion.identity); g.transform.localScale = t; decor.Add(g); return g; }
        try
        {
            Bloc(new Vector3(0f, 2f, 9f), new Vector3(8f, 4f, 0.3f)); Bloc(new Vector3(-3f, 2f, 4f), new Vector3(0.3f, 4f, 10f)); Bloc(new Vector3(3f, 2f, 4f), new Vector3(0.3f, 4f, 10f));
            Bloc(new Vector3(1.4f, 0.4f, 6f), Vector3.one * 0.8f); Bloc(new Vector3(-1.6f, 0.6f, 4.5f), new Vector3(0.7f, 1.2f, 0.7f));
            GensDEssai.Blessable(B + new Vector3(-0.3f, 0f, 6.4f), 20f, "Dans la ruelle");
            await b.Attendre(0.3f);
            tel.BasculerLaLampe();
            b.Vue.Orienter(0f, 3f);
            await b.Attendre(1.2f); await b.FinImage();
            b.Ecran("lampe_nuit"); await b.Attendre(0.3f);
            b.Vue.Orienter(35f, 8f); await b.Attendre(0.8f); await b.FinImage();
            b.Ecran("lampe_nuit2"); await b.Attendre(0.3f);
            // Nez contre le mur : la lumière ne passe pas de l'autre côté
            var mur = Bloc(new Vector3(0f, 1.2f, 0.42f), new Vector3(2f, 2.4f, 0.04f));
            b.Vue.Orienter(0f, 0f); await b.Attendre(0.6f);
            b.Vrai($"Un mur fin à 40 cm : rien ne passe à travers (lampe à {Vector3.Dot(tel.Lampe.Lumiere.transform.position - b.Pos, Vector3.forward) * 100f:0} cm)", !tel.Lampe.Lumiere.enabled || tel.Lampe.Lumiere.transform.position.z < mur.transform.position.z - 0.02f);
            tel.RangerTout(true);
        }
        finally { foreach (var g in decor) Object.Destroy(g); }
    }

    // Avec le pistolet : même point que le canon, bloom, ce qui l'éteint
    [Essai(G, 433)]
    public static async Awaitable LampeEtPistolet(Banc b)
    {
        await Range(b);
        var tel = T(b);
        await b.Armer();
        var bloom = b.Joueur.GetComponent<BloomEtRecul>();
        b.Vue.Orienter(b.Yaw, 0f);
        b.ClicDroit(true); await b.Attendre(1f);
        float sans = bloom.BloomActuel;
        b.ClicDroit(false); await b.Attendre(0.6f);
        b.Vrai("La lampe s'allume, arme en main", tel.BasculerLaLampe());
        await b.Attendre(0.8f);
        b.ClicDroit(true); await b.Attendre(1.2f);
        b.Vrai("Viser ne range pas la lampe", tel.Lampe.Allumee && tel.Main.Tenu == TelephoneEnMain.Maniere.Arme && b.Joueur.GetComponent<PostureTir>().ViseeActive);
        b.Egal("Bloom × 1,15", bloom.BloomActuel / sans, 1.15f, 0.02f);
        float pire = 0f;
        b.OuvrirPlanche(520, 520, 4, 2);
        foreach (var (yaw, pitch) in new[] { (0f, 0f), (35f, 0f), (-35f, 0f), (0f, 25f), (0f, -25f) })
        {
            b.Vue.Orienter(yaw, pitch);
            await b.Attendre(1f); await b.FinImage();
            var bouche = b.Arme.Modele.Bouche;
            var l = tel.Lampe.Lumiere.transform;
            Vector3 c = bouche.position + bouche.forward * 10f, m = l.position + l.forward * Vector3.Dot(c - l.position, l.forward);
            pire = Mathf.Max(pire, Vector3.Distance(c, m));
            if (pitch != 0f && yaw == 0f && pitch < 0f) continue;
            Vector3 p = b.Pos + Vector3.up * 1.4f; Quaternion q = Quaternion.Euler(0f, yaw, 0f);
            b.PhotoMonde(p + q * new Vector3(-0.75f, 0.2f, 1.25f), p + q * new Vector3(0f, 0f, 0.3f), 40f);
        }
        b.Vrai($"La lumière et le canon visent le même point à 10 m ({pire * 100f:0.0} cm)", pire < 0.2f);
        b.Vue.Orienter(0f, 0f); await b.Attendre(0.8f); await b.FinImage();
        { Vector3 p = b.Pos + Vector3.up * 1.4f; b.PhotoMonde(p + new Vector3(-0.45f, 0.1f, 0.0f), p + new Vector3(0.05f, 0f, 0.5f), 45f); b.PhotoMonde(p + new Vector3(0.1f, 0.35f, -0.25f), p + new Vector3(0f, 0f, 0.55f), 45f); b.PhotoMonde(p + new Vector3(0f, -0.35f, 0.75f), p + new Vector3(0f, 0f, 0.42f), 45f); }
        int balles = b.Arme.Etat.balles;
        await EssaisEcranTelephone.Cliquer(b); await b.Attendre(0.2f);
        b.Vrai("Il tire, lampe toujours allumée", b.Arme.Etat.balles == balles - 1 && tel.Lampe.Allumee);
        await b.FinImage(); b.PhotoMonde(b.Pos + new Vector3(-1.6f, 1.7f, -2.6f), b.Pos + new Vector3(0f, 1.2f, 2f), 50f);
        b.FermerPlanche("lampe_pistolet");
        b.Ecran("lampe_ecran"); await b.Attendre(0.3f);
        await b.Taper(Key.R); await b.Attendre(0.3f);
        b.Vrai("Recharger l'éteint", !tel.Lampe.Allumee);
        b.ClicDroit(false);
        await b.Jusqua(() => !b.Arme.Occupee, 5f);
        b.Egal("Sans lampe, le bloom redevient normal", bloom.Soutien, 1f, 0.001f);
        b.Inventaire.Choisir(0); await b.Attendre(1f);
        // Dans l'eau, ou en grimpant : éteinte (l'état prend les bras)
        tel.BasculerLaLampe(); await b.Attendre(0.8f);
        var geste = new Etat("Grimper (essai)", Priorites.Geste) { PrendLeHaut = true, Duree = 0.4f, FinAutomatique = true };
        b.Etats.Demander(geste); await b.Attendre(0.2f);
        b.Vrai("Un geste qui prend les bras l'éteint", !tel.Lampe.Allumee && !tel.Main.Visible);
    }

    // Les autres : ébloui de près, remarqué de loin, et la tache sur un mur
    [Essai(G, 434)]
    public static async Awaitable LaLumiereVue(Banc b)
    {
        using var nuit = new Nuit();
        await Range(b);
        var tel = T(b);
        var vus = new System.Collections.Generic.List<LumiereRemarquee>();
        void Voir(LumiereRemarquee l) => vus.Add(l);
        Lampe.LumiereVue += Voir;
        try
        {
            var pres = GensDEssai.Blessable(B + new Vector3(0f, 0f, 3f), 180f, "Ébloui", 0.6f, 0.8f);
            var loin = GensDEssai.Blessable(B + new Vector3(8f, 0f, 30f), 195f, "Loin", 0.6f);
            var dos = GensDEssai.Blessable(B + new Vector3(-9f, 0f, 20f), 0f, "De dos", 0.6f);
            await b.Attendre(0.4f);
            tel.BasculerLaLampe();
            b.Vue.Orienter(0f, 4f);
            await b.Jusqua(() => pres.TryGetComponent<Ebloui>(out var x) && x.EnCours, 2f);
            var e = pres.GetComponent<Ebloui>();
            b.Vrai("À 3 m, en plein visage : ébloui", e != null && e.Fois == 1);
            await b.Attendre(0.45f); await b.FinImage();
            Vector3 tete = pres.GetComponent<Squelette>().Tete.position + Vector3.up * 0.08f;
            b.OuvrirPlanche(600, 600, 3, 1);
            b.PhotoMonde(tete + new Vector3(0.5f, 0.1f, -1.1f), tete, 36f);
            b.PhotoMonde(tete + new Vector3(-0.9f, 0f, -0.3f), tete, 36f);
            b.PhotoMonde(b.Pos + new Vector3(0.9f, 1.9f, -2f), b.Pos + new Vector3(0f, 1.2f, 2f), 50f);
            b.FermerPlanche("lampe_ebloui");
            float mains = Vector3.Distance(pres.GetComponent<MainsIK>().PaumeReelle(1), tete);
            b.Vrai($"Sa main est devant ses yeux ({mains * 100f:0} cm)", mains < 0.24f);
            await b.Jusqua(() => SousTitres.Actuel != "", 1.5f);
            b.Vrai($"Puis il s'énerve : « {SousTitres.Actuel} »", SousTitres.Actuel != "");
            await b.Attendre(0.3f); await b.FinImage(); b.Ecran("lampe_phrase"); await b.Attendre(0.3f);
            b.Vrai("Remarqué à 31 m, la nuit", vus.Any(v => v.qui == loin.gameObject && v.directe));
            b.Vrai("Celui qui tourne le dos ne voit rien", vus.All(v => v.qui != dos.gameObject));
            tel.BasculerLaLampe(); await b.Attendre(0.5f);
            int n = vus.Count; await b.Attendre(0.6f);
            b.Egal("Éteinte : plus aucun signal", vus.Count, n);
            // En plein jour, personne ne la remarque de loin
            HeureJeu.Regler(1, 12f); vus.Clear();
            tel.BasculerLaLampe(); await b.Attendre(1.2f);
            b.Vrai("À midi, personne ne la remarque de loin", vus.All(v => v.qui != loin.gameObject));
            tel.RangerTout(true);
        }
        finally { Lampe.LumiereVue -= Voir; }
        GensDEssai.Vider();
    }
}
