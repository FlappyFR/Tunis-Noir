using System;

/// <summary>Endroit touché par une balle. Le cœur, le foie et le genou sont trouvés par Organes, les autres par la forme du corps.</summary>
public enum ZoneDuCorps
{
    Aucune, Crane, Visage, Coeur, Cou, Foie, Poumons, Ventre, Bassin, Cuisse, Epaule, Genou, Bras, AvantBras, Mollet, Main, Pied,
}

/// <summary>Ce qui blesse.</summary>
public enum TypeDeDegats { Balle, Lame, Choc, BalleCaoutchouc, Feu, Explosion }

/// <summary>Famille de l'arme face à un casque ou à un gilet.</summary>
public enum Penetration
{
    /// <summary>Arme de poing, mitraillette, fusil à pompe.</summary>
    Faible,
    /// <summary>Fusil d'assaut, Draco, ARP.</summary>
    Assaut,
    /// <summary>Tactique, précision, arme lourde.</summary>
    Forte,
    /// <summary>Lame ou arme de choc.</summary>
    Main,
}

/// <summary>Une ligne du tableau des zones (docs/ZONES_DU_CORPS.md, partie 1).</summary>
[Serializable]
public struct LigneDeZone
{
    public ZoneDuCorps zone;
    /// <summary>Les dégâts à l'impact sont multipliés par cette valeur.</summary>
    public float degats;
    /// <summary>Points de vie perdus par seconde.</summary>
    public float saignement;
    /// <summary>Le saignement s'arrête seul après ce temps, en secondes. 0 = jusqu'aux soins.</summary>
    public float duree;

    public LigneDeZone(ZoneDuCorps zone, float degats, float saignement, float duree) =>
        (this.zone, this.degats, this.saignement, this.duree) = (zone, degats, saignement, duree);
}

/// <summary>Toutes les valeurs dont le calcul a besoin. ReglagesZones les garde, les tests s'en servent directement.</summary>
[Serializable]
public class TableDesZones
{
    public LigneDeZone[] zones =
    {
        new LigneDeZone(ZoneDuCorps.Crane, 2.5f, 0f, 0f), new LigneDeZone(ZoneDuCorps.Visage, 2.5f, 0f, 0f), new LigneDeZone(ZoneDuCorps.Coeur, 2.5f, 0f, 0f),
        new LigneDeZone(ZoneDuCorps.Cou, 2f, 5f, 0f), new LigneDeZone(ZoneDuCorps.Foie, 1.25f, 2f, 0f), new LigneDeZone(ZoneDuCorps.Poumons, 1f, 1f, 0f),
        new LigneDeZone(ZoneDuCorps.Ventre, 0.9f, 0.5f, 0f), new LigneDeZone(ZoneDuCorps.Bassin, 0.9f, 0.5f, 0f),
        new LigneDeZone(ZoneDuCorps.Cuisse, 0.6f, 0.5f, 20f), new LigneDeZone(ZoneDuCorps.Epaule, 0.6f, 0.2f, 20f), new LigneDeZone(ZoneDuCorps.Genou, 0.5f, 0.2f, 20f),
        new LigneDeZone(ZoneDuCorps.Bras, 0.4f, 0.2f, 20f), new LigneDeZone(ZoneDuCorps.AvantBras, 0.4f, 0.2f, 20f), new LigneDeZone(ZoneDuCorps.Mollet, 0.4f, 0.2f, 20f),
        new LigneDeZone(ZoneDuCorps.Main, 0.25f, 0f, 0f), new LigneDeZone(ZoneDuCorps.Pied, 0.25f, 0f, 0f),
    };

    /// <summary>Points à l'impact à partir desquels une seule balle tue, au crâne ou au cœur.</summary>
    public float seuilMortel = 17f;
    /// <summary>Points à l'impact à partir desquels le genou met KO.</summary>
    public float seuilGenou = 12f;
    /// <summary>Points à l'impact à partir desquels une balle traverse un bras.</summary>
    public float seuilTraverse = 40f;
    /// <summary>Points à l'impact à partir desquels une balle au bras ou à l'épaule fait lâcher l'arme.</summary>
    public float seuilLacher = 17f;
    /// <summary>Durée où il est sonné par une première balle trop faible, par une balle arrêtée par le casque, puis assommé.</summary>
    public float dureeSonne = 3f, dureeCasque = 1.5f, dureeAssomme = 20f;
    /// <summary>Points de vie retirés par une balle que le casque arrête.</summary>
    public float degatsCasque = 5f;
    /// <summary>Lame au crâne, au cœur ou au cou d'une cible qui l'a vue venir, et choc au crâne.</summary>
    public float multiplicateurMain = 2f;
    /// <summary>Plusieurs plaies s'additionnent jusqu'à ce saignement, en points par seconde.</summary>
    public float saignementMaximum = 6f;

    public LigneDeZone Ligne(ZoneDuCorps zone)
    {
        foreach (var l in zones) if (l.zone == zone) return l;
        return new LigneDeZone(zone, 1f, 0f, 0f);
    }
}

/// <summary>Une balle, un coup ou un souffle qui arrive sur quelqu'un.</summary>
public struct DonneesImpact
{
    /// <summary>Dégâts de l'arme × baisse avec la distance, avant la zone.</summary>
    public float degatsImpact;
    public ZoneDuCorps zone;
    public TypeDeDegats type;
    /// <summary>La cible n'avait pas repéré celui qui l'attaque.</summary>
    public bool surprise;
    /// <summary>Nombre de fois où cette zone mortelle (crâne ou cœur) a déjà été touchée sans tuer.</summary>
    public int dejaTouchee;
    /// <summary>Ce que le gilet retient à cet endroit contre cette arme, en pourcentage. 0 = rien.</summary>
    public float protection;
    /// <summary>Le casque arrête cette balle.</summary>
    public bool casqueArrete;
    /// <summary>Le casque divise un coup ou une lame par cette valeur. 0 ou 1 = rien.</summary>
    public float diviseurCasque;
    /// <summary>Un genou déjà brisé autrefois : il cède à la moitié du choc.</summary>
    public bool fragile;
}

/// <summary>Ce qui arrive à la personne touchée.</summary>
public struct ResultatImpact
{
    /// <summary>Points de vie à retirer.</summary>
    public float degats;
    /// <summary>Mort immédiate, quels que soient les points de vie.</summary>
    public bool mort;
    /// <summary>Le genou cède : hors de combat, vivant.</summary>
    public bool ko;
    /// <summary>Ces dégâts ne peuvent pas tuer : il reste au moins un point de vie.</summary>
    public bool jamaisMortel;
    /// <summary>Temps où il est sonné, debout, en secondes.</summary>
    public float sonne;
    /// <summary>Temps où il est assommé, au sol, en secondes.</summary>
    public float assomme;
    /// <summary>La balle est restée dans le casque.</summary>
    public bool arreteeParLeCasque;
    /// <summary>La balle est restée dans le gilet : un choc, mais pas de plaie.</summary>
    public bool retenueParLeGilet;
    /// <summary>Points de vie perdus par seconde, et pendant combien de temps (0 = jusqu'aux soins).</summary>
    public float saignement, dureeSaignement;
    /// <summary>Zone retenue pour la suite : un genou touché trop faiblement compte comme une cuisse.</summary>
    public ZoneDuCorps zone;
}

/// <summary>
/// Décide de la gravité d'un impact (docs/ZONES_DU_CORPS.md). Ne connaît ni Unity, ni les personnages, ni les animations :
/// on lui donne une arme, une zone et une protection, il répond ce qui arrive.
/// </summary>
public static class CalculImpact
{
    public static bool EstMortelle(ZoneDuCorps z) => z is ZoneDuCorps.Crane or ZoneDuCorps.Visage or ZoneDuCorps.Coeur;
    public static bool EstLaTete(ZoneDuCorps z) => z is ZoneDuCorps.Crane or ZoneDuCorps.Visage;
    public static bool EstUneJambe(ZoneDuCorps z) => z is ZoneDuCorps.Cuisse or ZoneDuCorps.Genou or ZoneDuCorps.Mollet or ZoneDuCorps.Pied;
    public static bool EstUnBras(ZoneDuCorps z) => z is ZoneDuCorps.Epaule or ZoneDuCorps.Bras or ZoneDuCorps.AvantBras or ZoneDuCorps.Main;
    /// <summary>Le membre peut arrêter la balle avant le torse (l'épaule, elle, fait partie du torse).</summary>
    public static bool ProtegeLeTorse(ZoneDuCorps z) => z is ZoneDuCorps.Bras or ZoneDuCorps.AvantBras or ZoneDuCorps.Main;
    /// <summary>Ce que couvre un gilet : ni le cou, ni les épaules, ni le bassin.</summary>
    public static bool SousLeGilet(ZoneDuCorps z) => z is ZoneDuCorps.Coeur or ZoneDuCorps.Poumons or ZoneDuCorps.Foie or ZoneDuCorps.Ventre;

    /// <summary>Rang de gravité : 1 = le plus grave. Sert à ne garder qu'une zone par balle.</summary>
    public static int Rang(ZoneDuCorps z) => z switch
    {
        ZoneDuCorps.Crane or ZoneDuCorps.Visage => 1, ZoneDuCorps.Coeur => 2, ZoneDuCorps.Cou => 3, ZoneDuCorps.Foie => 4, ZoneDuCorps.Poumons => 5,
        ZoneDuCorps.Ventre => 6, ZoneDuCorps.Bassin => 7, ZoneDuCorps.Cuisse => 8, ZoneDuCorps.Epaule => 9, ZoneDuCorps.Genou => 10,
        ZoneDuCorps.Bras or ZoneDuCorps.AvantBras or ZoneDuCorps.Mollet => 11, ZoneDuCorps.Main or ZoneDuCorps.Pied => 12, _ => 99,
    };

    /// <summary>La zone la plus grave des deux.</summary>
    public static ZoneDuCorps PlusGrave(ZoneDuCorps a, ZoneDuCorps b) => Rang(a) <= Rang(b) ? a : b;

    /// <summary>Tout le calcul : arme, distance, zone et protection d'un côté, ce qui arrive de l'autre.</summary>
    public static ResultatImpact Calculer(in DonneesImpact d, TableDesZones t)
    {
        var r = new ResultatImpact { zone = d.zone };
        if (!(d.degatsImpact > 0f)) return r; // écarte aussi une valeur invalide

        // Feu et explosion : tout le corps
        if (d.type is TypeDeDegats.Feu or TypeDeDegats.Explosion) { r.degats = d.degatsImpact; r.zone = ZoneDuCorps.Aucune; return r; }

        bool balle = d.type is TypeDeDegats.Balle or TypeDeDegats.BalleCaoutchouc;
        if (balle && d.casqueArrete && EstLaTete(d.zone))
        {
            r.degats = t.degatsCasque;
            r.sonne = t.dureeCasque;
            r.arreteeParLeCasque = r.jamaisMortel = true;
            return r;
        }

        var ligne = t.Ligne(d.zone);
        float reste = 1f - Math.Clamp(d.protection, 0f, 100f) / 100f;
        switch (d.type)
        {
            case TypeDeDegats.Balle:
                if (EstMortelle(d.zone))
                {
                    bool retenue = d.protection > 0f; // un gilet encore solide empêche la mort immédiate
                    if (!retenue && (d.degatsImpact >= t.seuilMortel || d.dejaTouchee > 0 || (d.surprise && EstLaTete(d.zone)))) { r.mort = true; return r; }
                    r.degats = d.degatsImpact * ligne.degats * reste;
                    r.retenueParLeGilet = retenue;
                    if (!retenue) r.sonne = t.dureeSonne;
                    return r;
                }
                if (d.zone == ZoneDuCorps.Genou)
                {
                    // Le genou ne tue jamais quelqu'un en bonne santé ; trop faible, il compte comme une cuisse
                    if (d.degatsImpact >= t.seuilGenou * (d.fragile ? 0.5f : 1f)) r.ko = true;
                    else { r.zone = ZoneDuCorps.Cuisse; ligne = t.Ligne(ZoneDuCorps.Cuisse); }
                }
                r.degats = d.degatsImpact * ligne.degats * reste;
                r.retenueParLeGilet = d.protection > 0f;
                if (!r.retenueParLeGilet) (r.saignement, r.dureeSaignement) = (ligne.saignement, ligne.duree);
                return r;

            case TypeDeDegats.Lame:
            {
                float casque = EstLaTete(d.zone) && d.diviseurCasque > 1f ? d.diviseurCasque : 1f;
                bool gorge = EstMortelle(d.zone) || d.zone == ZoneDuCorps.Cou;
                if (gorge && d.surprise && d.protection <= 0f && casque <= 1f) { r.mort = true; return r; }
                r.degats = d.degatsImpact * (gorge ? t.multiplicateurMain : ligne.degats) * reste / casque;
                (r.saignement, r.dureeSaignement) = (ligne.saignement, ligne.duree);
                return r;
            }

            case TypeDeDegats.Choc:
            {
                // Pas de saignement. À la tête : assommé, jamais mort sur le coup
                float casque = EstLaTete(d.zone) && d.diviseurCasque > 1f ? d.diviseurCasque : 1f;
                bool tete = EstLaTete(d.zone);
                r.degats = d.degatsImpact * (tete ? t.multiplicateurMain : ligne.degats) * reste / casque;
                if (tete) { r.assomme = t.dureeAssomme; r.jamaisMortel = true; }
                return r;
            }

            default: // balle en caoutchouc : elle ne tue jamais
                r.degats = d.degatsImpact * ligne.degats * reste;
                r.jamaisMortel = true;
                if (EstMortelle(d.zone)) r.assomme = t.dureeAssomme;
                return r;
        }
    }

    /// <summary>
    /// Deux impacts du même tir (plombs d'un fusil à pompe) : les points s'additionnent par zone, puis le calcul se fait une fois par zone.
    /// Renvoie le nombre de zones différentes, rangées de la plus grave à la moins grave dans « sommes ».
    /// </summary>
    public static int Additionner(ReadOnlySpan<(ZoneDuCorps zone, float degats)> plombs, Span<(ZoneDuCorps zone, float degats)> sommes)
    {
        int n = 0;
        foreach (var p in plombs)
        {
            int i = 0;
            while (i < n && sommes[i].zone != p.zone) i++;
            if (i == n) { if (n == sommes.Length) continue; sommes[n++] = p; }
            else sommes[i].degats += p.degats;
        }
        for (int i = 1; i < n; i++)
            for (int j = i; j > 0 && Rang(sommes[j].zone) < Rang(sommes[j - 1].zone); j--) (sommes[j], sommes[j - 1]) = (sommes[j - 1], sommes[j]);
        return n;
    }

    /// <summary>Saignement total : les plaies s'additionnent, sans dépasser le maximum.</summary>
    public static float Saignement(float somme, TableDesZones t) => Math.Min(somme, t.saignementMaximum);
}
