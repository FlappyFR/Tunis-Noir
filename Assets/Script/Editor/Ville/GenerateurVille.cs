using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using TunisNoir.Ville;
using UnityEditor;
using UnityEngine;
using Coupe = TunisNoir.Ville.Decoupe;

/// <summary>
/// Des décisions aux fichiers : un fichier texte par carré de 100 m (docs/BATIMENTS.md, partie 16). Ce qui est déjà sauvegardé ne change jamais tout seul :
/// il faut le demander, et un bâtiment verrouillé ou fait à la main refuse toujours.
/// </summary>
public static class GenerateurVille
{
    public const string Dossier = "Assets/Ville/", Reglages = Dossier + "ReglagesVille.asset", Catalogue = Dossier + "Pieces/Catalogue.asset", Loin = Dossier + "Fiches/ville.loin", Rapport = "docs/Cartes/RAPPORT_VILLE.md";
    /// <summary>La zone de test : l'avenue Roosevelt et la place à côté.</summary>
    public static readonly Rect ZoneDeTest = Rect.MinMaxRect(-178.4f, -166.5f, 178.4f, 166.5f);

    /// <summary>La porte du hall : le seuil, et la direction de la rue. Faux si le bâtiment n'en a pas.</summary>
    public static bool Porte(FicheBatiment f, out Vector3 seuil, out Vector3 dehors)
    {
        seuil = dehors = Vector3.zero; if (f.bloc) return false; var o = f.ouvertures.Where(x => x.niveau == 0 && x.Porte && x.etat != "muree").OrderBy(x => x.piece == "hall" ? 0 : 1).ThenBy(x => x.s).FirstOrDefault(); if (o == null) return false;
        var m = f.Murs()[o.mur]; P2 u = (m.b - m.a).Unite, n = u.Droite, p = m.a + u * o.s; seuil = new Vector3((float)p.x, (float)VilleCalculee.Sol().Seuil(f), (float)p.z); dehors = new Vector3((float)n.x, 0f, (float)n.z); return true;
    }
    public static bool DansLaZone(PlanVille p, FicheBatiment f) { P2 c = p.Batiment(f.id).Centre; return ZoneDeTest.Contains(new Vector2((float)c.x, (float)c.z)); }

    /// <summary>refaire : les bâtiments dont on veut remplacer la fiche sauvegardée. Les autres gardent la leur, mot pour mot.</summary>
    public static string Generer(Func<FicheBatiment, bool> detail, Func<FicheBatiment, bool> refaire)
    {
        var plan = VilleCalculee.Plan(); var ville = VilleCalculee.Ville(); var sauvees = VilleCalculee.Sauvees(); var parCarre = new SortedDictionary<(int, int), List<FicheBatiment>>(); int nouveaux = 0, gardes = 0, blocs = 0;
        foreach (var f in ville.fiches)
        {
            FicheBatiment g; bool deja = sauvees.TryGetValue(f.id, out var s); if (deja && (s.verrou || s.faitMain || !s.bloc && !refaire(s))) { g = s; gardes++; } else if (detail(f)) { g = deja ? Reprendre(s, f) : f; nouveaux++; } else { g = Bloc(f); blocs++; }
            P2 c = plan.Batiment(f.id).Centre; var k = ((int)Math.Floor(c.x / SolVille.Carre), (int)Math.Floor(c.z / SolVille.Carre)); if (!parCarre.TryGetValue(k, out var l)) parCarre[k] = l = new List<FicheBatiment>(); l.Add(g);
        }
        // Les carrés sans bâtiment existent aussi : il y a du sol, une plage, une route
        var terre = Coupe.Et(VilleCalculee.Sol().solide, plan.Ville); Bornes(plan, out int x0, out int z0, out int x1, out int z1); for (int x = x0; x <= x1; x++) for (int z = z0; z <= z1; z++) if (!parCarre.ContainsKey((x, z)) && ToucheLaTerre(terre, x, z)) parCarre[(x, z)] = new List<FicheBatiment>();

        Directory.CreateDirectory(VilleCalculee.Fiches); EcrireGarages(parCarre.Values.SelectMany(l => l)); var noms = new HashSet<string>(); int ecrits = 0;
        foreach (var kv in parCarre) { string nom = CarreVille.Nom(new Vector2Int(kv.Key.Item1, kv.Key.Item2)); noms.Add(nom); ecrits += Ecrire(VilleCalculee.Fiches + nom + ".carre", Texte(kv.Key.Item1, kv.Key.Item2, kv.Value)) ? 1 : 0; }
        var enTrop = Directory.GetFiles(VilleCalculee.Fiches, "*.carre").Where(f => !noms.Contains(Path.GetFileNameWithoutExtension(f))).Select(f => f.Replace('\\', '/')).ToArray(); if (enTrop.Length > 0) AssetDatabase.DeleteAssets(enTrop, new List<string>()); // d'un coup : un par un, Unity relit tout le projet à chaque fois
        Ecrire(Loin, "# Les carrés dont on voit la silhouette de loin\n" + string.Join("\n", noms.OrderBy(n => n, StringComparer.Ordinal)) + "\n"); VilleCalculee.Oublier(); return $"{nouveaux} bâtiments générés, {gardes} gardés, {blocs} blocs gris, {parCarre.Count} carrés dont {ecrits} réécrits";
    }

    /// <summary>Change une seule fiche sauvegardée, sans rien recalculer. Rend le problème, ou "".</summary>
    public static string Modifier(long id, Action<FicheBatiment> quoi)
    {
        foreach (var chemin in Directory.GetFiles(VilleCalculee.Fiches, "*.carre"))
        {
            var lignes = File.ReadAllLines(chemin); if (Array.IndexOf(lignes, "== " + id.ToString(CultureInfo.InvariantCulture)) < 0) continue; var c = ImportCarre.Carre(lignes, chemin); var l = FicheBatiment.Lire(lignes); quoi(l.First(f => f.id == id)); Ecrire(chemin, Texte(c.x, c.y, l)); return "";
        }
        return $"Le bâtiment {id} n'est dans aucun carré.";
    }

    /// <summary>Une nouvelle génération garde les retouches, les relances et l'histoire du jeu.</summary>
    private static FicheBatiment Reprendre(FicheBatiment avant, FicheBatiment f) { f.relances = avant.relances; f.retouches = avant.retouches; f.ouvertureJeu = avant.ouvertureJeu; if (avant.etatJeu != "habite") f.etatJeu = avant.etatJeu; Retouches.Appliquer(f); return f; }
    private static FicheBatiment Bloc(FicheBatiment f)
    {
        var tous = Palette.De(Palette.Murs, "gris"); int gris = tous[HasardStable.Entier(f.id, "bloc/gris", 0, tous.Count - 1)]; var b = new FicheBatiment { forme = f.forme, formeOrigine = f.formeOrigine, usages = f.usages, id = f.id, rue = f.rue, numero = f.numero, quartier = f.quartier, type = f.type, style = f.style, destination = f.destination, annee = f.annee, niveauxReels = f.niveauxReels, hauteurReelle = f.hauteurReelle, contourSource = f.contourSource, hauteurSource = f.hauteurSource, lieu = f.lieu, contour = f.contour, cours = f.cours, bloc = true, muretHauteur = 0, etat = 60, standing = f.standing, distanceMer = f.distanceMer };
        b.niveaux.Add(new NiveauBati { bas = 0, hauteur = f.Haut, teinte = gris, enduit = "lisse" }); return b;
    }
    private static string Texte(int x, int z, List<FicheBatiment> l) { var s = new StringBuilder("# Un carré de 100 m de La Goulette. Fiches écrites par l'outil « Tunis Noir → Ville → Bâtiments ».\n# Contours : © les contributeurs d'OpenStreetMap, licence ODbL.\n"); s.Append("carre ").Append(x.ToString(CultureInfo.InvariantCulture)).Append(' ').Append(z.ToString(CultureInfo.InvariantCulture)).Append('\n'); foreach (var f in l.OrderBy(f => f.id)) f.Ecrire(s); return s.ToString(); }
    internal static bool Ecrire(string chemin, string texte) { texte = texte.Replace("\r\n", "\n"); if (File.Exists(chemin) && File.ReadAllText(chemin) == texte) return false; File.WriteAllText(chemin, texte, new UTF8Encoding(false)); return true; }
    private static void EcrireGarages(IEnumerable<FicheBatiment> l)
    {
        var s = new StringBuilder("x,z\n"); var I = CultureInfo.InvariantCulture; foreach (var f in l.OrderBy(f => f.id)) { var m = f.Murs(); foreach (var o in f.ouvertures.Where(o => o.Vehicule && o.niveau == 0 && o.mur < m.Count)) { P2 u = (m[o.mur].b - m[o.mur].a).Unite, q = m[o.mur].a + u * o.s + u.Droite * 0.6; s.Append(q.x.ToString("0.00", I)).Append(',').Append(q.z.ToString("0.00", I)).Append('\n'); } } Ecrire(VilleCalculee.Garages, s.ToString());
    }
    private static void Bornes(PlanVille p, out int x0, out int z0, out int x1, out int z1) { double ax = 1e9, az = 1e9, bx = -1e9, bz = -1e9; foreach (var b in p.batiments) foreach (var q in b.contour) { ax = Math.Min(ax, q.x); az = Math.Min(az, q.z); bx = Math.Max(bx, q.x); bz = Math.Max(bz, q.z); } x0 = (int)Math.Floor(ax / 100) - 1; z0 = (int)Math.Floor(az / 100) - 1; x1 = (int)Math.Floor(bx / 100) + 1; z1 = (int)Math.Floor(bz / 100) + 1; }
    private static bool ToucheLaTerre(Clipper2Lib.Paths64 terre, int x, int z) { var boite = new Clipper2Lib.Rect64((long)(x * 100 * Coupe.Echelle), (long)(z * 100 * Coupe.Echelle), (long)((x + 1) * 100 * Coupe.Echelle), (long)((z + 1) * 100 * Coupe.Echelle)); return Clipper2Lib.Clipper.RectClip(boite, terre).Count > 0; }

    // ----- Les menus et la suite des étapes -----
    [MenuItem("Tunis Noir/Ville/Générer la zone de test")]
    public static void ZoneDeTestSeule() { string r = Generer(f => DansLaZone(VilleCalculee.Plan(), f), f => false); AssetDatabase.Refresh(); Relier(); Debug.Log(r); }

    /// <summary>Toute la ville en blocs gris, chacun avec ce qu'il est. Les bâtiments verrouillés ou faits à la main ne bougent pas.</summary>
    [MenuItem("Tunis Noir/Ville/Toute la ville en blocs gris")]
    public static void ToutEnGris() { VilleCalculee.OublierLesDecisions(); string r = Generer(f => false, f => true); AssetDatabase.Refresh(); Relier(); RegistreLieux.Ecrire(); Debug.Log(r); }

    /// <summary>Le catalogue, les réglages et les adresses, à jour avec ce qui existe dans le projet.</summary>
    [MenuItem("Tunis Noir/Ville/Relier les pièces et les carrés")]
    public static void Relier()
    {
        var r = Asset<ReglagesVille>(Reglages); bool detail = VilleCalculee.Sauvees().Values.Any(f => !f.bloc && !f.faitMain); r.catalogue = detail ? RelierLesPieces() : null; r.lieux = RegistreLieux.Remplir();
        r.loin = AssetDatabase.LoadAssetAtPath<LoinVille>(Loin); r.carres = Directory.GetFiles(VilleCalculee.Fiches, "*.carre").Select(f => Path.GetFileNameWithoutExtension(f).Split('_')).Select(c => new Vector2Int(int.Parse(c[1], CultureInfo.InvariantCulture), int.Parse(c[2], CultureInfo.InvariantCulture))).OrderBy(c => c.x).ThenBy(c => c.y).ToArray();
        MatieresDeVille.Relier(r, detail); FabriqueReseau.Ecrire(); r.Appliquer(); EditorUtility.SetDirty(r); AdressesVille.Mettre(r); AssetDatabase.SaveAssets();
    }
    /// <summary>Les pièces ne servent qu'aux bâtiments détaillés : en blocs gris, le jeu ne les charge pas.</summary>
    private static CataloguePieces RelierLesPieces()
    {
        var cat = Asset<CataloguePieces>(Catalogue); var table = ImportPieces.Lire(); var l = new List<PieceArchi>();
        foreach (var g in AssetDatabase.FindAssets("t:Model", new[] { "Assets/Ville/Pieces" }).Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p, StringComparer.Ordinal)) foreach (var m in AssetDatabase.LoadAllAssetsAtPath(g).OfType<Mesh>().OrderBy(m => m.name, StringComparer.Ordinal)) { string b = Path.GetFileNameWithoutExtension(g); table.TryGetValue(b, out var t); string nom = m.name == b && b.EndsWith("_Seg050") ? b.Substring(0, b.Length - 7) + "*1" : m.name; l.Add(new PieceArchi { nom = nom, categorie = t?.categorie ?? "", famille = b.Split('_').Skip(1).FirstOrDefault() ?? "", maillage = m, taille = m.bounds.size, triangles = (int)(m.lodCount > 1 ? m.GetLod(0, 0).indexCount : m.GetIndexCount(0)) / 3, classe = ImportCarre.Classe(nom) }); }
        cat.pieces = l.ToArray(); EditorUtility.SetDirty(cat); return cat;
    }
    internal static T Asset<T>(string p) where T : ScriptableObject { var a = AssetDatabase.LoadAssetAtPath<T>(p); if (a == null) { Directory.CreateDirectory(Path.GetDirectoryName(p)); a = ScriptableObject.CreateInstance<T>(); AssetDatabase.CreateAsset(a, p); } return a; }
}

/// <summary>Les matières partagées, créées une fois. Les distances de fondu viennent des réglages.</summary>
public static class MatieresDeVille
{
    public const string PileFacades = "Assets/Ville/Matieres/facades.matieres", PileSols = "Assets/Ville/Matieres/sols.matieres";
    /// <summary>detail : les images des façades ne sont reliées que si un bâtiment détaillé s'en sert.</summary>
    public static void Relier(ReglagesVille r, bool detail)
    {
        Directory.CreateDirectory(MatieresVille.Dossier); var facade = detail ? Pile(PileFacades) : new UnityEngine.Object[0]; var sols = Pile(PileSols); var palette = facade.OfType<Texture2D>().FirstOrDefault(t => t.name == "Palette");
        Material M(string nom, string shader, UnityEngine.Object[] pile) { string p = MatieresVille.Dossier + nom + ".mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(p); var s = Shader.Find(shader); if (m == null) { m = new Material(s) { name = nom, enableInstancing = false }; AssetDatabase.CreateAsset(m, p); } if (m.shader != s) m.shader = s; if (pile != null) { m.SetTexture("_Couleurs", pile.OfType<Texture2DArray>().FirstOrDefault(t => t.name != "Reliefs")); m.SetTexture("_Reliefs", pile.OfType<Texture2DArray>().FirstOrDefault(t => t.name == "Reliefs")); m.SetTexture("_Reglages", pile.OfType<Texture2D>().FirstOrDefault(t => t.name == "Réglages")); } if (palette != null && m.HasProperty("_Palette")) m.SetTexture("_Palette", palette); EditorUtility.SetDirty(m); return m; }
        const string F = "TunisNoir/FacadeTunis", V = "TunisNoir/VitreTunis", S = "TunisNoir/SolTunis", B = "TunisNoir/BlocGris"; r.bloc = M("Bloc", B, null); r.blocVolume = M("Bloc volume", B, null); r.blocLoin = M("Bloc loin", B, null); r.sol = M("Sol", S, sols); r.solPres = M("Sol pres", S, sols); r.solLoin = M("Sol loin", S, sols);
        if (!detail) { r.facade = r.facadePres = r.facadePetits = r.facadeObjets = r.facadeSimple = r.facadeVolume = r.facadeLoin = r.facadeBloc = r.vitre = r.vitrePres = r.vitreSimple = null; return; }
        r.facade = M("Facade", F, facade); r.facadePres = M("Facade pres", F, facade); r.facadePetits = M("Facade petits objets", F, facade); r.facadeObjets = M("Facade objets", F, facade); r.facadeSimple = M("Facade simple", F, facade); r.facadeVolume = M("Facade volume", F, facade); r.facadeLoin = M("Facade loin", F, facade); r.facadeBloc = M("Facade bloc", F, facade);
        r.vitre = M("Vitre", V, null); r.vitrePres = M("Vitre pres", V, null); r.vitreSimple = M("Vitre simple", V, null);
    }
    /// <summary>Une matière sans image, créée une seule fois.</summary>
    public static Material Simple(string nom, string shader) { Directory.CreateDirectory(MatieresVille.Dossier); string p = MatieresVille.Dossier + nom + ".mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(p); if (m == null) { m = new Material(Shader.Find(shader)) { name = nom }; AssetDatabase.CreateAsset(m, p); } return m; }
    /// <summary>Unity donne à l'objet principal, la pile de couleurs, le nom du fichier.</summary>
    private static UnityEngine.Object[] Pile(string p) { var l = AssetDatabase.LoadAllAssetsAtPath(p); if (l.OfType<Texture2DArray>().Count() != 2) Debug.LogError(p + " : il faut une pile de couleurs et une pile de reliefs."); return l; }
}
