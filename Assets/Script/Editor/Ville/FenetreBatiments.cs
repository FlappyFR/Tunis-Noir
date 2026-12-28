using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using TunisNoir.Ville;
using UnityEditor;
using UnityEngine;

/// <summary>L'outil des bâtiments : choisir, générer, relancer une décision, verrouiller, retoucher, comparer (docs/BATIMENTS.md, partie 16).</summary>
public class FenetreBatiments : EditorWindow
{
    private enum Portee { Batiment, Rue, Ilot, Quartier, ZoneDeTest, TouteLaVille }
    private static readonly string[] Decisions = { "couleur", "menuiserie", "cadre", "volet", "grille", "porte", "garde", "ferronnerie", "toit", "corniche", "balcon", "commerce", "enduit", "soubassement", "histoire", "bizarrerie" };
    private const string References = "docs/References/";
    [SerializeField] private long choisi, source; [SerializeField] private Portee portee; [SerializeField] private int decision; [SerializeField] private bool choisirDansLaScene = true, montrerLaVue; [SerializeField] private ControleVille.Vue vue; [SerializeField] private string cherche = "", message = ""; [SerializeField] private int pose, ouverture, partie; [SerializeField] private string valeur = ""; [SerializeField] private Vector3 deplace; [SerializeField] private GameObject modele; [SerializeField] private string piece = "";
    private FicheBatiment fiche; private Vector2 defile; private Dictionary<long, List<string>> problemes; private Texture2D photo; private string cheminPhoto = "";

    [MenuItem("Tunis Noir/Ville/Bâtiments")] public static void Ouvrir() => GetWindow<FenetreBatiments>("Bâtiments").minSize = new Vector2(380, 480);
    private string note = ""; private static string[] genres;
    private void OnEnable() { SceneView.duringSceneGui += Scene; Relire(); }
    private void OnDisable() { SceneView.duringSceneGui -= Scene; if (photo != null) DestroyImmediate(photo); }

    private void Relire() { fiche = null; if (choisi != 0) VilleCalculee.Sauvees().TryGetValue(choisi, out fiche); Repaint(); SceneView.RepaintAll(); }
    private void Choisir(long id) { choisi = id; pose = ouverture = 0; message = ""; Relire(); }

    // ----- Dans la scène : cliquer sur un bâtiment, et voir la ville en couleur -----
    private void Scene(SceneView v)
    {
        var e = Event.current; if (montrerLaVue && e.type == EventType.Repaint) Colorier(v);
        if (fiche != null && e.type == EventType.Repaint) { Handles.color = fiche.verrou ? new Color(1f, 0.6f, 0.1f) : Color.cyan; float y = (float)(VilleCalculee.Sol().Seuil(fiche) + fiche.HautTotal + 0.3); var l = fiche.contour.Select(p => new Vector3((float)p.x, y, (float)p.z)).ToList(); l.Add(l[0]); Handles.DrawAAPolyLine(5f, l.ToArray()); Handles.Label(l[0] + Vector3.up, ImportCarre.Adresse(fiche)); }
        if (!choisirDansLaScene || e.type != EventType.MouseDown || e.button != 0 || e.alt || e.modifiers != EventModifiers.None) return;
        Physics.SyncTransforms(); if (Physics.Raycast(HandleUtility.GUIPointToWorldRay(e.mousePosition), out var t, 2000f, ~0, QueryTriggerInteraction.Ignore) && t.collider.TryGetComponent(out Batiment b)) { Choisir(b.Id); e.Use(); }
    }
    private void Colorier(SceneView v)
    {
        var ville = VilleCalculee.Ville(); if (vue == ControleVille.Vue.Probleme && problemes == null) problemes = ControleVille.Problemes(); Vector3 o = v.camera.transform.position;
        foreach (var f in ville.fiches) { P2 c = f.contour[0]; if ((new Vector2((float)c.x, (float)c.z) - new Vector2(o.x, o.z)).sqrMagnitude > 350f * 350f) continue; uint q = ControleVille.Couleur(f, vue, problemes); Handles.color = new Color((q >> 16 & 255) / 255f, (q >> 8 & 255) / 255f, (q & 255) / 255f, 0.9f); float y = (float)f.HautTotal + 1.5f; var l = f.contour.Select(p => new Vector3((float)p.x, y, (float)p.z)).ToList(); l.Add(l[0]); Handles.DrawAAPolyLine(7f, l.ToArray()); }
    }

    // ----- La fenêtre -----
    private void OnGUI()
    {
        defile = EditorGUILayout.BeginScrollView(defile); choisirDansLaScene = EditorGUILayout.ToggleLeft("Choisir en cliquant dans la scène", choisirDansLaScene);
        using (new EditorGUILayout.HorizontalScope()) { cherche = EditorGUILayout.TextField("Numéro ou rue", cherche); if (GUILayout.Button("Chercher", GUILayout.Width(80))) Chercher(); }
        if (fiche == null) EditorGUILayout.HelpBox("Aucun bâtiment choisi.", MessageType.Info); else Resume();
        EditorGUILayout.Space(); EditorGUILayout.LabelField("Générer", EditorStyles.boldLabel); portee = (Portee)EditorGUILayout.EnumPopup("Quoi", portee);
        using (new EditorGUI.DisabledScope(portee < Portee.ZoneDeTest && fiche == null)) if (GUILayout.Button("Générer")) Generer();
        if (fiche != null) CeQueCest(); if (fiche != null) { Relancer(); Retoucher(); Style(); Bannir(); }
        EditorGUILayout.Space(); EditorGUILayout.LabelField("Contrôler", EditorStyles.boldLabel); EditorGUI.BeginChangeCheck(); montrerLaVue = EditorGUILayout.ToggleLeft("Colorier la ville dans la scène", montrerLaVue); vue = (ControleVille.Vue)EditorGUILayout.EnumPopup("Vue", vue); if (EditorGUI.EndChangeCheck()) { problemes = null; SceneView.RepaintAll(); }
        using (new EditorGUILayout.HorizontalScope()) { if (GUILayout.Button("Images de ces vues")) ControleVille.ToutesLesVues(); if (GUILayout.Button("Rapport")) ControleVille.Rapport(); if (GUILayout.Button("Photos de la zone")) PhotosVille.ZoneDeTest(); }
        Comparer(); if (message != "") EditorGUILayout.HelpBox(message, MessageType.None); EditorGUILayout.EndScrollView();
    }

    private void Chercher()
    {
        if (long.TryParse(cherche.Trim(), out long id) && VilleCalculee.Sauvees().ContainsKey(id)) { Choisir(id); Montrer(); return; }
        var f = VilleCalculee.Sauvees().Values.Where(x => ImportCarre.Adresse(x).IndexOf(cherche.Trim(), StringComparison.OrdinalIgnoreCase) >= 0).OrderBy(x => x.rue, StringComparer.Ordinal).ThenBy(x => x.numero).FirstOrDefault(); if (f == null) { message = "Rien trouvé pour « " + cherche + " »."; return; } Choisir(f.id); Montrer();
    }
    private void Montrer() { if (fiche == null || SceneView.lastActiveSceneView == null) return; P2 c = Geo.Centre(fiche.contour); SceneView.lastActiveSceneView.LookAt(new Vector3((float)c.x, (float)fiche.Haut * 0.5f, (float)c.z), SceneView.lastActiveSceneView.rotation, 35f); }

    private void Resume()
    {
        EditorGUILayout.LabelField(ImportCarre.Adresse(fiche), EditorStyles.boldLabel); EditorGUILayout.LabelField($"n° {fiche.id}   {fiche.quartier}   {fiche.type}, {fiche.style}, {fiche.annee}"); EditorGUILayout.LabelField($"{fiche.niveaux.Count} niveaux, {fiche.Haut:0.0} m   état {fiche.etat:0}   standing {fiche.standing:0}" + (fiche.bloc ? "   (bloc gris)" : ""));
        foreach (var h in fiche.histoire) EditorGUILayout.LabelField($"   {h.annee} : {h.texte}", EditorStyles.wordWrappedLabel); foreach (var n in fiche.notes) EditorGUILayout.HelpBox(n, MessageType.Warning);
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Montrer")) Montrer(); if (GUILayout.Button(fiche.verrou ? "Déverrouiller" : "Verrouiller")) Changer(f => f.verrou = !f.verrou, fiche.verrou ? "Déverrouillé." : "Verrouillé : il ne changera plus.");
        }
        using (new EditorGUILayout.HorizontalScope())
        {
            modele = (GameObject)EditorGUILayout.ObjectField("Fait à la main", modele, typeof(GameObject), false); using (new EditorGUI.DisabledScope(modele == null && !fiche.faitMain)) if (GUILayout.Button(fiche.faitMain ? "Rendre au générateur" : "Remplacer", GUILayout.Width(150))) { string p = AssetDatabase.GetAssetPath(modele); Changer(f => { f.faitMain = !f.faitMain; f.modele = f.faitMain ? p : ""; }, "Fait."); }
        }
    }

    /// <summary>Noter ce qu'est le bâtiment : c'est ce que montrera la carte du jeu.</summary>
    private void CeQueCest()
    {
        EditorGUILayout.Space(); EditorGUILayout.LabelField("Ce que c'est", EditorStyles.boldLabel); EditorGUILayout.LabelField($"{Usages.Principal(fiche)}   ({Usages.Dire(Usages.Origine(fiche))})   forme : {fiche.forme}" + (fiche.usages.Count > 1 ? "   aussi : " + string.Join(", ", fiche.usages.Skip(1).Select(u => u.genre)) : ""));
        genres ??= Usages.Genres.Select(g => Usages.Nom(g.famille) + "/" + g.genre).Prepend("Choisir…").ToArray(); int k = EditorGUILayout.Popup("Ajouter", 0, genres); if (k > 0) { string g = Usages.Genres[k - 1].genre; note = note.Trim() == "" ? g : note + " + " + g; }
        note = EditorGUILayout.TextField("L'équipe dit", note);
        using (new EditorGUILayout.HorizontalScope()) { if (GUILayout.Button("Noter")) Noter(note); if (GUILayout.Button("Revenir à la carte")) Noter(""); }
    }
    private void Noter(string quoi) { string r = RegistreLieux.Noter(choisi, quoi); message = r != "" ? r : quoi == "" ? "Revenu à ce que dit la carte." : "Noté : " + quoi; if (r != "") return; note = ""; AssetDatabase.Refresh(); RegistreLieux.Ecrire(); AssetDatabase.SaveAssets(); Rafraichir(); Relire(); }

    private bool Contient(FicheBatiment f)
    {
        switch (portee)
        {
            case Portee.Batiment: return f.id == choisi; case Portee.Rue: return f.rue == fiche.rue; case Portee.Quartier: return f.quartier == fiche.quartier; case Portee.ZoneDeTest: return GenerateurVille.DansLaZone(VilleCalculee.Plan(), f); case Portee.TouteLaVille: return true;
            default: { var v = VilleCalculee.Ville(); return v.ilotDe.TryGetValue(f.id, out var a) && v.ilotDe.TryGetValue(choisi, out var b) && a == b; }
        }
    }
    private void Generer()
    {
        var ville = VilleCalculee.Ville(); var ids = new HashSet<long>(ville.fiches.Where(Contient).Select(f => f.id)); int deja = VilleCalculee.Sauvees().Values.Count(f => ids.Contains(f.id) && !f.bloc && !f.verrou && !f.faitMain);
        if (!EditorUtility.DisplayDialog("Générer", $"{ids.Count} bâtiments, dont {deja} déjà détaillés qui seront refaits. Les verrouillés et les faits à la main ne bougent pas. Les retouches sont gardées.", "Générer", "Annuler")) return; Faire(ids);
    }
    private void Faire(HashSet<long> ids) { VilleCalculee.OublierLesDecisions(); message = GenerateurVille.Generer(f => ids.Contains(f.id), f => ids.Contains(f.id)); AssetDatabase.Refresh(); GenerateurVille.Relier(); Rafraichir(); Relire(); }
    private void Rafraichir() { if (AffichageVille.Active != null && !Application.isPlaying) AffichageVille.Active.Vider(); problemes = null; }
    private void Changer(Action<FicheBatiment> quoi, string dit, bool refaire = false) { string r = GenerateurVille.Modifier(choisi, quoi); message = r == "" ? dit : r; if (r == "" && refaire && !fiche.verrou) { Faire(new HashSet<long> { choisi }); message = dit; } else { AssetDatabase.Refresh(); Rafraichir(); Relire(); } }

    private void Relancer()
    {
        EditorGUILayout.Space(); EditorGUILayout.LabelField("Relancer une seule décision", EditorStyles.boldLabel);
        using (new EditorGUILayout.HorizontalScope()) { decision = EditorGUILayout.Popup(decision, Decisions); using (new EditorGUI.DisabledScope(fiche.verrou || fiche.bloc)) if (GUILayout.Button("Autre choix")) { string d = Decisions[decision]; Changer(f => { f.relances.TryGetValue(d, out int n); f.relances[d] = n + 1; }, $"« {d} » relancé. Le reste n'a pas bougé.", true); } }
        if (fiche != null && fiche.relances.Count > 0) EditorGUILayout.LabelField(string.Join("   ", fiche.relances.Select(r => $"{r.Key} ×{r.Value}")), EditorStyles.miniLabel);
    }

    private static string N(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);
    private void Ajouter(string ligne) => Changer(f => f.retouches.Add(ligne), "Retouche ajoutée : " + ligne, true);
    private void Retoucher()
    {
        EditorGUILayout.Space(); EditorGUILayout.LabelField("Retoucher", EditorStyles.boldLabel); using (new EditorGUI.DisabledScope(fiche.verrou || fiche.bloc))
        {
            if (fiche.poses.Count > 0)
            {
                pose = Mathf.Clamp(pose, 0, fiche.poses.Count - 1); pose = EditorGUILayout.Popup("Objet posé", pose, fiche.poses.Select((p, i) => $"{i + 1}. {p.piece} ({p.y:0.0} m)").ToArray()); var q = fiche.poses[pose]; string qui = $"{q.piece} {N(q.x)} {N(q.z)}"; using (new EditorGUILayout.HorizontalScope()) { deplace = EditorGUILayout.Vector3Field("Déplacer de (m)", deplace); }
                using (new EditorGUILayout.HorizontalScope()) { if (GUILayout.Button("Retirer")) { Ajouter("retirer " + qui); return; } if (GUILayout.Button("Déplacer")) { Ajouter($"deplacer {qui} {N(q.x + deplace.x)} {N(q.y + deplace.y)} {N(q.z + deplace.z)}"); return; } }
            }
            if (fiche.ouvertures.Count > 0)
            {
                ouverture = Mathf.Clamp(ouverture, 0, fiche.ouvertures.Count - 1); ouverture = EditorGUILayout.Popup("Ouverture", ouverture, fiche.ouvertures.Select((o, i) => $"{i + 1}. étage {o.niveau}, mur {o.mur}, {o.taille}, {o.piece}").ToArray()); var a = fiche.ouvertures[ouverture]; string[] parties = { "cadre", "volet", "grille", "entour", "teinte", "muree" }; partie = EditorGUILayout.Popup("Changer", partie, parties);
                if (partie < 4) { string cat = parties[partie]; var noms = FichesQuartiers.Regles().Where(r => r.categorie == (cat == "cadre" && a.Porte ? "porte" : cat) && (r.taille == "" || r.taille == a.taille)).Select(r => r.famille).Distinct().ToList(); int k = Mathf.Max(0, noms.IndexOf(valeur)); if (noms.Count > 0) { k = EditorGUILayout.Popup("Par", k, noms.ToArray()); valeur = noms[k]; } else valeur = EditorGUILayout.TextField("Par", valeur); } else if (partie == 4) valeur = EditorGUILayout.IntSlider("Teinte", int.TryParse(valeur, out int t) ? t : 0, 0, Palette.Menuiseries.Length - 1).ToString(CultureInfo.InvariantCulture);
                if (GUILayout.Button("Remplacer")) { Ajouter($"ouverture {a.mur} {a.niveau} {N(a.s)} {parties[partie]} {(partie == 1 && !valeur.Contains("/") ? valeur + "/Open" : valeur)}".TrimEnd()); return; }
            }
            for (int i = 0; i < fiche.retouches.Count; i++) using (new EditorGUILayout.HorizontalScope()) { EditorGUILayout.LabelField(fiche.retouches[i], EditorStyles.miniLabel); if (GUILayout.Button("Annuler", GUILayout.Width(70))) { int k = i; Changer(f => f.retouches.RemoveAt(k), "Retouche annulée.", true); return; } }
        }
    }

    private void Style()
    {
        EditorGUILayout.Space(); EditorGUILayout.LabelField("Copier le style", EditorStyles.boldLabel); using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Prendre celui-ci comme modèle")) source = choisi; using (new EditorGUI.DisabledScope(source == 0 || source == choisi || fiche.verrou || fiche.bloc)) if (GUILayout.Button("L'appliquer ici")) { if (!VilleCalculee.Sauvees().TryGetValue(source, out var s) || s.bloc) { message = "Le modèle n'est pas détaillé."; return; } var l = Retouches.StyleDe(s); Changer(f => { f.retouches.RemoveAll(r => r.StartsWith("famille ") || r.StartsWith("teinte ") || r.StartsWith("menuiserie ")); f.retouches.AddRange(l); }, "Style copié.", true); }
        }
        if (source != 0) EditorGUILayout.LabelField("Modèle : n° " + source, EditorStyles.miniLabel);
    }

    private void Bannir()
    {
        if (fiche == null) return; EditorGUILayout.Space(); EditorGUILayout.LabelField("Bannir une famille de pièces", EditorStyles.boldLabel); var regles = AssetDatabase.LoadAssetAtPath<DictionnaireStyles>(FichesQuartiers.Styles); if (regles == null) { if (GUILayout.Button("Créer le dictionnaire des styles")) FichesQuartiers.Creer(); return; }
        var noms = regles.regles.Select(r => r.categorie + "/" + r.famille).Distinct().ToArray(); int k = Mathf.Max(0, Array.IndexOf(noms, piece)); k = EditorGUILayout.Popup("Famille", k, noms); piece = noms[k]; using (new EditorGUILayout.HorizontalScope())
        {
            void Pour(Action<RegleArchi> a, string ou) { Undo.RecordObject(regles, "Bannir"); foreach (var r in regles.regles) if (r.categorie + "/" + r.famille == piece) a(r); EditorUtility.SetDirty(regles); AssetDatabase.SaveAssets(); VilleCalculee.OublierLesDecisions(); message = $"{piece} bannie {ou}. Rien de sauvegardé n'a changé : relance les bâtiments voulus."; }
            if (GUILayout.Button("Ici")) Pour(r => r.bannieSurLesBatiments = r.bannieSurLesBatiments.Union(new[] { choisi }).ToArray(), "sur ce bâtiment"); if (GUILayout.Button("Dans ce quartier")) Pour(r => r.bannieDansLesQuartiers = r.bannieDansLesQuartiers.Union(new[] { fiche.quartier }).ToArray(), "dans ce quartier"); if (GUILayout.Button("Partout")) Pour(r => r.bannie = true, "partout"); if (GUILayout.Button("Permettre")) Pour(r => { r.bannie = false; r.bannieDansLesQuartiers = new string[0]; r.bannieSurLesBatiments = new long[0]; }, "nulle part");
        }
    }

    private void Comparer()
    {
        EditorGUILayout.Space(); EditorGUILayout.LabelField("Comparer avec une photo de l'équipe", EditorStyles.boldLabel); var l = Directory.Exists(References) ? Directory.GetFiles(References, "*.*", SearchOption.AllDirectories).Where(f => f.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".png", StringComparison.OrdinalIgnoreCase)).Select(f => f.Replace('\\', '/').Substring(References.Length)).OrderBy(f => f, StringComparer.Ordinal).ToArray() : new string[0];
        if (l.Length == 0) { EditorGUILayout.LabelField("Aucune photo dans " + References, EditorStyles.miniLabel); return; } int k = EditorGUILayout.Popup("Photo", Mathf.Max(0, Array.IndexOf(l, cheminPhoto)), l); if (l[k] != cheminPhoto || photo == null) { cheminPhoto = l[k]; if (photo != null) DestroyImmediate(photo); photo = new Texture2D(2, 2) { hideFlags = HideFlags.HideAndDontSave }; photo.LoadImage(File.ReadAllBytes(References + cheminPhoto)); }
        var r = GUILayoutUtility.GetRect(position.width - 20f, Mathf.Min(320f, (position.width - 20f) * photo.height / photo.width)); GUI.DrawTexture(r, photo, ScaleMode.ScaleToFit);
    }
}
