using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Le conducteur et la voiture (docs/VOITURE.md).</summary>
public static partial class EssaisVoiture
{
    private const string Prefab = "Assets/Vehicles/Carthago406/Carthago406.prefab", Modele = "Assets/Vehicles/Carthago406/Carthago406.fbx";

    /// <summary>Une voiture neuve sur le terrain plat, à l'écart du décor.</summary>
    internal static async Awaitable<Habitacle> Auto(Banc b, Vector3? position = null, float yaw = 0f)
    {
        foreach (var vieille in UnityEngine.Object.FindObjectsByType<Habitacle>(FindObjectsInactive.Exclude).Where(v => v.name == "Voiture d'essai")) UnityEngine.Object.Destroy(vieille.gameObject);
        var o = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Prefab), position ?? new Vector3(-90f, 0.05f, -120f), Quaternion.Euler(0f, yaw, 0f));
        o.name = "Voiture d'essai";
        await b.Image(60); // le temps de se poser sur ses roues
        return o.GetComponent<Habitacle>();
    }

    /// <summary>Le joueur descend, puis la voiture d'essai disparaît (l'inverse emporterait le joueur avec elle).</summary>
    internal static void Ranger(Banc b, Habitacle h)
    {
        b.ToutRelacher();
        b.Joueur.GetComponent<PlayerVehicleInteraction>().DescendreToutDeSuite(new Vector3(-20f, 0f, 0f));
        if (h != null) UnityEngine.Object.Destroy(h.gameObject);
        foreach (var o in blocs) if (o != null) UnityEngine.Object.Destroy(o);
        blocs.Clear();
    }

    private static int Triangles(Transform t, string nom) => (int)(t.GetComponentsInChildren<MeshFilter>(true).First(f => f.name == nom).sharedMesh.triangles.Length / 3);

    [Essai("Voiture", 100)]
    public static async Awaitable Pieces(Banc b)
    {
        await b.Placer(new Vector3(-20f, 0f, 0f));
        var h = await Auto(b);
        var manque = h.Fiche.pieces.Where(p => !h.A(p.piece)).Select(p => p.objet).ToArray();
        b.Vrai("toutes les pièces de la fiche existent", manque.Length == 0 && h.Fiche.pieces.Count >= 36, $"{h.Fiche.pieces.Count} pièces ; manque : {string.Join(", ", manque)}");
        var contacts = Enum.GetValues(typeof(ContactVehicule)).Cast<ContactVehicule>().Where(c => !h.AContact(c)).ToArray();
        b.Vrai("tous les points de contact existent, sauf la poignée du toit", contacts.Length == 1 && contacts[0] == ContactVehicule.PoigneeDuToit, string.Join(", ", contacts));

        // La découpe ne perd ni n'invente aucun triangle
        var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(Modele).transform;
        int avant = Triangles(fbx, "Interior_LOD0"), apres = Triangles(h.transform, "Interior_LOD0");
        foreach (var f in h.transform.GetComponentsInChildren<MeshFilter>(true))
            if (f.transform.parent.name == "Interior" && f.name != "Interior_LOD0" && f.name.EndsWith("_LOD0") && f.name != "Clef_LOD0" && f.name != "Pendentif_LOD0" && !f.name.StartsWith("Rails"))
                apres += f.sharedMesh.triangles.Length / 3 / (f.name.StartsWith("PareSoleil") ? 2 : 1);
        b.Vrai("l'habitacle garde tous ses triangles (plus ceux qui bouchent le plafond)", apres >= avant && apres <= avant + 8, $"{apres} pour {avant}");
        b.Vrai("le volant a de vraies mesures", Mathf.Abs(h.Fiche.rayonDuVolant - 0.188f) < 0.006f && h.Fiche.rayonDuBoudin is > 0.008f and < 0.02f, $"rayon {h.Fiche.rayonDuVolant * 100f:0.0} cm, boudin {h.Fiche.rayonDuBoudin * 100f:0.0} cm");

        // Sens des mouvements, dans le repère de la voiture
        Vector3 Bouge(PieceVehicule p, ContactVehicule c, float valeur, bool glisse = false)
        {
            Vector3 a = h.transform.InverseTransformPoint(h.Point(c));
            if (glisse) h.Glisser(p, valeur); else h.Tourner(p, valeur);
            Vector3 d = h.transform.InverseTransformPoint(h.Point(c)) - a;
            if (glisse) h.Glisser(p, 0f); else h.Tourner(p, 0f);
            return d;
        }
        b.Vrai("la portière gauche s'ouvre vers la gauche", Bouge(PieceVehicule.PortiereGauche, ContactVehicule.TirageGauche, 40f).x < -0.3f);
        b.Vrai("la portière droite s'ouvre vers la droite", Bouge(PieceVehicule.PortiereDroite, ContactVehicule.TirageDroit, 40f).x > 0.3f);
        b.Vrai("les pédales s'enfoncent vers l'avant", Bouge(PieceVehicule.Frein, ContactVehicule.Frein, 12f).z > 0.03f && Bouge(PieceVehicule.Embrayage, ContactVehicule.Embrayage, 24f).z > 0.06f);
        b.Vrai("le frein à main se lève", Bouge(PieceVehicule.FreinAMain, ContactVehicule.FreinAMain, 24f).y > 0.05f);
        b.Vrai("la poignée se tire vers l'extérieur", Bouge(PieceVehicule.PoigneeGauche, ContactVehicule.PoigneeGauche, 28f).x < -0.005f);
        b.Vrai("le pare-soleil descend", Bouge(PieceVehicule.PareSoleilGauche, ContactVehicule.PareSoleilGauche, 95f).y < -0.08f);
        Ranger(b, h);
    }

    /// <summary>Le joueur est au volant d'une voiture neuve.</summary>
    internal static async Awaitable<(Habitacle h, CorpsConducteur corps)> AuVolant(Banc b, Vector3? position = null)
    {
        await b.Placer(new Vector3(-20f, 0f, 0f));
        var h = await Auto(b, position);
        b.Joueur.GetComponent<PlayerVehicleInteraction>().MonterToutDeSuite(h.GetComponent<EnterableVehicle>());
        await b.Image(5);
        return (h, b.Joueur.GetComponent<CorpsConducteur>());
    }

    // Distance entre le cercle du volant et le creux de la main (paume et doigts), en mètres
    internal static float MainAuVolant(Habitacle h, CorpsConducteur corps, int c)
    {
        h.PointDuVolant(0f, out var haut, out var dehors, out _, out var vers);
        Vector3 centre = haut - dehors * h.Fiche.rayonDuVolant;
        var a = b_(corps, c, HumanBodyBones.LeftMiddleProximal, HumanBodyBones.RightMiddleProximal);
        var f = b_(corps, c, HumanBodyBones.LeftMiddleDistal, HumanBodyBones.RightMiddleDistal);
        // Le cercle passe entre la base du majeur et sa dernière phalange : distance de chacun au boudin, moins l'épaisseur du doigt
        float D(Vector3 p)
        {
            Vector3 d = p - centre; float hauteur = Vector3.Dot(d, vers); float r = (d - vers * hauteur).magnitude;
            return Mathf.Max(0f, new Vector2(r - h.Fiche.rayonDuVolant, hauteur).magnitude - h.Fiche.rayonDuBoudin - 0.009f);
        }
        return Mathf.Max(D(a), D(f));
    }

    private static Vector3 b_(CorpsConducteur corps, int c, HumanBodyBones g, HumanBodyBones d) => corps.Corps.Animator.GetBoneTransform(c == 0 ? g : d).position;

    [Essai("Voiture", 110)]
    public static async Awaitable Assis(Banc b)
    {
        var (h, corps) = await AuVolant(b);
        await b.FinImage();
        VerifierAssis(b, h, corps, "zezette");

        // Le corps reste à sa place quand la voiture roule, tourne et penche
        b.Appuyer(Key.W); await b.Attendre(2.5f); b.Appuyer(Key.D);
        float pireMain = 0f, pirePied = 0f, pireTete = 0f;
        Vector3 bassin = corps.Local(corps.Corps.Bassin.position);
        for (int i = 0; i < 90; i++)
        {
            await b.FinImage();
            for (int c = 0; c < 2; c++) pireMain = Mathf.Max(pireMain, b.Joueur.GetComponent<MainsVolant>().Etat(c) == MainsVolant.EtatMain.Tient ? MainAuVolant(h, corps, c) : 0f);
            pirePied = Mathf.Max(pirePied, corps.Pieds[1].Manque);
            pireTete = Mathf.Max(pireTete, (corps.Local(corps.Corps.Bassin.position) - bassin).magnitude);
        }
        b.Vrai("en roulant : mains sur le volant à 1,5 cm près", pireMain < 0.015f, $"{pireMain * 100f:0.0} cm");
        b.Vrai("en roulant : pied sur la pédale, bassin fixe", pirePied < 0.01f && pireTete < 0.03f, $"{pirePied * 100f:0.0} cm, {pireTete * 100f:0.0} cm");

        // Du frein à l'accélérateur
        b.ToutRelacher(); await b.Attendre(0.3f);
        await b.FinImage();
        b.Vrai("pied droit sur l'accélérateur", Equals(corps.Pieds[1].Cible, PieceVehicule.Accelerateur));
        b.Appuyer(Key.S);
        float t = await b.Jusqua(() => Equals(corps.Pieds[1].Cible, PieceVehicule.Frein) && corps.Pieds[1].Pose, 1f);
        b.Vrai("il passe au frein en moins de 0,15 s", t < 0.15f, $"{t:0.00} s");
        b.ToutRelacher();
        // Tel qu'on le voit : la voiture et le corps se décalent ensemble, sans un millimètre entre eux
        b.Appuyer(Key.W); await b.Attendre(1.5f);
        AffichageFluide.Actif = true;
        var fluide = h.GetComponent<AffichageFluide>(); float ecartVu = 0f, decale = 0f;
        for (int i = 0; i < 60; i++)
        {
            await b.FinImage();
            Matrix4x4 vu = fluide.Decalage * h.transform.localToWorldMatrix;
            ecartVu = Mathf.Max(ecartVu, (vu.inverse.MultiplyPoint3x4(corps.Corps.Bassin.position) - bassin).magnitude);
            decale = Mathf.Max(decale, (fluide.Decalage.MultiplyPoint3x4(h.transform.position) - h.transform.position).magnitude);
        }
        AffichageFluide.Actif = false;
        b.Vrai("à la place affichée : le corps ne quitte pas son siège", decale > 0.05f && ecartVu < 0.03f, $"{ecartVu * 100f:0.0} cm, pour un décalage de {decale * 100f:0} cm");
        b.ToutRelacher();

        b.Joueur.GetComponent<PlayerVehicleInteraction>().DescendreToutDeSuite(new Vector3(-20f, 0f, 0f));
        await b.Attendre(0.5f);
        await b.FinImage();
        b.Vrai("à pied : ses animations reviennent", !corps.Assis && corps.Corps.Animator.enabled && corps.Corps.Tete.position.y - b.Pos.y > 1.4f && b.Etats.Nom == "Immobile", $"tête à {corps.Corps.Tete.position.y - b.Pos.y:0.00} m, {b.Etats.Nom}");
        Ranger(b, h);
    }


    private static void VerifierAssis(Banc b, Habitacle h, CorpsConducteur corps, string qui)
    {
        for (int c = 0; c < 2; c++)
        {
            string cote = c == 0 ? "gauche" : "droite";
            var br = corps.Corps.Bras[c]; var j = corps.Corps.Jambes[c];
            float coude = Vector3.Angle(br.haut.position - br.milieu.position, br.bas.position - br.milieu.position), genou = Vector3.Angle(j.haut.position - j.milieu.position, j.bas.position - j.milieu.position);
            b.Vrai($"{qui} : main {cote} autour du volant à 1,5 cm près", MainAuVolant(h, corps, c) < 0.015f && corps.Mains[c].Manque < 0.005f, $"{MainAuVolant(h, corps, c) * 100f:0.0} cm");
            b.Vrai($"{qui} : coude et genou {cote} pliés naturellement", coude is > 95f and < 150f && genou is > 80f and < 150f, $"coude {coude:0}°, genou {genou:0}°");
            Vector3 k = corps.Local(br.milieu.position);
            b.Vrai($"{qui} : coude {cote} dans la voiture", Mathf.Abs(k.x) < 0.73f && k.y > 0.45f, k.ToString("F2"));
        }
        float crane = corps.Crane();
        b.Vrai($"{qui} : la tête ne touche pas le plafond", crane is > 1.1f and < 1.30f, $"{crane:0.00} m sous 1,31 m");
        b.Vrai($"{qui} : pied droit sur l'accélérateur", corps.Pieds[1].Manque < 0.01f && Equals(corps.Pieds[1].Cible, PieceVehicule.Accelerateur));
        b.Note($"{qui} : siège {corps.Siege * 100f:0} cm, dossier {corps.Dossier:0}°, volant {h.ProfondeurVolant * 100f:0} cm");
    }

    [Essai("Voiture", 111)]
    public static async Awaitable AutrePersonnage(Banc b)
    {
        // Un autre modèle, plus grand ou plus petit : même code, aucun réglage
        await b.Placer(new Vector3(-20f, 0f, 0f));
        var h = await Auto(b);
        var copie = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Characters/Rocketbox/Male_Adult_01.prefab"), h.transform);
        copie.transform.localPosition = Vector3.zero;
        var corps = copie.AddComponent<CorpsConducteur>();
        copie.AddComponent<MainsVolant>();
        copie.AddComponent<PiedsPedales>();
        b.Vrai("Rocketbox s'assoit", corps.Asseoir(h, true));
        await b.Image(3);
        await b.FinImage();
        VerifierAssis(b, h, corps, "Rocketbox");
        b.OuvrirPlanche(560, 420, 3, 1);
        EssaisPhotosVoiture.Eclairer(h);
        EssaisPhotosVoiture.Cabine(b, h, 0, 5, 12);
        b.FermerPlanche("assis_rocketbox");
        Ranger(b, h);
    }

    [Essai("Voiture", 101)]
    public static async Awaitable Lecture(Banc b)
    {
        await b.Placer(new Vector3(-20f, 0f, 0f));
        var h = await Auto(b);
        var l = h.Conduite; var car = l.Voiture;
        b.Vrai("garée : moteur coupé, point mort, volant droit", !l.MoteurAllume && l.Rapport == 0 && Mathf.Abs(h.AngleVolant) < 1f && l.Regime < 10f, $"rapport {l.Rapport}, régime {l.Regime:0}");
        car.HasDriver = true;
        await b.Image(2);
        int sauts = 0, faux = 0, precedent = 0; float regimeMax = 0f;
        l.RapportChange += (a, n) => { sauts++; if (Mathf.Abs(n - a) > 1) faux++; precedent = n; };
        b.Appuyer(Key.W);
        await b.Image(8);
        b.Vrai("première dès qu'on accélère, pédale enfoncée", l.Rapport == 1 && h.PedaleAccelerateur > 0.9f, $"rapport {l.Rapport}, pédale {h.PedaleAccelerateur:0.0}");
        float v0 = 0f, pire = 0f;
        for (int i = 0; i < 480; i++)
        {
            await b.Image();
            regimeMax = Mathf.Max(regimeMax, l.Regime);
            if (i == 60) v0 = l.Vitesse;
            if (i == 120) pire = (l.Vitesse - v0) / 1f;
            if (i == 90) b.Note($"accélération lue {l.AccelerationAvant:0.0} m/s²");
        }
        b.Vrai("les rapports montent un par un", l.Rapport >= 3 && faux == 0, $"{l.Rapport}e à {l.VitesseKmh:0} km/h, {sauts} changements");
        b.Vrai("le régime reste dans la plage", regimeMax <= h.Fiche.regimeMaximum + 1f && l.Regime > 1500f, $"max {regimeMax:0}");
        float av = l.Vitesse; await b.Image(30); float moyenne = (l.Vitesse - av) / 0.5f;
        b.Egal("accélération avant lue = variation de vitesse", l.AccelerationAvant, moyenne, 0.5f);

        b.Appuyer(Key.D);
        await b.Image(45);
        float lateral = 0f, attendu = 0f;
        for (int i = 0; i < 30; i++) { await b.Image(); lateral += l.AccelerationLaterale / 30f; attendu += l.Corps.linearVelocity.magnitude * l.Corps.angularVelocity.y / 30f; }
        b.Vrai("virage à droite : accélération vers la droite, égale à vitesse × rotation", lateral > 1f && Mathf.Abs(lateral - attendu) < 0.2f * attendu, $"{lateral:0.0} m/s², attendu {attendu:0.0}");
        b.Vrai("le volant tourne à droite de 15° par degré aux roues", l.AngleRoues > 2f && Mathf.Abs(h.AngleVolant - l.AngleRoues * 15f) < 12f, $"{h.AngleVolant:0}° pour {l.AngleRoues:0.0}°");
        b.Relacher(Key.D, Key.W); b.Appuyer(Key.S);
        await b.Image(40);
        b.Vrai("freinage : pédale de frein, décélération", l.Frein > 0.9f && l.Accelerateur < 0.01f && l.AccelerationAvant < -3f, $"{l.AccelerationAvant:0.0} m/s²");
        await b.Jusqua(() => l.Vitesse < -1.5f, 12f);
        b.Vrai("puis marche arrière", l.Rapport == -1 && l.Accelerateur > 0.9f, $"rapport {l.Rapport}");
        b.Relacher(Key.S);
        await b.Jusqua(() => Mathf.Abs(l.Vitesse) < 0.1f, 6f);
        await b.Attendre(3.3f);
        b.Vrai("à l'arrêt plus de 3 s : point mort", l.Rapport == 0);
        b.Appuyer(Key.W); await b.Attendre(2f); b.Appuyer(Key.Space); await b.Image(6);
        b.Vrai("frein à main reconnu", l.FreinAMain);
        b.Relacher(Key.Space); await b.Image(6);
        b.Vrai("puis relâché", !l.FreinAMain);
        // Volant : 700° par seconde au plus
        await b.Jusqua(() => l.VitesseKmh < 20f, 1f);
        b.ToutRelacher(); b.Appuyer(Key.S); await b.Jusqua(() => l.VitesseKmh < 3f, 8f); b.ToutRelacher();
        b.Appuyer(Key.A); float plus = 0f;
        for (int i = 0; i < 60; i++) { await b.Image(); plus = Mathf.Max(plus, Mathf.Abs(h.VitesseVolant)); }
        b.Vrai("volant affiché : jamais plus de 700° par seconde", plus <= 701f && h.AngleVolant < -300f, $"{plus:0}°/s, butée à {h.AngleVolant:0}°");
        b.ToutRelacher();
        Ranger(b, h);
    }
}
