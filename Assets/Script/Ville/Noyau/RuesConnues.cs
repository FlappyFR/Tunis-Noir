using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace TunisNoir.Ville
{
    /// <summary>D'où vient le nom d'une rue. Carte : OpenStreetMap. Document : retrouvé ailleurs. Prolongement : la rue nommée continue tout droit. Invente : à remplacer dès qu'on connaît le vrai.</summary>
    public enum OrigineNom { Carte, Document, Prolongement, Invente }

    /// <summary>Le nom d'une voie. Un accès ou un trottoir n'en a pas : il sert une rue.</summary>
    public class NomDeRue { public long voie; public string nom, arabe, sert = "", remarque = ""; public OrigineNom origine; public bool panneau; }

    /// <summary>Ce qu'un document a mesuré dans une rue. 0 : il ne le dit pas.</summary>
    public class MesureDeRue
    {
        public string rue, sol = "", trottoirEn = "", etat = "", source = ""; public double chaussee, trottoir; public bool bordurePeinte; public int trous;
        /// <summary>Les dégâts sont près de ce point.</summary>
        public P2? vers;
        /// <summary>0 : bitume neuf. 1 : fissuré partout. Le document dit que les rues sont en mauvais état en général : 0,35 sans autre précision.</summary>
        public double Usure => etat switch { "bon" => 0.08, "abîmé" => 0.65, "mauvais" => 1, _ => Ordinaire };
        public const double Ordinaire = 0.35;
    }

    /// <summary>Ce que l'équipe et les documents disent des rues : docs/Cartes/noms_rues.csv et mesures_rues.csv. Passe avant la carte.</summary>
    public class RuesConnues
    {
        public readonly Dictionary<long, NomDeRue> noms = new Dictionary<long, NomDeRue>(); public readonly Dictionary<string, MesureDeRue> mesures = new Dictionary<string, MesureDeRue>(); public readonly List<string> fautes = new List<string>();
        public static bool Arabe(string s) => s != null && s.Any(c => c >= '\u0600' && c <= '\u06FF');

        public static RuesConnues Lire(IEnumerable<string> noms, IEnumerable<string> mesures)
        {
            var r = new RuesConnues(); double N(string s) => double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : 0; const string de = " de : ";
            foreach (var s in noms.Skip(1).Where(s => s.Trim() != ""))
            {
                var c = s.Split(',').Select(x => x.Trim()).ToArray(); if (c.Length != 6 || !long.TryParse(c[0], out long id)) { r.fautes.Add("nom illisible : " + s); continue; }
                var n = new NomDeRue { voie = id, nom = c[1], arabe = c[2], origine = c[3] switch { "document" => OrigineNom.Document, "prolongement" => OrigineNom.Prolongement, "inventé" => OrigineNom.Invente, _ => OrigineNom.Carte }, panneau = c[4] == "oui", remarque = c[5] };
                if (n.nom == "") { int k = c[5].IndexOf(de, StringComparison.Ordinal); if (k < 0) { r.fautes.Add($"voie {id} : ni nom ni rue desservie"); continue; } n.sert = c[5].Substring(k + de.Length); n.remarque = c[5].Substring(0, k); }
                else if (!Arabe(n.arabe)) r.fautes.Add($"voie {id}, {n.nom} : pas de nom arabe"); if (r.noms.ContainsKey(id)) r.fautes.Add($"voie {id} : deux fois"); r.noms[id] = n;
            }
            foreach (var s in mesures.Skip(1).Where(s => s.Trim() != ""))
            {
                var c = s.Split(',').Select(x => x.Trim()).ToArray(); if (c.Length != 11) { r.fautes.Add("mesure illisible : " + s); continue; }
                r.mesures[c[0]] = new MesureDeRue { rue = c[0], chaussee = N(c[1]), trottoir = N(c[2]), sol = c[3], trottoirEn = c[4], bordurePeinte = c[5] != "", etat = c[6], trous = (int)N(c[7]), vers = c[8] == "" ? (P2?)null : new P2(N(c[8]), N(c[9])), source = c[10] };
            }
            return r;
        }
    }
}
