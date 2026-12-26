using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Sauter d'une voiture en marche, sortir d'une voiture retournée (docs/VOITURE.md, étape 10).</summary>
public static class EssaisSortir
{
    private const string G = "Sortir";
    private static T Le<T>(Banc b) where T : Component => b.Joueur.GetComponent<T>();

    // Au volant, lancée à cette vitesse sur la piste, en accélérant vraiment : une vitesse imposée d'un coup bloque les roues
    private static async Awaitable<Habitacle> Rouler(Banc b, float kmh, bool ceinture = false)
    {
        var (h, c) = await EssaisVoiture.AuVolant(b, new Vector3(-93.5f, 0.05f, -185f));
        await b.Attendre(1.2f);
        Le<PoidsConducteur>(b).Ceinture = false;
        b.Appuyer(Key.W);
        await b.Jusqua(() => h.Conduite.VitesseKmh >= kmh, 14f);
        b.Relacher(Key.W);
        await b.Attendre(0.5f); // les roues ont fini de patiner
        await b.Jusqua(() => h.Conduite.VitesseKmh <= kmh + 0.7f, 6f);
        return h;
    }


    [Essai(G, 180)]
    public static async Awaitable Roulade(Banc b)
    {
        var saut = Le<SautEnMarche>(b);
        var roule = Le<SautAgressif>(b);
        foreach (float kmh in new[] { 8f, 20f, 28f })
        {
            var h = await Rouler(b, kmh);
            float vie = b.Sante.PointsDeVie, depart = -1f, vitesse = 0f, touche = Time.time;
            bool roulade = false, ouverte = false, avantMain = false;
            void Dehors(bool r) { depart = Time.time; vitesse = b.Moteur.VitesseSol; }
            saut.Dehors += Dehors;
            await b.Taper(Key.E);
            b.Vrai($"{kmh:0} km/h : E, il se jette dehors", saut.EnCours);
            var porte = Portiere.De(h, -1);
            float maximum = 0f, dansLaPortiere = 0f;
            var c = Le<CorpsConducteur>(b);
            var tole = h.Objet(PieceVehicule.PortiereGauche).GetComponentsInChildren<Collider>().Where(x => !x.isTrigger).ToArray();
            for (float debut = Time.time; depart < 0f && Time.time - debut < 3f;)
            {
                await b.FinImage();
                if (depart < 0f && porte.Angle > 1f && !ouverte) { ouverte = true; avantMain = !Equals(c.Mains[0].Cible, "loquet") && !Equals(c.Mains[0].Cible, "pousse"); }
                // À quel point sa tête entre dans la portière (12 cm = son rayon)
                Vector3 tete = c.Corps.Tete.position + c.Corps.Tete.up * 0.08f;
                if (saut.EnCours && porte.Angle > 20f)
                    foreach (var x in tole) if (x.enabled) dansLaPortiere = Mathf.Max(dansLaPortiere, 0.12f - Vector3.Distance(x is MeshCollider { convex: false } ? x.ClosestPointOnBounds(tete) : x.ClosestPoint(tete), tete));
            }
            b.Vrai($"{kmh:0} km/h : sa tête ne traverse pas la portière", dansLaPortiere < 0.03f, $"{dansLaPortiere * 100f:0.0} cm, {tole.Length} volumes");
            b.Vrai($"{kmh:0} km/h : dehors en moins d'une seconde", depart > 0f && depart - touche < 1f, $"{depart - touche:0.00} s");
            b.Vrai($"{kmh:0} km/h : la portière attend sa main", ouverte && !avantMain);
            float v0 = h.Conduite.VitesseKmh;
            Vector3 p0 = h.transform.position;
            Vector3 pied = b.Pos;
            float apres = 0f;
            await b.Jusqua(() => { roulade |= roule.EnRoulade; maximum = Mathf.Max(maximum, b.Moteur.VitesseSol); if (apres == 0f && Time.time - depart > 0.3f) apres = Vector3.Distance(pied, b.Pos) / (Time.time - depart); return Time.time - depart > 1.1f; }, 2f);
            b.Vrai($"{kmh:0} km/h : il avance vraiment à cette allure", apres > kmh / 3.6f * 0.7f, $"{apres:0.0} m/s sur 0,3 s");
            b.Vrai($"{kmh:0} km/h : il roule au sol, sans dégât", roulade && !Le<PlayerRagdoll>(b).IsDown && b.Sante.PointsDeVie >= vie - 0.01f, $"vie {b.Sante.PointsDeVie:0.0}, roulade {roulade}, à terre {Le<PlayerRagdoll>(b).IsDown}");
            b.Vrai($"{kmh:0} km/h : il garde la vitesse de la voiture", maximum > kmh / 3.6f * 0.8f && maximum < kmh / 3.6f + 3f, $"{maximum:0.0} m/s pour {kmh / 3.6f:0.0}");
            float t = Time.time - depart;
            b.Vrai($"{kmh:0} km/h : la voiture continue sur sa lancée", h.Conduite.VitesseKmh > v0 * 0.55f - 1f && Vector3.Distance(p0, h.transform.position) > v0 / 3.6f * t * 0.6f, $"{v0:0} puis {h.Conduite.VitesseKmh:0} km/h en {t:0.0} s, {Vector3.Distance(p0, h.transform.position):0.0} m");
            await b.Attendre(0.6f);
            b.Vrai($"{kmh:0} km/h : debout, dehors, prêt à repartir", Debout(b, h) == "", Debout(b, h));
            saut.Dehors -= Dehors;
            EssaisVoiture.Ranger(b, h);
        }
    }

    private static string Debout(Banc b, Habitacle h)
    {
        if (!b.Joueur.enabled || !b.Moteur.Corps.enabled) return "commandes ou collisions coupées";
        if (b.Joueur.transform.IsChildOf(h.transform)) return "encore attaché à la voiture";
        if (Le<CorpsConducteur>(b).Assis) return "encore assis";
        if (h.Conduite.Voiture.HasDriver) return "la voiture a encore un conducteur";
        if (Le<EntreeSortie>(b).Occupe) return "geste sans fin";
        if (!b.Moteur.AuSol) return "en l'air";
        return "";
    }

    [Essai(G, 181)]
    public static async Awaitable TropVite(Banc b)
    {
        var saut = Le<SautEnMarche>(b);
        var mou = Le<PlayerRagdoll>(b);
        foreach (var (v, d) in new[] { (30f, 0f), (40f, 15f), (50f, 30f), (70f, 60f) }) b.Egal($"dégâts d'un saut à {v:0} km/h", saut.Degats(v), d, 0.001f);
        var h = await Rouler(b, 51f);
        float vie = b.Sante.PointsDeVie;
        await b.Taper(Key.E);
        await b.Jusqua(() => mou.Effondre, 2f);
        float reelle = saut.DerniereVitesse;
        await b.Image(2);
        Vector3 v0 = mou.Corps.Hips.GetComponent<Rigidbody>() != null ? mou.Corps.Hips.GetComponent<Rigidbody>().linearVelocity : Vector3.zero;
        b.Vrai("à 50 km/h : le corps s'effondre et part à la vitesse de la voiture", mou.Effondre && v0.magnitude > 9f, $"{reelle:0.0} km/h, corps à {v0.magnitude:0.0} m/s");
        await b.Attendre(1.4f);
        b.Egal("à 50 km/h : 30 points de dégâts", vie - b.Sante.PointsDeVie, (reelle - 30f) * 1.5f, 0.6f);
        b.Vrai("environ 30", Mathf.Abs(vie - b.Sante.PointsDeVie - 30f) < 2.5f, vie - b.Sante.PointsDeVie);
        await b.Jusqua(() => !mou.IsDown, 14f);
        await b.Attendre(0.3f);
        b.Vrai("il se relève tout seul, dehors", !mou.IsDown && Debout(b, h) == "", Debout(b, h));
        EssaisVoiture.Ranger(b, h);

        // En freinant, il attend l'arrêt ; un deuxième appui le décide à sauter
        h = await Rouler(b, 40f);
        b.Appuyer(Key.S);
        await b.Attendre(0.15f);
        await b.Taper(Key.E);
        b.Vrai("pied sur le frein : il attend l'arrêt au lieu de sauter", !saut.EnCours && Le<PlayerVehicleInteraction>(b).IsInVehicle);
        b.Relacher(Key.S);
        await b.Jusqua(() => Le<EntreeSortie>(b).EnCours == EntreeSortie.Phase.Sortir, 8f);
        b.Vrai("puis il sort normalement", Le<EntreeSortie>(b).EnCours == EntreeSortie.Phase.Sortir && h.Conduite.VitesseKmh < 3f, h.Conduite.VitesseKmh);
        await b.Attendre(2.5f);
        EssaisVoiture.Ranger(b, h);
    }

    [Essai(G, 182)]
    public static async Awaitable Mur(Banc b)
    {
        // Un mur juste à côté : il ne saute pas dedans
        var h = await Rouler(b, 20f);
        EssaisVoiture.Bloc(h.transform.TransformPoint(new Vector3(-1.75f, 1f, 8f)), new Vector3(0.4f, 2f, 40f), h.transform.rotation);
        Physics.SyncTransforms();
        await b.Taper(Key.E);
        b.Vrai("un mur contre la portière : il ne se jette pas dessus", !Le<SautEnMarche>(b).EnCours && Le<PlayerVehicleInteraction>(b).IsInVehicle);
        EssaisVoiture.Ranger(b, h);
    }

    /// <summary>Pose la voiture sur le toit, conducteur à bord.</summary>
    internal static async Awaitable<Habitacle> Retourner(Banc b, bool ceinture, float cote = 180f)
    {
        var (h, c) = await EssaisVoiture.AuVolant(b, new Vector3(-90f, 0.05f, -120f));
        await b.Attendre(1.2f);
        if (ceinture) { await b.Taper(Key.X); await b.Jusqua(() => Le<PoidsConducteur>(b).Ceinture, 5f); await b.Attendre(0.6f); }
        h.Conduite.Corps.position = new Vector3(-90f, 1.75f, -120f);
        h.Conduite.Corps.rotation = Quaternion.Euler(0f, 0f, cote);
        h.Conduite.Corps.linearVelocity = h.Conduite.Corps.angularVelocity = Vector3.zero;
        h.transform.SetPositionAndRotation(h.Conduite.Corps.position, h.Conduite.Corps.rotation);
        Physics.SyncTransforms();
        await b.Attendre(2.5f);
        return h;
    }

    [Essai(G, 183)]
    public static async Awaitable SurLeToit(Banc b)
    {
        var sortie = Le<SortieRetournee>(b);
        var mou = Le<PlayerRagdoll>(b);
        var c = Le<CorpsConducteur>(b);
        foreach (bool ceinture in new[] { true, false })
        {
            string cas = ceinture ? "attaché" : "sans ceinture";
            var h = await Retourner(b, ceinture);
            b.Vrai($"{cas} : la voiture est bien sur le toit", SortieRetournee.SurLeToit(h), h.transform.up.y);
            b.Vrai($"{cas} : à l'envers, une main au plafond", Le<ReactionChocs>(b).AuPlafond && c.Mains[1].Manque < 0.04f, $"{c.Mains[1].Manque * 100f:0.0} cm");
            await b.Taper(Key.E);
            b.Vrai($"{cas} : E, il commence à sortir", sortie.EnCours);
            float t0 = Time.time, pire = 0f, bras = 0f;
            string ou = "", pireMain = "";
            Vector3 avant = Vector3.zero;
            var etapes = new List<string>();
            while (sortie.EnCours && Time.time - t0 < 6f)
            {
                await b.FinImage();
                if (!sortie.EnCours) break;
                if (sortie.Etape != "" && (etapes.Count == 0 || etapes[etapes.Count - 1] != sortie.Etape)) etapes.Add(sortie.Etape);
                Vector3 p = c.Corps.Bassin.position;
                if (avant != Vector3.zero && (p - avant).magnitude > pire) { pire = (p - avant).magnitude; ou = $"{sortie.Etape} {sortie.Temps:0.00}"; }
                avant = p;
                for (int k = 0; k < 2; k++) if (sortie.Temps > 1.6f && c.Mains[k].Posee && c.Mains[k].Manque > bras) { bras = c.Mains[k].Manque; pireMain = $"{k} à {sortie.Temps:0.00} s, appui {c.Mains[k].Cible}"; }
            }
            float duree = Time.time - t0;
            b.Note($"{cas} : mains au pire {pireMain}");
            b.Vrai($"{cas} : ceinture, chute sur les épaules, retournement, puis il rampe", string.Join(", ", etapes) == "se détache, tombe sur les épaules, se retourne, rampe", string.Join(", ", etapes));
            b.Egal($"{cas} : en 3 s", duree, 3f, 0.35f);
            b.Vrai($"{cas} : aucun saut du corps (cm par image)", pire < 0.11f, $"{pire * 100f:0.0} cm, {ou}");
            b.Vrai($"{cas} : ses mains tirent sur le sol", bras < 0.06f, $"{bras * 100f:0.0} cm");
            await b.Jusqua(() => !mou.IsDown && b.Joueur.enabled, 6f);
            await b.Attendre(0.3f);
            b.Vrai($"{cas} : debout, dehors, sans dégât", Debout(b, h) == "" && b.Sante.PointsDeVie > 99.9f, Debout(b, h) + $" vie {b.Sante.PointsDeVie:0}");
            Vector3 l = h.transform.InverseTransformPoint(b.Pos);
            b.Vrai($"{cas} : à côté de la voiture", Mathf.Abs(l.x) > 1.2f && Mathf.Abs(l.x) < 3.4f, l.x);
            b.Vrai($"{cas} : personne ne peut remonter dans une voiture retournée", !Le<EntreeSortie>(b).APortee(h.GetComponent<EnterableVehicle>(), out _));
            EssaisVoiture.Ranger(b, h);
        }
        // Sur le flanc
        var f = await Retourner(b, false, 90f);
        await b.Taper(Key.E);
        await b.Attendre(0.4f);
        b.Vrai("couchée sur le flanc : il se retrouve dehors, debout", !Le<PlayerVehicleInteraction>(b).IsInVehicle && Debout(b, f) == "", $"haut {f.transform.up.y:0.00} ; {Debout(b, f)}");
        EssaisVoiture.Ranger(b, f);
    }

    [Essai(G, 184)]
    public static async Awaitable PortiereContreLui(Banc b)
    {
        // Une portière se referme sur quelqu'un : elle l'écarte, la voiture ne bouge pas
        foreach (float vitesse in new[] { 60f, 210f })
        {
            await b.Placer(new Vector3(-30f, 0f, 0f));
            var h = await EssaisVoiture.Auto(b);
            await b.Placer(h.transform.TransformPoint(-1.0f, 0f, -0.4f));
            await b.Attendre(0.5f);
            var p = Portiere.De(h, -1);
            Vector3 depart = h.transform.position;
            float v = 0f;
            for (float a = p.Maximum; a > 0f; a -= vitesse * Time.deltaTime) { p.Tenir(a); await b.Image(); v = Mathf.Max(v, h.Conduite.Corps.linearVelocity.magnitude); }
            p.Tenir(0f);
            await b.Attendre(0.6f);
            float bouge = (h.transform.position - depart).magnitude;
            b.Vrai($"portière refermée sur lui à {vitesse:0}°/s : la voiture ne bouge pas", bouge < 0.01f && v < 0.1f && !Portiere.De(h, 1).Tordue, $"{bouge * 100f:0.0} cm, {v:0.00} m/s");
            Vector3 l = h.transform.InverseTransformPoint(b.Pos);
            b.Vrai("il s'est écarté, et la voiture est de nouveau solide pour lui", l.x < -1.05f && !Physics.GetIgnoreCollision(b.Moteur.Corps, h.Objet(PieceVehicule.PortiereGauche).GetComponentInChildren<Collider>()), $"{l.x:0.00} m");
            EssaisVoiture.Ranger(b, h);
        }
    }

    [Essai("PhotosSortir", 522)]
    public static async Awaitable Photos(Banc b)
    {
        foreach (float kmh in new[] { 20f, 50f })
        {
            var h = await Rouler(b, kmh);
            await b.Taper(Key.E);
            b.OuvrirPlanche(420, 330, 5, 3);
            await b.Image(10);
            for (int i = 0; i < 15; i++)
            {
                await b.FinImage();
                Vector3 p = Le<PlayerRagdoll>(b).IsDown ? Le<PlayerRagdoll>(b).BodyPosition : Le<Squelette>(b).Bassin.position;
                // De l'arrière : la portière ouverte le cache de l'avant
                b.PhotoMonde(p + new Vector3(-2.7f, 0.8f, -2.5f), p + Vector3.up * 0.05f, 36f);
                await b.Image(i < 11 ? 3 : 7);
            }
            b.FermerPlanche($"sauter_{kmh:0}");
            await b.Attendre(1f);
            EssaisVoiture.Ranger(b, h);
        }
        var r = await Retourner(b, true);
        b.OuvrirPlanche(330, 250, 6, 4);
        await b.Taper(Key.E);
        for (int i = 0; i < 24; i++)
        {
            await b.FinImage();
            // D'abord par le pare-brise, puis de l'extérieur, du côté où il sort
            Vector3 p = r.transform.TransformPoint(new Vector3(-0.4f, 0.9f, 0f));
            if (i < 9) b.PhotoMonde(p + r.transform.forward * 2.3f + Vector3.up * 0.25f, p, 40f);
            else b.PhotoMonde(p - r.transform.right * 3.6f + r.transform.forward * 1.6f + Vector3.up * 0.9f, p - r.transform.right * 0.8f - Vector3.up * 0.3f, 42f);
            await b.Image(8);
        }
        b.FermerPlanche("retournee");
        EssaisVoiture.Ranger(b, r);
    }
}
