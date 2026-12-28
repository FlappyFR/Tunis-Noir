using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace TunisNoir.Ville
{
    /// <summary>
    /// Ce que la carte ne dit pas et qu'une autre donnée publique dit : les bâtiments manquants et les hauteurs mesurées par satellite.
    /// Ne sert que dans les zones validées par l'équipe (docs/Cartes/complements/zones.csv). Ailleurs, rien ne change.
    /// </summary>
    public class Complements
    {
        public class Zone { public string nom; public List<P2> contour; }
        public class Manquant { public long id; public string source; public List<P2> contour; }
        /// <summary>S001 devient 9000000001 : aucun risque de tomber sur un vrai numéro de la carte.</summary>
        public const long PremierId = 9000000000;
        public readonly List<Zone> zones = new List<Zone>(); public readonly List<Manquant> manquants = new List<Manquant>(); public readonly Dictionary<long, int> niveaux = new Dictionary<long, int>(); public readonly List<string> fautes = new List<string>();
        private static readonly CultureInfo I = CultureInfo.InvariantCulture;

        public bool Dans(P2 c) => zones.Any(z => Geo.Dedans(z.contour, c));
        /// <summary>Le nombre de niveaux mesuré, ou 0 : hors d'une zone validée, ou mesure pas fiable.</summary>
        public int Niveaux(long id, P2 centre) => niveaux.TryGetValue(id, out int n) && Dans(centre) ? n : 0;
        public IEnumerable<Manquant> Valides => manquants.Where(m => Dans(Geo.Centre(m.contour)));
        private static long Id(string s) => s.StartsWith("S") ? PremierId + long.Parse(s.Substring(1), I) : long.Parse(s, I);

        /// <summary>zones : nom, puis « x z;x z;… » en mètres. hauteurs et contours : une ligne par bâtiment, écrits d'un coup par l'outil de mesure.</summary>
        public static Complements Lire(IEnumerable<string> zones, IEnumerable<string> hauteurs, IEnumerable<string> contours)
        {
            var r = new Complements();
            foreach (var l in zones.Skip(1).Where(l => l.Trim() != "" && l[0] != '#')) try { int k = l.IndexOf(','); r.zones.Add(new Zone { nom = l.Substring(0, k), contour = l.Substring(k + 1).Split(';').Select(p => { var c = p.Trim().Split(' '); return new P2(double.Parse(c[0], I), double.Parse(c[1], I)); }).ToList() }); } catch (Exception e) { r.fautes.Add("zone illisible : " + l + " (" + e.Message + ")"); }
            if (r.zones.Count == 0) return r;
            foreach (var l in hauteurs.Skip(1)) { var c = l.Split(','); if (c.Length > 4 && c[4] == "satellite" && int.TryParse(c[2], NumberStyles.Integer, I, out int n) && n > 0) r.niveaux[Id(c[0])] = n; }
            var id = new Regex("\"id\":\"(S\\d+)\""); var source = new Regex("\"source\":\"([^\"]*)\""); var point = new Regex(@"\[(-?[\d.]+),(-?[\d.]+)\]");
            foreach (var l in contours)
            {
                var m = id.Match(l); if (!m.Success) continue; var c = point.Matches(l).Cast<Match>().Select(q => CarteOsm.EnMetres(double.Parse(q.Groups[1].Value, I), double.Parse(q.Groups[2].Value, I))).ToList(); if (c.Count > 1 && P2.Distance(c[0], c[c.Count - 1]) < 0.02) c.RemoveAt(c.Count - 1);
                if (c.Count < 3) r.fautes.Add(m.Groups[1].Value + " : contour illisible"); else r.manquants.Add(new Manquant { id = Id(m.Groups[1].Value), source = source.Match(l).Groups[1].Value, contour = c });
            }
            return r;
        }
    }
}
