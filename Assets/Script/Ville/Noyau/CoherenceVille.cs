using System;
using System.Collections.Generic;
using System.Linq;
using Clipper2Lib;

namespace TunisNoir.Ville
{
    /// <summary>Une correction de l'équipe (Docs/Cartes/corrections.csv). Elle passe avant tout le reste.</summary>
    public class Correction { public long id; public int niveaux; public string type = "", epoque = "", couleur = "", remarque = "", usage = ""; }

    /// <summary>Un pâté de maisons : ce qui reste entre les rues.</summary>
    public class Ilot { public int numero; public List<P2> contour; public List<FicheBatiment> batiments = new List<FicheBatiment>(); public bool exception; public string acces = ""; }

    /// <summary>
    /// Les décisions qui se prennent à plusieurs (docs/BATIMENTS.md, partie 6) : quartiers, styles, hauteurs, groupes, couleurs, état.
    /// Toute la ville est toujours calculée d'un coup, dans l'ordre des identifiants : générer une rue avant l'autre ne change rien.
    /// </summary>
    public class CoherenceVille
    {
        public readonly PlanVille plan; public readonly CarteQuartiers quartiers; public readonly AnalyseParcelle analyse;
        public readonly List<FicheBatiment> fiches = new List<FicheBatiment>(); public readonly Dictionary<long, FicheBatiment> parId = new Dictionary<long, FicheBatiment>();
        public readonly Dictionary<long, Parcelle> parcelles = new Dictionary<long, Parcelle>(); public readonly Dictionary<long, double[]> parts = new Dictionary<long, double[]>();
        /// <summary>Collés, ou à moins de 12 m du même côté de la rue.</summary>
        public readonly Dictionary<long, List<long>> voisins = new Dictionary<long, List<long>>(); public readonly Dictionary<long, List<long>> enFace = new Dictionary<long, List<long>>();
        public readonly List<Ilot> ilots = new List<Ilot>(); public readonly Dictionary<long, Ilot> ilotDe = new Dictionary<long, Ilot>();
        public readonly Dictionary<long, Correction> corrections; private readonly List<P2>[] eaux, avenues, tgm; private readonly Dictionary<long, SortedDictionary<string, int>> relances;
        public readonly HashSet<long> exceptions = new HashSet<long>(); /// <summary>Les vrais commerces, par bâtiment.</summary>
        public readonly ILookup<long, CommerceReel> commerces;

        public CoherenceVille(PlanVille plan, IEnumerable<QuartierArchi> q, IEnumerable<Correction> corr = null, Dictionary<long, SortedDictionary<string, int>> relances = null, IEnumerable<CommerceReel> reels = null)
        {
            this.plan = plan; commerces = (reels ?? new CommerceReel[0]).ToLookup(r => r.batiment); this.relances = relances; quartiers = new CarteQuartiers(q, plan); analyse = new AnalyseParcelle(plan);
            corrections = (corr ?? new Correction[0]).GroupBy(c => c.id).ToDictionary(g => g.Key, g => g.Last());
            var plages = plan.zones.Where(z => z.genre == "plage").Select(z => { var l = new List<P2>(z.contour); l.Add(l[0]); return l; }).ToArray();
            eaux = plages.Length > 0 ? plages : plan.cote.ToArray(); avenues = plan.voies.Where(v => v.classe <= ClasseVoie.Importante).Select(v => v.ligne).ToArray(); tgm = plan.rails.Select(r => r.ligne).ToArray();
            foreach (var b in plan.batiments)
            {
                var f = new FicheBatiment { id = b.id, contour = b.contour, cours = b.cours, groupe = b.id }; if (relances != null && relances.TryGetValue(b.id, out var r)) foreach (var x in r) f.relances[x.Key] = x.Value;
                fiches.Add(f); parId[b.id] = f; parcelles[b.id] = analyse.Lire(b); parts[b.id] = quartiers.Parts(b.Centre);
            }
            Voisinage(); Ilots(); Natures(); Groupes(); Niveaux(); Etats(); Couleurs();
        }
        public Des De(FicheBatiment f, bool groupe = false) => new Des(groupe ? f.groupe : f.id, f.relances);
        private static double Distance(List<P2>[] l, P2 p) { double m = 9999; foreach (var c in l) m = Math.Min(m, Geo.ALigne(c, p)); return m; }

        // ----- Qui est à côté de qui -----
        private void Voisinage()
        {
            var g = new Grille<int>(20); for (int i = 0; i < fiches.Count; i++) { Geo.Boite(fiches[i].contour, out var a, out var b); g.Poser(a, b, i); voisins[fiches[i].id] = new List<long>(); enFace[fiches[i].id] = new List<long>(); }
            for (int i = 0; i < fiches.Count; i++)
            {
                var f = fiches[i]; var p = parcelles[f.id]; Geo.Boite(f.contour, out var a, out var b); P2 marge = new P2(12, 12);
                foreach (int j in g.Autour(a - marge, b + marge).Where(j => j > i).Distinct().OrderBy(j => j))
                {
                    var o = fiches[j]; var q = parcelles[o.id]; bool colle = p.mitoyens.Contains(o.id) || q.mitoyens.Contains(f.id);
                    if (!colle)
                    {
                        if (p.rue == null || q.rue == null || p.rue.voie.nom != q.rue.voie.nom || p.rue.voie.nom == null && p.rue.voie != q.rue.voie) continue;
                        if (Cote(p) != Cote(q)) continue;
                        double d = f.contour.Min(x => Geo.AuContour(o.contour, x)); d = Math.Min(d, o.contour.Min(x => Geo.AuContour(f.contour, x))); if (d > 12) continue;
                    }
                    voisins[f.id].Add(o.id); voisins[o.id].Add(f.id);
                }
                if (p.principal != null && p.rue != null) { var m = p.murs[p.principal.mur]; analyse.LesMurs.Rayon(m.En((p.principal.s0 + p.principal.s1) * 0.5) + m.Dehors * 0.05, m.Dehors, 30, out long face, f.id); if (face != 0 && face != f.id && !voisins[f.id].Contains(face)) { enFace[f.id].Add(face); enFace[face].Add(f.id); } }
            }
        }
        /// <summary>De quel côté de la rue ? Selon le sens de la rue la plus proche.</summary>
        private static int Cote(Parcelle p)
        {
            P2 c = p.bat.Centre; double m = double.MaxValue; int s = 0; var l = p.rue.ligne;
            for (int i = 1; i < l.Count; i++) { double e = Geo.Ecart(l[i - 1], l[i], c); if (e < m) { m = e; P2 d = l[i] - l[i - 1]; if (d.x < 0 || d.x == 0 && d.z < 0) d = d * -1; s = P2.Croix(d, c - l[i - 1]) > 0 ? 1 : -1; } }
            return s;
        }

        private void Ilots()
        {
            var rubans = new Paths64(); foreach (var t in plan.troncons.Where(t => t.voie.classe != ClasseVoie.Pietonne)) rubans.AddRange(Decoupe.Ruban(new[] { t.ligne }, t.chaussee * 0.5 + 0.05, EndType.Square)); foreach (var r in plan.rails) rubans.AddRange(Decoupe.Ruban(new[] { r.ligne }, 3, EndType.Square));
            var reste = Decoupe.De(Decoupe.Moins(Decoupe.Vers(plan.terre), Decoupe.Union(rubans))).Where(c => Geo.AireSignee(c) > 30).OrderBy(c => c.Min(p => p.x)).ThenBy(c => c.Min(p => p.z)).ToList();
            var g = new Grille<Ilot>(60); foreach (var c in reste) { var i = new Ilot { numero = ilots.Count, contour = c }; ilots.Add(i); Geo.Boite(c, out var a, out var b); g.Poser(a, b, i); }
            foreach (var f in fiches) { P2 c = plan.Batiment(f.id).Centre; var i = g.Autour(c, 1).Distinct().Where(x => Geo.Dedans(x.contour, c)).OrderBy(x => Geo.Aire(x.contour)).FirstOrDefault(); if (i != null) { i.batiments.Add(f); ilotDe[f.id] = i; } }
            ilots.RemoveAll(i => i.batiments.Count == 0); for (int k = 0; k < ilots.Count; k++) ilots[k].numero = k;
        }

        // ----- Destination, époque, style, propriétaire -----
        private void Natures()
        {
            foreach (var f in fiches)
            {
                var b = plan.Batiment(f.id); var p = parcelles[f.id]; var w = parts[f.id]; var d = De(f); P2 c = b.Centre; corrections.TryGetValue(f.id, out var corr);
                f.quartier = quartiers.Dominant(w).nom; f.rue = p.rue?.voie.RueOuDesservie ?? ""; f.distanceMer = Distance(eaux, c); f.niveauxReels = b.niveauxReels > 0; f.hauteurReelle = b.hauteurReelle; f.contourSource = b.source; f.notes.AddRange(b.notes);
                foreach (var l in plan.lieux.Where(l => !l.ecarte && l.batiment != f.id).Select(l => (l, d: P2.Distance(l.p, c))).Where(x => x.d < x.l.rayon).OrderBy(x => x.d).ThenBy(x => x.l.source, StringComparer.Ordinal).Take(6)) f.lieuxProches.Add($"{l.l.type} à {l.d:0} m");
                var lieu = LieuxSpeciaux.De(plan, f.id); f.lieu = lieu?.type ?? ""; string t = f.lieu;
                f.destination = t switch { "" => "logement", "café" or "restaurant" or "banque" or "commerce" or "poste" or "station-service" or "marché" or "bureau" => t, "hôtel" => "hôtel", "école" or "santé" or "administration" or "spectacle et culture" or "sport" => "public", "usine" or "entrepôt" or "atelier" or "centrale électrique" or "port" or "douane" or "zone fermée" => lieu.batiment == f.id || t is "zone fermée" or "centrale électrique" or "port" ? "technique" : "atelier", _ => "logement" };

                double niveauxQ = quartiers.Mixte(w, q => q.niveaux); var poids = new double[6]; for (int i = 0; i < 6; i++) { int k = i; poids[i] = quartiers.Mixte(w, q => q.styles[k]); }
                bool avenue = p.rue != null && p.rue.voie.classe <= ClasseVoie.Importante; double aire = b.Aire;
                if (b.niveauxReels >= 5) { poids[0] = 0; poids[1] *= 0.3; poids[3] = 0; poids[5] = 0; }
                if (aire > 500) { poids[0] *= 0.4; poids[3] *= 0.2; poids[5] *= 0.5; poids[2] *= 1.5; } if (aire < 70) { poids[4] *= 0.3; poids[3] *= 1.6; poids[1] *= 0.6; }
                if (avenue) poids[3] *= 0.6; if (f.lieu != "" || f.niveauxReels) poids[5] = 0; if (aire > 350) poids[5] = 0;
                f.style = (StyleArchi)Math.Max(0, d.Choix("style", poids)); if (corr != null && Enum.TryParse(corr.epoque, true, out StyleArchi s)) f.style = s;
                switch (f.style) { case StyleArchi.Italien: f.annee = d.Entier("annee", 1885, 1925); break; case StyleArchi.ArtDeco: f.annee = d.Entier("annee", 1922, 1948); break; case StyleArchi.Moderne: f.annee = d.Entier("annee", 1950, 1982); break; case StyleArchi.Etapes: f.annee = d.Entier("annee", 1958, 2004); break; case StyleArchi.Recent: f.annee = d.Entier("annee", 1998, 2022); break; default: f.annee = d.Entier("annee", 1880, 1920); break; }
                f.standing = quartiers.Mixte(w, q => q.standing) + 28 * d.Cloche("standing") + (f.style == StyleArchi.Recent ? 14 : f.style == StyleArchi.Etapes ? -14 : f.style == StyleArchi.ArtDeco ? 6 : f.style == StyleArchi.Ruine ? -40 : 0) + 8 * (1 - Geo.Passage(40, 200, f.distanceMer)) + (avenue ? 5 : 0) - 8 * (1 - Geo.Passage(15, 60, Distance(tgm, c)));
                f.standing = Geo.Borne(f.standing, 5, 95);

                bool cour = b.cours.Count > 0, libre = p.mitoyens.Count == 0; double prof = aire / Math.Max(4, p.principal?.Longueur ?? 8);
                f.type = b.illisible || lieu != null && lieu.reserve && lieu.batiment == f.id ? TypeBatiment.Reserve : aire < 8 ? TypeBatiment.Abri : aire < (b.source == "" ? 28 : 40) && !f.niveauxReels ? TypeBatiment.Annexe : f.destination == "hôtel" ? TypeBatiment.Hotel : f.destination == "public" ? TypeBatiment.Public
                    : f.destination is "technique" or "atelier" || quartiers.Dominant(w).nom.StartsWith("Le Bac") && aire > 420 ? TypeBatiment.Atelier : f.style == StyleArchi.Ruine ? TypeBatiment.Ruine
                    : f.style == StyleArchi.Etapes ? TypeBatiment.MaisonEtapes : f.style == StyleArchi.Italien && (cour && aire < 320 || !avenue && prof > 11 && aire < 260 && d.Chance("patio", 0.35)) ? TypeBatiment.MaisonPatio
                    : f.style is StyleArchi.Italien or StyleArchi.ArtDeco ? (libre && f.style == StyleArchi.ArtDeco && aire < 320 && !avenue ? TypeBatiment.Villa : niveauxQ > 2.6 && avenue || aire > 260 ? TypeBatiment.ImmeubleAncien : TypeBatiment.MaisonItalienne)
                    : f.style == StyleArchi.Moderne ? (aire > 620 ? TypeBatiment.LogementCollectif : libre && aire < 230 && !avenue ? TypeBatiment.Villa : TypeBatiment.ImmeubleModerne) : libre && aire < 230 && !avenue ? TypeBatiment.Villa : TypeBatiment.ImmeubleRecent;
                if (corr != null && Enum.TryParse(corr.type, true, out TypeBatiment ty)) f.type = ty;
                if (f.destination == "technique") f.notes.Add("lieu fermé ou technique : forme générale seulement, aspect inventé");
            }
        }

        /// <summary>2 à 5 bâtiments d'affilée du même constructeur : même plan, mêmes balcons, couleurs et histoire différentes.</summary>
        private void Groupes()
        {
            var taille = new Dictionary<long, int>();
            foreach (var f in fiches)
            {
                if (f.groupe != f.id || f.type is TypeBatiment.Reserve or TypeBatiment.Abri or TypeBatiment.Annexe or TypeBatiment.Ruine or TypeBatiment.Hotel or TypeBatiment.Public or TypeBatiment.Atelier) continue;
                if (!De(f).Chance("groupe", 0.22)) continue;
                int veut = De(f).Entier("groupe/taille", 2, 5), n = 1; var file = new Queue<FicheBatiment>(); file.Enqueue(f);
                while (file.Count > 0 && n < veut)
                {
                    var x = file.Dequeue(); var px = parcelles[x.id];
                    foreach (long v in voisins[x.id].OrderBy(v => v))
                    {
                        var o = parId[v]; var po = parcelles[v]; if (o.groupe != o.id || v == f.id || taille.ContainsKey(v) || !px.mitoyens.Contains(v) || o.rue != x.rue || o.niveauxReels != f.niveauxReels || o.lieu != "") continue;
                        double a = plan.Batiment(v).Aire / plan.Batiment(f.id).Aire, l = (po.principal?.Longueur ?? 0) / Math.Max(1, px.principal?.Longueur ?? 1); if (a < 0.6 || a > 1.6 || l < 0.75 || l > 1.35) continue;
                        o.groupe = f.id; o.style = f.style; o.type = f.type; o.annee = f.annee; taille[v] = 1; file.Enqueue(o); if (++n >= veut) break;
                    }
                }
                if (n > 1) taille[f.id] = n;
            }
        }

        // ----- Les hauteurs -----
        public static int NiveauxParFormule(double mediane, double typique, double choix) => (int)Math.Floor(0.5 * mediane + 0.3 * typique + 0.2 * choix + 0.5);
        private readonly Dictionary<long, int> nombre = new Dictionary<long, int>();
        public int NombreDeNiveaux(long id) => nombre[id];
        public int EcartMax(FicheBatiment f, FicheBatiment v) { var p = parcelles[f.id]; bool avenue = p.rue != null && p.rue.voie.classe <= ClasseVoie.Avenue; int q = (int)Math.Round(quartiers.Mixte(parts[f.id], x => x.ecartMax)); return Math.Max(1, avenue || q >= 2 ? 2 : 1); }

        private void Niveaux()
        {
            var parRue = fiches.Where(f => f.niveauxReels && f.rue != "").GroupBy(f => f.rue).ToDictionary(g => g.Key, g => { var l = g.Select(f => (double)plan.Batiment(f.id).niveauxReels).OrderBy(x => x).ToList(); return l.Count % 2 == 1 ? l[l.Count / 2] : (l[l.Count / 2 - 1] + l[l.Count / 2]) * 0.5; });
            foreach (var f in fiches)
            {
                var b = plan.Batiment(f.id); corrections.TryGetValue(f.id, out var corr);
                if (corr != null && corr.niveaux > 0) { nombre[f.id] = corr.niveaux; f.niveauxReels = true; continue; }
                if (b.niveauxReels > 0) { nombre[f.id] = b.niveauxReels; continue; }
                if (b.hauteurReelle > 0) { nombre[f.id] = Math.Max(1, (int)Math.Round((b.hauteurReelle - 1) / 3.3)); f.niveauxReels = true; continue; }
                double typique = quartiers.Mixte(parts[f.id], q => q.niveaux); bool avenue = parcelles[f.id].rue?.voie.classe == ClasseVoie.Avenue; double mediane = parRue.TryGetValue(f.rue, out var m) ? m : typique + (avenue ? 0.4 : parcelles[f.id].rue?.voie.classe >= ClasseVoie.Ruelle ? -0.4 : 0);
                (int bas, int haut) = Bornes(f.type); int choix = De(f, true).Entier("niveaux", bas, haut); int n = NiveauxParFormule(mediane, typique, choix);
                if (b.Aire < 60) n = Math.Min(n, 3); if (b.Aire < 35) n = Math.Min(n, 2); if (parcelles[f.id].enCoeurDIlot) n = Math.Min(n, 2);
                nombre[f.id] = (int)Geo.Borne(n, bas, haut);
            }
            // Une exception tous les trois îlots au maximum, toujours justifiée
            foreach (var trio in ilots.GroupBy(i => i.numero / 3))
            {
                var c = trio.SelectMany(i => i.batiments).Where(f => !f.niveauxReels && f.groupe == f.id && f.type is TypeBatiment.Hotel or TypeBatiment.ImmeubleRecent && plan.Batiment(f.id).source == "" && plan.Batiment(f.id).Aire > 110 && !parcelles[f.id].enCoeurDIlot).OrderByDescending(f => De(f).T("exception")).FirstOrDefault(); if (c == null || !De(c).Chance("exception/oui", 0.6)) continue;
                exceptions.Add(c.id); ilotDe[c.id].exception = true; nombre[c.id] = Math.Min(nombre[c.id] + De(c).Entier("exception/plus", 1, 2), 8); c.notes.Add("plus haut que ses voisins, exprès : " + (c.type == TypeBatiment.Hotel ? "hôtel" : "immeuble récent"));
            }
            // Majorité de logements en rez-de-chaussée, d'architecture simple (PGES 2017, p. 21 et 26). Seulement les maisons inventées, et jamais celle qui ferait baisser un immeuble collé à elle
            foreach (var f in fiches)
            {
                if (f.niveauxReels || exceptions.Contains(f.id) || f.type is not (TypeBatiment.Villa or TypeBatiment.MaisonPatio or TypeBatiment.MaisonItalienne or TypeBatiment.MaisonEtapes) || plan.Batiment(f.id).Aire >= 260 || !De(f, true).Chance("rdc", quartiers.Mixte(parts[f.id], q => q.rdc))) continue;
                if (!voisins[f.id].Any(v => !Petit(parId[v]) && nombre[v] > 1 + EcartMax(parId[v], f))) nombre[f.id] = 1;
            }
            // La règle des voisins, jusqu'à ce que rien ne change. On ne baisse que les hauteurs inventées.
            RegleDesVoisins(fiches); Mesures();
            foreach (long x in exceptions) foreach (long v in voisins[x]) if (nombre[v] + EcartMax(parId[v], parId[x]) < nombre[x]) parId[v].notes.Add($"voisin d'un immeuble trop haut ({x}) : façade à l'ombre");
        }
        private void RegleDesVoisins(ICollection<FicheBatiment> qui)
        {
            for (bool encore = true; encore;)
            {
                encore = false;
                foreach (var f in qui)
                {
                    if (f.niveauxReels || exceptions.Contains(f.id)) continue; int n = nombre[f.id];
                    foreach (long v in voisins[f.id]) if (!Petit(parId[v])) n = Math.Min(n, nombre[v] + EcartMax(f, parId[v]));
                    foreach (long v in enFace[f.id]) if (!Petit(parId[v])) n = Math.Min(n, nombre[v] + 3);
                    if (n < nombre[f.id]) { nombre[f.id] = Math.Max(1, n); encore = true; }
                }
            }
        }
        /// <summary>Les hauteurs mesurées par satellite, dans les zones validées. En dernier : le reste de la ville a déjà tout décidé et ne bouge pas.</summary>
        private void Mesures()
        {
            var ici = fiches.Where(f => plan.complements.Dans(plan.Batiment(f.id).Centre)).ToList(); if (ici.Count == 0) return;
            foreach (var f in ici)
            {
                var b = plan.Batiment(f.id); int n = plan.complements.Niveaux(f.id, b.Centre); if (n == 0 || f.niveauxReels || b.illisible) continue;
                nombre[f.id] = n; f.niveauxReels = true; f.hauteurSource = "satellite"; f.notes.RemoveAll(x => x.StartsWith("plus haut que ses voisins")); exceptions.Remove(f.id); f.type = TypeSelonNiveaux(f.type, n, parcelles[f.id].mitoyens.Count == 0);
            }
            RegleDesVoisins(ici);
        }
        /// <summary>Une hauteur mesurée a raison contre un type inventé : une villa de quatre étages est un immeuble.</summary>
        public static TypeBatiment TypeSelonNiveaux(TypeBatiment t, int n, bool libre)
        {
            if (t is TypeBatiment.Reserve or TypeBatiment.Atelier or TypeBatiment.Abri or TypeBatiment.Annexe or TypeBatiment.Public or TypeBatiment.Hotel or TypeBatiment.Ruine or TypeBatiment.Chantier) return t;
            (int bas, int haut) = Bornes(t); if (n >= bas && n <= haut) return t;
            if (n < bas) return t == TypeBatiment.LogementCollectif && n >= 2 ? TypeBatiment.ImmeubleModerne : t == TypeBatiment.ImmeubleRecent && n == 2 ? TypeBatiment.ImmeubleModerne : libre ? TypeBatiment.Villa : TypeBatiment.MaisonItalienne;
            return n <= 5 && t is TypeBatiment.MaisonItalienne or TypeBatiment.MaisonPatio ? n == 3 ? TypeBatiment.MaisonItalienne : TypeBatiment.ImmeubleAncien : TypeBatiment.ImmeubleModerne;
        }
        /// <summary>Un abri ou une annexe ne force pas tout l'îlot à rester bas.</summary>
        public static bool Petit(FicheBatiment f) => f.type is TypeBatiment.Abri or TypeBatiment.Annexe or TypeBatiment.Reserve or TypeBatiment.Atelier or TypeBatiment.Ruine;
        public static (int, int) Bornes(TypeBatiment t)
        {
            switch (t) { case TypeBatiment.MaisonPatio: case TypeBatiment.Villa: return (1, 2); case TypeBatiment.MaisonItalienne: return (1, 3); case TypeBatiment.ImmeubleAncien: return (2, 5); case TypeBatiment.ImmeubleModerne: return (2, 7); case TypeBatiment.MaisonEtapes: return (1, 4); case TypeBatiment.LogementCollectif: return (4, 6); case TypeBatiment.ImmeubleRecent: return (3, 8); case TypeBatiment.Hotel: return (3, 8); case TypeBatiment.Public: return (1, 4); case TypeBatiment.Ruine: return (1, 3); case TypeBatiment.Chantier: return (2, 6); default: return (1, 1); }
        }

        private void Etats()
        {
            foreach (var f in fiches) f.etat = Geo.Borne(quartiers.Mixte(parts[f.id], q => q.etat) + 34 * De(f).Cloche("etat") + (f.style == StyleArchi.Recent ? 22 : f.style == StyleArchi.Etapes ? -6 : 0) + (f.standing - 50) * 0.25, 8, 98);
            foreach (var f in fiches.Where(f => f.type == TypeBatiment.Ruine)) f.etat = 5 + 8 * De(f).T("etat/ruine");
            for (bool encore = true; encore;) { encore = false; foreach (var f in fiches) { if (f.type is TypeBatiment.Ruine or TypeBatiment.Chantier) continue; foreach (long v in voisins[f.id]) { var o = parId[v]; if (o.type is TypeBatiment.Ruine or TypeBatiment.Chantier) continue; if (f.etat > o.etat + 35 + 1e-6) { f.etat = o.etat + 35; encore = true; } } } }
        }

        // ----- Les couleurs : une dominante par rue, deux secondaires, un accent -----
        public readonly Dictionary<long, int> teinte = new Dictionary<long, int>();
        private void Couleurs()
        {
            foreach (var f in fiches)
            {
                var d = De(f); var q = quartiers.Dominant(parts[f.id]); long rue = Texte(f.rue + "|" + q.nom); var rang = Rangs(rue, "teinte", q.teintes, q.poidsTeintes); double t = d.T("couleur/famille");
                string famille = f.style == StyleArchi.Etapes && d.Chance("couleur/brut", 0.18) ? "ciment" : rang[Math.Min(rang.Length - 1, t < 0.55 ? 0 : t < 0.75 ? 1 : t < 0.9 ? 2 : 3)]; if (f.style == StyleArchi.Recent && famille is "ocre" or "rose") famille = "blanc";
                corrections.TryGetValue(f.id, out var corr); if (!string.IsNullOrEmpty(corr?.couleur) && Palette.De(Palette.Murs, corr.couleur).Count > 0) famille = corr.couleur;
                var l = Palette.De(Palette.Murs, famille); int k = d.Entier("couleur", 0, l.Count - 1); var prises = new HashSet<int>(voisins[f.id].Where(teinte.ContainsKey).Select(v => teinte[v]));
                for (int i = 0; i < l.Count && prises.Contains(l[(k + i) % l.Count]); i++) if (i == l.Count - 1) { l = Palette.De(Palette.Murs, "blanc"); k = d.Entier("couleur/secours", 0, l.Count - 1); }
                for (int i = 0; i < l.Count; i++) if (!prises.Contains(l[(k + i) % l.Count])) { k += i; break; }
                teinte[f.id] = l[k % l.Count];
                // Les menuiseries : deux couleurs dominantes par rue
                var rm = Rangs(rue, "menuiserie", Palette.FamillesMenuiserie, q.menuiseries); double tm = d.T("menuiserie/famille"); string fm = tm < 0.5 ? rm[0] : tm < 0.8 ? rm[1] : tm < 0.93 ? rm[2] : rm[3]; if (f.style == StyleArchi.Recent) fm = d.Chance("menuiserie/recent", 0.55) ? "alu" : "anthracite"; if (f.style == StyleArchi.Moderne && d.Chance("menuiserie/moderne", 0.3)) fm = "alu";
                var lm = Palette.De(Palette.Menuiseries, fm); f.menuiserie = lm[d.Entier("menuiserie", 0, lm.Count - 1)];
                var lf = Palette.De(Palette.Menuiseries, d.Chance("ferronnerie/noir", 0.45) ? "noir" : fm is "alu" or "anthracite" ? "anthracite" : fm == "bois" ? "brun" : fm); f.ferronnerie = lf[d.Entier("ferronnerie", 0, lf.Count - 1)];
            }
        }
        public static long Texte(string s) { unchecked { ulong h = 14695981039346656037UL; foreach (char c in s) { h ^= c; h *= 1099511628211UL; } return (long)(h & 0x7FFFFFFFFFFFFFFFUL); } }
        private static string[] Rangs(long id, string decision, string[] noms, double[] poids) => noms.Select((n, i) => (n, p: Math.Pow(HasardStable.Tirage(id, decision + "/" + n), 1 / Math.Max(0.01, poids[i])))).OrderByDescending(x => x.p).ThenBy(x => x.n, StringComparer.Ordinal).Select(x => x.n).ToArray();
        public double DistanceAvenue(P2 p) => Distance(avenues, p); public double DistanceTgm(P2 p) => Distance(tgm, p);
        public double PartDeCommerces(FicheBatiment f) { var p = parcelles[f.id]; if (p.rue == null) return 0; string r = p.rue.voie.nom ?? ""; if (p.rue.voie.classe == ClasseVoie.Avenue || quartiers.tous.Any(q => q.rues.Contains(r) && q.enseignes >= 0.75)) return 0.75; if (p.rue.voie.classe == ClasseVoie.Importante) return 0.55; if (p.rue.voie.classe >= ClasseVoie.Ruelle || p.rue.espace < 4.5) return 0.03; P2 c = p.bat.Centre; return plan.lieux.Any(l => !l.ecarte && l.type is "gare" or "marché" && P2.Distance(l.p, c) < 110) || p.principal.place ? 0.45 : 0.10; }
    }
}
