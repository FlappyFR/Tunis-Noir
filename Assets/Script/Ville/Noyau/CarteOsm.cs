using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml;

namespace TunisNoir.Ville
{
    /// <summary>Un ou plusieurs fichiers d'OpenStreetMap, fusionnés par identifiant : ce qui est dans deux morceaux ne compte qu'une fois.</summary>
    public class CarteOsm
    {
        public const double LongitudeOrigine = 10.3065, LatitudeOrigine = 36.8180, MetresParDegreX = 89223, MetresParDegreZ = 110974;
        public static void EnDegres(P2 p, out double longitude, out double latitude) { longitude = LongitudeOrigine + p.x / MetresParDegreX; latitude = LatitudeOrigine + p.z / MetresParDegreZ; }
        public static P2 EnMetres(double longitude, double latitude) => new P2((longitude - LongitudeOrigine) * MetresParDegreX, (latitude - LatitudeOrigine) * MetresParDegreZ);

        public class Objet { public long id; public Dictionary<string, string> tags = new Dictionary<string, string>(); public string this[string k] => tags.TryGetValue(k, out var v) ? v : null; public bool A(string k, string v) => this[k] == v; }
        public class Noeud : Objet { public P2 p; }
        public class Chemin : Objet { public List<long> noeuds = new List<long>(); public bool Ferme => noeuds.Count > 3 && noeuds[0] == noeuds[noeuds.Count - 1]; }
        public class Relation : Objet { public List<(char type, long id, string role)> membres = new List<(char, long, string)>(); }

        public readonly SortedDictionary<long, Noeud> Noeuds = new SortedDictionary<long, Noeud>();
        public readonly SortedDictionary<long, Chemin> Chemins = new SortedDictionary<long, Chemin>();
        public readonly SortedDictionary<long, Relation> Relations = new SortedDictionary<long, Relation>();

        public void Lire(string fichier)
        {
            using (var r = XmlReader.Create(fichier, new XmlReaderSettings { IgnoreWhitespace = true, IgnoreComments = true }))
            {
                Objet o = null;
                while (r.Read())
                {
                    if (r.NodeType == XmlNodeType.EndElement) { if (r.Name is "node" or "way" or "relation") o = null; continue; }
                    if (r.NodeType != XmlNodeType.Element) continue;
                    bool vide = r.IsEmptyElement;
                    switch (r.Name)
                    {
                        case "node": var n = new Noeud { id = Id(r, "id"), p = EnMetres(Nombre(r, "lon"), Nombre(r, "lat")) }; Noeuds[n.id] = n; o = vide ? null : n; break;
                        case "way": var c = new Chemin { id = Id(r, "id") }; Chemins[c.id] = c; o = vide ? null : c; break;
                        case "relation": var l = new Relation { id = Id(r, "id") }; Relations[l.id] = l; o = vide ? null : l; break;
                        case "nd": (o as Chemin)?.noeuds.Add(Id(r, "ref")); break;
                        case "member": (o as Relation)?.membres.Add((r.GetAttribute("type")[0], Id(r, "ref"), r.GetAttribute("role"))); break;
                        case "tag": if (o != null) o.tags[r.GetAttribute("k")] = r.GetAttribute("v"); break;
                    }
                }
            }
        }
        private static long Id(XmlReader r, string k) => long.Parse(r.GetAttribute(k), CultureInfo.InvariantCulture);
        private static double Nombre(XmlReader r, string k) => double.Parse(r.GetAttribute(k), CultureInfo.InvariantCulture);

        public List<P2> Points(Chemin c) => c.noeuds.Where(Noeuds.ContainsKey).Select(i => Noeuds[i].p).ToList();
        /// <summary>Contour sans le point répété de la fin.</summary>
        public List<P2> Contour(Chemin c) { var l = Points(c); if (l.Count > 1 && P2.Distance(l[0], l[l.Count - 1]) < 1e-6) l.RemoveAt(l.Count - 1); return l; }

        /// <summary>Les anneaux d'une relation : ses morceaux mis bout à bout. Ceux qui ne se ferment pas sont rendus à part.</summary>
        public List<List<P2>> Anneaux(Relation r, string role, List<List<P2>> ouverts = null)
        {
            var reste = r.membres.Where(m => m.type == 'w' && (m.role == role || role == "outer" && m.role == "") && Chemins.ContainsKey(m.id)).Select(m => new List<long>(Chemins[m.id].noeuds)).ToList();
            var faits = new List<List<P2>>();
            while (reste.Count > 0)
            {
                var a = reste[0]; reste.RemoveAt(0);
                for (bool encore = true; encore && a[0] != a[a.Count - 1];)
                {
                    encore = false;
                    for (int i = 0; i < reste.Count; i++)
                    {
                        var b = reste[i];
                        if (b[0] == a[a.Count - 1]) a.AddRange(b.Skip(1));
                        else if (b[b.Count - 1] == a[a.Count - 1]) { b.Reverse(); a.AddRange(b.Skip(1)); }
                        else if (b[b.Count - 1] == a[0]) a.InsertRange(0, b.Take(b.Count - 1));
                        else if (b[0] == a[0]) { b.Reverse(); a.InsertRange(0, b.Take(b.Count - 1)); }
                        else continue;
                        reste.RemoveAt(i); encore = true; break;
                    }
                }
                bool ferme = a.Count > 3 && a[0] == a[a.Count - 1];
                var pts = a.Where(Noeuds.ContainsKey).Select(i => Noeuds[i].p).ToList();
                if (ferme) { pts.RemoveAt(pts.Count - 1); faits.Add(pts); } else ouverts?.Add(pts);
            }
            return faits;
        }
    }
}
