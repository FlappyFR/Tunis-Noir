using System.Collections.Generic;
using System.Linq;
using TunisNoir.Ville;
using UnityEditor;
using UnityEngine;

/// <summary>Les huit points de vue à regarder à chaque étape, surtout depuis l'eau (docs/TERRAIN.md, partie 5). Images dans docs/Cartes/Vues.</summary>
public static class VuesDeControle
{
    public static List<(string nom, Vector3 oeil, Vector3 cible)> Points()
    {
        var plan = VilleCalculee.Plan(); var sol = VilleCalculee.Sol(); var ville = VilleCalculee.Ville(); Vector3 P(double lat, double lon, float y) { P2 p = CarteOsm.EnMetres(lon, lat); return new Vector3((float)p.x, y, (float)p.z); }
        // La plage à la hauteur de la zone de test : le dernier point de terre en allant vers l'est
        double bord = 0; for (double x = 0; x < 2500; x += 5) if (sol.Solide(new P2(x, 0))) bord = x; Vector3 plage = new Vector3((float)bord, 1f, 0f), centre = new Vector3(0f, 8f, 0f);
        P2 entree = CarteOsm.EnMetres(10.3070, 36.8040), digue = plan.zones.Where(z => z.genre == "digue").OrderBy(z => P2.Distance(Geo.Centre(z.contour), entree)).First().contour.OrderByDescending(p => p.x).First(); // celle de l'entrée du port
        P2 route = plan.voies.Where(v => v.nom == "Route de La Goulette").SelectMany(v => v.ligne).OrderBy(p => System.Math.Abs(p.x + 1400)).First(); float surRoute = (float)sol.Hauteur(route) + 1.6f; var haut = ville.fiches.Where(f => GenerateurVille.DansLaZone(plan, f)).OrderByDescending(f => f.HautTotal).First(); P2 h = Geo.Centre(haut.contour); float toit = (float)(sol.Seuil(haut) + haut.HautTotal) + 1.7f;
        return new List<(string, Vector3, Vector3)>
        {
            ("1_mer_200_m", plage + new Vector3(200f, 1.5f, 0f), plage + Vector3.up * 6f), ("2_mer_1_km", plage + new Vector3(1000f, 2.5f, 0f), plage + Vector3.up * 6f), ("3_digue_du_port", new Vector3((float)digue.x, 4f, (float)digue.z), centre),
            ("4_milieu_du_golfe", P(36.80, 10.40, 6f), centre), ("5_lac", P(36.818, 10.287, 2f), centre), ("6_route_de_Tunis", new Vector3((float)route.x, surRoute, (float)route.z), P(36.8150, 10.3040, 8f)), ("7_toit_le_plus_haut", new Vector3((float)h.x, toit, (float)h.z), P(36.7048, 10.3356, 180f)), ("8_ferry_qui_arrive", P(36.8030, 10.3330, 20f), P(36.8110, 10.3060, 10f))
        };
    }

    [MenuItem("Tunis Noir/Ville/Images des 8 points de vue")]
    public static void Images() { var c = PhotosVille.Appareil(); try { foreach (var (nom, oeil, cible) in Points()) { c.transform.SetPositionAndRotation(oeil, Quaternion.LookRotation(cible - oeil)); PhotosVille.Photo(c, ControleVille.Images + nom + ".jpg", 1600, 700); } } finally { Object.DestroyImmediate(c.gameObject); } Debug.Log("Huit images dans " + ControleVille.Images); }
}
