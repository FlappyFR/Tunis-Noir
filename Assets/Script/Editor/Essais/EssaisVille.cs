using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>La vitre et la ville (docs/LA_RUE_REAGIT.md, partie 1).</summary>
public static class EssaisVille
{
    private const string G = "Ville";

    // La vitre avance de 0 à 1 comme sous le doigt : on note le son de la ville à chaque image
    private static async Awaitable<List<(float vitre, float presence, float hz)>> Ouvrir(Banc b, Habitacle h, int sens)
    {
        var e = h.GetComponent<EquipementVoiture>();
        var suite = new List<(float, float, float)>();
        for (float t = 0f; t < 6f; t += Time.deltaTime)
        {
            e.BougerLaVitre(-1, sens);
            await b.Image();
            suite.Add((e.VitreOuverte(-1), VitreEtVille.DuJoueur.Presence, VitreEtVille.DuJoueur.Frequence));
            if (sens > 0 ? e.VitreOuverte(-1) >= 0.999f : e.VitreOuverte(-1) <= 0.001f) break;
        }
        await b.Image(3);
        return suite;
    }

    [Essai(G, 710)]
    public static async Awaitable LaBulle(Banc b)
    {
        b.Egal("Fermée, à l'arrêt : 0,12", VitreEtVille.PresenceDe(0f, 0f), 0.12f, 0.001f);
        b.Egal("À moitié ouverte : 0,56", VitreEtVille.PresenceDe(0.5f, 0f), 0.56f, 0.001f);
        b.Egal("Ouverte : 1", VitreEtVille.PresenceDe(1f, 0f), 1f, 0.001f);
        b.Egal("Ouverte, à 40 km/h : 0,5", VitreEtVille.PresenceDe(1f, 40f), 0.5f, 0.001f);
        b.Egal("Ouverte, à 60 km/h : 0", VitreEtVille.PresenceDe(1f, 60f), 0f, 0.001f);
        HeureJeu.Regler(1, 9f);
        Climat.Imposer(1, Ciel.GrandSoleil);
        await b.Placer(SceneEssai.RueDesHabitants + new Vector3(0f, 0.2f, 2f));
        var cafe = SourceVille.Toutes.First(s => s.name == "Café");
        await b.Jusqua(() => cafe.Volume > 0.745f, 5f);
        b.Vrai("À pied, on entend le café, à pleine présence", cafe.Joue && VitreEtVille.DuJoueur.Presence == 1f && VitreEtVille.DuJoueur.Frequence > 21000f, cafe.Volume);
        float aPied = cafe.Volume;

        var (h, corps) = await EssaisVoiture.AuVolant(b, SceneEssai.RueDesHabitants + new Vector3(0f, 0.05f, -1f));
        var e = h.GetComponent<EquipementVoiture>();
        if (!e.Contact) e.TournerLaClef(1);
        await Ouvrir(b, h, -1);
        await b.Attendre(2f); // la source s'installe en fondu, en 1,5 s
        var v = VitreEtVille.DuJoueur;
        b.Egal("Fermée : une rumeur étouffée", v.Presence, 0.12f, 0.005f);
        b.Egal("Il ne reste que les graves : 700 Hz", v.Frequence, 700f, 5f);
        b.Egal("Le café baisse d'autant", cafe.Volume / aPied, 0.12f, 0.01f);
        var suite = await Ouvrir(b, h, 1);
        float saut = 0f; bool monte = true;
        for (int i = 1; i < suite.Count; i++) { saut = Mathf.Max(saut, suite[i].presence - suite[i - 1].presence); monte &= suite[i].presence >= suite[i - 1].presence - 1e-4f && suite[i].hz >= suite[i - 1].hz - 0.1f; }
        var milieu = suite.OrderBy(x => Mathf.Abs(x.vitre - 0.5f)).First();
        b.Vrai("Le son monte pendant toute l'ouverture, sans à-coup", monte && suite.Count > 20 && saut < 0.06f, $"{suite.Count} images, saut {saut:0.000}");
        b.Egal("À mi-course : la moitié de la ville", milieu.presence, 0.56f, 0.03f);
        b.Egal("Ouverte : tout", v.Presence, 1f, 0.005f);
        b.Vrai("Moins d'une minute fermée : pas de sursaut", v.Sursaut == 1f);
        EssaisVoiture.Ranger(b, h);
    }

    [Essai(G, 711)]
    public static async Awaitable SursautEtVitesse(Banc b)
    {
        HeureJeu.Regler(1, 9f);
        var (h, corps) = await EssaisVoiture.AuVolant(b, SceneEssai.RueDesHabitants + new Vector3(-20f, 0.05f, -1f));
        var e = h.GetComponent<EquipementVoiture>();
        if (!e.Contact) e.TournerLaClef(1);
        await Ouvrir(b, h, -1);
        var v = VitreEtVille.DuJoueur;
        float avant = ReglagesRue.ParDefaut.bulle;
        b.Egal("Il faut une minute", avant, 60f, 0.01f);
        ReglagesRue.ParDefaut.bulle = 1f; // la minute en une seconde
        await b.Attendre(1.3f);
        float debut = Time.time, haut = 1f, fin = -1f;
        while (Time.time - debut < 2f) { e.BougerLaVitre(-1, 1); await b.Image(); haut = Mathf.Max(haut, v.Sursaut); if (v.Sursaut > 1.001f) fin = Time.time; }
        ReglagesRue.ParDefaut.bulle = avant;
        b.Vrai("Après une minute fermée : un sursaut d'une seconde", haut is > 1.2f and < 1.5f && fin - debut is > 0.8f and < 1.2f, $"{haut:0.00} pendant {fin - debut:0.0} s");
        await Ouvrir(b, h, 1);
        // Le vent a tout pris
        var r = h.GetComponent<Rigidbody>();
        foreach (var (kmh, attendu) in new[] { (40f, 0.5f), (62f, 0f) })
        {
            float p = 0f, reel = 0f;
            for (int i = 0; i < 12; i++) { r.linearVelocity = h.transform.forward * (kmh / 3.6f); await b.Image(); }
            p = v.Presence; reel = r.linearVelocity.magnitude * 3.6f;
            b.Egal($"Vitre ouverte, à {kmh} km/h", p, VitreEtVille.PresenceDe(1f, reel), 0.05f);
            if (attendu == 0f) b.Vrai("Plus aucune voix de la rue", p < 0.001f && SourceVille.Toutes.All(s => s.Volume < 0.001f), p);
        }
        r.linearVelocity = Vector3.zero;
        EssaisVoiture.Ranger(b, h);
    }

    [Essai(G, 712)]
    public static async Awaitable LesSources(Banc b)
    {
        SourceVille S(string nom) => SourceVille.Toutes.First(s => s.name == nom);
        bool A(string nom, float heure, int jour = 2, Ciel c = Ciel.GrandSoleil, Mer m = Mer.Belle) => S(nom).Force(jour, heure, c, m) > 0f;
        await b.Image();
        b.Egal("Les huit sons sont dans la scène", SourceVille.Toutes.Select(s => s.name).Distinct().Count(), 8);
        b.Vrai("Les portées du tableau", S("Café").Portee == 20f && S("Souk").Portee == 30f && S("Balcon").Portee == 25f && S("Friture").Portee == 12f && S("Appel à la prière").Portee == 150f && S("École").Portee == 40f && S("Chantier").Portee == 60f && S("Mer").Portee == 80f);
        b.Vrai("Café : matin et soir", A("Café", 8f) && !A("Café", 15f) && A("Café", 20f) && A("Café", 0.2f));
        b.Vrai("Souk : matin et journée", A("Souk", 9f) && A("Souk", 16f) && !A("Souk", 21f));
        b.Vrai("Friture : midi et soir", A("Friture", 12.5f) && A("Friture", 20f) && !A("Friture", 16f));
        b.Vrai("École : midi et fin d'après-midi, pas le dimanche", A("École", 12.2f) && A("École", 17.2f) && !A("École", 10f) && !A("École", 12.2f, 7));
        b.Vrai("Chantier : la journée, pas sous la pluie", A("Chantier", 10f) && !A("Chantier", 20f) && !A("Chantier", 10f, 2, Ciel.Pluie));
        b.Vrai("Mer : toujours, plus forte par gros temps", A("Mer", 3f) && S("Mer").Force(2, 3f, Ciel.Couvert, Mer.Forte) > S("Mer").Force(2, 3f, Ciel.Couvert, Mer.Calme));
        int soirs = Enumerable.Range(1, 40).Count(j => A("Balcon", 21f, j));
        b.Vrai("Balcon : le soir, au hasard", soirs is > 6 and < 28 && !Enumerable.Range(1, 40).Any(j => A("Balcon", 15f, j)), $"{soirs} soirs sur 40");
        b.Vrai("Café plus fort les soirs de match", S("Café").Force(3, 20f, Ciel.GrandSoleil, Mer.Belle) > S("Café").Force(2, 20f, Ciel.GrandSoleil, Mer.Belle));
        float midi = SourceVille.Prieres(2)[1];
        b.Vrai("Appel à la prière : à l'heure, une seule fois", A("Appel à la prière", midi + 0.05f) && !A("Appel à la prière", midi - 0.05f) && !A("Appel à la prière", midi + 1f));
        // On arrive au milieu de l'appel : il n'a pas recommencé pour nous
        HeureJeu.Regler(2, midi + 0.2f);
        await b.Placer(SceneEssai.RueDesHabitants + new Vector3(30f, 0.2f, 0f));
        await b.Attendre(1f);
        var lui = S("Appel à la prière").GetComponentInChildren<AudioSource>();
        b.Vrai("On l'entend de loin, déjà commencé", lui != null && lui.isPlaying && lui.time is > 28f and < 36f, lui != null ? lui.time : -1f);
        // Beaucoup de sources : huit, les plus proches
        HeureJeu.Regler(2, 15f);
        var clip = S("Café").Son;
        var ajoutees = new List<GameObject>();
        for (int i = 0; i < 14; i++)
        {
            var o = new GameObject("Source " + i);
            o.transform.position = b.Pos + Vector3.right * (1f + i);
            o.AddComponent<SourceVille>().Regler(clip, 20f, 0.1f, null);
            ajoutees.Add(o);
        }
        await b.Attendre(0.6f);
        b.Vrai("Huit sources au maximum, les plus proches", VitreEtVille.DuJoueur.Actives == 8 && ajoutees.Take(7).All(o => o.GetComponent<SourceVille>().Joue) && ajoutees.Skip(8).All(o => !o.GetComponent<SourceVille>().Joue), VitreEtVille.DuJoueur.Actives);
        foreach (var o in ajoutees) Object.Destroy(o);
    }
}
