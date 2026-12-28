using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Saluer en voiture, puis parler par la vitre (docs/LA_RUE_REAGIT.md, parties 1 et 5).</summary>
public static class EssaisVitreEtSaluts
{
    private const string G = "SalutsVoiture";
    private static Vector3 Rue => SceneEssai.RueDesHabitants;

    internal static void Vitre(Habitacle h, float part) { var p = PieceVehicule.VitreGauche; h.Glisser(p, h.Course(p) * part); }

    /// <summary>Au volant, moteur au contact, dans la rue des habitants, le nez vers l'est.</summary>
    internal static async Awaitable<Habitacle> EnVoiture(Banc b, Reconnaissance seul, float familiarite, Vector3 place, float vitre, float yaw = 90f)
    {
        await EssaisHabitants.Preparer(b, seul, familiarite);
        var h = await EssaisVoiture.Auto(b, Rue + new Vector3(0f, 0.05f, -45f), yaw);
        b.Joueur.GetComponent<PlayerVehicleInteraction>().MonterToutDeSuite(h.GetComponent<EnterableVehicle>());
        await b.Image(5);
        var e = h.GetComponent<EquipementVoiture>();
        if (!e.Contact) e.TournerLaClef(1);
        Vitre(h, vitre);
        await Garer(b, h, place, yaw);
        return h;
    }

    internal static async Awaitable Garer(Banc b, Habitacle h, Vector3 place, float yaw = 90f)
    {
        var r = h.GetComponent<Rigidbody>();
        r.position = place; r.rotation = Quaternion.Euler(0f, yaw, 0f);
        r.linearVelocity = r.angularVelocity = Vector3.zero;
        h.transform.SetPositionAndRotation(place, r.rotation);
        await b.Image(4);
    }

    [Essai(G, 720)]
    public static async Awaitable SaluerAuVolant(Banc b)
    {
        var w = EssaisHabitants.Qui("serveur_walid");
        // La conductrice voit le trottoir à sa gauche : nez vers l'est
        var h = await EnVoiture(b, w, 50f, Rue + new Vector3(-5f, 0.05f, 1.5f), 1f);
        var gestes = b.Joueur.GetComponent<GestesHabitacle>();
        float vu = await b.Jusqua(() => w.AttendUneReponse, 3f);
        b.Vrai("Il salue une voiture qui passe, et parle : la vitre est ouverte", vu >= 0f && w.DernierePhrase != "", w.DernierePhrase);
        b.Appuyer(Key.G); await b.Image(2); b.Relacher(Key.G);
        float haut = await b.Jusqua(() => gestes.Touche(0) && gestes.EnCours(0) == GestesHabitacle.Salut, 2f);
        await b.Attendre(0.3f); await b.FinImage();
        var s = b.Joueur.GetComponent<Squelette>();
        Vector3 main = h.transform.InverseTransformPoint(s.Bras[0].bas.position);
        b.Vrai("La main sort par la vitre ouverte", haut >= 0f && gestes.SalutDehors && main.x < -0.80f, main.x);
        b.Vrai("Il l'a vu : +2", !w.AttendUneReponse && Mathf.Abs(w.Lien.valeur - 53f) < 0.01f, w.Lien.valeur);
        b.Cliche("rue_salut_vitre", h.transform.TransformPoint(-3f, 1.5f, 2.6f), h.transform.TransformPoint(-0.5f, 1.05f, 0.2f), 36f);
        // Vitre fermée
        await b.Attendre(1.5f);
        Vitre(h, 0f);
        Reconnaissance.OublierLaRue();
        await Garer(b, h, Rue + new Vector3(-5f, 0.05f, -40f));
        await b.Attendre(0.3f);
        await Garer(b, h, Rue + new Vector3(-5f, 0.05f, 1.5f));
        string avant = w.DernierePhrase;
        Reconnaissance.OublierLaRue();
        vu = await b.Jusqua(() => w.AttendUneReponse, 3f);
        b.Vrai("Vitre fermée : seulement un geste", vu >= 0f && w.DernierePhrase == avant && w.Gestes.EnCours);
        await b.Taper(Key.G);
        await b.Jusqua(() => gestes.Touche(0) && gestes.EnCours(0) == GestesHabitacle.Salut, 2f);
        await b.Attendre(0.3f); await b.FinImage();
        main = h.transform.InverseTransformPoint(s.Bras[0].bas.position);
        b.Vrai("La main se lève derrière le pare-brise", !gestes.SalutDehors && main.x > -0.70f && main.y > h.transform.InverseTransformPoint(s.Bras[0].haut.position).y - 0.06f, $"{main}");
        b.Cliche("rue_salut_parebrise", h.transform.TransformPoint(-1.2f, 1.45f, 3.2f), h.transform.TransformPoint(-0.35f, 1.05f, 0.2f), 34f);
        EssaisVoiture.Ranger(b, h);
        EssaisHabitants.Tous();
    }

    [Essai(G, 721)]
    public static async Awaitable VirageEtVoitureConnue(Banc b)
    {
        var w = EssaisHabitants.Qui("serveur_walid");
        var h = await EnVoiture(b, w, 50f, Rue + new Vector3(0f, 0.05f, -45f), 1f);
        var gestes = b.Joueur.GetComponent<GestesHabitacle>();
        // Le volant braqué : la main attend
        b.Appuyer(Key.A);
        await b.Jusqua(() => Mathf.Abs(h.AngleVolant) > 80f, 4f);
        await b.Taper(Key.G);
        await b.Attendre(0.6f);
        bool attend = gestes.EnCours(0) != GestesHabitacle.Salut && gestes.EnAttente(0) == 1;
        b.ToutRelacher();
        float part = await b.Jusqua(() => gestes.EnCours(0) == GestesHabitacle.Salut, 4f);
        b.Vrai("Dans un virage serré, le geste attend la fin du virage", attend && part >= 0f, part);
        // Une voiture qu'il ne connaît pas : il hésite, puis le dit
        string cle = JoueurDansLaRue.Lire().voiture;
        await b.Jusqua(() => gestes.EnCours(0) != GestesHabitacle.Salut, 4f); await b.Attendre(0.3f); // sinon il répond à ce signe-là
        w.Lien.voitures.Clear(); w.Lien.voiture = "une autre"; // l'essai précédent la lui a déjà montrée
        await Garer(b, h, Rue + new Vector3(-6f, 0.05f, 0f));
        float hesite = await b.Jusqua(() => w.Actuelle == Reconnaissance.Phase.Hesite, 2f), salue = await b.Jusqua(() => w.AttendUneReponse, 3f);
        b.Vrai("Voiture nouvelle : il hésite une seconde, puis la remarque", hesite >= 0f && salue is > 0.85f and < 1.15f && (w.DernierePhrase.Contains("voiture") || w.DernierePhrase.Contains("machine")), $"{w.DernierePhrase} hésite {hesite:0.00}, salue {salue:0.00}");
        // Vue cinq jours : reconnue de 10 m plus loin
        var l = w.Lien;
        l.voitures.Clear();
        for (int i = 0; i < 5; i++)
        {
            await Garer(b, h, Rue + new Vector3(-6f, 0.05f, 0f));
            await b.Attendre(0.3f);
            await Garer(b, h, Rue + new Vector3(0f, 0.05f, -45f));
            HeureJeu.Avancer(24d);
            await b.Attendre(0.3f);
        }
        b.Vrai("Cinq jours à le voir passer : il connaît la voiture", Familiarite.ConnaitLaVoiture(l, cle), l.voitures.Count > 0 ? l.voitures[0].fois : 0);
        EssaisHabitants.Valeur(w, 40f);
        HeureJeu.Regler(HeureJeu.Jour, 12f);
        Reconnaissance.OublierLaRue();
        await Garer(b, h, w.transform.position + new Vector3(-6f, 0f, -18f));
        float loin = Vector3.Distance(JoueurDansLaRue.Lire().tete, w.transform.position + Vector3.up * 1.6f);
        float vu = await b.Jusqua(() => w.AttendUneReponse || w.Actuelle == Reconnaissance.Phase.Hesite, 2f);
        b.Vrai("À 40, il la reconnaît à 19 m au lieu de 12", vu >= 0f && loin is > 17f and < 22f, loin);
        EssaisVoiture.Ranger(b, h);
        EssaisHabitants.Tous();
    }

    [Essai(G, 722)]
    public static async Awaitable ToquerEtParler(Banc b)
    {
        var s = EssaisHabitants.Qui("pecheur_salah");
        var h = await EnVoiture(b, s, 80f, Rue + new Vector3(9f, 0.05f, 1.5f), 0f);
        var p = ParlerParLaVitre.De(s.gameObject);
        await b.Jusqua(() => s.AttendUneReponse, 3f);
        await b.Taper(Key.G);
        float toque = await b.Jusqua(() => p.Actuelle == ParlerParLaVitre.Phase.Toque && p.Coups > 0, 15f);
        await b.Attendre(0.45f); await b.FinImage();
        b.Vrai("Vitre fermée : il vient se pencher et toque", toque >= 0f, toque);
        Vector3 main = h.transform.InverseTransformPoint(s.Corps.Squelette.Bras[1].bas.position), tete = s.Corps.Squelette.Tete.position;
        b.Vrai("Sa main est contre la vitre, dehors", main.x is < -0.70f and > -1.15f, $"{main}");
        b.Vrai("Il est penché", tete.y - s.transform.position.y < 1.52f, tete.y - s.transform.position.y);
        b.Cliche("rue_toque", h.transform.TransformPoint(-2.6f, 1.6f, 3f), h.transform.TransformPoint(-0.9f, 1.15f, 0f), 42f);
        string avant = s.DernierePhrase;
        await b.Attendre(2f);
        b.Vrai("On ne se comprend pas tant qu'elle est fermée", s.DernierePhrase == avant && p.Actuelle == ParlerParLaVitre.Phase.Toque);
        Vitre(h, 0.45f);
        await b.Attendre(0.4f);
        b.Vrai("Moins qu'à moitié : toujours pas", p.Actuelle == ParlerParLaVitre.Phase.Toque);
        Vitre(h, 0.6f);
        float parle = await b.Jusqua(() => s.DernierePhrase != avant, 3f);
        b.Vrai("Vitre ouverte : la conversation commence", parle >= 0f && p.Actuelle == ParlerParLaVitre.Phase.Parle, s.DernierePhrase);
        await b.FinImage();
        b.Cliche("rue_parle_vitre", h.transform.TransformPoint(-3f, 1.5f, 1.6f), h.transform.TransformPoint(-0.8f, 1.15f, 0f), 42f);
        // Fermer pendant la phrase
        float valeur = s.Lien.valeur; int ignores = s.Lien.ignores;
        Vitre(h, 0f);
        await b.Image(3);
        b.Vrai("La fermer au milieu d'une phrase le vexe", p.Actuelle == ParlerParLaVitre.Phase.Rien && s.Lien.ignores == ignores + 1 && s.Gestes.Actuel == GesteDeRue.HausserLesEpaules, s.Lien.ignores);
        EssaisVoiture.Ranger(b, h);
        EssaisHabitants.Tous();
    }

    [Essai(G, 723)]
    public static async Awaitable PluieDepartEtAutres(Banc b)
    {
        // N'importe qui peut s'en servir : ici un gardien
        await EssaisHabitants.Preparer(b, EssaisHabitants.Qui("serveur_walid"), 0f);
        var c = GensDEssai.Creer(Rue + new Vector3(3f, 0.1f, -43f), 0f, "Gardien");
        var h = await EnVoitureSansPreparer(b, Rue + new Vector3(0f, 0.05f, -45f), 1f);
        var p = ParlerParLaVitre.De(c.gameObject);
        int dit = 0; ParlerParLaVitre.Fin? fin = null;
        bool Lancer() { dit = 0; fin = null; return p.Commencer(h.GetComponent<EnterableVehicle>(), "Le gardien", () => ++dit > 3 ? null : "Vous ne pouvez pas rester garé ici, mon ami, le patron arrive.", null, f => fin = f); }
        b.Vrai("Un gardien commence", Lancer());
        float parle = await b.Jusqua(() => dit > 0, 15f);
        b.Vrai("Il fait le tour de la voiture et parle au conducteur", parle >= 0f && h.transform.InverseTransformPoint(c.transform.position).x < -0.7f, parle);
        // Il pleut : fermer n'est pas une insulte
        Meteo.Actuel = Temps.Pluie;
        Vitre(h, 0f);
        await b.Image(3);
        b.Vrai("Fermer sous la pluie ne vexe pas", fin == ParlerParLaVitre.Fin.Ecoute, $"{fin}");
        Meteo.Actuel = Temps.Doux;
        Vitre(h, 1f);
        Lancer();
        await b.Jusqua(() => dit > 0, 8f);
        var r = h.GetComponent<Rigidbody>();
        for (int i = 0; i < 6 && fin == null; i++) { r.linearVelocity = h.transform.forward * (25f / 3.6f); await b.Image(); }
        b.Vrai("Au-dessus de 20 km/h, on ne s'entend plus : il laisse partir", fin == ParlerParLaVitre.Fin.Ecoute, $"{fin}");
        r.linearVelocity = Vector3.zero;
        EssaisVoiture.Ranger(b, h);
        Object.Destroy(c.gameObject);
        EssaisHabitants.Tous();
    }

    private static async Awaitable<Habitacle> EnVoitureSansPreparer(Banc b, Vector3 place, float vitre)
    {
        var h = await EssaisVoiture.Auto(b, place, 90f);
        b.Joueur.GetComponent<PlayerVehicleInteraction>().MonterToutDeSuite(h.GetComponent<EnterableVehicle>());
        await b.Image(5);
        var e = h.GetComponent<EquipementVoiture>();
        if (!e.Contact) e.TournerLaClef(1);
        Vitre(h, vitre);
        await b.Image(2);
        return h;
    }
}
