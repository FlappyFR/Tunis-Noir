using System.Collections.Generic;
using System.IO;
using System.Linq;
using TunisNoir.Ville;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// La scène de La Goulette : le ciel, la mer, l'horizon, la ville, le joueur et sa voiture (docs/BATIMENTS.md et docs/TERRAIN.md).
/// Créée une fois. Ensuite, l'outil met seulement à jour ce qu'il a posé lui-même, dans l'objet « Fait par l'outil ».
/// </summary>
public static class SceneGoulette
{
    public const string Chemin = "Assets/Scenes/LaGoulette.unity", Alentours = "Assets/Ville/Alentours/golfe.alentours";
    private const string Outil = "Fait par l'outil";
    /// <summary>Égouts de pluie en mauvais état, une rue sur deux seulement y est reliée (PGES 2017, p. 25) : l'eau part moins vite que ne le dit la richesse du quartier.</summary>
    private const float Drainage = 0.7f;

    [MenuItem("Tunis Noir/Ville/Créer ou mettre à jour la scène de La Goulette")]
    public static void Creer()
    {
        if (!Directory.Exists("Assets/Ville/Alentours")) { Directory.CreateDirectory("Assets/Ville/Alentours"); } if (!File.Exists(Alentours)) { File.WriteAllText(Alentours, "# Le golfe de Tunis autour de La Goulette : fond de la mer, côtes voisines, Boukornine.\n# Fabriqué à partir de docs/Cartes/Relief (Copernicus et EMODnet).\n"); AssetDatabase.ImportAsset(Alentours); }
        bool neuve = !File.Exists(Chemin); var ouverte = SceneManager.GetSceneByPath(Chemin); bool deja = ouverte.isLoaded; if (deja && ouverte.isDirty) { Debug.LogWarning("La scène La Goulette a des changements non enregistrés : enregistre-les d'abord."); return; }
        var active = SceneManager.GetActiveScene(); var scene = deja ? ouverte : neuve ? EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive) : EditorSceneManager.OpenScene(Chemin, OpenSceneMode.Additive); SceneManager.SetActiveScene(scene);
        try { if (neuve) UneFois(); Remettre(scene); if (!EditorSceneManager.SaveScene(scene, Chemin)) Debug.LogError("Scène de La Goulette non enregistrée."); }
        finally { if (!deja) { SceneManager.SetActiveScene(active); EditorSceneManager.CloseScene(scene, true); } }
    }

    /// <summary>Ce qui appartient à l'équipe dès que c'est posé : lumière, joueur, voiture.</summary>
    private static void UneFois()
    {
        var soleil = new GameObject("Soleil").AddComponent<Light>(); soleil.type = LightType.Directional; soleil.intensity = 1.6f; soleil.color = new Color(1f, 0.956f, 0.87f); soleil.shadows = LightShadows.Soft;
        JourEtNuit.Place(10f, 1, out float h, out float az); soleil.transform.rotation = Quaternion.Euler(h, az + 180f, 0f); RenderSettings.sun = soleil; // au nord de la carte, le nord du ciel
        RenderSettings.ambientMode = AmbientMode.Trilight; RenderSettings.ambientSkyColor = new Color(0.55f, 0.6f, 0.68f); RenderSettings.ambientEquatorColor = new Color(0.45f, 0.44f, 0.42f); RenderSettings.ambientGroundColor = new Color(0.25f, 0.23f, 0.2f);
        var profil = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/Settings/SampleSceneProfile.asset"); if (profil != null) { var v = new GameObject("Rendu de l'image").AddComponent<Volume>(); v.isGlobal = true; v.sharedProfile = profil; }
        Trottoir("Avenue Franklin Roosevelt", new P2(0, 0), 0.9, out var place, out var sens); var joueur = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Characters/Player.prefab")); joueur.transform.SetPositionAndRotation(place + Vector3.up * 0.05f, sens);
        var auto = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Vehicles/Carthago406/Carthago406.prefab"); if (auto != null) { Trottoir("Avenue Franklin Roosevelt", new P2(place.x + sens.x * 14, place.z + 14), -1.25, out var garee, out var cap); ((GameObject)PrefabUtility.InstantiatePrefab(auto)).transform.SetPositionAndRotation(garee + Vector3.up * 0.35f, cap); }
    }

    /// <summary>Un point le long de la rue de ce nom, à cette distance du bord de la chaussée (négatif : sur la chaussée).</summary>
    public static void Trottoir(string rue, P2 pres, double duBord, out Vector3 place, out Quaternion sens)
    {
        var plan = VilleCalculee.Plan(); var sol = VilleCalculee.Sol(); double mieux = double.MaxValue; P2 ou = pres, dir = new P2(0, 1); foreach (var t in plan.troncons.Where(t => t.voie.nom == rue)) for (int i = 1; i < t.ligne.Count; i++) { P2 q = Geo.PlusProche(t.ligne[i - 1], t.ligne[i], pres, out _); double d = P2.Distance(q, pres); if (d >= mieux) continue; mieux = d; dir = (t.ligne[i] - t.ligne[i - 1]).Unite; ou = q + dir.Droite * (t.chaussee * 0.5 + duBord); }
        place = new Vector3((float)ou.x, (float)sol.Hauteur(ou), (float)ou.z); sens = Quaternion.LookRotation(new Vector3((float)dir.x, 0f, (float)dir.z));
    }

    /// <summary>La mer, la montagne et les échelles. Si le PC s'est coupé pendant leur préparation, Unity les met de côté sans rien dire : on les fait refaire.</summary>
    private static AlentoursVille LesAlentours()
    {
        var a = AssetDatabase.LoadAssetAtPath<AlentoursVille>(Alentours); if (a == null) { AssetDatabase.ImportAsset(Alentours, ImportAssetOptions.ForceUpdate); a = AssetDatabase.LoadAssetAtPath<AlentoursVille>(Alentours); } if (a == null) Debug.LogError("La mer et l'horizon manquent : " + Alentours); return a;
    }
    /// <summary>Ce que l'outil refait à chaque fois.</summary>
    private static void Remettre(Scene scene)
    {
        foreach (var o in scene.GetRootGameObjects()) if (o.name == Outil) Object.DestroyImmediate(o); var tout = new GameObject(Outil).transform; T Neuf<T>(string nom) where T : Component { var o = new GameObject(nom); o.transform.SetParent(tout, false); return typeof(T) == typeof(Transform) ? (T)(Component)o.transform : o.AddComponent<T>(); }
        var r = AssetDatabase.LoadAssetAtPath<ReglagesVille>(GenerateurVille.Reglages); Neuf<AffichageVille>("Ville").Reglages = r; var h = Neuf<Horizon>("Horizon"); var vide = MatieresDeVille.Simple("Hors de la ville", "TunisNoir/BlocGris"); vide.SetColor("_Toit", new Color(0.30f, 0.30f, 0.31f)); h.Matieres(MatieresDeVille.Simple("Montagne", "TunisNoir/HorizonTunis"), MatieresDeVille.Simple("Mer", "TunisNoir/MerTunis"), MatieresDeVille.Simple("Nuage du sommet", "TunisNoir/NuageSommet"), r != null ? r.sol : null, vide); h.Alentours = LesAlentours();
        var (auMur, surPoteau) = FabriquePanneaux.Modeles(); Neuf<PanneauxVille>("Plaques de rue").Regler(auMur, surPoteau);
        Neuf<RoadNetwork>("Réseau routier").Donnees = AssetDatabase.LoadAssetAtPath<ReseauVille>(FabriqueReseau.Chemin);
        // Toute l'eau au niveau zéro : on n'y est que si le sol est plus bas
        var mer = Neuf<ZoneEau>("Mer, lac et canal"); mer.taille = new Vector2(9000f, 9000f); mer.profondeurMaximum = 25f;
        var sol = VilleCalculee.Sol(); var bas = Neuf<Transform>("Points bas"); foreach (var p in Points().Where(p => p.bas)) { P2 q = new P2(p.x, p.z); var z = FabriqueMeteo.ZoneInondable(bas, new Vector3((float)p.x, (float)sol.Hauteur(q), (float)p.z), new Vector2(40f, 40f)); z.name = char.ToUpper(p.remarque[0]) + p.remarque.Substring(1); z.part = Mathf.Clamp(0.5f + (float)p.h * 2f, 0.4f, 1f); }
        var quartiers = Neuf<Transform>("Quartiers"); foreach (var g in VilleCalculee.Ville().fiches.Where(f => f.quartier != "").GroupBy(f => f.quartier).OrderBy(g => g.Key, System.StringComparer.Ordinal))
        {
            var xs = g.Select(f => Geo.Centre(f.contour).x).OrderBy(x => x).ToList(); var zs = g.Select(f => Geo.Centre(f.contour).z).OrderBy(x => x).ToList(); double Q(List<double> l, double t) => l[(int)(t * (l.Count - 1))]; double x0 = Q(xs, 0.04) - 20, x1 = Q(xs, 0.96) + 20, z0 = Q(zs, 0.04) - 20, z1 = Q(zs, 0.96) + 20; double etat = g.Average(f => f.standing);
            var o = new GameObject(g.Key); o.transform.SetParent(quartiers, false); o.transform.position = new Vector3((float)(x0 + x1) * 0.5f, 0f, (float)(z0 + z1) * 0.5f); o.AddComponent<Quartier>().Definir(g.Key, new Vector3((float)(x1 - x0), 200f, (float)(z1 - z0)), Mathf.Round(Mathf.Lerp(22f, 80f, Mathf.InverseLerp(30f, 80f, (float)etat)) * Drainage), false);
        }
    }
    public static List<PointHauteur> Points() => File.Exists(VilleCalculee.Points) ? SolVille.LirePoints(File.ReadLines(VilleCalculee.Points)) : PointsLaGoulette.Creer(VilleCalculee.Plan());
}
