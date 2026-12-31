using System;
using UnityEngine;

/// <summary>Essais de docs/CIEL.md. Les calculs d'abord, puis ce qu'on voit.</summary>
public static partial class EssaisDuCiel
{
    private static readonly Vector3 Toit = new Vector3(-22f, 0.05f, 0f);
    private static float Decimal(int h, int m) => h + m / 60f;

    [Essai("CielAstres", 1500)]
    public static async Awaitable SaisonsLuneEtEtoiles(Banc b)
    {
        await b.Image();
        string fautes = "";
        foreach (var (nom, jour, lever, coucher, midi) in new[] { ("hiver", 15, Decimal(7, 22), Decimal(17, 16), 32f), ("printemps", 105, Decimal(5, 46), Decimal(18, 52), 63f), ("été", 196, Decimal(5, 6), Decimal(19, 32), 75f), ("automne", 288, Decimal(6, 44), Decimal(17, 54), 44f) })
        {
            var (l, c) = Astres.LeverEtCoucher(jour); double h = Astres.Place(Astres.Midi, jour).hauteur;
            if (Math.Abs(l - lever) > 2.1 / 60 || Math.Abs(c - coucher) > 2.1 / 60 || Math.Abs(h - midi) > 1.0) fautes += $"{nom} : lever {l:0.00} pour {lever:0.00}, coucher {c:0.00} pour {coucher:0.00}, midi {h:0.0} pour {midi} ; ";
        }
        b.Vrai("lever, coucher et hauteur à midi des quatre saisons, à 2 min et 1° près", fautes == "", fautes);

        // Orion : la ceinture (Alnilam). Le Scorpion : Antarès
        var o = Astres.Placer(84.05, -1.2, Astres.AngleDuCiel(22, 15)); b.Vrai("en hiver, à 22 h, Orion est plein sud", Math.Abs(Mathf.DeltaAngle((float)o.azimut, 180f)) < 15f && o.hauteur > 45, $"azimut {o.azimut:0}, hauteur {o.hauteur:0}");
        var a = Astres.Placer(247.35, -26.43, Astres.AngleDuCiel(22, 196)); b.Vrai("en été, c'est le Scorpion, bas au sud", Math.Abs(Mathf.DeltaAngle((float)a.azimut, 180f)) < 20f && a.hauteur is > 15 and < 32, $"azimut {a.azimut:0}, hauteur {a.hauteur:0}");
        float pire = 0f; for (float h = 18f; h < 30f; h += 0.5f) { var p = Astres.Placer(37.95, 89.26, Astres.AngleDuCiel(h % 24f, 15)); pire = Mathf.Max(pire, Mathf.Abs((float)p.hauteur - 36.8f)); } b.Vrai("l'étoile Polaire ne bouge pas de la nuit, à 37°", pire < 1f, pire);
        // Le dessin et le calcul disent la même chose
        var t = Etoiles.Tour(22, 15, 0f); float al = 84.05f * Mathf.Deg2Rad, de = -1.2f * Mathf.Deg2Rad; Vector3 v = t.MultiplyVector(new Vector3(Mathf.Cos(de) * Mathf.Cos(al), Mathf.Cos(de) * Mathf.Sin(al), Mathf.Sin(de))), w = -(Quaternion.Euler((float)o.hauteur, (float)o.azimut + 180f, 0f) * Vector3.forward);
        b.Vrai("l'étoile dessinée est là où le calcul la met", Vector3.Angle(v, w) < 0.2f, Vector3.Angle(v, w));

        fautes = "";
        foreach (int jour in new[] { 15, 105, 196, 288 }) { double c = Astres.LeverEtCoucher(jour).coucher, l = 0; for (double h = c - 2; h < c + 2; h += 0.01) if (Astres.Lune(h, jour, Astres.Lunaison / 2).hauteur > -0.83) { l = h; break; } if (Math.Abs(l - c) > 0.5) fautes += $"jour {jour} : lune {l:0.00}, soleil {c:0.00} ; "; }
        b.Vrai("la pleine lune se lève quand le soleil se couche, à 30 min près", fautes == "", fautes);
        double hiver = 0, ete = 0; for (double h = 18; h < 30; h += 0.05) { hiver = Math.Max(hiver, Astres.Lune(h, 15, Astres.Lunaison / 2).hauteur); ete = Math.Max(ete, Astres.Lune(h, 196, Astres.Lunaison / 2).hauteur); }
        b.Vrai("la pleine lune d'hiver passe à 74°, celle d'été à 32°", Math.Abs(hiver - 74) < 3 && Math.Abs(ete - 32) < 3, $"{hiver:0} et {ete:0}");
        b.Vrai("part éclairée : 0, 10, 50, 100, 50 %", Math.Abs(Astres.PartEclairee(0)) < 0.01 && Math.Abs(Astres.PartEclairee(3) - 0.10) < 0.02 && Math.Abs(Astres.PartEclairee(7.4) - 0.5) < 0.02 && Astres.PartEclairee(14.75) > 0.999 && Math.Abs(Astres.PartEclairee(22.1) - 0.5) < 0.02);
        b.Vrai("nouvelle ou couchée, la lune n'éclaire pas ; pleine et haute, 0,05", Astres.ClairDeLune(-30f, 40f, 0) < 0.0001f && Astres.ClairDeLune(-30f, -5f, 14.75) == 0f && Mathf.Abs(Astres.ClairDeLune(-30f, 40f, 14.75) - 0.05f) < 0.0005f);

        // D'une saison à l'autre, par le chemin le plus court
        var cal = new CalendrierMeteo(new CalendrierMeteo.Regles(), new CalendrierMeteo.Donnees { depart = Saison.Automne, saison = Saison.Hiver }); cal.D.passages.Add(new CalendrierMeteo.Passage { debut = 0d, vers = Saison.Hiver, raison = "essai" });
        double[] jours = new double[4]; jours[(int)Saison.Hiver] = 15; jours[(int)Saison.Printemps] = 105; jours[(int)Saison.Ete] = 196; jours[(int)Saison.Automne] = 288; bool court = true;
        for (double h = 0; h <= 48; h += 2) { double j = (cal.Glisser(h, jours, 365d) % 365d + 365d) % 365d; if (j is > 16 and < 287) court = false; }
        b.Vrai("de l'automne à l'hiver, le jour caché passe par 365, pas par l'été", court);
        b.Vrai("la brume monte à 1,2° à 10 km, 48° à 250 m, 80° à 150 m", Mathf.Abs(HorizonCiel.HauteurDuVoile(10000f) - 1.2f) < 0.01f && HorizonCiel.HauteurDuVoile(250f) == 48f && HorizonCiel.HauteurDuVoile(150f) == 80f);
    }

    // ------------------------------------------------------------------
    // Les photos : un appareil au-dessus des toits, grand angle, qui voit le ciel et la rue
    // ------------------------------------------------------------------

    internal static async Awaitable Viser(Banc b, float cap, float monte)
    {
        await b.Placer(SceneEssai.RueDesHabitants + Toit, cap); await b.Image(2);
    }
    /// <summary>Le joueur regarde de ce côté : l'horizon prend la couleur de là-bas, comme en jeu.</summary>
    internal static async Awaitable Photo(Banc b, float cap, float monte = 18f, float champ = 75f, float haut = 9f) { await b.Placer(SceneEssai.RueDesHabitants + Toit, cap); await b.Image(3); ExpositionJeu.Actif = true; await b.Attendre(0.7f); Vector3 p = SceneEssai.RueDesHabitants + new Vector3(-22f, haut, 0f); b.PhotoMonde(p, p + Quaternion.Euler(-monte, cap, 0f) * Vector3.forward * 10f, champ, true); }
    internal static float CapDuSoleil { get { Vector3 v = JourEtNuit.DeLaScene.VersLeSoleil; return Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg; } }

    [Essai("PhotosCielTemps", 1501)]
    public static async Awaitable DouzeTemps(Banc b)
    {
        await b.Placer(SceneEssai.RueDesHabitants + Toit, 90f); b.OuvrirPlanche(640, 360, 4, 3);
        try
        {
            foreach (var c in new[] { Ciel.GrandSoleil, Ciel.Nuageux, Ciel.Couvert, Ciel.Brume, Ciel.PluieFine, Ciel.Pluie, Ciel.Orage, Ciel.Deluge, Ciel.VentFort, Ciel.VentDeSable, Ciel.Canicule, Ciel.Neige })
            { EssaisCiel.Mettre(c, c == Ciel.Neige ? 23f : 17f); await b.Image(2); await Photo(b, CapDuSoleil + (c == Ciel.Neige ? 180f : 55f)); }
            b.FermerPlanche("ciel_12_temps");
        }
        finally { CouchesCiel.Toutes(); ExpositionJeu.Actif = false; EssaisCiel.Rendre(); }
        await b.Image(2); b.Vrai("la planche des douze temps est faite", true);
    }

    [Essai("PhotosCielJour", 1502)]
    public static async Awaitable HuitHeures(Banc b)
    {
        await b.Placer(SceneEssai.RueDesHabitants + Toit, 90f); b.OuvrirPlanche(640, 360, 4, 2);
        try { for (int i = 0; i < 8; i++) { EssaisCiel.Mettre(Ciel.Nuageux, (i * 3f + 5f) % 24f); await b.Image(2); await Photo(b, CapDuSoleil + 40f); } b.FermerPlanche("ciel_8_heures"); }
        finally { CouchesCiel.Toutes(); ExpositionJeu.Actif = false; EssaisCiel.Rendre(); }
        await b.Image(2); b.Vrai("la planche des huit heures est faite", true);
    }

    [Essai("PhotosCielSoir", 1503)]
    public static async Awaitable LeCouchant(Banc b)
    {
        await b.Placer(SceneEssai.RueDesHabitants + Toit, 90f); b.OuvrirPlanche(640, 360, 4, 3);
        CouchesCiel.Nuages = false;
        try
        {
            // Face au soleil, puis dos au soleil, puis droit en l'air
            foreach (float h in new[] { 18f, 19.35f, 19.75f, 20.1f }) { EssaisCiel.Mettre(Ciel.GrandSoleil, h); await b.Image(2); await Photo(b, CapDuSoleil, 14f); }
            foreach (float h in new[] { 18f, 19.35f, 19.75f, 20.1f }) { EssaisCiel.Mettre(Ciel.GrandSoleil, h); await b.Image(2); await Photo(b, CapDuSoleil + 180f, 14f); }
            foreach (float h in new[] { 12.3f, 19.35f, 19.75f, 23f }) { EssaisCiel.Mettre(Ciel.GrandSoleil, h); await b.Image(2); await Photo(b, CapDuSoleil + 90f, 55f); }
            b.FermerPlanche("ciel_soir");
        }
        finally { CouchesCiel.Toutes(); ExpositionJeu.Actif = false; EssaisCiel.Rendre(); }
        await b.Image(2); b.Vrai("la planche du soir est faite", true);
    }
}
