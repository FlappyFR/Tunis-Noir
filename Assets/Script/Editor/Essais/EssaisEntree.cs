using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Entrer dans la voiture et en sortir : docs/VOITURE.md, étape 5.</summary>
public static class EssaisEntree
{
    internal static async Awaitable<(Habitacle h, EntreeSortie g, CorpsConducteur c, PlayerVehicleInteraction lien)> Installer(Banc b, Vector3 pieds, float regard)
    {
        await b.Placer(pieds, regard);
        var h = await EssaisVoiture.Auto(b);
        var j = b.Joueur;
        return (h, j.GetComponent<EntreeSortie>(), j.GetComponent<CorpsConducteur>(), j.GetComponent<PlayerVehicleInteraction>());
    }

    // Le plus grand écart entre une main posée et sa prise, et quand
    private static void Pire(CorpsConducteur c, int main, EntreeSortie g, ref float pire, ref string ou)
    {
        var m = c.Mains[main];
        if (!m.Posee || m.Manque <= pire) return;
        pire = m.Manque;
        ou = $"{pire * 100f:0.0} cm, {(main == 0 ? "gauche" : "droite")} sur {m.Cible}, {g.EnCours} {g.Temps:0.00}, portiere {g.Porte.Angle:0}";
    }

    // Debout, dehors, sur le sol, toutes les collisions revenues
    private static string Defaut(Banc b, Habitacle h)
    {
        var j = b.Joueur;
        var cc = j.GetComponent<CharacterController>();
        if (!j.enabled) return "commandes coupées";
        if (!cc.enabled) return "collisions coupées";
        if (j.transform.parent != null && j.transform.IsChildOf(h.transform)) return "encore attaché à la voiture";
        if (!j.GetComponentInChildren<Animator>().enabled) return "animations coupées";
        if (j.GetComponent<CorpsConducteur>().Assis) return "encore assis";
        if (h.Conduite.Voiture.HasDriver) return "la voiture a encore un conducteur";
        if (!Physics.Raycast(j.transform.position + Vector3.up * 0.5f, Vector3.down, out var sol, 2f, ~0, QueryTriggerInteraction.Ignore)) return "pas de sol";
        if (Mathf.Abs(sol.point.y - j.transform.position.y) > 0.12f) return $"à {(j.transform.position.y - sol.point.y) * 100f:0} cm du sol ({sol.collider.name}, y {j.transform.position.y:0.00}, voiture y {h.transform.position.y:0.00}, etat {j.Etats.Nom}, place {h.transform.InverseTransformPoint(j.transform.position):0.0})";
        Vector3 haut = j.transform.position + Vector3.up * 1.5f, bas = j.transform.position + Vector3.up * 0.4f;
        foreach (var c in Physics.OverlapCapsule(bas, haut, 0.14f, ~0, QueryTriggerInteraction.Ignore))
            if (!c.transform.IsChildOf(j.transform) && c.gameObject != sol.collider.gameObject) return "dans " + c.name;
        return null;
    }

    [Essai("Entrer", 140)]
    public static async Awaitable Entrer(Banc b)
    {
        var (h, g, c, lien) = await Installer(b, new Vector3(-93.2f, 0f, -122.5f), 20f);
        float poignee = -1f, ouverte = -1f, assis = -1f, fermee = -1f, ouvertAvantMain = 0f, pireMain = 0f, pirePied = 0f, plusHaut = -9f;
        float debut = 0f;
        string ou = "";
        Action<string> r = n => { float t = Time.time - debut; if (n == "MainPoignee") poignee = t; else if (n == "PorteOuverte") ouverte = t; else if (n == "Assis") assis = t; else if (n == "PorteFermee") fermee = t; };
        g.Repere += r;
        await b.Taper(Key.E);
        b.Vrai("il marche tout seul vers la portiere", g.EnCours == EntreeSortie.Phase.Approche);
        await b.Jusqua(() => g.EnCours == EntreeSortie.Phase.Entrer, 5f);
        debut = Time.time;
        float volant = -1f, saut = 0f;
        Vector3 tete = Vector3.zero, elan = Vector3.zero;
        for (int i = 0; i < 240; i++)
        {
            await b.FinImage();
            var p = Portiere.De(h, -1);
            if (poignee < 0f) ouvertAvantMain = Mathf.Max(ouvertAvantMain, p.Angle);
            if (g.EnCours == EntreeSortie.Phase.Entrer && g.Temps > 0.2f)
            {
                for (int k = 0; k < 2; k++) { Pire(c, k, g, ref pireMain, ref ou); pirePied = Mathf.Max(pirePied, c.Pieds[k].Manque); }
                Vector3 l = h.transform.InverseTransformPoint(c.Corps.Tete.position);
                if (l.x > -0.62f) plusHaut = Mathf.Max(plusHaut, l.y);
            }
            Vector3 t2 = c.Corps.Tete.position, v = (t2 - tete) / Time.deltaTime;
            if (i > 1) saut = Mathf.Max(saut, (v - elan).magnitude * Time.deltaTime);
            (tete, elan) = (t2, v);
            if (volant < 0f && !g.Occupe && c.Mains[0].Posee && Equals(c.Mains[0].Cible, MainsVolant.Cercle)) { volant = Time.time - debut; break; }
        }
        g.Repere -= r;
        if (fermee < 0f) b.Note($"phase {g.EnCours}, temps {g.Temps:0.00}, échelle {Time.timeScale}, pas {Time.deltaTime:0.000}, {Time.time - debut:0.00} s, portière {Portiere.De(h, -1).Angle:0}, vitesse {h.Conduite.Vitesse:0.0}");
        b.Vrai("la portiere ne bouge pas avant la main", ouvertAvantMain < 0.01f && poignee > 0f, ouvertAvantMain);
        b.Vrai("main sur la poignee a 0,2 s", poignee > 0.12f && poignee < 0.32f, poignee);
        b.Vrai("portiere ouverte a 0,9 s", ouverte > 0.8f && ouverte < 1.05f, ouverte);
        b.Vrai("assis a 1,3 s", assis > 1.2f && assis < 1.5f, assis);
        b.Vrai("portiere claquee vers 2,3 s", fermee > 1.9f && fermee < 2.5f, fermee);
        b.Vrai("mains sur le volant vers 2,6 s", volant > 2.2f && volant < 2.8f, volant);
        b.Vrai("mains posees sur leurs prises (cm)", pireMain < 0.06f, ou);
        b.Vrai("pieds poses sur leurs appuis (cm)", pirePied < 0.03f, pirePied * 100f);
        b.Vrai("tete sous le toit une fois dedans", plusHaut < 1.20f, plusHaut);
        b.Vrai("aucun saut du corps d'une image a l'autre (cm)", saut < 0.05f, saut * 100f);
        b.Vrai("la voiture lui obeit", h.Conduite.Voiture.HasDriver && lien.IsInVehicle);
        b.Vrai("portiere fermee", Portiere.De(h, -1).Fermee);
        EssaisVoiture.Ranger(b, h);
    }

    [Essai("Entrer", 141)]
    public static async Awaitable Sortir(Banc b)
    {
        await b.Placer(new Vector3(-92.2f, 0f, -124f), 0f);
        var (h, c) = await EssaisVoiture.AuVolant(b, new Vector3(-90f, 0.05f, -120f));
        var g = b.Joueur.GetComponent<EntreeSortie>();
        await b.Attendre(0.3f);
        await b.Taper(Key.E);
        float debut = Time.time, pireMain = 0f, pirePied = 0f, max = 0f, saut = 0f, debout = -1f;
        string ou = "";
        Vector3 tete = Vector3.zero, elan = Vector3.zero;
        for (int i = 0; i < 300; i++)
        {
            await b.FinImage();
            if (g.EnCours == EntreeSortie.Phase.Sortir)
                for (int k = 0; k < 2; k++) { Pire(c, k, g, ref pireMain, ref ou); pirePied = Mathf.Max(pirePied, c.Pieds[k].Manque); }
            max = Mathf.Max(max, Portiere.De(h, -1).Angle);
            Vector3 t2 = c.Corps.Tete.position, v = (t2 - tete) / Time.deltaTime;
            if (i > 1) saut = Mathf.Max(saut, (v - elan).magnitude * Time.deltaTime);
            (tete, elan) = (t2, v);
            if (!g.Occupe && i > 10) { if (debout < 0f) debout = Time.time - debut; if (Time.time - debut > debout + 0.5f) break; }
        }
        b.Vrai("debout en 2,2 s", debout > 2f && debout < 2.6f, debout);
        b.Egal("dehors, debout, collisions revenues", Defaut(b, h), null);
        b.Vrai("la portiere s'est ouverte en grand", max > 50f, max);
        b.Vrai("il l'a refermee derriere lui", Portiere.De(h, -1).Fermee, Portiere.De(h, -1).Angle);
        b.Vrai("mains posees sur leurs prises (cm)", pireMain < 0.06f, ou);
        b.Vrai("pieds poses sur leurs appuis (cm)", pirePied < 0.03f, pirePied * 100f);
        b.Vrai("aucun saut du corps d'une image a l'autre (cm)", saut < 0.05f, saut * 100f);
        b.Appuyer(Key.W);
        await b.Attendre(0.6f);
        b.Vrai("il marche tout de suite", b.Joueur.GetComponent<MoteurDeplacement>().VitesseSol > 1f, b.Joueur.GetComponent<MoteurDeplacement>().VitesseSol);
        b.ToutRelacher();
        EssaisVoiture.Ranger(b, h);
    }

    [Essai("Entrer", 142)]
    public static async Awaitable Presse(Banc b)
    {
        var (h, g, c, lien) = await Installer(b, new Vector3(-91.6f, 0f, -120.7f), 40f);
        b.Appuyer(Key.LeftShift);
        await b.Taper(Key.E);
        b.Relacher(Key.LeftShift);
        await b.Jusqua(() => g.EnCours == EntreeSortie.Phase.Entrer, 5f);
        float debut = Time.time;
        b.Appuyer(Key.W);
        await b.Jusqua(() => h.Conduite.Voiture.HasDriver, 3f);
        float auVolant = Time.time - debut;
        b.Vrai("rapide : il demarre avant d'etre bien assis", auVolant < 1.2f, auVolant);
        await b.Jusqua(() => !g.Occupe, 3f);
        b.Vrai("entree rapide en 1,4 s au plus", Time.time - debut < 1.45f, Time.time - debut);
        b.Vrai("portiere encore ouverte", !Portiere.De(h, -1).Fermee, Portiere.De(h, -1).Angle);
        await b.Jusqua(() => Portiere.De(h, -1).Fermee, 6f);
        b.Vrai("l'acceleration la referme", Portiere.De(h, -1).Fermee, h.Conduite.VitesseKmh);
        b.ToutRelacher();
        b.Appuyer(Key.Space);
        await b.Jusqua(() => h.Conduite.VitesseKmh < 1f, 8f);
        b.Relacher(Key.Space);
        await b.Attendre(0.3f);
        await b.Taper(Key.E);
        debut = Time.time;
        await b.Attendre(0.08f);
        await b.Taper(Key.E);
        await b.Jusqua(() => g.Occupe, 1f);
        await b.Jusqua(() => !g.Occupe, 4f);
        b.Vrai("deux appuis : sorti en 1,1 s", Time.time - debut < 1.45f, Time.time - debut);
        b.Egal("dehors, debout, collisions revenues", Defaut(b, h), null);
        b.Vrai("portiere laissee ouverte", !Portiere.De(h, -1).Fermee);
        b.Vrai("moteur allume", h.Conduite.MoteurAllume);
        EssaisVoiture.Ranger(b, h);
    }

    // Des points du pare-brise tous les 4 cm environ, dans le repère de la voiture
    private static List<Vector3> PointsDuPareBrise(Habitacle h)
    {
        var liste = new List<Vector3>();
        var f = h.transform.Find("Glass_Windshield/Glass_Windshield_LOD0").GetComponent<MeshFilter>();
        var v = f.sharedMesh.vertices; var t = f.sharedMesh.triangles;
        for (int i = 0; i < t.Length; i += 3)
        {
            Vector3 a = L(v[t[i]]), b = L(v[t[i + 1]]), c = L(v[t[i + 2]]);
            int n = Mathf.CeilToInt(Mathf.Max((a - b).magnitude, Mathf.Max((b - c).magnitude, (c - a).magnitude)) / 0.04f);
            for (int x = 0; x <= n; x++) for (int y = 0; y <= n - x; y++) liste.Add(a + (b - a) * (x / (float)n) + (c - a) * (y / (float)n));
        }
        return liste;
        Vector3 L(Vector3 p) => h.transform.InverseTransformPoint(f.transform.TransformPoint(p));
    }

    [Essai("Entrer", 143)]
    public static async Awaitable CotePassager(Banc b)
    {
        var (h, g, c, lien) = await Installer(b, new Vector3(-88.2f, 0f, -121.5f), -40f);
        EssaisVoiture.Bloc(new Vector3(-91.35f, 1f, -120f), new Vector3(0.3f, 2f, 5f), Quaternion.identity);
        await b.Taper(Key.E);
        await b.Jusqua(() => g.EnCours == EntreeSortie.Phase.Entrer, 5f);
        b.Egal("mur a gauche : il prend la portiere droite", g.Cote, 1);
        await b.Jusqua(() => g.EnCours == EntreeSortie.Phase.Glisser, 4f);
        float debut = Time.time, haut = 0f, avant = -9f, loin = 9f;
        var vitre = PointsDuPareBrise(h);
        b.Vrai("portiere droite refermee avant de glisser", Portiere.De(h, 1).Fermee);
        while (g.EnCours == EntreeSortie.Phase.Glisser && Time.time - debut < 3f)
        {
            await b.FinImage();
            Vector3 l = h.transform.InverseTransformPoint(c.Corps.Tete.position);
            haut = Mathf.Max(haut, l.y); avant = Mathf.Max(avant, l.z);
            // Milieu du crâne : un peu au-dessus et en avant de l'articulation du cou
            Vector3 crane = c.Corps.Tete.position + h.transform.TransformDirection(0f, 0.09f, 0.02f);
            foreach (var p in vitre) loin = Mathf.Min(loin, Vector3.Distance(p, h.transform.InverseTransformPoint(crane)));
        }
        b.Vrai("glisse en 1,6 s", Time.time - debut > 1.4f && Time.time - debut < 1.8f, Time.time - debut);
        b.Vrai("la tete reste sous le toit", haut < 1.15f, haut);
        b.Vrai("la tete ne touche pas le pare-brise", loin > 0.115f && vitre.Count > 20, $"{loin * 100f:0} cm du milieu du crane, {vitre.Count} points");
        b.Vrai("au volant", h.Conduite.Voiture.HasDriver && c.Conduit && !c.Libre.HasValue);
        // Et le geste inverse : le mur est toujours là
        await b.Attendre(0.5f);
        await b.Taper(Key.E);
        await b.Jusqua(() => g.EnCours == EntreeSortie.Phase.Sortir, 5f);
        b.Egal("il ressort par la droite", g.Cote, 1);
        await b.Jusqua(() => !g.Occupe, 4f);
        await b.Attendre(0.3f);
        b.Egal("dehors, debout, collisions revenues", Defaut(b, h), null);
        b.Vrai("du bon cote", h.transform.InverseTransformPoint(b.Joueur.transform.position).x > 1f);
        EssaisVoiture.Ranger(b, h);
    }

    [Essai("Entrer", 144)]
    public static async Awaitable Bloquee(Banc b)
    {
        var (h, g, c, lien) = await Installer(b, new Vector3(-92.2f, 0f, -121.5f), 40f);
        EssaisVoiture.Bloc(new Vector3(-91.45f, 1f, -119.2f), new Vector3(0.6f, 2f, 1.6f), Quaternion.identity);
        EssaisVoiture.Bloc(new Vector3(-88.6f, 1f, -120f), new Vector3(0.5f, 2f, 5f), Quaternion.identity);
        await b.Taper(Key.E);
        await b.Jusqua(() => g.EnCours == EntreeSortie.Phase.Refus, 5f);
        b.Vrai("il essaie la poignee", g.EnCours == EntreeSortie.Phase.Refus);
        float max = 0f;
        while (g.EnCours == EntreeSortie.Phase.Refus) { await b.FinImage(); max = Mathf.Max(max, Portiere.De(h, -1).Angle); }
        b.Vrai("elle resiste", max > 0.5f && max < 3f, max);
        await b.Attendre(0.5f);
        b.Egal("il est reste dehors", Defaut(b, h), null);
        b.Vrai("il n'est pas dans la voiture", !lien.IsInVehicle);
        EssaisVoiture.Ranger(b, h);

        // Au volant, coincé des deux côtés : il ne sort pas dans un mur
        await b.Placer(new Vector3(-92.2f, 0f, -126f), 0f);
        (h, c) = await EssaisVoiture.AuVolant(b, new Vector3(-90f, 0.05f, -120f));
        EssaisVoiture.Bloc(new Vector3(-91.35f, 1f, -120f), new Vector3(0.3f, 2f, 5f), Quaternion.identity);
        EssaisVoiture.Bloc(new Vector3(-88.65f, 1f, -120f), new Vector3(0.3f, 2f, 5f), Quaternion.identity);
        await b.Attendre(0.3f);
        await b.Taper(Key.E);
        await b.Attendre(1f);
        b.Vrai("coince entre deux murs : il reste au volant", lien.IsInVehicle && h.Conduite.Voiture.HasDriver && !g.Occupe);
        EssaisVoiture.Ranger(b, h);
    }

    [Essai("Entrer", 145)]
    public static async Awaitable Interrompre(Banc b)
    {
        // Tout mouvement annule l'approche
        var (h, g, c, lien) = await Installer(b, new Vector3(-93.4f, 0f, -122f), 40f);
        await b.Taper(Key.E);
        await b.Attendre(0.25f);
        b.Vrai("il s'approche", g.EnCours == EntreeSortie.Phase.Approche);
        b.Appuyer(Key.S);
        await b.Attendre(0.1f);
        b.Vrai("un mouvement annule", !g.Occupe);
        b.ToutRelacher();
        EssaisVoiture.Ranger(b, h);

        // La voiture part pendant qu'il monte
        (h, g, c, lien) = await Installer(b, new Vector3(-91.6f, 0f, -120.7f), 40f);
        await b.Taper(Key.E);
        await b.Jusqua(() => g.EnCours == EntreeSortie.Phase.Entrer && g.Temps > 0.7f, 5f);
        var corps = h.GetComponent<Rigidbody>();
        for (int i = 0; i < 40 && g.Occupe; i++) { corps.linearVelocity = h.transform.forward * 4f; await b.Attendre(0f); }
        await b.Attendre(0.3f);
        b.Vrai("la voiture part : il est repousse", !lien.IsInVehicle);
        // La voiture a pu l'accrocher en passant : il se relève
        if (b.Joueur.GetComponent<PlayerRagdoll>().IsDown) b.Note("accroche par la voiture, il tombe");
        await b.Jusqua(() => !b.Joueur.GetComponent<PlayerRagdoll>().IsDown, 12f);
        await b.Attendre(1.2f);
        b.Egal("debout a cote", Defaut(b, h), null);
        EssaisVoiture.Ranger(b, h);

        // Un choc violent pendant l'entrée
        (h, g, c, lien) = await Installer(b, new Vector3(-91.6f, 0f, -120.7f), 40f);
        await b.Taper(Key.E);
        await b.Jusqua(() => g.EnCours == EntreeSortie.Phase.Entrer && g.Temps > 0.75f, 5f);
        bool tombe = b.Joueur.GetComponent<PlayerRagdoll>().KnockDown(new Vector3(-4f, 1f, 0f), 0.2f, 0.8f);
        await b.Attendre(0.3f);
        b.Vrai("un choc violent : il s'effondre", tombe && !lien.IsInVehicle && b.Joueur.GetComponent<PlayerRagdoll>().IsDown);
        await b.Jusqua(() => !b.Joueur.GetComponent<PlayerRagdoll>().IsDown, 12f);
        await b.Attendre(0.8f);
        b.Egal("il se releve normalement", Defaut(b, h), null);
        EssaisVoiture.Ranger(b, h);
    }

    [Essai("Entrer", 146)]
    public static async Awaitable CentFois(Banc b)
    {
        // Cent entrées et sorties, interrompues au hasard : il finit toujours debout, dehors ou au volant, jamais entre les deux
        var (h, g, c, lien) = await Installer(b, new Vector3(-91.6f, 0f, -120.7f), 40f);
        var hasard = new System.Random(406);
        var defauts = new List<string>();
        int entrees = 0, sorties = 0, annulees = 0;
        var touches = new[] { Key.W, Key.A, Key.S, Key.D };
        for (int n = 0; n < 100 && defauts.Count < 4; n++)
        {
            // Une touche au hasard à un moment au hasard, et une fois sur trois le geste rapide
            float quand = (float)hasard.NextDouble() * 2.6f;
            var touche = touches[hasard.Next(4)];
            bool presse = hasard.Next(3) == 0, interrompre = hasard.Next(2) == 0;
            bool dedans = lien.IsInVehicle;
            await b.Taper(Key.E);
            if (presse) { await b.Attendre(0.1f); await b.Taper(Key.E); }
            float debut = Time.time;
            bool appuye = false;
            while (Time.time - debut < 6f)
            {
                if (interrompre && !appuye && Time.time - debut > quand) { b.Appuyer(touche); appuye = true; }
                if (appuye && Time.time - debut > quand + 0.15f) b.Relacher(touche);
                await b.Attendre(0f);
                if (Time.time - debut > 0.4f && !g.Occupe && (!interrompre || Time.time - debut > quand + 0.2f)) break;
            }
            b.ToutRelacher();
            if (g.Occupe) { defauts.Add($"{n} : bloqué ({g.EnCours} t={g.Temps:0.00})"); break; }
            // La voiture a pu rouler un peu : on l'arrête et on revient près d'elle
            if (lien.IsInVehicle) { b.Appuyer(Key.Space); await b.Attendre(0.25f); b.Relacher(Key.Space); }
            var r = h.GetComponent<Rigidbody>();
            r.linearVelocity = r.angularVelocity = Vector3.zero;
            await b.Attendre(0.15f);
            if (lien.IsInVehicle)
            {
                if (!dedans) entrees++; else annulees++;
                if (!c.Assis || !h.Conduite.Voiture.HasDriver || c.Libre.HasValue) defauts.Add($"{n} : au volant mais pas prêt");
            }
            else
            {
                if (dedans) sorties++; else annulees++;
                string d = Defaut(b, h);
                if (d != null) defauts.Add($"{n} : {d}");
                if (Vector3.Distance(b.Joueur.transform.position, h.transform.position) > 3.2f) await b.Placer(h.transform.TransformPoint(new Vector3(-1.9f, 0f, -0.8f)), h.transform.eulerAngles.y + 60f);
            }
        }
        b.Note($"{entrees} entrees, {sorties} sorties, {annulees} annulees");
        b.Egal("cent essais, aucun etat casse", string.Join(" ; ", defauts), "");
        b.Vrai("assez d'entrees et de sorties", entrees > 25 && sorties > 25, entrees);
        EssaisVoiture.Ranger(b, h);
    }

    [Essai("Entrer", 147)]
    public static async Awaitable Cameras(Banc b)
    {
        var (h, g, c, lien) = await Installer(b, new Vector3(-91.6f, 0f, -120.7f), 40f);
        var cam = b.Oeil.transform;
        await b.Taper(Key.E);
        Vector3 avant = cam.position;
        Quaternion tourne = cam.rotation;
        float pire = 0f, pireAngle = 0f, debut = Time.time;
        bool sortir = false;
        while (Time.time - debut < 9f)
        {
            await b.FinImage();
            pire = Mathf.Max(pire, Vector3.Distance(avant, cam.position) / Time.deltaTime);
            pireAngle = Mathf.Max(pireAngle, Quaternion.Angle(tourne, cam.rotation) / Time.deltaTime);
            (avant, tourne) = (cam.position, cam.rotation);
            if (!sortir && Time.time - debut > 4.5f) { sortir = true; await b.Taper(Key.E); (avant, tourne) = (cam.position, cam.rotation); }
        }
        b.Vrai("la camera glisse sans coupure (m/s)", pire < 14f, pire);
        b.Vrai("et sans pivoter d'un coup (degres/s)", pireAngle < 260f, pireAngle);
        EssaisVoiture.Ranger(b, h);

        // Vue éloignée : gardée pour la voiture suivante
        await b.Placer(new Vector3(-92.2f, 0f, -126f), 0f);
        (h, c) = await EssaisVoiture.AuVolant(b, new Vector3(-90f, 0.05f, -120f));
        await b.Attendre(1.5f);
        float pres = Vector3.Distance(cam.position, h.transform.position);
        await b.Taper(Key.V);
        await b.Attendre(1.5f);
        float loin = Vector3.Distance(cam.position, h.transform.position);
        b.Vrai("V : vue eloignee", loin > pres + 1.5f, loin - pres);
        EssaisVoiture.Ranger(b, h);
        await b.Placer(new Vector3(-92.2f, 0f, -126f), 0f);
        (h, c) = await EssaisVoiture.AuVolant(b, new Vector3(-90f, 0.05f, -120f));
        await b.Attendre(2f);
        b.Vrai("la vue est gardee", Mathf.Abs(Vector3.Distance(cam.position, h.transform.position) - loin) < 0.4f, Vector3.Distance(cam.position, h.transform.position));
        await b.Taper(Key.V);
        await b.Attendre(0.6f);
        EssaisVoiture.Ranger(b, h);
    }

    // De loin, il marche tout seul jusqu'à la portière, l'ouvre et s'assoit
    [Essai("EntrerDeLoin", 148)]
    public static async Awaitable DeLoin(Banc b)
    {
        // À 4 m : il marche. À 10 m : il trottine, passe à côté d'un poteau et fait le tour de la voiture s'il le faut
        foreach (var (pieds, regard, poteau, nom, trot) in new[] {
            (new Vector3(-95.2f, 0f, -121.5f), 70f, false, "à 4 m", false),
            (new Vector3(-99f, 0f, -126f), 56f, false, "à 10 m", true),
            (new Vector3(-100f, 0f, -120.5f), 88f, true, "à 10 m, un poteau sur le chemin", true),
            (new Vector3(-82f, 0f, -114f), 234f, false, "à 10 m, de l'autre côté", true) })
        {
            var (h, g, c, lien) = await Installer(b, pieds, regard);
            if (poteau) EssaisVoiture.Bloc(new Vector3(-95.5f, 1f, -120.55f), new Vector3(0.3f, 2f, 0.3f), Quaternion.identity);
            var moteur = b.Joueur.GetComponent<MoteurDeplacement>();
            float d = Vector3.Distance(b.Joueur.transform.position, h.transform.position), debut = Time.time, vite = 0f;
            await b.Taper(Key.E);
            b.Vrai(nom + " : il y va tout seul", g.EnCours == EntreeSortie.Phase.Approche, g.EnCours.ToString());
            await b.Jusqua(() => { vite = Mathf.Max(vite, moteur.VitesseSol); return g.EnCours != EntreeSortie.Phase.Approche; }, 15f);
            b.Vrai(nom + " : il ouvre la portière", g.EnCours == EntreeSortie.Phase.Entrer, $"{g.EnCours} après {Time.time - debut:0.0} s, parti à {d:0.0} m, {vite:0.0} m/s");
            b.Vrai(nom + (trot ? " : en trottinant" : " : en marchant"), trot ? vite > 2.5f && vite < 4.6f : vite < 1.9f, vite);
            await b.Jusqua(() => !g.Occupe, 9f);
            b.Vrai(nom + " : assis au volant", c.Assis && lien.IsInVehicle, $"{c.Assis}, {lien.IsInVehicle}");
            EssaisVoiture.Ranger(b, h);
        }
    }

    // Le moindre déplacement du joueur annule, et il lui obéit aussitôt
    [Essai("EntrerDeLoin", 149)]
    public static async Awaitable DeLoinAnnule(Banc b)
    {
        foreach (var touche in new[] { Key.W, Key.S, Key.A, Key.D })
        {
            var (h, g, c, lien) = await Installer(b, new Vector3(-99f, 0f, -126f), 56f);
            var j = b.Joueur.transform;
            var commandes = b.Joueur.GetComponent<CommandesJoueur>();
            await b.Taper(Key.E);
            await b.Attendre(0.7f);
            bool partait = g.EnCours == EntreeSortie.Phase.Approche && b.Joueur.GetComponent<MoteurDeplacement>().VitesseSol > 1f;
            b.Appuyer(touche);
            await b.Image(); await b.Image(); await b.Image();
            bool annule = g.EnCours == EntreeSortie.Phase.Aucune;
            await b.Attendre(0.45f);
            Vector3 avant = j.position;
            await b.Attendre(0.5f);
            Vector3 fait = j.position - avant; fait.y = 0f;
            float ecart = Vector3.Angle(fait, commandes.DansLeMonde(commandes.Stick));
            b.ToutRelacher();
            b.Vrai($"{touche} : annule aussitôt, puis il va où on lui dit", partait && annule && fait.magnitude > 0.8f && ecart < 15f, $"partait {partait}, annulé {annule}, {fait.magnitude:0.0} m, à {ecart:0}° de la touche");
            await b.Attendre(1f);
            b.Vrai($"{touche} relâchée : il ne repart pas vers la voiture", g.EnCours == EntreeSortie.Phase.Aucune && b.Joueur.GetComponent<MoteurDeplacement>().VitesseSol < 0.2f, g.EnCours.ToString());
            EssaisVoiture.Ranger(b, h);
        }
    }

    // La touche d'avancer déjà enfoncée quand il appuie sur E ; un mur entre lui et la voiture ; une voiture derrière lui
    [Essai("EntrerDeLoin", 150)]
    public static async Awaitable DeLoinCas(Banc b)
    {
        var (h, g, c, lien) = await Installer(b, new Vector3(-99f, 0f, -126f), 56f);
        b.Appuyer(Key.W);
        await b.Attendre(0.4f);
        await b.Taper(Key.E);
        await b.Attendre(0.5f);
        b.Vrai("il courait déjà vers la voiture : il continue tout seul", g.EnCours == EntreeSortie.Phase.Approche, g.EnCours.ToString());
        b.Relacher(Key.W);
        await b.Attendre(0.2f);
        b.Vrai("touche relâchée : il y va toujours", g.EnCours == EntreeSortie.Phase.Approche, g.EnCours.ToString());
        b.Appuyer(Key.W);
        await b.Image(); await b.Image(); await b.Image();
        b.Vrai("touche appuyée de nouveau : annulé", g.EnCours == EntreeSortie.Phase.Aucune, g.EnCours.ToString());
        b.ToutRelacher();
        EssaisVoiture.Ranger(b, h);

        (h, g, c, lien) = await Installer(b, new Vector3(-99f, 0f, -120f), 90f);
        EssaisVoiture.Bloc(new Vector3(-94.5f, 1.5f, -120f), new Vector3(0.3f, 3f, 12f), Quaternion.identity);
        await b.Attendre(0.2f);
        await b.Taper(Key.E);
        await b.Image();
        b.Vrai("voiture derrière un mur : il ne part pas", g.EnCours == EntreeSortie.Phase.Aucune, g.EnCours.ToString());
        EssaisVoiture.Ranger(b, h);

        (h, g, c, lien) = await Installer(b, new Vector3(-99f, 0f, -120f), 270f);
        await b.Attendre(0.4f);
        await b.Taper(Key.E);
        await b.Image();
        b.Vrai("voiture loin dans son dos : il ne part pas", g.EnCours == EntreeSortie.Phase.Aucune, g.EnCours.ToString());
        EssaisVoiture.Ranger(b, h);

        (h, g, c, lien) = await Installer(b, new Vector3(-106f, 0f, -120f), 90f);
        await b.Taper(Key.E);
        await b.Image();
        b.Vrai("voiture à 16 m : trop loin, il ne part pas", g.EnCours == EntreeSortie.Phase.Aucune, g.EnCours.ToString());
        EssaisVoiture.Ranger(b, h);
    }
}
