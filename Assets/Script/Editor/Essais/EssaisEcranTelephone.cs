using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

/// <summary>Une application vide : une fiche et cette classe, rien d'autre.</summary>
public sealed class ApplicationDEssai : ApplicationTelephone
{
    public int touches;
    protected override void Accueil(PageTelephone p)
    {
        p.Titre("Application d'essai");
        for (int i = 0; i < 24; i++) { int k = i; p.Ligne("Ligne " + i, "détail", valider: () => { touches = k; Aller(q => { q.Titre("Page " + k); q.Bouton("Un bouton", () => touches = 100 + k); }); }); }
    }
}

/// <summary>L'écran du téléphone (docs/TELEPHONE.md, partie 2) : navigation, image unique, sauvegarde.</summary>
public static class EssaisEcranTelephone
{
    private const string G = "TelephoneEcran";
    private static readonly Vector3 B = new Vector3(-140f, 0f, -140f);
    public static Telephone T(Banc b) => b.Joueur.GetComponent<Telephone>();

    /// <summary>Téléphone neuf, sorti, sur l'accueil.</summary>
    public static async Awaitable<Telephone> Sorti(Banc b, bool verrou = false, float yaw = 0f)
    {
        b.ToutRelacher();
        await b.Placer(B, yaw);
        GensDEssai.Vider();
        Affrontement.Oublier();
        if (b.Inventaire.CaseVoulue != 0) b.Inventaire.Choisir(0);
        var tel = T(b);
        tel.Ranger(true);
        await b.Jusqua(() => tel.Main.Actuelle == TelephoneEnMain.Etape.Range && b.Inventaire.CaseEnMain == 0, 2f);
        tel.AllerAccueil(0);
        EtatTelephone.Actuel.dernierUsage = verrou ? -1000d : HeureJeu.Total;
        await b.Attendre(0.2f);
        tel.Sortir();
        await b.Jusqua(() => tel.Main.Pret, 2f);
        await b.Attendre(0.25f);
        return tel;
    }

    /// <summary>Amène le doigt sur un élément avec de vrais mouvements de souris.</summary>
    public static async Awaitable Viser(Banc b, Telephone tel, ElementTelephone e)
    {
        for (int i = 0; i < 40; i++)
        {
            Vector2 d = tel.Ecran.Place(e.zone).center - tel.Ecran.Doigt;
            if (d.magnitude < 6f && tel.Ecran.ALaSouris) break;
            d = Vector2.ClampMagnitude(d, 220f) / ReglagesTelephone.ParDefaut.vitesseDeLaSouris;
            if (d.magnitude < 0.5f) d = Vector2.one;
            b.Souris(new Vector2(d.x, -d.y), 0f);
            await b.Image();
            b.Souris(Vector2.zero, 0f);
            await b.Image();
        }
    }

    public static async Awaitable Cliquer(Banc b, bool droit = false)
    {
        if (droit) b.ClicDroit(true); else b.ClicGauche(true);
        await b.Attendre(0.06f);
        if (droit) b.ClicDroit(false); else b.ClicGauche(false);
        await b.Attendre(0.1f);
    }

    /// <summary>L'image de l'écran du téléphone seule, à sa vraie taille : Logs/Photos/nom.png.</summary>
    public static async Awaitable Copier(Banc b, Telephone tel, string nom)
    {
        await b.Attendre(0.35f);
        await b.FinImage();
        var rt = tel.Ecran.Image;
        var avant = RenderTexture.active;
        RenderTexture.active = rt;
        var t = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
        t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
        RenderTexture.active = avant;
        System.IO.File.WriteAllBytes("Logs/Photos/" + nom + ".png", t.EncodeToPNG());
        Object.DestroyImmediate(t);
    }

    public static ElementTelephone Element(Telephone tel, string nom) => tel.Ecran.Page.Elements.FirstOrDefault(e => e.zone != null && e.zone.name == nom);

    // À regarder : verrou, accueil à la souris, accueil à la manette, application vide
    [Essai(G, 426)]
    public static async Awaitable PhotosDeLEcran(Banc b)
    {
        HeureJeu.Regler(1, 21.4f);
        var tel = await Sorti(b, true);
        b.Vrai("Après trois heures sans y toucher : l'écran verrouillé", tel.Verrouille);
        await b.FinImage(); b.Ecran("tel_verrou"); await b.Attendre(0.3f);
        await Copier(b, tel, "ecran_verrou");
        await Cliquer(b);
        b.Vrai("Un clic l'ouvre, sans code", !tel.Verrouille && tel.Ouvert);
        await b.Attendre(0.4f); await b.FinImage(); b.Ecran("tel_accueil"); await b.Attendre(0.3f);
        await Viser(b, tel, Element(tel, "Réglages"));
        await Copier(b, tel, "ecran_accueil");
        await Cliquer(b);
        await b.Attendre(0.4f); await b.FinImage(); b.Ecran("tel_page"); await b.Attendre(0.3f);
        b.OuvrirPlanche(700, 700, 2, 1);
        Vector3 o = tel.Main.Objet.transform.position, f = tel.Main.Objet.transform.forward;
        b.PhotoMonde(o - f * 0.32f, o, 32f);
        b.PhotoMonde(b.Joueur.transform.TransformPoint(new Vector3(-0.35f, 1.75f, -0.55f)), o, 40f);
        b.FermerPlanche("tel_main");
    }

    [Essai(G, 427)]
    public static async Awaitable DeuxEcransUneImage(Banc b)
    {
        var tel = await Sorti(b);
        var rendu = tel.Main.Objet.GetComponentsInChildren<Renderer>().First(r => r.name == "Ecran");
        async Awaitable Memes(string quand)
        {
            await b.FinImage();
            var bloc = new MaterialPropertyBlock();
            rendu.GetPropertyBlock(bloc);
            b.Vrai($"{quand} : la main et la version agrandie montrent la même image", bloc.GetTexture("_EmissionMap") == tel.Ecran.Image && tel.Vue.Montree == tel.Ecran.Image && tel.Vue.Montee > 0.99f, $"main {bloc.GetTexture("_EmissionMap")?.name}, grand {tel.Vue.Montree?.name} levé à {tel.Vue.Montee:0.00}, écran {tel.Ecran.Image?.name}");
        }
        await b.Jusqua(() => tel.Vue.Montee >= 1f, 2f); // elle monte en temps réel, l'essai tourne plus vite
        await Memes("Accueil");
        tel.Ouvrir("banque");
        await b.Attendre(0.3f);
        await Memes("Application");
        int avant = tel.Ecran.Images; float t0 = Time.unscaledTime;
        await b.Attendre(2f);
        float parSeconde = (tel.Ecran.Images - avant) / (Time.unscaledTime - t0);
        b.Vrai($"Au plus 30 images par seconde ({parSeconde:0.0})", parSeconde <= 31.5f && parSeconde > 5f);
        tel.Ranger();
        await b.Jusqua(() => tel.Main.Actuelle == TelephoneEnMain.Etape.Range, 2f);
        await b.Image(3);
        avant = tel.Ecran.Images;
        await b.Attendre(1.5f);
        b.Egal("Rangé, il ne calcule aucune image", tel.Ecran.Images, avant);
        b.Vrai("Rangé, la version agrandie a disparu", tel.Vue.Montee == 0f);
        b.Vrai("Rangé, la caméra de l'écran est coupée", Object.FindObjectsByType<Camera>(FindObjectsInactive.Include).Where(c => c.targetTexture == tel.Ecran.Image).All(c => !c.isActiveAndEnabled));
    }

    [Essai(G, 428)]
    public static async Awaitable SourisEtClavier(Banc b)
    {
        var tel = await Sorti(b);
        float yaw = b.Vue.transform.eulerAngles.y;
        foreach (string nom in new[] { "Taxi", "Horoscope", "Messages", "Voitures" })
        {
            await Viser(b, tel, Element(tel, nom));
            await Cliquer(b);
            b.Vrai($"Souris : {nom} s'ouvre", tel.Ouverte?.Fiche.nom == nom);
            await Cliquer(b, true);
            b.Vrai($"Clic droit : retour à l'accueil depuis {nom}", tel.Ouvert && tel.Ouverte == null);
        }
        b.Vrai("La souris n'a pas tourné la caméra", Mathf.Abs(Mathf.DeltaAngle(yaw, b.Vue.transform.eulerAngles.y)) < 1f);
        b.Vrai("Aucune arme n'est sortie", b.Inventaire.CaseVoulue == 0);

        // Molette, avec une longue liste
        var fiche = ScriptableObject.CreateInstance<FicheApplication>();
        (fiche.cle, fiche.nom, fiche.icone, fiche.ecran) = ("essai", "Essai", "e5ca", nameof(ApplicationDEssai));
        var a = (ApplicationDEssai)tel.Installer(fiche);
        tel.Ouvrir(a);
        await b.Attendre(0.3f);
        for (int i = 0; i < 40; i++) { b.Souris(Vector2.zero, -120f); await b.Image(); b.Souris(Vector2.zero, 0f); await b.Image(); }
        await b.Attendre(0.5f);
        Rect derniere = tel.Ecran.Place(a.Page.Elements[^1].zone);
        b.Vrai($"La molette descend jusqu'à la dernière ligne (bas à {derniere.yMax:0})", derniere.yMax <= PageTelephone.H && derniere.yMin > 0f);
        await Viser(b, tel, a.Page.Elements[^1]);
        await Cliquer(b);
        b.Egal("Clic sur la dernière ligne", a.touches, 23);
        await b.Taper(Key.Backspace); await b.Attendre(0.3f);
        b.Vrai("Retour arrière : la liste, restée au même endroit", a.EstOuverte && a.Page.Elements.Count == 24 && Mathf.Abs(tel.Ecran.Place(a.Page.Elements[^1].zone).yMax - derniere.yMax) < 2f);
        tel.AllerAccueil();
        tel.Desinstaller(a);
        await Tout(b, tel, "Clavier", s => s switch { 0 => b.Taper(Key.UpArrow), 1 => b.Taper(Key.DownArrow), 2 => b.Taper(Key.LeftArrow), _ => b.Taper(Key.RightArrow) }, () => b.Taper(Key.Enter), () => b.Taper(Key.Backspace));
        await b.Taper(Key.Backspace); await b.Attendre(0.1f);
        b.Vrai("Retour depuis l'accueil : il range le téléphone", !tel.Ouvert);
    }

    [Essai(G, 429)]
    public static async Awaitable EcranALaManette(Banc b)
    {
        var tel = await Sorti(b);
        await Tout(b, tel, "Manette", s => b.TaperBouton(s switch { 0 => GamepadButton.DpadUp, 1 => GamepadButton.DpadDown, 2 => GamepadButton.DpadLeft, _ => GamepadButton.DpadRight }), () => b.TaperBouton(GamepadButton.South), () => b.TaperBouton(GamepadButton.East));
        await b.FinImage(); b.Ecran("tel_manette"); await b.Attendre(0.3f);
        await b.TaperBouton(GamepadButton.East); await b.Attendre(0.1f);
        b.Vrai("B depuis l'accueil : il range le téléphone", !tel.Ouvert);
    }

    // Atteint et ouvre chaque icône de l'accueil avec les seules flèches
    private static async Awaitable Tout(Banc b, Telephone tel, string nom, System.Func<int, Awaitable> fleche, System.Func<Awaitable> valider, System.Func<Awaitable> retour)
    {
        tel.AllerAccueil();
        await b.Attendre(0.3f);
        await fleche(1);
        var ouvertes = new HashSet<string>();
        int appuis = 0;
        foreach (var a in tel.Applications)
        {
            // Va vers l'icône comme le ferait un joueur : d'abord la bonne rangée, puis la bonne colonne
            for (int i = 0; i < 14; i++)
            {
                if (tel.Ecran.Choisi?.zone.name == a.Fiche.nom) break;
                var e = Element(tel, a.Fiche.nom);
                if (tel.Ecran.Choisi == null) { await fleche(1); appuis++; continue; }
                Vector2 d = tel.Ecran.Place(e.zone).center - tel.Ecran.Place(tel.Ecran.Choisi.zone).center;
                await fleche(Mathf.Abs(d.y) > 20f ? (d.y < 0f ? 0 : 1) : d.x < 0f ? 2 : 3);
                appuis++;
            }
            await valider();
            await b.Attendre(0.08f);
            if (tel.Ouverte == a) ouvertes.Add(a.Fiche.nom); else b.Note($"{a.Fiche.nom} ne s'ouvre pas, choisi : {tel.Ecran.Choisi?.zone.name}");
            await retour();
            // L'appareil photo lève d'abord le téléphone : le retour s'exécute une fois la main en place
            if (await b.Jusqua(() => tel.Ouverte == null, 1.2f) < 0f) b.Note($"{a.Fiche.nom} : un seul retour ne suffit pas");
            await b.Attendre(0.08f);
        }
        b.Egal($"{nom} : les {tel.Applications.Count} icônes s'ouvrent aux flèches ({appuis} appuis)", ouvertes.Count, tel.Applications.Count);
        b.Vrai($"{nom} : retour sur l'accueil", tel.Ouvert && tel.Ouverte == null);
    }

    [Essai(G, 430)]
    public static async Awaitable SauverEtRecharger(Banc b)
    {
        var tel = await Sorti(b);
        var r = EtatTelephone.Actuel.reglages;
        (r.fondAccueil, r.fondVerrou, r.apparence, r.accent, r.coque, r.sonnerie, r.tailleDuTexte, r.mode, r.volume, r.taille) = ("3", "4", 0, 2, 3, 1, 1, 0, 4, 74);
        EtatTelephone.Actuel.Ecrire("essai", new ReglagesDuJoueur { volume = 3 });
        HeureJeu.Regler(6, 15.25f);
        string avant = JsonUtility.ToJson(r);
        tel.Ranger();
        await b.Jusqua(() => tel.Main.Actuelle == TelephoneEnMain.Etape.Range, 2f);
        b.Vrai("Ranger enregistre", System.IO.File.Exists(EtatTelephone.Fichier) && EtatTelephone.Fichier.Contains("essais_telephone"));
        r.volume = 1; r.fondAccueil = "8";
        EtatTelephone.Charger();
        b.Vrai("Réglages identiques après rechargement", JsonUtility.ToJson(EtatTelephone.Actuel.reglages) == avant);
        b.Egal("Le tiroir d'une application aussi", EtatTelephone.Actuel.Lire<ReglagesDuJoueur>("essai").volume, 3);
        b.Vrai($"L'heure du jeu aussi ({EtatTelephone.Actuel.heure:0.000})", System.Math.Abs(EtatTelephone.Actuel.heure - (6 * 24 + 15.25)) < 0.05);
        tel.Sortir(); await b.Jusqua(() => tel.Main.Pret, 2f); await b.Attendre(0.4f);
        await b.FinImage(); b.Ecran("tel_recharge"); await b.Attendre(0.3f);
        System.IO.File.WriteAllText(EtatTelephone.Fichier, "{ ceci n'est pas une sauvegarde");
        EtatTelephone.Charger();
        b.Vrai("Une sauvegarde abîmée donne un téléphone neuf, sans erreur", EtatTelephone.Actuel.reglages.volume == 7);
        System.IO.File.Delete(EtatTelephone.Fichier);
        await b.Attendre(0.2f);
    }
}
