using System;
using UnityEngine;

/// <summary>Les zones du corps (docs/ZONES_DU_CORPS.md).</summary>
public static class EssaisZones
{
    public const float Glock = 18.49f, PorteeGlock = 48.32f, MP5 = 15.21f;
    private static TableDesZones Table => ReglagesZones.ParDefaut.table;

    private static ResultatImpact Balle(float degats, ZoneDuCorps z, bool surprise = false, int deja = 0, float gilet = 0f, bool casque = false) =>
        CalculImpact.Calculer(new DonneesImpact { degatsImpact = degats, zone = z, surprise = surprise, dejaTouchee = deja, protection = gilet, casqueArrete = casque }, Table);

    [Essai("Zones", 300)]
    public static async Awaitable Calcul(Banc b)
    {
        await b.Image();
        float A(float m) => Glock * ConversionStats.FacteurDistance(m, PorteeGlock);

        // Crâne et cœur
        foreach (var z in new[] { ZoneDuCorps.Crane, ZoneDuCorps.Visage, ZoneDuCorps.Coeur })
        {
            b.Vrai($"Glock à 10 m, {z} : mort en une balle", Balle(A(10f), z).mort);
            var loin = Balle(A(60f), z);
            b.Vrai($"Glock à 60 m, {z} : deux balles", !loin.mort && loin.sonne == 3f && Balle(A(60f), z, deja: 1).mort, loin.degats);
        }
        var mp5 = Balle(MP5, ZoneDuCorps.Crane);
        b.Egal("MP5 au crâne : 38,03 points", mp5.degats, 38.03f, 0.01f);
        b.Vrai("puis il est sonné 3 s, et la deuxième tue", !mp5.mort && mp5.sonne == 3f && Balle(MP5, ZoneDuCorps.Crane, deja: 1).mort);
        b.Vrai("MP5, cible qui n'a rien vu : mort en une balle dans la tête", Balle(MP5, ZoneDuCorps.Crane, surprise: true).mort);
        b.Vrai("mais pas au cœur", !Balle(MP5, ZoneDuCorps.Coeur, surprise: true).mort);
        // Distance jusqu'à laquelle une balle de Glock suffit
        float limite = 0f;
        for (float m = 40f; m < 100f; m += 0.1f) if (Balle(A(m), ZoneDuCorps.Crane).mort) limite = m;
        b.Egal("le Glock tue d'une balle jusqu'à 56 m", limite, 56f, 0.6f);
        b.Vrai("Glock avec silencieux (14,44) : deux balles", !Balle(14.44f, ZoneDuCorps.Coeur).mort);

        // Les autres zones
        foreach (var (z, attendu) in new[] { (ZoneDuCorps.Cou, 36.98f), (ZoneDuCorps.Foie, 23.11f), (ZoneDuCorps.Poumons, 18.49f), (ZoneDuCorps.Ventre, 16.64f), (ZoneDuCorps.Bassin, 16.64f),
                     (ZoneDuCorps.Cuisse, 11.09f), (ZoneDuCorps.Epaule, 11.09f), (ZoneDuCorps.Genou, 9.25f), (ZoneDuCorps.Bras, 7.4f), (ZoneDuCorps.Mollet, 7.4f), (ZoneDuCorps.Main, 4.62f), (ZoneDuCorps.Pied, 4.62f) })
        {
            var r = Balle(A(10f), z);
            b.Egal($"Glock à 10 m, {z}", r.degats, attendu, 0.01f);
            if (r.mort || r.sonne > 0f || r.assomme > 0f || r.ko != (z == ZoneDuCorps.Genou)) b.Vrai($"{z} : ni mort ni sonné", false);
        }

        // Saignement : temps avant 0 après une balle de Glock
        foreach (var (z, temps) in new[] { (ZoneDuCorps.Cou, 12.6f), (ZoneDuCorps.Foie, 38.4f), (ZoneDuCorps.Poumons, 81.5f), (ZoneDuCorps.Ventre, 166.7f) })
        {
            var r = Balle(Glock, z);
            b.Egal($"{z} : 0 point sans soin en (s)", (100f - r.degats) / r.saignement, temps, 0.2f);
        }
        b.Vrai("les membres s'arrêtent seuls en 20 s, la main et le pied ne saignent pas", Balle(Glock, ZoneDuCorps.Cuisse).dureeSaignement == 20f && Balle(Glock, ZoneDuCorps.Main).saignement == 0f && Balle(Glock, ZoneDuCorps.Pied).saignement == 0f);
        b.Egal("dix plaies au ventre et deux au cou : 6 points par seconde au plus", CalculImpact.Saignement(10f * 0.5f + 2f * 5f, Table), 6f, 0.001f);

        // Genou
        b.Vrai("Glock à 20 m au genou : KO", Balle(A(20f), ZoneDuCorps.Genou) is { ko: true, mort: false });
        var plomb = Balle(4f, ZoneDuCorps.Genou);
        b.Vrai("un seul plomb au genou : comme une cuisse, sans KO", !plomb.ko && plomb.zone == ZoneDuCorps.Cuisse && Mathf.Abs(plomb.degats - 2.4f) < 0.001f);

        // Gilet et casque
        b.Egal("gilet léger, Glock au cœur (40 %)", Balle(Glock, ZoneDuCorps.Coeur, gilet: 40f).degats, 27.74f, 0.01f);
        b.Vrai("le gilet empêche la mort immédiate", !Balle(Glock, ZoneDuCorps.Coeur, gilet: 40f, deja: 3).mort);
        var arretee = Balle(Glock, ZoneDuCorps.Crane, casque: true, surprise: true);
        b.Vrai("balle arrêtée par le casque : 5 points et sonné 1,5 s", !arretee.mort && arretee.degats == 5f && arretee.sonne == 1.5f && arretee.arreteeParLeCasque);

        // Lames, chocs, caoutchouc, feu
        ResultatImpact Coup(TypeDeDegats t, ZoneDuCorps z, float d, bool surprise = false, float casque = 0f) =>
            CalculImpact.Calculer(new DonneesImpact { degatsImpact = d, zone = z, type = t, surprise = surprise, diviseurCasque = casque }, Table);
        b.Vrai("lame au cou, cible surprise : mort", Coup(TypeDeDegats.Lame, ZoneDuCorps.Cou, 20f, true).mort);
        b.Vrai("lame au cou, cible prévenue : × 2", Coup(TypeDeDegats.Lame, ZoneDuCorps.Cou, 20f) is { mort: false, degats: 40f });
        b.Vrai("crosse au crâne : × 2, assommé 20 s, jamais mort", Coup(TypeDeDegats.Choc, ZoneDuCorps.Crane, 60f, true) is { mort: false, degats: 120f, assomme: 20f, jamaisMortel: true, saignement: 0f });
        b.Vrai("casque de moto : crosse divisée par 2", Coup(TypeDeDegats.Choc, ZoneDuCorps.Crane, 20f, casque: 2f).degats == 20f);
        b.Vrai("caoutchouc au cœur : assommé 20 s, jamais mort", Coup(TypeDeDegats.BalleCaoutchouc, ZoneDuCorps.Coeur, 30f, true) is { mort: false, assomme: 20f, jamaisMortel: true });
        b.Vrai("explosion : tout le corps", Coup(TypeDeDegats.Explosion, ZoneDuCorps.Crane, 55f) is { mort: false, degats: 55f });
        b.Vrai("valeur invalide : rien", Balle(float.NaN, ZoneDuCorps.Crane) is { mort: false, degats: 0f });

        // Plombs d'un même tir
        var plombs = new (ZoneDuCorps, float)[] { (ZoneDuCorps.Bras, 6f), (ZoneDuCorps.Poumons, 6f), (ZoneDuCorps.Coeur, 6f), (ZoneDuCorps.Poumons, 6f), (ZoneDuCorps.Coeur, 6f), (ZoneDuCorps.Coeur, 6f) };
        var sommes = new (ZoneDuCorps zone, float degats)[8];
        int n = CalculImpact.Additionner(plombs, sommes);
        b.Vrai("trois plombs au cœur : 18 points, donc mort", n == 3 && sommes[0].zone == ZoneDuCorps.Coeur && sommes[0].degats == 18f && Balle(sommes[0].degats, sommes[0].zone).mort, $"{n} zones, {sommes[0].zone} {sommes[0].degats}");
        b.Vrai("deux aux poumons : 12 points", sommes[1].zone == ZoneDuCorps.Poumons && sommes[1].degats == 12f);
    }
}
