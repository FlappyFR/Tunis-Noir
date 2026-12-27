using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Réveil, attente, jour et nuit, créneaux de mission (docs/TELEPHONE.md, partie 13).</summary>
public static class EssaisReveil
{
    private const string G = "TelephoneReveil";
    private static readonly Vector3 B = new Vector3(-140f, 0f, -140f);
    private static Telephone T(Banc b) => b.Joueur.GetComponent<Telephone>();

    // Les calculs, sans attendre
    [Essai(G, 440)]
    public static async Awaitable LesHeures(Banc b)
    {
        var tel = await EssaisEcranTelephone.Sorti(b);
        HeureJeu.Regler(1, 14.5f);
        b.Egal("De 14 h 30 à 1 h : 10,5 h", (float)HeureJeu.Attente(1f), 10.5f, 0.001f);
        b.Egal("... montrées en 6 s", tel.Attente.DureeMontree(10.5), 6f, 0.001f);
        b.Egal("2 h : 2,8 s", tel.Attente.DureeMontree(2.0), 2.8f, 0.001f);
        HeureJeu.Regler(1, 8f);
        b.Egal("De 8 h à 8 h : 0 h", (float)HeureJeu.Attente(8f), 0f, 0.0001f);
        // Des événements qui s'enchaînent (factures, livraisons, messages) : mêmes heures, d'un coup, en défilant ou image par image
        List<string> Dix(System.Action avance)
        {
            var l = new List<string>();
            HeureJeu.Regler(3, 14.25f);
            var prevus = new List<HeureJeu.RendezVous>();
            void Suite(string nom, double pas) { double q = HeureJeu.Total + pas; prevus.Add(HeureJeu.Prevoir(q, () => { l.Add($"{nom} {HeureJeu.Total:0.0000}"); if (HeureJeu.Total < 200d) Suite(nom, pas); })); }
            void Minuit(int j) => l.Add("jour " + j);
            HeureJeu.NouveauJour += Minuit;
            Suite("facture", 1.7); Suite("livraison", 0.45); Suite("message", 3.31);
            avance();
            HeureJeu.NouveauJour -= Minuit;
            foreach (var r in prevus) HeureJeu.Annuler(r);
            b.Note($"{l.Count} événements, le dernier : {l[^1]} ; il est {HeureJeu.Total:0.000000}");
            return l;
        }
        var coup = Dix(() => HeureJeu.Avancer(10.0));
        var defile = Dix(() => { for (int i = 0; i < 173; i++) HeureJeu.Defiler(10.0 / 173); });
        var laisse = Dix(() => { for (int i = 0; i < 60000; i++) HeureJeu.Defiler(10.0 / 60000); });
        b.Vrai($"Attendre 10 h ou laisser tourner 10 h : les mêmes {coup.Count} événements, aux mêmes heures", coup.Count > 25 && coup.SequenceEqual(defile) && coup.Take(coup.Count - 1).SequenceEqual(laisse.Take(coup.Count - 1)));

        // Une mission « la nuit »
        var nuit = new CreneauMission { moments = Moments.Nuit };
        b.Vrai("Nuit : fermée à 21 h 59, ouverte à 22 h, à minuit, à 5 h 59, fermée à 6 h", !nuit.OuvertA(24 + 21.99) && nuit.OuvertA(24 + 22) && nuit.OuvertA(48) && nuit.OuvertA(48 + 5.99) && !nuit.OuvertA(48 + 6));
        HeureJeu.Regler(1, 15f);
        b.Egal("Raison affichée", nuit.Raison, "La nuit seulement");
        b.Egal("Prochaine ouverture : 22 h", (float)(nuit.ProchaineOuverture(HeureJeu.Total) - 24d), 22f, 0.001f);
        var vendredi = new CreneauMission { moments = Moments.Nuit | Moments.Soir, jours = JoursDeSemaine.Vendredi | JoursDeSemaine.Samedi };
        // Le jour 1 est un lundi : vendredi = jour 5
        b.Vrai("Vendredi soir : ouverte à 19 h, et encore à 3 h samedi ; pas jeudi", vendredi.OuvertA(5 * 24 + 19) && vendredi.OuvertA(6 * 24 + 3) && !vendredi.OuvertA(4 * 24 + 23) && !vendredi.OuvertA(5 * 24 + 3));
        b.Egal("Raison des deux", vendredi.Raison, "Vendredi ou samedi, le soir ou la nuit seulement");
        b.Vrai("Commencée à temps, elle ne s'arrête pas toute seule", !nuit.FermeEnCours && new CreneauMission { moments = Moments.Nuit, sArreteALaFin = true }.FermeEnCours);

        // Le soleil de Tunis
        var (lever, coucher) = JourEtNuit.LeverEtCoucher(1);
        b.Vrai($"15 octobre : lever {HeureJeu.Ecrire(lever)}, coucher {HeureJeu.Ecrire(coucher)}", lever is > 6.2f and < 6.8f && coucher is > 17.5f and < 18.2f);
        HeureJeu.Regler(1, 10f);
        tel.Ranger(true);
    }

    // L'application : molette, raccourcis, rappel, refus, mission en premier
    [Essai(G, 441)]
    public static async Awaitable ApplicationDuReveil(Banc b)
    {
        var tel = await EssaisEcranTelephone.Sorti(b);
        HeureJeu.Regler(1, 14.5f);
        var app = tel.Trouver<ApplicationReveil>();
        var mission = CreneauMission.Attendre("Rendez-vous au port", new CreneauMission { moments = Moments.Nuit });
        tel.Ouvrir(app);
        await EssaisEcranTelephone.Copier(b, tel, "reveil_mission");
        b.Vrai("La mission en premier, avec son attente", tel.Ecran.Page.Elements.Count > 6);
        CreneauMission.Oublier(mission);
        app.RevenirAuDebut(); app.Redessiner(); await b.Attendre(0.2f);
        var heures = EssaisEcranTelephone.Element(tel, "Heures");
        await EssaisEcranTelephone.Viser(b, tel, heures);
        await b.Taper(Key.UpArrow); // le clavier reprend la main sur la molette des heures
        float avant = app.HeureChoisie;

        await b.Taper(Key.RightArrow); await b.Taper(Key.RightArrow);
        b.Egal("Deux flèches : deux heures de plus", app.HeureChoisie, (avant + 2f) % 24f, 0.001f);
        await EssaisEcranTelephone.Copier(b, tel, "reveil_molette");
        tel.Ecran.Page.Elements.First(e => e.zone.GetComponentInChildren<UnityEngine.UI.Text>().text == "Nuit").valider();
        b.Egal("Raccourci Nuit : 23 h", app.HeureChoisie, 23f);
        void Presser(string texte) => tel.Ecran.Page.Elements.First(e => e.zone.GetComponentsInChildren<UnityEngine.UI.Text>().Any(t => t.text == texte)).valider();
        Presser("Me prévenir");
        b.Vrai("Un rappel à 23 h", app.Rappels.Count == 1 && System.Math.Abs(app.Rappels[0].quand - 47d) < 0.01);
        await EssaisEcranTelephone.Copier(b, tel, "reveil_rappel");
        EtatTelephone.Enregistrer(); EtatTelephone.Charger(); await b.Attendre(0.15f);
        b.Note($"page : {tel.Ecran.Page.Elements.Count} éléments, ouvert {tel.Ouvert}, verrouillé {tel.Verrouille}, application {tel.Ouverte?.Fiche.cle}");
        if (tel.Ouverte == null) { tel.Ouvrir(app); await b.Attendre(0.3f); }
        b.Egal("Le rappel survit à une sauvegarde", app.Rappels.Count, 1);
        Affrontement.Signaler();
        Presser("Attendre"); await b.Image();
        b.Vrai("En combat : refusé", !tel.Attente.EnCours);
        await EssaisEcranTelephone.Copier(b, tel, "reveil_refus");
        b.Vrai("... et la raison s'affiche", tel.Ecran.Page.Contenu.GetComponentsInChildren<UnityEngine.UI.Text>().Any(t => t.text.Contains("combat")));
        Affrontement.Oublier();
        // Le rappel sonne à l'heure et arrête l'attente
        HeureJeu.Regler(1, 20f);
        app.RevenirAuDebut(); await b.Image();
        Presser("Matin"); Presser("Attendre");
        b.Vrai("L'attente commence, téléphone rangé", tel.Attente.EnCours && !tel.Ouvert);
        int joues = tel.HautParleur.Joues;
        await b.Jusqua(() => !tel.Attente.EnCours, 14f);
        b.Vrai($"Attente de 20 h à 8 h arrêtée à 23 h par le rappel ({HeureJeu.Texte})", System.Math.Abs(HeureJeu.Total - 47d) < 0.05 && tel.HautParleur.Joues > joues && app.Rappels.Count == 0);
        HeureJeu.Regler(1, 10f);
    }

    // Une vraie attente : appel prévu, mouvement, ennemi, banc, mur
    [Essai(G, 442)]
    public static async Awaitable Attendre(Banc b)
    {
        await b.Placer(B);
        GensDEssai.Vider(); Affrontement.Oublier();
        if (b.Inventaire.CaseVoulue != 0) b.Inventaire.Choisir(0);
        var tel = T(b); tel.RangerTout(true); await b.Attendre(0.8f);
        var a = tel.Attente;
        var corps = b.Joueur.GetComponent<Squelette>();
        var pose = b.Joueur.GetComponent<PoseAuRepos>();
        // Un appel prévu à 18 h
        HeureJeu.Regler(2, 14f);
        double recu = 0d;
        HeureJeu.Prevoir(48d + 18d, () => recu = HeureJeu.Total, "Appel de Slim");
        b.Joueur.GetComponent<Souffle>().Remettre(20f);
        bool ok = a.Commencer(9.0, out string raison);
        b.Vrai("Attente de 14 h à 23 h acceptée " + raison, ok);
        await b.Jusqua(() => a.Actuelle == PasserLeTemps.Etape.Passe, 3f);
        b.Vrai("Ailleurs : il s'accroupit", a.Ou == PasserLeTemps.Endroit.Accroupi && b.Moteur.EstAccroupi);
        await b.Jusqua(() => a.Actuelle != PasserLeTemps.Etape.Passe, 8f);
        b.Vrai($"L'appel de 18 h l'arrête à 18 h pile ({HeureJeu.Texte}, « {a.ArretePar} »)", System.Math.Abs(HeureJeu.Total - 66d) < 0.03 && recu == 66d && a.ArretePar == "Appel de Slim");
        b.Egal("Souffle plein", b.Joueur.GetComponent<Souffle>().Valeur, 100f, 1f);
        await b.Attendre(0.8f);

        // Complète, accroupi puis il s'étire
        b.OuvrirPlanche(440, 440, 4, 3);
        HeureJeu.Regler(2, 14.5f);
        a.Commencer(10.5, out _);
        await b.Jusqua(() => a.Actuelle == PasserLeTemps.Etape.Passe, 3f);
        float debut = Time.time;
        void Photo(Vector3 decale, float haut, float fov = 40f) { Vector3 p = b.Pos + Vector3.up * haut; b.PhotoMonde(p + b.Joueur.transform.rotation * decale, p, fov); }
        await b.Attendre(3f); await b.FinImage(); Photo(new Vector3(1.5f, 0.3f, 1.8f), 0.7f);
        await b.Jusqua(() => a.Actuelle != PasserLeTemps.Etape.Passe, 8f);
        b.Egal("10 h 30 montrées en 6 s", Time.time - debut, 6f, 0.25f);
        b.Egal("Il est 1 h", HeureJeu.Heure, 1f, 0.02f);
        await b.Attendre(1.25f); await b.FinImage(); Photo(new Vector3(1.4f, 0.2f, 2f), 1.3f);
        float mains = corps.Bras[0].bas.position.y - corps.Tete.position.y;
        b.Vrai($"Il s'étire, les mains au-dessus de la tête ({mains * 100f:0} cm)", mains > 0.15f);
        await b.Jusqua(() => !a.EnCours, 3f);
        b.Vrai("Puis il est debout et libre", !b.Moteur.EstAccroupi && b.Etats.Corps == null);

        // Bouger annule, à l'heure où on en est
        HeureJeu.Regler(2, 10f);
        a.Commencer(10.0, out _);
        await b.Jusqua(() => a.Actuelle == PasserLeTemps.Etape.Passe && a.Avancement > 0.45f, 6f);
        b.Appuyer(Key.W); await b.Attendre(0.3f);
        float h = HeureJeu.Heure;
        b.Vrai($"Bouger arrête l'attente en route ({HeureJeu.Texte})", !a.EnCours && h is > 12.5f and < 17.5f);
        await b.Attendre(0.7f); b.Relacher(Key.W);
        b.Vrai("... et il marche", (b.Pos - B).magnitude > 0.4f);

        // Un ennemi à 20 m, puis à 45 m
        await b.Placer(B);
        var ennemi = EssaisBras.Combattant(B + new Vector3(0f, 0f, 20f));
        ennemi.EnPause = true; ennemi.Attaquer(b.Joueur.transform); await b.Attendre(0.3f); Affrontement.Oublier();
        b.Vrai("Un ennemi à 20 m : refusé", !a.Possible(out raison) && raison != ""); b.Note(raison);
        GensDEssai.Vider(); await b.Attendre(0.1f); Affrontement.Oublier();

        var decor = new List<GameObject>();
        GameObject Bloc(Vector3 p, Vector3 t) { var g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.transform.position = B + p; g.transform.localScale = t; decor.Add(g); return g; }
        try
        {
            // Un banc à 2 m
            Bloc(new Vector3(1.8f, 0.225f, 0.6f), new Vector3(0.45f, 0.45f, 1.6f));
            await b.Placer(B); await b.Attendre(0.3f);
            a.Commencer(10.0, out _);
            await b.Jusqua(() => a.Actuelle == PasserLeTemps.Etape.SInstalle, 6f);
            b.Vrai("Un banc à moins de 3 m : il y va et s'assoit", a.Ou == PasserLeTemps.Endroit.Assis);
            await b.Attendre(0.3f); await b.FinImage(); Photo(new Vector3(1.6f, 0.2f, 1.5f), 0.8f);
            await b.Jusqua(() => a.Actuelle == PasserLeTemps.Etape.Passe, 3f);
            for (int i = 0; i < 3; i++)
            {
                await b.Jusqua(() => a.Avancement > 0.22f + i * 0.33f, 4f); await b.FinImage(); Photo(new Vector3(1.5f, 0.15f, 1.6f), 0.65f);
                b.Egal($"Position {i + 1} : bassin sur l'assise", pose.Ecart, 0.105f, 0.02f);
                float pied = Mathf.Min(corps.Jambes[0].bas.position.y, corps.Jambes[1].bas.position.y) - b.Pos.y;
                b.Vrai($"... pieds au sol (cheville à {pied * 100f:0} cm)", pied is > 0.05f and < 0.16f);
            }
            await b.Jusqua(() => !a.EnCours, 6f); await b.Attendre(0.3f);
            b.Vrai("Il se relève devant le banc", corps.Bassin.position.y - b.Pos.y > 0.8f);
            foreach (var g in decor) Object.Destroy(g); decor.Clear();

            // Un mur derrière lui
            Bloc(new Vector3(0f, 1.5f, -1.6f), new Vector3(4f, 3f, 0.3f));
            await b.Placer(B); await b.Attendre(0.3f);
            a.Commencer(10.0, out _);
            await b.Jusqua(() => a.Actuelle == PasserLeTemps.Etape.Passe, 7f);
            b.Vrai("Un mur : il s'adosse", a.Ou == PasserLeTemps.Endroit.Mur);
            for (int i = 0; i < 3; i++)
            {
                await b.Jusqua(() => a.Avancement > 0.22f + i * 0.33f, 4f); await b.FinImage(); Photo(new Vector3(1.7f, 0.15f, 1.7f), 0.95f, 44f);
                b.Vrai($"Position {i + 1} : le dos touche le mur ({pose.Ecart * 100f:0} cm)", pose.Ecart is > 0.09f and < 0.18f);
            }
            await b.Jusqua(() => !a.EnCours, 6f);
        }
        finally { foreach (var g in decor) Object.Destroy(g); b.FermerPlanche("attente_poses"); HeureJeu.Regler(1, 10f); }
    }

    // Le soleil tourne, la nuit tombe, les lampadaires s'allument
    [Essai(G, 443)]
    public static async Awaitable JourPuisNuit(Banc b)
    {
        await b.Placer(B);
        var decor = new List<GameObject>();
        GameObject Bloc(Vector3 p, Vector3 t) { var g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.transform.position = B + p; g.transform.localScale = t; decor.Add(g); return g; }
        try
        {
            var poteau = Bloc(new Vector3(2.5f, 1.7f, 3.5f), new Vector3(0.1f, 3.4f, 0.1f));
            var l = new GameObject("Ampoule").AddComponent<Light>(); decor.Add(l.gameObject);
            (l.type, l.range, l.intensity, l.color, l.spotAngle) = (LightType.Spot, 9f, 60f, new Color(1f, 0.75f, 0.45f), 110f);
            l.transform.SetPositionAndRotation(B + new Vector3(2.2f, 3.4f, 3.4f), Quaternion.Euler(90f, 0f, 0f));
            l.transform.SetParent(poteau.transform, true);
            var nuit = poteau.AddComponent<LumiereDeNuit>();
            Bloc(new Vector3(-2.5f, 0.6f, 4f), new Vector3(1f, 1.2f, 1f));
            JourEtNuit.Actif = true;
            var soleil = RenderSettings.sun != null ? RenderSettings.sun : Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude).First(x => x.type == LightType.Directional);
            b.Vue.Orienter(0f, 8f);
            var directions = new List<Vector3>();
            foreach (float h in new[] { 7f, 10f, 13f, 17.4f, 18.2f, 23f })
            {
                HeureJeu.Regler(1, h); await b.Attendre(1.2f); await b.FinImage();
                b.Ecran($"soleil_{h:00}"); await b.Attendre(0.25f);
                directions.Add(soleil.transform.forward);
                b.Note($"{HeureJeu.Texte} : soleil à {JourEtNuit.DeLaScene.Hauteur:0}°, force {soleil.intensity:0.00}, lampadaire {(nuit.Allumee ? "allumé" : "éteint")}");
            }
            b.Vrai("Les ombres tournent", Vector3.Angle(directions[0], directions[2]) > 40f);
            b.Vrai("Lampadaire allumé la nuit", nuit.Allumee && JourEtNuit.FaitNuit);
            HeureJeu.Regler(2, 10f); await b.Attendre(1.2f);
            b.Vrai("Éteint au matin", !nuit.Allumee && !JourEtNuit.FaitNuit);
            JourEtNuit.Actif = false; await b.Attendre(0.2f);
        }
        finally { JourEtNuit.Actif = false; foreach (var g in decor) if (g != null) Object.Destroy(g); HeureJeu.Regler(1, 10f); }
    }
}
