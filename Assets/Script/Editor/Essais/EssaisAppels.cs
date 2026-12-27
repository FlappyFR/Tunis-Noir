using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

/// <summary>Les appels (docs/TELEPHONE.md, partie 3).</summary>
public static class EssaisAppels
{
    private const string G = "TelephoneAppels";
    private static readonly Vector3 B = new Vector3(-140f, 0f, -140f);
    private static FicheContact C(string cle) => Repertoire.Trouver(cle);

    private static async Awaitable<Telephone> Pret(Banc b, float heure = 19.5f)
    {
        var tel = await EssaisNotifications.Poche(b);
        HeureJeu.Regler(3, heure); Messagerie.Oublier();
        foreach (var c in Repertoire.Tous) { var s = Repertoire.Etat(c); (s.relation, s.connu, s.mort, s.arrete, s.bloque, s.sonnerie) = (c.relation, c.connuAuDebut, false, false, false, -1); }
        EtatTelephone.Actuel.reglages.mode = 1;
        return tel;
    }

    [Essai(G, 470)]
    public static async Awaitable AppelerQuelquun(Banc b)
    {
        var tel = await Pret(b);
        var a = tel.Appels;
        // Depuis l'application, au clavier du téléphone
        tel.Sortir(); await b.Jusqua(() => tel.Main.Pret, 1.5f); tel.Ouvrir("telephone"); await b.Attendre(0.4f);
        await EssaisEcranTelephone.Viser(b, tel, tel.Ecran.Page.Elements[^1]); await EssaisEcranTelephone.Cliquer(b); await b.Attendre(0.3f);
        foreach (char t in "22415760") { await EssaisEcranTelephone.Viser(b, tel, EssaisEcranTelephone.Element(tel, "Touche " + t)); await EssaisEcranTelephone.Cliquer(b); }
        await EssaisEcranTelephone.Copier(b, tel, "appels_clavier");
        await EssaisEcranTelephone.Viser(b, tel, EssaisEcranTelephone.Element(tel, "Appeler")); await EssaisEcranTelephone.Cliquer(b); float t0 = Time.time;
        b.Vrai("Un numéro tapé au clavier : c'est Slim", a.Contact == C("slim") && a.Etape == EtapeDAppel.Compose && tel.EnAppel && !tel.Ouvert);
        await b.Jusqua(() => a.Etape == EtapeDAppel.Sonne, 1f);
        await b.Jusqua(() => a.Etape == EtapeDAppel.EnLigne, 6f);
        b.Vrai($"Libre et ami : il décroche en 2 à 5 s ({Time.time - t0 - 0.5f:0.0} s)", a.Etape == EtapeDAppel.EnLigne && Time.time - t0 - 0.5f is > 1.9f and < 5.1f && SousTitres.Actuel == "Allô ?");
        await b.Attendre(0.5f); await b.FinImage();
        b.OuvrirPlanche(560, 620, 4, 2);
        var corps = b.Joueur.GetComponent<Squelette>();
        void Portraits() { Vector3 p = corps.Tete.position + Vector3.down * 0.06f; Quaternion q = b.Joueur.transform.rotation; foreach (var o in new[] { new Vector3(-0.85f, 0.05f, 0.45f), new Vector3(0f, 0.05f, 1.05f), new Vector3(-0.75f, 0.1f, -0.65f), new Vector3(-0.9f, -0.1f, 2f) }) b.PhotoMonde(p + q * o, p + (o.z > 1.5f ? Vector3.down * 0.3f : Vector3.zero), 40f); }
        Portraits();
        // La souris tourne la caméra, il marche et trotte, sans sprinter
        float cap = b.Vue.Yaw; await b.Taper(Key.LeftAlt); b.Appuyer(Key.W); b.Appuyer(Key.LeftShift);
        await b.Attendre(1.2f);
        for (int i = 0; i < 6; i++) { b.Souris(new Vector2(30f, 0f), 0f); await b.Image(); }
        b.Vrai($"En ligne : il avance ({b.Moteur.VitesseSol:0.0} m/s), sans sprinter, et la souris tourne la caméra", b.Moteur.Allure != Allure.Sprint && b.Moteur.VitesseSol > 1f && Mathf.Abs(Mathf.DeltaAngle(cap, b.Vue.Yaw)) > 5f && tel.EnAppel);
        await b.FinImage(); Portraits(); b.FermerPlanche("appel_oreille");
        b.ToutRelacher(); await b.Taper(Key.LeftAlt);
        b.Ecran("appel_en_ligne"); await b.Attendre(0.3f);
        await b.Taper(Key.F);
        b.Vrai("F raccroche. Il regarde l'écran", a.Etape == EtapeDAppel.Fin && tel.Ouvert);
        t0 = Time.time; await b.Jusqua(() => !tel.Ouvert, 2f);
        b.Vrai($"Puis il range ({Time.time - t0:0.0} s)", Time.time - t0 < 0.9f && a.Recents[0].sorte == Appels.Sorte.Sortant && a.Recents[0].duree > 1f);

        await b.Attendre(0.6f);
    }

    [Essai(G, 473)]
    public static async Awaitable RepondOn(Banc b)
    {
        var tel = await Pret(b);
        var a = tel.Appels;
        float t0;
        // Sur beaucoup d'heures différentes
        string Bilan(string cle, float heure, float relation, bool mort = false)
        {
            var c = C(cle); var s = Repertoire.Etat(c); (s.relation, s.mort) = (relation, mort);
            int oui = 0, refus = 0, absent = 0; float min = 99f, max = 0f;
            for (int i = 0; i < 40; i++)
            {
                HeureJeu.Regler(3 + i / 8 * 7, heure + i % 8 * 0.1f); // toujours un mercredi
                var (r, d, pas) = a.Essayer(c);
                if (r) oui++; else if (pas == IssueDAppel.RefuseParLui) refus++; else if (pas == IssueDAppel.Indisponible) absent++;
                (min, max) = (Mathf.Min(min, d), Mathf.Max(max, d));
            }
            s.mort = false;
            return $"{oui} oui, {refus} refus, {absent} absent, {min:0.0} à {max:0.0} s";
        }
        string libre = Bilan("slim", 19.5f, 80f), travail = Bilan("slim", 12f, 80f), dort = Bilan("slim", 3f, 80f), fache = Bilan("slim", 19.5f, 5f), mort = Bilan("slim", 19.5f, 80f, true);
        b.Note($"libre : {libre} ; travail : {travail} ; dort : {dort} ; fâché : {fache} ; mort : {mort}");
        b.Vrai("Chacun répond selon sa vie", libre.StartsWith("40 oui") && int.Parse(travail.Split(' ')[0]) is > 8 and < 32 && int.Parse(dort.Split(' ')[0]) is > 3 and < 22 && fache.Contains("40 refus") && mort.Contains("40 absent"));
        // Il n'a pas répondu : il rappelle ou il écrit, dans les deux heures
        int rappels = 0, ecrits = 0;
        for (int i = 0; i < 12; i++)
        {
            Messagerie.Oublier(); HeureJeu.Regler(3 + i, 19.2f);
            a.EssayerSansReponse(C("slim")); int n = a.Recents.Count(x => x.sorte == Appels.Sorte.Manque);
            for (int k = 0; k < 24 && !a.Entrant; k++) HeureJeu.Avancer(0.1);
            if (a.Entrant) { rappels++; a.Refuser(); } else if (Messagerie.De(C("slim")).messages.Any(m => m.texte == "Tu m'as appelé ?")) ecrits++;
        }
        b.Vrai($"Sans réponse : dans les 2 h, {rappels} rappels et {ecrits} messages sur 12", rappels + ecrits == 12 && rappels > 0 && ecrits > 0);

        // Numéro inconnu, sans réseau
        await Pret(b);
        a.Appeler("55 555 555"); t0 = Time.time; await b.Jusqua(() => a.Etape == EtapeDAppel.Sonne, 1f);
        b.Egal("Il compose en 0,5 s", Time.time - t0, 0.5f, 0.05f);
        await b.Jusqua(() => a.Etape == EtapeDAppel.Fin, 5f);
        b.Vrai("Un numéro à personne : le réseau le dit", a.Issue == IssueDAppel.Indisponible && SousTitres.Actuel.Contains("pas attribué"));
        await b.Attendre(1.2f); b.Vrai("Il garde le téléphone en main, pour réessayer", tel.Ouvert && !a.EnCours);
        await EssaisEcranTelephone.Copier(b, tel, "appels_recents");
        Reseau.CouperReseau(null, 1.0); await b.Attendre(0.6f);
        a.Appeler(C("slim")); await b.Jusqua(() => a.Etape == EtapeDAppel.Fin, 3f);
        b.Vrai("Aucune barre : aucun appel", a.Issue == IssueDAppel.SansReseau);
        Reseau.Retablir(); await b.Attendre(1.3f);
        await EssaisEcranTelephone.Viser(b, tel, EssaisEcranTelephone.Element(tel, "Récents")); await EssaisEcranTelephone.Cliquer(b); await b.Attendre(0.3f);
        await EssaisEcranTelephone.Copier(b, tel, "appels_recents");
        tel.Partager("telephone", new PartageTelephone { sorte = "contact", texte = "mariem" }); await b.Attendre(0.4f);
        await EssaisEcranTelephone.Copier(b, tel, "appels_contact");
        tel.Ranger(); await b.Attendre(0.6f);
    }

    [Essai(G, 471)]
    public static async Awaitable RecevoirUnAppel(Banc b)
    {
        var tel = await Pret(b);
        var a = tel.Appels;
        var slim = C("slim");
        a.Recevoir(slim); await b.Attendre(0.4f);
        b.Vrai("Dans la poche : il vibre, le bandeau dit qui", a.Entrant && tel.HautParleur.Dernier == ReglagesTelephone.ParDefaut.vibreurPoche && !tel.Ouvert);
        b.Ecran("appel_entrant"); await b.Attendre(0.2f);
        // F maintenu : refuse, sans lampe
        b.Appuyer(Key.F); await b.Attendre(0.7f);
        b.Vrai("F maintenu : refusé, la lampe reste éteinte", !a.EnCours && a.Issue == IssueDAppel.RefuseParLeJoueur && !tel.Lampe.Allumee && !tel.Main.MainPrise);
        await b.Attendre(0.4f); b.Relacher(Key.F); await b.Attendre(0.2f);
        b.Vrai("Rien d'autre en relâchant", !tel.Lampe.Allumee && !tel.Main.MainPrise && a.Recents[0].sorte == Appels.Sorte.Refuse);
        // En main aussi, et à la manette
        tel.Sortir(); await b.Jusqua(() => tel.Main.Pret, 1.5f);
        a.Recevoir(slim); await b.Attendre(0.3f);
        await EssaisEcranTelephone.Copier(b, tel, "appels_entrant");
        b.Bouton(GamepadButton.DpadRight, true); await b.Attendre(0.7f); b.Bouton(GamepadButton.DpadRight, false); await b.Attendre(0.2f);
        b.Vrai("En main, à la manette : flèche droite maintenue refuse aussi", !a.EnCours && !tel.Lampe.Allumee && tel.Ouvert);
        a.Recevoir(slim); await b.Attendre(0.3f); await b.Taper(Key.F); await b.Attendre(0.3f);
        b.Vrai("F : décroché, le téléphone passe à l'oreille", a.Etape == EtapeDAppel.EnLigne && tel.EnAppel);
        await b.Jusqua(() => !a.EnCours, 12f);
        b.Vrai("Sans dialogue, il raccroche au bout de 8 s, et le téléphone est rangé", a.Recents[0].sorte == Appels.Sorte.Entrant && !tel.Ouvert);
        await b.Attendre(0.6f);
        // Lampe allumée : F décroche quand même
        tel.BasculerLaLampe(); await b.Attendre(0.8f);
        a.Recevoir(slim); await b.Attendre(0.2f); await b.Taper(Key.F); await b.Attendre(0.4f);
        b.Vrai("Lampe allumée : F décroche", a.Etape == EtapeDAppel.EnLigne && tel.EnAppel && !tel.Lampe.Allumee);
        b.Sante.RecevoirDegats(12f); await b.Attendre(0.2f);
        b.Vrai("Un coup coupe l'appel", !tel.EnAppel && a.Issue == IssueDAppel.Coupe);
        b.Sante.Soigner(100f); Affrontement.Oublier(); await b.Attendre(1.2f);
        // Personne ne répond : 15 s
        float relation = Repertoire.Relation(slim); a.Recevoir(slim); float t0 = Time.time;
        await b.Jusqua(() => !a.EnCours, 18f);
        b.Egal("Il sonne 15 s", Time.time - t0, 15f, 0.15f);
        b.Vrai("Manqué : pastille, notification, relation", a.Manques == 1 && tel.Trouver("telephone").Pastille == 1 && tel.Notifications.EnAttente.Any(n => n.texte == "Appel manqué") && Repertoire.Relation(slim) < relation);
        tel.Notifications.ToutEffacer();
        // Combat, attente
        Affrontement.Signaler(); a.Recevoir(slim); await b.Attendre(1f);
        b.Vrai("En combat, il attend", !a.EnCours);
        await b.Jusqua(() => a.Entrant, 11f); b.Vrai("Puis il sonne, après 10 s de calme", a.Entrant); a.Refuser();
        await b.Attendre(0.5f); HeureJeu.Regler(3, 14f);
        a.Programmer(slim, 3 * 24d + 18d); EtatTelephone.Enregistrer(); EtatTelephone.Charger();
        tel.Attente.Commencer(9d, out _); await b.Jusqua(() => a.Entrant, 14f);
        b.Vrai($"Un appel prévu à 18 h arrête l'attente ({HeureJeu.Texte}), même après un rechargement", a.Entrant && HeureJeu.Heure is >= 18f and < 18.1f);
        a.Refuser(); await b.Attendre(2f);
        // La sonnerie du contact
        EtatTelephone.Actuel.reglages.mode = 0; Repertoire.Etat(slim).sonnerie = 3;
        a.Recevoir(slim); await b.Image(); b.Vrai("Sa propre sonnerie", tel.HautParleur.Sonne && tel.HautParleur.ClipDeSonnerie == ReglagesTelephone.ParDefaut.sonneries[3].son);
        a.Refuser(); b.Vrai("Elle s'arrête", !tel.HautParleur.Sonne);
        EtatTelephone.Actuel.reglages.mode = 1; await b.Attendre(0.3f);
        Repertoire.Etat(slim).bloque = true; a.Recevoir(slim); b.Vrai("Bloqué : rien", !a.EnCours);
        tel.Notifications.ToutEffacer();
    }

    [Essai(G, 472)]
    public static async Awaitable AppelerEnVrai(Banc b)
    {
        var tel = await Pret(b);
        var a = tel.Appels;
        var slim = C("slim");
        var ici = GensDEssai.Blessable(B + new Vector3(1.6f, 0f, 3.2f), 200f, "Slim en vrai"); ici.gameObject.AddComponent<PersonneDuRepertoire>().Contact = slim;
        var voisin = GensDEssai.Blessable(B + new Vector3(-3.4f, 0f, 1f), 90f, "Voisin");
        foreach (var x in new[] { ici, voisin }) if (x.TryGetComponent<PedestrianAI>(out var ia)) ia.enabled = false;
        await b.Attendre(1f);
        int oreilles = 0; Appels.Ecoute += Compter; void Compter(GameObject qui, FicheContact c) => oreilles += qui == voisin.gameObject ? 1 : 100;
        a.Appeler(slim);
        var lui = await Attrape(b, ici);
        await b.Jusqua(() => a.Etape == EtapeDAppel.EnLigne, 8f); await b.Attendre(0.5f); await b.FinImage();
        b.Vrai("Il est à côté : il sort son propre téléphone et parle en vrai", lui != null && lui.Main.Visible && lui.Main.Tenu == TelephoneEnMain.Maniere.Oreille && lui.Main.Actuelle == TelephoneEnMain.Etape.EnMain);
        b.OuvrirPlanche(700, 560, 2, 1);
        Vector3 p = (b.Pos + ici.transform.position) * 0.5f + Vector3.up * 1.3f;
        b.PhotoMonde(p + new Vector3(-3.6f, 0.4f, 0.4f), p, 46f); Vector3 t = ici.GetComponent<Squelette>().Tete.position; b.PhotoMonde(t + ici.transform.rotation * new Vector3(-0.8f, 0f, 1f), t + Vector3.down * 0.1f, 44f);
        b.FermerPlanche("appel_en_vrai");
        b.Egal("Le voisin, à 3,5 m, entend une seule fois", oreilles, 1);
        a.Raccrocher(); await b.Attendre(2f);
        b.Vrai("Les deux rangent leur téléphone", !lui.Main.MainPrise && !tel.Main.MainPrise);
        b.Moteur.AccroupiVoulu = true; await b.Attendre(0.7f); oreilles = 0;
        a.Appeler(C("mariem")); await b.Jusqua(() => a.Etape == EtapeDAppel.EnLigne, 8f); await b.Attendre(1.2f);
        b.Egal("Accroupi, il parle bas : plus personne n'entend", oreilles, 0);
        a.Raccrocher(); b.Moteur.AccroupiVoulu = false; Appels.Ecoute -= Compter; await b.Attendre(1.5f);
        // Les secours
        LaRue.Oublier(); EtatBlesse secouru = null; Appels.SecoursAppeles += Noter; void Noter(Vector3 ou, EtatBlesse e) => secouru = e;
        GensDEssai.Balle(voisin.Corps, ZoneDuCorps.Ventre); for (int i = 0; i < 6 && !voisin.HorsDeCombat; i++) { GensDEssai.Balle(voisin.Corps, ZoneDuCorps.Ventre); await b.Attendre(0.3f); }
        Affrontement.Oublier(); await b.Attendre(0.5f);
        a.Appeler(C("secours")); await b.Jusqua(() => a.Etape == EtapeDAppel.EnLigne, 5f);
        b.Vrai("Les secours : le blessé est signalé, et la rue le sait", secouru == voisin && LaRue.Journal.Any(x => x.acte == Acte.Soigner));
        HeureJeu.Avancer(0.26); b.Vrai($"Un quart d'heure de jeu après, il est sauvé ({voisin.Actuel})", voisin.Secouru && voisin.EstVivant);
        Appels.SecoursAppeles -= Noter; a.Raccrocher(); await b.Attendre(1.2f);
        GensDEssai.Vider(); LaRue.Oublier(); HeureJeu.Regler(1, 10f); Messagerie.Recaler();
    }

    private static async Awaitable<PersonneAuTelephone> Attrape(Banc b, EtatBlesse e) { PersonneAuTelephone p = null; await b.Jusqua(() => e.TryGetComponent(out p), 3f); return p; }
}
