using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using TunisNoir.Ville;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Prépare chaque pièce de la bibliothèque à son arrivée dans le projet (docs/BATIMENTS.md, partie 2) : un seul maillage, l'origine au milieu en bas,
/// l'avant vers la rue, la matière et la teinte notées dans les sommets. Le fichier FBX d'origine n'est jamais modifié.
/// </summary>
public class ImportPieces : AssetPostprocessor
{
    public const string Dossier = "Assets/Ville/Pieces/", Table = Dossier + "pieces.csv";
    /// <summary>Longueurs partagées des garde-corps et murets, en segments de 50 cm.</summary>
    public static readonly int[] Longueurs = ConstructeurNoyau.Longueurs;
    private bool Nous => assetPath.StartsWith(Dossier) && assetPath.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase);
    public override uint GetVersion() => 10;

    private void OnPreprocessModel()
    {
        if (!Nous) return; var m = (ModelImporter)assetImporter; m.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription; m.materialLocation = ModelImporterMaterialLocation.InPrefab;
        m.importAnimation = m.importCameras = m.importLights = m.importBlendShapes = m.importVisibility = false; m.animationType = ModelImporterAnimationType.None; m.importTangents = ModelImporterTangents.None; m.importNormals = ModelImporterNormals.Import;
        m.isReadable = false; m.meshCompression = ModelImporterMeshCompression.Off; m.addCollider = false; m.generateSecondaryUV = false; m.preserveHierarchy = true; m.globalScale = 1f; m.useFileScale = true;
    }

    /// <summary>Ce que l'on sait d'une pièce : dimensions attendues et rôle. Écrit par l'inventaire à partir du manifeste de la bibliothèque.</summary>
    public class Ligne { public string nom, categorie; public Vector3 min, max; public float largeur, hauteur; }
    private static Dictionary<string, Ligne> table; private static DateTime lue;
    public static Dictionary<string, Ligne> Lire()
    {
        if (!File.Exists(Table)) return new Dictionary<string, Ligne>(); var d = File.GetLastWriteTimeUtc(Table); if (table != null && d == lue) return table; lue = d; var I = CultureInfo.InvariantCulture; table = new Dictionary<string, Ligne>();
        foreach (var l in File.ReadLines(Table).Skip(1)) { var c = l.Split(';'); if (c.Length < 10) continue; float F(int i) => float.Parse(c[i], I); table[c[0]] = new Ligne { nom = c[0], categorie = c[1], min = new Vector3(F(2), F(3), F(4)), max = new Vector3(F(5), F(6), F(7)), largeur = F(8), hauteur = F(9) }; }
        return table;
    }

    private void OnPostprocessModel(GameObject g)
    {
        if (!Nous) return; context.DependsOnSourceAsset(Table); string nom = Path.GetFileNameWithoutExtension(assetPath); if (!Lire().TryGetValue(nom, out var ligne)) { context.LogImportError($"{nom} n'est pas dans {Table}"); return; }
        var filtres = g.GetComponentsInChildren<MeshFilter>(true); var parLod = new SortedDictionary<int, List<MeshFilter>>();
        foreach (var f in filtres) { if (f.sharedMesh == null || f.name.StartsWith("UCX") || f.name.Contains(".ANC.")) continue; var k = Regex.Match(f.name, @"_LOD(\d)"); int n = k.Success ? int.Parse(k.Groups[1].Value) : 0; if (!parLod.TryGetValue(n, out var l)) parLod[n] = l = new List<MeshFilter>(); l.Add(f); }
        if (parLod.Count == 0) { context.LogImportError($"{nom} : aucun maillage"); return; }

        // L'export a pu tourner la pièce : on garde le sens qui redonne les dimensions du manifeste
        var tours = new[] { Quaternion.identity, Quaternion.Euler(0, 180, 0), Quaternion.Euler(-90, 0, 0), Quaternion.Euler(-90, 180, 0), Quaternion.Euler(90, 0, 0), Quaternion.Euler(90, 180, 0) }; Matrix4x4 repere = default; float mieux = float.MaxValue; var racine = g.transform.worldToLocalMatrix;
        foreach (var t in tours) { var b = new Bounds(); bool deja = false; var m = Matrix4x4.Rotate(t); foreach (var f in parLod.First().Value) { var tout = m * racine * f.transform.localToWorldMatrix; var v = f.sharedMesh.vertices; for (int i = 0; i < v.Length; i += Mathf.Max(1, v.Length / 4000)) { var p = tout.MultiplyPoint3x4(v[i]); if (!deja) { b = new Bounds(p, Vector3.zero); deja = true; } else b.Encapsulate(p); } } float e = (b.min - ligne.min).magnitude + (b.max - ligne.max).magnitude; if (e < mieux) { mieux = e; repere = m; } }
        if (mieux > 0.25f) context.LogImportWarning($"{nom} : dimensions différentes du manifeste ({mieux:0.00} m)");
        var piece = Fondre(nom, ligne, parLod, repere * racine, 1); piece.name = nom; context.AddObjectToAsset("piece", piece);
        if (nom.EndsWith("_Seg050")) foreach (int k in Longueurs) if (k > 1) { var r = Fondre(nom, ligne, parLod, repere * racine, k); r.name = nom.Substring(0, nom.Length - 7) + "*" + k; context.AddObjectToAsset("rang" + k, r); }
        // Le maillage d'origine et ses matières ne servent plus
        var mats = new HashSet<Material>(); foreach (var f in filtres) { if (f.TryGetComponent(out MeshRenderer r)) foreach (var m in r.sharedMaterials) if (m != null) mats.Add(m); if (f.sharedMesh != null) UnityEngine.Object.DestroyImmediate(f.sharedMesh, true); }
        foreach (var m in mats) if (!AssetDatabase.Contains(m)) UnityEngine.Object.DestroyImmediate(m, true);
        for (int i = g.transform.childCount - 1; i >= 0; i--) UnityEngine.Object.DestroyImmediate(g.transform.GetChild(i).gameObject); foreach (var c in g.GetComponents<Component>()) if (!(c is Transform)) UnityEngine.Object.DestroyImmediate(c);
        var filtre = g.AddComponent<MeshFilter>(); filtre.sharedMesh = piece; var rendu = g.AddComponent<MeshRenderer>(); var facade = AssetDatabase.LoadAssetAtPath<Material>(MatieresVille.Facade); var vitre = AssetDatabase.LoadAssetAtPath<Material>(MatieresVille.Vitre); context.DependsOnArtifact(MatieresVille.Facade); rendu.sharedMaterials = piece.subMeshCount > 1 ? new[] { facade, vitre } : new[] { facade };
    }

    /// <summary>Le numéro de matière et la façon de teinter, pour chaque nom de la bibliothèque.</summary>
    private static (int tranche, int teinte) Matiere(string m, string categorie, bool platre)
    {
        const int Mur = CodesTeinte.MurDeLObjet, Bois = CodesTeinte.MenuiserieDeLObjet, Non = CodesTeinte.Aucune; bool ouverture = categorie is "Windows" or "Doors" or "GarageDoors" or "Shutters", garde = categorie == "Railings";
        switch (m)
        {
            case "M_Aluminium": case "M_Aluminium_Dark": return (m == "M_Aluminium" ? Matieres.Alu : Matieres.AluSombre, ouverture && m == "M_Aluminium" ? Bois : Non);
            case "M_PVC_Shutter": return (Matieres.Volet, ouverture ? Bois : Non); case "M_Paint_Door": return (Matieres.Bois, Bois); case "M_Wood": return (Matieres.BoisClair, ouverture ? Bois : Non); case "M_Wood_Shutter": return (Matieres.BoisVolet, ouverture ? Bois : Non); case "M_Wood_Dark": return (Matieres.BoisFonce, categorie == "Doors" ? Bois : Non);
            case "M_Metal_Painted": return (Matieres.Metal, ouverture || garde ? Bois : Non); case "M_Metal_Dark": return (Matieres.MetalSombre, garde && !platre ? Bois : Non); case "M_Metal_Galvanized": return (Matieres.Tole, Non);
            case "M_Wall_Plaster": return (Matieres.Lisse, ouverture ? Non : Mur); case "M_Wall_Plaster_Accent": return (Matieres.Taloche, ouverture ? Non : Mur); case "M_Plaster_Trim": return (Matieres.Moulure, ouverture ? Non : Mur); case "M_Plaster_Patch": return (Matieres.Ciment, Non);
            case "M_Brick": return (Matieres.Brique, Non); case "M_Concrete": return (Matieres.Beton, Non); case "M_Stone": return (Matieres.Pierre, Non); case "M_Tile_Deco": return (Matieres.Carreaux, Non); case "M_Tile_Floor": return (Matieres.ToitCarreaux, Non); case "M_Tile_Roof": return (Matieres.Tuiles, Non); case "M_Roof_Membrane": return (Matieres.ToitGris, Non);
            case "M_Plastic": return (Matieres.Plastique, Non); case "M_Plastic_Tank": return (Matieres.Citerne, Non); case "M_Solar_Panel": return (Matieres.Panneau, Non); case "M_Light_Emissive": return (Matieres.Lampe, Non); default: return (Matieres.PlastiqueNoir, Non);
        }
    }

    private struct Sommet : IEquatable<Sommet> { public Vector3 p, n; public Vector2 uv; public Color32 m, c; public bool Equals(Sommet o) => p == o.p && n == o.n && uv == o.uv && m.Equals(o.m) && c.Equals(o.c); public override int GetHashCode() => unchecked(p.GetHashCode() * 397 ^ n.GetHashCode() * 31 ^ uv.GetHashCode() ^ m.r << 8 ^ m.g); }

    private static Mesh Fondre(string nom, Ligne ligne, SortedDictionary<int, List<MeshFilter>> parLod, Matrix4x4 repere, int fois)
    {
        bool ouverture = ligne.largeur > 0f, segment = nom.EndsWith("_Seg050"), toit = nom.StartsWith("ROOF_") && !segment || nom == "DET_GasBottle"; Vector3 milieu = (ligne.min + ligne.max) * 0.5f;
        // Dans ce repère, x va vers la gauche quand on regarde la façade depuis la rue
        Vector3 decale = ouverture ? new Vector3(ligne.largeur * 0.5f, 0, 0) : segment ? new Vector3(0.25f, 0, 0) : toit ? new Vector3(-milieu.x, 0, -milieu.z) : Vector3.zero;
        Pentes.TryGetValue(nom, out float pente); var sommets = new List<Sommet>(); var plage = new List<(int debut, int nombre)>[] { new List<(int, int)>(), new List<(int, int)>() }; var indices = new[] { new List<int>(), new List<int>() }; int genre = Genre(nom);
        bool verre = parLod.Values.SelectMany(l => l).Any(f => f.TryGetComponent(out MeshRenderer r) && r.sharedMaterials.Any(m => m != null && m.name.StartsWith("M_Glass"))) && ouverture, platre = parLod.Values.SelectMany(l => l).Any(f => f.TryGetComponent(out MeshRenderer r) && r.sharedMaterials.Any(m => m != null && (m.name.Contains("Plaster") || m.name == "M_Concrete")));
        foreach (var paire in parLod)
        {
            var vus = new Dictionary<Sommet, int>(); int d0 = indices[0].Count, d1 = indices[1].Count;
            foreach (var f in paire.Value)
            {
                var me = f.sharedMesh; var mats = f.GetComponent<MeshRenderer>().sharedMaterials; var t = repere * f.transform.localToWorldMatrix; bool miroir = t.determinant < 0; var v = me.vertices; var n = me.normals; var uv = me.uv; var c = me.colors32;
                for (int s = 0; s < me.subMeshCount; s++)
                {
                    string mat = s < mats.Length && mats[s] != null ? mats[s].name : ""; mat = Regex.Replace(mat, @"(\.\d+| \(Instance\))$", ""); if (mat == "M_Interior") continue; bool vitre = verre && mat.StartsWith("M_Glass"); var (tranche, teinte) = Matiere(mat, ligne.categorie, platre); var tri = me.GetTriangles(s);
                    for (int k = 0; k < fois; k++) for (int i = 0; i < tri.Length; i += 3)
                        {
                            // Quelques faces de la bibliothèque ont une normale nulle ou à l'envers : elles seraient noires
                            Vector3 A = t.MultiplyPoint3x4(v[tri[i]]), B = t.MultiplyPoint3x4(v[tri[i + 1]]), C = t.MultiplyPoint3x4(v[tri[i + 2]]), plate = Vector3.Cross(B - A, C - A) * (miroir ? -1f : 1f); bool aire = plate.sqrMagnitude > 1e-12f; plate = plate.normalized;
                            for (int j = 0; j < 3; j++)
                            {
                                int a = tri[i + (miroir && j > 0 ? 3 - j : j)]; Vector3 p = t.MultiplyPoint3x4(v[a]) + decale; if (fois > 1) p.x += (k - (fois - 1) * 0.5f) * 0.5f; Vector3 no = n.Length > 0 ? t.MultiplyVector(n[a]).normalized : Vector3.up; if (aire && Vector3.Dot(no, plate) < 0.05f) no = plate; if (pente > 0f && p.y > -0.01f) { p.y -= pente * p.z; no = new Vector3(no.x, no.y, no.z + pente * no.y).normalized; } var w = c.Length > 0 ? c[a] : new Color32(0, 0, 0, 0);
                                // La vitre reçoit sa place dans l'ouverture ; le reste, des mètres
                                var q = new Sommet { p = p, n = no, uv = vitre ? new Vector2(p.x + ligne.largeur * 0.5f, p.y) : (uv.Length > 0 ? uv[a] : Vector2.zero) + new Vector2(k * 0.5f, 0), m = vitre ? new Color32((byte)genre, 0, (byte)(mat == "M_Glass_Frosted" ? 1 : 0), 0) : new Color32((byte)tranche, (byte)teinte, (byte)(verre ? 1 : 0), 0), c = vitre ? new Color32(0, 0, 0, 0) : new Color32(w.r, w.g, w.b, 0) };
                                if (!vus.TryGetValue(q, out int id)) { vus[q] = id = sommets.Count; sommets.Add(q); } indices[vitre ? 1 : 0].Add(id);
                            }
                        }
                }
            }
            plage[0].Add((d0, indices[0].Count - d0)); plage[1].Add((d1, indices[1].Count - d1));
        }
        int parties = indices[1].Count > 0 ? 2 : 1; for (int s = 0; s < parties; s++) for (int l = 1; l < plage[s].Count; l++) if (plage[s][l].nombre == 0) plage[s][l] = plage[s][l - 1];
        return MaillagesVille.Mesh(nom, sommets.Count, sommets.Select(s => s.p), sommets.Select(s => s.n), sommets.Select(s => s.uv), sommets.Select(s => s.m), sommets.Select(s => s.c), indices.Take(parties).ToArray(), plage.Take(parties).ToArray());
    }
    /// <summary>Ces auvents montent vers la rue dans la bibliothèque, alors que leurs supports descendent. On les redresse ici, sans toucher au fichier de l'équipe. Valeur : deux fois la pente mesurée.</summary>
    private static readonly Dictionary<string, float> Pentes = new Dictionary<string, float> { ["DET_Awning_Tiled"] = 0.656f, ["DET_Awning_Metal"] = 0.44f, ["DET_Awning_ShopFabric"] = 0.923f };
    private static int Genre(string nom) { if (nom.Contains("_WS60")) return 1; if (nom.Contains("_WN80")) return 2; if (nom.Contains("_WM120") || nom.Contains("_WL160")) return 3; if (nom.Contains("_WXL")) return 4; if (nom.Contains("_PF")) return 5; if (nom.Contains("_D1") || nom.Contains("_D2")) return 7; return 6; }
}

/// <summary>Les maillages de la ville, dans un format léger : positions exactes, le reste compressé (docs/BATIMENTS.md, partie 17).</summary>
public static class MaillagesVille
{
    private struct V { public Vector3 p; public sbyte nx, ny, nz, nw; public Vector2 uv; public Color32 m, c; }
    private static readonly VertexAttributeDescriptor[] Format = { new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3), new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm8, 4), new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2), new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.UNorm8, 4), new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4) };

    // L'ordre en mémoire est imposé par Unity : position, normale, couleur, uv0, uv1
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)] private struct Rang { public Vector3 p; public sbyte nx, ny, nz, nw; public Color32 c; public Vector2 uv; public Color32 m; }
    private static readonly VertexAttributeDescriptor[] Ordre = { Format[0], Format[1], Format[4], Format[2], Format[3] };
    private static sbyte S(float v) => (sbyte)Mathf.Clamp(Mathf.RoundToInt(v * 127f), -127, 127);

    public static Mesh Mesh(string nom, int n, IEnumerable<Vector3> p, IEnumerable<Vector3> no, IEnumerable<Vector2> uv, IEnumerable<Color32> m, IEnumerable<Color32> c, List<int>[] indices, List<(int debut, int nombre)>[] lods = null)
    {
        var v = new Rang[n]; using (var a = p.GetEnumerator()) using (var b = no.GetEnumerator()) using (var d = uv.GetEnumerator()) using (var e = m.GetEnumerator()) using (var f = c.GetEnumerator()) for (int i = 0; i < n; i++) { a.MoveNext(); b.MoveNext(); d.MoveNext(); e.MoveNext(); f.MoveNext(); v[i] = new Rang { p = a.Current, nx = S(b.Current.x), ny = S(b.Current.y), nz = S(b.Current.z), uv = d.Current, m = e.Current, c = f.Current }; }
        return Remplir(nom, v, indices, lods);
    }
    /// <summary>Du calcul au maillage. sansVide : null si la maille est vide.</summary>
    public static Mesh De(string nom, params Maille[] parties)
    {
        int n = parties.Sum(x => x.Sommets); if (parties.All(x => x.Triangles == 0)) return null; var v = new Rang[n]; int k = 0; var ind = new List<int>[parties.Length];
        for (int j = 0; j < parties.Length; j++) { var a = parties[j]; int d = k; for (int i = 0; i < a.Sommets; i++, k++) v[k] = new Rang { p = new Vector3(a.p[i * 3], a.p[i * 3 + 1], a.p[i * 3 + 2]), nx = S(a.n[i * 3]), ny = S(a.n[i * 3 + 1]), nz = S(a.n[i * 3 + 2]), uv = new Vector2(a.uv[i * 2], a.uv[i * 2 + 1]), m = new Color32(a.matiere[i * 2], a.matiere[i * 2 + 1], 0, 0), c = new Color32(a.couleur[i * 4], a.couleur[i * 4 + 1], a.couleur[i * 4 + 2], a.couleur[i * 4 + 3]) }; ind[j] = a.tri.Select(t => t + d).ToList(); }
        return Remplir(nom, v, ind, null);
    }
    private static Mesh Remplir(string nom, Rang[] v, List<int>[] indices, List<(int debut, int nombre)>[] lods)
    {
        var o = new Mesh { name = nom, indexFormat = v.Length > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 }; o.SetVertexBufferParams(v.Length, Ordre); o.SetVertexBufferData(v, 0, 0, v.Length); int total = indices.Sum(l => l.Count); o.SetIndexBufferParams(total, o.indexFormat); var tout = indices.SelectMany(l => l).ToArray();
        if (o.indexFormat == IndexFormat.UInt16) o.SetIndexBufferData(Array.ConvertAll(tout, x => (ushort)x), 0, 0, total); else o.SetIndexBufferData(tout, 0, 0, total);
        o.subMeshCount = indices.Length; int niveaux = lods == null ? 1 : lods.Max(l => l.Count); if (niveaux > 1) o.lodCount = niveaux; int d = 0;
        for (int s = 0; s < indices.Length; s++) { o.SetSubMesh(s, new SubMeshDescriptor(d, indices[s].Count)); if (niveaux > 1) o.SetLods(lods[s].Select(l => new MeshLodRange((uint)l.debut, (uint)l.nombre)).ToArray(), s); /* chaque niveau se compte depuis le début de sa sous-pièce */ d += indices[s].Count; }
        o.RecalculateBounds(); o.UploadMeshData(false); return o;
    }
}
