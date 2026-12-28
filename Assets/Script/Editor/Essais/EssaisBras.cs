using System;
using UnityEditor;
using UnityEngine;

/// <summary>Balles dans les bras et réactions d'un combattant désarmé (docs/ZONES_DU_CORPS.md, étape 5).</summary>
public static class EssaisBras
{
    private static Vector3 P => GensDEssai.Place;

    /// <summary>Un combattant avec un Glock, face au joueur.</summary>
    public static CombattantPNJ Combattant(Vector3 place, float yaw = 180f, float courage = 0.55f, float temperament = 0.3f, FicheArme arme = null, FicheArme deuxieme = null, bool tire = false, string nom = "Combattant")
    {
        var corps = GensDEssai.Creer(place, yaw, nom);
        FichePNJ.De(corps.gameObject).Definir(courage, temperament, 0.5f, 75f, 1234);
        var a = corps.gameObject.AddComponent<ArmePNJ>();
        EtatBlesse.Equiper(corps.gameObject);
        var c = corps.gameObject.AddComponent<CombattantPNJ>();
        a.Donner(arme != null ? arme : GensDEssai.Glock);
        if (deuxieme != null) a.DonnerLaDeuxieme(deuxieme);
        GensDEssai.Suivre(a);
        c.Tire = tire;
        return c;
    }

    private static async Awaitable<bool> EnJoue(Banc b, CombattantPNJ c)
    {
        var a = c.GetComponent<ArmePNJ>();
        c.Attaquer(b.Arme.transform);
        await b.Jusqua(() => a.EstSortie && a.Posture.EstLevee, 4f);
        await b.Attendre(0.4f);
        return a.EstSortie && a.Posture.EstLevee;
    }

    [Essai("Blesses", 320)]
    public static async Awaitable LArmeTombe(Banc b)
    {
        GensDEssai.Vider();
        await b.Placer(GensDEssai.PlaceDuTireur);
        foreach (var (zone, cote, degats, tombe, nom) in new[]
        {
            (ZoneDuCorps.Main, 1, 18.49f, true, "main armée"), (ZoneDuCorps.Main, 1, 3f, true, "main armée, balle très faible"), (ZoneDuCorps.AvantBras, 1, 6f, true, "avant-bras armé"),
            (ZoneDuCorps.Bras, 1, 18.49f, true, "bras armé, Glock"), (ZoneDuCorps.Bras, 1, 12f, false, "bras armé, balle faible"), (ZoneDuCorps.Epaule, 1, 18.49f, true, "épaule armée, Glock"),
            (ZoneDuCorps.Main, 0, 18.49f, false, "l'autre main"), (ZoneDuCorps.Bras, 0, 40f, false, "l'autre bras"),
        })
        {
            GensDEssai.Vider();

            var c = Combattant(P);
            var a = c.GetComponent<ArmePNJ>();
            var e = c.GetComponent<EtatBlesse>();
            c.enabled = true;
            bool prete = await EnJoue(b, c);
            c.enabled = false; // on regarde l'arme, pas ce qu'il décide ensuite
            a.EnMain.Etat.balles = 9;
            int coups = 0;
            a.Tir.Tir += _ => coups++;
            Vector3 main = a.EnMain.Modele.transform.position;
            GensDEssai.Balle(e.Corps, zone, cote, degats);
            await b.Image(2);
            b.Vrai($"Balle dans {nom} : l'arme {(tombe ? "tombe" : "reste en main")}", prete && a.EnMain == null == tombe, a.EstSortie ? "en main" : "au sol");
            if (!tombe)
            {
                bool baissee = a.EstBaissee;
                if (zone == ZoneDuCorps.Bras && cote == 1)
                {
                    b.Vrai("elle se baisse", baissee && !a.Tirer());
                    float t = Time.time;
                    await b.Jusqua(() => !a.EstBaissee, 3f);
                    b.Egal("pendant 1,5 s", Time.time - t, 1.45f, 0.12f);
                }
                else b.Vrai("elle reste levée", !baissee);
                continue;
            }
            var perdue = a.Perdue;
            b.Vrai("elle garde ses 9 balles et peut être ramassée", perdue != null && perdue.Etat.balles == 9 && System.Linq.Enumerable.Contains(ModeleArme.AuSol, perdue));
            await b.Attendre(1.6f);
            Vector3 ou = perdue.transform.position;
            float loin = new Vector2(ou.x - main.x, ou.z - main.z).magnitude;
            b.Vrai("elle est au sol, entre 0,5 et 2 m plus loin", loin > 0.45f && loin < 2.1f && ou.y < 0.2f, $"{loin:0.00} m, hauteur {ou.y:0.00}");
            b.Vrai("aucun coup n'est parti", coups == 0);
        }

        // L'arme elle-même
        GensDEssai.Vider();
        var q = Combattant(P);
        var arme = q.GetComponent<ArmePNJ>();
        await EnJoue(b, q);
        q.enabled = false;
        await b.Image(2);
        var modele = arme.EnMain.Modele;
        Vector3 milieu = Vector3.Lerp(modele.Bouche.position, modele.Poignee.position, 0.45f), de = milieu + Vector3.back * 3f + Vector3.up * 0.4f;
        bool vue = ArmeAFeu.Tracer(de, (milieu - de).normalized, 10f, ~0, b.Arme.transform, out _, out _, out _, out var touche);
        b.Vrai("Une vraie trajectoire trouve l'arme tenue", vue && touche.arme, touche.zone.ToString());
        float vie = q.GetComponent<Sante>().PointsDeVie;
        q.GetComponent<Blessures>().Recevoir(new ImpactBalle { degatsImpact = 18.49f, point = touche.point, direction = Vector3.forward, poussee = 6f, touche = touche });
        await b.Image(2);
        b.Vrai("Balle dans l'arme : elle saute des mains, lui n'a rien", arme.EnMain == null && q.GetComponent<Sante>().PointsDeVie == vie && q.GetComponent<Blessures>().Plaies.Count == 0);
        b.Egal("et elle perd 20 points de fiabilité", arme.Perdue != null ? arme.Perdue.Etat.usure : 0f, 20f, 0.01f);
        GensDEssai.Vider();
    }

    [Essai("Blesses", 321)]
    public static async Awaitable GeneDesBras(Banc b)
    {
        GensDEssai.Vider();
        await b.Placer(GensDEssai.PlaceDuTireur);
        const float Douleur = 1.4f; // blessé, il tire moins bien tant qu'il a mal (REACTIONS_AUX_BALLES.md)
        // Une arme à deux mains, l'autre bras touché
        var longue = UnityEngine.Object.Instantiate(GensDEssai.Glock);
        var so = new SerializedObject(longue);
        so.FindProperty("deuxMains").boolValue = true;
        so.ApplyModifiedPropertiesWithoutUndo();
        var c = Combattant(P, arme: longue, courage: 0.6f);
        var a = c.GetComponent<ArmePNJ>();
        await EnJoue(b, c);
        c.enabled = false;
        b.Vrai("Aucune gêne au départ", a.Bloom.Gene == 1f && a.Tir.LenteurRecharge == 1f);
        GensDEssai.Balle(c.GetComponent<CorpsPNJ>(), ZoneDuCorps.Bras, 0);
        await b.Image(2);
        b.Vrai("Arme à deux mains, l'autre bras touché : bloom × 1,5 et recharge × 1,5", a.EstSortie && Mathf.Abs(a.Bloom.Gene - 1.5f * Douleur) < 0.01f && a.Tir.LenteurRecharge == 1.5f, $"{a.Bloom.Gene} {a.Tir.LenteurRecharge}");
        GensDEssai.Balle(c.GetComponent<CorpsPNJ>(), ZoneDuCorps.Bras, 1);
        await b.Image(2);
        b.Vrai("Les deux bras : plus d'arme possible", a.PlusDeBras && a.EnMain == null);
        GensDEssai.Vider();

        // Un pistolet repris de la mauvaise main
        c = Combattant(P);
        a = c.GetComponent<ArmePNJ>();
        await EnJoue(b, c);
        c.enabled = false;
        GensDEssai.Balle(c.GetComponent<CorpsPNJ>(), ZoneDuCorps.Main, 1);
        await b.Attendre(0.3f);
        b.Vrai("Il reprend son arme", a.Reprendre(a.Perdue));
        b.Vrai("de la main gauche : bloom × 1,6 et recharge × 1,8", a.MainGauche && Mathf.Abs(a.Bloom.Gene - 1.6f * Douleur) < 0.01f && a.Tir.LenteurRecharge == 1.8f, $"{a.Bloom.Gene} {a.Tir.LenteurRecharge}");
        a.Viser(b.Arme.transform.position + Vector3.up * 1.2f);
        await b.Attendre(1.2f);
        float g = Vector3.Distance(a.EnMain.Modele.Poignee.position, c.GetComponent<Squelette>().Bras[0].bas.position);
        b.Vrai("l'arme est bien dans la main gauche", g < 0.16f, g);
        GensDEssai.Vider();
    }

    [Essai("Blesses", 322)]
    public static async Awaitable Desarmes(Banc b)
    {
        Vector3 joueur = GensDEssai.PlaceDuTireur;
        async Awaitable<CombattantPNJ> Desarmer(float courage, float temperament, FicheArme deuxieme = null, float loin = 8f)
        {
            GensDEssai.Vider();
            await b.Placer(joueur);
            b.Arme.GetComponent<Sante>().RemettreANeuf();
            var q = Combattant(joueur + Vector3.forward * loin, courage: courage, temperament: temperament, deuxieme: deuxieme);
            await EnJoue(b, q);
            GensDEssai.Balle(q.GetComponent<CorpsPNJ>(), ZoneDuCorps.Main, 1);
            await b.Jusqua(() => q.Choix != Decision.Combat, 2f);
            return q;
        }

        var c = await Desarmer(0.2f, 0.2f);
        b.Vrai("Courage 0,2, calme : il se rend", c.Choix == Decision.SeRend, c.Choix.ToString());
        await b.Attendre(1f);
        var s = c.GetComponent<Squelette>();
        b.Vrai("ses mains sont levées", s.Bras[0].bas.position.y > s.Cou.position.y && s.Bras[1].bas.position.y > s.Cou.position.y - 0.4f, $"{s.Bras[0].bas.position.y - s.Cou.position.y:0.00} {s.Bras[1].bas.position.y - s.Cou.position.y:0.00}");

        c = await Desarmer(0.2f, 0.8f);
        b.Vrai("Courage 0,2, nerveux : il s'enfuit", c.Choix == Decision.Fuit, c.Choix.ToString());
        float d0 = Vector3.Distance(c.transform.position, joueur);
        await b.Attendre(2.5f);
        b.Vrai("il s'éloigne en courant", Vector3.Distance(c.transform.position, joueur) > d0 + 6f, Vector3.Distance(c.transform.position, joueur) - d0);

        c = await Desarmer(0.55f, 0.3f);
        var a = c.GetComponent<ArmePNJ>();
        b.Vrai("Courage 0,55 : il va chercher son arme", c.Choix == Decision.VersSonArme, c.Choix.ToString());
        float t = await b.Jusqua(() => a.EstSortie, 6f);
        b.Vrai("il la reprend, de la main gauche", a.EstSortie && a.MainGauche, t);
        await b.Attendre(1.2f);
        c.Tire = true;
        await b.Jusqua(() => c.Tirs > 0, 5f);
        b.Vrai("et il tire de nouveau", c.Tirs > 0 && c.Choix == Decision.Combat, c.Tirs);

        c = await Desarmer(0.55f, 0.3f, GensDEssai.SecondGlock);
        a = c.GetComponent<ArmePNJ>();
        b.Vrai("Avec une deuxième arme : il la sort", c.Choix is Decision.DeuxiemeArme or Decision.Combat, c.Choix.ToString());
        await b.Jusqua(() => a.EstSortie, 3f);
        b.Vrai("de l'autre main", a.EstSortie && a.MainGauche && a.EnMain.Fiche == GensDEssai.SecondGlock);

        c = await Desarmer(0.9f, 0.3f, loin: 6f);
        b.Vrai("Courage 0,9 : il attaque à mains nues", c.Choix == Decision.MainsNues, c.Choix.ToString());
        float vie = b.Arme.GetComponent<Sante>().PointsDeVie;
        await b.Jusqua(() => c.Coups > 0, 7f);
        b.Vrai("son poing touche", c.Coups > 0 && b.Arme.GetComponent<Sante>().PointsDeVie < vie, $"{c.Coups} coups, {vie - b.Arme.GetComponent<Sante>().PointsDeVie:0} points, à {Vector3.Distance(c.transform.position, b.Arme.transform.position):0.00} m, {c.GetComponent<GestionnaireEtats>().Nom}, angle {Vector3.Angle(c.transform.forward, b.Arme.transform.position - c.transform.position):0}");
        c.Calmer();
        b.Arme.GetComponent<Sante>().RemettreANeuf();
        GensDEssai.Vider();
    }

    [Essai("Blesses", 323)]
    public static async Awaitable FusilAPompe(Banc b)
    {
        GensDEssai.Vider();
        await b.Armer();
        await b.Placer(GensDEssai.PlaceDuTireur);
        var qui = GensDEssai.Blessable(P);
        qui.enabled = false; // il encaisse sans bouger : on compte
        qui.transform.position = b.Arme.transform.position + Vector3.forward * 5f;
        await b.Attendre(0.5f);
        var pompe = UnityEngine.Object.Instantiate(b.Arme.Fiche);
        var so = new SerializedObject(pompe);
        so.FindProperty("plombs").intValue = 8;
        so.ApplyModifiedPropertiesWithoutUndo();
        int impacts = 0, zones = 0;
        var vues = new System.Collections.Generic.HashSet<(ZoneDuCorps, int)>();
        float somme = 0f;
        qui.Blessures.Touche += (i, r) => { impacts++; somme += i.degatsImpact; vues.Add((i.touche.zone, i.touche.cote)); };
        var (fiche, etat, modele) = (b.Arme.Fiche, b.Arme.Etat, b.Arme.Modele);
        b.Arme.Equiper(pompe, etat, modele);
        b.Arme.GetComponent<BloomEtRecul>().Gene = 0.6f;
        b.ClicDroit(true);
        await b.Attendre(0.8f);
        for (int k = 0; k < 4; k++)
        {
            qui.Blessures.RemettreANeuf();
            (impacts, somme) = (0, 0f);
            vues.Clear();
            await GensDEssai.Viser(b, () => qui.Corps.Squelette.Colonne[1].position, 12);
            b.Arme.Tirer();
            await b.Image(2);
            zones = vues.Count;
            b.Vrai($"Fusil à pompe, tir {k + 1} : un seul calcul par zone touchée", impacts > 0 && impacts == zones, $"{impacts} calculs, {zones} zones, {somme:0.0} points");
            b.Vrai("les plombs s'additionnent (jamais plus que la balle entière)", somme <= ConversionStats.DegatsParBalle(pompe.Degats) + 0.1f && somme > ConversionStats.DegatsParBalle(pompe.Degats) * 0.3f, somme);
            await b.Attendre(0.8f);
        }
        b.ClicDroit(false);
        b.Arme.Equiper(fiche, etat, modele);
        b.Arme.GetComponent<BloomEtRecul>().Gene = 1f;
        GensDEssai.Vider();
    }

    [Essai("PhotosBlesses", 329)]
    public static async Awaitable PhotosBras(Banc b)
    {
        Vector3 joueur = GensDEssai.PlaceDuTireur;
        b.OuvrirPlanche(420, 520, 5, 3);
        void Photo(CombattantPNJ q, Vector3 cote, float haut = 1.05f, float champ = 34f) => b.PhotoMonde(q.transform.position + Vector3.up * (haut + 0.35f) + q.transform.rotation * cote, q.transform.position + Vector3.up * haut, champ);
        Vector3 biais = new Vector3(1.9f, 0f, 2.4f), face = new Vector3(-0.5f, 0f, 3f), droite = new Vector3(3f, 0f, 0.3f);
        async Awaitable<CombattantPNJ> Nouveau(float courage, float temperament, float loin = 7f)
        {
            GensDEssai.Vider();
            await b.Placer(joueur);
            var q = Combattant(joueur + Vector3.forward * loin, courage: courage, temperament: temperament);
            await EnJoue(b, q);
            return q;
        }
        // En joue à deux mains, puis une main sur la plaie
        var c = await Nouveau(0.55f, 0.3f);
        Photo(c, biais); Photo(c, face); 
        GensDEssai.Balle(c.GetComponent<CorpsPNJ>(), ZoneDuCorps.Ventre);
        await b.Attendre(1.3f);
        Photo(c, biais); Photo(c, face);
        // La main touchée : l'arme part
        GensDEssai.Balle(c.GetComponent<CorpsPNJ>(), ZoneDuCorps.Main, 1);
        await b.Attendre(0.25f);
        Photo(c, biais, 0.9f, 44f);
        // Il va la chercher
        await b.Jusqua(() => c.GetComponent<GestionnaireEtats>().Corps?.Nom == "Ramasser", 5f);
        await b.Attendre(0.45f);
        Photo(c, biais, 0.6f, 40f); Photo(c, droite, 0.6f, 40f);
        await b.Jusqua(() => c.Choix == Decision.Combat && c.GetComponent<PostureTir>().EstLevee, 4f);
        await b.Attendre(0.6f);
        Photo(c, biais); Photo(c, face);
        // Il se rend
        c = await Nouveau(0.2f, 0.2f);
        GensDEssai.Balle(c.GetComponent<CorpsPNJ>(), ZoneDuCorps.AvantBras, 1);
        await b.Attendre(2f);
        Photo(c, biais); 
        c = await Nouveau(0.2f, 0.2f);
        c.SeRendre();
        c.GetComponent<LacherArme>().Lacher(c.transform.forward, 0.6f);
        await b.Attendre(1.3f);
        Photo(c, biais); Photo(c, face);
        // À mains nues
        c = await Nouveau(0.9f, 0.3f, 4f);
        GensDEssai.Balle(c.GetComponent<CorpsPNJ>(), ZoneDuCorps.Main, 1);
        await b.Jusqua(() => c.GetComponent<GestionnaireEtats>().Corps?.Nom == "Coup de poing", 6f);
        foreach (float t in new[] { 0.2f, 0.26f, 0.2f })
        {
            await b.Attendre(t);
            Photo(c, droite * 1.1f);
        }
        b.FermerPlanche("blesses_bras");
        c.Calmer();
        b.Arme.GetComponent<Sante>().RemettreANeuf();
        GensDEssai.Vider();
    }
}
