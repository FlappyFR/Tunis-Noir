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

    private static int Triangles(Transform t, string nom) => (int)(t.GetComponentsInChildren<MeshFilter>(true).First(f => f.name == nom).sharedMesh.triangles.Length / 3);

    [Essai("Voiture", 100)]
    public static async Awaitable Pieces(Banc b)
    {
        await b.Placer(new Vector3(-20f, 0f, 0f));
        var h = await Auto(b);
        var manque = h.Fiche.pieces.Where(p => !h.A(p.piece)).Select(p => p.objet).ToArray();
        b.Vrai("toutes les pièces de la fiche existent", manque.Length == 0 && h.Fiche.pieces.Count >= 35, $"{h.Fiche.pieces.Count} pièces ; manque : {string.Join(", ", manque)}");
        var contacts = Enum.GetValues(typeof(ContactVehicule)).Cast<ContactVehicule>().Where(c => !h.AContact(c)).ToArray();
        b.Vrai("tous les points de contact existent, sauf la poignée du toit", contacts.Length == 1 && contacts[0] == ContactVehicule.PoigneeDuToit, string.Join(", ", contacts));

        // La découpe ne perd ni n'invente aucun triangle
        var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(Modele).transform;
        int avant = Triangles(fbx, "Interior_LOD0"), apres = Triangles(h.transform, "Interior_LOD0");
        foreach (var f in h.transform.GetComponentsInChildren<MeshFilter>(true))
            if (f.transform.parent.name == "Interior" && f.name != "Interior_LOD0" && f.name.EndsWith("_LOD0") && f.name != "Clef_LOD0")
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
        UnityEngine.Object.Destroy(h.gameObject);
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
        UnityEngine.Object.Destroy(h.gameObject);
    }
}
