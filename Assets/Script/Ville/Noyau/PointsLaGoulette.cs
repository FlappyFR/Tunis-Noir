using System;
using System.Collections.Generic;
using System.Linq;

namespace TunisNoir.Ville
{
    /// <summary>Les hauteurs de départ de La Goulette : tableau de docs/TERRAIN.md, partie 2. Des hypothèses, à corriger sur place.</summary>
    public static class PointsLaGoulette
    {
        public static List<PointHauteur> Creer(PlanVille plan)
        {
            var l = new List<PointHauteur>(); void P(P2 p, double h, string r) { if (l.All(q => Math.Abs(q.x - p.x) + Math.Abs(q.z - p.z) > 45) && !Dans(plan, p, "eau")) l.Add(new PointHauteur { x = Math.Round(p.x, 1), z = Math.Round(p.z, 1), h = h, remarque = r }); }
            void Long(string rue, double pas, double h, string r, double dx = 0, double dz = 0) { foreach (var v in plan.voies.Where(v => v.nom == rue)) { double reste = 0; for (int i = 1; i < v.ligne.Count; i++) { double d = P2.Distance(v.ligne[i - 1], v.ligne[i]); for (double s = reste; s < d; s += pas) P(v.ligne[i - 1] + (v.ligne[i] - v.ligne[i - 1]) * (s / d) + new P2(dx, dz), h, r); reste = (Math.Ceiling((d - reste) / pas) * pas + reste) - d; if (reste < 0) reste = 0; } } }
            Long("Avenue Habib Bourguiba", 130, 1.6, "avenue principale"); Long("Avenue Franklin Roosevelt", 130, 1.45, "avenue Roosevelt"); Long("Avenue de la République", 150, 1.3, "front de mer"); Long("Rue Mohamed Ali", 140, 1.5, "Khereddine"); Long("Rue Ali Belhouane", 160, 1.35, "Khereddine"); Long("Rue Habib Thameur", 170, 1.4, "Khereddine"); Long("Avenue du 2 Mars 1934", 120, 1.25, "coeur"); Long("Rue de l'Avenir", 130, 0.75, "rue proche du lac");
            foreach (var r in plan.rails.Where(r => r.genre == "light_rail")) for (int i = 0; i < r.ligne.Count; i += 6) if (plan.DansLaCommune(r.ligne[i])) P(r.ligne[i], 1.1, "voie du TGM");
            foreach (var z in plan.zones.Where(z => z.genre == "marais")) for (int i = 0; i < z.contour.Count; i += 3) P(z.contour[i], 0.35, "bord du marais"); foreach (var z in plan.zones.Where(z => z.genre == "marais")) P(Geo.Centre(z.contour), 0.3, "marais");
            foreach (var q in new[] { (-925.0, -560.0), (-690, -740), (-450, -930), (-250, -1090), (-160, -1010), (-60, -860), (-560, -560), (-330, -700), (100, -780), (150, -1000) }) P(new P2(q.Item1, q.Item2), 2, "quais du port");
            foreach (var x in plan.lieux.Where(x => x.type == "historique" && x.contour != null && Geo.Aire(x.contour) > 600)) P(x.p, 2.4, "abords du fort");
            foreach (var q in new[] { (-1200.0, -300.0), (-1400, 50), (-1100, 150), (-900, -150) }) P(new P2(q.Item1, q.Item2), 0.9, "Le Bac");
            // Les points bas : ils deviendront les zones inondables
            foreach (var q in new[] { (-52.0, 118.0, 0.14, "La Goulette Neuve"), (-150.0, 40.0, 0.12, "La Goulette Neuve"), (60.0, 70.0, 0.1, "avenue Roosevelt"), (-118.0, -96.0, 0.12, "centre"), (150.0, 330.0, 0.12, "Casino"), (300.0, 560.0, 0.1, "Casino"), (-400.0, -170.0, 0.14, "Petite Sicile"), (-250.0, -330.0, 0.12, "Petite Sicile"), (520.0, 860.0, 0.12, "Khereddine"), (720.0, 1040.0, 0.12, "Khereddine"), (-1050.0, -420.0, 0.14, "Le Bac"), (420.0, 1130.0, 0.12, "Khereddine"), (133.0, 687.0, 0.12, "rue du Bahreïn (PGES 2017 : il manque un réseau de drainage)") }) l.Add(new PointHauteur { x = q.Item1, z = q.Item2, h = q.Item3, bas = true, remarque = "point bas, " + q.Item4 });
            return l;
        }
        private static bool Dans(PlanVille plan, P2 p, string g) => plan.zones.Any(z => z.genre == g && Geo.Dedans(z.contour, p));
    }
}
