using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>
/// Les stations de radio à partir des dossiers : Assets/Audio/Radio/NOM DE LA STATION/Musiques, Voix, Pubs, Jingles.
/// Le menu règle l'import, crée les fiches, mesure le volume et estime le tempo. Ce qui est réglé à la main dans une fiche n'est jamais effacé.
/// </summary>
public static class OutilRadio
{
    public const string Racine = "Assets/Audio/Radio", Catalogue = "Assets/Resources/Reglages/CatalogueRadio.asset", Ecran = "Assets/Resources/Reglages/EcranRadio.mat";
    private static readonly string[] Formats = { ".mp3", ".wav", ".ogg" };

    [MenuItem("Tunis Noir/Radio/Actualiser les stations", priority = 90)]
    private static void Menu()
    {
        string resume = Actualiser();
        Debug.Log(resume);
        EditorUtility.DisplayDialog("Radio", resume.Length > 1500 ? resume.Substring(0, 1500) + "\n... (suite dans la Console)" : resume, "Fermer");
    }

    [MenuItem("Tunis Noir/Radio/Ouvrir le dossier des stations", priority = 91)]
    private static void Ouvrir() { Directory.CreateDirectory(Racine); EditorUtility.RevealInFinder(Racine); }

    /// <summary>secondes : temps donné à la mesure des morceaux ; ce qui reste sera mesuré la fois suivante.</summary>
    public static string Actualiser(double secondes = double.PositiveInfinity)
    {
        Directory.CreateDirectory(Racine);
        AssetDatabase.Refresh();
        var catalogue = LeCatalogue();
        var stations = new List<StationRadio>();
        var illisibles = new List<string>();
        var manquants = new List<string>();
        var texte = new StringBuilder();
        double depart = EditorApplication.timeSinceStartup;
        int total = 0, aMesurer = 0;
        try
        {
            foreach (string dossier in Directory.GetDirectories(Racine).Select(Propre).OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
            {
                var s = LaStation(dossier, stations.Count);
                stations.Add(s);
                var fiches = LesFiches(dossier);
                Ranger(s.musiques, dossier, GenreRadio.Musique, fiches, illisibles, "Musiques", "");
                Ranger(s.voix, dossier, GenreRadio.Voix, fiches, illisibles, "Voix");
                Ranger(s.publicites, dossier, GenreRadio.Publicite, fiches, illisibles, "Pubs");
                Ranger(s.jingles, dossier, GenreRadio.Jingle, fiches, illisibles, "Jingles");
                var tous = s.musiques.Concat(s.voix).Concat(s.publicites).Concat(s.jingles).ToList();
                foreach (var f in fiches) if (f != null && !tous.Contains(f)) manquants.Add($"{s.Nom} : {f.name}");
                for (int i = 0; i < tous.Count; i++)
                {
                    if (!ATraiter(tous[i], out string empreinte)) continue;
                    if (EditorApplication.timeSinceStartup - depart > secondes) { aMesurer++; continue; }
                    if (!Application.isBatchMode && double.IsInfinity(secondes) && EditorUtility.DisplayCancelableProgressBar("Radio", $"{s.Nom} : {tous[i].titre}", i / (float)tous.Count)) secondes = 0;
                    if (!Mesurer(tous[i], empreinte)) illisibles.Add(AssetDatabase.GetAssetPath(tous[i].fichier));
                }
                EditorUtility.SetDirty(s);
                total += tous.Count;
                float duree = tous.Sum(m => m.Duree);
                texte.AppendLine($"{s.Nom} : {s.musiques.Count} morceaux, {(int)(duree / 3600)} h {(int)(duree / 60) % 60:00}" +
                                 (tous.Count > s.musiques.Count ? $" ({s.jingles.Count} jingles, {s.voix.Count} voix, {s.publicites.Count} pubs)" : "") +
                                 $", tempo connu pour {s.musiques.Count(m => m.tempo > 0f)}" + (s.musiques.Count == 0 ? " : dossier vide, boucles de test" : ""));
            }
        }
        finally { EditorUtility.ClearProgressBar(); }
        catalogue.stations = stations;
        catalogue.ecran = LEcran();
        EditorUtility.SetDirty(catalogue);
        AssetDatabase.SaveAssets();
        if (stations.Count == 0) texte.AppendLine("Aucune station : le jeu passe « Radio Test », trois boucles créées par le code.");
        texte.Insert(0, $"{stations.Count} stations, {total} sons.\n");
        if (aMesurer > 0) texte.AppendLine($"Encore {aMesurer} à mesurer : relancer le menu.");
        if (illisibles.Count > 0) texte.AppendLine($"\n{illisibles.Count} illisibles (peut-être pas encore téléchargés par Git LFS : « git lfs pull ») :\n- " + string.Join("\n- ", illisibles));
        if (manquants.Count > 0) texte.AppendLine($"\n{manquants.Count} fiches dont le fichier n'est plus là (elles sont gardées, la station les saute) :\n- " + string.Join("\n- ", manquants));
        return texte.ToString();
    }

    private static string Propre(string chemin) => chemin.Replace('\\', '/');

    // ------------------------------------------------------------------
    // Fiches
    // ------------------------------------------------------------------

    private static CatalogueRadio LeCatalogue()
    {
        var c = AssetDatabase.LoadAssetAtPath<CatalogueRadio>(Catalogue);
        if (c != null) return c;
        AssetDatabase.CreateAsset(c = ScriptableObject.CreateInstance<CatalogueRadio>(), Catalogue);
        return c;
    }

    private static Material LEcran()
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(Ecran);
        if (m != null) return m;
        AssetDatabase.CreateAsset(m = new Material(Shader.Find("Universal Render Pipeline/Unlit")), Ecran);
        return m;
    }

    private static StationRadio LaStation(string dossier, int rang)
    {
        string nom = Path.GetFileName(dossier), chemin = $"{dossier}/{nom}.asset";
        var s = AssetDatabase.LoadAssetAtPath<StationRadio>(chemin);
        if (s != null) return s;
        s = ScriptableObject.CreateInstance<StationRadio>();
        s.nom = nom;
        s.decalage = 431f + rang * 1277f; // jamais au même endroit que les autres
        AssetDatabase.CreateAsset(s, chemin);
        return s;
    }

    private static List<MorceauRadio> LesFiches(string dossier)
    {
        string f = dossier + "/Fiches";
        if (!AssetDatabase.IsValidFolder(f)) AssetDatabase.CreateFolder(dossier, "Fiches");
        return AssetDatabase.FindAssets("t:MorceauRadio", new[] { f }).Select(g => AssetDatabase.LoadAssetAtPath<MorceauRadio>(AssetDatabase.GUIDToAssetPath(g))).ToList();
    }

    // dossiers : « » = les fichiers posés directement dans le dossier de la station
    private static void Ranger(List<MorceauRadio> liste, string station, GenreRadio genre, List<MorceauRadio> fiches, List<string> illisibles, params string[] dossiers)
    {
        liste.Clear();
        foreach (string d in dossiers)
        {
            string ou = d == "" ? station : station + "/" + d;
            if (!Directory.Exists(ou)) continue;
            var fichiers = Directory.GetFiles(ou, "*", d == "" ? SearchOption.TopDirectoryOnly : SearchOption.AllDirectories).Select(Propre)
                .Where(f => Formats.Contains(Path.GetExtension(f).ToLowerInvariant())).OrderBy(f => f, StringComparer.OrdinalIgnoreCase);
            foreach (string f in fichiers)
            {
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(f);
                if (clip == null) { illisibles.Add(f); continue; }
                liste.Add(LaFiche(station, f, clip, genre, fiches));
            }
        }
    }

    private static MorceauRadio LaFiche(string station, string fichier, AudioClip clip, GenreRadio genre, List<MorceauRadio> fiches)
    {
        string nom = Path.GetFileNameWithoutExtension(fichier), album = Path.GetFileName(Path.GetDirectoryName(fichier));
        var m = fiches.Find(x => x != null && x.fichier == clip) ?? fiches.Find(x => x != null && x.fichier == null && x.name == nom); // un fichier remplacé retrouve sa fiche
        if (m == null)
        {
            m = ScriptableObject.CreateInstance<MorceauRadio>();
            (m.artiste, m.titre) = Nommer(nom);
            AssetDatabase.CreateAsset(m, AssetDatabase.GenerateUniqueAssetPath($"{station}/Fiches/{nom}.asset"));
            fiches.Add(m);
        }
        m.fichier = clip;
        m.genre = genre;
        m.album = Nettoyer(album);
        EditorUtility.SetDirty(m);
        return m;
    }

    /// <summary>« Artiste - Titre (Instrumental) » donne l'artiste et le titre. Sans tiret, tout est le titre.</summary>
    public static (string artiste, string titre) Nommer(string nom)
    {
        int i = nom.IndexOf(" - ", StringComparison.Ordinal);
        return i < 0 ? ("", Nettoyer(nom)) : (nom.Substring(0, i).Trim(), Nettoyer(nom.Substring(i + 3)));
    }

    private static string Nettoyer(string x)
    {
        foreach (string mot in new[] { "(Instrumental)", "[Instrumental]", "(Instrumentals)", "[Instrumentals]" }) x = x.Replace(mot, "", StringComparison.OrdinalIgnoreCase);
        return string.Join(" ", x.Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    // ------------------------------------------------------------------
    // Volume et tempo
    // ------------------------------------------------------------------

    private static bool ATraiter(MorceauRadio m, out string empreinte)
    {
        empreinte = "";
        string chemin = AssetDatabase.GetAssetPath(m.fichier);
        if (string.IsNullOrEmpty(chemin)) return false;
        // Le début du fichier et sa taille : la même empreinte sur tous les ordinateurs
        using var f = File.OpenRead(chemin);
        var debut = new byte[65536];
        int n = f.Read(debut, 0, debut.Length);
        using var md5 = MD5.Create();
        empreinte = f.Length + "-" + BitConverter.ToString(md5.ComputeHash(debut, 0, n)).Replace("-", "").Substring(0, 12);
        return m.mesure != empreinte;
    }

    private static bool Mesurer(MorceauRadio m, string empreinte)
    {
        if (!Lire(AssetDatabase.GetAssetPath(m.fichier), out float[] x, out int canaux, out int frequence)) return false;
        if (!m.volumeALaMain) m.volumeMesure = VolumeMoyen(x, canaux, frequence);
        if (!m.tempoALaMain && m.genre == GenreRadio.Musique) (m.tempo, m.premierTemps) = Tempo(x, canaux, frequence, out _);
        m.mesure = empreinte;
        EditorUtility.SetDirty(m);
        return true;
    }

    /// <summary>Tous les échantillons d'un fichier, sans toucher à son import (qui est en lecture continue).</summary>
    public static bool Lire(string chemin, out float[] x, out int canaux, out int frequence)
    {
        (x, canaux, frequence) = (null, 0, 0);
        string e = Path.GetExtension(chemin).ToLowerInvariant();
        using var r = UnityWebRequestMultimedia.GetAudioClip(new Uri(Path.GetFullPath(chemin)).AbsoluteUri.Replace("+", "%2B"), e == ".mp3" ? AudioType.MPEG : e == ".ogg" ? AudioType.OGGVORBIS : AudioType.WAV);
        ((DownloadHandlerAudioClip)r.downloadHandler).streamAudio = false;
        var op = r.SendWebRequest();
        var attente = System.Diagnostics.Stopwatch.StartNew();
        while (!op.isDone && attente.Elapsed.TotalSeconds < 30) Thread.Sleep(2);
        if (r.result != UnityWebRequest.Result.Success) return false;
        var clip = DownloadHandlerAudioClip.GetContent(r);
        if (clip == null || clip.samples == 0) return false;
        (canaux, frequence) = (clip.channels, clip.frequency);
        x = new float[clip.samples * canaux];
        bool lu = clip.GetData(x, 0);
        UnityEngine.Object.DestroyImmediate(clip);
        return lu;
    }

    /// <summary>Volume moyen en dB, silences exclus.</summary>
    public static float VolumeMoyen(float[] x, int canaux, int frequence)
    {
        int bloc = Mathf.Max(1, frequence * canaux * 2 / 5);
        double somme = 0, seuil = Math.Pow(10, -50 / 10.0);
        int blocs = 0;
        for (int i = 0; i + bloc <= x.Length || i == 0; i += bloc)
        {
            double e = 0;
            int fin = Math.Min(x.Length, i + bloc);
            for (int j = i; j < fin; j++) e += x[j] * (double)x[j];
            e /= Math.Max(1, fin - i);
            if (e < seuil) continue;
            somme += e;
            blocs++;
        }
        return blocs == 0 ? -50f : (float)(10 * Math.Log10(somme / blocs));
    }

    private const float Pas = 100f; // mesures par seconde

    /// <summary>
    /// Tempo et premier temps. 0 si le rythme n'est pas net : mieux vaut un conducteur immobile qu'un geste à contretemps.
    /// Idée : repérer les attaques, chercher l'intervalle qui revient, puis vérifier que les temps tombent au même endroit dans les quatre quarts du morceau.
    /// </summary>
    public static (float tempo, float premier) Tempo(float[] x, int canaux, int frequence, out float nettete)
    {
        nettete = 0f;
        var a = Attaques(x, canaux, frequence);
        int n = a.Length;
        if (n < 20 * Pas) return (0f, 0f);

        // Intervalle : le tempo dont les multiples reviennent le mieux
        float meilleur = 0f, note = 0f;
        for (float bpm = 60f; bpm < 180f; bpm *= 1.004f)
        {
            float lag = 60f / bpm * Pas, s = 0f;
            for (int k = 1; k <= 8; k++) s += Correlation(a, lag * k) * (k is 4 or 8 ? 1.5f : 1f);
            float ecart = Mathf.Log(bpm / 105f, 2f);
            s *= Mathf.Exp(-ecart * ecart * 0.7f); // à égalité, le tempo qu'un pied battrait
            if (s > note) (note, meilleur) = (s, bpm);
        }
        if (note <= 0f) return (0f, 0f);

        // Valeur exacte : un dixième de battement d'erreur s'entendrait à la fin du morceau
        float centre = meilleur;
        note = 0f;
        for (float bpm = centre * 0.988f; bpm < centre * 1.012f; bpm += 0.02f)
        {
            float f = bpm / 60f / Pas, s = Force(a, 0, n, f) + 0.7f * Force(a, 0, n, f * 2f) + 0.7f * Force(a, 0, n, f * 4f);
            if (s > note) (note, meilleur) = (s, bpm);
        }
        // Les musiques faites à l'ordinateur ont presque toujours un tempo entier
        float rond = Mathf.Round(meilleur);
        if (Mathf.Abs(rond - meilleur) < 0.06f) meilleur = rond;

        float periode = 60f / meilleur * Pas;
        float phase = Phase(a, 0, n, periode, out nettete);
        int accord = 0;
        for (int q = 0; q < 4; q++)
        {
            float p = Phase(a, n * q / 4, n * (q + 1) / 4, periode, out float net);
            float ecart = Mathf.Abs(Mathf.Repeat(p - phase + periode * 0.5f, periode) - periode * 0.5f);
            if (net > 1.25f && ecart < periode * 0.1f) accord++;
        }
        if (accord < 3 || nettete < 1.4f) return (0f, 0f);
        return (Mathf.Round(meilleur * 100f) / 100f, phase / Pas);
    }

    // Combien le son augmente d'un coup, dans les graves, les médiums et les aigus
    private static float[] Attaques(float[] x, int canaux, int frequence)
    {
        int saut = (int)(frequence / Pas), n = x.Length / canaux / saut;
        var a = new float[n];
        float g = 1f - Mathf.Exp(-2f * Mathf.PI * 150f / frequence), h = 1f - Mathf.Exp(-2f * Mathf.PI * 4000f / frequence);
        float grave = 0f, grave2 = 0f, doux = 0f;
        var avant = new float[3];
        for (int i = 0; i < n; i++)
        {
            float eg = 0f, em = 0f, ea = 0f;
            for (int j = 0; j < saut; j++)
            {
                int k = (i * saut + j) * canaux;
                float v = canaux > 1 ? (x[k] + x[k + 1]) * 0.5f : x[k];
                grave += (v - grave) * g; grave2 += (grave - grave2) * g; doux += (v - doux) * h;
                float aigu = v - doux, mid = doux - grave2;
                eg += grave2 * grave2; em += mid * mid; ea += aigu * aigu;
            }
            float lg = Mathf.Log(1f + eg / saut * 2000f), lm = Mathf.Log(1f + em / saut * 2000f), la = Mathf.Log(1f + ea / saut * 8000f);
            if (i > 0) a[i] = 2f * Mathf.Max(0f, lg - avant[0]) + Mathf.Max(0f, lm - avant[1]) + 0.6f * Mathf.Max(0f, la - avant[2]);
            (avant[0], avant[1], avant[2]) = (lg, lm, la);
        }
        // Un passage fort ne compte pas plus qu'un passage calme
        int demi = (int)Pas;
        var cumul = new double[n + 1];
        for (int i = 0; i < n; i++) cumul[i + 1] = cumul[i] + a[i];
        var r = new float[n];
        for (int i = 0; i < n; i++)
        {
            int de = Mathf.Max(0, i - demi), vers = Mathf.Min(n, i + demi);
            float moyenne = (float)((cumul[vers] - cumul[de]) / (vers - de));
            r[i] = Mathf.Max(0f, a[i] - moyenne) / (moyenne + 0.05f);
        }
        return r;
    }

    private static float Correlation(float[] a, float lag)
    {
        int l = (int)lag;
        float f = lag - l, s = 0f;
        for (int i = 0; i + l + 1 < a.Length; i++) s += a[i] * (a[i + l] * (1f - f) + a[i + l + 1] * f);
        return s / Mathf.Max(1, a.Length - l);
    }

    private static float Force(float[] a, int de, int vers, float f)
    {
        double c = 0, s = 0;
        double w = 2 * Math.PI * f, cw = Math.Cos(w), sw = Math.Sin(w), u = 1, v = 0;
        for (int i = de; i < vers; i++) { c += a[i] * u; s += a[i] * v; (u, v) = (u * cw - v * sw, u * sw + v * cw); }
        return (float)Math.Sqrt(c * c + s * s) / (vers - de);
    }

    // Où tombe le temps : l'endroit de l'intervalle où les attaques sont les plus fortes
    private static float Phase(float[] a, int de, int vers, float periode, out float nettete)
    {
        const int cases = 48;
        var s = new float[cases];
        for (int i = de; i < vers; i++) s[(int)(Mathf.Repeat(i, periode) / periode * cases) % cases] += a[i];
        float total = 0f, haut = 0f;
        int ou = 0;
        for (int i = 0; i < cases; i++)
        {
            float v = s[i] + 0.6f * (s[(i + 1) % cases] + s[(i + cases - 1) % cases]);
            total += v;
            if (v > haut) (haut, ou) = (v, i);
        }
        nettete = total > 0f ? haut / (total / cases) : 0f;
        return (ou + 0.5f) / cases * periode;
    }

    // ------------------------------------------------------------------
    // Fichiers provisoires
    // ------------------------------------------------------------------

    public static List<string> Provisoires()
    {
        var l = new List<string>();
        var c = AssetDatabase.LoadAssetAtPath<CatalogueRadio>(Catalogue);
        if (c == null) return l;
        foreach (var s in c.stations)
            if (s != null)
                foreach (var m in s.musiques.Concat(s.voix).Concat(s.publicites).Concat(s.jingles))
                    if (m != null && m.provisoire) l.Add($"{s.Nom} : {(m.artiste == "" ? "" : m.artiste + ", ")}{m.titre}");
        return l;
    }
}

/// <summary>Une version publique refuse de se construire tant qu'il reste un morceau provisoire. Une « Development Build » affiche seulement un avertissement.</summary>
public class ControleRadio : IPreprocessBuildWithReport
{
    public int callbackOrder => 1;

    public void OnPreprocessBuild(BuildReport report) => Verifier(report.summary.options);

    public static void Verifier(BuildOptions options)
    {
        var l = OutilRadio.Provisoires();
        if (l.Count == 0) return;
        string texte = $"{l.Count} morceaux de radio provisoires à remplacer avant la sortie :\n- " + string.Join("\n- ", l);
        if (RegistreProvisoire.Autorise(options, l.Count)) { Debug.LogWarning(texte); return; }
        throw new BuildFailedException("Version publique refusée. " + texte + "\nPour une version de test, coche « Development Build ».");
    }
}

/// <summary>Les sons de la radio se lisent depuis le disque : quelques Ko en mémoire au lieu de dizaines de Mo par morceau.</summary>
public class ImportRadio : AssetPostprocessor
{
    private void OnPreprocessAudio()
    {
        if (!assetPath.StartsWith(OutilRadio.Racine + "/")) return;
        var i = (AudioImporter)assetImporter;
        var r = i.defaultSampleSettings;
        r.loadType = AudioClipLoadType.Streaming;
        r.compressionFormat = AudioCompressionFormat.Vorbis;
        r.quality = 0.7f;
        r.preloadAudioData = false;
        i.defaultSampleSettings = r;
        i.loadInBackground = true;
    }
}
