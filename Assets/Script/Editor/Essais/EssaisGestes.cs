using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

/// <summary>Les gestes du conducteur et l'équipement de la voiture : contact, ceinture, klaxon, clignotants, phares, vitre, radio...</summary>
public static class EssaisGestes
{
    private static async Awaitable<(Habitacle h, CorpsConducteur c, GestesHabitacle g, EquipementVoiture e)> AuVolant(Banc b)
    {
        var (h, c) = await EssaisVoiture.AuVolant(b);
        await b.Attendre(0.4f);
        return (h, c, b.Joueur.GetComponent<GestesHabitacle>(), h.GetComponent<EquipementVoiture>());
    }

    // Distance entre le bout d'un doigt et un point de la voiture, en centimètres (l'os s'arrête un peu avant le bout)
    private static float Doigt(CorpsConducteur c, int main, int doigt, Habitacle h, ContactVehicule ou)
    {
        Transform o = c.Corps.Doigts[main].Bout(doigt);
        Vector3 bout = o.position + (o.position - o.parent.position) * 0.85f;
        return Vector3.Distance(bout, h.Point(ou)) * 100f;
    }

    // Attend que cette main touche la commande de son geste ; renvoie le temps mis
    private static async Awaitable<float> Contact(Banc b, GestesHabitacle g, int main, string nom, float maximum = 1.5f)
    {
        float debut = Time.time;
        await b.Jusqua(() => g.EnCours(main) == nom && g.Touche(main), maximum);
        await b.FinImage();
        return Time.time - debut;
    }

    private static async Awaitable Retour(Banc b, CorpsConducteur c, int main) => await b.Jusqua(() => Equals(c.Mains[main].Cible, MainsVolant.Cercle) && c.Mains[main].Posee, 2f);

    [Essai("Gestes", 160)]
    public static async Awaitable ContactMis(Banc b)
    {
        var h = await EssaisVoiture.Auto(b);
        await b.Placer(h.transform.TransformPoint(-2.2f, 0f, -0.4f), h.transform.eulerAngles.y + 90f);
        var g = b.Joueur.GetComponent<GestesHabitacle>(); var c = b.Joueur.GetComponent<CorpsConducteur>(); var e = h.GetComponent<EquipementVoiture>();
        await b.Taper(Key.E);
        await b.Jusqua(() => c.Assis && c.Conduit && !c.Libre.HasValue, 6f);
        float assis = Time.time;
        b.Vrai("assis, moteur encore coupe", !h.Conduite.MoteurAllume && h.Conduite.Regime < 400f, h.Conduite.Regime);
        b.Vrai("la conduite repond deja", h.Conduite.Voiture.HasDriver);
        b.Vrai("tableau de bord eteint avant la cle", !e.Contact);
        await b.Jusqua(() => Equals(c.Mains[1].Cible, "clé"), 1.5f); // il vérifie d'abord le point mort
        await Contact(b, g, 1, "contact");
        b.Vrai("les doigts tiennent la cle (cm)", Doigt(c, 1, 1, h, ContactVehicule.Clef) < 3.5f, Doigt(c, 1, 1, h, ContactVehicule.Clef));
        b.Vrai("voyants d'abord, moteur ensuite", e.Contact && !h.Conduite.MoteurAllume && e.VoyantAllume("Batterie") && e.VoyantAllume("Ceinture"));
        float secousse = 0f, attend = Time.time;
        while (!h.Conduite.MoteurAllume && Time.time - attend < 2f) await b.FinImage();
        float mis = Time.time - assis;
        b.Vrai("moteur en route environ une seconde apres s'etre assis", mis > 0.5f && mis < 1.15f, mis);
        for (float t = Time.time; Time.time - t < 0.4f;) { await b.FinImage(); secousse = Mathf.Max(secousse, Mathf.Abs(ReponseCaisse.De(h).Decalage.z)); }
        b.Vrai("la caisse tremble au demarrage", secousse > 0.05f, secousse);
        await b.Attendre(0.8f);
        b.Vrai("l'aiguille monte au ralenti", h.Conduite.Regime > 700f && h.Conduite.Regime < 1100f, h.Conduite.Regime);
        b.Vrai("batterie et huile eteintes, ceinture allumee", !e.VoyantAllume("Batterie") && !e.VoyantAllume("Huile") && e.VoyantAllume("Ceinture"));
        await b.Attendre(0.8f);
        b.Vrai("les deux mains sur le volant", Equals(c.Mains[0].Cible, MainsVolant.Cercle) && Equals(c.Mains[1].Cible, MainsVolant.Cercle));
        // Sortie : il coupe le moteur
        await b.Taper(Key.E);
        await b.Jusqua(() => !c.Assis, 5f);
        b.Vrai("moteur coupe en sortant", !h.Conduite.MoteurAllume && !e.Contact);
        await b.Attendre(0.5f);
        // Et s'il veut partir tout de suite, il part
        await b.Taper(Key.E);
        await b.Jusqua(() => c.Assis && c.Conduit && !c.Libre.HasValue, 6f);
        b.Appuyer(Key.W);
        await b.Attendre(0.1f);
        b.Vrai("il accelere : le moteur prend tout de suite", h.Conduite.MoteurAllume);
        await b.Jusqua(() => h.Conduite.VitesseKmh > 5f, 2f);
        b.Vrai("la voiture avance sans attendre", h.Conduite.VitesseKmh > 4.9f, h.Conduite.VitesseKmh);
        b.ToutRelacher();
        EssaisVoiture.Ranger(b, h);
    }

    [Essai("Gestes", 161)]
    public static async Awaitable Ceinture(Banc b)
    {
        var (h, c, g, e) = await AuVolant(b);
        var s = h.GetComponent<Ceintures>();
        int sons = SonsDuJeu.NombreJoues;
        float debut = Time.time;
        await b.Taper(Key.X);
        b.Vrai("la main gauche va chercher la languette", g.EnCours(0) == "ceinture");
        await Contact(b, g, 0, "ceinture");
        b.Vrai("elle la saisit (cm)", c.Mains[0].Manque < 0.02f, c.Mains[0].Manque * 100f);
        b.Vrai("rien n'est attache avant la boucle", !g.Attache);
        var (haut, bas) = s.Appuis(0);
        b.Vrai("la sangle s'appuie sur l'epaule, la poitrine et les hanches", haut >= 6 && bas >= 4, $"{haut} et {bas} appuis");
        float ecart = 0f;
        while (!g.Attache && Time.time - debut < 3f)
        {
            await b.FinImage();
            if (s.Etat(0) != Ceintures.EtatSangle.Tenue) continue;
            float De(int m) { var d = c.Corps.Doigts[m]; return Vector3.Distance(h.transform.TransformPoint(s.Languette(0)), (d.Bout(0).position + d.Bout(1).position) * 0.5f); }
            ecart = Mathf.Max(ecart, Mathf.Min(De(0), De(1)));
        }
        b.Vrai("la languette reste dans les doigts (cm)", ecart < 0.045f, ecart * 100f);
        b.Vrai("attachee en 1,1 s environ", Time.time - debut > 0.8f && Time.time - debut < 1.5f, Time.time - debut);
        b.Vrai("clic, et voyant eteint", SonsDuJeu.NombreJoues > sons);
        await b.Image(2);
        b.Vrai("voyant de ceinture eteint", !e.VoyantAllume("Ceinture"));
        b.Vrai("la main droite l'a attachee", g.EnCours(1) == "boucler");
        await b.Attendre(0.9f);
        b.Vrai("mains revenues au volant", Equals(c.Mains[0].Cible, MainsVolant.Cercle) && Equals(c.Mains[1].Cible, MainsVolant.Cercle));
        // Sur le corps, jamais loin de la poitrine
        await b.FinImage();
        Vector3 poitrine = h.transform.InverseTransformPoint(c.Corps.Colonne[c.Corps.Colonne.Length - 1].position);
        float devant = 0f;
        foreach (var p in s.Trace(0)) if (Mathf.Abs(p.x - poitrine.x) < 0.10f && Mathf.Abs(p.y - poitrine.y) < 0.07f) devant = Mathf.Max(devant, p.z - poitrine.z);
        b.Vrai("elle passe devant la poitrine (cm)", devant > 0.09f && devant < 0.25f, devant * 100f);
        // Détacher
        await b.Taper(Key.X);
        await b.Jusqua(() => !g.Attache, 1.5f);
        b.Vrai("detachee", !g.Attache);
        await b.Attendre(1f);
        b.Egal("la sangle s'est rangee", s.Etat(0), Ceintures.EtatSangle.Rangee);
        // Attaché, il se détache avant de sortir
        await b.Taper(Key.X);
        await b.Jusqua(() => g.Attache, 2f);
        await b.Attendre(0.8f);
        bool accroche = false;
        await b.Taper(Key.E);
        while (c.Assis && Time.time - debut < 14f) { await b.FinImage(); if (c.Libre.HasValue && g.Attache) accroche = true; }
        b.Vrai("il se detache avant de se lever", !accroche && !g.Attache);
        EssaisVoiture.Ranger(b, h);
    }

    [Essai("Gestes", 162)]
    public static async Awaitable Klaxon(Banc b)
    {
        var (h, c, g, e) = await AuVolant(b);
        b.Appuyer(Key.H);
        await b.Image(2);
        b.Vrai("le son part tout de suite", e.Klaxonne);
        await b.Attendre(0.25f);
        await b.FinImage();
        Transform main = c.Corps.Bras[1].bas;
        b.Vrai("la paume droite est sur le volant", g.EnCours(1) == "klaxon" && g.Touche(1) && c.Mains[1].Manque < 0.02f, Vector3.Distance(main.position, h.Point(ContactVehicule.Klaxon)));
        await b.Attendre(0.5f);
        b.Vrai("il dure tant qu'on appuie", e.Klaxonne);
        b.Relacher(Key.H);
        await b.Image(3);
        b.Vrai("puis s'arrete", !e.Klaxonne);
        await Retour(b, c, 1);
        b.Vrai("la main revient", Equals(c.Mains[1].Cible, MainsVolant.Cercle));
        // À fond de volant aussi
        b.Appuyer(Key.W); await b.Attendre(1.5f); b.Appuyer(Key.D); await b.Attendre(0.5f);
        b.Appuyer(Key.H); await b.Image(2);
        b.Vrai("en plein virage, aucun retard", e.Klaxonne);
        await b.Attendre(0.3f);
        b.Vrai("il garde une main au volant", c.Mains[0].Cible == MainsVolant.Cercle || c.Mains[1].Cible == MainsVolant.Cercle);
        b.ToutRelacher();
        EssaisVoiture.Ranger(b, h);
    }

    [Essai("Gestes", 163)]
    public static async Awaitable Manettes(Banc b)
    {
        var (h, c, g, e) = await AuVolant(b);
        bool avant = false;
        System.Action<string> suivre = _ => avant |= g.EnCours(0) == "clignotant" && e.Clignotant == 0 && !g.Touche(0);
        g.Repere += suivre;
        await b.Taper(Key.Comma);
        b.Vrai("rien avant le contact des doigts", e.Clignotant == 0);
        await Contact(b, g, 0, "clignotant");
        b.Vrai("les doigts touchent la manette (cm)", Doigt(c, 0, 2, h, ContactVehicule.CommodoGauche) < 3.5f, Doigt(c, 0, 2, h, ContactVehicule.CommodoGauche));
        b.Egal("clignotant gauche", e.Clignotant, -1);
        bool allume = false, eteint = false; int tics = SonsDuJeu.NombreJoues;
        for (float t = Time.time; Time.time - t < 1.5f;) { await b.Image(); if (e.LampesOranges) allume = true; else eteint = true; }
        b.Vrai("les lampes clignotent avec le tic-tac", allume && eteint && SonsDuJeu.NombreJoues - tics >= 3);
        b.Vrai("la manette a bouge", Mathf.Abs(h.Valeur(PieceVehicule.CommodoGauche)) > 5f, h.Valeur(PieceVehicule.CommodoGauche));
        // Un virage à gauche, puis tout droit : il s'éteint seul
        b.Appuyer(Key.W); await b.Attendre(1.2f); b.Appuyer(Key.A); await b.Attendre(0.9f); b.Relacher(Key.A);
        await b.Jusqua(() => e.Clignotant == 0, 2.5f);
        b.Egal("arrete tout seul apres le virage", e.Clignotant, 0);
        b.Relacher(Key.W);
        await b.Attendre(0.8f);
        await b.Taper(Key.L);
        await b.Jusqua(() => e.PharesAllumes, 1.5f);
        await b.Attendre(0.3f);
        int faisceaux = 0;
        foreach (var l in h.GetComponentsInChildren<Light>()) if (l.enabled && l.type == LightType.Spot && l.intensity > 10f) faisceaux++;
        b.Vrai("phares : deux faisceaux et le voyant", faisceaux == 2 && e.VoyantAllume("Phares"), $"{faisceaux}");
        await b.Attendre(0.4f);
        await b.Taper(Key.O);
        await b.Jusqua(() => e.EssuieGlaces == 1, 1.5f);
        float angle = 0f;
        for (float t = Time.time; Time.time - t < 1f;) { await b.Image(); angle = Mathf.Max(angle, h.Valeur(PieceVehicule.BalaiGauche)); }
        b.Vrai("les balais balaient tout le pare-brise", angle > 80f, angle);
        for (int i = 0; i < 3; i++) { await b.Taper(Key.O); await b.Attendre(0.8f); } // moyen, rapide, arrêt
        await b.Attendre(2f);
        b.Vrai("puis reviennent a leur place", e.EssuieGlaces == 0 && h.Valeur(PieceVehicule.BalaiGauche) < 0.5f, h.Valeur(PieceVehicule.BalaiGauche));
        // Les deux clignotants : détresse
        b.Appuyer(Key.Comma); await b.Image(1); b.Appuyer(Key.Period); await b.Image(2); b.Relacher(Key.Comma, Key.Period);
        await b.Jusqua(() => e.Detresse, 1.5f);
        b.Vrai("les deux ensemble : feux de detresse", e.Detresse);
        b.Vrai("l'index touche le bouton (cm)", Doigt(c, 1, 1, h, ContactVehicule.Detresse) < 3.5f, Doigt(c, 1, 1, h, ContactVehicule.Detresse));
        g.Repere -= suivre;
        EssaisVoiture.Ranger(b, h);
    }

    [Essai("Gestes", 164)]
    public static async Awaitable Vitre(Banc b)
    {
        var (h, c, g, e) = await AuVolant(b);
        var corps = h.GetComponent<Rigidbody>();
        Vector3 centre = corps.centerOfMass, inertie = corps.inertiaTensor;
        await b.Taper(Key.B);
        await b.Attendre(0.4f);
        b.Vrai("un appui court ne fait rien", g.EnCours(0) == null && e.VitreOuverte(-1) == 0f);
        b.Appuyer(Key.B);
        await b.Jusqua(() => g.EnCours(0) == "vitre", 1f);
        b.Vrai("rien avant le contact", e.VitreOuverte(-1) == 0f);
        await Contact(b, g, 0, "vitre");
        b.Vrai("l'index est sur le bouton (cm)", Doigt(c, 0, 1, h, ContactVehicule.VitreGauche) < 3.5f, Doigt(c, 0, 1, h, ContactVehicule.VitreGauche));
        await b.Attendre(1f);
        b.Vrai("elle descend en 3 s environ", e.VitreOuverte(-1) > 0.25f && e.VitreOuverte(-1) < 0.45f, e.VitreOuverte(-1));
        b.Relacher(Key.B);
        await b.Image(3);
        float ici = e.VitreOuverte(-1);
        await b.Attendre(0.5f);
        b.Egal("elle s'arrete quand il lache", e.VitreOuverte(-1), ici, 0.01f);
        b.Appuyer(Key.B); await b.Attendre(2.6f); b.Relacher(Key.B);
        b.Vrai("la fois suivante, elle remonte", e.VitreOuverte(-1) < 0.02f, e.VitreOuverte(-1));
        b.Vrai("la voiture pese pareil (conduite inchangee)", (corps.centerOfMass - centre).magnitude < 1e-4f && (corps.inertiaTensor - inertie).magnitude < 0.01f);
        EssaisVoiture.Ranger(b, h);
    }

    [Essai("Gestes", 165)]
    public static async Awaitable Radio(Banc b)
    {
        var (h, c, g, e) = await AuVolant(b);
        var r = h.GetComponent<EmetteurRadio>();
        bool allumee = r.Allumee, tot = false;
        System.Action verifier = () => tot |= !g.Touche(1);
        r.Change += verifier;
        b.Appuyer(Key.R); await b.Attendre(0.45f); b.Relacher(Key.R);
        await b.Jusqua(() => r.Allumee != allumee, 1.5f);
        await b.FinImage();
        b.Vrai("R maintenu : la radio s'allume au contact du doigt (cm)", r.Allumee != allumee && Doigt(c, 1, 1, h, ContactVehicule.RadioMarche) < 4f, Doigt(c, 1, 1, h, ContactVehicule.RadioMarche));
        await Retour(b, c, 1);
        b.Egal("l'appui long n'a pas change de station", r.Rang, 0);
        if (!r.Allumee) r.Basculer();
        tot = false;
        await b.Taper(Key.R);
        await Contact(b, g, 1, "station");
        await b.Jusqua(() => r.Rang == 1, 0.5f);
        b.Egal("station suivante", r.Rang, 1);
        // Trois changements de suite : la main reste là
        int retours = 0;
        System.Action<string> compter = s => { if (s == "RetourVolant") retours++; };
        g.Repere += compter;
        for (int i = 0; i < 3; i++) { await b.Taper(Key.R); await b.Attendre(0.22f); }
        await b.Jusqua(() => r.Rang == 4, 1f);
        b.Vrai("trois changements de suite sans quitter la radio", r.Rang == 4 && retours == 0 && g.EnCours(1) == "station", $"rang {r.Rang}, {retours} retours");
        await Retour(b, c, 1);
        b.Appuyer(Key.LeftShift); await b.Taper(Key.R); b.Relacher(Key.LeftShift);
        await b.Jusqua(() => r.Rang == 3, 1.5f);
        b.Egal("Maj + R : la precedente", r.Rang, 3);
        await Retour(b, c, 1);
        int cran = r.Cran;
        for (int i = 0; i < 2; i++) { b.Souris(default, 120f); await b.Image(2); b.Souris(); await b.Image(2); }
        await b.Jusqua(() => r.Cran == cran + 2, 1.5f);
        b.Egal("molette : le volume monte de deux crans", r.Cran, cran + 2);
        await b.Attendre(0.15f);
        await b.FinImage();
        b.Vrai("le bouton tourne avec les doigts", h.Valeur(PieceVehicule.BoutonVolume) > (cran + 1) * 27f, h.Valeur(PieceVehicule.BoutonVolume));
        b.Vrai("les doigts sont dessus (cm)", Doigt(c, 1, 1, h, ContactVehicule.RadioVolume) < 4f, Doigt(c, 1, 1, h, ContactVehicule.RadioVolume));
        await Retour(b, c, 1);
        b.Vrai("jamais avant le contact du doigt", !tot);
        r.Change -= verifier;
        g.Repere -= compter;
        // En virage, il attend
        b.Appuyer(Key.W); await b.Attendre(1.3f); b.Appuyer(Key.D); await b.Attendre(0.35f);
        int avant = r.Rang;
        await b.Taper(Key.R);
        await b.Attendre(0.7f);
        b.Vrai("en plein virage, la main droite attend", r.Rang == avant && Mathf.Abs(h.AngleVolant) > 45f, h.AngleVolant);
        b.Relacher(Key.D);
        await b.Jusqua(() => r.Rang == avant + 1, 3f);
        b.Vrai("le virage fini, il change de station", r.Rang == avant + 1 && Mathf.Abs(h.AngleVolant) < 60f, h.AngleVolant);
        b.ToutRelacher();
        EssaisVoiture.Ranger(b, h);
    }

    [Essai("Gestes", 166)]
    public static async Awaitable FreinEtChoc(Banc b)
    {
        var (h, c, g, e) = await AuVolant(b);
        b.Appuyer(Key.W); await b.Attendre(2f); b.Relacher(Key.W);
        b.Appuyer(Key.Space);
        await b.Image(3);
        b.Vrai("frein a main : aucun retard", h.Conduite.FreinAMain);
        await b.Attendre(0.35f);
        await b.FinImage();
        b.Vrai("le levier est monte, la main le tient", h.Valeur(PieceVehicule.FreinAMain) > 20f && g.EnCours(1) == "frein à main" && g.Touche(1), h.Valeur(PieceVehicule.FreinAMain));
        b.Vrai("la main y est vraiment (cm)", c.Mains[1].Manque < 0.02f, c.Mains[1].Manque * 100f);
        b.Relacher(Key.Space);
        await Retour(b, c, 1);
        b.Vrai("le levier redescend, la main revient", h.Valeur(PieceVehicule.FreinAMain) < 1f && Equals(c.Mains[1].Cible, MainsVolant.Cercle));
        await b.Attendre(1.5f);
        // Un choc au milieu d'un geste
        await b.Taper(Key.X);
        await b.Attendre(0.6f);
        b.Vrai("il tire la ceinture", g.EnCours(0) == "ceinture");
        h.GetComponent<Rigidbody>().AddForce(-h.transform.forward * 12f, ForceMode.VelocityChange);
        await b.Attendre(0.3f);
        b.Vrai("un choc interrompt tout", g.EnCours(0) == null && g.EnCours(1) == null && g.EnAttente(1) == 0 && !g.Attache);
        await b.Attendre(1.2f);
        b.Vrai("la main est revenue, la sangle s'est rangee", Equals(c.Mains[1].Cible, MainsVolant.Cercle) && h.GetComponent<Ceintures>().Etat(0) == Ceintures.EtatSangle.Rangee);
        EssaisVoiture.Ranger(b, h);
    }

    [Essai("Gestes", 167)]
    public static async Awaitable ALaManette(Banc b)
    {
        var (h, c, g, e) = await AuVolant(b);
        var r = h.GetComponent<EmetteurRadio>();
        if (!r.Allumee) r.Basculer();
        int rang = r.Rang, cran = r.Cran;
        async Awaitable Tenir(GamepadButton x, float duree) { b.Bouton(x, true); await b.Attendre(duree); b.Bouton(x, false); await b.Image(1); }
        await b.TaperBouton(GamepadButton.DpadRight);
        await b.Jusqua(() => r.Rang == rang + 1, 1.5f);
        b.Egal("fleche droite : station suivante", r.Rang, rang + 1);
        await Retour(b, c, 1);
        await b.TaperBouton(GamepadButton.DpadUp);
        await b.Jusqua(() => r.Cran == cran + 1, 1.5f);
        b.Egal("fleche haut : volume", r.Cran, cran + 1);
        await Retour(b, c, 1);
        await Tenir(GamepadButton.DpadUp, 0.5f);
        await b.Jusqua(() => e.PharesAllumes, 1.5f);
        b.Vrai("fleche haut maintenue : phares, et pas le volume", e.PharesAllumes && r.Cran == cran + 1);
        await b.Attendre(0.5f);
        b.Bouton(GamepadButton.LeftShoulder, true); await b.Image(1);
        await b.TaperBouton(GamepadButton.DpadLeft);
        b.Bouton(GamepadButton.LeftShoulder, false);
        await b.Jusqua(() => e.Clignotant == -1, 1.5f);
        b.Vrai("LB + fleche gauche : clignotant, et pas la station", e.Clignotant == -1 && r.Rang == rang + 1);
        await b.Attendre(0.6f);
        await Tenir(GamepadButton.DpadLeft, 0.5f);
        await b.Jusqua(() => g.Attache, 2f);
        b.Vrai("fleche gauche maintenue : ceinture", g.Attache && r.Rang == rang + 1);
        await b.Attendre(1.2f);
        await Tenir(GamepadButton.DpadDown, 1.6f);
        b.Vrai("fleche bas maintenue : vitre", e.VitreOuverte(-1) > 0.15f && r.Cran == cran + 1, e.VitreOuverte(-1));
        b.Bouton(GamepadButton.LeftStick, true); await b.Image(2);
        b.Vrai("stick gauche : klaxon", e.Klaxonne);
        b.Bouton(GamepadButton.LeftStick, false);
        await Tenir(GamepadButton.DpadRight, 0.5f);
        await b.Jusqua(() => !r.Allumee, 1.5f);
        b.Vrai("fleche droite maintenue : la radio s'eteint", !r.Allumee && r.Rang == rang + 1);
        EssaisVoiture.Ranger(b, h);
    }

    // ------------------------------------------------------------------
    // Photos
    // ------------------------------------------------------------------

    private static void Prendre(Banc b, Habitacle h, Vector3 de, Vector3 vers, float champ) => b.PhotoMonde(h.transform.TransformPoint(de), h.transform.TransformPoint(vers), champ);

    [Essai("PhotosGestes", 540)]
    public static async Awaitable Mains(Banc b)
    {
        var (h, c, g, e) = await AuVolant(b);
        EssaisPhotosVoiture.Eclairer(h);
        var r = h.GetComponent<EmetteurRadio>();
        b.OuvrirPlanche(420, 340, 4, 4);
        async Awaitable Deux(int main, string nom, Vector3 de, Vector3 vers, float champ)
        {
            await Contact(b, g, main, nom);
            b.Note($"{nom} : manque {c.Mains[main].Manque * 100f:0.0} cm");
            Prendre(b, h, de, vers, champ);
            EssaisPhotosVoiture.Cabine(b, h, 1);
        }
        b.Appuyer(Key.H); await Deux(1, "klaxon", new Vector3(-0.1f, 1.02f, 0.05f), new Vector3(-0.37f, 0.8f, 0.26f), 55f); b.Relacher(Key.H); await b.Attendre(0.7f);
        await b.Taper(Key.Comma); await Deux(0, "clignotant", new Vector3(-0.40f, 0.95f, 0.42f), new Vector3(-0.57f, 0.80f, 0.28f), 55f); await b.Attendre(0.7f);
        await b.Taper(Key.O); await Deux(1, "essuie-glaces", new Vector3(-0.02f, 0.92f, 0.42f), new Vector3(-0.18f, 0.80f, 0.27f), 55f); await b.Attendre(0.7f);
        b.Appuyer(Key.B); await Deux(0, "vitre", new Vector3(-0.45f, 0.90f, 0.10f), new Vector3(-0.75f, 0.68f, 0.30f), 55f); b.Relacher(Key.B); await b.Attendre(0.7f);
        g.Radio(); await Deux(1, "radio", new Vector3(0.28f, 0.82f, 0.12f), new Vector3(-0.05f, 0.62f, 0.42f), 50f); await b.Attendre(0.7f);
        if (!r.Allumee) r.Basculer();
        g.Volume(2); await Deux(1, "volume", new Vector3(0.28f, 0.82f, 0.12f), new Vector3(-0.05f, 0.62f, 0.42f), 50f); await b.Attendre(1f);
        g.Station(1); await Deux(1, "station", new Vector3(-0.22f, 0.85f, 0.10f), new Vector3(0.05f, 0.62f, 0.42f), 50f); await b.Attendre(1f);
        g.Detresse(); await Deux(1, "détresse", new Vector3(0.35f, 1.10f, 0.15f), new Vector3(-0.02f, 0.88f, 0.42f), 50f); await b.Attendre(0.7f);
        b.FermerPlanche("gestes_mains");
        EssaisVoiture.Ranger(b, h);
    }

    [Essai("PhotosGestes", 541)]
    public static async Awaitable CeintureEnPhotos(Banc b)
    {
        var (h, c, g, e) = await AuVolant(b);
        EssaisPhotosVoiture.Eclairer(h);
        b.OuvrirPlanche(420, 340, 4, 5);
        await b.Taper(Key.X);
        for (int i = 0; i < 7; i++) { await b.Attendre(0.15f); await b.FinImage(); EssaisPhotosVoiture.Cabine(b, h, 1, 0); }
        await b.Attendre(0.35f); await b.FinImage(); EssaisPhotosVoiture.Cabine(b, h, 1);
        await b.Attendre(0.9f); await b.FinImage(); EssaisPhotosVoiture.Cabine(b, h, 1, 0);
        Prendre(b, h, new Vector3(-0.30f, 1.15f, 0.25f), new Vector3(-0.45f, 0.80f, -0.35f), 60f);
        Prendre(b, h, new Vector3(-0.20f, 0.98f, 0.10f), new Vector3(-0.40f, 0.52f, -0.22f), 60f);
        b.FermerPlanche("gestes_ceinture");
        EssaisVoiture.Ranger(b, h);
    }

    [Essai("PhotosGestes", 542)]
    public static async Awaitable Clef(Banc b)
    {
        var h = await EssaisVoiture.Auto(b);
        await b.Placer(h.transform.TransformPoint(-2.2f, 0f, -0.4f), h.transform.eulerAngles.y + 90f);
        var g = b.Joueur.GetComponent<GestesHabitacle>(); var c = b.Joueur.GetComponent<CorpsConducteur>();
        EssaisPhotosVoiture.Eclairer(h);
        await b.Taper(Key.E);
        await b.Jusqua(() => c.Assis && c.Conduit && !c.Libre.HasValue, 6f);
        b.OuvrirPlanche(420, 340, 4, 3);
        for (int i = 0; i < 4; i++)
        {
            await b.Attendre(i == 0 ? 0.3f : 0.17f); await b.FinImage();
            Prendre(b, h, new Vector3(-0.05f, 0.95f, 0.15f), new Vector3(-0.28f, 0.74f, 0.38f), 55f);
            EssaisPhotosVoiture.Cabine(b, h, 1);
        }
        await b.Attendre(1.5f);
        b.Appuyer(Key.W); await b.Attendre(1.5f); b.Relacher(Key.W);
        b.Appuyer(Key.Space); await b.Attendre(0.3f); await b.FinImage();
        Prendre(b, h, new Vector3(0.30f, 0.85f, 0.15f), new Vector3(-0.02f, 0.52f, -0.08f), 55f); EssaisPhotosVoiture.Cabine(b, h, 1);
        b.Relacher(Key.Space);
        b.FermerPlanche("gestes_clef");
        EssaisVoiture.Ranger(b, h);
    }

    [Essai("PhotosGestes", 543)]
    public static async Awaitable Lampes(Banc b)
    {
        var (h, c, g, e) = await AuVolant(b);
        var soleils = new List<(Light l, float i)>();
        foreach (var l in Object.FindObjectsByType<Light>()) if (l.type == LightType.Directional) { soleils.Add((l, l.intensity)); l.intensity *= 0.04f; }
        float ambiance = RenderSettings.ambientIntensity; Color ciel = RenderSettings.ambientLight;
        b.OuvrirPlanche(560, 380, 3, 2);
        e.BasculerLesPhares(); g.Detresse();
        await b.Jusqua(() => e.Detresse, 2f); await b.Attendre(0.9f); await b.Jusqua(() => e.LampesOranges, 1f); await b.Attendre(0.1f); await b.FinImage();
        Prendre(b, h, new Vector3(-3.2f, 1.5f, 6.5f), new Vector3(0f, 0.6f, 1.5f), 40f);
        Prendre(b, h, new Vector3(-2.6f, 1.4f, -5.6f), new Vector3(0f, 0.7f, -1.5f), 40f);
        Prendre(b, h, new Vector3(-0.37f, 1.06f, -0.10f), new Vector3(-0.37f, 0.90f, 0.5f), 34f);
        b.Appuyer(Key.W); await b.Attendre(1.5f); b.Relacher(Key.W); b.Appuyer(Key.S); await b.Attendre(0.25f); await b.FinImage();
        Prendre(b, h, new Vector3(-2.6f, 1.4f, -5.6f), new Vector3(0f, 0.7f, -1.5f), 40f);
        b.ToutRelacher(); await b.Attendre(1.2f); await b.FinImage();
        Prendre(b, h, new Vector3(-6f, 3.2f, -7f), new Vector3(0f, 0.3f, 8f), 60f);
        EssaisPhotosVoiture.Cabine(b, h, 2);
        b.FermerPlanche("gestes_lampes");
        foreach (var (l, i) in soleils) l.intensity = i;
        RenderSettings.ambientIntensity = ambiance; RenderSettings.ambientLight = ciel;
        EssaisVoiture.Ranger(b, h);
    }
}
