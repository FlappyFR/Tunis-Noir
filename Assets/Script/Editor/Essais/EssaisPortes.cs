using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Portes, murs effleurés, rampe, ruelle étroite, arme contre un mur (docs/DEPLACEMENT.md, partie 10).</summary>
public static class EssaisPortes
{
    private const string G = "Portes", M = "Mains";
    public static readonly Vector3 Rangee = new Vector3(40f, 0f, 70f);
    private static T Le<T>(Banc b) where T : Component => b.Joueur.GetComponent<T>();
    public static Porte Trouver(string nom) { foreach (var p in Porte.Toutes) if (p.name == nom) return p; return null; }

    /// <summary>Va vers la porte numéro i à cette allure, du côté où on pousse (ou on tire), jusqu'à 1,2 m de l'autre côté.</summary>
    public static async Awaitable<(bool passe, float duree, float vitesseMin, float sousLeCorps)> Passer(Banc b, int i, Allure allure, bool pousse, float elan = -1f, float maximum = 6f)
    {
        float s = pousse ? -1f : 1f, recul = elan > 0f ? elan : allure == Allure.Sprint ? 9f : allure == Allure.Trot ? 4f : 2f;
        await b.Placer(Rangee + new Vector3(i * 8f, 0f, s * recul), pousse ? 0f : 180f);
        if (allure == Allure.Accroupi) { await b.Taper(Key.C); await b.Image(20); }
        if (allure == Allure.Marche) await EssaisGrimper.Marcher(b); else b.Appuyer(Key.W);
        if (allure == Allure.Sprint) b.Appuyer(Key.LeftShift);
        float vMin = 99f, dedans = 0f;
        var pp = Le<PasserPorte>(b);
        await b.Jusqua(() =>
        {
            if (pp.EnCours) { vMin = Mathf.Min(vMin, b.Moteur.VitesseSol); dedans = Mathf.Max(dedans, Penetration(b, pp.Porte)); }
            return -s * (b.Pos.z - Rangee.z) > 1.2f;
        }, maximum);
        b.ToutRelacher();
        return (-s * (b.Pos.z - Rangee.z) > 1.1f, pp.DerniereDuree, vMin, dedans);
    }

    /// <summary>De combien le battant entre dans le corps (rayon réel du torse, 18 cm), en mètres.</summary>
    public static float Penetration(Banc b, Porte p)
    {
        if (p == null) return 0f;
        Vector2 ici = p.Local(b.Pos), dir = new Vector2(Mathf.Cos(p.Angle * Mathf.Deg2Rad), Mathf.Sin(p.Angle * Mathf.Deg2Rad));
        float le = Mathf.Clamp(Vector2.Dot(ici, dir), 0f, p.largeur);
        return Mathf.Max(0f, 0.18f + p.epaisseur * 0.5f - (ici - dir * le).magnitude);
    }

    [Essai(G, 330)]
    public static async Awaitable Pousser(Banc b)
    {
        var p = Trouver("Porte simple");
        Bruit bruit = Bruit.Normal;
        int annonces = 0;
        System.Action<Porte, Bruit, GameObject> noter = (_, x, _) => { bruit = x; annonces++; };
        Porte.PorteOuverte += noter;
        (Allure a, float duree, Bruit bruit, float vMin)[] liste = { (Allure.Accroupi, 1.2f, Bruit.Silencieux, 0.3f), (Allure.Marche, 0.6f, Bruit.Normal, 0.9f), (Allure.Trot, 0.35f, Bruit.Normal, 2f), (Allure.Sprint, 0.2f, Bruit.Fort, 3.5f) };
        foreach (var l in liste)
        {
            p.Remettre();
            annonces = 0;
            var r = await Passer(b, 0, l.a, true);
            b.Vrai($"pousser, {l.a} : il passe sans s'arrêter", r.passe && r.vitesseMin > l.vMin, $"vitesse minimum {r.vitesseMin:0.0} m/s");
            b.Egal($"pousser, {l.a} : durée", r.duree, l.duree, l.a == Allure.Accroupi ? 0.35f : 0.17f);
            b.Vrai($"pousser, {l.a} : le battant ne traverse pas le corps", r.sousLeCorps < 0.02f, $"{r.sousLeCorps * 100f:0.0} cm");
            b.Vrai($"pousser, {l.a} : bruit {l.bruit}", annonces == 1 && bruit == l.bruit, $"{bruit}, {annonces} fois");
            if (l.a == Allure.Marche) { await b.Attendre(2.6f); b.Vrai("en marchant : elle se referme derrière lui", p.Angle < 1f, p.Angle); }
            if (l.a == Allure.Sprint)
            {
                await b.Attendre(1.5f);
                b.Vrai("en sprint : elle reste ouverte", p.Angle > 50f, p.Angle);
                b.Vrai("elle a tapé le mur et est revenue de 10 à 20 degrés", p.DernierRebond >= 9f && p.DernierRebond <= 21f, p.DernierRebond);
                await b.Placer(Rangee + new Vector3(0f, 0f, 1.6f), 180f);
                await b.Taper(Key.E);
                await b.Attendre(2.5f);
                b.Vrai("la touche E la ferme", p.Angle < 1f, p.Angle);
            }
        }
        Porte.PorteOuverte -= noter;
    }

    [Essai(G, 331)]
    public static async Awaitable Tirer(Banc b)
    {
        var p = Trouver("Porte simple");
        (Allure a, float duree)[] liste = { (Allure.Accroupi, 1.2f), (Allure.Marche, 0.9f), (Allure.Trot, 0.6f), (Allure.Sprint, 0.6f) };
        foreach (var l in liste)
        {
            p.Remettre();
            var r = await Passer(b, 0, l.a, false);
            b.Vrai($"tirer, {l.a} : il passe", r.passe, $"{b.Pos.x - Rangee.x:0.00} ; {b.Pos.z - Rangee.z:0.00}, porte à {p.Angle:0}°");
            b.Egal($"tirer, {l.a} : durée", r.duree, l.duree * 0.75f, l.duree * 0.45f);
            b.Vrai($"tirer, {l.a} : le battant ne traverse pas le corps", r.sousLeCorps < 0.03f, $"{r.sousLeCorps * 100f:0.0} cm");
        }
        p.Remettre();
        var m = Trouver("Porte, gonds à droite");
        m.Remettre();
        foreach (bool pousse in new[] { true, false })
        {
            m.Remettre();
            var r = await Passer(b, 5, Allure.Marche, pousse);
            b.Vrai($"gonds à droite, {(pousse ? "pousser" : "tirer")} : il passe", r.passe && r.sousLeCorps < 0.03f, $"{r.sousLeCorps * 100f:0.0} cm");
        }
    }

    [Essai(G, 332)]
    public static async Awaitable CasDesPortes(Banc b)
    {
        await MainsVides(b);
        // Longer une porte ne l'ouvre pas
        var p = Trouver("Porte simple");
        p.Remettre();
        await b.Placer(Rangee + new Vector3(-2.4f, 0f, -0.5f), 90f);
        await EssaisGrimper.Marcher(b);
        float pire = 0f;
        await b.Jusqua(() => { pire = Mathf.Max(pire, p.Angle); return b.Pos.x > Rangee.x + 2.4f; }, 8f);
        b.ToutRelacher();
        b.Vrai("longer une porte sur 5 m : elle reste fermée", pire < 0.5f && b.Pos.x > Rangee.x + 2.3f, pire);
        // Verrouillée
        var v = Trouver("Porte verrouillée");
        v.Remettre(Porte.Verrou.Ferme);
        bool main = false;
        await b.Placer(Rangee + new Vector3(8f, 0f, -2f));
        await EssaisGrimper.Marcher(b);
        await b.Jusqua(() => { main |= Le<PasserPorte>(b).MainPosee >= 0; return false; }, 3f);
        b.ToutRelacher();
        b.Vrai("verrouillée, en marchant : la main sur la poignée, elle résiste", main && v.Angle < 0.5f && b.Pos.z < Rangee.z);
        float vie = b.Sante.PointsDeVie;
        await b.Placer(Rangee + new Vector3(8f, 0f, -9f));
        b.Appuyer(Key.W, Key.LeftShift);
        bool trebuche = false;
        await b.Jusqua(() => { trebuche |= b.Etats.Corps != null; return trebuche; }, 4f);
        b.ToutRelacher();
        await b.Attendre(1.2f);
        b.Vrai("verrouillée, en sprint : il la heurte et trébuche, sans dégât", trebuche && v.Angle < 0.5f && b.Pos.z < Rangee.z && b.Sante.PointsDeVie >= vie);
        // Fragile : au troisième coup
        var f = Trouver("Porte au verrou fragile");
        f.Remettre(Porte.Verrou.Fragile);
        for (int i = 1; i <= 3; i++)
        {
            await b.Placer(Rangee + new Vector3(16f, 0f, -9f));
            b.Appuyer(Key.W, Key.LeftShift);
            await b.Jusqua(() => b.Etats.Corps != null || b.Pos.z > Rangee.z + 1f, 4f);
            b.ToutRelacher();
            await b.Attendre(0.8f);
            b.Vrai($"verrou fragile, coup {i} : {(i < 3 ? "il tient" : "il cède")}", i < 3 ? f.Angle < 1f && f.Verrouillee : f.Angle > 45f && b.Pos.z > Rangee.z, $"{f.Angle:0}°, {f.Coups} coups");
        }
        // Objet derrière
        var o = Trouver("Porte bloquée derrière");
        o.Remettre();
        var r = await Passer(b, 3, Allure.Marche, true, 2f, 4f);
        b.Vrai("caisse derrière : la porte s'arrête au contact, il renonce", !r.passe && o.Angle < 40f && r.sousLeCorps < 0.02f, $"{o.Angle:0}°");
        var q = Trouver("Porte bloquée à moitié");
        q.Remettre();
        r = await Passer(b, 6, Allure.Marche, true, 2f, 6f);
        b.Vrai("caisse un peu plus loin : il passe de profil", r.passe && q.Angle < 60f, $"passé {r.passe}, {q.Angle:0}°, {r.sousLeCorps * 100f:0.0} cm");
        // Double porte
        foreach (var a in new[] { Allure.Marche, Allure.Sprint })
        {
            var g = Trouver("Battant gauche");
            var d = Trouver("Battant droit");
            g.Remettre(); d.Remettre();
            float mg = 0f, md = 0f;
            bool deux = false;
            await b.Placer(Rangee + new Vector3(32f, 0f, a == Allure.Sprint ? -9f : -2f));
            if (a == Allure.Marche) await EssaisGrimper.Marcher(b); else b.Appuyer(Key.W, Key.LeftShift);
            await b.Jusqua(() => { mg = Mathf.Max(mg, g.Angle); md = Mathf.Max(md, d.Angle); deux |= Le<MainsIK>(b).Mains[0].Poids > 0.8f && Le<MainsIK>(b).Mains[1].Poids > 0.8f; return b.Pos.z > Rangee.z + 1.2f; }, 5f);
            b.ToutRelacher();
            b.Vrai($"double porte, {a} : les deux battants s'ouvrent", mg > 50f && md > 50f && b.Pos.z > Rangee.z + 1f, $"{mg:0}° et {md:0}°");
            if (a == Allure.Marche) b.Vrai("double porte en marchant : un bras de chaque côté", deux);
        }
        // Avec une arme : la main gauche, et l'arme reste dans la droite
        await b.Armer();
        p.Remettre();
        await b.Placer(Rangee + new Vector3(0f, 0f, -2f));
        await EssaisGrimper.Marcher(b);
        int quelle = -1;
        await b.Jusqua(() => { if (Le<PasserPorte>(b).MainPosee >= 0) quelle = Le<PasserPorte>(b).MainPosee; return b.Pos.z > Rangee.z + 1.2f; }, 5f);
        b.ToutRelacher();
        b.Vrai("arme en main : il pousse de la main gauche", quelle == 0 && b.Inventaire.CaseEnMain == 1, quelle);
        // Pendant une recharge
        p.Remettre();
        await b.Placer(Rangee + new Vector3(0f, 0f, -2f));
        b.Arme.Etat.balles = 0;
        await b.Taper(Key.R);
        await b.Image(3);
        await EssaisGrimper.Marcher(b);
        bool recharge = b.Arme.Occupee, coupee = false;
        await b.Jusqua(() => { coupee |= !b.Arme.Occupee && b.Arme.Etat.balles == 0; return b.Pos.z > Rangee.z + 1.2f; }, 5f);
        b.ToutRelacher();
        b.Vrai("pousser une porte pendant une recharge : la recharge continue", recharge && !coupee && b.Pos.z > Rangee.z + 1f);
        await b.Attendre(2.5f);
        // Viser en passant
        p.Remettre();
        await b.Placer(Rangee + new Vector3(0f, 0f, -2f));
        await EssaisGrimper.Marcher(b);
        await b.Jusqua(() => Le<PasserPorte>(b).MainPosee >= 0, 4f);
        b.ClicDroit(true);
        await b.Image(8);
        b.Vrai("viser en passant une porte : la main lâche, l'arme se lève", Le<PasserPorte>(b).MainPosee < 0 && b.Posture.Actuelle != Posture.AuRepos);
        await b.Jusqua(() => b.Pos.z > Rangee.z + 1.2f, 6f);
        b.Vrai("et il passe quand même", b.Pos.z > Rangee.z + 1f);
        b.ToutRelacher();
        b.Inventaire.Choisir(0);
        await b.Attendre(1f);
        p.Remettre();
    }

    [Essai(M, 335)]
    public static async Awaitable MursEtRampe(Banc b)
    {
        await MainsVides(b);
        var c = Le<ContactsMains>(b);
        // Mur seul : il va de z = 60 à 70, sa face est en x = 0,5
        await b.Placer(new Vector3(0f, 0f, 60.5f));
        await EssaisGrimper.Marcher(b);
        bool droite = false, gauche = false;
        float pire = 0f, dernier = -99f, ecart = 99f;
        int contacts = 0;
        bool avant = false;
        await b.Jusqua(() =>
        {
            bool la = c.Mains[1] == ContactsMains.Contact.Mur;
            if (la && !avant) { contacts++; if (dernier > 0f) ecart = Mathf.Min(ecart, Time.time - dernier); }
            if (!la && avant) dernier = Time.time;
            avant = la;
            droite |= la; gauche |= c.Mains[0] == ContactsMains.Contact.Mur;
            if (la && Le<MainsIK>(b).Mains[1].Poids > 0.98f) pire = Mathf.Max(pire, Mathf.Abs(Le<MainsIK>(b).Mains[1].Point.x - 0.5f) + Le<MainsIK>(b).Mains[1].Manque);
            return b.Pos.z > 69.5f;
        }, 10f);
        b.ToutRelacher();
        b.Vrai("mur à droite, à moins de 40 cm : la main droite l'effleure", droite && !gauche, contacts);
        b.Vrai("la paume est sur le vrai mur", pire < 0.03f, $"{pire * 100f:0.0} cm");
        b.Vrai("jamais deux contacts en moins de 3 s", ecart >= 2.95f, ecart);
        await b.Placer(new Vector3(0f, 0f, 60.5f));
        b.Appuyer(Key.W);
        droite = false;
        await b.Jusqua(() => { droite |= c.Mains[1] != ContactsMains.Contact.Rien; return b.Pos.z > 69f; }, 6f);
        b.ToutRelacher();
        b.Vrai("au trot : il ne touche pas le mur", !droite);
        // Rampe d'escalier, à gauche en montant
        await b.Placer(new Vector3(55.05f, 0f, -0.8f));
        await EssaisGrimper.Marcher(b);
        int tenue = 0, images = 0;
        pire = 0f;
        await b.Jusqua(() =>
        {
            if (b.Pos.z > 0.6f && b.Pos.z < 4f) { images++; if (c.Mains[0] == ContactsMains.Contact.Rampe) { tenue++; if (Le<MainsIK>(b).Mains[0].Poids > 0.98f) pire = Mathf.Max(pire, Le<MainsIK>(b).Mains[0].Manque); } }
            return b.Pos.z > 5.6f;
        }, 9f);
        b.ToutRelacher();
        b.Vrai("rampe : la main la suit pendant toute la montée", tenue > images * 0.95f && images > 20, $"{tenue} images sur {images}");
        b.Vrai("rampe : la main est dessus", pire < 0.03f, $"{pire * 100f:0.0} cm");
        b.Vrai("rampe : il la lâche au bout", c.Mains[0] != ContactsMains.Contact.Rampe);
    }

    [Essai(M, 336)]
    public static async Awaitable ArmeContreUnMur(Banc b)
    {
        await b.Armer();
        var t = Le<TenueArme>(b);
        await b.Placer(EssaisGrimper.Mur(6, 0.45f));
        b.ClicDroit(true);
        await b.Attendre(0.8f);

        b.Vrai("mur à moins de 60 cm : l'arme se redresse contre le corps", t.Repli > 0.9f, $"{t.Repli:0.00}, z {EssaisGrimper.Murs.z - b.Pos.z:0.00}, posture {b.Posture.Actuelle}, sans repli {t.SansRepli}");
        b.Vrai("le canon ne traverse pas le mur", b.Arme.Bouche.z < EssaisGrimper.Murs.z - 0.005f, $"{(EssaisGrimper.Murs.z - b.Arme.Bouche.z) * 100f:0.0} cm devant le mur");
        int balles = b.Arme.Etat.balles;
        b.ClicGauche(true); await b.Image(3); b.ClicGauche(false); await b.Image(3);
        b.Vrai("arme repliée : elle ne tire pas", b.Arme.Etat.balles == balles, b.Arme.Etat.balles - balles);
        b.Appuyer(Key.S);
        await b.Attendre(1.2f);
        b.ToutRelacher();
        b.ClicDroit(true);
        await b.Attendre(0.5f);
        b.Vrai("en reculant, elle se remet en joue", t.Repli < 0.05f, t.Repli);
        b.ToutRelacher();
        b.Inventaire.Choisir(0);
        await b.Attendre(1f);
    }

    // ------------------------------------------------------------------
    // Photos
    // ------------------------------------------------------------------

    [Essai("PhotosPortes", 995)]
    public static async Awaitable Photos(Banc b)
    {
        (int i, string porte, Allure a, bool pousse, string nom, float recul, float pas)[] liste =
        {
            (0, "Porte simple", Allure.Marche, true, "porte_marche", 1.3f, 0.09f), (0, "Porte simple", Allure.Trot, true, "porte_trot", 2.6f, 0.05f),
            (0, "Porte simple", Allure.Sprint, true, "porte_epaule", 3.2f, 0.035f), (0, "Porte simple", Allure.Marche, false, "porte_tirer", 1.4f, 0.1f),
            (4, "Battant gauche", Allure.Marche, true, "porte_double", 1.3f, 0.09f), (1, "Porte verrouillée", Allure.Marche, true, "porte_fermee", 1.2f, 0.09f),
        };
        foreach (var l in liste)
        {
            var p = Trouver(l.porte);
            p.Remettre(p.verrou);
            if (p.jumelle != null) p.jumelle.Remettre();
            float s = l.pousse ? -1f : 1f, elan = l.a == Allure.Sprint ? 9f : l.a == Allure.Trot ? 4.5f : 2f;
            await b.Placer(Rangee + new Vector3(l.i * 8f, 0f, s * elan), l.pousse ? 0f : 180f);
            if (l.a == Allure.Marche) await EssaisGrimper.Marcher(b); else b.Appuyer(Key.W);
            if (l.a == Allure.Sprint) b.Appuyer(Key.LeftShift);
            await b.Jusqua(() => Mathf.Abs(b.Pos.z - Rangee.z) < l.recul, 5f);
            await b.Film(l.nom, 16, l.pas, l.pousse ? 200f : 150f, 3.2f);
            b.ToutRelacher();
        }
    }

    [Essai("PhotosPortes", 996)]
    public static async Awaitable PhotosMains(Banc b)
    {
        await b.Placer(new Vector3(0f, 0f, 60.5f));
        await b.Attendre(3.2f); // jamais deux contacts en moins de 3 s
        await EssaisGrimper.Marcher(b);
        await b.Attendre(0.6f);
        await b.Film("main_mur", 8, 0.2f, 330f, 2.8f);
        b.ToutRelacher();
        await b.Placer(new Vector3(55.05f, 0f, -0.8f));
        await EssaisGrimper.Marcher(b);
        await b.Attendre(1.5f);
        await b.Film("main_rampe", 8, 0.2f, 60f, 3.4f);
        b.ToutRelacher();
        await b.Armer();
        await b.Placer(EssaisGrimper.Mur(6, 0.45f));
        b.ClicDroit(true);
        await b.Attendre(0.8f);
        await b.Film("arme_mur", 2, 0.1f, 90f, 2.6f);
        b.ToutRelacher();
        b.Inventaire.Choisir(0);
        await b.Attendre(1f);
    }

    // Une arme laissée en main par l'essai d'avant changerait ce que font ses mains
    private static async Awaitable MainsVides(Banc b)
    {
        b.ToutRelacher();
        if (b.Inventaire.CaseVoulue != 0) { b.Note($"une arme était encore en main (case {b.Inventaire.CaseVoulue})"); b.Inventaire.Choisir(0); }
        await b.Jusqua(() => b.Inventaire.CaseEnMain == 0, 2f);
        Le<MainsOccupees>(b).Liberer(); // après une longue attente, il les met de lui-même dans ses poches
        b.Sante.RemettreANeuf();
    }
}
