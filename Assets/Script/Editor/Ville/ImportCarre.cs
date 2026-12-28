using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Clipper2Lib;
using TunisNoir.Ville;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;

/// <summary>
/// D'un fichier de fiches (.carre, du texte suivi par Git) aux maillages. Rien n'est tiré au sort ici : effacer le résultat et le refaire donne la même chose.
/// </summary>
[ScriptedImporter(23, "carre")]
public class ImportCarre : ScriptedImporter
{
    public override void OnImportAsset(AssetImportContext ctx)
    {
        ctx.DependsOnCustomDependency(VilleCalculee.Dependance); var lignes = File.ReadAllLines(ctx.assetPath); var carre = Carre(lignes, ctx.assetPath); var sol = VilleCalculee.Sol(); var r = ScriptableObject.CreateInstance<CarreVille>(); r.name = CarreVille.Nom(carre); r.carre = carre; ctx.AddObjectToAsset("carre", r); ctx.SetMainObject(r);
        P2 origine = new P2(carre.x * SolVille.Carre, carre.y * SolVille.Carre);

        var s = sol.Mailler(carre.x, carre.y); var tout = new Maille(); var sols = new List<SolDuCarre>();
        foreach (var kv in s.mailles.OrderBy(x => x.Key)) { tout.Ajouter(kv.Value); var dur = kv.Value; if (kv.Key == SolVille.Genre.Trottoir && s.rampes.Triangles > 0) { dur = new Maille(); dur.Ajouter(kv.Value); dur.Ajouter(s.rampes); } var c = Collision(kv.Key.ToString(), dur); ctx.AddObjectToAsset("sol/" + kv.Key, c); sols.Add(new SolDuCarre { genre = kv.Key.ToString(), collision = c }); }
        (r.creux, r.niveaux) = Creux(tout); tout.Ajouter(s.marques); r.sol = Garder(ctx, "sol", MaillagesVille.De("sol", tout)); r.sols = sols.ToArray();

        var modeles = new List<string>(); var rang = new Dictionary<string, int>(); var pieces = new List<PiecePosee>(); var batiments = new List<BatimentDuCarre>();
        foreach (var f in FicheBatiment.Lire(lignes))
        {
            try
            {
                double y0 = sol.Seuil(f); var k = new ConstructeurNoyau(f, origine, y0, sol.Hauteur).Construire(); string id = f.id.ToString(CultureInfo.InvariantCulture);
                var b = new BatimentDuCarre { id = f.id, adresse = Adresse(f), quartier = f.quartier, nature = f.bloc ? "bloc" : f.type.ToString(), metier = f.metier, genre = Usages.Principal(f), forme = f.forme, origine = Usages.Origine(f), lieux = f.usages.Select(u => u.genre).ToArray(), ouverture = f.ouvertureJeu, etat = f.etatJeu, bloc = f.bloc, premierePiece = pieces.Count, valeur = ConstructeurNoyau.Valeur(f.niveaux.Count > 0 ? f.niveaux[0].teinte : 0, f.usure, 100 - f.etat, 0, (int)(HasardStable.Graine(f.id, "decalage") & 0xFF)) };
                b.volume = Garder(ctx, id + "/volume", MaillagesVille.De("volume", k.volume)); b.collision = Collision("collision", k.collision); ctx.AddObjectToAsset(id + "/collision", b.collision); b.boite = b.volume.bounds;
                if (!f.bloc && !f.faitMain)
                {
                    b.murs = Garder(ctx, id + "/murs", MaillagesVille.De("murs", k.murs)); b.simple = Garder(ctx, id + "/simple", MaillagesVille.De("simple", k.simple)); if (k.vitres.Triangles > 0) b.vitres = Garder(ctx, id + "/vitres", MaillagesVille.De("vitres", k.vitres)); if (k.simpleVitres.Triangles > 0) b.simpleVitres = Garder(ctx, id + "/simple vitres", MaillagesVille.De("simple vitres", k.simpleVitres));
                    b.boite.Encapsulate(b.murs.bounds);
                    foreach (var p in k.pieces) { if (p.modele.StartsWith("vie:")) continue; if (!rang.TryGetValue(p.modele, out int m)) { rang[p.modele] = m = modeles.Count; modeles.Add(p.modele); } pieces.Add(new PiecePosee { modele = (ushort)m, classe = Classe(p.modele), p = new Vector3((float)p.x, (float)p.y, (float)p.z), angle = (float)p.angle, longueur = (float)p.longueur, valeur = p.valeur }); b.boite.Encapsulate(pieces[pieces.Count - 1].p); }
                }
                b.pieces = pieces.Count - b.premierePiece; batiments.Add(b);
            }
            catch (Exception e) { ctx.LogImportError($"Bâtiment {f.id} raté, les autres continuent : {e}"); }
        }
        r.batiments = batiments.ToArray(); r.pieces = pieces.ToArray(); r.modeles = modeles.ToArray();
    }

    /// <summary>Les flaques viennent du vrai maillage : même calcul que « Mesurer les creux de la route », carré par carré. L'eau s'en va par les bords du carré.</summary>
    private static (byte[], ushort[]) Creux(Maille m)
    {
        const int n = CarreVille.Cases; const float pas = CarteFlaques.Case; var h = new float[n * n]; for (int i = 0; i < h.Length; i++) h[i] = float.NaN;
        for (int t = 0; t < m.tri.Count; t += 3)
        {
            int a = m.tri[t] * 3, b = m.tri[t + 1] * 3, c = m.tri[t + 2] * 3; float ax = m.p[a] / pas - 0.5f, az = m.p[a + 2] / pas - 0.5f, bx = m.p[b] / pas - 0.5f, bz = m.p[b + 2] / pas - 0.5f, cx = m.p[c] / pas - 0.5f, cz = m.p[c + 2] / pas - 0.5f, aire = (bx - ax) * (cz - az) - (cx - ax) * (bz - az); if (Mathf.Abs(aire) < 1e-6f) continue;
            int i0 = Mathf.Max(0, Mathf.CeilToInt(Mathf.Min(ax, Mathf.Min(bx, cx)))), i1 = Mathf.Min(n - 1, Mathf.FloorToInt(Mathf.Max(ax, Mathf.Max(bx, cx)))), j0 = Mathf.Max(0, Mathf.CeilToInt(Mathf.Min(az, Mathf.Min(bz, cz)))), j1 = Mathf.Min(n - 1, Mathf.FloorToInt(Mathf.Max(az, Mathf.Max(bz, cz))));
            for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++) { float u = ((bx - i) * (cz - j) - (cx - i) * (bz - j)) / aire, v = ((cx - i) * (az - j) - (ax - i) * (cz - j)) / aire, w = 1f - u - v; if (u < -1e-4f || v < -1e-4f || w < -1e-4f) continue; float y = u * m.p[a + 1] + v * m.p[b + 1] + w * m.p[c + 1]; int k = j * n + i; if (float.IsNaN(h[k]) || y > h[k]) h[k] = y; }
        }
        for (int k = 0; k < h.Length; k++) if (h[k] < 0.05f) h[k] = float.NaN; // la mer et le bord de l'eau
        var r = FabriqueMeteo.Creux(h, n, n, out var eau); var o = new byte[r.Length]; var y0 = new ushort[r.Length]; bool un = false; for (int k = 0; k < r.Length; k++) { if ((o[k] = (byte)Mathf.Min(255, Mathf.RoundToInt(r[k] * 4f))) >= 4) un = true; y0[k] = (ushort)Mathf.Clamp(Mathf.RoundToInt(eau[k] * 1000f), 0, 65535); } return un ? (o, y0) : (new byte[0], new ushort[0]);
    }

    public static string Adresse(FicheBatiment f) => f.rue == "" ? "sans adresse" : f.numero > 0 ? $"{f.numero}, {f.rue}" : f.rue;
    public static Vector2Int Carre(string[] lignes, string chemin) { var l = lignes.FirstOrDefault(x => x.StartsWith("carre ")); if (l == null) throw new InvalidDataException(chemin + " : pas de ligne « carre x z »"); var c = l.Split(' '); return new Vector2Int(int.Parse(c[1], CultureInfo.InvariantCulture), int.Parse(c[2], CultureInfo.InvariantCulture)); }
    /// <summary>0 : petit, à moins de 30 m. 1 : normal. 2 : se voit de loin.</summary>
    public static byte Classe(string m) => m.StartsWith("DET_AC") || m.StartsWith("DET_Dish") || m.StartsWith("ROOF_") && !m.StartsWith("ROOF_Parapet") && m != "ROOF_RebarStub" && m != "ROOF_RoofHatch" ? (byte)2 : m.StartsWith("DET_") && !m.StartsWith("DET_Awning") ? (byte)0 : (byte)1;

    internal static Mesh Garder(AssetImportContext ctx, string id, Mesh m) { if (m == null) return null; Fermer(m); ctx.AddObjectToAsset(id, m); return m; }
    /// <summary>Plus lisible par le code : la copie en mémoire centrale disparaît.</summary>
    internal static void Fermer(Mesh m) { var o = new SerializedObject(m); o.FindProperty("m_IsReadable").boolValue = false; o.ApplyModifiedPropertiesWithoutUndo(); }
    private static Mesh Collision(string nom, Maille a)
    {
        // Les points au même endroit n'en font qu'un : la collision est plus légère, et une roue n'accroche pas les raccords
        var vus = new Dictionary<(int, int, int), int>(); var p = new List<Vector3>(); var t = new List<int>(); int S(int i) { var v = new Vector3(a.p[i * 3], a.p[i * 3 + 1], a.p[i * 3 + 2]); var k = (Mathf.RoundToInt(v.x * 1000f), Mathf.RoundToInt(v.y * 1000f), Mathf.RoundToInt(v.z * 1000f)); if (!vus.TryGetValue(k, out int q)) { vus[k] = q = p.Count; p.Add(v); } return q; }
        for (int i = 0; i < a.tri.Count; i += 3) { int x = S(a.tri[i]), y = S(a.tri[i + 1]), z = S(a.tri[i + 2]); if (x == y || y == z || x == z || Vector3.Cross(p[y] - p[x], p[z] - p[x]).sqrMagnitude < 1e-9f) continue; t.Add(x); t.Add(y); t.Add(z); }
        var m = new Mesh { name = nom, indexFormat = p.Count > 65535 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 }; m.SetVertices(p); m.SetTriangles(t, 0); return m;
    }
}

/// <summary>La ville entière vue de loin : une silhouette et un sol grossier par carré (fichier .loin).</summary>
[ScriptedImporter(11, "loin")]
public class ImportLoin : ScriptedImporter
{
    public override void OnImportAsset(AssetImportContext ctx)
    {
        ctx.DependsOnCustomDependency(VilleCalculee.Dependance); var r = ScriptableObject.CreateInstance<LoinVille>(); ctx.AddObjectToAsset("loin", r); ctx.SetMainObject(r); var sol = VilleCalculee.Sol(); var l = new List<CarreLoin>();
        foreach (var nom in File.ReadAllLines(ctx.assetPath).Where(x => x.StartsWith("carre_")))
        {
            string chemin = VilleCalculee.Fiches + nom.Trim() + ".carre"; ctx.DependsOnSourceAsset(chemin); if (!File.Exists(chemin)) continue; var lignes = File.ReadAllLines(chemin); var c = ImportCarre.Carre(lignes, chemin); P2 o = new P2(c.x * SolVille.Carre, c.y * SolVille.Carre); var tout = new Maille();
            foreach (var f in FicheBatiment.Lire(lignes)) { double y0 = 0; foreach (var p in f.contour) y0 = Math.Max(y0, sol.Base(p) + 0.2); tout.Ajouter(new ConstructeurNoyau(f, o, y0, sol.Hauteur).Construire().loin); }
            var gros = new Maille(); foreach (var m in sol.Mailler(c.x, c.y, 25).mailles.OrderBy(x => x.Key)) gros.Ajouter(m.Value);
            l.Add(new CarreLoin { carre = c, batiments = ImportCarre.Garder(ctx, nom + "/loin", MaillagesVille.De(nom + " loin", tout)), sol = ImportCarre.Garder(ctx, nom + "/sol", MaillagesVille.De(nom + " sol loin", gros)) });
        }
        r.carres = l.ToArray();
    }
}
