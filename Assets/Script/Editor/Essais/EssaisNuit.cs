using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>Les lumières de la nuit (docs/FLOU_DE_VITESSE.md, partie 9).</summary>
public static class EssaisNuit
{
    [Essai("Nuit", 1050)]
    public static async Awaitable Balayage(Banc b)
    {
        var (h, rue) = await EssaisPhotosVitesse.DansLaRue(b, 14f);
        var o = EssaisPhotosVitesse.OrigineRue;
        bool cycle = JourEtNuit.Actif; float heure = HeureJeu.Heure; int jour = HeureJeu.Jour;
        JourEtNuit.Actif = true; HeureJeu.Regler(jour, 13f);
        var roule = h.gameObject.AddComponent<EssaisVitesse.Rouler>(); roule.kmh = 50f;
        await b.Attendre(2.5f);
        b.Vrai("en plein jour : ni traînée ni balayage", LumieresNuit.Etire == 0f && LumieresNuit.Allumees == 0, $"{LumieresNuit.Etire:0.00}, {LumieresNuit.Allumees}");
        roule.kmh = 0f; HeureJeu.Regler(jour, 22f); await b.Attendre(2f);
        var lampes = rue.GetComponentsInChildren<LumiereDeNuit>();
        b.Vrai("les lampadaires sont allumés", lampes.All(l => l.Allumee) && LumiereDeNuit.Allumees.Count >= lampes.Length, $"{lampes.Length}");
        // Un lampadaire éteint : celui à 87,5 m
        var eteint = lampes.OrderBy(l => Mathf.Abs(l.transform.position.z - o.z - 87.5f)).First();
        var lampeEteinte = eteint.GetComponentInChildren<Light>().transform; eteint.enabled = false; await b.Image();
        h.transform.position = o + new Vector3(2f, h.transform.position.y, 14f); Physics.SyncTransforms();
        roule.kmh = 50f;
        var sommets = new List<(float t, float z)>(); int plus = 0; bool vrai = true, aEteint = false, glisse = true; float avantPart = 0f, avantAvant = 0f, tAvant = 0f, zAvant = 0f, dernierCote = 0f; LumiereDeNuit.Lampe suivie = null; float etire = 0f, devant = 0f, derriere = 0f;
        for (float t = 0f; t < 11f; t += Time.deltaTime)
        {
            await b.Image();
            plus = Mathf.Max(plus, LumieresNuit.Allumees); etire = Mathf.Max(etire, LumieresNuit.Etire);
            var (lampe, part, place) = LumieresNuit.Lire(0); var autre = LumieresNuit.Lire(1);
            if (autre.part > part) (lampe, part, place) = autre;
            foreach (var x in new[] { LumieresNuit.Lire(0).lampe, LumieresNuit.Lire(1).lampe })
            {
                if (x == null) continue;
                vrai &= x.lumiere != null && x.lumiere.isActiveAndEnabled && Vector3.ProjectOnPlane(x.lumiere.transform.position - h.transform.position, Vector3.up).magnitude < 9.6f;
                aEteint |= x.lumiere.transform == lampeEteinte;
            }
            if (lampe != null && lampe == suivie)
            {
                float cote = h.transform.InverseTransformPoint(place).z;
                // Toujours de l'avant vers l'arrière (à une image de retard près : la voiture avance de 23 cm par image)
                if (cote > dernierCote + 0.3f) glisse = false;
                dernierCote = cote; (devant, derriere) = (Mathf.Max(devant, cote), Mathf.Min(derriere, cote));
            }
            else { suivie = lampe; dernierCote = 99f; }
            if (avantPart > avantAvant && avantPart > part && avantPart > 0.3f) sommets.Add((tAvant, zAvant));
            (avantAvant, avantPart, tAvant, zAvant) = (avantPart, part, Time.time, h.transform.position.z - o.z);
        }
        b.Vrai("toujours sous un vrai lampadaire allumé, jamais sous celui qui est éteint", vrai && !aEteint);
        b.Vrai("deux lumières au plus", plus >= 1 && plus <= 2, $"{plus}");
        b.Vrai("elle glisse de l'avant vers l'arrière", glisse && devant > 1f && derriere < -1f, $"de {devant:0.0} m devant à {-derriere:0.0} m derrière");
        var ecarts = sommets.Zip(sommets.Skip(1), (x, y) => (t: y.t - x.t, z: y.z - x.z)).Where(e => e.z < 40f).Select(e => e.t).ToArray();
        b.Vrai("à 50 km/h, un passage toutes les 1,8 s", ecarts.Length >= 2 && ecarts.All(e => Mathf.Abs(e - 1.8f) < 0.15f), string.Join(", ", ecarts.Select(e => e.ToString("0.00"))) + $" s ; sommets à {string.Join(", ", sommets.Select(s => s.z.ToString("0")))} m");
        eteint.enabled = true;
        LumieresNuit.Balayage = false; h.transform.position = o + new Vector3(2f, h.transform.position.y, 36f); Physics.SyncTransforms(); await b.Attendre(0.3f);
        b.Vrai("balayage coupé seul", LumieresNuit.Allumees == 0);
        LumieresNuit.Balayage = true;
        // Les traînées
        b.Vrai("à 50 km/h, la nuit, les lampes s'étirent", etire > 0.1f, $"{etire:0.00} du mouvement");
        h.transform.position = o + new Vector3(2f, h.transform.position.y, 20f); Physics.SyncTransforms(); roule.kmh = 28f; await b.Attendre(1f);
        b.Vrai("sous 30 km/h : des points", LumieresNuit.Etire == 0f);
        h.GetComponent<EquipementVoiture>().Commander(true, 0, false); roule.kmh = 60f; await b.Attendre(1f);
        float avec = LumieresNuit.Etire;
        // Mon propre feu arrière suit la caméra : il ne doit pas s'étirer ; une lampe au bord de la route, si
        float propre = 0f, bord = 0f, pres = 99f, loin = -99f;
        // Les halos de cette voiture, vus depuis sa carrosserie affichée : ils ne doivent pas bouger d'un centimètre
        var maille = GameObject.Find("Feux des voitures").GetComponent<MeshFilter>().sharedMesh;
        Transform tole = null; foreach (Transform x in h.transform) if (tole == null && x.GetComponentInChildren<WheelCollider>(true) == null && x.GetComponentInChildren<MeshRenderer>() != null) tole = x;
        for (int i = 0; i < 40; i++)
        {
            await b.FinImage();
            float arriere = 99f;
            foreach (var x in maille.vertices) if ((x - tole.position).magnitude < 4f) arriere = Mathf.Min(arriere, Vector3.Dot(x - tole.position, h.transform.forward));
            if (arriere < 99f) (pres, loin) = (Mathf.Min(pres, arriere), Mathf.Max(loin, arriere));
            propre = Mathf.Max(propre, LumieresNuit.Mouvement(h.transform.TransformPoint(0.6f, 0.75f, -2.2f), h.GetComponent<Rigidbody>().linearVelocity));
            bord = Mathf.Max(bord, LumieresNuit.Mouvement(h.transform.TransformPoint(3f, 1f, 0f), Vector3.zero));
        }
        b.Vrai("les halos restent collés aux lampes à 60 km/h", loin > pres - 0.001f && loin - pres < 0.02f, $"{(loin - pres) * 100f:0.0} cm de jeu ({tole.name})");
        b.Vrai("mes propres feux restent ronds", propre * avec < 2.5f && bord * avec > 8f, $"{propre * avec:0.0} pixels, contre {bord * avec:0} au bord de la route");
        OptionsDuJoueur.Actuelles.trainees = false; await b.Image(3); float sans = LumieresNuit.Etire; OptionsDuJoueur.Actuelles.trainees = true;
        b.Vrai("le joueur peut les couper", avec > 0.1f && sans == 0f, $"{avec:0.00} puis {sans:0.00}");
        await b.Image(3);
        b.Vrai("90 pixels au plus, et plus court pour un feu rouge", LumieresNuit.Longueur(5000f, false) == 90f && LumieresNuit.Longueur(100f, true) < LumieresNuit.Longueur(100f, false) * 0.6f);
        HeureJeu.Regler(jour, heure); JourEtNuit.Actif = cycle;
        Object.Destroy(roule); await b.Image();
        EssaisVoiture.Ranger(b, h); Object.Destroy(rue);
    }

    [Essai("PhotosNuit", 965)]
    public static async Awaitable Photos(Banc b)
    {
        var (h, rue) = await EssaisPhotosVitesse.DansLaRue(b, 14f);
        var o = EssaisPhotosVitesse.OrigineRue;
        bool cycle = JourEtNuit.Actif; float heure = HeureJeu.Heure; int jour = HeureJeu.Jour;
        JourEtNuit.Actif = true; HeureJeu.Regler(jour, 22f);
        var autre = EssaisVie.Voiture("Carthago406/Carthago406", o + new Vector3(-2f, 0.05f, 150f)); autre.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
        await b.Attendre(2f);
        autre.GetComponent<LectureConduite>().PrendreLeContact(true);
        autre.GetComponent<EquipementVoiture>().Commander(true, 0, false); h.GetComponent<EquipementVoiture>().Commander(true, 0, false);
        OptionsDuJoueur.Actuelles.flou = 70;
        var e = new EssaisPhotosVitesse.Ecran();
        var roule = h.gameObject.AddComponent<EssaisVitesse.Rouler>();
        async Awaitable Prendre(string nom, float z, float kmh, bool trainees, bool balayage)
        {
            (LumieresNuit.Trainees, LumieresNuit.Balayage) = (trainees, balayage);
            h.transform.position = o + new Vector3(2f, h.transform.position.y, z - kmh / 3.6f * 1.5f); Physics.SyncTransforms(); roule.kmh = kmh;
            for (float t = 0f; t < 4f && h.transform.position.z - o.z < z; t += Time.deltaTime) await b.Image();
            await b.FinImage(); await b.Image();
            e.Photo(nom);
        }
        var croise = autre.AddComponent<EssaisVitesse.Rouler>();
        async Awaitable Croiser(string nom, bool trainees)
        {
            autre.GetComponent<Rigidbody>().position = autre.transform.position = o + new Vector3(-2f, autre.transform.position.y, 60f + 3.5f + 25f); croise.kmh = 60f;
            await Prendre(nom, 60f, 80f, trainees, false);
        }
        await Croiser("nuit_1", false); await Croiser("nuit_2", true);
        autre.transform.position = o + new Vector3(-2f, autre.transform.position.y, 151f); croise.kmh = 0f; await b.Attendre(0.3f);
        await Prendre("nuit_3", 139f, 80f, false, false);
        await Prendre("nuit_4", 139f, 80f, true, true);
        await Prendre("nuit_5", 59f, 50f, true, true);
        await Prendre("nuit_6", 63.5f, 50f, true, true);
        (LumieresNuit.Trainees, LumieresNuit.Balayage) = (true, true);
        e.Fermer(); HeureJeu.Regler(jour, heure); JourEtNuit.Actif = cycle;
        Object.Destroy(roule); Object.Destroy(autre); await b.Image();
        EssaisVoiture.Ranger(b, h); Object.Destroy(rue);
    }
}
