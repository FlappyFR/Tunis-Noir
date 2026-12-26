using System.Collections.Generic;
using UnityEngine;

/// <summary>Ce qu'un survivant garde de sa rencontre avec le joueur.</summary>
public class Rancune
{
    public float rancune, peur;
    public ZoneDuCorps zone = ZoneDuCorps.Aucune;
    public int cote = -1, coteDuGenou = -1;
    public ZoneDuCorps zoneDuBras = ZoneDuCorps.Aucune;
    public int coteDuBras = -1;
    public bool boite, mainBandee, brasFaible, gardeSonCasque, soigneParLeJoueur;
}

/// <summary>
/// Les adversaires que le joueur a laissés en vie (docs/ZONES_DU_CORPS.md, partie 5, « Les rivaux »). Retrouvés par leur nom et leur nombre personnel :
/// s'ils reviennent, ils boitent, tirent de l'autre main ou portent encore leur bandage. Nemesis pourra lire et remplacer ce carnet.
/// </summary>
public static class Rancunes
{
    private static readonly Dictionary<string, Rancune> tous = new Dictionary<string, Rancune>();
    public static void Oublier() => tous.Clear();
    public static int Nombre => tous.Count;

    private static string Cle(FichePNJ f) => f.name + "#" + f.NombrePersonnel;
    public static Rancune De(FichePNJ f) => tous.TryGetValue(Cle(f), out var r) ? r : null;

    public static void Noter(ActeDeRue a)
    {
        var f = FichePNJ.De(a.victime.gameObject);
        string cle = Cle(f);
        if (!a.victime.EstVivant || a.victime.Sante.Issue == Issue.Mort) { tous.Remove(cle); return; }
        if (!tous.TryGetValue(cle, out var r)) { if (a.acte == Acte.Soigner && f.Bande == 0) return; tous[cle] = r = new Rancune(); }
        if (a.acte == Acte.Soigner)
        {
            if (r.soigneParLeJoueur) return;
            r.soigneParLeJoueur = true;
            r.rancune -= 20f;
            r.peur += 10f;
            return;
        }
        int cote = a.victime.Blessures.DernierImpact.touche.cote;
        // La plus forte des deux, jamais la somme
        void Prendre(float rancune, float peur) { if (rancune > r.rancune) (r.rancune, r.zone, r.cote) = (rancune, a.zone, cote); r.peur = Mathf.Max(r.peur, peur); }
        if (a.resultat.arreteeParLeCasque) { Prendre(30f, 25f); r.gardeSonCasque = true; }
        else if (a.zone == ZoneDuCorps.Genou) { Prendre(45f, 30f); (r.boite, r.coteDuGenou) = (true, cote); }
        else if (a.acte == Acte.Desarmer && a.zone == ZoneDuCorps.Main) { Prendre(20f, 15f); (r.mainBandee, r.zoneDuBras, r.coteDuBras) = (true, a.zone, cote); }
        else if (CalculImpact.EstUnBras(a.zone)) { Prendre(30f, 20f); (r.brasFaible, r.zoneDuBras, r.coteDuBras) = (true, a.zone, cote); }
        else if (a.acte == Acte.Desarmer) Prendre(20f, 15f);
    }

    /// <summary>Il revient : sa vieille blessure se voit et le gêne.</summary>
    public static void Appliquer(EtatBlesse e)
    {
        var r = De(FichePNJ.De(e.gameObject));
        if (r == null) return;
        if (r.boite) e.VieilleBlessure(Mathf.Max(0, r.coteDuGenou));
        if (r.mainBandee || r.brasFaible)
        {
            if (e.TryGetComponent<ArmePNJ>(out var a)) a.Blesser(r.coteDuBras != 0, r.coteDuBras == 0);
            Bandage.Poser(e, r.zoneDuBras, r.coteDuBras);
        }
        if (r.gardeSonCasque) Protection.De(e.gameObject).Mettre(TypeDeCasque.PareBalles, Protection.De(e.gameObject).Gilet);
    }
}
