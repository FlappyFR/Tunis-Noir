using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using C = ContactVehicule;
using P = PieceVehicule;

/// <summary>
/// Prépare l'habitacle de la Carthago 406 pour un vrai conducteur : détache les pièces mobiles sur une COPIE des maillages
/// (Carthago406_Habitacle.asset), remplit la fiche du véhicule et branche le tout sur le prefab. Le fichier .fbx n'est jamais modifié.
/// Relançable sans risque : menu « Tunis Noir → Voitures → Préparer l'habitacle de la Carthago ».
/// </summary>
public static class PreparerCarthago
{
    private const string Dossier = "Assets/Vehicles/Carthago406/", Prefab = Dossier + "Carthago406.prefab", Modele = Dossier + "Carthago406.fbx",
                         Maillages = Dossier + "Carthago406_Habitacle.asset", Fiche = Dossier + "Carthago406_Fiche.asset";

    private class Morceau { public string nom, parent; public Mesh maillage; public Material[] matieres; public Vector3 pivot; }

    [MenuItem("Tunis Noir/Voitures/Préparer l'habitacle de la Carthago", priority = 80)]
    public static void Preparer()
    {
        var modele = AssetDatabase.LoadAssetAtPath<GameObject>(Modele).transform;
        var morceaux = new List<Morceau>();
        var restes = new Dictionary<string, Mesh>();

        // --- Intérieur ---
        var d = new Decoupe(modele, Trouver(modele, "Interior_LOD0"));
        void Prendre(string nom, string parent, Vector3 pivot, params (string m, Vector3 c)[] ilots)
        {
            var l = ilots.SelectMany(i => d.Prendre(i.m, i.c)).ToList();
            var mesh = d.Construire(nom, l, pivot, out var mats);
            morceaux.Add(new Morceau { nom = nom, parent = parent, maillage = mesh, matieres = mats, pivot = pivot });
        }
        const string I = "Interior";
        Prendre("Pedale_Accelerateur_LOD0", I, V(-0.24f, 0.615f, 0.855f), ("Steel", V(-0.240f, 0.481f, 0.804f)), ("Rubber", V(-0.240f, 0.310f, 0.740f)));
        Prendre("Pedale_Frein_LOD0", I, V(-0.39f, 0.55f, 0.80f), ("Steel", V(-0.390f, 0.465f, 0.775f)), ("Rubber", V(-0.390f, 0.350f, 0.740f)));
        Prendre("Pedale_Embrayage_LOD0", I, V(-0.50f, 0.56f, 0.80f), ("Steel", V(-0.500f, 0.476f, 0.775f)), ("Rubber", V(-0.500f, 0.360f, 0.740f)));
        Prendre("Commodo_L_LOD0", I, V(-0.415f, 0.772f, 0.368f), ("BlackPlastic", V(-0.468f, 0.780f, 0.361f)), ("BlackPlastic", V(-0.544f, 0.793f, 0.351f)));
        Prendre("Commodo_R_LOD0", I, V(-0.325f, 0.772f, 0.368f), ("BlackPlastic", V(-0.272f, 0.780f, 0.361f)), ("BlackPlastic", V(-0.196f, 0.793f, 0.351f)));
        Prendre("Bouton_Volume_LOD0", I, V(-0.080f, 0.621f, 0.476f), ("BlackPlastic", V(-0.080f, 0.621f, 0.476f)));
        Prendre("Bouton_Station_LOD0", I, V(0.080f, 0.621f, 0.476f), ("BlackPlastic", V(0.080f, 0.621f, 0.476f)));
        Prendre("Bouton_Detresse_LOD0", I, V(0f, 0.911f, 0.501f), ("RedPlastic", V(0f, 0.911f, 0.501f)));
        Prendre("Levier_LOD0", I, V(0f, 0.44f, 0.222f), ("Leather", V(0f, 0.665f, 0.204f)), ("Chrome", V(0f, 0.692f, 0.204f)), ("Chrome", V(0f, 0.602f, 0.213f)));
        Prendre("Soufflet_LOD0", I, V(0f, 0.44f, 0.22f), ("Leather", V(0f, 0.507f, 0.220f)), ("Leather", V(-0.001f, 0.486f, 0.220f)), ("Leather", V(0f, 0.511f, 0.219f)), ("Leather", V(0f, 0.536f, 0.220f)));
        Prendre("FreinAMain_LOD0", I, V(0f, 0.440f, -0.235f), ("Leather", V(0f, 0.470f, -0.116f)), ("Chrome", V(0f, 0.487f, 0.010f)));
        Prendre("Aiguille_Regime_LOD0", I, V(-0.428f, 0.897f, 0.460f), ("Light_GaugesRed", V(-0.444f, 0.896f, 0.459f)));
        Prendre("Aiguille_Vitesse_LOD0", I, V(-0.312f, 0.897f, 0.460f), ("Light_GaugesRed", V(-0.324f, 0.888f, 0.457f)));
        Prendre("Aiguille_Essence_LOD0", I, V(-0.495f, 0.872f, 0.454f), ("Light_GaugesRed", V(-0.492f, 0.879f, 0.454f)));
        Prendre("Aiguille_Temperature_LOD0", I, V(-0.245f, 0.872f, 0.454f), ("Light_GaugesRed", V(-0.246f, 0.879f, 0.455f)));
        Prendre("Retroviseur_LOD0", I, V(0f, 1.205f, 0.200f), ("BlackPlastic", V(0f, 1.186f, 0.188f)), ("Chrome", V(-0.002f, 1.185f, 0.175f)));
        Prendre("PareSoleil_L_LOD0", I, V(-0.300f, 1.245f, 0.128f), ("Headliner", V(-0.300f, 1.275f, 0.067f)));
        Prendre("PareSoleil_R_LOD0", I, V(0.300f, 1.245f, 0.128f), ("Headliner", V(0.300f, 1.275f, 0.067f)));
        // Contre le plafond, le pare-soleil n'a pas de dos : on le verrait à travers une fois baissé
        foreach (var m in morceaux.Where(m => m.nom.StartsWith("PareSoleil"))) DoublerLesFaces(m.maillage);
        int bouches = 0;
        foreach (float s in new[] { -0.3f, 0.3f }) bouches += d.Boucher("Headliner", new Bounds(V(s, 1.28f, 0.067f), V(0.42f, 0.2f, 0.24f)));
        Debug.Log($"Carthago : {bouches} trou(s) du plafond bouché(s) derrière les pare-soleil.");
        restes["Interior_LOD0"] = d.Reste("Interior_LOD0 (sans les pièces mobiles)");

        // --- Portières : volet de la poignée et loquet intérieur ---
        foreach (var (cote, s) in new[] { ("L", -1f), ("R", 1f) })
        {
            d = new Decoupe(modele, Trouver(modele, $"Door_{cote}_LOD0"));
            Prendre($"Poignee_{cote}_LOD0", $"Door_{cote}", V(s * 0.860f, 0.834f, -0.312f), ("CarPaint", V(s * 0.858f, 0.817f, -0.312f)));
            Prendre($"Loquet_{cote}_LOD0", $"Door_{cote}", V(s * 0.822f, 0.714f, 0.492f), ("Chrome", V(s * 0.819f, 0.714f, 0.458f)));
            restes[$"Door_{cote}_LOD0"] = d.Reste($"Door_{cote}_LOD0 (sans poignée ni loquet)");
        }

        // --- Sièges : le dossier s'incline, les rails restent au plancher ---
        foreach (var (nom, s) in new[] { ("Driver", -1f), ("Passenger", 1f) })
        {
            d = new Decoupe(modele, Trouver(modele, $"Seat_{nom}_LOD0"));
            Prendre($"Dossier_{nom}_LOD0", $"Seat_{nom}", V(s * 0.370f, 0.400f, -0.310f), ("Leather", V(s * 0.370f, 0.667f, -0.398f)), ("Leather", V(s * 0.370f, 1.058f, -0.590f)),
                    ("Chrome", V(s * 0.300f, 0.955f, -0.532f)), ("Chrome", V(s * 0.440f, 0.955f, -0.532f)));
            Prendre($"Rails_{nom}_LOD0", I, V(s * 0.370f, 0.221f, -0.100f), ("Steel", V(s * 0.560f, 0.221f, -0.100f)), ("Steel", V(s * 0.180f, 0.222f, -0.100f)));
            restes[$"Seat_{nom}_LOD0"] = d.Reste($"Seat_{nom}_LOD0 (sans dossier ni rails)");
        }

        var noir = Matiere(modele, "C406_BlackPlastic"); var chrome = Matiere(modele, "C406_Chrome");
        var surface = Decoupe.Surface(modele, r => !r.name.StartsWith("Glass"));

        // --- La clé n'existe pas dans le modèle : forme simple sur le côté droit de la colonne ---
        Vector3 serrure = V(-0.31f, 0.738f, 0.395f);
        if (Decoupe.Toucher(surface, V(-0.15f, 0.738f, 0.395f), Vector3.left, 0.3f, out var ps, out _)) serrure = ps;
        morceaux.Add(new Morceau { nom = "Clef_LOD0", parent = I, pivot = serrure, maillage = FormeClef(), matieres = new[] { chrome, noir } });
        morceaux.Add(new Morceau { nom = "PorteClefs_LOD0", parent = "Clef_LOD0", pivot = serrure + V(0.038f, -0.010f, 0f), maillage = FormePorteClefs(), matieres = new[] { chrome, noir } });

        // --- Le pendentif du rétroviseur : une khamsa et sa perle bleue ---
        morceaux.Add(new Morceau { nom = "Pendentif_LOD0", parent = I, pivot = V(-0.045f, 1.196f, 0.205f), maillage = FormePendentif(), matieres = new[] { noir, chrome, PerleBleue() } });

        Enregistrer(morceaux, restes);
        var fiche = RemplirLaFiche(surface, serrure);
        MesurerLeVolant(modele, fiche);
        Brancher(morceaux, restes, fiche);
        AssetDatabase.SaveAssets();
        Debug.Log($"Carthago : {morceaux.Count} pièces mobiles, {fiche.contacts.Count} points de contact.");
    }

    private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

    private static Transform Trouver(Transform racine, string nom) => racine.GetComponentsInChildren<Transform>(true).First(t => t.name == nom);

    private static Material Matiere(Transform racine, string nom) =>
        racine.GetComponentsInChildren<MeshRenderer>(true).SelectMany(r => r.sharedMaterials).First(m => m != null && m.name == nom);

    private static void DoublerLesFaces(Mesh m)
    {
        int n = m.vertexCount;
        T[] Deux<T>(T[] a) => a.Concat(a).ToArray();
        var tri = Enumerable.Range(0, m.subMeshCount).Select(s => m.GetTriangles(s)).ToArray();
        var (v, nor, tan, uv) = (m.vertices, m.normals, m.tangents, m.uv);
        m.vertices = Deux(v);
        m.normals = nor.Concat(nor.Select(x => -x)).ToArray();
        m.tangents = Deux(tan);
        m.uv = Deux(uv);
        for (int s = 0; s < tri.Length; s++)
        {
            var envers = new List<int>(tri[s]);
            for (int i = 0; i < tri[s].Length; i += 3) { envers.Add(tri[s][i] + n); envers.Add(tri[s][i + 2] + n); envers.Add(tri[s][i + 1] + n); }
            m.SetTriangles(envers, s);
        }
    }

    // Le cercle du volant : son rayon et l'épaisseur du boudin, d'après le maillage
    private static void MesurerLeVolant(Transform modele, FicheVehicule f)
    {
        var o = Trouver(modele, "SteeringWheel_LOD0");
        var v = o.GetComponent<MeshFilter>().sharedMesh.vertices;
        float dehors = v.Max(p => new Vector2(p.x, p.z).magnitude);
        var boudin = v.Where(p => new Vector2(p.x, p.z).magnitude > dehors - 0.006f).ToArray();
        f.hauteurDuCercle = boudin.Average(p => p.y);
        var bord = v.Where(p => new Vector2(p.x, p.z).magnitude > dehors - 0.04f && Mathf.Abs(p.y - f.hauteurDuCercle) < 0.03f).ToArray();
        f.rayonDuBoudin = (bord.Max(p => p.y) - bord.Min(p => p.y)) * 0.5f;
        f.rayonDuVolant = dehors - f.rayonDuBoudin;
    }

    // ------------------------------------------------------------------
    // Formes simples
    // ------------------------------------------------------------------

    private static Mesh FormeClef()
    {
        var f = new Formes();
        f.Cylindre(0, V(-0.004f, 0f, 0f), V(0.010f, 0f, 0f), 0.013f, 16);   // barillet
        f.Boite(0, V(0.016f, 0f, 0f), V(0.014f, 0.006f, 0.0022f));          // lame
        f.Boite(1, V(0.034f, 0f, 0f), V(0.026f, 0.022f, 0.0075f));          // tête en plastique
        return f.Maillage("Clef_LOD0");
    }

    private static Mesh FormePorteClefs()
    {
        var f = new Formes();
        f.Cylindre(0, V(0f, 0f, 0f), V(0f, -0.018f, 0f), 0.0013f, 8);
        f.Boite(0, V(0f, -0.034f, 0f), V(0.0018f, 0.032f, 0.010f));         // une autre clé
        f.Boite(1, V(0.0022f, -0.040f, 0.002f), V(0.0028f, 0.046f, 0.018f)); // plaquette
        return f.Maillage("PorteClefs_LOD0");
    }

    private static Mesh FormePendentif()
    {
        var f = new Formes();
        f.Cylindre(0, V(0f, 0f, 0f), V(0f, -0.086f, 0f), 0.0008f, 6);          // cordon
        f.Cylindre(2, V(0f, -0.078f, 0f), V(0f, -0.088f, 0f), 0.0058f, 14);    // perle
        f.Cylindre(1, V(0f, -0.088f, 0f), V(0f, -0.093f, 0f), 0.0014f, 8);
        f.Boite(1, V(0f, -0.103f, 0f), V(0.023f, 0.020f, 0.0022f));            // paume, doigts vers le bas
        foreach (var (x, h) in new[] { (-0.0070f, 0.017f), (0f, 0.021f), (0.0070f, 0.017f) }) f.Boite(1, V(x, -0.113f - h * 0.5f, 0f), V(0.0056f, h, 0.0022f));
        foreach (float s in new[] { -1f, 1f }) { f.Boite(1, V(s * 0.0140f, -0.108f, 0f), V(0.0052f, 0.014f, 0.0022f)); f.Boite(1, V(s * 0.0168f, -0.114f, 0f), V(0.0040f, 0.008f, 0.0022f)); }
        f.Cylindre(2, V(0f, -0.104f, -0.0019f), V(0f, -0.104f, 0.0019f), 0.0052f, 16); // l'œil, des deux côtés
        return f.Maillage("Pendentif_LOD0");
    }

    private static Material PerleBleue()
    {
        const string chemin = "Assets/Vehicles/Carthago406/C406_PerleBleue.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(chemin);
        if (m != null) return m;
        m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetColor("_BaseColor", new Color(0.02f, 0.13f, 0.55f));
        m.SetFloat("_Smoothness", 0.92f);
        AssetDatabase.CreateAsset(m, chemin);
        return m;
    }

    // ------------------------------------------------------------------
    // Fichiers
    // ------------------------------------------------------------------

    private static void Enregistrer(List<Morceau> morceaux, Dictionary<string, Mesh> restes)
    {
        // Les maillages déjà enregistrés gardent leur identité : le prefab et les scènes ne perdent rien
        var anciens = AssetDatabase.LoadAllAssetsAtPath(Maillages).OfType<Mesh>().ToDictionary(m => m.name);
        Mesh Garder(Mesh m)
        {
            if (anciens.TryGetValue(m.name, out var a))             {
                EditorUtility.CopySerialized(m, a);
                a.vertices = a.vertices; // sinon la carte graphique garde l'ancienne forme
                a.UploadMeshData(false);
                Object.DestroyImmediate(m);
                return a;
            }
            if (AssetDatabase.LoadMainAssetAtPath(Maillages) == null) AssetDatabase.CreateAsset(m, Maillages);
            else AssetDatabase.AddObjectToAsset(m, Maillages);
            return m;
        }
        foreach (var k in restes.Keys.ToList()) restes[k] = Garder(restes[k]);
        foreach (var m in morceaux) m.maillage = Garder(m.maillage);
        EditorUtility.SetDirty(AssetDatabase.LoadMainAssetAtPath(Maillages));
        AssetDatabase.SaveAssets();

    }

    private static void Brancher(List<Morceau> morceaux, Dictionary<string, Mesh> restes, FicheVehicule fiche)
    {
        var racine = PrefabUtility.LoadPrefabContents(Prefab);
        try
        {
            foreach (var (nom, maillage) in restes) Trouver(racine.transform, nom).GetComponent<MeshFilter>().sharedMesh = maillage;
            var lods = racine.GetComponent<LODGroup>().GetLODs();
            var proches = lods[0].renderers.Where(r => r != null).ToList();
            foreach (var m in morceaux)
            {
                var ancien = racine.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == m.nom);
                var o = ancien != null ? ancien.gameObject : new GameObject(m.nom, typeof(MeshFilter), typeof(MeshRenderer));
                var parent = Trouver(racine.transform, m.parent);
                o.transform.SetParent(parent, false);
                o.transform.SetPositionAndRotation(racine.transform.TransformPoint(m.pivot), racine.transform.rotation);
                o.layer = parent.gameObject.layer;
                o.GetComponent<MeshFilter>().sharedMesh = m.maillage;
                var r = o.GetComponent<MeshRenderer>();
                r.sharedMaterials = m.matieres;
                if (!proches.Contains(r)) proches.Add(r);
            }
            lods[0].renderers = proches.ToArray();
            racine.GetComponent<LODGroup>().SetLODs(lods);
            if (!racine.TryGetComponent<LectureConduite>(out _)) racine.AddComponent<LectureConduite>();
            if (!racine.TryGetComponent<Habitacle>(out var h)) h = racine.AddComponent<Habitacle>();
            var so = new SerializedObject(h);
            so.FindProperty("fiche").objectReferenceValue = fiche;
            so.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(racine, Prefab);
        }
        finally { PrefabUtility.UnloadPrefabContents(racine); }
    }

    // ------------------------------------------------------------------
    // Fiche
    // ------------------------------------------------------------------

    /// <summary>À droite du volant, au-dessus de l'écran de la radio, tourné vers le conducteur et un peu penché en arrière.</summary>
    [MenuItem("Tunis Noir/Téléphone/Support du téléphone dans la Carthago")]
    public static string SupportDuTelephone()
    {
        var f = AssetDatabase.LoadAssetAtPath<FicheVehicule>(Fiche);
        SupportDuTelephone(f);
        if (f.modele == "") (f.connectee, f.modele) = (true, "Carthago 406");
        foreach (var c in f.contacts) c.nom = c.suit == P.Aucune ? c.contact.ToString() : $"{c.contact} (suit {c.suit})";
        EditorUtility.SetDirty(f);
        AssetDatabase.SaveAssets();
        return $"ok : {f.contacts.Count} contacts";
    }

    private static void SupportDuTelephone(FicheVehicule f)
    {
        f.contacts.RemoveAll(c => c.contact is C.SupportTelephone or C.PiedDuSupport);
        Quaternion q = Quaternion.Euler(12f, 28f, 0f); // l'arrière du téléphone regarde q * avant
        f.contacts.Add(new FicheVehicule.Contact { contact = C.SupportTelephone, point = V(0.085f, 0.945f, 0.425f), normale = q * Vector3.back, doigts = q * Vector3.up });
        f.contacts.Add(new FicheVehicule.Contact { contact = C.PiedDuSupport, point = V(0.105f, 0.916f, 0.535f), normale = Vector3.up, doigts = Vector3.forward });
    }

    private static FicheVehicule RemplirLaFiche(List<(Vector3 a, Vector3 b, Vector3 c)> surface, Vector3 serrure)
    {
        var f = AssetDatabase.LoadAssetAtPath<FicheVehicule>(Fiche);
        if (f == null) { f = ScriptableObject.CreateInstance<FicheVehicule>(); AssetDatabase.CreateAsset(f, Fiche); }
        f.pieces.Clear();
        f.contacts.Clear();
        void Piece(P p, string objet, Vector3 axe, float course, Vector3 axe2 = default) => f.pieces.Add(new FicheVehicule.Piece { piece = p, objet = objet, axe = axe.normalized, axe2 = axe2, course = course });
        // collant : la surface réelle la plus proche, cherchée le long de la normale
        void Contact(C c, P suit, Vector3 point, Vector3 normale, Vector3 doigts, bool collant = true, bool normaleReelle = false)
        {
            normale.Normalize();
            if (collant)
            {
                if (Decoupe.Toucher(surface, point + normale * 0.05f, -normale, 0.12f, out var p, out var n)) { point = p; if (normaleReelle) normale = n; }
                else Debug.LogWarning($"Fiche Carthago : rien sous le point {c}.");
            }
            f.contacts.Add(new FicheVehicule.Contact { contact = c, suit = suit, point = point, normale = normale, doigts = Vector3.ProjectOnPlane(doigts, normale).normalized });
        }

        Vector3 x = Vector3.right, y = Vector3.up, z = Vector3.forward;
        Vector3 cadran = V(0f, 0.243f, -0.970f), facade = V(0f, 0.12f, -0.993f), volant = Quaternion.Euler(293f, 0f, 0f) * y, pareBrise = V(0f, 0.91f, 0.414f);
        Piece(P.Volant, "SteeringWheel", volant, 450f);
        Piece(P.Levier, "Levier_LOD0", -z, 9f, x);
        Piece(P.SouffletDuLevier, "Soufflet_LOD0", -z, 9f, x);
        Piece(P.FreinAMain, "FreinAMain_LOD0", -x, 24f);
        Piece(P.Accelerateur, "Pedale_Accelerateur_LOD0", -x, 13f);
        Piece(P.Frein, "Pedale_Frein_LOD0", -x, 12f);
        Piece(P.Embrayage, "Pedale_Embrayage_LOD0", -x, 24f);
        Piece(P.CommodoGauche, "Commodo_L_LOD0", z, 9f);
        Piece(P.CommodoDroit, "Commodo_R_LOD0", z, 9f);
        Piece(P.BoutonVolume, "Bouton_Volume_LOD0", facade, 270f);
        Piece(P.BoutonStation, "Bouton_Station_LOD0", facade, 30f);
        Piece(P.Detresse, "Bouton_Detresse_LOD0", -y, 0.004f);
        Piece(P.Clef, "Clef_LOD0", -x, 70f);
        Piece(P.PorteClefs, "PorteClefs_LOD0", x, 30f, z);
        Piece(P.Pendentif, "Pendentif_LOD0", x, 65f, z);
        Piece(P.AiguilleRegime, "Aiguille_Regime_LOD0", cadran, 260f);
        Piece(P.AiguilleVitesse, "Aiguille_Vitesse_LOD0", cadran, 260f);
        Piece(P.AiguilleEssence, "Aiguille_Essence_LOD0", cadran, 100f);
        Piece(P.AiguilleTemperature, "Aiguille_Temperature_LOD0", cadran, 100f);
        Piece(P.Retroviseur, "Retroviseur_LOD0", y, 10f);
        Piece(P.PareSoleilGauche, "PareSoleil_L_LOD0", -x, 100f);
        Piece(P.PareSoleilDroit, "PareSoleil_R_LOD0", -x, 100f);
        Piece(P.BalaiGauche, "Wiper_L", -pareBrise, 88f);
        Piece(P.BalaiDroit, "Wiper_R", -pareBrise, 88f);
        Piece(P.PortiereGauche, "Door_L", y, 65f);
        Piece(P.PortiereDroite, "Door_R", -y, 65f);
        Piece(P.PoigneeGauche, "Poignee_L_LOD0", -z, 28f);
        Piece(P.PoigneeDroite, "Poignee_R_LOD0", z, 28f);
        Piece(P.LoquetGauche, "Loquet_L_LOD0", -y, 28f);
        Piece(P.LoquetDroit, "Loquet_R_LOD0", y, 28f);
        Piece(P.VitreGauche, "Glass_Door_L", V(-0.37f, -0.93f, 0f), 0.36f);
        Piece(P.VitreDroite, "Glass_Door_R", V(0.37f, -0.93f, 0f), 0.36f);
        Piece(P.Capot, "Hood", -x, 55f);
        Piece(P.Coffre, "Trunk", x, 75f);
        Piece(P.SiegeConducteur, "Seat_Driver", z, 0.1f);
        Piece(P.SiegePassager, "Seat_Passenger", z, 0.1f);
        Piece(P.DossierConducteur, "Dossier_Driver_LOD0", -x, 40f);
        Piece(P.DossierPassager, "Dossier_Passenger_LOD0", -x, 40f);

        foreach (float s in new[] { -1f, 1f })
        {
            bool g = s < 0f;
            P porte = g ? P.PortiereGauche : P.PortiereDroite;
            Contact(g ? C.PoigneeGauche : C.PoigneeDroite, g ? P.PoigneeGauche : P.PoigneeDroite, V(s * 0.865f, 0.812f, -0.318f), V(s, 0f, 0f), V(0f, 1f, 0.35f));
            Contact(g ? C.LoquetGauche : C.LoquetDroit, g ? P.LoquetGauche : P.LoquetDroit, V(s * 0.812f, 0.714f, 0.445f), V(-s, 0f, 0f), V(0f, 0.1f, 1f));
            Contact(g ? C.TirageGauche : C.TirageDroit, porte, V(s * 0.785f, 0.703f, 0.23f), V(-s, 0.3f, 0f), V(0f, 0.4f, 1f));
            Contact(g ? C.VitreGauche : C.VitreDroite, porte, V(s * 0.756f, 0.655f, 0.322f), y, V(s * 0.5f, 0f, 1f));
            Contact(g ? C.ToitGauche : C.ToitDroit, P.Aucune, V(s * 0.56f, 1.31f, -0.02f), V(s * 0.35f, 1f, 0f), V(-s, 0f, 0f));
            Contact(g ? C.PareSoleilGauche : C.PareSoleilDroit, g ? P.PareSoleilGauche : P.PareSoleilDroit, V(s * 0.30f, 1.29f, 0.012f), V(0f, -1f, -0.2f), V(0f, 0.3f, 1f));
            Contact(g ? C.CeintureHauteGauche : C.CeintureHauteDroite, P.Aucune, V(s * 0.775f, 0.86f, -0.595f), V(-s, 0f, 0f), V(0f, 0f, -1f), false);
            Contact(g ? C.BoucleGauche : C.BoucleDroite, P.Aucune, V(s * 0.119f, 0.455f, -0.300f), y, V(0f, 0f, 1f), false);
            Contact(g ? C.EntreeGauche : C.EntreeDroite, P.Aucune, V(s * 1.40f, 0f, -0.45f), y, V(-s, 0f, 0.35f), false);
            // L'articulation de la hanche une fois assis, et le haut du dossier
            Contact(g ? C.AssiseConducteur : C.AssisePassager, g ? P.SiegeConducteur : P.SiegePassager, V(s * 0.37f, 0.47f, -0.165f), y, z, false);
            Contact(g ? C.DossierConducteur : C.DossierPassager, g ? P.DossierConducteur : P.DossierPassager, V(s * 0.37f, 0.93f, -0.50f), y, -z);
        }
        Contact(C.Accelerateur, P.Accelerateur, V(-0.240f, 0.318f, 0.735f), V(0f, 0.45f, -0.9f), y, true, true);
        Contact(C.Frein, P.Frein, V(-0.390f, 0.352f, 0.735f), V(0f, 0.45f, -0.9f), y, true, true);
        Contact(C.Embrayage, P.Embrayage, V(-0.500f, 0.362f, 0.735f), V(0f, 0.45f, -0.9f), y, true, true);
        Contact(C.ReposePied, P.Aucune, V(-0.620f, 0.305f, 0.72f), V(0f, 0.55f, -0.8f), y, true, true);
        Contact(C.PiedPassagerGauche, P.Aucune, V(0.28f, 0.23f, 0.55f), y, z);
        Contact(C.PiedPassagerDroit, P.Aucune, V(0.47f, 0.23f, 0.55f), y, z);
        Contact(C.Pommeau, P.Levier, V(0f, 0.695f, 0.204f), y, V(-0.25f, 0f, 1f));
        Contact(C.FreinAMain, P.FreinAMain, V(0f, 0.492f, -0.06f), y, V(-1f, 0f, 0.35f));
        Contact(C.Clef, P.Aucune, serrure + V(0.036f, 0f, 0f), x, V(-0.35f, 0f, 1f), false);
        Contact(C.Klaxon, P.Volant, V(-0.370f, 0.79f, 0.26f), volant, y);
        Contact(C.CommodoGauche, P.CommodoGauche, V(-0.552f, 0.795f, 0.351f), V(0f, 0.3f, -1f), y);
        Contact(C.CommodoDroit, P.CommodoDroit, V(-0.188f, 0.795f, 0.351f), V(0f, 0.3f, -1f), y);
        Contact(C.RadioMarche, P.Aucune, V(-0.076f, 0.597f, 0.47f), facade, V(-0.2f, 0.3f, 1f));
        Contact(C.RadioVolume, P.Aucune, V(-0.080f, 0.621f, 0.47f), facade, y);
        Contact(C.RadioStation, P.Aucune, V(0.080f, 0.621f, 0.47f), facade, y);
        Contact(C.RadioEcran, P.Aucune, V(0f, 0.75f, 0.47f), facade, y);
        Contact(C.Detresse, P.Detresse, V(0f, 0.915f, 0.501f), y, z);
        Contact(C.Retroviseur, P.Retroviseur, V(-0.045f, 1.165f, 0.176f), V(0f, -0.25f, -1f), y);
        Contact(C.TableauPassager, P.Aucune, V(0.42f, 0.86f, 0.47f), V(0f, 0.8f, -0.6f), V(0f, 0.6f, 0.8f), true, true);
        SupportDuTelephone(f);
        (f.connectee, f.modele, f.photo) = (true, "Carthago 406", AssetDatabase.LoadAssetAtPath<Texture2D>(Dossier + "Carthago406_Photo.jpg"));

        f.dossier = 23.5f;
        f.plancher = 0.219f;
        f.hauteurSousPlafond = 1.31f - 0.47f;
        foreach (var p in f.pieces) p.nom = $"{p.piece} ({p.objet})";
        PreparerEquipement.Equiper(f);
        return f;
    }
}

/// <summary>Petites formes pour les pièces qui manquent dans un modèle.</summary>
public sealed class Formes
{
    private readonly List<Vector3> p = new List<Vector3>(), n = new List<Vector3>();
    private readonly List<Vector2> uv = new List<Vector2>();
    private readonly SortedDictionary<int, List<int>> t = new SortedDictionary<int, List<int>>();

    private int Sommet(Vector3 pos, Vector3 nor, Vector2 u) { p.Add(pos); n.Add(nor); uv.Add(u); return p.Count - 1; }
    private List<int> Tri(int s) { if (!t.TryGetValue(s, out var l)) t[s] = l = new List<int>(); return l; }

    private void Quad(int s, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 nor)
    {
        int i = Sommet(a, nor, Vector2.zero); Sommet(b, nor, Vector2.right); Sommet(c, nor, Vector2.one); Sommet(d, nor, Vector2.up);
        bool bon = Vector3.Dot(Vector3.Cross(b - a, c - a), nor) > 0f;
        Tri(s).AddRange(bon ? new[] { i, i + 1, i + 2, i, i + 2, i + 3 } : new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
    }

    public void Boite(int s, Vector3 centre, Vector3 taille)
    {
        Vector3 h = taille * 0.5f;
        for (int axe = 0; axe < 3; axe++)
            foreach (float signe in new[] { -1f, 1f })
            {
                Vector3 nor = Vector3.zero, u = Vector3.zero, v = Vector3.zero;
                nor[axe] = signe; u[(axe + 1) % 3] = 1f; v[(axe + 2) % 3] = 1f;
                Vector3 c = centre + Vector3.Scale(nor, h), du = Vector3.Scale(u, h), dv = Vector3.Scale(v, h);
                Quad(s, c - du - dv, c + du - dv, c + du + dv, c - du + dv, nor);
            }
    }

    public void Cylindre(int s, Vector3 a, Vector3 b, float rayon, int cotes)
    {
        Vector3 axe = (b - a).normalized, u = Vector3.Cross(axe, Mathf.Abs(axe.y) < 0.9f ? Vector3.up : Vector3.right).normalized, v = Vector3.Cross(axe, u);
        for (int i = 0; i < cotes; i++)
        {
            float x0 = i * Mathf.PI * 2f / cotes, x1 = (i + 1) * Mathf.PI * 2f / cotes;
            Vector3 d0 = u * Mathf.Cos(x0) + v * Mathf.Sin(x0), d1 = u * Mathf.Cos(x1) + v * Mathf.Sin(x1);
            Quad(s, a + d0 * rayon, a + d1 * rayon, b + d1 * rayon, b + d0 * rayon, (d0 + d1).normalized);
            foreach (var (c, nor) in new[] { (a, -axe), (b, axe) })
            {
                int k = Sommet(c, nor, Vector2.zero); Sommet(c + d0 * rayon, nor, Vector2.right); Sommet(c + d1 * rayon, nor, Vector2.up);
                bool bon = Vector3.Dot(Vector3.Cross(d0, d1), nor) > 0f;
                Tri(s).AddRange(bon ? new[] { k, k + 1, k + 2 } : new[] { k, k + 2, k + 1 });
            }
        }
    }

    public Mesh Maillage(string nom)
    {
        var m = new Mesh { name = nom };
        m.SetVertices(p); m.SetNormals(n); m.SetUVs(0, uv);
        m.subMeshCount = t.Count;
        int s = 0;
        foreach (var l in t.Values) m.SetTriangles(l, s++);
        m.RecalculateBounds();
        m.RecalculateTangents();
        return m;
    }
}
