using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>DEPLACEMENT.md, étape 7 : le regard et les pivots sur place.</summary>
public static class EssaisRegard
{
    private const string G = "Regard";

    private static float YawTete(Banc b)
    {
        var q = b.Joueur.GetComponent<Squelette>();
        Vector3 avant = q.Tete.rotation * Quaternion.Inverse(q.ReposTete) * Vector3.forward;
        return Vector3.SignedAngle(b.Joueur.transform.forward, Vector3.ProjectOnPlane(avant, Vector3.up), Vector3.up);
    }

    [Essai(G, 70)]
    public static async Awaitable Repartition(Banc b)
    {
        await b.Placer(Vector3.zero);
        var r = b.Joueur.GetComponent<Regard>();
        b.Vue.Orienter(40f, 0f);
        await b.Attendre(0.05f);
        b.Vrai("les yeux partent avant la tête, la tête avant le torse", r.Yeux / 6f > r.Tete / 24f && r.Tete / 24f > r.Torse / 10f, $"{r.Yeux:0.0} / {r.Tete:0.0} / {r.Torse:0.0}");
        await b.Attendre(1.5f);
        b.Egal("caméra à 40° : yeux", r.Yeux, 6f, 0.3f);
        b.Egal("caméra à 40° : tête", r.Tete, 24f, 0.5f);
        b.Egal("caméra à 40° : torse", r.Torse, 10f, 0.3f);
        await b.FinImage();
        b.Egal("la tête du modèle regarde vraiment à 40°", YawTete(b), 40f, 6f);
        b.Cliche("regard_40", b.Pos + new Vector3(0.7f, 1.7f, 1.6f), b.Pos + Vector3.up * 1.45f);
        b.Vue.Orienter(0f, 35f); await b.Attendre(1.2f); await b.FinImage();
        b.Cliche("regard_bas", b.Pos + new Vector3(1.5f, 1.6f, 1f), b.Pos + Vector3.up * 1.4f);
    }

    [Essai(G, 71)]
    public static async Awaitable Pivots(Banc b)
    {
        var p = b.Joueur.GetComponent<PivotSurPlace>();
        var q = b.Joueur.GetComponent<Squelette>();
        await b.Placer(Vector3.zero); await b.Attendre(0.6f); await b.FinImage();
        Vector3 g = q.Jambes[0].bas.position, d = q.Jambes[1].bas.position;
        b.Vue.Orienter(70f, 5f); await b.Attendre(2f); await b.FinImage();
        b.Vrai("caméra à 70° : les pieds ne bougent pas", Vector3.Distance(g, q.Jambes[0].bas.position) < 0.01f && Vector3.Distance(d, q.Jambes[1].bas.position) < 0.01f && Mathf.Abs(b.Yaw) < 0.1f, $"{Vector3.Distance(g, q.Jambes[0].bas.position) * 100f:0.0} cm, {Vector3.Distance(d, q.Jambes[1].bas.position) * 100f:0.0} cm");
        await b.Placer(Vector3.zero);
        b.Vue.Orienter(110f, 5f); await b.Attendre(0.15f); b.Vue.Orienter(0f, 5f);
        bool pivote = false; for (int i = 0; i < 40; i++) { await b.Image(); pivote |= p.EnCours; }
        b.Vrai("coup de caméra de 0,15 s : aucun pivot", !pivote && Mathf.Abs(Mathf.DeltaAngle(b.Yaw, 0f)) < 0.1f);
        foreach (float angle in new[] { 110f, 170f, -100f, -150f })
        {
            await b.Placer(Vector3.zero);
            float vus = 0f; int signes = 0;
            // La caméra tourne en 0,15 s, comme avec une vraie souris
            for (int i = 1; i <= 9; i++) { b.Vue.Orienter(angle * i / 9f, 5f); await b.Image(); }
            if (angle == 110f || angle == 170f) { await b.Attendre(0.15f); await b.Film("pivot_" + angle, 16, 0.06f, 60f); }
            float avant = b.Yaw;
            for (int i = 0; i < 110; i++) { await b.Image(); float x = Mathf.DeltaAngle(avant, b.Yaw); if (Mathf.Abs(x) > 0.2f && Mathf.Sign(x) != Mathf.Sign(angle)) signes++; vus += Mathf.Abs(x); avant = b.Yaw; }
            b.Vrai($"caméra à {angle:0}° : le corps finit face à la caméra", Mathf.Abs(Mathf.DeltaAngle(b.Yaw, angle)) < 2f, $"corps à {Mathf.DeltaAngle(0f, b.Yaw):0.0}°");
            b.Vrai($"caméra à {angle:0}° : il tourne du bon côté", signes == 0);
        }
        // Par la droite sur 200° : le corps passe par la droite
        await b.Placer(Vector3.zero);
        for (int i = 1; i <= 20; i++) { b.Vue.Orienter(200f * i / 20f, 5f); await b.Image(); }
        await b.Attendre(0.5f);
        b.Vrai("caméra tournée de 200° par la droite : il tourne par la droite", b.Yaw > 10f && b.Yaw < 205f, $"{b.Yaw:0}°");
        await b.Attendre(1.5f);
        b.Egal("puis il fait face", Mathf.DeltaAngle(b.Yaw, 200f), 0f, 2f);
    }

    [Essai(G, 72)]
    public static async Awaitable PivotInterrompu(Banc b)
    {
        var p = b.Joueur.GetComponent<PivotSurPlace>();
        await b.Placer(Vector3.zero);
        b.Vue.Orienter(110f, 5f);
        await b.Jusqua(() => p.EnCours, 1f); await b.Attendre(0.15f);
        b.Appuyer(Key.W);
        float t = await b.Jusqua(() => !p.EnCours, 1f);
        b.Vrai("se retourner et marcher en même temps : le pivot s'arrête, il part", t >= 0f && t < 0.1f, $"{t:0.00} s");
        await b.Attendre(0.4f);
        b.Vrai("il avance dans la direction voulue", b.Moteur.VitesseSol > 2f && Mathf.Abs(Mathf.DeltaAngle(b.Yaw, 110f)) < 5f);
        b.ToutRelacher();
        // Regarder autour : aucun pivot
        await b.Placer(Vector3.zero);
        b.ClicMilieu(true); await b.Image(2);
        b.Souris(new Vector2(1500f, 0f)); await b.Image(2);
        bool pivote = false; for (int i = 0; i < 60; i++) { await b.Image(); pivote |= p.EnCours; }
        b.Vrai("pendant « regarder autour » : aucun pivot", !pivote && b.Vue.RegardLibre);
        b.ToutRelacher();
        // Accroupi
        await b.Placer(Vector3.zero);
        await b.Taper(Key.C); await b.Attendre(0.4f);
        b.Vue.Orienter(170f, 5f);
        await b.Attendre(0.22f); await b.Film("pivot_accroupi", 16, 0.08f, 60f);
        await b.Attendre(1f);
        b.Egal("accroupi, demi-tour en deux quarts de tour", Mathf.DeltaAngle(b.Yaw, 170f), 0f, 2f);
        await b.Taper(Key.C);
    }

    [Essai(G, 73)]
    public static async Awaitable CoupDOeil(Banc b)
    {
        await b.Placer(Vector3.zero);
        var r = b.Joueur.GetComponent<Regard>();
        await b.Taper(Key.LeftAlt);
        b.Appuyer(Key.W); await b.Attendre(1.5f);
        // Il continue vers le nord pendant que la caméra passe derrière lui : on recule par rapport à la caméra
        b.Vue.Orienter(170f, 5f); b.Relacher(Key.W); b.Appuyer(Key.S);
        await b.Attendre(0.5f);
        float yaw = b.Yaw;
        b.Vrai("caméra derrière : il jette un coup d'œil", r.CoupDOeil && Mathf.Abs(r.Tete) > 40f, $"tête {r.Tete:0}°, corps {Mathf.DeltaAngle(0f, yaw):0}°");
        await b.Film("coup_doeil", 1, 0f, 150f, 3f, 1, 500);
        await b.Attendre(1.2f);
        b.Vrai("après 1 s, il regarde de nouveau devant", !r.CoupDOeil && Mathf.Abs(r.Tete) < 8f, $"tête {r.Tete:0}°");
        b.Vrai("il n'a pas changé de direction", Mathf.Abs(Mathf.DeltaAngle(b.Yaw, yaw)) < 3f, $"{Mathf.DeltaAngle(b.Yaw, yaw):0.0}°");
        b.ToutRelacher();
        await b.Taper(Key.LeftAlt);
    }

    [Essai(G, 74)]
    public static async Awaitable ViseeALArret(Banc b)
    {
        await b.Armer();
        var p = b.Joueur.GetComponent<PivotSurPlace>();
        var r = b.Joueur.GetComponent<Regard>();
        b.ClicDroit(true); await b.Attendre(1f);
        float yaw = b.Yaw;
        b.Vue.Orienter(45f, 0f); await b.Attendre(0.8f);
        b.Vrai("en visée, 45° sur le côté : les pieds restent, le torse suit", Mathf.Abs(Mathf.DeltaAngle(b.Yaw, yaw)) < 0.5f && Mathf.Abs(r.Torse - 45f) < 3f, $"corps {Mathf.DeltaAngle(yaw, b.Yaw):0}°, torse {r.Torse:0}°");
        await b.FinImage();
        var canon = b.Inventaire.EnMain.Modele;
        Vector3 vise = b.Arme.PointVise - canon.transform.position;
        b.Vrai("le canon pointe toujours la cible", Vector3.Angle(canon.transform.forward, vise) < 6f, $"{Vector3.Angle(canon.transform.forward, vise):0.0}°");
        await b.Film("visee_45", 1, 0f, 30f, 3f, 1, 500);
        b.Vue.Orienter(65f, 0f);
        bool pivote = false; for (int i = 0; i < 90; i++) { await b.Image(); pivote |= p.EnCours; }
        b.Vrai("au-delà de 60°, le corps se tourne", pivote && Mathf.Abs(Mathf.DeltaAngle(b.Yaw, 65f)) < 2f, $"corps {b.Yaw:0}°");
        b.ToutRelacher();
    }

    [Essai(G, 75)]
    public static async Awaitable Attentions(Banc b)
    {
        await b.Placer(Vector3.zero);
        var r = b.Joueur.GetComponent<Regard>();
        r.Attirer(4, new Vector3(5f, 1.5f, 0f), 1f); await b.Attendre(0.5f);
        b.Vrai("il regarde un détail sur le côté", r.Priorite == 4 && r.Tete > 30f, $"tête {r.Tete:0}°");
        b.Vrai("un danger passe devant, un détail non", r.Attirer(1, new Vector3(-5f, 1.5f, 5f), 1f) && !r.Attirer(4, Vector3.zero, 1f));
        await b.Attendre(1.1f);
        b.Vrai("puis il revient à la caméra", r.Priorite == 5);
        r.Attirer(4, new Vector3(5f, 1.5f, 0f), 1f); await b.Image(3);
        b.Souris(new Vector2(60f, 0f)); await b.Image(3);
        b.Vrai("bouger la caméra reprend la main", r.Priorite == 5);
    }
}
