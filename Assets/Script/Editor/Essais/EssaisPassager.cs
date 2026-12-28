using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Le passager et les gestes d'ambiance (docs/VOITURE.md, étape 11).</summary>
public static class EssaisPassager
{
    private const string G = "Passager";
    private static T Le<T>(Banc b) where T : Component => b.Joueur.GetComponent<T>();

    /// <summary>Un passager Rocketbox, debout à cet endroit.</summary>
    internal static PassagerVoiture Creer(Vector3 ou, float yaw)
    {
        var o = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Characters/Rocketbox/Male_Adult_01.prefab"), ou, Quaternion.Euler(0f, yaw, 0f));
        o.name = "Passager d'essai";
        o.GetComponentInChildren<Animator>().runtimeAnimatorController = SceneEssai.AnimationsDuPassager();
        return o.AddComponent<PassagerVoiture>();
    }

    private static void Allumer(Habitacle h) { var r = h.GetComponent<EmetteurRadio>(); if (!r.Allumee) r.Basculer(); }

    private static void Ranger(Banc b, Habitacle h, PassagerVoiture p)
    {
        if (p != null) { p.DescendreToutDeSuite(); Object.Destroy(p.gameObject); }
        EssaisVoiture.Ranger(b, h);
    }

    [Essai(G, 190)]
    public static async Awaitable MonterEtDescendre(Banc b)
    {
        await b.Placer(new Vector3(-20f, 0f, 0f));
        var h = await EssaisVoiture.Auto(b);
        var v = h.GetComponent<EnterableVehicle>();
        // Il part de l'autre côté : il doit faire le tour
        var p = Creer(h.transform.TransformPoint(-2.6f, 0f, -1f), 0f);
        await b.Image(3);
        b.Vrai("il accepte de monter", p.Monter(v));
        var porte = Portiere.De(h, 1);
        bool traverse = false, avantMain = false;
        float ouverte = 0f;
        await b.Jusqua(() =>
        {
            Vector3 l = h.transform.InverseTransformPoint(p.transform.position);
            if (p.Etat == PassagerVoiture.Humeur.Marche && Mathf.Abs(l.x) < 0.95f && Mathf.Abs(l.z) < 2.3f) traverse = true;
            if (ouverte < 1f && porte.Angle > 1f) avantMain = !(p.Corps.Mains[1].Posee && Equals(p.Corps.Mains[1].Cible, "poignée"));
            ouverte = Mathf.Max(ouverte, porte.Angle);
            return p.Assis;
        }, 20f);
        b.Vrai("il fait le tour, ouvre la portière droite et s'assoit", p.Assis && ouverte > 35f && !traverse, $"{p.Etat}, portière {ouverte:0}°, traverse la voiture : {traverse}");
        b.Vrai("la portière attend sa main", !avantMain);
        await b.Attendre(0.3f); await b.FinImage();
        b.Vrai("il a refermé, et la voiture n'a pas de conducteur", porte.Fermee && !v.Car.HasDriver, porte.Angle);
        var c = p.Corps;
        b.Note($"siège {c.Siege * 100f:0} cm, dossier {c.Dossier:0}° (de {h.Fiche.reglageDossier.x:0} à {h.Fiche.reglageDossier.y:0}), assise réglable de {h.Fiche.baisseDuSiege * 100f:0} cm, buste {c.BusteGeste:0.0}, bassin {c.Local(c.Corps.Bassin.position):0.000}, assise {h.PointAuRepos(ContactVehicule.AssisePassager):0.000} et {h.PointAuRepos(ContactVehicule.AssiseConducteur):0.000}");
        b.Vrai("à droite, sous le toit, les pieds au plancher", c.Local(c.Corps.Tete.position).x > 0.2f && c.Crane() < 1.31f && c.Pieds[0].Manque < 0.03f && c.Pieds[1].Manque < 0.03f, $"tête {c.Local(c.Corps.Tete.position):0.00}, crâne {c.Crane():0.00}, pieds {c.Pieds[0].Manque * 100f:0.0}/{c.Pieds[1].Manque * 100f:0.0} cm");
        await b.Jusqua(() => p.GetComponent<PoidsConducteur>().Ceinture, 5f);
        b.Vrai("il met sa ceinture", p.GetComponent<PoidsConducteur>().Ceinture && h.GetComponent<Ceintures>().Etat(1) == Ceintures.EtatSangle.Attachee);
        await b.Attendre(0.6f);

        b.Vrai("il redescend", p.Descendre());
        await b.Jusqua(() => p.Etat == PassagerVoiture.Humeur.Dehors, 6f);
        Vector3 ici = h.transform.InverseTransformPoint(p.transform.position);
        b.Vrai("debout à droite de la voiture, animations reprises", p.Etat == PassagerVoiture.Humeur.Dehors && ici.x > 1.0f && !c.Assis && p.GetComponentInChildren<Animator>().enabled, $"{ici:0.0}");
        await b.Attendre(0.8f);
        b.Vrai("il a refermé derrière lui, et rangé sa ceinture", porte.Fermee && h.GetComponent<Ceintures>().Etat(1) != Ceintures.EtatSangle.Attachee, porte.Angle);
        Ranger(b, h, p);
    }

    [Essai(G, 191)]
    public static async Awaitable SuivreLeJoueur(Banc b)
    {
        var (h, corps) = await EssaisVoiture.AuVolant(b);
        var v = h.GetComponent<EnterableVehicle>();
        var p = Creer(h.transform.TransformPoint(3.2f, 0f, 0.5f), 200f);
        PassagerVoiture.Automatique = true;
        await b.Jusqua(() => p.Assis, 12f);
        b.Vrai("le joueur est au volant : il le rejoint", p.Assis && PassagerVoiture.De(h) == p, $"{p.Etat}");
        b.Vrai("une seule place à droite", !Creer(h.transform.TransformPoint(3.2f, 0f, 0.5f), 0f).Monter(v));
        foreach (var q in Object.FindObjectsByType<PassagerVoiture>()) if (q != p) Object.Destroy(q.gameObject);
        await b.Attendre(0.5f);
        await b.Taper(Key.E);
        await b.Jusqua(() => !Le<PlayerVehicleInteraction>(b).IsInVehicle, 6f);
        await b.Jusqua(() => p.Etat == PassagerVoiture.Humeur.Dehors, 8f);
        b.Vrai("le joueur descend : il descend aussi", p.Etat == PassagerVoiture.Humeur.Dehors && !Le<PlayerVehicleInteraction>(b).IsInVehicle, $"{p.Etat}");
        PassagerVoiture.Automatique = false;
        Ranger(b, h, p);
    }

    // La voiture suit une trajectoire donnée, sans dépendre du moteur
    private static async Awaitable Virer(Banc b, Habitacle h, float ms, float acceleration, float secondes)
    {
        float yaw = h.transform.eulerAngles.y;
        for (float t = 0f; t < secondes; t += Time.deltaTime)
        {
            float w = acceleration / ms;
            yaw += w * Mathf.Rad2Deg * Time.deltaTime;
            h.Conduite.Corps.angularVelocity = new Vector3(0f, w, 0f);
            h.Conduite.Corps.linearVelocity = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * ms;
            await b.Image();
        }
    }

    [Essai(G, 192)]
    public static async Awaitable SeTenir(Banc b)
    {
        var (h, corps) = await EssaisVoiture.AuVolant(b, new Vector3(-93.5f, 0.05f, -180f));
        var p = Creer(new Vector3(-60f, 0f, -180f), 0f);
        await b.Image(2);
        b.Vrai("assis", p.AssoirToutDeSuite(h.GetComponent<EnterableVehicle>()));
        p.GetComponent<PoidsConducteur>().Ceinture = true;
        await b.Attendre(1f); await b.FinImage();
        b.Vrai("au repos : les mains sur les cuisses", Equals(p.Corps.Mains[0].Cible, "cuisse") && Equals(p.Corps.Mains[1].Cible, "cuisse"));

        await Virer(b, h, 11f, 3.5f, 1.2f);
        b.Vrai("virage à 3,5 m/s² : il ne se tient pas", !p.TientLaPoignee, $"{h.Conduite.AccelerationLaterale:0.0} m/s²");
        await Virer(b, h, 11f, 6.5f, 1.4f);
        await b.FinImage();
        float penche = p.GetComponent<PoidsConducteur>().Penchement.z, joueur = Le<PoidsConducteur>(b).Penchement.z;
        b.Vrai("virage à 6,5 m/s² : il tient la poignée du toit", p.TientLaPoignee && p.Corps.Mains[1].Manque < 0.03f, $"{h.Conduite.AccelerationLaterale:0.0} m/s², {p.Corps.Mains[1].Manque * 100f:0.0} cm");
        b.Vrai("il penche comme le conducteur", Mathf.Abs(penche - joueur) < 1f && Mathf.Abs(penche) > 4f, $"{penche:0.0}° et {joueur:0.0}°");
        for (int i = 0; i < 150; i++) { h.Conduite.Corps.angularVelocity = Vector3.zero; h.Conduite.Corps.linearVelocity = h.transform.forward * 11f; await b.Image(); }
        b.Vrai("tout droit : il la lâche", !p.TientLaPoignee && Equals(p.Corps.Mains[1].Cible, "cuisse"), $"{p.Corps.Mains[1].Cible}");

        bool tendus = false; float manque = 1f;
        for (float ms = 14f; ms > 0.2f; ms -= 8f * Time.deltaTime)
        {
            h.Conduite.Corps.linearVelocity = h.transform.forward * ms;
            await b.FinImage();
            if (p.TendLesBras && p.Corps.Mains[0].Posee && p.Corps.Mains[1].Posee) { tendus = true; manque = Mathf.Max(p.Corps.Mains[0].Manque, p.Corps.Mains[1].Manque); }
        }
        b.Vrai("freinage à 8 m/s² : les deux bras vers le tableau de bord", tendus && manque < 0.04f, $"{manque * 100f:0.0} cm");
        await b.Attendre(1.2f);
        b.Vrai("puis il se détend", !p.TendLesBras);

        // Il regarde ailleurs que devant lui
        var vus = new HashSet<string>();
        PassagerVoiture.Automatique = false;
        Allumer(h);
        for (int i = 0; i < 60 * 150; i++) { await b.Image(); vus.Add(p.Regarde); if (vus.Count >= 3) break; }
        b.Vrai("il regarde dehors, le conducteur et la radio", vus.Count >= 3, string.Join(", ", vus));
        Ranger(b, h, p);
    }

    [Essai(G, 193)]
    public static async Awaitable LaRadio(Banc b)
    {
        var (h, corps) = await EssaisVoiture.AuVolant(b);
        await b.Attendre(1.5f);
        var radio = h.GetComponent<EmetteurRadio>();
        var gestes = Le<GestesHabitacle>(b);
        Allumer(h);
        var p = Creer(new Vector3(-60f, 0f, -120f), 0f);
        await b.Image(2);
        p.AssoirToutDeSuite(h.GetComponent<EnterableVehicle>());
        await b.Attendre(4.5f); // le temps de mettre la ceinture
        var avant = radio.Station;
        b.Vrai("il tend la main vers la radio", p.ChangerLaStation());
        float pire = 0f; bool tot = false;
        await b.Jusqua(() => { if (radio.Station != avant && p.Changements == 0) tot = true; return p.Changements > 0; }, 3f);
        await b.FinImage();
        pire = p.Corps.Mains[0].Manque;
        b.Vrai("la station change au contact de ses doigts", p.Changements == 1 && !tot && pire < 0.02f, $"{pire * 100f:0.0} cm");
        await b.Attendre(1.8f);
        b.Vrai("puis il repose sa main", p.EnCours(0) == null);

        // Le conducteur n'est pas d'accord
        p.ChangerLaStation();
        await b.Attendre(0.3f);
        gestes.Station(-1);
        bool ecarte = false;
        await b.Jusqua(() => { ecarte |= gestes.EnCours(1) == "écarter la main"; return ecarte && !p.ALaRadio; }, 3f);
        b.Vrai("le conducteur lui écarte la main", ecarte && !p.ALaRadio);
        b.Vrai("le passager regarde le conducteur", p.Regarde == "le conducteur");
        var milieu = radio.Station;
        await b.Jusqua(() => radio.Station != milieu, 3f);
        b.Vrai("puis il règle lui-même", radio.Station != milieu, $"{milieu.name} puis {radio.Station.name}");
        await b.Attendre(1.5f);
        b.Vrai("les mains reviennent au volant", gestes.EnCours(1) == null && Equals(corps.Mains[1].Cible, MainsVolant.Cercle));
        Ranger(b, h, p);
    }

    [Essai("Ambiance", 195)]
    public static async Awaitable Petits(Banc b)
    {
        var (h, corps) = await EssaisVoiture.AuVolant(b, new Vector3(-93.5f, 0.05f, -185f));
        await b.Attendre(2f);
        var a = Le<AmbianceConducteur>(b);
        var gestes = Le<GestesHabitacle>(b);
        foreach (var geste in new[] { AmbianceConducteur.Petit.Tapoter, AmbianceConducteur.Petit.Front, AmbianceConducteur.Petit.Redresser, AmbianceConducteur.Petit.Bailler, AmbianceConducteur.Petit.Eventer,
            AmbianceConducteur.Petit.Retroviseur, AmbianceConducteur.Petit.Souffler, AmbianceConducteur.Petit.LeverLaMain, AmbianceConducteur.Petit.Klaxonner })
        {
            await b.Jusqua(() => a.Tranquille, 30f);
            float miroir = h.Valeur(PieceVehicule.Retroviseur);
            bool ok = a.Faire(geste);
            float t0 = Time.time, pire = 0f, saut = 0f;
            Quaternion avant = Quaternion.identity;
            bool deux = false, klaxon = false;
            while (a.EnCours != AmbianceConducteur.Petit.Aucun && Time.time - t0 < 8f)
            {
                await b.FinImage();
                if (gestes.EnCours(1) != null && corps.Mains[1].Posee && gestes.Touche(1)) pire = Mathf.Max(pire, corps.Mains[1].Manque);
                Quaternion q = Quaternion.Inverse(h.transform.rotation) * corps.Corps.Tete.rotation;
                if (avant != Quaternion.identity) saut = Mathf.Max(saut, Quaternion.Angle(avant, q));
                avant = q;
                klaxon |= h.GetComponent<EquipementVoiture>().Klaxonne;
                deux |= !Equals(corps.Mains[0].Cible, MainsVolant.Cercle) && !Equals(corps.Mains[1].Cible, MainsVolant.Cercle);
            }
            b.Vrai($"{geste} : fait en entier, puis fini", ok && a.EnCours == AmbianceConducteur.Petit.Aucun && Time.time - t0 is > 0.3f and < 6f, $"{Time.time - t0:0.0} s");
            b.Vrai($"{geste} : la main va jusqu'au bout, une main reste au volant, la tête ne saute pas", pire < 0.05f && !deux && saut < 3.5f, $"{pire * 100f:0.0} cm, {saut:0.0}° par image");
            if (geste == AmbianceConducteur.Petit.Retroviseur) b.Vrai("le rétroviseur a bougé avec ses doigts", Mathf.Abs(h.Valeur(PieceVehicule.Retroviseur) - miroir) > 1.5f, $"{miroir:0.0} puis {h.Valeur(PieceVehicule.Retroviseur):0.0}°");
            if (geste == AmbianceConducteur.Petit.Klaxonner) b.Vrai("le klaxon a sonné", klaxon);
            await b.Attendre(0.5f);
        }
        b.Vrai("le pare-soleil descend, puis remonte", await PareSoleil(b, h, true) && await PareSoleil(b, h, false));
        EssaisVoiture.Ranger(b, h);
    }

    private static async Awaitable<bool> PareSoleil(Banc b, Habitacle h, bool baisser)
    {
        await b.Jusqua(() => Le<AmbianceConducteur>(b).Tranquille, 4f);
        if (!Le<GestesHabitacle>(b).PareSoleil(baisser)) return false;
        await b.Attendre(1.6f);
        return baisser ? h.Valeur(PieceVehicule.PareSoleilGauche) > 65f : h.Valeur(PieceVehicule.PareSoleilGauche) < 5f;
    }

    [Essai("Ambiance", 196)]
    public static async Awaitable AuHasard(Banc b)
    {
        // Deux minutes à l'arrêt : un geste toutes les 15 à 40 s, jamais deux à la fois
        var (h, corps) = await EssaisVoiture.AuVolant(b);
        var a = Le<AmbianceConducteur>(b);
        AmbianceConducteur.Active = true;
        var debuts = new List<float>(); var noms = new List<string>();
        var avant = AmbianceConducteur.Petit.Aucun;
        // Le temps passé à battre la mesure de la radio ou à faire un autre geste ne compte pas : il attend d'avoir les mains libres
        float libre = 0f;
        for (float t0 = Time.time; Time.time - t0 < 130f;)
        {
            await b.Image();
            if (a.Tranquille || a.EnCours != AmbianceConducteur.Petit.Aucun) libre += Time.deltaTime;
            if (a.EnCours != avant && a.EnCours != AmbianceConducteur.Petit.Aucun) { debuts.Add(libre); noms.Add(a.EnCours.ToString()); }
            avant = a.EnCours;
        }
        float court = 99f, longue = 0f;
        for (int i = 1; i < debuts.Count; i++) { court = Mathf.Min(court, debuts[i] - debuts[i - 1]); longue = Mathf.Max(longue, debuts[i] - debuts[i - 1]); }
        b.Vrai("à l'arrêt : un geste toutes les 15 à 40 s", debuts.Count is >= 3 and <= 9 && court >= 14.9f && longue < 47f, $"{debuts.Count} gestes ({string.Join(", ", noms)}), de {court:0} à {longue:0} s");

        // Dans un virage, rien : volant tourné, il garde les deux mains dessus
        b.Appuyer(UnityEngine.InputSystem.Key.D);
        await b.Jusqua(() => Mathf.Abs(h.AngleVolant) > 40f, 3f);
        bool tourne = Mathf.Abs(h.AngleVolant) > 40f;
        await b.Attendre(0.3f);
        b.Vrai("volant tourné : aucun geste", tourne && !a.Tranquille && !a.Faire(AmbianceConducteur.Petit.Retroviseur), $"volant à {h.AngleVolant:0}°");
        b.ToutRelacher();
        AmbianceConducteur.Active = false;
        EssaisVoiture.Ranger(b, h);
    }

    [Essai("Ambiance", 197)]
    public static async Awaitable Embouteillage(Banc b)
    {
        HorlogeRadio.SurLeDisque = false; // l'heure de radio du joueur ne doit pas bouger
        var (h, corps) = await EssaisVoiture.AuVolant(b);
        await b.Attendre(1.5f);
        h.name = "Voiture du joueur"; // une seconde voiture d'essai remplacerait la première
        var devant = await EssaisVoiture.Auto(b, h.transform.position + h.transform.forward * 7.5f);
        var a = Le<AmbianceConducteur>(b);
        var rythme = Le<RythmeConducteur>(b);
        // Battre la mesure (jusqu'à 20 s, au hasard) le fait patienter : d'abord sans, puis avec, exprès
        foreach (bool musique in new[] { false, true })
        {
            rythme.enabled = false;
            var radio = h.GetComponent<EmetteurRadio>();
            var suite = new List<string>();
            var avant = AmbianceConducteur.Petit.Aucun;
            bool sonne = false, lance = false, pendant = false; float bat = 0f;
            // La radio peut être en train de parler : on avance jusqu'à un vrai morceau, à son début
            bool Morceau() { var l = radio.EnCours; return l.morceau != null && l.morceau.genre == GenreRadio.Musique && l.morceau.DureeDuTemps > 0f && l.avant == null && l.voix == null && l.temps is > 8.0 and < 40.0; }
            if (musique) radio.Regler(CatalogueRadio.ParDefaut.Stations[0], 6, true); // elle peut être éteinte au départ
            if (musique) for (int k = 0; k < 200 && !Morceau(); k++) { HorlogeRadio.Avancer(15.0); await b.Image(2); }
            AmbianceConducteur.Active = true;
            await b.Jusqua(() =>
            {
                if (a.EnCours != avant && a.EnCours != AmbianceConducteur.Petit.Aucun) { suite.Add(a.EnCours.ToString()); pendant |= rythme.enabled && rythme.Bat; }
                avant = a.EnCours;
                if (musique && !lance && suite.Contains("Souffler") && a.Tranquille) { rythme.enabled = true; lance = rythme.Commencer(false, 18f); if (!lance) rythme.enabled = false; }
                if (rythme.enabled && rythme.Bat) bat += Time.deltaTime; else if (bat > 1f) rythme.enabled = false;
                sonne |= h.GetComponent<EquipementVoiture>().Klaxonne;
                return sonne;
            }, musique ? 75f : 26f);
            string tout = string.Join(", ", suite);
            b.Vrai(musique ? "il bat la mesure 18 s au milieu : il reprend ensuite, jusqu'au klaxon" : "coincé derrière une voiture : il souffle, lève une main, puis klaxonne",
                suite.IndexOf("Souffler") is >= 0 and var i && suite.IndexOf("LeverLaMain") is var j && j > i && suite.LastIndexOf("Klaxonner") > j && sonne && !pendant && (!musique || bat > 10f), $"{tout} ; {bat:0} s à battre la mesure, radio {(radio != null && radio.Marche ? "allumée" : "éteinte")}"); // un petit geste au hasard peut se glisser entre deux
            await b.Jusqua(() => a.EnCours == AmbianceConducteur.Petit.Aucun, 5f);
        }
        rythme.enabled = true;
        AmbianceConducteur.Active = false;
        Object.Destroy(devant.gameObject);
        await b.Image(2);
        EssaisVoiture.Ranger(b, h);
    }

    [Essai("PhotosPassager", 523)]
    public static async Awaitable Photos(Banc b)
    {
        // Monter
        await b.Placer(new Vector3(-20f, 0f, 0f));
        var h0 = await EssaisVoiture.Auto(b);
        var p0 = Creer(h0.transform.TransformPoint(2.2f, 0f, -1.4f), 0f);
        await b.Image(3);
        p0.Monter(h0.GetComponent<EnterableVehicle>());
        await b.Jusqua(() => p0.Etat == PassagerVoiture.Humeur.Monte, 8f);
        b.OuvrirPlanche(330, 250, 6, 4);
        for (int i = 0; i < 12; i++) { await b.FinImage(); b.PhotoMonde(h0.transform.TransformPoint(3.6f, 1.55f, -1.9f), h0.transform.TransformPoint(0.8f, 0.85f, 0f), 42f); await b.Image(12); }
        await b.Jusqua(() => p0.Assis && p0.GetComponent<PoidsConducteur>().Ceinture, 6f);
        await b.Attendre(0.8f);
        p0.Descendre();
        for (int i = 0; i < 12; i++) { await b.FinImage(); b.PhotoMonde(h0.transform.TransformPoint(3.6f, 1.55f, -1.9f), h0.transform.TransformPoint(0.8f, 0.85f, 0f), 42f); await b.Image(13); }
        b.FermerPlanche("passager_monte");
        Ranger(b, h0, p0);

        var (h, corps) = await EssaisVoiture.AuVolant(b, new Vector3(-93.5f, 0.05f, -180f));
        var p = Creer(new Vector3(-60f, 0f, -180f), 0f);
        await b.Image(2);
        p.AssoirToutDeSuite(h.GetComponent<EnterableVehicle>());
        await b.Attendre(4.5f);
        b.OuvrirPlanche(560, 420, 1, 1);
        EssaisPhotosVoiture.Eclairer(h);
        await b.FinImage(); b.PhotoMonde(h.transform.TransformPoint(1.25f, 1.12f, 0.55f), h.transform.TransformPoint(0.3f, 0.75f, -0.15f), 66f);
        b.FermerPlanche("passager_assis");
        b.OuvrirPlanche(560, 420, 3, 2);
        EssaisPhotosVoiture.Eclairer(h);
        void Vue() => b.PhotoMonde(h.transform.TransformPoint(-0.05f, 1.02f, 0.98f), h.transform.TransformPoint(0.05f, 0.80f, -0.2f), 74f);
        await b.FinImage(); Vue();
        Allumer(h);
        p.ChangerLaStation();
        await b.Jusqua(() => p.Changements > 0, 3f); await b.FinImage(); Vue();
        Le<GestesHabitacle>(b).Station(1);
        await b.Jusqua(() => !p.ALaRadio, 3f); await b.Image(5); await b.FinImage(); Vue();
        await b.Attendre(2.5f);
        await Virer(b, h, 11f, 6.5f, 1.4f); await b.FinImage(); Vue();
        await Virer(b, h, 11f, -6.5f, 1.4f); await b.FinImage(); Vue();
        for (float ms = 14f; ms > 9f; ms -= 8f * Time.deltaTime) { h.Conduite.Corps.angularVelocity = Vector3.zero; h.Conduite.Corps.linearVelocity = h.transform.forward * ms; await b.Image(); }
        await b.FinImage(); Vue();
        b.FermerPlanche("passager");
        Ranger(b, h, p);

        var (k, _) = await EssaisVoiture.AuVolant(b, new Vector3(-93.5f, 0.05f, -180f));
        await b.Attendre(2f);
        var a = Le<AmbianceConducteur>(b);
        b.OuvrirPlanche(420, 320, 5, 3);
        EssaisPhotosVoiture.Eclairer(k);
        void Lui() => b.PhotoMonde(k.transform.TransformPoint(0.12f, 1.05f, 0.62f), k.transform.TransformPoint(-0.36f, 0.88f, -0.25f), 62f);
        foreach (var (g, quand) in new[] { (AmbianceConducteur.Petit.Front, 0.65f), (AmbianceConducteur.Petit.Front, 0.95f), (AmbianceConducteur.Petit.Bailler, 1.3f), (AmbianceConducteur.Petit.Eventer, 1.1f), (AmbianceConducteur.Petit.Eventer, 1.25f),
            (AmbianceConducteur.Petit.Redresser, 0.45f), (AmbianceConducteur.Petit.Retroviseur, 0.6f), (AmbianceConducteur.Petit.Souffler, 1.4f), (AmbianceConducteur.Petit.LeverLaMain, 0.8f), (AmbianceConducteur.Petit.Klaxonner, 0.25f), (AmbianceConducteur.Petit.Tapoter, 0.6f) })
        {
            await b.Jusqua(() => a.Tranquille, 5f);
            a.Faire(g);
            await b.Attendre(quand); await b.FinImage(); Lui();
            await b.Jusqua(() => a.EnCours == AmbianceConducteur.Petit.Aucun, 6f);
            await b.Attendre(0.4f);
        }
        Le<GestesHabitacle>(b).PareSoleil(true);
        await b.Attendre(0.75f); await b.FinImage(); Lui();
        await b.Attendre(1.2f); await b.FinImage(); Lui();
        b.FermerPlanche("ambiance");
        EssaisVoiture.Ranger(b, k);
    }
}
