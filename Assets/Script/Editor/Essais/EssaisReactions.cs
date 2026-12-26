using System.Collections.Generic;
using UnityEngine;

/// <summary>Personne ne tombe pareil (docs/REACTIONS_AUX_BALLES.md) : calcul, adrénaline, délai, pas, chutes, suite.</summary>
public static class EssaisReactions
{
    private const string G = "Reactions";
    private static TableDesReactions T => ReglagesReactions.ParDefaut.table;
    private const float Glock = 18.49f;

    [Essai(G, 340)]
    public static async Awaitable CinqPersonnes(Banc b)
    {
        // Le tableau du document : une balle de Glock dans le ventre
        foreach (var (nom, p, adrenaline, secousse, delai, reaction) in new[]
        {
            ("Jeune guetteur surpris", new ProfilCorps(0.2f, 0.3f, 58f), 0f, 28.4f, 0f, Reaction.Tombe),
            ("Passant qui a entendu un tir", new ProfilCorps(0.4f, 0.5f, 72f), 20f, 18.8f, 0.42f, Reaction.Vacille),
            ("Garde en plein combat", new ProfilCorps(0.5f, 0.6f, 90f), 50f, 12.4f, 1.125f, Reaction.Recule),
            ("Docker en pleine bagarre", new ProfilCorps(0.6f, 0.9f, 95f), 70f, 9.4f, 1.68f, Reaction.Encaisse),
            ("Chef au milieu d'une fusillade", new ProfilCorps(0.9f, 0.6f, 80f), 90f, 9.5f, 2.565f, Reaction.Encaisse),
        })
        {
            var r = CalculReaction.Calculer(p, ZoneDuCorps.Ventre, Glock, adrenaline, 0f, T);
            b.Egal(nom + " : secousse", r.secousse, secousse, secousse * 0.01f);
            b.Egal(nom + " : délai", r.delai, delai, Mathf.Max(0.001f, delai * 0.01f));
            b.Egal(nom + " : réaction", r.reaction, reaction);
        }

        // Surpris : aucun délai, où que ce soit
        bool zero = true;
        foreach (ZoneDuCorps z in System.Enum.GetValues(typeof(ZoneDuCorps)))
            for (float c = 0f; c <= 1f; c += 0.1f) zero &= CalculReaction.Calculer(new ProfilCorps(c, c, 75f), z, 30f, 0f, 0f, T).delai == 0f;
        b.Vrai("Une cible surprise a toujours un délai de 0", zero);

        // Le chef, trois balles au ventre à la suite
        var chef = new ProfilCorps(0.9f, 0.6f, 80f);
        float a = 90f, douleur = 0f, pris = 0f;
        foreach (float attendu in new[] { 2.6f, 2.3f, 0.2f })
        {
            var r = CalculReaction.Calculer(chef, ZoneDuCorps.Ventre, Glock, a, douleur, T, 1f, pris);
            b.Egal("Le chef, délai de cette balle", r.delai, attendu, 0.1f);
            a = Mathf.Min(100f, a + 25f);
            douleur += r.douleurEnPlus;
            pris += r.delai;
        }

        // Aucune limite dépassée, quels que soient la personne, la zone et le moment
        float plusLong = 0f, plusLongEnTout = 0f, chuteLente = 0f;
        for (int i = 0; i < 3000; i++)
        {
            var p = new ProfilCorps(Random.value, Random.value, Random.Range(45f, 120f));
            float total = 0f, mal = 0f, adr = Random.Range(0f, 100f);
            for (int k = 0; k < 6; k++)
            {
                var r = CalculReaction.Calculer(p, (ZoneDuCorps)Random.Range(1, 17), Random.Range(2f, 60f), adr, mal, T, Random.Range(0.85f, 1.15f), total);
                total += r.delaiDuCri;
                plusLong = Mathf.Max(plusLong, r.delaiDuCri);
                if (r.reaction == Reaction.Tombe) chuteLente = Mathf.Max(chuteLente, r.delai);
                mal = Mathf.Min(100f, mal + r.douleurEnPlus);
                adr = Mathf.Min(100f, adr + 25f);
            }
            plusLongEnTout = Mathf.Max(plusLongEnTout, total);
        }
        b.Vrai("Aucun délai de plus de 3 s", plusLong <= 3f && plusLong > 2f, plusLong);
        b.Vrai("Jamais plus de 5 s en tout", plusLongEnTout <= 5.001f, plusLongEnTout);
        b.Vrai("Quand il doit tomber, ses jambes cèdent en 0,5 s au plus", chuteLente <= 0.5f, chuteLente);
        b.Vrai("Au-delà de 60 de douleur, plus aucun délai", CalculReaction.Calculer(chef, ZoneDuCorps.Ventre, Glock, 100f, 61f, T).delai == 0f);
        var genou = CalculReaction.Calculer(chef, ZoneDuCorps.Genou, Glock, 100f, 0f, T);
        b.Vrai("Genou à 100 d'adrénaline : la jambe lâche tout de suite, le cri attend", genou.delai == 0f && genou.reaction == Reaction.Tombe && genou.delaiDuCri > 1f, genou.delaiDuCri);

        // Dix personnes de la rue touchées au hasard : le bon dosage
        var compte = new Dictionary<Reaction, int>();
        var zones = new[] { ZoneDuCorps.Poumons, ZoneDuCorps.Ventre, ZoneDuCorps.Ventre, ZoneDuCorps.Poumons, ZoneDuCorps.Bras, ZoneDuCorps.Bassin, ZoneDuCorps.Cuisse, ZoneDuCorps.Epaule, ZoneDuCorps.Mollet, ZoneDuCorps.Main };
        var o = new GameObject("Fiche");
        var f = o.AddComponent<FichePNJ>();
        for (int i = 0; i < 4000; i++)
        {
            f.NombrePersonnel = i + 1;
            var r = CalculReaction.Calculer(ProfilCorps.De(f), zones[i % zones.Length], Glock, (i / 7 % 4) * 25f, 0f, T, Random.Range(0.85f, 1.15f)).reaction;
            compte[r] = compte.TryGetValue(r, out int n) ? n + 1 : 1;
        }
        Object.Destroy(o);
        float Part(Reaction r) => (compte.TryGetValue(r, out int n) ? n : 0) / 400f;
        b.Note($"sur dix personnes : {Part(Reaction.Encaisse):0.0} encaissent, {Part(Reaction.Recule):0.0} reculent, {Part(Reaction.Vacille):0.0} vacillent, {Part(Reaction.Tombe):0.0} tombent");
        await b.Image();
    }

    [Essai(G, 341)]
    public static async Awaitable MonteeDAdrenaline(Banc b)
    {
        GensDEssai.Vider();
        await b.Placer(GensDEssai.PlaceDuTireur);
        var e = GensDEssai.Blessable(GensDEssai.Place);
        var ami = GensDEssai.Blessable(GensDEssai.Place + Vector3.right * 3f, nom: "Ami");
        var autre = GensDEssai.Blessable(GensDEssai.Place + Vector3.right * 6f, nom: "Autre");
        e.GetComponent<FichePNJ>().Bande = ami.GetComponent<FichePNJ>().Bande = 3;
        await b.Image(2);
        var a = e.GetComponent<Adrenaline>();
        b.Vrai("Il ne se doute de rien : 0", a.Valeur == 0f && a.Douleur == 0f);
        Adrenaline.Tirer(GensDEssai.PlaceDuTireur, 150f, b.Arme.gameObject);
        b.Egal("Il entend un coup de feu : + 20", a.Valeur, 20f, 0.01f);
        Adrenaline.Tirer(GensDEssai.PlaceDuTireur, 150f, b.Arme.gameObject);
        b.Egal("La rafale ne compte qu'une fois", a.Valeur, 20f, 0.01f);
        Adrenaline.Tirer(GensDEssai.PlaceDuTireur, 5f, b.Arme.gameObject);
        a.EntrerDansLeCombat();
        b.Egal("Il entre dans le combat : + 30", a.Valeur, 50f, 0.01f);
        autre.Sante.Tuer();
        await b.Image(2);
        b.Egal("Un inconnu tombe à côté : rien", a.Valeur, 50f, 0.01f);
        ami.Sante.Tuer();
        await b.Image(2);
        b.Egal("Quelqu'un de sa bande tombe : + 15", a.Valeur, 65f, 0.01f);
        a.EtreTouche(20.3f);
        b.Vrai("Il est touché : + 25, et la douleur monte", a.Valeur == 90f && Mathf.Abs(a.Douleur - 20.3f) < 0.01f);
        a.EtreTouche(0f);
        b.Vrai("Jamais plus de 100", a.Valeur == 100f);
        a.DelaiPris = 4f;
        float d = a.Douleur;
        a.Avancer(4f, 5f);
        b.Vrai("Avant 10 s de calme elle ne baisse pas, la douleur si", a.Valeur == 100f && Mathf.Abs(d - 4f - a.Douleur) < 0.01f);
        a.Avancer(4f, 11f);
        b.Egal("Après 10 s sans danger : - 5 par seconde", a.Valeur, 80f, 0.01f);
        a.Avancer(20f, 11f);
        b.Vrai("À 0, ce combat est oublié", a.Valeur == 0f && a.DelaiPris == 0f);
        GensDEssai.Vider();
    }
}
