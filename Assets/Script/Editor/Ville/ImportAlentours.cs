using System.Collections.Generic;
using System.IO;
using System.Linq;
using TunisNoir.Ville;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;

/// <summary>Le fond de la mer, les côtes voisines et le Boukornine, à partir de Copernicus et d'EMODnet (docs/TERRAIN.md, parties 1, 4 et 5). Long la première fois, puis gardé par Unity.</summary>
[ScriptedImporter(6, "alentours")]
public class ImportAlentours : ScriptedImporter
{
    public const string Dossier = "docs/Cartes/Relief/", Terre = Dossier + "Copernicus_DSM_COG_10_N36_00_E010_00_DEM.tif", Mer = Dossier + "emodnet_golfe_de_tunis.tif";
    private const double Morceau = 800;

    public override void OnImportAsset(AssetImportContext ctx)
    {
        ctx.DependsOnCustomDependency(VilleCalculee.Dependance); var r = ScriptableObject.CreateInstance<AlentoursVille>(); ctx.AddObjectToAsset("alentours", r); ctx.SetMainObject(r); if (!File.Exists(Terre) || !File.Exists(Mer)) { ctx.LogImportError($"Il manque {Terre} ou {Mer}"); return; }
        var reglages = QuartiersLaGoulette.Reglages(); var terre = Relief.Lire(Terre); var a = new Alentours(VilleCalculee.Sol(), terre, Relief.Lire(Mer), reglages.min, reglages.max); var m = a.Construire();
        r.terres = ImportCarre.Garder(ctx, "terres", MaillagesVille.De("Terres voisines", m.terres)); r.boukornine = ImportCarre.Garder(ctx, "boukornine", MaillagesVille.De("Boukornine", m.boukornine));
        r.dehors = ImportCarre.Garder(ctx, "dehors", MaillagesVille.De("Hors de la ville", VilleCalculee.Sol().MaillerDehors()));
        r.fonds = Decouper(m.fond).Select(x => { var f = MaillagesVille.De("Fond " + x.nom, x.m); ctx.AddObjectToAsset("fond " + x.nom, f); return f; }).ToArray();
        r.echelles = a.Echelles().Select(e => new EchelleDeQuai { pied = new Vector3((float)e.p.x, -1.2f, (float)e.p.z), versLEau = new Vector3((float)e.versLEau.x, 0f, (float)e.versLEau.z), hauteur = (float)e.haut + 1.2f }).ToArray();
        P2 s = Alentours.Boukornine; double haut = 0; for (double x = -1500; x <= 1500; x += 30) for (double z = -1500; z <= 1500; z += 30) { P2 p = Alentours.Boukornine + new P2(x, z); double h = terre.Hauteur(p); if (h > haut) { haut = h; s = p; } } r.sommet = new Vector3((float)s.x, (float)haut, (float)s.z);
    }
    /// <summary>Le fond en morceaux de 800 m : la caméra ne dessine que ceux qu'elle voit.</summary>
    private static IEnumerable<(string nom, Maille m)> Decouper(Maille f)
    {
        var d = new SortedDictionary<(int, int), (Maille m, Dictionary<int, int> rang)>(); for (int i = 0; i < f.tri.Count; i += 3)
        {
            int a = f.tri[i], b = f.tri[i + 1], c = f.tri[i + 2]; double x = (f.p[a * 3] + f.p[b * 3] + f.p[c * 3]) / 3, z = (f.p[a * 3 + 2] + f.p[b * 3 + 2] + f.p[c * 3 + 2]) / 3; var k = ((int)System.Math.Floor(x / Morceau), (int)System.Math.Floor(z / Morceau)); if (!d.TryGetValue(k, out var q)) d[k] = q = (new Maille(), new Dictionary<int, int>());
            int S(int s) { if (q.rang.TryGetValue(s, out int r)) return r; return q.rang[s] = q.m.S(f.p[s * 3], f.p[s * 3 + 1], f.p[s * 3 + 2], f.n[s * 3], f.n[s * 3 + 1], f.n[s * 3 + 2], f.uv[s * 2], f.uv[s * 2 + 1], f.matiere[s * 2], f.matiere[s * 2 + 1], f.couleur[s * 4] / 255.0, f.couleur[s * 4 + 1] / 255.0, f.couleur[s * 4 + 2] / 255.0, f.couleur[s * 4 + 3] / 255.0); } q.m.T(S(a), S(b), S(c));
        }
        return d.Select(x => ($"{x.Key.Item1}_{x.Key.Item2}", x.Value.m));
    }
}
