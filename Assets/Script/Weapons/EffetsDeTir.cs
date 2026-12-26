using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Effets communs à toutes les armes : flamme et fumée à la bouche du canon, impacts, douilles et chargeurs qui tombent.
/// Un nombre limité d'objets est réutilisé, quel que soit le nombre de tirs.
/// </summary>
public static class EffetsDeTir
{
    private const int DouillesMax = 30, ChargeursMax = 4;

    private static ParticleSystem flammes, fumee, poussiere, eclats;
    private static readonly List<Rigidbody> douilles = new List<Rigidbody>(), objets = new List<Rigidbody>();
    private static int prochaineDouille, prochainObjet;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        flammes = fumee = poussiere = eclats = null;
        douilles.Clear();
        objets.Clear();
        prochaineDouille = prochainObjet = 0;
        ImpactSurDecor = null;
    }

    /// <summary>Une balle vient de frapper le décor ici.</summary>
    public static event System.Action<Vector3> ImpactSurDecor;

    /// <summary>Flamme très brève à la bouche du canon, puis un filet de fumée.</summary>
    public static void Flamme(Vector3 position, Vector3 direction, Vector3 vitesse)
    {
        if (flammes == null) flammes = Creer("Flammes de tir", "Fire", 60, 1.6f);
        if (fumee == null) fumee = Creer("Fumée de tir", "Smoke", 120, 3.2f);
        var p = new ParticleSystem.EmitParams();
        for (int i = 0; i < 3; i++)
        {
            p.position = position + direction * (0.02f + 0.035f * i);
            p.velocity = vitesse + direction * 1.5f;
            p.startLifetime = Random.Range(0.025f, 0.05f);
            p.startSize = Random.Range(0.055f, 0.085f) * (1f - 0.22f * i);
            p.rotation = Random.Range(0f, 360f);
            p.startColor = new Color(1f, 0.85f, 0.6f, 0.9f);
            flammes.Emit(p, 1);
        }
        for (int i = 0; i < 4; i++)
        {
            p.position = position + direction * (0.04f + 0.05f * i);
            p.velocity = vitesse * 0.5f + direction * Random.Range(0.4f, 1.6f) + Random.insideUnitSphere * 0.12f + Vector3.up * 0.15f;
            p.startLifetime = Random.Range(0.35f, 0.8f);
            p.startSize = Random.Range(0.05f, 0.1f);
            p.rotation = Random.Range(0f, 360f);
            p.startColor = new Color(0.75f, 0.75f, 0.75f, Random.Range(0.10f, 0.2f));
            fumee.Emit(p, 1);
        }
    }

    /// <summary>Une balle frappe un décor : étincelles, poussière et éclats selon la matière, bruit sec et parfois un ricochet.</summary>
    public static void Impact(Vector3 point, Vector3 normale, Vector3 direction, MatiereTouchee matiere)
    {
        ImpactSurDecor?.Invoke(point);
        BruitDImpact(point, normale, direction, matiere);
        if (matiere == MatiereTouchee.Verre) return; // le verre a ses propres éclats
        if (matiere == MatiereTouchee.Metal)
        {
            VehicleFx.Sparks(point + normale * 0.01f, normale, Vector3.zero, 9f, Random.Range(5, 10));
            return;
        }
        if (poussiere == null) poussiere = Creer("Impacts de balles", "Dust", 150, 3f);
        if (eclats == null)
        {
            eclats = Creer("Éclats de balles", "Dust", 200, 1f);
            var main = eclats.main;
            main.gravityModifier = 1f;
        }
        Color teinte = matiere == MatiereTouchee.Terre ? new Color(0.36f, 0.27f, 0.18f)
            : matiere == MatiereTouchee.Bois ? new Color(0.62f, 0.50f, 0.35f) : new Color(0.6f, 0.57f, 0.52f);
        // Le bois fait surtout des éclats, le béton et la terre beaucoup de poussière
        int bouffees = matiere == MatiereTouchee.Bois ? 2 : 6, morceaux = matiere == MatiereTouchee.Bois ? 5 : 9;
        var p = new ParticleSystem.EmitParams();
        for (int i = 0; i < bouffees; i++)
        {
            p.position = point + normale * 0.02f;
            p.velocity = normale * Random.Range(0.5f, 2.4f) + Random.insideUnitSphere * 0.5f;
            p.startLifetime = Random.Range(0.3f, 0.8f);
            p.startSize = Random.Range(0.06f, 0.16f);
            p.rotation = Random.Range(0f, 360f);
            p.startColor = Nuance(teinte, Random.Range(0.35f, 0.6f));
            poussiere.Emit(p, 1);
        }
        for (int i = 0; i < morceaux; i++)
        {
            p.position = point + normale * 0.01f;
            p.velocity = normale * Random.Range(1f, 4f) + Random.insideUnitSphere * 1.6f;
            p.startLifetime = Random.Range(0.25f, 0.6f);
            p.startSize = Random.Range(0.008f, 0.022f);
            p.rotation = Random.Range(0f, 360f);
            p.startColor = Nuance(teinte * 0.8f, 1f);
            eclats.Emit(p, 1);
        }
    }

    private static Color Nuance(Color c, float opacite)
    {
        float n = Random.Range(0.85f, 1.05f);
        return new Color(c.r * n, c.g * n, c.b * n, opacite);
    }

    private static void BruitDImpact(Vector3 point, Vector3 normale, Vector3 direction, MatiereTouchee matiere)
    {
        var reglages = ReglagesTir.ParDefaut;
        bool dur = matiere == MatiereTouchee.Pierre || matiere == MatiereTouchee.Metal;
        SonsDuJeu.Jouer(reglages.sonImpact, point, 3f, 50f, dur ? 1f : 0.55f);
        if (!dur) return;
        // Plus la balle arrive en biais, plus elle a de chances de rebondir en sifflant
        float biais = Mathf.InverseLerp(35f, 75f, Vector3.Angle(-direction, normale));
        if (Random.value < Mathf.Lerp(reglages.chanceDeRicochet.x, reglages.chanceDeRicochet.y, biais))
            SonsDuJeu.Jouer(reglages.sonRicochet, point, 5f, 80f);
    }

    /// <summary>Une douille est éjectée ; elle rebondit au sol et y reste un moment.</summary>
    public static void Douille(GameObject modele, Vector3 position, Quaternion rotation, Vector3 vitesse, SonVarie son)
    {
        var corps = Prendre(douilles, ref prochaineDouille, DouillesMax, modele, "Douille");
        Lancer(corps, position, rotation, vitesse, 25f, 0.008f);
        if (corps.TryGetComponent<DouilleAuSol>(out var auSol)) auSol.Relancer(son);
    }

    /// <summary>Un objet (chargeur vide) tombe de l'arme.</summary>
    public static void LaisserTomber(GameObject modele, Vector3 position, Quaternion rotation, Vector3 vitesse)
    {
        var corps = Prendre(objets, ref prochainObjet, ChargeursMax, modele, "Chargeur");
        Lancer(corps, position, rotation, vitesse, 3f, 0.1f);
    }

    private static void Lancer(Rigidbody corps, Vector3 position, Quaternion rotation, Vector3 vitesse, float tours, float masse)
    {
        corps.gameObject.SetActive(true);
        corps.mass = masse;
        corps.transform.SetPositionAndRotation(position, rotation);
        corps.position = position;
        corps.rotation = rotation;
        corps.linearVelocity = vitesse;
        corps.angularVelocity = Random.insideUnitSphere * tours;
        corps.WakeUp();
    }

    private static Rigidbody Prendre(List<Rigidbody> reserve, ref int prochain, int maximum, GameObject modele, string nom)
    {
        // Le modèle d'une autre arme a peut-être servi avant : on en refait un quand il est différent
        if (reserve.Count >= maximum || (prochain < reserve.Count && reserve[prochain] == null))
        {
            prochain %= reserve.Count;
            var ancien = reserve[prochain];
            if (ancien != null && ancien.name == nom + " " + modele.name) return reserve[prochain++];
            if (ancien != null) Object.Destroy(ancien.gameObject);
            reserve[prochain] = Fabriquer(modele, nom);
            return reserve[prochain++];
        }
        reserve.Add(Fabriquer(modele, nom));
        prochain = reserve.Count % maximum;
        return reserve[reserve.Count - 1];
    }

    private static Rigidbody Fabriquer(GameObject modele, string nom)
    {
        var copie = Object.Instantiate(modele);
        copie.name = nom + " " + modele.name;
        copie.transform.localScale = modele.transform.lossyScale;
        copie.layer = 2; // Ignore Raycast : ni les balles ni la caméra ne s'y arrêtent
        foreach (Transform t in copie.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 2;
        var filtre = copie.GetComponentInChildren<MeshFilter>();
        if (copie.GetComponentInChildren<Collider>() == null && filtre != null && filtre.sharedMesh != null)
        {
            var boite = filtre.gameObject.AddComponent<BoxCollider>();
            boite.center = filtre.sharedMesh.bounds.center;
            boite.size = filtre.sharedMesh.bounds.size;
        }
        if (!copie.TryGetComponent<Rigidbody>(out var corps)) corps = copie.AddComponent<Rigidbody>();
        corps.interpolation = RigidbodyInterpolation.Interpolate;
        corps.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        corps.maxAngularVelocity = 40f;
        if (nom == "Douille") copie.AddComponent<DouilleAuSol>();
        return corps;
    }

    private static ParticleSystem Creer(string nom, string materiau, int maximum, float grossissement)
    {
        var ps = new GameObject(nom).AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = maximum;
        var emission = ps.emission;
        emission.enabled = false;
        var forme = ps.shape;
        forme.enabled = false;
        VehicleFx.UsePuffs(ps);
        var couleur = ps.colorOverLifetime;
        couleur.enabled = true;
        couleur.color = VehicleFx.MakeGradient(new[] { (Color.white, 0f), (Color.white, 1f) }, new[] { (1f, 0f), (0.6f, 0.35f), (0f, 1f) });
        var taille = ps.sizeOverLifetime;
        taille.enabled = true;
        taille.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, grossissement));
        var frein = ps.limitVelocityOverLifetime;
        frein.enabled = true;
        frein.dampen = 0f;
        frein.drag = 3f;
        var rendu = ps.GetComponent<ParticleSystemRenderer>();
        rendu.sharedMaterial = VehicleFx.LoadMaterial(materiau);
        rendu.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        ps.Play();
        return ps;
    }
}
