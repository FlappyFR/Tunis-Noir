using System;
using UnityEngine;

/// <summary>Les zones du corps (docs/ZONES_DU_CORPS.md).</summary>
public static class EssaisZones
{
    public const float Glock = 18.49f, PorteeGlock = 48.32f, MP5 = 15.21f;
    private static TableDesZones Table => ReglagesZones.ParDefaut.table;

    private static ResultatImpact Balle(float degats, ZoneDuCorps z, bool surprise = false, int deja = 0, float gilet = 0f, bool casque = false) =>
        CalculImpact.Calculer(new DonneesImpact { degatsImpact = degats, zone = z, surprise = surprise, dejaTouchee = deja, protection = gilet, casqueArrete = casque }, Table);

    [Essai("Zones", 300)]
    public static async Awaitable Calcul(Banc b)
    {
        await b.Image();
        float A(float m) => Glock * ConversionStats.FacteurDistance(m, PorteeGlock);

        // Crâne et cœur
        foreach (var z in new[] { ZoneDuCorps.Crane, ZoneDuCorps.Visage, ZoneDuCorps.Coeur })
        {
            b.Vrai($"Glock à 10 m, {z} : mort en une balle", Balle(A(10f), z).mort);
            var loin = Balle(A(60f), z);
            b.Vrai($"Glock à 60 m, {z} : deux balles", !loin.mort && loin.sonne == 3f && Balle(A(60f), z, deja: 1).mort, loin.degats);
        }
        var mp5 = Balle(MP5, ZoneDuCorps.Crane);
        b.Egal("MP5 au crâne : 38,03 points", mp5.degats, 38.03f, 0.01f);
        b.Vrai("puis il est sonné 3 s, et la deuxième tue", !mp5.mort && mp5.sonne == 3f && Balle(MP5, ZoneDuCorps.Crane, deja: 1).mort);
        b.Vrai("MP5, cible qui n'a rien vu : mort en une balle dans la tête", Balle(MP5, ZoneDuCorps.Crane, surprise: true).mort);
        b.Vrai("mais pas au cœur", !Balle(MP5, ZoneDuCorps.Coeur, surprise: true).mort);
        // Distance jusqu'à laquelle une balle de Glock suffit
        float limite = 0f;
        for (float m = 40f; m < 100f; m += 0.1f) if (Balle(A(m), ZoneDuCorps.Crane).mort) limite = m;
        b.Egal("le Glock tue d'une balle jusqu'à 56 m", limite, 56f, 0.6f);
        b.Vrai("Glock avec silencieux (14,44) : deux balles", !Balle(14.44f, ZoneDuCorps.Coeur).mort);

        // Les autres zones
        foreach (var (z, attendu) in new[] { (ZoneDuCorps.Cou, 36.98f), (ZoneDuCorps.Foie, 23.11f), (ZoneDuCorps.Poumons, 18.49f), (ZoneDuCorps.Ventre, 16.64f), (ZoneDuCorps.Bassin, 16.64f),
                     (ZoneDuCorps.Cuisse, 11.09f), (ZoneDuCorps.Epaule, 11.09f), (ZoneDuCorps.Genou, 9.25f), (ZoneDuCorps.Bras, 7.4f), (ZoneDuCorps.Mollet, 7.4f), (ZoneDuCorps.Main, 4.62f), (ZoneDuCorps.Pied, 4.62f) })
        {
            var r = Balle(A(10f), z);
            b.Egal($"Glock à 10 m, {z}", r.degats, attendu, 0.01f);
            if (r.mort || r.sonne > 0f || r.assomme > 0f || r.ko != (z == ZoneDuCorps.Genou)) b.Vrai($"{z} : ni mort ni sonné", false);
        }

        // Saignement : temps avant 0 après une balle de Glock
        foreach (var (z, temps) in new[] { (ZoneDuCorps.Cou, 12.6f), (ZoneDuCorps.Foie, 38.4f), (ZoneDuCorps.Poumons, 81.5f), (ZoneDuCorps.Ventre, 166.7f) })
        {
            var r = Balle(Glock, z);
            b.Egal($"{z} : 0 point sans soin en (s)", (100f - r.degats) / r.saignement, temps, 0.2f);
        }
        b.Vrai("les membres s'arrêtent seuls en 20 s, la main et le pied ne saignent pas", Balle(Glock, ZoneDuCorps.Cuisse).dureeSaignement == 20f && Balle(Glock, ZoneDuCorps.Main).saignement == 0f && Balle(Glock, ZoneDuCorps.Pied).saignement == 0f);
        b.Egal("dix plaies au ventre et deux au cou : 6 points par seconde au plus", CalculImpact.Saignement(10f * 0.5f + 2f * 5f, Table), 6f, 0.001f);

        // Genou
        b.Vrai("Glock à 20 m au genou : KO", Balle(A(20f), ZoneDuCorps.Genou) is { ko: true, mort: false });
        var plomb = Balle(4f, ZoneDuCorps.Genou);
        b.Vrai("un seul plomb au genou : comme une cuisse, sans KO", !plomb.ko && plomb.zone == ZoneDuCorps.Cuisse && Mathf.Abs(plomb.degats - 2.4f) < 0.001f);

        // Gilet et casque
        b.Egal("gilet léger, Glock au cœur (40 %)", Balle(Glock, ZoneDuCorps.Coeur, gilet: 40f).degats, 27.74f, 0.01f);
        b.Vrai("le gilet empêche la mort immédiate", !Balle(Glock, ZoneDuCorps.Coeur, gilet: 40f, deja: 3).mort);
        var arretee = Balle(Glock, ZoneDuCorps.Crane, casque: true, surprise: true);
        b.Vrai("balle arrêtée par le casque : 5 points et sonné 1,5 s", !arretee.mort && arretee.degats == 5f && arretee.sonne == 1.5f && arretee.arreteeParLeCasque);

        // Lames, chocs, caoutchouc, feu
        ResultatImpact Coup(TypeDeDegats t, ZoneDuCorps z, float d, bool surprise = false, float casque = 0f) =>
            CalculImpact.Calculer(new DonneesImpact { degatsImpact = d, zone = z, type = t, surprise = surprise, diviseurCasque = casque }, Table);
        b.Vrai("lame au cou, cible surprise : mort", Coup(TypeDeDegats.Lame, ZoneDuCorps.Cou, 20f, true).mort);
        b.Vrai("lame au cou, cible prévenue : × 2", Coup(TypeDeDegats.Lame, ZoneDuCorps.Cou, 20f) is { mort: false, degats: 40f });
        b.Vrai("crosse au crâne : × 2, assommé 20 s, jamais mort", Coup(TypeDeDegats.Choc, ZoneDuCorps.Crane, 60f, true) is { mort: false, degats: 120f, assomme: 20f, jamaisMortel: true, saignement: 0f });
        b.Vrai("casque de moto : crosse divisée par 2", Coup(TypeDeDegats.Choc, ZoneDuCorps.Crane, 20f, casque: 2f).degats == 20f);
        b.Vrai("caoutchouc au cœur : assommé 20 s, jamais mort", Coup(TypeDeDegats.BalleCaoutchouc, ZoneDuCorps.Coeur, 30f, true) is { mort: false, assomme: 20f, jamaisMortel: true });
        b.Vrai("explosion : tout le corps", Coup(TypeDeDegats.Explosion, ZoneDuCorps.Crane, 55f) is { mort: false, degats: 55f });
        b.Vrai("valeur invalide : rien", Balle(float.NaN, ZoneDuCorps.Crane) is { mort: false, degats: 0f });

        // Plombs d'un même tir
        var plombs = new (ZoneDuCorps, float)[] { (ZoneDuCorps.Bras, 6f), (ZoneDuCorps.Poumons, 6f), (ZoneDuCorps.Coeur, 6f), (ZoneDuCorps.Poumons, 6f), (ZoneDuCorps.Coeur, 6f), (ZoneDuCorps.Coeur, 6f) };
        var sommes = new (ZoneDuCorps zone, float degats)[8];
        int n = CalculImpact.Additionner(plombs, sommes);
        b.Vrai("trois plombs au cœur : 18 points, donc mort", n == 3 && sommes[0].zone == ZoneDuCorps.Coeur && sommes[0].degats == 18f && Balle(sommes[0].degats, sommes[0].zone).mort, $"{n} zones, {sommes[0].zone} {sommes[0].degats}");
        b.Vrai("deux aux poumons : 12 points", sommes[1].zone == ZoneDuCorps.Poumons && sommes[1].degats == 12f);
    }

    // ------------------------------------------------------------------
    // Les zones sur une vraie personne
    // ------------------------------------------------------------------

    private static LayerMask Partout => ~0;

    [Essai("Zones", 301)]
    public static async Awaitable Corps(Banc b)
    {
        GensDEssai.Vider();
        await b.Placer(GensDEssai.PlaceDuTireur);
        var qui = GensDEssai.Creer(GensDEssai.Place);
        await b.Attendre(1f);
        var bl = qui.GetComponent<Blessures>();
        b.Egal("24 formes, une par partie du corps", bl.Zones.Zones.Count, 24);
        b.Vrai("Il tient debout sur le sol", qui.Debout && qui.Moteur.AuSol && Mathf.Abs(qui.transform.position.y) < 0.05f, qui.transform.position.y);

        // Chaque partie, visée en son milieu, de face puis de son côté libre
        int bons = 0, essais = 0;
        string rates = "";
        foreach (var z in bl.Zones.Zones)
        {
            z.Forme(out Vector3 p, out Vector3 q, out float r);
            Vector3 milieu = (p + q) * 0.5f, dehors = z.cote == 0 ? -qui.transform.right : z.cote == 1 ? qui.transform.right : qui.transform.forward;
            foreach (var d in new[] { -dehors, (-dehors - qui.transform.forward * 0.4f).normalized })
            {
                essais++;
                Vector3 vise = z.zone == ZoneDuCorps.Visage ? q : z.zone == ZoneDuCorps.Cou ? q : milieu; // le menton cache le haut du cou
                bool ok = ArmeAFeu.Tracer(vise - d * 5f, d, 20f, Partout, null, out var impact, out _, out _, out var t) && t.corps == bl.Zones;
                bool juste = ok && (t.peau == z.zone || (z.zone is ZoneDuCorps.Poumons or ZoneDuCorps.Ventre or ZoneDuCorps.Bassin or ZoneDuCorps.Crane && Voisines(t.peau, z.zone)));
                if (juste && z.cote >= 0) juste = t.cote == z.cote;
                if (juste) bons++; else rates += $"{z.name} -> {(ok ? t.peau + " " + t.cote : "rien")} ; ";
            }
        }
        b.Vrai("Chaque partie visée est bien celle qui est touchée", bons == essais, rates.Length > 0 ? rates : $"{bons} / {essais}");

        // La vraie forme compte, pas la capsule du personnage
        Vector3 cote = qui.transform.right, tete = qui.Squelette.Tete.position + Vector3.up * 0.09f;
        bool Touche(Vector3 point) => ArmeAFeu.Tracer(point + Vector3.back * 6f, Vector3.forward, 30f, Partout, null, out _, out _, out _, out var t) && t.corps != null;
        b.Vrai("Une balle à 16 cm de la tête passe à côté", !Touche(tete + cote * 0.16f) && Touche(tete));
        b.Vrai("Une balle entre les jambes passe", !Touche(qui.transform.position + Vector3.up * 0.35f));

        // Un enfant n'est jamais touché
        bl.Zones.Touchable = false;
        bool enfant = ArmeAFeu.Tracer(tete + Vector3.back * 6f, Vector3.forward, 30f, Partout, null, out _, out _, out _, out var te) && te.corps != null;
        b.Vrai("Un enfant : la balle ne le touche pas", !enfant);
        bl.Zones.Touchable = true;

        // Les formes suivent l'animation
        Vector3 depart = qui.transform.position;
        for (float t = 0f; t < 1.5f; t += Time.deltaTime) { qui.Avancer(Vector3.back, 3.5f); await b.Image(); }
        await b.FinImage();
        float ecart = 0f;
        foreach (var z in bl.Zones.Zones)
        {
            z.Forme(out Vector3 p, out Vector3 q, out _);
            if (z.zone is ZoneDuCorps.Mollet) ecart = Mathf.Max(ecart, DistanceSegment((qui.Squelette.Jambes[z.cote].milieu.position + qui.Squelette.Jambes[z.cote].bas.position) * 0.5f, p, q));
            if (z.zone is ZoneDuCorps.AvantBras) ecart = Mathf.Max(ecart, DistanceSegment((qui.Squelette.Bras[z.cote].milieu.position + qui.Squelette.Bras[z.cote].bas.position) * 0.5f, p, q));
        }
        b.Vrai("Il trotte, et les formes suivent ses membres (moins de 1 cm)", ecart < 0.01f && (qui.transform.position - depart).magnitude > 2.5f, $"{ecart * 100f:0.00} cm, {(qui.transform.position - depart).magnitude:0.0} m parcourus");
        GensDEssai.Vider();
    }

    private static bool Voisines(ZoneDuCorps a, ZoneDuCorps z) => z switch
    {
        ZoneDuCorps.Crane => a is ZoneDuCorps.Visage, // de face, le visage est devant le crâne
        _ => false,
    };

    private static float DistanceSegment(Vector3 p, Vector3 a, Vector3 b)
    {
        Vector3 ab = b - a;
        return Vector3.Distance(p, a + ab * Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude)));
    }

    [Essai("Zones", 302)]
    public static async Awaitable VraiTir(Banc b)
    {
        GensDEssai.Vider();
        await b.Armer();
        await b.Placer(GensDEssai.PlaceDuTireur);
        var qui = GensDEssai.Creer(GensDEssai.Place);
        qui.transform.position = b.Arme.transform.position + Vector3.forward * 10f;
        await b.Attendre(0.5f);
        var bl = qui.GetComponent<Blessures>();
        b.Arme.GetComponent<BloomEtRecul>().Gene = 0f; // aucune dispersion : la balle va où il vise
        b.ClicDroit(true);
        await b.Attendre(0.6f);

        async Awaitable Tir(string nom, Func<Vector3> point, ZoneDuCorps zone, float attendu)
        {
            bl.RemettreANeuf();
            await GensDEssai.Viser(b, point);
            int plaies = bl.Plaies.Count;
            bool parti = b.Arme.Tirer();
            await b.Image(2);
            var t = b.Arme.DernierTir;
            b.Vrai($"Tir du joueur, {nom} : {zone}", parti && t.zoneDuCorps == zone && bl.Plaies.Count == plaies + 1, $"{t.zoneDuCorps} ({bl.DernierImpact.touche.peau}), à {t.distance:0.0} m");
            if (attendu > 0f) b.Egal($"Tir du joueur, {nom} : dégâts", 100f - bl.Sante.PointsDeVie, attendu, 0.12f); // il a bougé de quelques centimètres
            await b.Attendre(0.7f);
        }
        Vector3 Zone(ZoneDuCorps z, int c) { foreach (var x in bl.Zones.Zones) if (x.zone == z && (c < 0 || x.cote == c)) { x.Forme(out Vector3 p, out Vector3 q, out _); return (p + q) * 0.5f; } return default; }
        await Tir("cuisse gauche", () => Zone(ZoneDuCorps.Cuisse, 0), ZoneDuCorps.Cuisse, 11.09f);
        await Tir("mollet droit", () => Zone(ZoneDuCorps.Mollet, 1), ZoneDuCorps.Mollet, 7.4f);
        await Tir("épaule droite", () => Zone(ZoneDuCorps.Epaule, 1), ZoneDuCorps.Epaule, 11.09f);
        await Tir("ventre à gauche", () => Zone(ZoneDuCorps.Ventre, -1) - qui.transform.right * 0.08f, ZoneDuCorps.Ventre, 16.64f);
        b.Vrai("La plaie est là où la balle est entrée (moins de 1 cm)", Vector3.Distance(bl.DernierePlaie.Point, bl.DernierImpact.point) < 0.01f);
        // De face, le menton cache le haut du cou : il vise sa base
        await Tir("cou", () => Vector3.Lerp(qui.Squelette.Cou.position, qui.Squelette.Tete.position, 0.15f), ZoneDuCorps.Cou, 36.98f);
        b.ClicDroit(false);
        b.Arme.GetComponent<BloomEtRecul>().Gene = 1f;
        GensDEssai.Vider();
    }

    [Essai("PhotosZones", 303)]
    public static async Awaitable PhotosZones(Banc b)
    {
        GensDEssai.Vider();
        await b.Placer(GensDEssai.PlaceDuTireur);
        var qui = GensDEssai.Creer(GensDEssai.Place);
        await b.Attendre(1f);
        DessinBlessures.Actif = true;
        GensDEssai.Balle(qui, ZoneDuCorps.Cuisse, 0);
        await b.Image(2);
        Vector3 c = GensDEssai.Place + Vector3.up * 0.95f;
        b.OuvrirPlanche(480, 760, 4, 1);
        foreach (float a in new[] { 180f, 235f, 90f, 0f }) b.PhotoMonde(c + Quaternion.Euler(0f, a, 0f) * Vector3.forward * 4f, c, 28f);
        b.FermerPlanche("zones_corps");
        for (float t = 0f; t < 1f; t += Time.deltaTime) { qui.Avancer(Vector3.right, 3.5f); await b.Image(); }
        c = qui.transform.position + Vector3.up * 0.95f;
        b.OuvrirPlanche(480, 760, 4, 1);
        foreach (float a in new[] { 180f, 235f, 90f, 0f }) { b.PhotoMonde(c + Quaternion.Euler(0f, a, 0f) * Vector3.forward * 4f, c, 28f); }
        b.FermerPlanche("zones_trot");
        GensDEssai.Vider();
    }

    // ------------------------------------------------------------------
    // Les organes
    // ------------------------------------------------------------------

    [Essai("Zones", 304)]
    public static async Awaitable LesOrganes(Banc b)
    {
        GensDEssai.Vider();
        await b.Placer(GensDEssai.PlaceDuTireur);
        var qui = GensDEssai.Creer(GensDEssai.Place);
        await b.Attendre(0.8f);
        await b.FinImage();
        var bl = qui.GetComponent<Blessures>();
        var organes = qui.GetComponent<Organes>();
        Transform t = qui.transform;
        (Vector3 coeur, float rayon) = organes.Coeur();
        Vector3 foie = organes.Foie().centre;
        b.Egal("Le cœur fait 5 cm de rayon", rayon, 0.05f, 0.001f);
        float gauche = -Vector3.Dot(coeur - qui.Squelette.Bassin.position, t.right), droite = Vector3.Dot(foie - qui.Squelette.Bassin.position, t.right);
        b.Vrai("Cœur un peu à gauche, foie à droite et plus bas", gauche > 0.005f && gauche < 0.06f && droite > 0.03f && foie.y < coeur.y - 0.05f, $"cœur {gauche * 100f:0.0} cm à gauche, foie {droite * 100f:0.0} cm à droite, {(coeur.y - foie.y) * 100f:0} cm plus bas");

        ZoneDuCorps De(Vector3 point, Vector3 direction) => bl.Zones.Analyser(point - direction.normalized * 4f, direction.normalized, 20f, out var x) ? x.zone : ZoneDuCorps.Aucune;
        Vector3 face = -t.forward, dos = t.forward, biais = (-t.forward + t.right * 0.7f).normalized;
        b.Egal("De face, aligné avec le cœur", De(coeur, face), ZoneDuCorps.Coeur);
        b.Egal("De dos, aligné avec le cœur", De(coeur, dos), ZoneDuCorps.Coeur);
        b.Egal("De biais, aligné avec le cœur", De(coeur, biais), ZoneDuCorps.Coeur);
        Vector3 derriere = Vector3.Cross(Vector3.up, biais).normalized;
        if (Vector3.Dot(derriere, t.forward) > 0f) derriere = -derriere;
        b.Egal("De biais, une balle qui passe 7 cm derrière lui", De(coeur + derriere * 0.07f, biais), ZoneDuCorps.Poumons);
        b.Egal("De face, à 6 cm du cœur", De(coeur - t.right * 0.045f + Vector3.up * 0.045f, face), ZoneDuCorps.Poumons);
        b.Egal("De face, aligné avec le foie", De(foie, face), ZoneDuCorps.Foie);
        b.Egal("De dos, aligné avec le foie", De(foie, dos), ZoneDuCorps.Foie);
        ZoneDuCorps oppose = De(foie - t.right * 0.14f, face);
        b.Vrai("De face, du côté gauche : pas de foie", oppose is ZoneDuCorps.Ventre or ZoneDuCorps.Poumons, oppose.ToString());

        // Les chances du document : une balle au hasard dans le cône, Glock en visée
        float Part(Vector3 vise, float metres, float largeur, Func<ZoneDuCorps, bool> bon)
        {
            int n = 0;
            for (int i = 0; i < 1500; i++)
            {
                float r = largeur * 0.5f * Mathf.Sqrt(UnityEngine.Random.value), a = UnityEngine.Random.value * Mathf.PI * 2f;
                Vector3 depart = vise - face * metres, point = vise + t.right * (Mathf.Cos(a) * r) + Vector3.up * (Mathf.Sin(a) * r);
                if (bl.Zones.Analyser(depart, (point - depart).normalized, 60f, out var x) && bon(x.zone)) n++;
            }
            return n / 15f;
        }
        foreach (var (m, l, c, h) in new[] { (5f, 0.11f, 82f, 100f), (10f, 0.22f, 21f, 82f), (20f, 0.44f, 5f, 21f) })
        {
            b.Egal($"À {m:0} m, chance de toucher le cœur visé (%)", Part(coeur, m, l, z => z == ZoneDuCorps.Coeur), c, 5f);
            b.Egal($"À {m:0} m, chance de toucher la tête visée (%)", Part(qui.Squelette.Tete.position + Vector3.up * 0.1f, m, l, CalculImpact.EstLaTete), h, 10f);
        }

        // Un avant-bras devant le cœur prend la balle à sa place
        var bras = qui.Squelette.Bras[1];
        Vector3 devant = coeur + t.forward * 0.27f;
        Squelette.DeuxOs(bras, devant - t.right * 0.1f, -t.right + Vector3.down);
        Vector3 cible = (bras.milieu.position + bras.bas.position) * 0.5f, ecart = coeur - cible;
        bool vu = bl.Zones.Analyser(cible - ecart.normalized * 4f, ecart.normalized, 20f, out var bouclier);
        b.Vrai("Un avant-bras devant le cœur prend la balle", vu && bouclier.zone == ZoneDuCorps.AvantBras && bouclier.derriere == ZoneDuCorps.Coeur, $"{bouclier.zone}, derrière : {bouclier.derriere}");
        ResultatImpact Recevoir(float degats) => bl.Recevoir(new ImpactBalle { degatsImpact = degats, distance = 10f, point = bouclier.point, direction = ecart.normalized, touche = bouclier });
        b.Egal("Une balle de Glock s'y arrête", Recevoir(18.49f).zone, ZoneDuCorps.AvantBras);
        b.Vrai("et il est vivant", !bl.Sante.EstHorsDeCombat && bl.EstTouche(ZoneDuCorps.AvantBras, 1));
        b.Egal("À 40 points, elle traverse", Recevoir(40f).zone, ZoneDuCorps.Coeur);
        b.Egal("divisée par deux, elle tue encore", bl.Sante.Issue, Issue.Mort);
        GensDEssai.Vider();
    }
}
